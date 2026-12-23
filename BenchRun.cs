using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// The bench (--run bench [--scenes a,b], Bench.bat): a throwaway world (never saved, default settings, no sound)
// set up as the garden with as many birds as the game allows, then the scenes below, each played as fast as the PC
// can with vsync off while the ring turns slowly. Birb Engine Bench times every frame into a CSV beside the report; the
// kit's bench-compare.js compares it with the run before (../claude/kit/tools/README.md, "Bench"). Each scene puts
// things back as it found them, so any one can run alone.
public static class BenchRun
{
    private const float TurnSpeed = 0.3f;    // radians per sim second the ring turns during a scene

    // The garden, then every scene asked for.
    public static void Run(GameEngine e, ToolRun run)
    {
        Stage(e);
        Bench bench = new(run, engine.ShotUpdate, engine.ShotDraw);
        try { Crowd(); }
        catch (Exception x)
        {
            run.Report.Check("garden set-up", false, x.Message);
            bench.Finish();
            return;
        }
        run.Report.Check("garden set-up", true);
        run.Report.Line("Bench", $"{World.Instance.GetAllEntities<Bird>().Count} birds in the garden");

        // The room as the player sees it at noon, leaned in over the cube, panels showing.
        bench.Scene("garden", () => { Close(); ParkMouse(); }, Turning(MathF.PI), Far);

        // The same with a full bucket pouring: its loose grains, the falling seed and the pile.
        bench.Scene("pour", () =>
        {
            Close();
            ParkMouse();
            engine.Bucket.Bucket.Empty();
            engine.Bucket.Bucket.Pour(SeedType.Corn, SeedBucket.Capacity);
            Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(Terrain.OnGround(new Vector3(home.X, 0f, home.Y + 1.5f)))), engine.Camera.HologramCamera);
            Input.SetMousePosition((int)at.X, (int)at.Y);
            ((ScriptedInput)Input.Source).Hold(MouseButton.Right);
            Frames(60);
            if (!engine.Pour.IsPouring) throw new InvalidOperationException("the bucket is not pouring");
        },
        _ => { if (engine.Bucket.Bucket.Total < 50f) engine.Bucket.Bucket.Pour(SeedType.Corn, 50f); },
        () =>
        {
            ((ScriptedInput)Input.Source).Release(MouseButton.Right);
            engine.Bucket.Bucket.Empty();
            ParkMouse();
            Far();
        });

        // The same in full rain.
        bench.Scene("rain", () => { Close(); Rain(1f); ParkMouse(); }, Turning(MathF.PI), () => { ClearSky(); Far(); });

        // Standing in the garden by the feeders, looking around.
        bench.Scene("hologram", () =>
        {
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
        },
        t =>
        {
            Turning(MathF.PI)(t);
            engine.Camera.HoloPitch = 0.3f + 0.15f * MathF.Sin(t * 0.5f);
        },
        () =>
        {
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
        });

        // The Gilded Granary on the box, as after pressing SHOP on the rocker.
        bench.Scene("store", () =>
        {
            engine.Mode.SwitchTo(BoxScene.Store);
            engine.Dial.TurnToFace(MathF.PI);
            FramesUntil(() => engine.Mode.Showing == BoxScene.Store && !engine.Mode.IsSwitching, 300, "the switch to the store");
            ParkMouse();
        },
        Turning(MathF.PI),
        () =>
        {
            engine.Mode.SwitchTo(BoxScene.Birds);
            FramesUntil(() => engine.Mode.Showing == BoxScene.Birds && !engine.Mode.IsSwitching, 300, "the switch back to the birds");
        });

        // Standing by the pond at sunset under scattered clouds: the sky and its reflection at their busiest.
        bench.Scene("sunset", () =>
        {
            Hour(engine.Clock.Sunset - 0.15f);
            FairCover(0.45f);
            if (Pool.Current != null) engine.View.JumpTo(Pool.Current.Lobes[0].Center);
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.2f;
        },
        Turning(MathF.PI),
        () =>
        {
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            engine.View.JumpTo(home);
            Hour(12f);
        });

        bench.Finish();
    }

    // The shots' garden, then more arrivals until the garden holds as many birds as the game allows.
    private static void Crowd()
    {
        Garden();
        for (int i = 0; i < 100 && World.Instance.GetAllEntities<Bird>().Count < SimTuning.Now.MaxBirds; i++)
        {
            engine.BirdSpawner.SpawnArrival();
            engine.World.FlushChanges();
        }
        Advance(30f);    // they fly in and settle
    }

    // A camera path that turns the ring slowly from a facing, the way a player turns it to look around.
    private static Action<float> Turning(float from) => t => engine.Dial.TurnToFace(from + TurnSpeed * t);
}
