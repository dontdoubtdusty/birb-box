// Saves small files without making the game wait for the disk.
// The caller hands over the finished text; a background task writes it. If the same file is saved again before the
// task gets to it, only the newest text is written. Call Flush when the game closes so nothing is left unwritten.
public static class BackgroundWriter
{
    private static readonly object gate = new();
    private static readonly Dictionary<string, string> pending = new();
    private static Task worker = Task.CompletedTask;
    private static bool running;

    // Queues this text to be written to the file (replacing any text still waiting for it).
    public static void Write(string path, string text)
    {
        lock (gate)
        {
            pending[path] = text;
            if (running) return;
            running = true;
            worker = Task.Run(Drain);
        }
    }

    // Writes whatever is waiting, one file at a time, until there is nothing left.
    private static void Drain()
    {
        while (true)
        {
            string path, text;
            lock (gate)
            {
                if (pending.Count == 0)
                {
                    running = false;
                    return;
                }
                path = pending.Keys.First();
                text = pending[path];
                pending.Remove(path);
            }

            try { File.WriteAllText(path, text); }
            catch (Exception) { }    // a file that can't be written is not worth a crash
        }
    }

    // Waits (a few seconds at most) for the writes still waiting. For when the game closes.
    public static void Flush()
    {
        Task current;
        lock (gate) current = worker;
        try { current.Wait(3000); }
        catch (Exception) { }
    }
}
