using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// The wiki's pictures (BirbCube.exe --wiki-shots <folder>, run by tools/make-wiki-images.ps1; the same as the tool
// run --run wiki-shots --out <folder>). The game starts a throwaway world (never saved, default settings, no sound),
// sets up one scene after another, saves each as <folder>/<name>.png and quits. The names are the ones
// resources/wiki.txt asks for with "@image shot:<name>". The scenes build on each other, so all of them always run
// (--scenes is for the shots mode, CheckShots.cs). A scene that fails is noted in the report (last.txt in the folder)
// and the rest still run. Stepping and set-up helpers are in ShotStage.cs.
public static class WikiShots
{
    // The bird portraits are cut from around a bird standing in the garden.
    private static readonly Rectangle PortraitCrop = new(0.36f, 0.285f, 0.28f, 0.43f);    // the middle, in shares of the window
    private const float PortraitHeading = 0.6f;             // turned so the bird shows its side and a little of its face
    private const float PortraitDistance = 3.9f;            // how far the camera stands, in bird heights, so every bird fills its picture

    // Runs every scene in order. Each scene is a check in the tool run's report.
    public static void Run(GameEngine e, ToolRun toolRun)
    {
        Begin(e, toolRun);

        // The box on at noon, both feeders filled on clear ground near the middle, and birds gathered round them.
        shots.Always("start", Garden);

        // The room view with every panel, as the player sees it.
        shots.Always("room", () => { ParkMouse(); shots.Picture("room"); });

        // A bird picked, so its card shows in the right column.
        shots.Always("card", () =>
        {
            Bird? bird = NearestBird(home);
            if (bird == null) throw new InvalidOperationException("no bird about");
            engine.SelectedBird = bird;
            engine.View.Zoom = 1.6f;
            engine.JumpToBird(bird);
            Frames(10);
            ParkMouse();
            shots.Picture("card");
            engine.SelectedBird = null;
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
        });

        // From here on, the room and the hologram only.
        shots.Always("feeders", () =>
        {
            engine.HideUi = true;
            Close();
            engine.View.Zoom = 1.3f;
            Frames(10);
            shots.Picture("feeders");
            engine.View.Zoom = 1f;
        });

        // The control deck close up.
        shots.Always("deck", () =>
        {
            Vector3 at = ControlDeck.FacePoint(0f, -0.4f);
            engine.Camera.ShotPose = (at + new Vector3(-2.2f, 3.6f, 5f), at);
            Frames(3);
            shots.Picture("deck");
            engine.Camera.ShotPose = null;
        });

        // Standing in the garden by the feeders through a day, then in the rain.
        shots.Always("hologram", () =>
        {
            Far();
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.3f;
            Advance(8f);    // the hands drop away and the chat lines fade
            shots.Picture("hologram");
        });
        shots.Always("dawn", () => { Hour(engine.Clock.Sunrise + 0.4f); Advance(8f); shots.Picture("dawn"); });
        shots.Always("dusk", () => { Hour(engine.Clock.Sunset - 0.4f); Advance(8f); shots.Picture("dusk"); });
        shots.Always("rain", () =>
        {
            Hour(13f);
            Rain(1f);
            Advance(8f);
            shots.Picture("rain");
            ClearSky();
        });
        shots.Always("room view", () =>
        {
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            Advance(2f);
            Hour(11f);
        });

        // The pond, leaned in over the cube.
        shots.Always("pool", () =>
        {
            if (Pool.Current == null) throw new InvalidOperationException("this world has no pool");
            Close();
            engine.View.JumpTo(Pool.Current.Lobes[0].Center);
            engine.View.Zoom = 0.9f;
            Frames(10);
            shots.Picture("pool");
            engine.View.Zoom = 1f;
        });

        // A few piles of poured seed, close up, away from the feeders.
        shots.Always("seed", () =>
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
            shots.Picture("seed");
            engine.View.Zoom = 1f;
        });

        // The hawk, fired the way the tools panel does, over the feeders.
        shots.Always("hawk", () =>
        {
            engine.View.JumpTo(home);
            engine.FoodSpawner.ScatterInView(8, engine.View);
            Advance(15f);
            WaitForQuiet();
            engine.Story.Fire("hawk", ViewMiddle());
            if (engine.Story.Running == null) throw new InvalidOperationException("the hawk would not fire");
            // It flies in from past the world's edge; take the picture as it crosses the middle of the view.
            AdvanceUntil(() => engine.Story.Running is HawkShadow h && Vector2.Distance(h.Position, engine.View.Center) < 2f, 40f, "the shadow reaching the view");
            shots.Picture("hawk");
        });

        // The store, with feathers held so its shelves are stocked, turned to face the camera.
        shots.Always("store", () =>
        {
            engine.HideUi = false;
            engine.Feathers.Add(FeatherTiers.All[0], 14);
            engine.Feathers.Add(FeatherTiers.All[1], 6);
            engine.View.Yaw = MathF.PI;
            engine.Mode.SwitchTo(BoxScene.Store);
            AdvanceUntil(() => engine.Mode.Showing == BoxScene.Store && !engine.Mode.IsSwitching, 15f, "the switch to the store");
            Hour(12f);
            ParkMouse();
            shots.Picture("store");
        });
        shots.Always("store-night", () => { engine.HideUi = true; Hour(22f); Advance(3f); shots.Picture("store-night"); });
        shots.Always("back to the birds", () =>
        {
            engine.Mode.SwitchTo(BoxScene.Birds);
            AdvanceUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 15f, "the switch back to the birds");
            engine.View.Yaw = 0f;
            Hour(12f);
            Far();
        });

        // Each built-in species alone on clear ground, for its page.
        shots.Always("portraits", () =>
        {
            engine.HideUi = true;
            FairCover(0f);
            Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the portraits");
            foreach (Bird old in World.Instance.GetAllEntities<Bird>().ToList()) World.Instance.RemoveEntity(old);
            foreach (Food seed in World.Instance.GetAllEntities<Food>().Where(f => Vector2.Distance(MathEx.Flat(f.Position), spot) < 6f).ToList()) World.Instance.RemoveEntity(seed);
            engine.Paused = true;
            engine.View.JumpTo(spot);
            engine.View.Zoom = 3f;
            foreach (Species species in new[] { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Frostcrest })
            {
                Bird bird = new Bird(species, "") { Quiet = true, Heading = PortraitHeading, Pose = BirdPose.Idle };
                bird.UseLook(species.Looks[0]);
                bird.Position = new Vector3(spot.X, bird.StandY(spot.X, spot.Y), spot.Y);
                World.Instance.AddEntity(bird);
                World.Instance.FlushChanges();
                // From the hologram's space into the room's, where the camera is posed
                HoloCamera camera = engine.Camera;
                Vector3 middle = bird.Position + new Vector3(0f, (bird.Bounds.Max.Y + bird.Bounds.Min.Y) / 2f * bird.Size, 0f);
                Vector3 at = engine.View.BoxToScene(engine.View.ToLocal(middle)) * camera.HoloScale + new Vector3(0f, camera.HoloFloorY, 0f);
                float tall = (bird.Bounds.Max.Y - bird.Bounds.Min.Y) * bird.Size * engine.View.Zoom * camera.HoloScale;
                camera.ShotPose = (at + Vector3.Normalize(new Vector3(0f, 0.35f, 1f)) * tall * PortraitDistance, at);
                Frames(15);
                shots.Picture(species.Key.ToLowerInvariant(), PortraitCrop);
                World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
            }
            engine.Camera.ShotPose = null;
            engine.Paused = false;
            engine.View.Zoom = 1f;
        });

        // The biggest rock with a neighbor in view, a bird on every rock near it. Last, so the pictures above stay the same.
        shots.Always("rocks", () =>
        {
            engine.HideUi = true;
            engine.View.Yaw = 0f;
            Hour(12f);
            FairCover(0f);
            List<Rock> rocks = World.Instance.GetAllEntities<Rock>().ToList();
            Rock middle = rocks.Where(r => RockShape.IsBig(r.Radius)).MaxBy(r => rocks.Count(other => Vector2.Distance(other.Flat, r.Flat) < 3f) + r.Height * 0.5f)!;
            foreach (Bird old in World.Instance.GetAllEntities<Bird>().ToList()) World.Instance.RemoveEntity(old);
            Species[] cast = { Species.Emberwing, Species.Gildfinch, Species.DuskDove };
            int seated = 0;
            foreach (Rock rock in rocks.Where(r => Vector2.Distance(r.Flat, middle.Flat) < 4f).OrderByDescending(r => r.Radius).Take(cast.Length))
            {
                Bird bird = new Bird(cast[seated], "") { Quiet = true, Heading = 0.4f - 0.3f * seated, Pose = BirdPose.Idle };
                bird.UseLook(cast[seated++].Looks[0]);
                bird.Position = rock.TopSpot + new Vector3(0f, bird.GroundY, 0f);
                World.Instance.AddEntity(bird);
            }
            World.Instance.FlushChanges();
            engine.Paused = true;
            engine.View.JumpTo(middle.Flat);
            engine.View.Zoom = 1.8f;
            Close();
            Frames(90);
            shots.Picture("rocks");
            engine.Paused = false;
            engine.View.Zoom = 1f;
        });

        shots.Finish();
    }
}
