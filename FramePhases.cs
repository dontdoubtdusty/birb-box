// Times the steps of one update, so a slow frame in slowframes.txt can say which step took the time.
// Call Begin at the start of the update and Mark after each step; Worst describes the slowest step of the last update.
public class FramePhases
{
    private readonly System.Diagnostics.Stopwatch clock = new();
    private long lastTicks;
    private string runningWorstName = "";
    private double runningWorstMs;

    public string Worst { get; private set; } = "";    // "Step 123 ms" for the last finished update

    public void Begin()
    {
        clock.Restart();
        lastTicks = 0;
        runningWorstName = "";
        runningWorstMs = 0;
    }

    // Ends the step that has been running since the last Mark.
    public void Mark(string step)
    {
        long now = clock.ElapsedTicks;
        double ms = (now - lastTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        lastTicks = now;
        if (ms > runningWorstMs)
        {
            runningWorstMs = ms;
            runningWorstName = step;
        }
    }

    // Keeps the slowest step as the answer for the update that just ended.
    public void Finish() => Worst = $"{runningWorstName} {runningWorstMs:0} ms";
}
