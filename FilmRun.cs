using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// Planned video clips of the real game (--run film [--scenes tony-stark] [--out <folder>]): the same throwaway garden as the
// check pictures, filmed by Birb Engine's ClipRecorder, each scene as
// <out>/<name>.mp4 and a small copy to send people. Every frame is stepped by hand,
// so a clip is smooth at normal game speed however slowly it draws. The world moves on and is never saved.
public static class FilmRun
{
    public const int Fps = 60;
    private const float AlienGreen = 0.30f;    // the hands' color in clips (owner's wish), only in this run

    public static void Run(GameEngine e, ToolRun run)
    {
        Begin(e, run);
        if (!shots.Always("garden set-up", Garden)) { shots.Finish(); return; }

        // How the Tony Stark move works: the cube in the room, a double-click and the hands push it apart and you are in the
        // garden, a while among the birds, and a double-click back out. Nothing but the game itself, at its own speed.
        shots.Scene("tony-stark", () =>
        {
            engine.Hands.Hue = AlienGreen;
            engine.HideUi = true;
            FairCover(0.3f);
            Hour(engine.Clock.Sunset - 2.2f);
            engine.View.JumpTo(ClearGround(3f, avoidFeeders: true) ?? home);
            Far();
            ParkMouse();
            Cast();
            Film("tony-stark", () =>
            {
                Play(1.6f);
                DoubleClick();
                if (!engine.Camera.InHologramView) throw new InvalidOperationException("the double-click did not open the cube");
                Play(5.6f);
                DoubleClick();
                if (engine.Camera.InHologramView) throw new InvalidOperationException("the double-click did not lead back out");
                Play(2.4f);
            });
        });

        // Pouring as a player does it: a tap, a long hold in one place, then a hold while dragging. From the chair, then leaned in.
        // The birds about have just eaten, so what they do is how birds that aren't hungry take a pour.
        shots.Scene("pour", () =>
        {
            engine.Hands.Hue = AlienGreen;
            engine.HideUi = true;
            FairCover(0.3f);
            Hour(12f);
            engine.View.JumpTo(ClearGround(3f, avoidFeeders: true) ?? home);
            ScriptedInput script = (ScriptedInput)Input.Source!;
            foreach (bool near in new[] { false, true })
            {
                if (near) Close(); else Far();
                ParkMouse();
                Cast();
                foreach (Food food in World.Instance.GetAllEntities<Food>().Where(food => food.Feeder == null)) World.Instance.RemoveEntity(food);
                foreach (Bird bird in World.Instance.GetAllEntities<Bird>()) bird.EatUp();
                World.Instance.FlushChanges();
                engine.Bucket.Bucket.Empty();
                engine.Bucket.Bucket.Pour(SeedType.Corn, 40f);
                Vector2 from = OnGround(-0.2f, 0.9f), to = OnGround(1.6f, 1.3f);
                Film(near ? "pour-close" : "pour-far", () =>
                {
                    Mouse(from);
                    Play(0.5f);
                    script.Hold(MouseButton.Right);
                    Play(0.1f);
                    script.Release(MouseButton.Right);
                    Play(1.2f);
                    script.Hold(MouseButton.Right);
                    Play(2.4f);
                    for (int i = 1; i <= 90; i++) { Mouse(Vector2.Lerp(from, to, i / 90f)); Play(1f / Fps); }
                    script.Release(MouseButton.Right);
                    Play(2.5f);
                });
            }

            // Where a spot on the ground (scene x and z) is on the screen
            Vector2 OnGround(float x, float z) => Raylib.GetWorldToScreen(new Vector3(x, 0f, z), engine.Camera.HologramCamera);
            void Mouse(Vector2 at) => script.SetMousePosition((int)at.X, (int)at.Y);
        });
        shots.Finish();

        void Film(string name, Action play)
        {
            engine.Clips.Film(Path.Combine(run.OutFolder, name + ".mp4"), Fps, play, small: true);
            run.Report.Line("Clip", engine.Clips.LastFile);
            run.Report.Line("Small copy", engine.Clips.LastSmallFile);
        }
    }

    // Birds and seed in front of where the dive ends, just before filming, so nobody has wandered off. They are living birds:
    // they eat, look about and blink as they like. Places are in the cube: x to the right, z toward you.
    private static void Cast()
    {
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>().ToList()) World.Instance.RemoveEntity(bird);
        (Species Species, int Look, float X, float Z)[] cast =
        {
            (Species.Emberwing, 0, -0.35f, 1.5f), (Species.Gildfinch, 0, 0.75f, 2.0f), (Species.DuskDove, 0, -1.6f, 0.9f),
            (Species.Frostcrest, 0, 1.45f, 0.7f), (Species.Emberwing, 1, 0.4f, -0.2f), (Species.Gildfinch, 0, -1.0f, 2.1f),
        };
        foreach (var (species, look, x, z) in cast)
        {
            Vector3 at = engine.View.ToWorld(engine.View.SceneToBox(new Vector3(x, 0f, z)));
            Bird bird = new(species, "") { Quiet = true, Heading = MathF.Atan2(-x, 4.4f - z) + (x > 0f ? -0.6f : 0.6f) - engine.View.Yaw };
            bird.UseLook(species.Looks[look]);
            bird.Position = new Vector3(at.X, Terrain.HeightAt(at) + bird.GroundY, at.Z);
            World.Instance.AddEntity(bird);
            // Its favorite seed right in front of it, plenty, so it stays where the camera looks
            bird.ArriveHungry();
            Vector3 meal = at + 0.45f * new Vector3(MathF.Sin(bird.Heading), 0f, MathF.Cos(bird.Heading));
            engine.FoodSpawner.ThrowFood(meal, Terrain.HeightAt(meal) + 0.5f, new() { [bird.FavoriteSeed] = 1.5f });
        }
        World.Instance.FlushChanges();
    }

    // Whole frames of the game at normal speed.
    private static void Play(float seconds)
    {
        for (int i = 0; i < seconds * Fps; i++)
        {
            engine.ShotUpdate(1f / Fps);
            engine.ShotDraw();
        }
    }

    // The player's own double-click, on a spot with no bird or feeder under it (those take the click for themselves).
    private static void DoubleClick()
    {
        ScriptedInput script = (ScriptedInput)Input.Source!;
        Vector2 spot = EmptySpot();
        script.SetMousePosition((int)spot.X, (int)spot.Y);
        Play(1f / Fps);
        for (int click = 0; click < 2; click++)
        {
            script.Hold(MouseButton.Left);
            Play(2f / Fps);
            script.Release(MouseButton.Left);
            Play(4f / Fps);
        }
    }

    // In the room, tries spots across the lower middle of the cube until the game says nothing is under the mouse.
    private static Vector2 EmptySpot()
    {
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        if (engine.Camera.InHologramView) return new(w * 0.5f, h * 0.06f);    // the open sky; the birds are large and close here
        foreach (float y in new[] { 0.56f, 0.60f, 0.52f })
            foreach (float x in new[] { 0.5f, 0.44f, 0.56f, 0.40f, 0.60f })
            {
                Vector2 at = new(w * x, h * y);
                bool taken = World.Instance.GetAllEntities<Entity>().Any(e => e is Bird or Feeder &&
                    Vector2.Distance(Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(e.Position)), engine.Camera.HologramCamera), at) < 90f);
                if (!taken) return at;
            }
        throw new InvalidOperationException("no empty spot to click");
    }
}
