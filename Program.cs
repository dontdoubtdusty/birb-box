using System.Runtime.InteropServices;

public class Program
{
    // Plays the game. Two flags for the build and the wiki instead:
    //   --wiki-html <file>    writes the wiki page (Wiki.cs) and wiki-problems.txt beside it if links or pictures are broken, then exits
    //   --wiki-shots <folder> takes the wiki's pictures into the folder (WikiShots.cs), then exits; never touches the save
    static void Main(string[] args)
    {
        int wikiAt = Array.IndexOf(args, "--wiki-html");
        if (wikiAt >= 0 && wikiAt + 1 < args.Length)
        {
            WriteWiki(args[wikiAt + 1]);
            return;
        }
        int shotsAt = Array.IndexOf(args, "--wiki-shots");
        string? shots = shotsAt >= 0 && shotsAt + 1 < args.Length ? Path.GetFullPath(args[shotsAt + 1]) : null;

        try
        {
            GameEngine gameEngine = new GameEngine();
            gameEngine.Run(shots);
        }
        catch (Exception e)
        {
            ReportCrash(e);
        }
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

    // Windows' own message box, so no extra UI library is needed
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}
