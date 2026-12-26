using System.Diagnostics;
using System.Runtime.InteropServices;

// Keeps the loading screen's coin turning while the game's own thread is busy loading. OpenGL ties a context (the card's
// memory of what is set and loaded) to one thread at a time, so this thread has a second context for the same window,
// sharing what is loaded, and draws and shows its frames through that. The game's thread goes on loading into its own
// context, but must not draw to the window or show a frame until Stop has returned: the graphics driver then waits
// forever, and the game hangs (seen 2026-12-25, in the second warm-up frame).
public class LoadingThread
{
    private const double ShortestFrameMs = 4;    // a faster frame means the screen isn't pacing us, so sleep instead

    private readonly Thread thread;
    private readonly nint window, surface, context;
    private readonly ManualResetEventSlim started = new();
    private volatile bool stop, works;

    // Call on the game's thread: its window is the one drawn to. Starts drawing the picture with the coin turned by angle,
    // or returns null if this PC can't do it.
    public static LoadingThread? Start(CoinPicture picture, Func<float> angle)
    {
        nint window = WindowFromDC(wglGetCurrentDC()), surface = GetDC(window), context = wglCreateContext(surface);
        if (context != 0 && wglShareLists(wglGetCurrentContext(), context))
        {
            glFinish();    // the picture is all on the card before the other context asks for it
            LoadingThread made = new(window, surface, context, picture, angle);
            made.started.Wait();
            if (made.works) return made;
            made.Stop();
        }
        if (context != 0) wglDeleteContext(context);
        ReleaseDC(window, surface);
        return null;
    }

    private LoadingThread(nint window, nint surface, nint context, CoinPicture picture, Func<float> angle)
    {
        (this.window, this.surface, this.context) = (window, surface, context);
        thread = new Thread(() => Run(picture, angle)) { IsBackground = true, Name = "Loading screen", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    // Returns once the last frame is shown and the window is the game's again.
    public void Stop()
    {
        stop = true;
        thread.Join();
        if (!works) return;    // Start cleans up
        wglDeleteContext(context);
        ReleaseDC(window, surface);
    }

    private void Run(CoinPicture picture, Func<float> angle)
    {
        try
        {
            if (!wglMakeCurrent(surface, context)) return;
            uint corners = Raylib_cs.Rlgl.LoadVertexArray();
            nint setInterval = wglGetProcAddress("wglSwapIntervalEXT");
            if (setInterval != 0) Marshal.GetDelegateForFunctionPointer<SwapInterval>(setInterval)(1);    // one frame per screen refresh

            Stopwatch frame = new();
            while (!stop)
            {
                frame.Restart();
                GetClientRect(window, out Rect size);    // the settings may send the window fullscreen meanwhile
                if (size.Right > 0 && size.Bottom > 0)
                {
                    Raylib_cs.Rlgl.Viewport(0, 0, size.Right, size.Bottom);
                    picture.Draw(corners, size.Right, size.Bottom, angle(), 1f);
                    SwapBuffers(surface);
                }
                if (!works)
                {
                    works = true;
                    started.Set();
                }
                if (frame.Elapsed.TotalMilliseconds < ShortestFrameMs) Thread.Sleep(10);
            }
            Raylib_cs.Rlgl.UnloadVertexArray(corners);
        }
        catch (Exception) { }    // no coin is worth a crash: the game loads on without it
        finally
        {
            wglMakeCurrent(0, 0);
            started.Set();
        }
    }

    private delegate int SwapInterval(int refreshes);
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern nint WindowFromDC(nint surface);
    [DllImport("opengl32.dll")] private static extern nint wglGetCurrentDC();
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint surface);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect size);
    [DllImport("gdi32.dll")] private static extern bool SwapBuffers(nint surface);
    [DllImport("opengl32.dll")] private static extern nint wglCreateContext(nint surface);
    [DllImport("opengl32.dll")] private static extern nint wglGetCurrentContext();
    [DllImport("opengl32.dll")] private static extern bool wglShareLists(nint from, nint to);
    [DllImport("opengl32.dll")] private static extern void glFinish();
    [DllImport("opengl32.dll")] private static extern bool wglMakeCurrent(nint surface, nint context);
    [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(nint context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern nint wglGetProcAddress(string name);
}
