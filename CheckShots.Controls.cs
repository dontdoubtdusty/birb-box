using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// The check pictures of what you use, a partial class with CheckShots.cs: the control deck, the hands, notes beside the pointer,
// the lure's price tag, and the room as a new world opens. The last to run, in this order; new scenes go at the end.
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
            });
            }
            finally { engine.Camera.ShotPose = null; Far(); }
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
