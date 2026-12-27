using System.Numerics;
using Raylib_cs;

// The game's window: opening it, fullscreen (borderless or true) and back, and screenshots (F9).
public class GameWindow
{
    private const int StartWidth = 1280;
    private const int StartHeight = 720;

    public bool IsFullscreen { get; private set; }
    // True fullscreen takes over the monitor, which keeps Windows popups (like the volume bar) off the game.
    // Off means a borderless window the size of the monitor, which Alt-Tabs faster.
    public bool TrueFullscreen { get; private set; } = false;
    private Vector2 windowedPos;     // where the window was before going fullscreen,
    private Vector2 windowedSize;    // so it can go back there

    // Screenshots: Update asks for one, Draw takes it once the frame is finished.
    // Not F12: Raylib has its own built-in F12 screenshot that can't be switched off.
    private bool screenshotRequested = false;

    // Opens the window with its title and icon. Esc is left to the menu instead of quitting.
    public void Open(string title)
    {
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.Msaa4xHint | ConfigFlags.VSyncHint);
        Raylib.InitWindow(StartWidth, StartHeight, title);
        Raylib.SetExitKey(KeyboardKey.Null);

        Image icon = Raylib.LoadImage(Assets.PathTo("icon.png"));
        Raylib.SetWindowIcon(icon);
        Raylib.UnloadImage(icon);
    }

    // A plain window with no border, stretched over the monitor. Raylib's own ToggleBorderlessWindowed
    // switches to real monitor fullscreen, which stays on top and blocks alt-tab.
    public void ToggleFullscreen()
    {
        if (!IsFullscreen)
        {
            if (Raylib.IsWindowMaximized()) Raylib.RestoreWindow();
            windowedPos = Raylib.GetWindowPosition();
            windowedSize = new Vector2(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());

            int monitor = Raylib.GetCurrentMonitor();
            if (TrueFullscreen)
            {
                // Raylib's fullscreen uses the window's size as the screen resolution, so grow it to the monitor first
                Raylib.SetWindowSize(Raylib.GetMonitorWidth(monitor), Raylib.GetMonitorHeight(monitor));
                Raylib.ToggleFullscreen();
            }
            else
            {
                Vector2 monitorPos = Raylib.GetMonitorPosition(monitor);
                Raylib.SetWindowState(ConfigFlags.UndecoratedWindow);
                Raylib.SetWindowPosition((int)monitorPos.X, (int)monitorPos.Y);
                // One pixel taller than the monitor: at exactly its size Windows gives the game the whole screen, which hides
                // always-on-top windows such as a pop out video. The extra row is off the bottom edge.
                Raylib.SetWindowSize(Raylib.GetMonitorWidth(monitor), Raylib.GetMonitorHeight(monitor) + 1);
            }
        }
        else
        {
            if (Raylib.IsWindowFullscreen()) Raylib.ToggleFullscreen();
            else Raylib.ClearWindowState(ConfigFlags.UndecoratedWindow);
            Raylib.SetWindowSize((int)windowedSize.X, (int)windowedSize.Y);
            Raylib.SetWindowPosition((int)windowedPos.X, (int)windowedPos.Y);
        }
        IsFullscreen = !IsFullscreen;
    }

    // Switching type while fullscreen steps out to a window and back in the new way.
    public void SetTrueFullscreen(bool on)
    {
        if (on == TrueFullscreen) return;
        bool wasFullscreen = IsFullscreen;
        if (wasFullscreen) ToggleFullscreen();
        TrueFullscreen = on;
        if (wasFullscreen) ToggleFullscreen();
    }

    // Asks for a screenshot of the next finished frame.
    public void RequestScreenshot() => screenshotRequested = true;

    // The wiki's pictures (WikiShots): the next frame goes to this file instead, cut to the crop if one is given
    // (as shares of the window: x, y, width, height from 0 to 1).
    private string? shotPath;
    private Rectangle? shotCrop;
    public void RequestScreenshot(string path, Rectangle? crop = null)
    {
        screenshotRequested = true;
        shotPath = path;
        shotCrop = crop;
    }

    // Called at the end of Draw, before EndDrawing: saves the frame if one was asked for.
    public void TakeRequestedScreenshot()
    {
        if (!screenshotRequested) return;
        SaveScreenshot(shotPath, shotCrop);
        screenshotRequested = false;
        shotPath = null;
        shotCrop = null;
    }

    // Reads the frame that was just drawn, before EndDrawing hands it to Windows,
    // so the picture is exactly this frame and not one still waiting in the display queue.
    private static void SaveScreenshot(string? path, Rectangle? crop)
    {
        Rlgl.DrawRenderBatchActive();    // raylib batches draw calls; push any leftovers to the screen first

        Image shot = Raylib.LoadImageFromScreen();
        if (path != null)
        {
            if (crop is Rectangle c)
            {
                Raylib.ImageCrop(ref shot, new Rectangle(c.X * shot.Width, c.Y * shot.Height, c.Width * shot.Width, c.Height * shot.Height));
            }
            Raylib.ExportImage(shot, path);
            Raylib.UnloadImage(shot);
            return;
        }

        // While developing, screenshots go in the project folder; with no project around, next to the .exe.
        string folder = Path.Combine(Assets.ProjectFolder ?? AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(folder);
        string name = $"birbcube_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.png";

        bool saved = Raylib.ExportImage(shot, Path.Combine(folder, name));
        Raylib.UnloadImage(shot);

        EventLog.Add(saved ? $"Screenshot saved: {name}" : "Screenshot failed to save.");
    }
}
