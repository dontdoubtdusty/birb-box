// A file the player can't afford to lose (the save, the settings, the radio's stations), read and written so that nothing gets it replaced by
// a fresh one. Follows Birb Engine's JsonStore, which it can't use as it is: that one writes on the caller's thread and
// does not say what it had to fall back on.
// - Reading: a file another program has open is tried again for a while, then it is an error, never "no file". A file
//   that can't be used is kept under another name and the one before it is used.
// - Writing: in the background, since waiting for the disk can take longer than a frame. A temporary file first, pushed
//   onto the disk, then swapped in; the file it replaces is kept as <name>.prev.json.
// Load, Write and Finish are for the main thread.
public sealed class SafeFile
{
    private const int RetryMs = 2000, RetryEveryMs = 20;    // how long a file in use is tried again

    private readonly string path;
    private byte[] read = Array.Empty<byte>();              // the file as last read
    private readonly List<(byte[] Text, string Tag)> toKeep = new();    // copies that couldn't be made yet: no write goes ahead before them
    private volatile bool unusable;                         // the file on the disk is no good, so it must not become the previous one
    private volatile string? failure;
    private Task writing = Task.CompletedTask;

    public SafeFile(string path) => this.path = path;

    // Why the last write didn't work, or null when it did.
    public string? Failure => failure;

    // Why the file couldn't be used, after a Load that says Previous or Broken.
    public string Problem { get; private set; } = "";

    // The name that file is kept under.
    public string BrokenName { get; private set; } = "";

    // What Load found.
    public enum Found
    {
        Nothing,     // no file: a first start
        File,        // the file, as it should be
        Previous,    // the file was no good (kept as .broken), so the one before it was used
        Broken,      // neither was any good
    }

    // Hands the file's text to use, which throws if it can't do anything with it; then the previous file gets its turn.
    // Throws IOException or UnauthorizedAccessException when a file is there but can't be opened.
    public Found Load(Action<string> use)
    {
        if (ReadBytes(path) is not byte[] file) return Found.Nothing;
        if (TryUse(file, use, out string problem)) return Found.File;

        Problem = problem;
        BrokenName = KeepAs("broken");
        unusable = true;
        byte[]? before = ReadBytes(Named("prev"));
        return before != null && TryUse(before, use, out _) ? Found.Previous : Found.Broken;
    }

    private bool TryUse(byte[] file, Action<string> use, out string problem)
    {
        read = file;
        problem = "";
        try
        {
            use(Decode(file));
            return true;
        }
        catch (Exception e)    // whatever goes wrong here is about what's in the file: it is already read
        {
            problem = e.Message;
            return false;
        }
    }

    // Keeps the file as it was last read as <name>.<tag>.json (or tag2, tag3... if there is another one already).
    // Returns the copy's name. If it can't be made now, the next write makes it first, or doesn't happen.
    public string KeepAs(string tag)
    {
        try { return Path.GetFileName(Keep(read, tag)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            toKeep.Add((read, tag));
            return Path.GetFileName(Named(tag));
        }
    }

    private string Keep(byte[] text, string tag)
    {
        for (int n = 1; ; n++)
        {
            string copy = Named(n == 1 ? tag : tag + n);
            if (!File.Exists(copy)) WriteToDisk(copy, text);
            else if (!File.ReadAllBytes(copy).AsSpan().SequenceEqual(text)) continue;
            return copy;
        }
    }

    private string Named(string tag) => Path.ChangeExtension(path, $".{tag}.json");

    // Writes the file in the background, after any write still going.
    public void Write(string text)
    {
        writing = writing.ContinueWith(_ => WriteNow(text), TaskScheduler.Default);
    }

    // Waits for the writes still going (a file in use holds this up for a few seconds at most). False if the last one failed.
    public bool Finish()
    {
        writing.Wait();
        return failure == null;
    }

    private void WriteNow(string text)
    {
        try
        {
            while (toKeep.Count > 0)
            {
                Keep(toKeep[0].Text, toKeep[0].Tag);
                toKeep.RemoveAt(0);
            }
            string temp = path + ".tmp";
            Retry(() => WriteToDisk(temp, System.Text.Encoding.UTF8.GetBytes(text)));
            KeepPrevious();
            Retry(() => File.Move(temp, path, overwrite: true));
            unusable = false;
            failure = null;
        }
        catch (Exception e) { failure = e.Message; }    // the old file is still there
    }

    // The file about to be replaced becomes the previous one. Not worth stopping the write for.
    private void KeepPrevious()
    {
        if (unusable) return;
        try
        {
            if (ReadBytes(path) is byte[] file) WriteToDisk(Named("prev"), file);
        }
        catch (Exception) { }
    }

    // ---------------- READING AND WRITING ----------------

    // A file's text, or null when there is no file. Throws if it is there but still can't be opened after a few seconds.
    public static string? ReadText(string path) => ReadBytes(path) is byte[] file ? Decode(file) : null;

    private static byte[]? ReadBytes(string path)
    {
        byte[]? file = null;
        Retry(() =>
        {
            try { file = File.ReadAllBytes(path); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        });
        return file;
    }

    private static string Decode(byte[] file)
    {
        using StreamReader reader = new(new MemoryStream(file));    // as File.ReadAllText does: skips a byte order mark
        return reader.ReadToEnd();
    }

    // Returns only once Windows says it is on the disk, not just in memory.
    private static void WriteToDisk(string path, byte[] text)
    {
        using FileStream file = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(text);
        file.Flush(flushToDisk: true);
    }

    private static void Retry(Action work)
    {
        long start = Environment.TickCount64;
        while (true)
        {
            try
            {
                work();
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && Environment.TickCount64 - start < RetryMs)
            {
                Thread.Sleep(RetryEveryMs);
            }
        }
    }
}
