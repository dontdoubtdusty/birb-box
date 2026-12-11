using System.Numerics;
using Raylib_cs;
using Raykit;
using static ShotStage;

// Claude's eyes in the real game (--run shots [--scenes a,b], Check Shots.bat): a throwaway world (never saved,
// default settings, no sound) set up as the garden, then the scenes below, each saved as <out>/<name>.png for the
// kit's shot-diff.js to compare (../claude/kit/tools/README.md, "Shots"). Each scene puts things back as it found
// them, so any one can run alone. A change that alters the look adds a scene here if none shows it.
public static class CheckShots
{
    private const float BirdZoom = 3f;                      // how far the view leans in for one bird

    // The garden, then every scene asked for.
    public static void Run(GameEngine e, ToolRun run)
    {
        Begin(e, run);
        if (!shots.Always("garden set-up", Garden)) { shots.Finish(); return; }

        // The room as the player sees it at noon: the cube, the deck, the radio and TV, every panel.
        shots.Scene("room", () => { Far(); ParkMouse(); shots.Picture("room"); });

        // The garden leaned in over the cube, without the panels.
        shots.Scene("garden", () =>
        {
            Bare(() => { Close(); Frames(10); shots.Picture("garden"); });
        });

        // One bird close up, its card showing.
        shots.Scene("bird", () =>
        {
            Bird bird = NearestBird(home) ?? throw new InvalidOperationException("no bird about");
            engine.SelectedBird = bird;
            engine.View.Zoom = BirdZoom;
            engine.JumpToBird(bird);
            Close();
            Frames(10);
            ParkMouse();
            shots.Picture("bird");
            engine.SelectedBird = null;
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();
        });

        // Standing in the garden by the feeders.
        shots.Scene("hologram", () =>
        {
            Bare(() =>
            {
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.3f;
                Advance(8f);    // the hands drop away and the chat lines fade
                shots.Picture("hologram");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            });
        });

        // The garden at night.
        shots.Scene("night", () =>
        {
            Bare(() => { Close(); Hour(23f); Advance(3f); shots.Picture("night"); Hour(12f); });
        });

        // The garden in full rain.
        shots.Scene("rain", () =>
        {
            Bare(() => { Close(); Rain(1f); Advance(8f); shots.Picture("rain"); ClearSky(); });
        });

        // The Birb Designer with its window.
        shots.Scene("designer", () =>
        {
            engine.Designer.Open(engine);
            Frames(60);    // the camera leans in
            ParkMouse();
            shots.Picture("designer");
            engine.Designer.Close(engine);
            Frames(60);
        });

        shots.Finish();
    }

    // Runs a scene with the panels hidden and the room camera back where it starts afterwards.
    private static void Bare(Action scene)
    {
        engine.HideUi = true;
        try { scene(); }
        finally
        {
            engine.HideUi = false;
            Far();
        }
    }
}
