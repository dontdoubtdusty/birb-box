using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// Claude's eyes in the real game (--run shots [--scenes a,b], Check Shots.bat): a throwaway world (never saved,
// default settings, no sound) set up as the garden, then the scenes below, each saved as <out>/<name>.png for the
// kit's shot-diff.js to compare (../claude/kit/tools/README.md, "Shots"). Each scene puts things back as it found
// them, so any one can run alone. A change that alters the look adds a scene here if none shows it.
public static partial class CheckShots
{
    private const float BirdZoom = 3f;                      // how far the view leans in for one bird
    private const float PourZoom = 1.5f;                      // leaned in on a pour, with the bucket's lip still in the picture

    // The garden, then every scene asked for.
    public static void Run(GameEngine e, ToolRun run)
    {
        Begin(e, run);
        if (!shots.Always("garden set-up", Garden)) { shots.Finish(); return; }

        // The room as the player sees it at noon: the cube, the deck, the radio, every panel.
        shots.Scene("room", () => { Far(); ParkMouse(); shots.Picture("room"); });

        // The loading screen with its coin held still, and fading off the room (tool runs never show it on their own).
        shots.Scene("loading", () =>
        {
            Far();
            ParkMouse();
            LoadingScreen.Open();
            shots.Picture("loading");
            LoadingScreen.FadeOut();
            Frames(4);
            shots.Picture("loading-fade");
            LoadingScreen.Close();
        });

        // The game's name in front of the window, the cube off: up while only the mouse moves, gone for good after the power button.
        shots.Scene("title", () =>
        {
            void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException("the floating title: " + what); }
            Far();
            ParkMouse();
            engine.Projector.Toggle();
            Frames(300);
            engine.Title.Show();
            Frames(120);
            shots.Picture("title");
            Vector2 button = Raylib.GetWorldToScreen(ControlDeck.PowerFace(out _), engine.Camera.Camera);
            Input.SetMousePosition((int)button.X, (int)button.Y);
            Frames(30);
            Must(engine.Title.IsUp, "it left when the mouse only moved");
            Click();
            Must(engine.Projector.IsOn, "the click missed the power button");
            Frames(4);
            shots.Picture("title-leaving");
            Frames(300);
            Must(!engine.Title.IsUp, "it stayed after a click");
            Click();
            ParkMouse();
            Frames(300);
            Must(!engine.Projector.IsOn && !engine.Title.IsUp, "it came back when the cube was switched off");
            shots.Picture("title-off-again");
            engine.Projector.Toggle();
            Frames(300);
        });

        // The view out of the cabin window: one planet of each kind, and a big one cut off by the frame.
        shots.Scene("planets", () =>
        {
            Far();
            ParkMouse();
            SpaceView space = engine.Renderer.Backdrop.Space;
            void Hang(string name, PlanetLook look) { space.Show(look); Frames(1); shots.Picture(name); }
            Hang("planet-gas", PlanetLook.Roll(new Random(3), PlanetKind.Gas, 0, false));
            Hang("planet-rock", PlanetLook.Roll(new Random(103), PlanetKind.Rock, 0));
            Hang("planet-rock-near", PlanetLook.Roll(new Random(105), PlanetKind.Rock, 2));
            Hang("planet-ice", PlanetLook.Roll(new Random(203), PlanetKind.Ice, 0));
            Hang("planet-haze", PlanetLook.Roll(new Random(305), PlanetKind.Haze, 2));
            space.Show(PlanetLook.ForTools());
            Frames(1);
        });

        // The garden leaned in over the cube, without the panels.
        shots.Scene("garden", () =>
        {
            Bare(() => { Close(); Frames(10); shots.Picture("garden"); });
        });

        // One bird close up, its card showing.
        shots.Scene("bird", () =>
        {
            Bird bird = NearestBird(home) ?? throw new InvalidOperationException("no bird about");
            engine.SelectedBird = bird;
            engine.View.Zoom = BirdZoom;
            engine.JumpToBird(bird);
            Close();
            Frames(10);
            ParkMouse();
            shots.Picture("bird");
            engine.SelectedBird = null;
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();
        });

        // Eight hungry birds at one pile of seed, every few seconds: none may stand inside another (measured by --run crowd).
        shots.Scene("crowd", () =>
        {
            Bare(() =>
            {
                Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the crowd");
                Vector3 middle = Terrain.OnGround(new Vector3(spot.X, 0f, spot.Y));
                CrowdRun.Gather(middle);
                engine.View.JumpTo(spot);
                engine.View.Zoom = 1.6f;
                Close();
                for (int i = 1; i <= 6; i++)
                {
                    CrowdRun.TopUp(middle, 0.5f);
                    foreach (Bird bird in World.Instance.GetAllEntities<Bird>()) bird.ArriveHungry();    // so the crowd stays
                    Advance(2f);
                    shots.Picture($"crowd-{i}");
                }
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                Far();
            });
        });

        // Standing in the garden by the feeders.
        shots.Scene("hologram", () =>
        {
            Bare(() =>
            {
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.3f;
                Advance(8f);    // the hands drop away and the chat lines fade
                shots.Picture("hologram");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            });
        });

        // The garden at night.
        shots.Scene("night", () =>
        {
            Bare(() => { Close(); Hour(23f); Advance(3f); shots.Picture("night"); Hour(12f); });
        });

        // The garden in full rain.
        shots.Scene("rain", () =>
        {
            Bare(() => { Close(); Rain(1f); Advance(8f); shots.Picture("rain"); ClearSky(); });
        });

        // The colorblind aid (Esc > Accessibility) for each kind, and what each kind of eye sees without it.
        shots.Scene("colorblind", () =>
        {
            ParkMouse();
            foreach (ColorVision vision in new[] { ColorVision.Protanopia, ColorVision.Deuteranopia, ColorVision.Tritanopia })
            {
                ColorFilter.Vision = vision;
                string kind = vision.ToString().ToLowerInvariant();
                ColorFilter.Mode = ColorFilterMode.See;
                shots.Picture($"see-{kind}");
                ColorFilter.Mode = ColorFilterMode.Aid;
                shots.Picture($"aid-{kind}");
            }
            ColorFilter.Vision = ColorVision.Normal;
        });

        // The largest text size: the room with every panel, a bird's card, the Tab tools panel (ImGui)
        // and the Esc menu's tallest pages, the
        // Settings page also in the game's starting window size (1280 x 720), where it is tightest.
        shots.Scene("text-size", () =>
        {
            TextSize.Set(TextSize.Steps[^1]);
            try
            {
                ParkMouse();
                shots.Picture("text-large-room");
                Bird bird = NearestBird(home) ?? throw new InvalidOperationException("no bird about");
                engine.SelectedBird = bird;
                Frames(5);
                shots.Picture("text-large-bird");
                engine.SelectedBird = null;
                engine.UI.ShowTools = true;    // the Tab tools panel (ImGui)
                Frames(5);
                shots.Picture("text-large-tools");
                engine.UI.ShowTools = false;
                foreach (string page in new[] { "Main", "Settings", "Accessibility", "Controls" })
                {
                    engine.Menu.ShowPageForShot(engine, page);
                    shots.Picture($"text-large-menu-{page.ToLowerInvariant()}");
                }
                Raylib.SetWindowSize(1280, 720);
                Frames(3);
                engine.Menu.ShowPageForShot(engine, "Settings");
                shots.Picture("text-large-menu-settings-720");
                engine.Hands.Coloring = HandColoring.Skin;
                engine.Menu.ShowPageForShot(engine, "Hands", 0);
                Frames(40);
                shots.Picture("text-large-menu-hands-720");
                engine.Hands.Coloring = HandColoring.Rainbow;
                engine.Menu.HideForShot(engine);
            }
            finally
            {
                engine.Menu.HideForShot(engine);
                engine.SelectedBird = null;
                engine.UI.ShowTools = false;
                TextSize.Set(1f);
                Stage(engine);    // back to the shooting window size
            }
        });

        // Feathers waiting out of view: diamonds on the world map (one of each tier's species in the garden).
        shots.Scene("map-feathers", () =>
        {
            List<Feather> dropped = new();
            try
            {
                Vector2 c = engine.View.Center;
                foreach ((Species species, int i) in Birds.All.Select((s, i) => (s, i)))
                {
                    float edge = engine.View.WorldHalfWidth + 2f;    // just outside the view square
                    Feather f = new Feather(new Vector3(c.X + edge + i * 1.5f, 1f, c.Y - edge + i * 2f), species);
                    World.Instance.AddEntity(f);
                    dropped.Add(f);
                }
                Frames(90);    // they drift down and land
                ParkMouse();
                shots.Picture("map-feathers");
            }
            finally { foreach (Feather f in dropped) f.Collect(); Frames(2); }
        });

        // The Esc menu worked by keyboard: the focus outline on a main-page button and on a Settings slider.
        shots.Scene("menu-keys", () =>
        {
            try
            {
                ParkMouse();
                engine.Menu.ShowPageForShot(engine, "Main", focusAt: 3);    // Settings
                Frames(2);
                shots.Picture("menu-keys-main");
                engine.Menu.ShowPageForShot(engine, "Settings", focusAt: 1);    // the Hologram hum slider
                Frames(2);
                shots.Picture("menu-keys-settings");
            }
            finally { engine.Menu.HideForShot(engine); }
        });

        // Nested tips on the bird card: a trait row's tip once it locks, then its scale's tip opened from the link in
        // it, then a third from a trait listed on the scale's tip.
        shots.Scene("tips", () =>
        {
            Bird bird = World.Instance.GetAllEntities<Bird>().FirstOrDefault(b => b.Personality.Count > 0) ?? throw new InvalidOperationException("no bird with a trait");
            try
            {
                engine.SelectedBird = bird;
                Frames(4);
                Trait first = Traits.Clean(bird.Personality)[0];
                Hover(engine.Hud.TraitRowsDrawn[0]);
                Frames(15);    // half a second: the lock bar half full
                shots.Picture("tips-opening");
                Frames(30);    // past the lock
                shots.Picture("tips-locked");

                HoverLink(Glossary.ScaleKey(Traits.Get(first).Scale));
                Frames(75);
                Trait? other = Traits.Stops(Traits.Get(first).Scale).FirstOrDefault(t => t != null && t != first);
                if (other is Trait next) { HoverLink(Glossary.TraitKey(next)); Frames(30); }
                shots.Picture("tips-nested");
            }
            finally
            {
                ParkMouse();
                engine.Tips.Close();
                engine.SelectedBird = null;
            }
        });

        // Tips from the rest of the bird card: the Food bar's tip, then the favorite seed from it, then that seed's
        // own tip with the kinds that eat it; and the Fond of line's seed tip on its own.
        shots.Scene("card-tips", () =>
        {
            Bird bird = World.Instance.GetAllEntities<Bird>().FirstOrDefault() ?? throw new InvalidOperationException("no bird");
            try
            {
                engine.SelectedBird = bird;
                Frames(4);
                Hover(engine.TipAreas.First(area => area.Key == "food").Area);
                Frames(45);
                HoverLink("favorite-seed");
                Frames(45);
                HoverLink(Glossary.SeedKey(bird.FavoriteSeed));
                Frames(45);
                shots.Picture("card-tips-food");

                ParkMouse();
                engine.Tips.Close();
                Frames(4);
                Hover(engine.TipAreas.First(area => area.Key.StartsWith("seed.")).Area);
                Frames(45);
                shots.Picture("card-tips-fond");
            }
            finally
            {
                ParkMouse();
                engine.Tips.Close();
                engine.SelectedBird = null;
            }
        });

        // Tips from the side columns and the feeder card: the weather row's tip and Rain from it, a feather dot's tip
        // and a species from it, a seed bag and an ATTRACTS row, then a feeder's name on its card.
        shots.Scene("side-tips", () =>
        {
            engine.Feathers.Add(FeatherTiers.All[0], 5);
            engine.Feathers.Add(FeatherTiers.All[1], 2);
            engine.Bucket.Bucket.Pour(SeedType.Corn, 10f);
            Frames(4);
            try
            {
                HoverArea("weather");
                HoverLink("rain");
                Frames(45);
                shots.Picture("side-tips-weather");

                HoverArea(Glossary.TierKey(FeatherTiers.All[0]));
                HoverLink(Glossary.SpeciesKey(Birds.All.First(species => species.Tier == 0 && species.CanAppear)));
                Frames(45);
                shots.Picture("side-tips-feather");

                HoverArea(Glossary.SeedKey(SeedType.Millet));
                shots.Picture("side-tips-bag");

                HoverArea(engine.TipAreas.First(area => area.Key.StartsWith("species.")).Key);
                shots.Picture("side-tips-attracts");

                Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for a feeder");
                PlaceFeeder(FeederStyle.Tray, spot, SeedType.Millet);
                engine.SelectedFeeder = World.Instance.GetAllEntities<Feeder>().Last();
                Frames(4);
                HoverArea(Glossary.FeederKey(FeederStyle.Tray));
                shots.Picture("side-tips-feeder");
            }
            finally
            {
                ParkMouse();
                engine.Tips.Close();
                engine.SelectedFeeder = null;
                engine.Bucket.Bucket.Empty();
            }
        });

        // Pouring with the mouse, corn (last, as it leaves seed about): from the chair, just after the button goes down, in full
        // flow and just after letting go; the same leaned in; then millet, from the chair. Then dragging, into a tray and a tube, and over the pool.
        shots.Scene("pour", () =>
        {
            Bare(() =>
            {
                ScriptedInput script = (ScriptedInput)Input.Source!;
                engine.View.Zoom = 1f;
                engine.View.JumpTo(ClearGround(2.5f, avoidFeeders: true) ?? home);
                engine.Bucket.Bucket.Empty();
                engine.Bucket.Bucket.Pour(SeedType.Corn, 40f);
                Pour("pour", near: false);
                engine.View.Zoom = PourZoom;
                Pour("pour-near", near: true);
                engine.View.Zoom = 1f;
                engine.Bucket.Bucket.Empty();
                engine.Bucket.Bucket.Pour(SeedType.Millet, 40f);
                Pour("pour-millet", near: false);

                // Dragging: the stream follows the lip
                Close();
                Point(new Vector3(-1.5f, 0f, 1f));
                Frames(20);
                script.Hold(MouseButton.Right);
                Frames(60);
                for (int i = 1; i <= 30; i++) { Point(new Vector3(-1.5f + i * 0.1f, 0f, 1f)); Frames(1); }
                shots.Picture("pour-drag");
                script.Release(MouseButton.Right);
                Advance(2f);

                Vector2 middle = engine.View.Center;
                PlaceFeeder(FeederStyle.Tray, middle, SeedType.Corn);
                Over("pour-tray", World.Instance.GetAllEntities<Feeder>().Last().Position);
                PlaceFeeder(FeederStyle.Tube, middle + new Vector2(2.5f, 0f), SeedType.Corn);
                Over("pour-tube", World.Instance.GetAllEntities<Feeder>().Last().Position);
                Vector2 pool = Pool.Current!.MoveTo(engine.View.Center, -1.2f);
                engine.View.JumpTo(pool);
                Over("pour-water", new Vector3(pool.X, 0f, pool.Y));
                engine.Bucket.Bucket.Empty();
                Advance(5f);
                engine.View.JumpTo(home);

                // The mouse on a spot on the ground (scene places)
                void Point(Vector3 scene)
                {
                    Vector2 at = Raylib.GetWorldToScreen(scene, engine.Camera.HologramCamera);
                    script.SetMousePosition((int)at.X, (int)at.Y);
                }

                // A second and a half of pouring over a place in the garden
                void Over(string name, Vector3 world)
                {
                    engine.Bucket.Bucket.Empty();
                    engine.Bucket.Bucket.Pour(SeedType.Corn, 40f);
                    Close();
                    Frames(5);
                    Point(engine.View.BoxToScene(engine.View.ToLocal(Terrain.OnGround(world))));
                    Frames(20);
                    script.Hold(MouseButton.Right);
                    Frames(50);
                    shots.Picture(name);
                    script.Release(MouseButton.Right);
                    Frames(60);
                }

                void Pour(string name, bool near)
                {
                    if (near) Close(); else Far();
                    Frames(30);
                    Point(new Vector3(0.3f, 0f, 0.6f));
                    Frames(20);
                    script.Hold(MouseButton.Right);
                    Frames(18);
                    shots.Picture(name + "-start");
                    Frames(90);
                    if (!engine.Pour.IsPouring) throw new InvalidOperationException("the bucket is not pouring");
                    shots.Picture(name);
                    script.Release(MouseButton.Right);
                    Frames(14);
                    shots.Picture(name + "-end");
                    Frames(90);
                    ParkMouse();
                }
            });
        });

        // The market square from all eight sides, at night, on a first visit, and with the signpost (two stalls a page, so four
        // seeds make two pages). Fails when the mouse reaches goods through a stall or an awning, or the signpost does nothing.
        shots.Scene("store-around", () =>
        {
            List<int> feathersBefore = engine.Feathers.ToSave();
            float yawBefore = engine.View.Yaw;
            SeedStore store = engine.Store;
            void Must(bool ok, string what) { if (!ok) throw new InvalidOperationException("the market square: " + what); }
            void Face(int degrees) { engine.Dial.TurnToFace(MathF.PI + degrees * MathF.PI / 180f); Frames(90); }
            bool Reaches(ShelfItem item)
            {
                Vector2 at = Raylib.GetWorldToScreen(store.ToScene(item.Center), engine.Camera.HologramCamera);
                Input.SetMousePosition((int)at.X, (int)at.Y);
                Frames(2);
                return store.HoveredItem == item;
            }
            try
            {
                engine.Feathers.Restore(new List<int> { 7, 1, 0 }, null);
                engine.Mode.SwitchTo(BoxScene.Store);
                FramesUntil(() => engine.Mode.Showing == BoxScene.Store && !engine.Mode.IsSwitching, 300, "the switch to the store");
                Close();
                foreach (int side in new[] { 0, 45, 90, 135, 180, 225, 270, 315 })
                {
                    Face(side);
                    ParkMouse();
                    shots.Picture($"store-around-{side}");
                    // With the jars sold out, only wood stands before the sacks across the square: no click may go through it
                    void Jars(float restock) { foreach (ShelfItem item in store.Stock.Where(item => item.Kind == ItemKind.Jar)) item.RestockTimer = restock; }
                    Jars(60f);
                    foreach (ShelfItem sack in store.Stock.Where(item => item.IsSack))
                    {
                        float away = MathF.Cos(MathF.Atan2(sack.Position.X, sack.Position.Z) + side * MathF.PI / 180f);
                        if (away < -0.9f) Must(!Reaches(sack), $"a click from side {side} went through a stall to the {sack.Key} sack");
                    }
                    Jars(0f);
                    ShelfItem? jar = store.Stock.Where(item => item.Kind == ItemKind.Jar && item.PaidWith != null).FirstOrDefault(Reaches);
                    Must(jar != null, $"no jar can be clicked from side {side}");
                }

                Face(0);
                ParkMouse();
                Hour(0f);
                Frames(60);
                shots.Picture("store-around-night");
                Hour(12f);
                Frames(60);    // the lamps go out

                SeedStore.StallsPerPage = 2;
                engine.Feathers.Restore(new List<int> { 7, 1, 0 }, null);
                Frames(2);
                Must(store.PageCount == 2, "two stalls a page did not make two pages");
                SeedType first = store.PageSeeds[0];
                ShelfItem next = store.Controls.First(item => item.Kind == ItemKind.PageNext);
                Must(Reaches(next), "the signpost board can not be reached");
                shots.Picture("store-signpost");
                Click();
                Must(store.Page == 1 && store.PageSeeds[0] != first, "More did not bring the next seeds");
                Must(Reaches(store.Controls.First(item => item.Kind == ItemKind.PageBack)), "the Back board can not be reached");
                Click();
                Must(store.Page == 0 && store.PageSeeds[0] == first, "Back did not bring the first seeds");
                SeedStore.StallsPerPage = SeedStore.SlotAngles.Length;

                engine.Feathers.Restore(new List<int> { -1, -1, -1 }, null);
                ParkMouse();
                shots.Picture("store-first-visit");
                Far();
                engine.Feathers.Restore(new List<int> { 7, 1, 0 }, null);
                Frames(60);
                shots.Picture("store-from-room");
            }
            finally
            {
                SeedStore.StallsPerPage = SeedStore.SlotAngles.Length;
                engine.Feathers.Restore(feathersBefore, null);
                Hour(12f);
                engine.Mode.SwitchTo(BoxScene.Birds);
                FramesUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 300, "the switch back to the birds");
                engine.View.Yaw = yawBefore;
                Far();
                ParkMouse();
            }
        });

        // The store (decisions 2026-12-13): a feeder's price tag with no feathers ("You have 0."); the stocked store at
        // noon; a jar's tag you can afford; a hovered
        // speed button; at night. Tags open by clicking, as a player would. The feathers, the hour and the
        // box's turn (the store and the garden share the dial) are put back afterwards.
        shots.Scene("store", () =>
        {
            List<int> feathersBefore = engine.Feathers.ToSave();
            float yawBefore = engine.View.Yaw;
            try
            {
                engine.Mode.SwitchTo(BoxScene.Store);
                engine.Dial.TurnToFace(MathF.PI);    // its front to the room, as the rocker does
                FramesUntil(() => engine.Mode.Showing == BoxScene.Store && !engine.Mode.IsSwitching, 300, "the switch to the store");
                Close();
                Frames(90);    // the turn finishes, the keeper and lamps settle
                ParkMouse();

                engine.Feathers.Restore(new List<int> { -1, -1, -1 }, null);
                ShelfItem feeder = engine.Store.Stock.First(item => item.IsFeeder && item.OnShelf);
                ClickItem(feeder);
                ParkMouse();
                shots.Picture("store-tag-feeder");

                engine.Feathers.Add(FeatherTiers.All[0], 7);
                engine.Feathers.Add(FeatherTiers.All[1], 1);
                engine.Feathers.Add(FeatherTiers.All[2], 0);
                engine.Store.SelectedItem = null;
                Frames(2);    // the shelves rebuild for the new feathers
                ParkMouse();
                shots.Picture("store");    // stocked: the shelves only fill once you hold feathers
                ShelfItem jar = engine.Store.Stock.First(item => item.Kind == ItemKind.Jar && item.OnShelf);
                ClickItem(jar);
                ParkMouse();
                shots.Picture("store-tag-seed");

                engine.Store.SelectedItem = null;    // the tag hangs over the counter
                Vector2 speed = engine.Sides.SpeedButtonCenter(3) * UiSpace.Scale;    // 2x: hovered, not lit
                Input.SetMousePosition((int)speed.X, (int)speed.Y);
                Frames(2);
                shots.Picture("store-speed-hover");

                ParkMouse();
                Hour(0f);
                Frames(60);    // the lamps come up
                shots.Picture("store-night");
            }
            finally
            {
                engine.Store.SelectedItem = null;
                engine.Feathers.Restore(feathersBefore, null);
                Hour(12f);
                engine.Mode.SwitchTo(BoxScene.Birds);
                FramesUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 300, "the switch back to the birds");
                engine.View.Yaw = yawBefore;
                Far();
                ParkMouse();
            }
        });

        // Last, so adding it did not shift the clock for the scenes above (their approved pictures stay comparable).
        // A feeder under the mouse, leaned in: drawn lighter (WorldDrawer.HoveredFeeder). Tries a few heights up each
        // feeder, since a bird in front takes the hover.
        shots.Scene("feeder-hover", () =>
        {
            Close();
            engine.View.JumpTo(home);
            Frames(10);
            Feeder? hovered = null;
            foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>())
            {
                foreach (float up in new[] { 0.5f, 0.3f, 0.8f })
                {
                    Vector3 local = engine.View.ToLocal(feeder.Position) + new Vector3(0f, feeder.Info.CatchHeight * up * engine.View.Zoom, 0f);
                    Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(local), engine.Camera.HologramCamera);
                    Input.SetMousePosition((int)at.X, (int)at.Y);
                    Frames(2);
                    if (engine.Renderer.HoveredFeeder == feeder) { hovered = feeder; break; }
                }
                if (hovered != null) break;
            }
            if (hovered == null) throw new InvalidOperationException("no spot on either feeder gave it the hover (birds in front?)");
            shots.Picture("feeder-hover");
            ParkMouse();
            shots.Picture("feeder-hover-off");    // the same view with the mouse away, to compare
            Far();
        });

        // The tofu test (F7): the room view with every panel, and a selected bird close up, as plain blocks.
        // Last, since its frames move the birds on and would change every picture after it.
        shots.Scene("tofu", () =>
        {
            Tofu.Set(true);
            Far();
            Frames(5);
            ParkMouse();
            shots.Picture("tofu-room");
            Bird bird = NearestBird(home) ?? throw new InvalidOperationException("no bird about");
            engine.SelectedBird = bird;
            engine.View.Zoom = BirdZoom;
            engine.JumpToBird(bird);
            Close();
            Frames(10);
            ParkMouse();
            shots.Picture("tofu-bird");
            engine.SelectedBird = null;
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();
            Tofu.Set(false);
        });

        // The Hologram View's sky at the ends of the day, looking toward the sun and away from it, under a clear sky and
        // a cloudy one, on a few different days, and over the pond. After tofu for the same reason tofu comes late:
        // its frames would move the scenes above.
        shots.Scene("sky", () =>
        {
            double day = engine.Clock.Days;
            float yaw = engine.View.Yaw, cover = engine.Weather.FairCover;
            Bare(() =>
            {
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                Advance(8f);
                for (int i = 0; i < 6; i++)
                {
                    engine.Clock.Days = Math.Floor(day) + i;
                    engine.Clock.Refresh();
                    FairCover(i % 2 == 0 ? 0f : 0.45f);
                    SkyPicture($"sunrise-{i + 1}", engine.Clock.Sunrise + 0.15f, toSun: true);
                    SkyPicture($"sunset-{i + 1}", engine.Clock.Sunset - 0.15f, toSun: true);
                }
                SkyPicture("sunset-far-side", engine.Clock.Sunset + 0.2f, toSun: false);
                SkyPicture("afterglow", engine.Clock.Sunset + 0.6f, toSun: true);
                SkyPicture("sky-noon", 12f, toSun: false);
                SkyPicture("sky-night", 0.5f, toSun: false);
                FairCover(0f);
                SkyPicture("far-side-clear", engine.Clock.Sunset + 0.2f, toSun: false);
                SkyPicture("afterglow-clear", engine.Clock.Sunset + 0.6f, toSun: true);
                FairCover(0.45f);
                if (Pool.Current != null)
                {
                    engine.View.JumpTo(Pool.Current.Lobes[0].Center);
                    SkyPicture("sunset-pond", engine.Clock.Sunset - 0.15f, toSun: true, pitch: 0.25f);
                    SkyPicture("noon-pond", 12f, toSun: false, pitch: 0.25f);
                }
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                Close();
                Hour(engine.Clock.Sunset - 0.15f);
                Advance(3f);
                shots.Picture("sunset-room");
                Hour(12f);
                shots.Picture("noon-room");
            });
            engine.Clock.Days = day;
            engine.View.Yaw = yaw;
            engine.View.JumpTo(home);
            FairCover(cover);
            Hour(12f);
        });

        // The tofu test's note box: empty with the tag below it (in play the tag is gone by then), then holding a long
        // pasted note, both beside the Tab tools panel whose look they share, and the long note at the largest text size.
        shots.Scene("tofu-note", () =>
        {
            const string note = "sounds come on too suddenly in creek\r\nBIRDS don't usually walk around in the same spot for that long, "
                + "we need more places and things for them to roost on\r\nthe pouring sound doesn't come across as seeds falling to me\r\n"
                + "the bucket is too high up when you're in hologram view\r\nwe should be able to see named birds in the tofu test";
            engine.UI.ShowTools = true;
            ParkMouse();
            Tofu.Set(true);
            Tofu.OpenNote();
            shots.Picture("tofu-note-empty");
            Tofu.Set(false);
            Tofu.OpenNote(note);
            shots.Picture("tofu-note-long");
            Tofu.CloseNote();
            TextSize.Set(TextSize.Steps[^1]);
            try
            {
                Frames(2);    // the panels' scale is worked out while the garden runs, which waits while the box is open
                Tofu.OpenNote(note);
                shots.Picture("tofu-note-large");
                Tofu.CloseNote();
            }
            finally { TextSize.Set(1f); }
            engine.UI.ShowTools = false;
            Frames(2);
        });

        // The checklist (F4) with a sample board, never the real one: as it opens, marked with a click and the keys, a
        // failed check's note, its corner card in the room, and the list at the largest text size with the tools behind it.
        shots.Scene("checklist", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), $"birb-cube-checklist-{Environment.ProcessId}"), board = Path.Combine(folder, "board.md");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(board, new[]
            {
                "## Needs testing",
                "- **Greeting and fright** `birdacts` [Birds]: sample.",
                "  - [ ] Listen: the greeting (two notes), the alarm (one sharp note) and the seed chirp, for each kind of bird. Too loud, too sharp, too cute?",
                "  - [ ] A regular comes back: do you notice the greeting?",
                "- **Real seed in the store** `storeseed` [Store]: sample.",
                "  - [ ] Check: by day and at night, does each shelf still read as its seed at a glance? Hover and buy a jar and a sack",
                "  - [ ] Check: from your chair, can you read the price cards?",
            });
            Checklist real = engine.Checks;
            ScriptedInput script = Input.Source as ScriptedInput ?? throw new InvalidOperationException("the shots run has no scripted input");
            void Press(KeyboardKey key) { script.Hold(key); Frames(1); script.Release(key); Frames(2); }
            engine.Checks = new Checklist(new ChecklistOptions { Folder = folder, Boards = new[] { new CheckBoard("sample", board) }, Style = ChecklistOptions.Large(UIHandler.TofuLook()) });
            try
            {
                Far();
                engine.UI.ShowTools = true;
                ParkMouse();
                engine.Checks.Show();
                shots.Picture("checklist-open");

                // Picks the second check with the mouse, then presses Pass with it.
                Vector2 second = engine.Checks.WhereIs(engine.Checks.Items[1]), pass = engine.Checks.WhereIs("Pass");
                Input.SetMousePosition((int)second.X, (int)second.Y); Click();
                if (engine.Checks.Selected != engine.Checks.Items[1]) throw new InvalidOperationException("a click did not pick the check under it");
                Input.SetMousePosition((int)pass.X, (int)pass.Y); Click();
                if (engine.Checks.MarkOf(engine.Checks.Items[1]) is not { Passed: true }) throw new InvalidOperationException("a click on Pass did not mark the check");
                Press(KeyboardKey.F);
                script.Type("the thistle jar looks empty at night");
                Frames(1);
                ParkMouse();
                shots.Picture("checklist-note");
                Press(KeyboardKey.Enter);
                shots.Picture("checklist-marked");
                engine.UI.ShowTools = false;
                Press(KeyboardKey.Escape);
                if (engine.Checks.IsOpen) throw new InvalidOperationException("Esc did not close the checklist");
                shots.Picture("checklist-card");
                TextSize.Set(TextSize.Steps[^1]);
                Frames(2);
                shots.Picture("checklist-card-large");
                engine.Checks.Show();
                shots.Picture("checklist-large");
                engine.Checks.Hide();
            }
            finally
            {
                TextSize.Set(1f);
                engine.UI.ShowTools = false;
                engine.Checks = real;
                Frames(2);
                Directory.Delete(folder, true);
            }
        });

        // Pouring at a feeder by pointing at its upper part, not its foot (5.63): the seed must land in it. Then a pour on
        // bare ground, and both again from inside the garden. Last, as it moves everything after it.
        shots.Scene("feeder-pour", () =>
        {
            TwoFeeders(out Feeder tray, out Feeder tube);
            Close();
            engine.View.JumpTo(home);
            engine.Bucket.Bucket.Pour(SeedType.Corn, 40f);
            Frames(5);
            foreach (Feeder feeder in new[] { tray, tube })
            {
                feeder.Seed?.ClearAway();
                Frames(30);
                string name = feeder.Style.ToString().ToLowerInvariant();
                PourAt(feeder.Position + new Vector3(0f, feeder.Info.CatchHeight * 0.85f, 0f), 45, $"feeder-pour-{name}");
                AdvanceUntil(() => !World.Instance.GetAllEntities<Food>().Any(f => f.IsPoured && !f.IsLanded), 10f, "the pour landing");
                if (feeder.Held < 0.5f) throw new InvalidOperationException($"poured at the top of the {name} but it holds {feeder.Held:0.00}");
                if (FeederGauge.Shown != feeder) throw new InvalidOperationException($"no gauge on the hovered {name}");
                Frames(30);
                shots.Picture($"feeder-gauge-{name}");
            }
            Vector3 bare = Terrain.OnGround(new Vector3(home.X + 0.2f, 0f, home.Y + 1.6f));
            PourAt(bare, 45, "feeder-pour-ground");
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.3f;
            ParkMouse();
            Advance(8f);
            PourAt(bare, 45, "feeder-pour-inside-ground");
            PourAt(tray.Position + new Vector3(0f, tray.Info.CatchHeight * 0.85f, 0f), 45, "feeder-pour-inside-tray");
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            engine.Bucket.Bucket.Take(100f);
            ParkMouse();
            Far();
        });

        GardenScenes(run);      // CheckShots.Garden.cs
        ControlScenes(run);     // CheckShots.Controls.cs

        shots.Finish();
    }

    // One picture of the sky from inside the garden at this hour, facing the sun's side of the horizon or the side opposite.
    private static void SkyPicture(string name, float hour, bool toSun, float pitch = 0.08f)
    {
        Hour(hour);
        Vector2 way = MathEx.Flat(engine.Clock.SunDirection) * (toSun ? 1f : -1f);
        engine.View.Yaw = MathF.Atan2(way.X, -way.Y);
        engine.Camera.HoloPitch = pitch;
        Advance(1f);
        shots.Picture(name);
    }

    // The garden's two feeders.
    private static void TwoFeeders(out Feeder tray, out Feeder tube)
    {
        List<Feeder> feeders = World.Instance.GetAllEntities<Feeder>().ToList();
        tray = feeders.First(f => f.Style == FeederStyle.Tray);
        tube = feeders.First(f => f.Style == FeederStyle.Tube);
    }

    // Points at this world spot, holds the right button for some frames, takes the picture while pouring, and lets go.
    private static void PourAt(Vector3 world, int frames, string picture)
    {
        Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(world)), engine.Camera.HologramCamera);
        Input.SetMousePosition((int)at.X, (int)at.Y);
        Frames(3);
        ScriptedInput script = Input.Source as ScriptedInput ?? throw new InvalidOperationException("the shots run has no scripted input");
        script.Hold(MouseButton.Right);
        Frames(frames);
        shots.Picture(picture);
        script.Release(MouseButton.Right);
        Frames(5);
    }

    // A left click where the mouse is, through the tool run's scripted input (pressed one frame, let go the next).
    private static void Click()
    {
        ScriptedInput script = Input.Source as ScriptedInput ?? throw new InvalidOperationException("the shots run has no scripted input");
        script.Hold(MouseButton.Left);
        Frames(1);
        script.Release(MouseButton.Left);
        Frames(2);
    }

    // Clicks a store item where it shows on screen, as a player would; fails if the click did not open it.
    private static void ClickItem(ShelfItem item)
    {
        Vector2 at = Raylib.GetWorldToScreen(engine.Store.ToScene(item.Center), engine.Camera.HologramCamera);
        Input.SetMousePosition((int)at.X, (int)at.Y);
        Frames(2);    // the store picks up the hover
        string hovered = engine.Store.HoveredItem?.KindName ?? "nothing";
        Click();
        bool opened = engine.Store.SelectedItem?.Key == item.Key;
        if (!opened) throw new InvalidOperationException($"clicking the {item.KindName} at {at} did not open it (under the mouse: {hovered})");
    }

    // Puts the mouse on the middle of a panel rectangle (panel pixels, as UiSpace lays them out).
    private static void Hover(Rectangle r)
    {
        Vector2 at = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f) * UiSpace.Scale;
        Input.SetMousePosition((int)at.X, (int)at.Y);
        Frames(2);
    }

    // Closes any tips, then rests the mouse on the panel part whose tip is key (as last drawn) until its tip locks.
    private static void HoverArea(string key)
    {
        ParkMouse();
        engine.Tips.Close();
        Frames(2);
        Hover(engine.TipAreas.First(area => area.Key == key).Area);
        Frames(45);
    }

    // Puts the mouse on the newest tip's link to key.
    private static void HoverLink(string key)
    {
        Rectangle link = engine.Tips.LinkRect(key) ?? throw new InvalidOperationException($"no link to {key} on the open tip");
        Hover(link);
    }

    // Runs a scene with the panels hidden and the room camera back where it starts afterwards.
    private static void Bare(Action scene)
    {
        engine.HideUi = true;
        try { scene(); }
        finally
        {
            engine.HideUi = false;
            Far();
        }
    }
}
