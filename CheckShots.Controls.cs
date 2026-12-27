using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// The check pictures of what you use, a partial class with CheckShots.cs: the control deck, the hands, notes beside the pointer,
// the lure's price tag, the room as a new world opens, and the birds' reactions. The last to run, in this order; new scenes go at the end.
public static partial class CheckShots
{
    private static void ControlScenes(ToolRun run)
    {
        // The control deck close up: the rocker both ways, the dial and the power button, at noon, at night and switched off.
        shots.Scene("deck", () =>
        {
            try
            {
            void Look(string name, Vector3 at, Vector3 off) { engine.Camera.ShotPose = (at + off, at); Frames(3); shots.Picture(name); }
            void Set(string tag)
            {
                Vector3 r = ControlDeck.FacePoint(ControlDeck.RockerX, 0f);
                Look("rocker-" + tag, r, new Vector3(-0.7f, 1.7f, 1.9f));
                Look("deck-front-" + tag, ControlDeck.FacePoint(0f, -0.45f), new Vector3(0f, 4.3f, 5.6f));
            }
            void Flip(BoxScene to) { engine.Mode.SwitchTo(to); FramesUntil(() => engine.Mode.Showing == to && !engine.Mode.IsSwitching, 300, "switch"); Frames(60); }
            ParkMouse(); Far(); Advance(6f);
            Frames(2); shots.Picture("deck-room");
            Close(); Frames(3); shots.Picture("deck-lean");
            Bare(() =>
            {
                Set("birb");
                Look("deck-angle", ControlDeck.FacePoint(-0.6f, -0.4f), new Vector3(-4.6f, 2.7f, 4.6f));
                Look("dial", ControlDeck.FacePoint(2.35f, 0f), new Vector3(-0.5f, 2.1f, 2.5f));
                Look("power", ControlDeck.FacePoint(ControlDeck.PowerX, 0f), new Vector3(0.5f, 1.3f, 1.5f));
                engine.Camera.ShotPose = (ControlDeck.FacePoint(-1f, 0f) + new Vector3(-2.2f, 2.6f, 4.2f), ControlDeck.FacePoint(-1f, 0f));
                Vector3 shop = engine.Rocker.FacePoint(BoxScene.Store, out Vector3 up1);
                for (int i = 0; i < 50; i++) { engine.Hands.Press(HandSide.Right, shop, up1, pushed: true); Frames(1); }
                engine.Hands.Press(HandSide.Right, shop, up1, pushed: true); shots.Picture("deck-hand-rocker");
                Advance(3f);
                Vector3 power = ControlDeck.PowerFace(out Vector3 up2);
                for (int i = 0; i < 50; i++) { engine.Hands.Press(HandSide.Right, power, up2, pushed: true); Frames(1); }
                engine.Hands.Press(HandSide.Right, power, up2, pushed: true); shots.Picture("deck-hand-power");
                Advance(3f);
                Flip(BoxScene.Store); Set("shop"); Flip(BoxScene.Birds);
                Hour(23f); Set("night"); Look("dial-night", ControlDeck.FacePoint(2.35f, 0f), new Vector3(-0.5f, 2.1f, 2.5f)); Hour(12f);
                engine.Projector.Toggle(); Frames(300); Set("off"); engine.Projector.Toggle(); Frames(300);
                Look("crest-wall", new Vector3(Backdrop.CrestX, Backdrop.CrestY, Backdrop.BackWallZ), new Vector3(-3f, 1f, 9f));
                Look("mug", TableProps.MugSpot + Vector3.UnitY * 0.65f, new Vector3(0.3f, 0.8f, 3f));
                Look("mug-above", TableProps.MugSpot + Vector3.UnitY * 0.6f, new Vector3(-0.3f, 2.4f, 2f));
                Look("crest-puck", new Vector3(0f, -1.9f, Pedestal.HalfSize), new Vector3(0.6f, 0.7f, 3f));
            });
            }
            finally { engine.Camera.ShotPose = null; Far(); }
        });

        // The radio close up, off and playing, with its back, power and forward buttons clicked and both
        // knobs dragged where they show on screen. Fails when a button or knob doesn't do its job, or when going forward misses a station or doesn't come round again.
        shots.Scene("radio", () =>
        {
            RadioPlayer player = engine.Radio.Player;
            (bool on, float volume, float tuning) = (player.On, player.Volume, player.Tuning);
            var (middle, back, power, forward) = engine.Radio.PlacesForShot();
            void Look(string name, Vector3 off) { engine.Camera.ShotPose = (middle + off, middle); Frames(3); shots.Picture(name); }
            void Must(bool ok, string problem) { if (!ok) throw new InvalidOperationException(problem); }
            void Push(Vector3 at)
            {
                Vector2 spot = Raylib.GetWorldToScreen(at, engine.Camera.Camera);
                Input.SetMousePosition((int)spot.X, (int)spot.Y);
                Frames(2);
                Click();
                Frames(20);
            }
            void Drag(Vector3 at)
            {
                ScriptedInput script = (ScriptedInput)Input.Source;
                Vector2 spot = Raylib.GetWorldToScreen(at, engine.Camera.Camera);
                Input.SetMousePosition((int)spot.X, (int)spot.Y);
                Frames(2);
                script.Hold(MouseButton.Left);
                Frames(1);
                Input.SetMousePosition((int)spot.X + 50, (int)spot.Y);
                Frames(2);
                script.Release(MouseButton.Left);
                Frames(2);
            }
            try
            {
                player.Volume = 0f;
                player.SetOn(false);
                engine.Camera.ShotPose = null; Close(); ParkMouse(); Frames(30);
                shots.Picture("radio-seat-off");

                Drag(engine.Radio.KnobForShot().Middle);
                Must(player.Volume > 0.1f, $"dragging the volume knob left the volume at {player.Volume:0.00}");
                player.Volume = 0f;
                player.Tuning = 0.5f;
                Drag(engine.Radio.TuningForShot());
                Must(player.Tuning > 0.51f && player.Volume == 0f, $"dragging the tuning knob left the tuning at {player.Tuning:0.000}, volume {player.Volume:0.00}");

                List<float> dial = player.Stations.Where(s => !s.Dead).Select(s => s.Position).Distinct().OrderBy(x => x).ToList();
                if (dial.Count > 1)
                {
                    player.Tuning = dial[0];
                    for (int i = 1; i <= dial.Count; i++)
                    {
                        Push(forward);
                        Must(MathF.Abs(player.Tuning - dial[i % dial.Count]) < 0.001f, $"forward press {i} of {dial.Count} went to {player.Tuning:0.000}, not {dial[i % dial.Count]:0.000}");
                    }
                    Push(back);
                    Must(MathF.Abs(player.Tuning - dial[^1]) < 0.001f, "back from the first station did not go round to the last");
                    Push(back);
                    Must(MathF.Abs(player.Tuning - dial[^2]) < 0.001f, "back did not go one station down");
                }
                shots.Picture("radio-hover-back");
                Push(power);
                Must(player.On, "the power button did not switch the radio on");
                ParkMouse(); Frames(240);
                shots.Picture("radio-seat-on");
                Bare(() =>
                {
                    Look("radio-on", new Vector3(-2.2f, 1.6f, 7.4f));
                    Look("radio-side", new Vector3(3.6f, 2f, 6.6f));
                    Hour(23f); Look("radio-night", new Vector3(-2.2f, 1.6f, 7.4f)); Hour(12f);
                    player.SetOn(false); Frames(240);
                    Look("radio-off", new Vector3(-2.2f, 1.6f, 7.4f));
                });
            }
            finally { player.SetOn(on); (player.Volume, player.Tuning) = (volume, tuning); engine.Camera.ShotPose = null; Far(); ParkMouse(); }
        });

        // The player's hands at every job: held up on the menu's Hands page, a finger on the power button and
        // the radio, a knob turned, the ring held by either hand, and pushing the cube apart and together.
        shots.Scene("hands", () =>
        {
            Hands hands = engine.Hands;
            void Hold(string name, Action ask) { for (int i = 0; i < 40; i++) { ask(); Frames(1); } HandShot(name, ask); }
            try
            {
                ParkMouse();
                // the menu's Hands page: rainbow colors, Groening yellow, skin tones from light to deep, vitiligo
                void Page(string name, HandColoring coloring, float hue = Hands.StartHue, float depth = 0.5f, float undertone = 0.2f, float vitiligo = 0f, int focusAt = -1)
                {
                    (hands.Coloring, hands.Hue, hands.SkinDepth, hands.SkinUndertone, hands.Vitiligo) = (coloring, hue, depth, undertone, vitiligo);
                    engine.Menu.ShowPageForShot(engine, "Hands", focusAt);
                    Frames(name == "blue" ? 40 : 2);
                    shots.Picture($"hands-page-{name}");
                }
                Page("blue", HandColoring.Rainbow);
                Page("red", HandColoring.Rainbow, hue: 0f);
                Page("yellow", HandColoring.Yellow);
                Page("skin-light", HandColoring.Skin, depth: 0.08f, undertone: 0.45f);
                Page("skin-tan", HandColoring.Skin, depth: 0.38f, undertone: 0.12f);
                Page("skin-brown", HandColoring.Skin, depth: 0.62f, undertone: 0.25f);
                Page("skin-deep", HandColoring.Skin, depth: 0.85f, undertone: 0.4f, focusAt: 0);
                Page("vitiligo-brown", HandColoring.Skin, depth: 0.66f, undertone: 0.25f, vitiligo: 0.55f);
                Page("vitiligo-tan", HandColoring.Skin, depth: 0.36f, undertone: 0.2f, vitiligo: 0.55f);
                Page("vitiligo-little", HandColoring.Skin, depth: 0.66f, undertone: 0.25f, vitiligo: 0.2f);
                Page("vitiligo-most", HandColoring.Skin, depth: 0.66f, undertone: 0.25f, vitiligo: 1f, focusAt: 1);
                Page("vitiligo-blue", HandColoring.Rainbow, vitiligo: 0.55f);
                HandsPageByHand(hands);
                (hands.Coloring, hands.Vitiligo) = (HandColoring.Rainbow, 0f);
                engine.Menu.ShowPageForShot(engine, "Settings");
                shots.Picture("hands-settings-button");
                engine.Radio.OnAtStart = true;
                Frames(1);
                shots.Picture("settings-radio-on");
                engine.Radio.OnAtStart = false;
                engine.Menu.HideForShot(engine);
                Advance(3f);

                Vector3 rocker = engine.Rocker.FacePoint(BoxScene.Store, out Vector3 rockerUp);
                Hold("rocker", () => hands.Press(HandSide.Right, rocker, rockerUp, pushed: true));
                Advance(3f);
                Vector3 power = ControlDeck.PowerFace(out Vector3 up);
                Hold("press", () => hands.Press(HandSide.Right, power, up, pushed: true));
                Advance(3f);
                (Vector3 knob, Vector3 front) = engine.Radio.KnobForShot();
                Hold("knob", () => hands.GripKnob(HandSide.Right, knob, front, gripping: true, twist: 0.5f));
                Advance(3f);
                Hold("ring-right", () => hands.HoldRing(HandSide.Right, engine.View, 0f));
                Advance(3f);
                Hold("ring-left", () => hands.HoldRing(HandSide.Left, engine.View, 0f));
                Advance(3f);
                Hold("push-apart", () => hands.Spread(0.5f, closing: false));
                Hold("press-together", () => hands.Spread(0.4f, closing: true));
                Advance(3f);
            }
            finally { (hands.Coloring, hands.Hue, hands.Vitiligo) = (HandColoring.Rainbow, Hands.StartHue, 0f); engine.Menu.HideForShot(engine); }
        });

        // Last: the answers to a click (ClickNotes.cs), each brought up by a real click, at normal and at the largest text size.
        // Fails if one does not show or its card leaves the window.
        shots.Scene("click-notes", () =>
        {
            List<int> feathersBefore = engine.Feathers.ToSave();
            float barley = engine.Bucket.BagSupply[SeedType.BlueBarley];
            // The rocks and feeders scenes above leave none of either
            if (World.Instance.GetAllEntities<Rock>().Count == 0) Rock.PlaceNew(World.Instance);
            Rock rock = World.Instance.GetAllEntities<Rock>().OrderByDescending(r => r.Radius).First();
            if (!World.Instance.GetAllEntities<Feeder>().Any(f => f.Style == FeederStyle.Tray))
                PlaceFeeder(FeederStyle.Tray, ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for a feeder"), SeedType.Millet);
            void Shows(string part, string picture)
            {
                Frames(2);
                if (ClickNotes.Showing?.Contains(part) != true) throw new InvalidOperationException($"\"{part}\" did not show (showing: {ClickNotes.Showing ?? "nothing"})");
                Rectangle card = ClickNotes.Card;
                if (card.X < 0f || card.Y < 0f || card.X + card.Width > UiSpace.ScreenWidth || card.Y + card.Height > UiSpace.ScreenHeight)
                    throw new InvalidOperationException($"\"{part}\" runs off the window");
                shots.Picture(picture);
                ClickNotes.Clear();
            }
            void PointAt(Vector3 world)
            {
                Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(world)), engine.Camera.HologramCamera);
                Input.SetMousePosition((int)at.X, (int)at.Y);
                Frames(3);
            }
            try
            {
                foreach (string size in new[] { "", "-large", "-large-720" })
                {
                    if (size != "") TextSize.Set(TextSize.Steps[^1]);
                    if (size == "-large-720") Raylib.SetWindowSize(1280, 720);    // the starting window, where room is tightest
                    ParkMouse();
                    engine.SelectedBird = null;
                    engine.SelectedFeeder = null;
                    engine.View.JumpTo(home);
                    engine.Bucket.Bucket.Take(100f);
                    engine.Bucket.BagSupply[SeedType.BlueBarley] = 0f;
                    Frames(5);

                    PointAt(Terrain.OnGround(new Vector3(home.X, 0f, home.Y)));
                    ((ScriptedInput)Input.Source).Hold(MouseButton.Right);
                    Shows("bucket is empty", "click-notes-empty" + size);
                    ((ScriptedInput)Input.Source).Release(MouseButton.Right);
                    Frames(20);

                    Hover(engine.TipAreas.First(area => area.Key == Glossary.SeedKey(SeedType.BlueBarley)).Area);
                    Click();
                    Frames(20);    // the bag's tip is open by now: the card must stay clear of it
                    Shows("bag is empty", "click-notes-bag" + size);
                    ParkMouse();
                    engine.Tips.Close();
                    Frames(5);

                    // A feeder picked up, tried on a rock, and set back where it stood
                    Feeder tray = World.Instance.GetAllEntities<Feeder>().First(f => f.Style == FeederStyle.Tray);
                    Vector3 stood = tray.Position;
                    engine.Placer.PickUp(tray);
                    ClickNotes.Clear();
                    engine.View.JumpTo(rock.Flat);
                    PointAt(rock.Position);
                    Click();
                    Shows("Too close to a rock", "click-notes-rock" + size);
                    ParkMouse();
                    if (!engine.Placer.TryPlace(stood)) throw new InvalidOperationException("the feeder did not go back where it stood");

                    // Buy with no feathers
                    engine.Feathers.Restore(new List<int> { -1, -1, -1 }, null);
                    engine.Mode.SwitchTo(BoxScene.Store);
                    engine.View.Yaw = MathF.PI;
                    FramesUntil(() => engine.Mode.InStore && !engine.Mode.IsSwitching, 300, "the switch to the store");
                    ClickItem(engine.Store.Stock.First(item => item.IsFeeder && item.OnShelf));
                    Rectangle buy = engine.Tag.BuyButton;
                    Input.SetMousePosition((int)(buy.X + buy.Width / 2f), (int)(buy.Y + buy.Height / 2f));
                    Frames(2);
                    Click();
                    Shows("Not enough feathers", "click-notes-store" + size);
                    engine.Store.SelectedItem = null;
                    engine.Mode.SwitchTo(BoxScene.Birds);
                    FramesUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 300, "the switch back to the birds");
                }
            }
            finally
            {
                TextSize.Set(1f);
                Stage(engine);    // back to the shooting window size
                ClickNotes.Clear();
                engine.Store.SelectedItem = null;
                engine.Feathers.Restore(feathersBefore, null);
                engine.Bucket.BagSupply[SeedType.BlueBarley] = barley;
                engine.Mode.SwitchTo(BoxScene.Birds);
                ParkMouse();
            }
        });

        // The lure jar's tag, short of its price and with enough for it (a mix of both kinds).
        shots.Scene("lure-tag", () =>
        {
            List<int> feathersBefore = engine.Feathers.ToSave();
            try
            {
                engine.Mode.SwitchTo(BoxScene.Store);
                engine.View.Yaw = MathF.PI;
                FramesUntil(() => engine.Mode.InStore && !engine.Mode.IsSwitching, 300, "the switch to the store");
                foreach ((string name, int common, int uncommon) in new[] { ("short", 14, 7), ("enough", 34, 19) })
                {
                    engine.Feathers.Restore(new List<int> { common, uncommon, -1 }, null);
                    engine.Store.SelectedItem = null;
                    Frames(2);    // the shelves rebuild for the new feathers
                    ClickItem(engine.Store.Stock.First(item => item.Kind == ItemKind.Jar && item.PaidWith == null));
                    ParkMouse();
                    shots.Picture($"lure-tag-{name}");
                }
            }
            finally
            {
                engine.Store.SelectedItem = null;
                engine.Feathers.Restore(feathersBefore, null);
                engine.Mode.SwitchTo(BoxScene.Birds);
                FramesUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 300, "the switch back to the birds");
                ParkMouse();
            }
        });

        // The room as a new world opens: facing south (every other picture faces north).
        shots.Scene("new-world", () =>
        {
            engine.View.Yaw = ViewWindow.NewWorldYaw;
            Far();
            ParkMouse();
            shots.Picture("new-world");
            engine.View.Yaw = 0f;
        });

        shots.Scene("reactions", ReactionScene);
        shots.Scene("hawk-few", () => HawkOverFewBirds(run));
        shots.Scene("after-meal", () => PerchAfterMeal(run));
        shots.Scene("hologram-key", HologramKey);
    }

    // A meal at a pile, a tray and a tube, one bird each, and the flight up to a rock after it (BirdMover.TryPerchAfterMeal, made
    // certain here): just off, halfway, sitting and back down. Fails when a bird doesn't go, jumps on the way, freezes in the
    // air when frightened there, moves its home or doesn't come down again. Last, as it empties its patch of garden.
    private static void PerchAfterMeal(ToolRun run)
    {
        const float MostStep = 0.45f;    // the most a bird may move in one frame
        Vector2 spot = ClearGround(4.5f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the meal");
        float cover = engine.Weather.FairCover, chance = SimTuning.Now.MealPerchChance;
        bool drops = SimTuning.Now.NaturalDrops;
        void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }
        void Clear(Func<Entity, bool> which)
        {
            foreach (Entity thing in World.Instance.Entities.Where(which).ToList()) World.Instance.RemoveEntity(thing);
            World.Instance.FlushChanges();
        }
        // A small rock touching the big one, on the side of the bird's home: whichever way it faces up there, it must come down
        // clear of the corner between them (birds used to get stuck there, walking into the stone until they left hungry).
        void ComeDownBesideTwoRocks()
        {
            Clear(e => e is Bird);
            Rock big = World.Instance.GetAllEntities<Rock>().Single();
            Rock small = new(new Vector3(big.Position.X - big.Radius - 0.45f, 0f, big.Position.Z), 0.45f, 7);
            World.Instance.AddEntity(small);
            Bird bird = new Bird(Species.Emberwing, "") { Quiet = true, State = BirdState.Wandering };
            bird.EatUp();
            World.Instance.AddEntity(bird);
            World.Instance.FlushChanges();
            float closest = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                float x = big.Position.X, z = big.Position.Z + big.Radius + 0.5f;
                bird.Position = new Vector3(x, bird.StandY(x, z), z);
                bird.SetHome(big.Position + new Vector3(-5f, 0f, 0f));
                bird.Mover.StartRoost();
                for (int step = 0; step < 600 && !bird.Mover.IsSittingUp; step++) bird.Mover.UpdateWalking(Step);
                bird.Mover.EndRoost();
                for (int step = 0; step < 600 && (bird.Mover.IsPerched || bird.Mover.Flitting); step++)
                {
                    if (bird.Mover.IsPerched) bird.Heading = i * MathF.Tau / 12f;
                    bird.Mover.UpdateWalking(Step);
                }
                Must(!bird.IsFlying, "the bird did not come down beside two rocks");
                closest = MathF.Min(closest, MathF.Max(MathEx.FlatDistance(bird.Position, small.Position) - small.Radius, MathEx.FlatDistance(bird.Position, big.Position) - big.Radius));
            }
            run.Report.Line("After a meal", $"coming down beside two rocks, 12 ways: never nearer than {closest:0.00} to both");
            Must(closest > 0.7f, $"a bird came down in the corner between two rocks, {closest:0.00} from both");
        }

        try
        {
            FairCover(0f);
            Hour(12f);
            (SimTuning.Now.MealPerchChance, SimTuning.Now.NaturalDrops) = (1f, false);
            engine.View.JumpTo(spot);
            engine.View.Zoom = 1.8f;
            Close();
            Clear(e => e is Bird or Rock or Food { Feeder: null });
            World.Instance.AddEntity(new Rock(new Vector3(spot.X + 1.4f, 0f, spot.Y - 0.9f), 1.1f, 11));
            World.Instance.FlushChanges();

            Bare(() =>
            {
                Close();
                foreach ((string from, Species kind) in new[] { ("ground", Species.DuskDove), ("tray", Species.Emberwing), ("tube", Species.Gildfinch) })
                {
                    Clear(e => e is Bird or Food { Feeder: null });
                    Bird first = new Bird(kind, kind.Name);
                    first.UseLook(kind.Looks[0]);
                    BirdSave save = first.ToSave();
                    (save.Hunger, save.Thirst, save.Rest) = (1f, 1f, 1f);
                    save.Traits = new();
                    Bird bird = Bird.FromSave(save);
                    bird.Quiet = true;
                    Vector2 table = spot + new Vector2(-1.7f, 0.9f);
                    if (from == "ground") World.Instance.AddEntity(new Food(Terrain.OnGround(new Vector3(table.X, 0f, table.Y)), new() { [bird.FavoriteSeed] = 6f }));
                    else PlaceFeeder(from == "tray" ? FeederStyle.Tray : FeederStyle.Tube, table, bird.FavoriteSeed);
                    Clear(e => e is Bird);
                    bird.Position = new Vector3(table.X + 1.1f, bird.StandY(table.X + 1.1f, table.Y + 0.6f), table.Y + 0.6f);
                    (bird.State, bird.Heading) = (BirdState.Wandering, 0.5f);
                    bird.ArriveHungry();
                    World.Instance.AddEntity(bird);
                    World.Instance.FlushChanges();

                    AdvanceUntil(() => bird.State == BirdState.Eating, 60f, $"the meal at the {from}");
                    AdvanceUntil(() => bird.State != BirdState.Eating, 120f, $"the end of the meal at the {from}");
                    Must(bird.Mover.IsPerched && bird.Mover.Flitting, $"a full bird did not set off for the rock from the {from}");
                    Vector3 start = bird.Position, homeBefore = bird.Home;
                    float most = 0f, seconds = 0f;
                    Vector3 last = start;
                    void Watch() { most = MathF.Max(most, Vector3.Distance(last, bird.Position)); last = bird.Position; seconds += Step; }
                    void Picture(string name) { engine.Paused = true; shots.Picture($"after-meal-{from}-{name}"); engine.Paused = false; }
                    float Flown() => MathEx.FlatDistance(start, bird.Position) / MathEx.FlatDistance(start, bird.Mover.PerchRock!.Position);

                    FramesUntil(() => { Watch(); return Flown() > 0.12f; }, 200, "the take-off"); Picture("off");
                    FramesUntil(() => { Watch(); return Flown() > 0.45f; }, 200, "the flight"); Picture("halfway");
                    if (from == "ground")
                    {
                        bird.Freeze(0.5f);
                        Vector3 at = bird.Position;
                        Frames(5);
                        Must(bird.Position != at, "a frightened bird hung still in the air");
                    }
                    last = bird.Position;
                    FramesUntil(() => { Watch(); return bird.Mover.IsSittingUp; }, 300, "the landing on the rock");
                    Must(most < MostStep, $"a bird moved {most:0.00} in one frame on its way up");
                    Frames(120); Picture("sitting");
                    Must(bird.Home == homeBefore && MathEx.FlatDistance(bird.Home, start) < 0.5f, "its home did not stay where it ate");
                    AdvanceUntil(() => !bird.IsFlying, 60f, "the bird coming down");
                    Must(!bird.Mover.IsPerched, "the bird is still up on the rock");
                    if (from == "ground") Picture("down");
                    run.Report.Line("After a meal", $"from the {from}: {MathEx.FlatDistance(start, last):0.0} away, {seconds:0.0} s up, most in one frame {most:0.00}");
                    Clear(e => e is Bird or Feeder || e is Food);
                }
                ComeDownBesideTwoRocks();
            });
        }
        finally
        {
            engine.Paused = false;
            (SimTuning.Now.MealPerchChance, SimTuning.Now.NaturalDrops) = (chance, drops);
            Clear(e => e is Bird);
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            FairCover(cover);
            Far();
        }
    }

    // The things birds do for a reason (Bird.Acts.cs), each brought about the way the game does: regulars flying in, the
    // hawk's fright and a real thunderclap, and favorite seed poured beside a hungry bird. Fails when one doesn't happen,
    // when a heart shows that shouldn't, or when a frightened bird moves.
    private static void ReactionScene()
    {
        Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
        float cover = engine.Weather.FairCover;
        List<Bird> cast = new();
        void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }

        // A bird of this kind that has come this often, there now or (flying) on its way down to its place in the row
        Bird Add(Species kind, float x, int visits, bool flying)
        {
            Bird first = new Bird(kind, kind.Name);
            first.UseLook(kind.Looks[0]);
            BirdSave save = first.ToSave();
            (save.Visits, save.Hunger, save.Thirst, save.Rest) = (flying ? visits - 1 : visits, 1f, 1f, 1f);
            save.Traits = new();
            Bird bird = Bird.FromSave(save);
            if (flying) bird.StartNewVisit();
            bird.Quiet = true;
            Vector3 at = new(spot.X + x, 0f, spot.Y + 0.2f);
            at.Y = bird.StandY(at.X, at.Z);
            (bird.Position, bird.FlightTarget) = (flying ? at + new Vector3(0f, 1.5f, -1.5f) : at, at);
            bird.ArrivingByAir = flying;
            bird.State = flying ? BirdState.Arriving : BirdState.Wandering;
            bird.Heading = 0.5f;
            World.Instance.AddEntity(bird);
            cast.Add(bird);
            return bird;
        }
        void ClearBirds()
        {
            foreach (Bird bird in World.Instance.GetAllEntities<Bird>().ToList()) World.Instance.RemoveEntity(bird);
            cast.Clear();
            World.Instance.FlushChanges();
        }
        // Draws as it goes, since the birds' movements only run on drawn frames
        void Until(Func<bool> done, string what) => FramesUntil(done, 300, what);

        // Any picture from here on holds still while it settles
        void Take(string name) { engine.Paused = true; shots.Picture(name); engine.Paused = false; }

        try
        {
            FairCover(0f);
            engine.View.Zoom = BirdZoom * 0.75f;
            engine.View.JumpTo(spot);
            Close();
            Bare(() =>
            {
                Close();
                ClearBirds();
                Bird newcomer = Add(Species.Gildfinch, -1.05f, 1, flying: false);
                Bird regular = Add(Species.Emberwing, 0f, 2, flying: true);
                Bird friend = Add(Species.DuskDove, 1.05f, 20, flying: true);
                Until(() => regular.Pose == BirdPose.Greet && friend.Pose == BirdPose.Greet && friend.PosePhase > 0.3f, "the regulars' greeting");
                Must(friend.Mark == BirdMark.Heart && regular.Mark == BirdMark.None, "only the old friend's greeting has a heart");
                Must(newcomer.Pose != BirdPose.Greet, "a new bird greeted like a regular");
                Take("reactions-greeting");
                Until(() => friend.PosePhase is > 0.68f and < 0.74f || friend.Pose != BirdPose.Greet, "the tail flick");
                Take("reactions-greeting-tail");
                Until(() => regular.Pose != BirdPose.Greet && friend.Pose != BirdPose.Greet, "the greeting ending");

                ClearBirds();
                foreach ((Species kind, float x) in new[] { (Species.Emberwing, -1.05f), (Species.DuskDove, 0f), (Species.Gildfinch, 1.05f) }) Add(kind, x, 1, flying: false);
                Frames(1);
                engine.Paused = true;
                foreach (Bird bird in cast) (bird.Pose, bird.Heading) = (BirdPose.Idle, 0.5f);
                Frames(20); shots.Picture("reactions-calm");
                engine.Paused = false;
                foreach (Bird bird in cast) bird.Freeze(3f);
                List<Vector3> stood = cast.Select(b => b.Position).ToList();
                Frames(20);
                Must(cast.All(b => b.Pose == BirdPose.Fright), "a frozen bird is not in its fright pose");
                Take("reactions-fright");
                Until(() => cast.All(b => b.Pose == BirdPose.Relief && b.PosePhase > 0.25f), "the shake after the fright");
                Must(cast.Select(b => b.Position).SequenceEqual(stood), "a bird moved during its fright");
                Take("reactions-relief");
                Until(() => cast.All(b => b.Pose != BirdPose.Relief), "the birds settling");

                engine.Weather.StrikeNow(close: true);
                Until(() => cast.Any(b => b.Pose == BirdPose.Fright), "a thunderclap frightening a bird");

                ClearBirds();
                Bird eater = Add(Species.Emberwing, 0f, 1, flying: false);
                engine.FoodSpawner.ThrowFood(eater.Position + new Vector3(0.7f, 0f, 0.5f), eater.Position.Y + 2f, new() { [eater.FavoriteSeed] = 2f });
                Frames(40);    // it lands first, or a hungry bird may set off for some older pile
                eater.ArriveHungry();
                FramesUntil(() => eater.Mark != BirdMark.None, 900, $"the first bite of {eater.FavoriteSeed}");
                Must(eater.Mark == BirdMark.Heart, "its favorite seed brought no heart");
                Until(() => eater.Pose == BirdPose.Delight && eater.PosePhase > 0.1f, "the happy hop");
                Take("reactions-delight-hop");
                Until(() => eater.PosePhase > 0.62f, "the tail wag");
                Must(eater.Pose == BirdPose.Delight, "the wiggle was cut short");
                Take("reactions-delight-wag");
                Until(() => eater.Pose != BirdPose.Delight, "the wiggle ending");
            });
        }
        finally
        {
            engine.Paused = false;
            ClearBirds();
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            FairCover(cover);
            Far();
        }
    }

    // The Hawk's Shadow started the way the Tab button does it, over a nearly empty garden: two Faint-hearted birds, the kind
    // that scatters. Fails when either shows no fright, gives no call where it stands, or when nobody stays to shake itself out.
    private static void HawkOverFewBirds(ToolRun run)
    {
        Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
        float cover = engine.Weather.FairCover;
        List<Bird> cast = new();
        HashSet<int> frightened = new(), called = new(), shook = new(), left = new();
        void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }
        void ClearBirds()
        {
            foreach (Bird bird in World.Instance.GetAllEntities<Bird>().ToList()) World.Instance.RemoveEntity(bird);
            World.Instance.FlushChanges();
        }
        // Notes what each bird shows this frame
        void Watch()
        {
            foreach (Bird bird in cast)
            {
                if (bird.Pose == BirdPose.Fright && frightened.Add(bird.EntityID) && Sounds.AlarmNearby(bird.Position)) called.Add(bird.EntityID);
                if (bird.Pose == BirdPose.Relief) shook.Add(bird.EntityID);
                if (bird.State == BirdState.Leaving) left.Add(bird.EntityID);
            }
        }

        try
        {
            FairCover(0f);
            Hour(12f);
            engine.View.Zoom = 1f;    // wide enough that the birds are still in view when the shadow gets there
            engine.View.JumpTo(spot);
            Close();
            Bare(() =>
            {
                Close();
                ClearBirds();
                foreach ((Species kind, float x) in new[] { (Species.Emberwing, -0.7f), (Species.DuskDove, 0.7f) })
                {
                    Bird first = new Bird(kind, $"Timid {kind.Name}");
                    first.UseLook(kind.Looks[0]);
                    BirdSave save = first.ToSave();
                    (save.Visits, save.Hunger, save.Thirst, save.Rest) = (1, 1f, 1f, 1f);
                    save.Traits = new() { Trait.FaintHearted };
                    Bird bird = Bird.FromSave(save);
                    Must(bird.Personality.Contains(Trait.FaintHearted), "the bird is not Faint-hearted");
                    bird.Position = new Vector3(spot.X + x, bird.StandY(spot.X + x, spot.Y), spot.Y);
                    (bird.State, bird.Heading) = (BirdState.Wandering, 0.5f);
                    World.Instance.AddEntity(bird);
                    cast.Add(bird);
                }
                World.Instance.FlushChanges();

                engine.Story.Fire("hawk");
                Must(engine.Story.Running is HawkShadow, "the hawk would not fire");
                bool pictured = false, overhead = false;
                FramesUntil(() =>
                {
                    Watch();
                    if (!overhead && HawkShadow.Active is HawkShadow h && Vector2.Distance(h.Position, engine.View.Center) < 1f)
                    {
                        overhead = true;
                        engine.Paused = true; shots.Picture("hawk-few-overhead"); engine.Paused = false;
                    }
                    if (!pictured && frightened.Count == cast.Count)
                    {
                        pictured = true;
                        engine.Paused = true; shots.Picture("hawk-few-fright"); engine.Paused = false;
                    }
                    return HawkShadow.Active == null && cast.All(b => !b.Frozen && b.Pose != BirdPose.Relief);
                }, 2400, "the shadow passing");
                run.Report.Line("Hawk over two timid birds", $"{frightened.Count} frightened, {called.Count} within a call, {shook.Count} shook, {left.Count} fled");
                Must(frightened.Count == cast.Count, $"only {frightened.Count} of {cast.Count} birds looked frightened");
                Must(called.Count == cast.Count, "a bird took fright without a call");
                Must(shook.Count > 0, "no bird stayed to shake itself out");
                Must(left.Count > 0, "a Faint-hearted bird did not scatter");
                AdvanceUntil(() => engine.Story.Running == null, 300f, "the scattered bird coming back");
            });
        }
        finally
        {
            engine.Paused = false;
            ClearBirds();
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            FairCover(cover);
            Far();
        }
    }

    // V in and out of the Hologram View, with the mouse nowhere near the cube. Fails when the key does nothing, or when it
    // works where it shouldn't: while typing a name, behind the Esc menu, in the shop, or with the box switched off.
    private static void HologramKey()
    {
        ScriptedInput script = (ScriptedInput)Input.Source;
        void V() { script.Hold(KeyboardKey.V); Frames(1); script.Release(KeyboardKey.V); Frames(2); }
        void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException("the V key: " + what); }
        void Flip(BoxScene to) { engine.Mode.SwitchTo(to); FramesUntil(() => engine.Mode.Showing == to && !engine.Mode.IsSwitching, 300, "switch"); Frames(60); }

        ParkMouse();
        Frames(2);
        V();
        Must(engine.Camera.InHologramView, "did not go in");
        FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
        shots.Picture("hologram-key-in");
        V();
        Must(!engine.Camera.InHologramView, "did not come back out");
        FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
        shots.Picture("hologram-key-out");

        // A bird of its own: the scenes before it may have left the garden empty
        Bird bird = new Bird(Species.Emberwing, "Typed Name");
        bird.Position = new Vector3(home.X, bird.StandY(home.X, home.Y), home.Y);
        World.Instance.AddEntity(bird);
        World.Instance.FlushChanges();
        engine.SelectedBird = bird;
        Frames(3);
        Hover(engine.Hud.NameForShot);
        Click();
        Must(engine.Hud.IsEditingName, "the bird's name did not open for typing");
        V();
        Must(!engine.Camera.InHologramView, "went in while a name was being typed");
        script.Hold(KeyboardKey.Escape); Frames(1); script.Release(KeyboardKey.Escape); Frames(2);
        engine.SelectedBird = null;
        World.Instance.RemoveEntity(bird);
        World.Instance.FlushChanges();
        ParkMouse();
        Frames(2);

        engine.Menu.ShowPageForShot(engine, "Main");
        V();
        Must(!engine.Camera.InHologramView, "went in behind the Esc menu");
        engine.Menu.HideForShot(engine);
        Flip(BoxScene.Store);
        V();
        Must(!engine.Camera.InHologramView, "went in while the shop was showing");
        Flip(BoxScene.Birds);
        engine.Projector.Toggle();
        Frames(300);
        V();
        Must(!engine.Camera.InHologramView, "went in with the box off");
        engine.Projector.Toggle();
        Frames(300);
    }

    // The Hands page with real clicks and keys: the wheel picked by mouse and by arrows, the vitiligo slider, and Esc letting
    // go of the wheel before it leaves the page. Fails when one of them does nothing.
    private static void HandsPageByHand(Hands hands)
    {
        GameEngine engine = GameEngine.Instance;
        ScriptedInput script = (ScriptedInput)Input.Source;
        void Key(KeyboardKey key) { script.Hold(key); Frames(1); script.Release(key); Frames(2); }
        void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException("the Hands page: " + what); }

        (hands.Coloring, hands.SkinDepth, hands.SkinUndertone, hands.Vitiligo) = (HandColoring.Skin, 0.2f, 0.5f, 0f);
        engine.Menu.ShowPageForShot(engine, "Hands");
        Frames(2);
        (Vector2 center, float radius) = engine.Menu.WheelForShot;
        Input.SetMousePosition((int)(center.X + radius * 0.6f), (int)center.Y);
        Frames(1);
        Click();
        Must(MathF.Abs(hands.SkinDepth - 0.6f) < 0.03f && MathF.Abs(hands.SkinUndertone - 0.25f) < 0.02f, "a click on the wheel did not pick its tone");
        ParkMouse();
        Frames(2);

        engine.Menu.ShowPageForShot(engine, "Hands", 0);
        Key(KeyboardKey.Enter);
        Key(KeyboardKey.Right);
        Must(hands.SkinDepth > 0.61f, "the arrows did not move the held wheel");
        Key(KeyboardKey.Escape);
        Must(engine.Menu.ShowingHands, "Esc left the page instead of letting go of the wheel");
        Key(KeyboardKey.Down);
        float depth = hands.SkinDepth;
        Key(KeyboardKey.Right);
        Must(hands.Vitiligo > 0f && hands.SkinDepth == depth, "the arrows did not move the vitiligo slider");
        Key(KeyboardKey.Down);
        Key(KeyboardKey.Enter);
        Must(hands.Coloring == HandColoring.Rainbow, "Enter did not pick Rainbow");
        Key(KeyboardKey.Escape);
        Must(engine.Menu.IsOpen && !engine.Menu.ShowingHands, "Esc did not go back to Settings");
    }

    // A picture with the hands still asked for in the settling frames, so they don't let go (their linger outlasts it).
    private static void HandShot(string name, Action ask)
    {
        ask();
        shots.Picture($"hands-{name}");
    }
}
