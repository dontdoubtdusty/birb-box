using System.Numerics;
using Raylib_cs;
using BirbEngine;

// What the picture and bench runs share (wiki-shots in WikiShots.cs, shots in CheckShots.cs, bench in BenchRun.cs):
// the window size, stepping the game with a set time step, the garden every scene starts from, and small set-up
// helpers. A picture run calls Begin (a bench calls Stage), then uses these with `using static ShotStage;` so its scenes read as plain steps.
public static class ShotStage
{
    internal const float Step = 1f / 30f;                   // sim seconds per update, the same every run
    private const int Width = 1600, Height = 900;           // the window while shooting
    // The room camera: as the game starts, and leaned in over the cube for close pictures of the garden.
    private const float FarDistance = 29f, FarPitch = 0.45f;
    private const float CloseDistance = 18f, ClosePitch = 0.6f;

    internal static GameEngine engine = null!;
    internal static Shots shots = null!;
    internal static Vector2 home;                           // the feeders' spot, where the birds gather

    // Sizes the window, so every run draws the same number of pixels.
    internal static void Stage(GameEngine e)
    {
        engine = e;
        Raylib.SetWindowSize(Width, Height);
        Frames(3);
    }

    // Sizes the window and starts a shots run whose pictures are this game's own screenshots of the next frame.
    internal static void Begin(GameEngine e, ToolRun run)
    {
        Stage(e);
        shots = new Shots(run, (path, crop) =>
        {
            Frames(3);    // a few settling frames, then the next one saved
            engine.Window.RequestScreenshot(path, crop);
            Frames(1);
        });
    }

    // The box on at noon, both feeders filled on clear ground near the middle, and birds flown in for them (they may have
    // wandered out of view by the end). Turned to face north, the side every picture is set up for; new worlds face south.
    internal static void Garden()
    {
        engine.View.Yaw = 0f;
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
    }

    // ---------------- STEPPING THE GAME ----------------

    // Runs the simulation forward without drawing. Windows' messages are read now and then, so the window stays responsive.
    internal static void Advance(float seconds)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(seconds / Step));
        for (int i = 0; i < steps; i++)
        {
            engine.ShotUpdate(Step);
            if (i % 60 == 0) Raylib.PollInputEvents();
        }
    }

    // Steps without drawing until the condition holds; fails after maxSeconds of sim time.
    internal static void AdvanceUntil(Func<bool> done, float maxSeconds, string what)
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
    internal static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            engine.ShotUpdate(Step);
            engine.ShotDraw();
        }
    }

    // Draws frames until the condition holds; fails after maxFrames.
    internal static void FramesUntil(Func<bool> done, int maxFrames, string what)
    {
        for (int i = 0; !done(); i++)
        {
            if (i >= maxFrames) throw new InvalidOperationException($"{what} didn't happen within {maxFrames} frames");
            Frames(1);
        }
    }

    // ---------------- SETTING THINGS UP ----------------

    // The room camera leaned in over the cube, or back where it starts.
    internal static void Close() { engine.Camera.Distance = CloseDistance; engine.Camera.Pitch = ClosePitch; }
    internal static void Far() { engine.Camera.Distance = FarDistance; engine.Camera.Pitch = FarPitch; }

    // Puts the mouse at the top middle of the window, over the cabin wall, where it shows no tag and calls no hand.
    internal static void ParkMouse()
    {
        Input.SetMousePosition(Raylib.GetScreenWidth() / 2, 4);
        Frames(2);
    }

    // Sets today's hour and holds the clock there, so the light stays put.
    internal static void Hour(float hour)
    {
        engine.Clock.SetHour(hour);
        engine.Clock.Held = true;
        engine.Clock.Refresh();
    }

    // Starts a rain spell and waits for it to build all the way, then holds the weather.
    internal static void Rain(float strength)
    {
        engine.Weather.Held = false;
        engine.Weather.StartRain(strength);
        AdvanceUntil(() => engine.Weather.Cloud >= 0.99f && engine.Weather.Rain >= strength * 0.98f, 240f, "the rain building up");
        engine.Weather.Held = true;
    }

    // Clears up and waits for a fully clear sky, then holds the weather.
    internal static void ClearSky()
    {
        engine.Weather.Held = false;
        engine.Weather.ClearUp(engine.Clock.Season);
        AdvanceUntil(() => engine.Weather.Cloud <= 0.01f && engine.Weather.Rain <= 0f, 240f, "the sky clearing");
        engine.Weather.Held = true;
    }

    // Clears any rain, sets how cloudy the fair weather is (0 clear), then holds the weather and waits for the drifting clouds to match.
    internal static void FairCover(float cover)
    {
        ClearSky();
        engine.Weather.SetFairCover(cover);
        AdvanceUntil(() => MathF.Abs(engine.Weather.Cover - MathF.Max(cover, engine.Weather.Cloud)) < 0.01f, 240f, "the clouds settling");
    }

    // Lets any running event finish, so the next one can be fired.
    internal static void WaitForQuiet() => AdvanceUntil(() => engine.Story.Running == null, 240f, "the running event ending");

    // The middle of the patch in view, for an event that has to happen where the picture is taken.
    internal static Vector3 ViewMiddle() => new Vector3(engine.View.Center.X, 0f, engine.View.Center.Y);

    // The bird nearest a spot, or null if there are none.
    internal static Bird? NearestBird(Vector2 spot) =>
        World.Instance.GetAllEntities<Bird>().OrderBy(b => Vector2.Distance(MathEx.Flat(b.Position), spot)).FirstOrDefault();

    // How many murmuration birds are inside the cube.
    internal static int FlockInView() =>
        World.Instance.GetAllEntities<Bird>().Count(b => b.FlockMember && engine.View.Contains(b.Position));

    // A spot well inside the world with no water within the reach and no rock close by (and, if asked, no feeder
    // within a few steps), nearest the middle first.
    internal static Vector2? ClearGround(float waterReach, bool avoidFeeders)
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
    internal static void PlaceFeeder(FeederStyle style, Vector2 spot, SeedType seed)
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
