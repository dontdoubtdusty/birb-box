using System.Numerics;
using Raylib_cs;

// The wiki's pictures (BirbCube.exe --wiki-shots <folder>, run by tools/make-wiki-images.ps1). The game starts a
// throwaway world (never saved, default settings, no sound), sets up one scene after another, saves each as
// <folder>/<name>.png and quits. The names are the ones resources/wiki.txt asks for with "@image shot:<name>".
// It steps the game itself with a set time step, like the screenshot driver (tools/ShotDriver), but runs here on
// Windows. Each scene that fails is skipped and noted in <folder>/wiki-shots.txt; the rest still run.
public static class WikiShots
{
    private const float Step = 1f / 30f;                    // sim seconds per update, the same every run
    private const int Width = 1600, Height = 900;           // the window while shooting
    // The bird portraits are cut from around the Designer's preview (shares of the window: x, y, width, height).
    private static readonly Rectangle PortraitCrop = new(0.36f, 0.05f, 0.28f, 0.43f);
    private const float PortraitYaw = 0.6f;                 // turns the preview so the birb shows its side and a little of its face
    private const float PortraitZoom = 2f;                  // the Designer's preview zoom for a portrait
    // The room camera: as the game starts, and leaned in over the cube for close pictures of the garden.
    private const float FarDistance = 29f, FarPitch = 0.45f;
    private const float CloseDistance = 18f, ClosePitch = 0.6f;

    private static GameEngine engine = null!;
    private static string folder = "";
    private static readonly List<string> report = new();
    private static Vector2 home;                            // the feeders' spot, where the birds gather

    // Runs every scene in order, then writes the report.
    public static void Run(GameEngine e, string outFolder)
    {
        engine = e;
        folder = outFolder;
        Directory.CreateDirectory(folder);
        Raylib.SetWindowSize(Width, Height);
        Frames(3);
        report.Add($"{GameEngine.Version}, {DateTime.Now:yyyy-MM-dd HH:mm}");

        // The box on at noon, both feeders filled on clear ground near the middle, and birds gathered round them.
        Scene("start", () =>
        {
            engine.Projector.TurnOn();
            AdvanceUntil(() => engine.Projector.Ready, 20f, "the box powering on");
            Hour(12f);
            home = ClearGround(4.5f, avoidFeeders: false) ?? throw new InvalidOperationException("no clear ground for the feeders");
            engine.View.JumpTo(home);
            PlaceFeeder(FeederStyle.Tray, home + new Vector2(-1.4f, 0.4f), SeedType.Millet);
            PlaceFeeder(FeederStyle.Tube, home + new Vector2(1.4f, -0.4f), SeedType.Thistle);
            engine.FoodSpawner.ScatterInView(6, engine.View);
            for (int i = 0; i < 8; i++) engine.BirdSpawner.SpawnArrival();
            for (int i = 0; i < 4; i++) engine.BirdSpawner.SpawnArrival(i % 2 == 0 ? Species.DuskDove : Species.Gildfinch);
            Advance(45f);    // they fly in, eat and settle
        });

        // The room view with every panel, as the player sees it.
        Scene("room", () => { ParkMouse(); Shot("room"); });

        // A bird picked, so its card shows in the right column.
        Scene("card", () =>
        {
            Bird? bird = NearestBird(home);
            if (bird == null) throw new InvalidOperationException("no bird about");
            engine.SelectedBird = bird;
            engine.View.Zoom = 1.6f;
            engine.JumpToBird(bird);
            Frames(10);
            ParkMouse();
            Shot("card");
            engine.SelectedBird = null;
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
        });

        // From here on, the room and the hologram only.
        Scene("feeders", () =>
        {
            engine.HideUi = true;
            Close();
            engine.View.Zoom = 1.8f;
            Frames(10);
            Shot("feeders");
            engine.View.Zoom = 1f;
        });

        // Standing in the garden by the feeders through a day, then in the rain.
        Scene("hologram", () =>
        {
            Far();
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.3f;
            Advance(8f);    // the hands drop away and the chat lines fade
            Shot("hologram");
        });
        Scene("dawn", () => { Hour(engine.Clock.Sunrise + 0.4f); Advance(8f); Shot("dawn"); });
        Scene("dusk", () => { Hour(engine.Clock.Sunset - 0.4f); Advance(8f); Shot("dusk"); });
        Scene("rain", () =>
        {
            Hour(13f);
            Rain(1f);
            Advance(8f);
            Shot("rain");
            ClearSky();
        });
        Scene("room view", () =>
        {
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            Advance(2f);
            Hour(11f);
        });

        // The pond, leaned in over the cube.
        Scene("pool", () =>
        {
            if (Pool.Current == null) throw new InvalidOperationException("this world has no pool");
            Close();
            engine.View.JumpTo(Pool.Current.Lobes[0].Center);
            engine.View.Zoom = 0.9f;
            Frames(10);
            Shot("pool");
            engine.View.Zoom = 1f;
        });

        // A few piles of poured seed, close up, away from the feeders.
        Scene("seed", () =>
        {
            Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the seed");
            engine.View.JumpTo(spot);
            SeedType[] kinds = { SeedType.Corn, SeedType.Millet, SeedType.Thistle };
            for (int i = 0; i < 6; i++)
            {
                float angle = i * MathF.Tau / 6f;
                Vector3 at = new Vector3(spot.X + MathF.Cos(angle) * 1.2f, 0f, spot.Y + MathF.Sin(angle) * 1.2f);
                engine.FoodSpawner.ThrowFood(at, 2f, new() { [kinds[i % 3]] = 1.5f });
            }
            Advance(3f);
            engine.View.Zoom = 3f;
            Frames(10);
            Shot("seed");
            engine.View.Zoom = 1f;
        });

        // The two big events, fired the way the tools panel does, over the feeders.
        Scene("hawk", () =>
        {
            engine.View.JumpTo(home);
            engine.FoodSpawner.ScatterInView(8, engine.View);
            Advance(15f);
            WaitForQuiet();
            engine.Story.Fire("hawk");
            if (engine.Story.Running == null) throw new InvalidOperationException("the hawk would not fire");
            // It flies in from past the world's edge; take the picture as it crosses the middle of the view.
            AdvanceUntil(() => engine.Story.Running is HawkShadow h && Vector2.Distance(h.Position, engine.View.Center) < 2f, 40f, "the shadow reaching the view");
            Shot("hawk");
        });
        Scene("murmuration", () =>
        {
            WaitForQuiet();
            engine.FoodSpawner.ScatterInView(12, engine.View);
            engine.Story.Fire("murmuration");
            if (engine.Story.Running == null) throw new InvalidOperationException("the murmuration would not fire");
            // The picture once most of the flock is down in view.
            AdvanceUntil(() => FlockInView() >= 6, 60f, "the flock arriving");
            Advance(3f);
            Shot("murmuration");
        });

        // The store, with feathers held so its shelves are stocked, turned to face the camera.
        Scene("store", () =>
        {
            engine.HideUi = false;
            engine.Feathers.Add(FeatherTiers.All[0], 14);
            engine.Feathers.Add(FeatherTiers.All[1], 6);
            engine.View.Yaw = MathF.PI;
            engine.Mode.SwitchTo(BoxScene.Store);
            AdvanceUntil(() => engine.Mode.Showing == BoxScene.Store && !engine.Mode.IsSwitching, 15f, "the switch to the store");
            Hour(12f);
            ParkMouse();
            Shot("store");
        });
        Scene("store-night", () => { engine.HideUi = true; Hour(22f); Advance(3f); Shot("store-night"); });
        Scene("back to the birds", () =>
        {
            engine.Mode.SwitchTo(BoxScene.Birds);
            AdvanceUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 15f, "the switch back to the birds");
            engine.View.Yaw = 0f;
            Hour(12f);
            Far();
        });

        // The Birb Designer with its window, then each built-in species alone for its page.
        Scene("designer", () =>
        {
            engine.HideUi = false;
            engine.Designer.Open(engine);
            Frames(60);    // the camera leans in
            ParkMouse();
            Shot("designer");
        });
        Scene("portraits", () =>
        {
            engine.HideUi = true;
            engine.View.Yaw = PortraitYaw;
            foreach (Species species in new[] { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Frostcrest })
            {
                engine.Designer.ShowBird(species, species.BuiltInLooks[0], PortraitZoom);
                Frames(15);
                Shot(species.Key.ToLowerInvariant(), PortraitCrop);
            }
            engine.Designer.Close(engine);
        });

        File.WriteAllLines(Path.Combine(folder, "wiki-shots.txt"), report);
    }

    // ---------------- SCENES ----------------

    // Runs one scene, noting whether it worked; a failed scene is skipped and the next one runs.
    private static void Scene(string name, Action setUp)
    {
        try { setUp(); }
        catch (Exception e) { report.Add($"FAILED {name}: {e.Message}"); }
    }

    // A few settling frames, then the next frame saved as <name>.png (cut to the crop if given).
    private static void Shot(string name, Rectangle? crop = null)
    {
        Frames(3);
        string path = Path.Combine(folder, name + ".png");
        engine.Window.RequestScreenshot(path, crop);
        Frames(1);
        report.Add(File.Exists(path) ? $"made {name}" : $"FAILED {name}: no file written");
    }

    // ---------------- STEPPING THE GAME ----------------

    // Runs the simulation forward without drawing. Windows' messages are read now and then, so the window stays responsive.
    private static void Advance(float seconds)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(seconds / Step));
        for (int i = 0; i < steps; i++)
        {
            engine.ShotUpdate(Step);
            if (i % 60 == 0) Raylib.PollInputEvents();
        }
    }

    // Steps without drawing until the condition holds; fails after maxSeconds of sim time.
    private static void AdvanceUntil(Func<bool> done, float maxSeconds, string what)
    {
        int steps = 0;
        while (!done())
        {
            if (steps * Step > maxSeconds) throw new InvalidOperationException($"{what} didn't happen within {maxSeconds} s");
            engine.ShotUpdate(Step);
            if (++steps % 60 == 0) Raylib.PollInputEvents();
        }
    }

    // Updates and draws whole frames (needed for anything timed by drawn frames, like the camera's dive).
    private static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            engine.ShotUpdate(Step);
            engine.ShotDraw();
        }
    }

    // Draws frames until the condition holds; fails after maxFrames.
    private static void FramesUntil(Func<bool> done, int maxFrames, string what)
    {
        for (int i = 0; !done(); i++)
        {
            if (i >= maxFrames) throw new InvalidOperationException($"{what} didn't happen within {maxFrames} frames");
            Frames(1);
        }
    }

    // ---------------- SETTING THINGS UP ----------------

    // The room camera leaned in over the cube, or back where it starts.
    private static void Close() { engine.Camera.Distance = CloseDistance; engine.Camera.Pitch = ClosePitch; }
    private static void Far() { engine.Camera.Distance = FarDistance; engine.Camera.Pitch = FarPitch; }

    // Puts the mouse at the top middle of the window, over the cabin wall, where it shows no tag and calls no hand.
    private static void ParkMouse()
    {
        Raylib.SetMousePosition(Raylib.GetScreenWidth() / 2, 4);
        Frames(2);
    }

    // Sets today's hour and holds the clock there, so the light stays put.
    private static void Hour(float hour)
    {
        engine.Clock.SetHour(hour);
        engine.Clock.Held = true;
        engine.Clock.Refresh();
    }

    // Starts a rain spell and waits for it to build all the way, then holds the weather.
    private static void Rain(float strength)
    {
        engine.Weather.Held = false;
        engine.Weather.StartRain(strength);
        AdvanceUntil(() => engine.Weather.Cloud >= 0.99f && engine.Weather.Rain >= strength * 0.98f, 240f, "the rain building up");
        engine.Weather.Held = true;
    }

    // Clears up and waits for a fully clear sky, then holds the weather.
    private static void ClearSky()
    {
        engine.Weather.Held = false;
        engine.Weather.ClearUp(engine.Clock.Season);
        AdvanceUntil(() => engine.Weather.Cloud <= 0.01f && engine.Weather.Rain <= 0f, 240f, "the sky clearing");
        engine.Weather.Held = true;
    }

    // Lets any running event finish, so the next one can be fired.
    private static void WaitForQuiet() => AdvanceUntil(() => engine.Story.Running == null, 240f, "the running event ending");

    // The bird nearest a spot, or null if there are none.
    private static Bird? NearestBird(Vector2 spot) =>
        World.Instance.GetAllEntities<Bird>().OrderBy(b => Vector2.Distance(MathEx.Flat(b.Position), spot)).FirstOrDefault();

    // How many murmuration birds are inside the cube.
    private static int FlockInView() =>
        World.Instance.GetAllEntities<Bird>().Count(b => b.FlockMember && engine.View.Contains(b.Position));

    // A spot well inside the world with no water within the reach and no rock close by (and, if asked, no feeder
    // within a few steps), nearest the middle first.
    private static Vector2? ClearGround(float waterReach, bool avoidFeeders)
    {
        float edge = engine.World.HalfSize - 8f;
        for (float r = 0f; r < edge; r += 1.5f)
        {
            for (int k = 0; k < 16; k++)
            {
                float angle = k * MathF.Tau / 16f;
                Vector3 p = new Vector3(MathF.Cos(angle) * r, 0f, MathF.Sin(angle) * r);
                bool nearFeeder = avoidFeeders && World.Instance.GetAllEntities<Feeder>().Any(f => Vector2.Distance(MathEx.Flat(f.Position), MathEx.Flat(p)) < 7f);
                if (!Pool.IsWater(p, waterReach) && Rock.At(p, 2.5f) == null && !nearFeeder) return MathEx.Flat(p);
                if (r == 0f) break;
            }
        }
        return null;
    }

    // Sets a feeder down at the spot and pours seed into it from above.
    private static void PlaceFeeder(FeederStyle style, Vector2 spot, SeedType seed)
    {
        Feeder feeder = new Feeder(style);
        feeder.PlaceAt(new Vector3(spot.X, 0f, spot.Y));
        engine.World.FlushChanges();
        for (int i = 0; i < 4; i++)
        {
            engine.FoodSpawner.ThrowFood(feeder.Position, feeder.Position.Y + feeder.Info.CatchHeight + 1f, new() { [seed] = 1.5f });
            Advance(0.5f);
        }
    }
}
