using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using LibVLCSharp.Shared;

// Plays one video for the TV with VLC's engine (LibVLCSharp); nothing in here draws.
//  - VLC decodes on its own threads and hands each frame to us in memory (its "video callbacks"), shrunk to at
//    most 480x360 since the screen is small. The newest frame waits here until the TV uploads it to a texture.
//  - The sound plays through VLC's own output; the TV sets its volume every frame.
//  - Starting and stopping can take a moment (a web video has to connect), so those run one after another on a
//    background task and the game never waits for them.
public class TvPlayer : IDisposable
{
    private const int MaxWidth = 480, MaxHeight = 360;

    // Written by the background start-up thread, read by the game's thread
    private volatile LibVLC? vlc;
    private volatile MediaPlayer? player;
    private volatile bool starting, disposed;
    private Task startTask = Task.CompletedTask;
    private string? startError;
    public bool Ready => player != null;

    // The callbacks are kept in fields so the garbage collector never frees them while VLC still calls them
    private readonly MediaPlayer.LibVLCVideoFormatCb formatCallback;
    private readonly MediaPlayer.LibVLCVideoLockCb lockCallback;
    private readonly MediaPlayer.LibVLCVideoDisplayCb displayCallback;
    private readonly MediaPlayer.LibVLCVideoCleanupCb cleanupCallback;

    // THE NEWEST FRAME (shared with VLC's thread, behind frameGate)
    private readonly object frameGate = new();
    private IntPtr decodeBuffer;              // where VLC writes a frame
    private byte[] frame = Array.Empty<byte>();
    private int frameWidth, frameHeight, frameVersion, takenVersion;

    private volatile bool hasPicture, ended, failed;
    private Task commands = Task.CompletedTask;
    private readonly object commandGate = new();
    private int lastVolume = -1;
    private double volumeSetAt;

    public bool HasPicture => hasPicture;                  // a frame has come since the last Play
    public long LengthMs => player?.Length ?? 0;           // the playing video's length once VLC knows it, else 0 or -1

    public TvPlayer()
    {
        formatCallback = OnFormat;
        lockCallback = OnLock;
        displayCallback = OnDisplay;
        cleanupCallback = OnCleanup;
    }

    // Starts VLC in the background and returns at once. Creating the engine makes VLC read all its plugin files, which
    // took 14 seconds on a first run and left the window white and frozen, so the game never waits for it.
    // Ready turns true when it's up; if it can't start, TakeStartError gives the reason (once) and the TV shows snow.
    public void Load()
    {
        starting = true;
        startTask = Task.Run(StartEngine);
    }

    // True while VLC is still starting up.
    public bool Starting => starting;

    // The reason VLC couldn't start, once, for the main thread to put in the Bird Log (the log isn't thread-safe).
    public string? TakeStartError() => Interlocked.Exchange(ref startError, null);

    // Runs on a background thread: builds the engine and player, and only then makes them visible as Ready.
    private void StartEngine()
    {
        try
        {
            Core.Initialize();
            LibVLC engine = new LibVLC("--no-video-title-show", "--no-osd", "--no-snapshot-preview", "--no-stats", "--quiet");
            MediaPlayer mediaPlayer = new MediaPlayer(engine);
            mediaPlayer.SetVideoFormatCallbacks(formatCallback, cleanupCallback);
            mediaPlayer.SetVideoCallbacks(lockCallback, null, displayCallback);
            mediaPlayer.EndReached += (_, _) => ended = true;
            mediaPlayer.EncounteredError += (_, _) => failed = true;

            if (disposed)
            {
                // The game was closed while VLC was still starting
                mediaPlayer.Dispose();
                engine.Dispose();
                return;
            }
            vlc = engine;
            player = mediaPlayer;
        }
        catch (Exception e)
        {
            startError = $"The TV couldn't start its video player: {e.Message}";
        }
        finally
        {
            starting = false;
        }
    }

    public void Dispose()
    {
        disposed = true;
        try
        {
            startTask.Wait(2000);    // let a start still going finish first (it cleans up after itself if it's late)
            commands.Wait(2000);    // let a start or stop still on its way finish first
            player?.Stop();
            player?.Dispose();
            vlc?.Dispose();
        }
        catch (Exception) { }
        player = null;
        vlc = null;
        lock (frameGate)
        {
            if (decodeBuffer != IntPtr.Zero) Marshal.FreeHGlobal(decodeBuffer);
            decodeBuffer = IntPtr.Zero;
        }
    }

    // ---------------- CONTROLS (main thread) ----------------

    // Plays a file path or web address from this many seconds in.
    public void Play(string source, double startSeconds)
    {
        if (player is not MediaPlayer p || vlc is not LibVLC v) return;
        hasPicture = false;
        ended = false;
        failed = false;
        lastVolume = -1;
        bool web = source.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        string start = Math.Max(0, startSeconds).ToString("0.0", CultureInfo.InvariantCulture);
        Enqueue(() =>
        {
            using Media media = web ? new Media(v, new Uri(source)) : new Media(v, source, FromType.FromPath);
            media.AddOption(":start-time=" + start);
            media.AddOption(":network-caching=3000");
            p.Play(media);
        });
    }

    public void Stop()
    {
        if (player is not MediaPlayer p) return;
        hasPicture = false;
        ended = false;
        failed = false;
        Enqueue(() => p.Stop());
    }

    // 0 to 1. Set again now and then, since VLC can forget it when a new video's sound starts.
    public void SetVolume(float level)
    {
        if (player == null) return;
        int volume = (int)MathF.Round(Math.Clamp(level, 0f, 1f) * 100f);
        double now = TvChannels.Now;
        if (volume == lastVolume && now - volumeSetAt < 1.0) return;
        player.Volume = volume;
        lastVolume = volume;
        volumeSetAt = now;
    }

    // True once if the video played to its end (or wouldn't play) since the last check.
    public bool TakeEnded()
    {
        bool was = ended;
        ended = false;
        return was;
    }

    public bool TakeFailed()
    {
        bool was = failed;
        failed = false;
        return was;
    }

    // Hands the newest frame (RGBA bytes, width, height) to upload, if a new one came since the last call.
    public bool TakeFrame(Action<byte[], int, int> upload)
    {
        lock (frameGate)
        {
            if (frameVersion == takenVersion || frame.Length == 0) return false;
            upload(frame, frameWidth, frameHeight);
            takenVersion = frameVersion;
            return true;
        }
    }

    // Runs commands one after another on a background task.
    private void Enqueue(Action action)
    {
        lock (commandGate)
        {
            commands = commands.ContinueWith(_ =>
            {
                try { action(); }
                catch (Exception) { failed = true; }
            }, TaskScheduler.Default);
        }
    }

    // ---------------- VLC'S THREAD ----------------

    // A new video's size is known: ask for 32-bit pixels at a size that fits the screen, and make room for them.
    private uint OnFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        float scale = MathF.Min(1f, MathF.Min(MaxWidth / (float)Math.Max(1u, width), MaxHeight / (float)Math.Max(1u, height)));
        uint w = Math.Max(2u, (uint)(width * scale) & ~1u);
        uint h = Math.Max(2u, (uint)(height * scale) & ~1u);
        Marshal.Copy(Encoding.ASCII.GetBytes("RV32"), 0, chroma, 4);
        width = w;
        height = h;
        pitches = w * 4;
        lines = h;

        lock (frameGate)
        {
            if (decodeBuffer != IntPtr.Zero) Marshal.FreeHGlobal(decodeBuffer);
            decodeBuffer = Marshal.AllocHGlobal((int)(w * h * 4));
            frame = new byte[w * h * 4];
            frameWidth = (int)w;
            frameHeight = (int)h;
        }
        return 1;
    }

    // VLC asks where to write the next frame.
    private IntPtr OnLock(IntPtr opaque, IntPtr planes)
    {
        Marshal.WriteIntPtr(planes, decodeBuffer);
        return IntPtr.Zero;
    }

    // A frame is finished: copy it out, turning VLC's blue-green-red order into the red-green-blue order Raylib wants.
    private void OnDisplay(IntPtr opaque, IntPtr picture)
    {
        lock (frameGate)
        {
            if (decodeBuffer == IntPtr.Zero || frame.Length == 0) return;
            Marshal.Copy(decodeBuffer, frame, 0, frame.Length);
            for (int i = 0; i < frame.Length; i += 4)
            {
                (frame[i], frame[i + 2]) = (frame[i + 2], frame[i]);
                frame[i + 3] = 255;
            }
            frameVersion++;
        }
        hasPicture = true;
    }

    private void OnCleanup(ref IntPtr opaque) { }
}
