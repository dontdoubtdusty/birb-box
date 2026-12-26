using System.Diagnostics;
using BirbEngine;
using Raylib_cs;

// The screen between the Birb Engine splash and the room: a spinning coin with the crest on it (CoinPicture), over the
// game's name. A thread of its own draws it (LoadingThread), so it turns evenly while the game loads. On a PC where that
// thread can't draw, the coin moves on only when Show is called, between the big loading steps in GameEngine and
// HologramRenderer. It also covers the warm-up frames (GameEngine.WarmUp), then fades off the room.
// Tool runs never open it, except the shots scene "loading", where the coin stands still.
public static class LoadingScreen
{
    private const float TurnsPerSecond = 0.45f;    // the owner's pick, "slow"
    private const float FadeSeconds = 0.35f;
    private const float StillAngle = 0.5f;         // for the check pictures

    private static CoinPicture? picture;    // null while the screen isn't up
    private static uint corners;            // the game's own (see CoinPicture.Draw)
    private static LoadingThread? thread;
    private static readonly Stopwatch clock = new();
    private static bool fading;
    private static float cover;    // how solid the screen is, 1 until the fade

    private static float Angle => Harness.Active ? StillAngle : (float)clock.Elapsed.TotalSeconds * TurnsPerSecond * MathF.Tau;

    public static void Open()
    {
        picture = new CoinPicture();
        corners = Rlgl.LoadVertexArray();
        fading = false;
        cover = 1f;
        clock.Restart();
        if (!Harness.Active) thread = LoadingThread.Start(picture, () => Angle);
        Show();
    }

    // Puts up the picture as it is now, when no thread does.
    public static void Show()
    {
        if (picture == null || thread != null) return;
        Raylib.BeginDrawing();
        Draw();
        Raylib.EndDrawing();
    }

    // Loading is over and the game is about to draw frames itself. The coin waits at its angle through the slow first ones.
    public static void TakeWindow()
    {
        clock.Stop();
        StopThread();
    }

    // The screen fades over the next frames, the coin turning on from where it waited.
    public static void FadeOut()
    {
        clock.Start();
        fading = true;
    }

    // Called at the end of every frame the game draws: lies over it until the fade is done.
    public static void DrawOver()
    {
        if (picture == null) return;
        if (fading) cover -= MathF.Min(Input.GetFrameTime(), 0.05f) / FadeSeconds;    // a long first frame doesn't skip the fade
        if (cover <= 0f) Close();
        else Draw();
    }

    public static void Close()
    {
        if (picture == null) return;
        StopThread();
        picture.Unload();
        Rlgl.UnloadVertexArray(corners);
        picture = null;
    }

    private static void StopThread()
    {
        thread?.Stop();
        thread = null;
    }

    private static void Draw()
    {
        Rlgl.DrawRenderBatchActive();    // what raylib still holds back goes under it
        picture!.Draw(corners, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Angle, cover);
    }
}
