using System.Runtime.InteropServices;
using BirbEngine;

public class Program
{
    // Plays the game. Flags for the build, the wiki and tool runs instead:
    //   --wiki-html <file>    writes the wiki page (Wiki.cs) and wiki-problems.txt beside it if links or pictures are broken, then exits
    //   --run <mode> [--seed <n>] [--out <folder>]
    //                         a tool run (Birb Engine Harness, kit format in ../claude/kit/tools/README.md): a throwaway world
    //                         from the seed, never saved; writes a report ending in a verdict line, exit code 0 or 1.
    //                         Modes: smoke (SmokeTest.cs), shots [--scenes a,b] (CheckShots.cs, pictures into --out),
    //                         wiki-shots (WikiShots.cs, pictures into --out), bench [--scenes a,b] (BenchRun.cs, frame times),
    //                         playtest [--minutes <n>] (PlaytestBot.cs, a bot plays; default 60 sim minutes),
    //                         record [--seconds <n>] and replay [--in <file>] (InputRuns.cs),
    //                         chaos [--minutes <n>] [--plant] (ChaosRun.cs, random input; finds go to Reports\chaos\found\),
    //                         crowd (CrowdRun.cs, does any bird stand inside another),
    //                         film [--scenes tony-stark] (FilmRun.cs, planned video clips into --out),
    //                         colors (ColorsRun.cs, text and background pairs for contrast-check.js; Contrast.bat),
    //                         load-check [--save <file>] (LoadCheck.cs: locked, broken and partly unknown saves; run after any save change)
    //   --wiki-shots <folder> the same as --run wiki-shots --out <folder> (tools/make-wiki-images.ps1 uses it)
    static void Main(string[] args)
    {
        int wikiAt = Array.IndexOf(args, "--wiki-html");
        if (wikiAt >= 0 && wikiAt + 1 < args.Length)
        {
            WriteWiki(args[wikiAt + 1]);
            return;
        }
        int shotsAt = Array.IndexOf(args, "--wiki-shots");
        if (shotsAt >= 0 && shotsAt + 1 < args.Length) args = new[] { "--run", "wiki-shots", "--out", args[shotsAt + 1] };
        if (Harness.RequestedMode(args) != null)
        {
            RunTool(args);
            return;
        }

        // One copy per save: a second start brings the running one to the front and quits (Birb Engine SingleInstance).
        using SingleInstance? onlyCopy = SingleInstance.Claim(SaveGame.FilePath);
        if (onlyCopy == null) return;

        // The garden's files have to be readable before anything starts: without them the game would grow a new one.
        while (SaveGame.InUse() is (string file, string why))
        {
            if (!AskAgain("Birb Cube can't open your garden", $"Your garden is safe, but this file can't be opened right now. Another program may be using it, such as a virus scanner or a backup.\n\n{file}\n\n{why}\n\nRetry tries again. Cancel closes Birb Cube and changes nothing.")) return;
        }

        try
        {
            GameEngine gameEngine = new GameEngine();
            gameEngine.Run();
        }
        catch (Exception e)
        {
            ReportCrash(e);
        }
    }

    // A tool run. No message box on a crash: the report holds the error and the exit code says it failed.
    private static void RunTool(string[] args)
    {
        float? seconds = float.TryParse(new Args(args).Value("--seconds"), out float s) ? s : null;    // record only
        Dictionary<string, Action<ToolRun>> modes = new()
        {
            ["smoke"] = run => new GameEngine().RunTool(run, r => SmokeTest.Run(GameEngine.Instance, r)),
            ["wiki-shots"] = run => new GameEngine().RunTool(run, r => WikiShots.Run(GameEngine.Instance, r)),
            ["shots"] = run => new GameEngine().RunTool(run, r => CheckShots.Run(GameEngine.Instance, r)),
            ["film"] = run => { run.Step = 1f / FilmRun.Fps; new GameEngine().RunTool(run, r => FilmRun.Run(GameEngine.Instance, r)); },
            ["bench"] = run => new GameEngine().RunTool(run, r => BenchRun.Run(GameEngine.Instance, r)),
            ["playtest"] = run => new GameEngine().RunTool(run, r => PlaytestBot.Run(GameEngine.Instance, r)),
            ["crowd"] = run => new GameEngine().RunTool(run, r => CrowdRun.Run(GameEngine.Instance, r)),
            ["record"] = run => Sandboxed(run).RunTool(run, r => InputRuns.Record(GameEngine.Instance, r, seconds)),
            ["replay"] = run => Sandboxed(run).RunTool(run, r => InputRuns.Replay(GameEngine.Instance, r)),
            ["chaos"] = run => Sandboxed(run).RunTool(run, r => ChaosRun.Run(GameEngine.Instance, r)),
            ["colors"] = run => new GameEngine().RunTool(run, r => ColorsRun.Run(GameEngine.Instance, r)),
            ["load-check"] = run => Sandboxed(run).RunTool(run, r => LoadCheck.Run(GameEngine.Instance, r)),
        };
        string version = GameEngine.Version.Replace("Birb Cube ", "");
        Harness.Run(args, "Birb Cube", version, modes);
    }

    // A game whose files all go to a throwaway folder beside the run's report (modes driven by input, which can click Save).
    private static GameEngine Sandboxed(ToolRun run)
    {
        Assets.UseSandbox(Path.Combine(run.OutFolder, "sandbox"));
        return new GameEngine();
    }

    // Writes the wiki page for the build. Problems (broken links, missing pictures, or the error that stopped it) go
    // to wiki-problems.txt beside the page and the exit code is 1; with none, an old problems file is removed.
    private static void WriteWiki(string page)
    {
        string full = Path.GetFullPath(page);
        string report = Path.Combine(Path.GetDirectoryName(full)!, "wiki-problems.txt");
        List<string> problems;
        try { problems = Wiki.WriteHtml(full, GameEngine.Version); }
        catch (Exception e) { problems = new() { $"the wiki could not be written: {e}" }; }
        if (problems.Count > 0) File.WriteAllLines(report, problems);
        else File.Delete(report);
        Environment.ExitCode = problems.Count > 0 ? 1 : 0;
    }

    // The game has no console window, so a crash would otherwise close it without a word.
    // This saves the error to crash.txt next to the game and shows it in a Windows message box.
    private static void ReportCrash(Exception e)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "crash.txt");
        string report = $"{GameEngine.Version} crashed at {DateTime.Now}\n\n{e}";
        try
        {
            File.WriteAllText(file, report);
        }
        catch (Exception)
        {
            file = "(could not be saved)";    // the game's folder might not be writable
        }

        const uint ErrorIcon = 0x10;
        MessageBoxW(IntPtr.Zero, $"{e.Message}\n\nThe details were saved to:\n{file}", "Birb Cube crashed", ErrorIcon);
    }

    // Something the player has to read, in a box over the game.
    public static void Tell(string title, string text)
    {
        const uint InfoIcon = 0x40;
        MessageBoxW(IntPtr.Zero, text, title, InfoIcon | InFront);
    }

    // A box with Retry and Cancel. True for Retry.
    private static bool AskAgain(string title, string text)
    {
        const uint RetryCancel = 0x5, WarningIcon = 0x30;
        const int Retry = 4;
        return MessageBoxW(IntPtr.Zero, text, title, RetryCancel | WarningIcon | InFront) == Retry;
    }

    private const uint InFront = 0x10000 | 0x40000;    // brought to the front, and kept above a fullscreen game

    // Windows' own message box, so no extra UI library is needed
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}
