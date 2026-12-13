using System.Numerics;
using Raylib_cs;
using Raykit;
using static ShotStage;

// Claude's eyes in the real game (--run shots [--scenes a,b], Check Shots.bat): a throwaway world (never saved,
// default settings, no sound) set up as the garden, then the scenes below, each saved as <out>/<name>.png for the
// kit's shot-diff.js to compare (../claude/kit/tools/README.md, "Shots"). Each scene puts things back as it found
// them, so any one can run alone. A change that alters the look adds a scene here if none shows it.
public static class CheckShots
{
    private const float BirdZoom = 3f;                      // how far the view leans in for one bird
    private const float PourZoom = 1.5f;                      // leaned in on a pour, with the bucket's lip still in the picture

    // The garden, then every scene asked for.
    public static void Run(GameEngine e, ToolRun run)
    {
        Begin(e, run);
        if (!shots.Always("garden set-up", Garden)) { shots.Finish(); return; }

        // The room as the player sees it at noon: the cube, the deck, the radio and TV, every panel.
        shots.Scene("room", () => { Far(); ParkMouse(); shots.Picture("room"); });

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

        // The Birb Designer with its window.
        shots.Scene("designer", () =>
        {
            engine.Designer.Open(engine);
            Frames(60);    // the camera leans in
            ParkMouse();
            shots.Picture("designer");
            engine.Designer.Close(engine);
            Frames(60);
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

        // The largest text size: the room with every panel, a bird's card, the Tab tools panel and the Designer (ImGui),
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
                engine.Designer.Open(engine);
                Frames(60);
                ParkMouse();
                shots.Picture("text-large-designer");
                engine.Designer.Close(engine);
                Frames(60);
                foreach (string page in new[] { "Main", "Settings", "Accessibility", "Controls" })
                {
                    engine.Menu.ShowPageForShot(engine, page);
                    shots.Picture($"text-large-menu-{page.ToLowerInvariant()}");
                }
                Raylib.SetWindowSize(1280, 720);
                Frames(3);
                engine.Menu.ShowPageForShot(engine, "Settings");
                shots.Picture("text-large-menu-settings-720");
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
                engine.Menu.ShowPageForShot(engine, "Main", focusAt: 4);    // Settings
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
            Bird bird = World.Instance.GetAllEntities<Bird>().FirstOrDefault(b => !b.FlockMember && b.Personality.Count > 0) ?? throw new InvalidOperationException("no bird with a trait");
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
            Bird bird = World.Instance.GetAllEntities<Bird>().FirstOrDefault(b => !b.FlockMember) ?? throw new InvalidOperationException("no bird");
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

        // Seed poured from the bucket's lip (last, as it leaves seed about): one pile just landed (its puff) while the next leaves the lip, then a moment
        // later; then at the usual zoom, a pile just leaving the lip.
        shots.Scene("pour", () =>
        {
            Bare(() =>
            {
                Close();
                engine.View.Zoom = PourZoom;
                engine.View.JumpTo(home);
                float lip = engine.View.ToWorld(new Vector3(0f, engine.Pour.Lip(engine.View), 0f)).Y;
                bool falling() => World.Instance.GetAllEntities<Food>().Any(f => f.IsPoured && !f.IsLanded);
                Vector2 first = home + new Vector2(0.1f, 1.3f), second = home + new Vector2(0.7f, 1.1f);
                engine.FoodSpawner.ThrowFood(new Vector3(first.X, 0f, first.Y), lip, new() { [SeedType.Millet] = 1f });
                Advance(Step);    // the pile joins the world on the next update
                AdvanceUntil(() => !falling(), 10f, "the first pile landing");
                engine.FoodSpawner.ThrowFood(new Vector3(second.X, 0f, second.Y), lip, new() { [SeedType.Corn] = 1f });
                shots.Picture("pour");
                Frames(6);
                shots.Picture("pour-later");
                // At the usual zoom, with the bucket's lip in the picture: a pile just leaving it
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                lip = engine.View.ToWorld(new Vector3(0f, engine.Pour.Lip(engine.View), 0f)).Y;
                engine.FoodSpawner.ThrowFood(new Vector3(first.X, 0f, first.Y), lip, new() { [SeedType.Corn] = 1f });
                Advance(0.1f);
                shots.Picture("pour-lip");
                Advance(5f);
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
            });
        });

        // The store (decisions 2026-12-13): a feeder's price tag with no feathers ("You have 0."); the stocked store at
        // noon; a jar's tag you can afford; the ledger with one trade picked and others you can't afford; a hovered
        // speed button; at night. Tags and the ledger open by clicking, as a player would. The feathers, the hour and the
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

                // Trades: Common for Uncommon (picked), Uncommon for Common, and two you can't afford (no Rare, one Uncommon)
                ClickItem(engine.Store.LedgerBook);
                Rectangle row = engine.Ledger.RowRect(0);
                Input.SetMousePosition((int)(row.X + row.Width / 2), (int)(row.Y + row.Height / 2));
                Click();
                Rectangle hover = engine.Ledger.RowRect(1);
                Input.SetMousePosition((int)(hover.X + hover.Width / 2), (int)(hover.Y + hover.Height / 2));
                Frames(2);
                shots.Picture("store-ledger");
                engine.Ledger.Close();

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
                engine.Ledger.Close();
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

        shots.Finish();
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
        bool opened = item.Kind == ItemKind.Ledger ? engine.Ledger.IsOpen : engine.Store.SelectedItem?.Key == item.Key;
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
