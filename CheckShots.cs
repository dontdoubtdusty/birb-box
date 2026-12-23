using System.Numerics;
using Raylib_cs;
using BirbEngine;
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
                float DropFrom(Vector2 spot) => Pouring.DropHeight(engine.View, new Vector3(spot.X, 0f, spot.Y));
                bool falling() => World.Instance.GetAllEntities<Food>().Any(f => f.IsPoured && !f.IsLanded);
                Vector2 first = home + new Vector2(0.1f, 1.3f), second = home + new Vector2(0.7f, 1.1f);
                engine.FoodSpawner.ThrowFood(new Vector3(first.X, 0f, first.Y), DropFrom(first), new() { [SeedType.Millet] = 1f });
                Advance(Step);    // the pile joins the world on the next update
                AdvanceUntil(() => !falling(), 10f, "the first pile landing");
                engine.FoodSpawner.ThrowFood(new Vector3(second.X, 0f, second.Y), DropFrom(second), new() { [SeedType.Corn] = 1f });
                shots.Picture("pour");
                Frames(6);
                shots.Picture("pour-later");
                // At the usual zoom, with the bucket's lip in the picture: a pile just leaving it
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                engine.FoodSpawner.ThrowFood(new Vector3(first.X, 0f, first.Y), DropFrom(first), new() { [SeedType.Corn] = 1f });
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

        // The storybook birds (BirdSculpt.cs) held still on clear ground (last, so the scenes above keep
        // their pictures): standing, their busier poses, asleep at night, and
        // seen from inside the garden. The last picture is the same three as the old part birds (the Tab panel's switch).
        shots.Scene("storybook", () =>
        {
            Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
            (Species species, int look)[] first = { (Species.Emberwing, 0), (Species.Emberwing, 1), (Species.DuskDove, 0) };
            (Species species, int look)[] second = { (Species.Emberwing, 0), (Species.Gildfinch, 0), (Species.Frostcrest, 0) };
            var cast = first;
            float cover = engine.Weather.FairCover;
            FairCover(0f);
            engine.View.Zoom = BirdZoom * 0.75f;
            engine.View.JumpTo(spot);
            Close();
            Frames(5);
            engine.Paused = true;    // so nobody walks off
            try
            {
                Bare(() =>
                {
                    Pose("storybook", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-side", MathF.PI / 2f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-back", MathF.PI + 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-poses", 0.9f, BirdPose.Peck, BirdPose.Fly, BirdPose.Walk);
                    Pose("storybook-poses-2", 0.4f, BirdPose.Bathe, BirdPose.Squabble, BirdPose.LookAround);
                    Hour(engine.Clock.Sunset - 0.15f);
                    Pose("storybook-sunset", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Hour(0.5f);
                    Pose("storybook-night", 0.6f, BirdPose.Roost, BirdPose.Idle, BirdPose.Idle);
                    Hour(12f);
                    cast = second;
                    Pose("storybook-more", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-side", MathF.PI / 2f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-back", MathF.PI + 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-poses", 0.9f, BirdPose.Peck, BirdPose.Fly, BirdPose.Fly);
                    cast = first;
                    BirdSculptDrawing.Enabled = false;
                    Pose("storybook-off", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    BirdSculptDrawing.Enabled = true;
                    engine.View.Zoom = 1f;
                    engine.View.JumpTo(spot);
                    engine.Camera.EnterHologramView();
                    FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                    Pose("storybook-inside", 0.5f, BirdPose.Idle, BirdPose.Peck, BirdPose.Idle);
                    cast = second;
                    Pose("storybook-more-inside", 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    engine.Camera.LeaveHologramView();
                    FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                });
            }
            finally
            {
                BirdSculptDrawing.Enabled = true;
                engine.Paused = false;
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                Hour(12f);
                FairCover(cover);
                Far();
            }

            // Sets the three down side by side, each in its pose and turned the same way, takes the picture, takes them away
            void Pose(string name, float heading, params BirdPose[] poses)
            {
                List<Bird> birds = new();
                for (int i = 0; i < cast.Length; i++)
                {
                    Vector2 at = spot + new Vector2((i - 1) * 1.05f, 0.2f);
                    Bird bird = new Bird(cast[i].species, "") { Quiet = true };
                    bird.UseLook(cast[i].species.BuiltInLooks[cast[i].look]);
                    bird.Position = new Vector3(at.X, Terrain.HeightAt(new Vector3(at.X, 0f, at.Y)) + bird.GroundY, at.Y);
                    bird.Heading = heading;
                    bird.HopPhase = MathF.PI / 2f;    // the bottom of a peck, the middle of a step
                    bird.Pose = poses[i];
                    birds.Add(bird);
                    World.Instance.AddEntity(bird);
                }
                World.Instance.FlushChanges();
                shots.Picture(name);
                foreach (Bird bird in birds) World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
            }
        });

        // Chat labels: a bird that just entered the chat beside a named one, from the room, leaned right in, and standing
        // in the garden; the closest view again at the Low quality setting, where the hologram has the fewest pixels.
        shots.Scene("chat-labels", () =>
        {
            float quality = engine.Renderer.Quality, cover = engine.Weather.Cover;
            NameLabelMode tags = engine.Renderer.ChatMessages.NameLabels;
            Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
            try
            {
                FairCover(0f);
                engine.Renderer.ChatMessages.NameLabels = NameLabelMode.All;
                engine.Paused = true;
                engine.View.JumpTo(spot);
                Bare(() =>
                {
                    Arrive("labels-room");
                    Close();
                    engine.View.Zoom = BirdZoom;
                    Arrive("labels-close");
                    engine.View.Zoom = 1f;
                    engine.Camera.EnterHologramView();
                    FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                    Arrive("labels-inside");
                    engine.View.Zoom = 1.4f;    // nearer than this the labels are above the picture
                    engine.Camera.HoloPitch = -0.12f;    // looking up a little, at the labels
                    Arrive("labels-inside-close");
                    engine.Renderer.Quality = 1f;
                    Arrive("labels-inside-close-low");
                    engine.Renderer.Quality = quality;
                    engine.View.Zoom = 1f;
                    engine.Camera.LeaveHologramView();
                    FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                });
            }
            finally
            {
                engine.Renderer.Quality = quality;
                engine.Renderer.ChatMessages.NameLabels = tags;
                engine.Paused = false;
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                FairCover(cover);
                Far();
            }

            // Two birds appear, one quiet (it gets a name tag only); the other's label is up when the picture is taken
            void Arrive(string name)
            {
                List<Bird> birds = new();
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at = new Vector3(spot.X + (i == 0 ? -0.6f : 0.9f), 0f, spot.Y + (i == 0 ? 0.3f : -0.5f));
                    Bird bird = new Bird(i == 0 ? Species.Emberwing : Species.DuskDove, i == 0 ? "Pip" : "Marigold") { Quiet = i == 1 };
                    bird.Position = new Vector3(at.X, Terrain.HeightAt(at) + bird.GroundY, at.Z);
                    bird.Heading = 0.6f;
                    birds.Add(bird);
                    World.Instance.AddEntity(bird);
                }
                World.Instance.FlushChanges();
                Frames(15);    // the label fades in
                shots.Picture(name);
                foreach (Bird bird in birds) World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
                Frames(180);    // the label has gone before the next one
            }
        });

        // Feathers lying on the dirt, one of each species: from the room and leaned in, at noon and at night, then one
        // under the mouse.
        shots.Scene("feathers", () =>
        {
            Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the feathers");
            List<Feather> dropped = new();
            try
            {
                engine.View.JumpTo(spot);
                foreach ((Species species, int i) in Birds.All.Select((s, i) => (s, i)))
                {
                    Feather f = new Feather(new Vector3(spot.X + (i - (Birds.All.Count() - 1) / 2f) * 1.3f, 1f, spot.Y + (i % 2) * 0.9f), species);
                    World.Instance.AddEntity(f);
                    dropped.Add(f);
                }
                Frames(90);    // they drift down and land
                engine.Paused = true;
                Bare(() =>
                {
                    ParkMouse();
                    shots.Picture("feathers-room");
                    Close();
                    shots.Picture("feathers-close");
                    Hour(23f);
                    shots.Picture("feathers-night");
                    Hour(12f);
                    Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(dropped[1].Position)), engine.Camera.HologramCamera);
                    Input.SetMousePosition((int)at.X, (int)at.Y);
                    Frames(3);
                    if (engine.Renderer.HoveredFeather == null) throw new InvalidOperationException($"no feather under the mouse at {at}");
                    shots.Picture("feathers-hover");
                    ParkMouse();
                });
            }
            finally
            {
                engine.Paused = false;
                Hour(12f);
                foreach (Feather f in dropped) if (World.Instance.Contains(f)) World.Instance.RemoveEntity(f);
                World.Instance.FlushChanges();
                engine.View.JumpTo(home);
                Far();
            }
        });

        // The Hawk's Shadow straight over the birds at the feeders, the most crowded it gets: the picture as it crosses,
        // then what it did to them. Fails if it scatters more than it may.
        shots.Scene("hawk", () =>
        {
            engine.View.JumpTo(home);
            WaitForQuiet();
            Bare(() =>
            {
                Close();
                int before = World.Instance.GetAllEntities<Bird>().Count(b => !b.FlockMember && b.State != BirdState.Leaving);
                engine.Story.Fire("hawk", ViewMiddle());
                HawkShadow hawk = engine.Story.Running as HawkShadow ?? throw new InvalidOperationException("the hawk would not fire");
                AdvanceUntil(() => Vector2.Distance(hawk.Position, engine.View.Center) < 1.5f, 40f, "the shadow reaching the view");
                shots.Picture("hawk");
                AdvanceUntil(() => HawkShadow.Active == null, 40f, "the shadow passing");
                int fled = hawk.Fled;
                float start = engine.SimTime;
                AdvanceUntil(() => engine.Story.Running == null, 300f, "the scattered birds coming back");
                run.Report.Line("Hawk", $"{before} birds: {fled} fled, {hawk.Froze} froze; the last one was back {engine.SimTime - start:0} s after it had gone");
                if (fled > HawkShadow.MaxFled) throw new InvalidOperationException($"the hawk scattered {fled} of {before} birds");
            });
        });

        // The tofu test with name tags on every bird (the garden's birds have no names a player gave them).
        shots.Scene("tofu-names", () =>
        {
            NameLabelMode tags = engine.Renderer.ChatMessages.NameLabels;
            try
            {
                engine.Renderer.ChatMessages.NameLabels = NameLabelMode.All;
                Tofu.Set(true);
                engine.View.JumpTo(home);
                Close();
                ParkMouse();
                AdvanceUntil(() => World.Instance.GetAllEntities<Bird>().Count(b => !b.IsFlying && engine.View.Contains(b.Position)) >= 2, 120f, "two birds in view");
                Frames(2);
                shots.Picture("tofu-names");
            }
            finally
            {
                Tofu.Set(false);
                engine.Renderer.ChatMessages.NameLabels = tags;
                Far();
            }
        });

        // The pour bucket (PourBucketDrawing.cs) with three layers of seed: just tipping, tipped all the way, nearly
        // empty, stirred, and from inside the garden.
        shots.Scene("bucket", () =>
        {
            SeedBucket bucket = engine.Bucket.Bucket;
            Vector2 clear = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground to pour on");
            Vector3 spot = Terrain.OnGround(new Vector3(clear.X, 0f, clear.Y));
            Close();
            engine.View.JumpTo(clear);
            Fill(30f);
            PourAt(spot, 12, "bucket-start");
            PourAt(spot, 90, "bucket-tipped");
            Fill(4f);
            PourAt(spot, 30, "bucket-low");
            Fill(30f);
            bucket.Stir();
            PourAt(spot, 30, "bucket-stirred");
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.3f;
            Fill(30f);
            PourAt(spot, 45, "bucket-inside");
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            bucket.Empty();
            ParkMouse();
            engine.View.JumpTo(home);
            Far();

            // A layer of each of three seeds, this much of each
            void Fill(float each)
            {
                bucket.Empty();
                foreach (SeedType seed in new[] { SeedType.Corn, SeedType.Millet, SeedType.BlueBarley }) bucket.Pour(seed, each);
            }
        });

        // Every seed's own shapes (SeedMeshes.cs): a pile of each and a ripe sprout, from the room and from inside the garden.
        shots.Scene("seeds", () =>
        {
            Vector2 clear = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the seeds");
            engine.View.JumpTo(clear);
            engine.View.Zoom = BirdZoom;
            Close();
            Vector3 At(float x, float z) => Terrain.OnGround(new Vector3(clear.X + x, 0f, clear.Y + z));
            if (!Sprout.TryPlant(At(0.9f, 0.6f), SeedType.Corn, grown: true)) throw new InvalidOperationException("the sprout would not grow");
            Advance(Step);
            AdvanceUntil(() => World.Instance.GetAllEntities<Sprout>().Any(s => s.Seed == SeedType.Corn && s.Ripeness >= 1f), 120f, "the sprout ripening");
            foreach (Food old in World.Instance.GetAllEntities<Food>().Where(f => f.Feeder == null && f.Plant == null && engine.View.Contains(f.Position)).ToList())
                World.Instance.RemoveEntity(old);    // seed left about by the scenes before
            World.Instance.FlushChanges();
            SeedType[] kinds = Seeds.All;
            for (int i = 0; i < kinds.Length; i++)
                engine.FoodSpawner.ThrowFood(At(-0.9f + 0.9f * (i % 3), i < 3 ? -0.35f : 0.6f), At(0f, 0f).Y + 1f, new() { [kinds[i]] = 4f });
            Bare(() =>
            {
                ParkMouse();
                Advance(2.5f);    // the piles land and settle
                shots.Picture("seeds");
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.5f;
                Frames(5);
                shots.Picture("seeds-inside");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            });
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();
        });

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
