using Raylib_cs;
using BirbEngine;

// Chaos mode (--run chaos [--seed <n>] [--minutes 5] [--plant], Chaos.bat; tools plan Phase 4, Chaos Chick persona).
// Birb Engine Chaos mashes random keys and mouse through Birb Engine Input for a stretch of sim time, in a throwaway world with
// the box powered on, while the shared rules (GameRules.cs) are checked after every frame. This file says what is
// worth mashing in Birb Cube and what "closing the window mid-drag" does here (the save and settings written).
// Everything is written into a sandbox folder (Assets.UseSandbox), never the player's files.
//
// Every new kind of error, and the first break of each rule, is saved to Reports\chaos\found\ as an input recording;
// --run replay --in <that file> plays it back (InputRuns hands chaos recordings to Replay below) and says whether
// it happened again at the same frame. --plant adds a crash on the K key, to prove a find can be played back.
public static class ChaosRun
{
    private const float DefaultMinutes = 5f;
    private const KeyboardKey PlantKey = KeyboardKey.K;

    // Plays chaos and writes the report.
    public static void Run(GameEngine engine, ToolRun run)
    {
        bool plant = run.Args.Has("--plant");
        float minutes = float.TryParse(run.Args.Value("--minutes"), out float m) && m > 0f ? m : DefaultMinutes;
        run.Report.Line("World", $"species in the cube: {SpeciesList()}");
        run.Report.Line("World", $"{minutes:0.#} sim minutes of chaos{(plant ? $", with a planted crash on {PlantKey}" : "")}");

        PowerOn(engine, run);
        Chaos chaos = Make(engine, run, plant);
        chaos.Share("Esc menu open", () => engine.Menu.IsOpen);
        chaos.Share("Designer open", () => engine.Designer.IsOpen);
        chaos.Share("game paused", () => engine.Paused);
        chaos.Share("in the store", () => engine.Mode.InStore);
        chaos.Share("carrying a feeder", () => engine.Placer.Carried != null);
        chaos.Share("a bird picked", () => engine.SelectedBird != null);
        chaos.Share("following a bird", () => engine.FollowedBird != null);
        chaos.Run(minutes * 60f);
        chaos.Finish();
    }

    // Plays a recording a chaos run saved, with the same set-up, and reports whether its problem happens again.
    public static void Replay(GameEngine engine, ToolRun run, InputRecording recording)
    {
        bool plant = recording.Header.ContainsKey("chaos-plant");
        if (recording.Header.GetValueOrDefault("version") != GameEngine.Version) run.Report.Line("Notes", "recorded with another version; a different result may be a real change, not a fix");
        if (recording.Seed != run.Seed) run.Report.Line("Notes", $"recorded with seed {recording.Seed}, replayed with seed {run.Seed}");
        if (recording.Header.GetValueOrDefault("species") != SpeciesList()) run.Report.Line("Notes", "the species in the cube differ from the recording's");
        PowerOn(engine, run);
        Make(engine, run, plant).Replay(recording);
    }

    // Turns the box on and runs idle frames until it is up, so chaos starts in the garden rather than a dark room.
    // The same in a chaos run and its replay; these frames are not part of the recording.
    private static void PowerOn(GameEngine engine, ToolRun run)
    {
        engine.Projector.TurnOn();
        bool on = run.AdvanceUntil(() => engine.Projector.Ready, 20f, dt => { Input.NextFrame(); engine.PlayFrame(dt); });
        run.Report.Check("the box powers on", on);
    }

    // The Chaos runner with Birb Cube's plan, rules, frame and close step.
    private static Chaos Make(GameEngine engine, ToolRun run, bool plant)
    {
        ChaosPlan plan = Plan(plant);
        void Frame(float dt)
        {
            if (plant && Input.IsKeyPressed(PlantKey)) throw new InvalidOperationException($"planted crash: {PlantKey} was pressed (Chaos.bat plant)");
            engine.PlayFrame(dt);
        }
        Chaos chaos = new(run, plan, Frame)
        {
            Header = () =>
            {
                Dictionary<string, string> h = new() { ["app"] = "Birb Cube", ["version"] = GameEngine.Version, ["species"] = SpeciesList() };
                if (plant) h["chaos-plant"] = PlantKey.ToString();
                return h;
            },
            State = () => InputRuns.EndState(engine, 0),
            CloseMidAction = () =>
            {
                engine.Saves.SaveText(engine);    // what quitting writes (the save itself is off in tool runs)
                Settings.Save(engine);            // into the sandbox
            },
        };
        foreach ((string name, Func<string?> broken) in GameRules.All(engine)) chaos.Rule(name, broken);
        return chaos;
    }

    // What is worth pressing: the keys the game reads, the parts of the screen with things on them, the menu keys.
    private static ChaosPlan Plan(bool plant)
    {
        ChaosPlan plan = new();
        foreach (KeyboardKey k in new[] { KeyboardKey.W, KeyboardKey.A, KeyboardKey.S, KeyboardKey.D }) plan.Keys.Add((k, 3f));
        foreach (KeyboardKey k in new[] { KeyboardKey.LeftShift, KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three })
            plan.Keys.Add((k, 2f));
        foreach (KeyboardKey k in new[] { KeyboardKey.Space, KeyboardKey.P, KeyboardKey.B }) plan.Keys.Add((k, 0.5f));    // pause and the Designer: often enough, not all run
        foreach (KeyboardKey k in new[] { KeyboardKey.Minus, KeyboardKey.Equal, KeyboardKey.KpAdd, KeyboardKey.KpSubtract, KeyboardKey.Kp1, KeyboardKey.Kp2, KeyboardKey.Kp3,
                                          KeyboardKey.Enter, KeyboardKey.KpEnter, KeyboardKey.Backspace, KeyboardKey.LeftAlt, KeyboardKey.RightShift })
            plan.Keys.Add((k, 1f));
        plan.Keys.Add((KeyboardKey.F9, 0.2f));    // a screenshot, into the sandbox
        plan.Keys.Add((KeyboardKey.F1, 0.2f));    // the wiki; Birb Engine does not open the browser in a tool run
        if (plant) plan.Keys.Add((PlantKey, 1f));
        plan.MenuKeys.Add(KeyboardKey.Escape);
        plan.MenuKeys.Add(KeyboardKey.Tab);
        plan.WayOut("close the Esc menu", () => GameEngine.Instance.Menu.IsOpen, 4f, KeyboardKey.Escape);
        plan.WayOut("close the Designer", () => GameEngine.Instance.Designer.IsOpen, 10f, KeyboardKey.Escape, KeyboardKey.B);
        plan.WayOut("unpause", () => GameEngine.Instance.Paused, 6f, KeyboardKey.P);
        plan.Never.Add(KeyboardKey.F);            // fullscreen would take over the screen and change the window size mid-run

        plan.Areas.Add((new Rectangle(0.2f, 0.15f, 0.6f, 0.7f), 4f));    // the cube and the room
        plan.Areas.Add((new Rectangle(0f, 0f, 0.2f, 1f), 2f));           // left column
        plan.Areas.Add((new Rectangle(0.8f, 0f, 0.2f, 1f), 2f));         // right column
        plan.Areas.Add((new Rectangle(0f, 0.8f, 1f, 0.2f), 2f));         // bucket and table along the bottom
        plan.Areas.Add((new Rectangle(0f, 0f, 1f, 0.15f), 1f));          // top
        return plan;
    }

    private static string SpeciesList() => string.Join(", ", Birds.All.Select(s => s.Key));
}
