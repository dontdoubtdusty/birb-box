using System.Numerics;
using Raylib_cs;
using BirbEngine;

// Recording play and playing it back (tool runs, Birb Engine Input; format in ../claude/kit/tools/README.md):
//   BirbCube.exe --run record --seed 1 [--seconds 30]
//       you play a throwaway world from the seed (no sound, never saved) until you close the window, quit from the
//       Esc menu, or the seconds run out. Every frame's input goes to Reports\record\last-input.txt (and a dated
//       copy), with how the world looked at the end.
//   BirbCube.exe --run replay [--in <file>]
//       plays that recording back in the same throwaway world, frame for frame, and checks the world ends the same.
//       REPLAY PASS means the game did exactly what it did for the player: the base for bug replays and chaos runs.
//       A recording saved by chaos mode (ChaosRun.cs, Reports\chaos\found\) is played by ChaosRun.Replay instead.
// Both run in a sandbox folder (Assets.UseSandbox), so nothing clicked can change the player's files.
public static class InputRuns
{
    // Lets the player play while every frame of input is kept, then saves the recording.
    public static void Record(GameEngine engine, ToolRun run, float? maxSeconds)
    {
        Input.Use(new RealInput());
        Input.StartRecording();
        while (!Raylib.WindowShouldClose() && !engine.Menu.QuitRequested && (maxSeconds == null || run.SimSeconds < maxSeconds))
        {
            Input.NextFrame();
            run.Tick(engine.PlayFrame, Input.GetFrameTime());
        }
        List<InputFrame> frames = Input.StopRecording();

        InputRecording recording = new();
        recording.Header["app"] = "Birb Cube";
        recording.Header["version"] = GameEngine.Version;
        recording.Header["seed"] = run.Seed.ToString();
        recording.Header["species"] = SpeciesList();
        recording.Frames.AddRange(frames);
        recording.End.AddRange(EndState(engine, run.SimSeconds));

        string dated = Path.Combine(run.OutFolder, $"input-{DateTime.Now:yyyy-MM-dd_HHmmss}_seed{run.Seed}.txt");
        recording.Save(dated);
        recording.Save(Path.Combine(run.OutFolder, "last-input.txt"));

        run.Report.Check("input recorded", frames.Count > 0, $"{frames.Count} frames, {recording.Seconds:0.0} s");
        run.Report.Check("no errors", run.Report.ErrorCount == 0, run.Report.ErrorCount == 0 ? "" : $"{run.Report.ErrorCount}, see Errors");
        run.Report.Line("Recording", Path.GetFileName(dated));
        foreach (string line in recording.End) run.Report.Line("End state", line);
    }

    // Plays a recording back and compares how the world ends with how it ended for the player.
    public static void Replay(GameEngine engine, ToolRun run)
    {
        Report report = run.Report;
        if (!File.Exists(run.InputFile))
        {
            report.Check("the recording exists", false, run.InputFile + " (make one with --run record)");
            return;
        }
        InputRecording recording = InputRecording.Load(run.InputFile);
        if (recording.Header.ContainsKey("chaos"))
        {
            ChaosRun.Replay(engine, run, recording);    // a chaos find: did its problem happen again?
            return;
        }
        report.Line("Recording", $"{Path.GetFileName(run.InputFile)}: {recording.Frames.Count} frames, {recording.Seconds:0.0} s, made with {recording.Header.GetValueOrDefault("version", "?")}");
        if (recording.Header.GetValueOrDefault("version") != GameEngine.Version) report.Line("Notes", "recorded with another version; a different ending may be a real change, not a bug");
        if (recording.Seed != run.Seed) report.Line("Notes", $"recorded with seed {recording.Seed}, replayed with seed {run.Seed}");
        if (recording.Header.GetValueOrDefault("species") != SpeciesList()) report.Line("Notes", "the species in the cube differ from the recording's");

        ReplayInput source = new(recording.Frames);
        Input.Use(source);
        int sizeDiffers = 0;
        string firstSize = "";
        bool closed = false;
        while (!source.Finished)
        {
            if (Raylib.WindowShouldClose()) { closed = true; break; }
            Input.NextFrame();
            InputFrame f = Input.Frame;
            if (f.ScreenWidth > 0 && (f.ScreenWidth != Raylib.GetScreenWidth() || f.ScreenHeight != Raylib.GetScreenHeight()))
            {
                if (sizeDiffers++ == 0) firstSize = $"frame {source.Position}: recorded {f.ScreenWidth}x{f.ScreenHeight}, now {Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()}";
                if (!Raylib.IsWindowFullscreen()) Raylib.SetWindowSize(f.ScreenWidth, f.ScreenHeight);
            }
            run.Tick(engine.PlayFrame, Input.GetFrameTime());
        }

        List<string> now = EndState(engine, run.SimSeconds);
        List<string> differences = new();
        for (int i = 0; i < Math.Max(now.Count, recording.End.Count); i++)
        {
            string was = i < recording.End.Count ? recording.End[i] : "(nothing)";
            string got = i < now.Count ? now[i] : "(nothing)";
            if (was != got) differences.Add($"recorded: {was}\n  replayed: {got}");
        }

        report.Check("the replay ran to the end", !closed, closed ? $"window closed at frame {source.Position} of {recording.Frames.Count}" : "");
        report.Check("the window was the recorded size", sizeDiffers == 0, sizeDiffers == 0 ? "" : $"{sizeDiffers} frames differ, first {firstSize}");
        report.Check("the world ends as it did for the player", differences.Count == 0, differences.Count == 0 ? $"{now.Count} lines match" : $"{differences.Count} of {now.Count} lines differ, see Differences");
        report.Check("no errors", report.ErrorCount == 0, report.ErrorCount == 0 ? "" : $"{report.ErrorCount}, see Errors");
        foreach (string d in differences) report.Line("Differences", d);
        foreach (string line in now) report.Line("End state", line);
    }

    // How the world and the player's view stand: the smoke test's world lines plus what input changes directly.
    // Any difference here means the replay did not do what the player did.
    internal static List<string> EndState(GameEngine engine, double simSeconds)
    {
        List<string> lines = SmokeTest.WorldLines(engine, simSeconds);
        lines.Add($"paused {engine.Paused}, speed {engine.SimSpeed:0.##}, box on {engine.Projector.IsOn}, showing {engine.Mode.Showing}, Designer open {engine.Designer.IsOpen}");
        lines.Add($"view centre ({engine.View.Center.X:0.000}, {engine.View.Center.Y:0.000}), turned {engine.View.Yaw:0.0000}, camera distance {engine.Camera.Distance:0.000}, pitch {engine.Camera.Pitch:0.0000}, hologram view {engine.Camera.InHologramView}");
        lines.Add($"picked bird {engine.SelectedBird?.Name ?? "none"}, followed bird {engine.FollowedBird?.Name ?? "none"}, feeders {World.Instance.GetAllEntities<Feeder>().Count}");
        lines.Add($"feathers {engine.Feathers.Total}, kinds collected {engine.Feathers.CollectedCount}");
        return lines;
    }

    private static string SpeciesList() => string.Join(", ", Birds.All.Select(s => s.Key));
}
