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

        // The colorblind aid (Esc > Accessibility) for each kind, and what each kind of eye sees without it.
        shots.Scene("colorblind", () =>
        {
            ParkMouse();
            foreach (ColorVision vision in new[] { ColorVision.Protanopia, ColorVision.Deuteranopia, ColorVision.Tritanopia })
            {
                ColorFilter.Vision = vision;
                string kind = vision.ToString().ToLowerInvariant();
                ColorFilter.Mode = ColorFilterMode.See;
                shots.Picture($"see-{kind}");
                ColorFilter.Mode = ColorFilterMode.Aid;
                shots.Picture($"aid-{kind}");
            }
            ColorFilter.Vision = ColorVision.Normal;
        });

        // The largest text size: the room with every panel, a bird's card, the Tab tools panel and the Designer (ImGui),
        // and the Esc menu's tallest pages, the
        // Settings page also in the game's starting window size (1280 x 720), where it is tightest.
        shots.Scene("text-size", () =>
        {
            TextSize.Set(TextSize.Steps[^1]);
            try
            {
                ParkMouse();
                shots.Picture("text-large-room");
                Bird bird = NearestBird(home) ?? throw new InvalidOperationException("no bird about");
                engine.SelectedBird = bird;
                Frames(5);
                shots.Picture("text-large-bird");
                engine.SelectedBird = null;
                engine.UI.ShowTools = true;    // the Tab tools panel (ImGui)
                Frames(5);
                shots.Picture("text-large-tools");
                engine.UI.ShowTools = false;
                engine.Designer.Open(engine);
                Frames(60);
                ParkMouse();
                shots.Picture("text-large-designer");
                engine.Designer.Close(engine);
                Frames(60);
                foreach (string page in new[] { "Main", "Settings", "Accessibility", "Controls" })
                {
                    engine.Menu.ShowPageForShot(engine, page);
                    shots.Picture($"text-large-menu-{page.ToLowerInvariant()}");
                }
                Raylib.SetWindowSize(1280, 720);
                Frames(3);
                engine.Menu.ShowPageForShot(engine, "Settings");
                shots.Picture("text-large-menu-settings-720");
                engine.Menu.HideForShot(engine);
            }
            finally
            {
                engine.Menu.HideForShot(engine);
                engine.SelectedBird = null;
                engine.UI.ShowTools = false;
                TextSize.Set(1f);
                Stage(engine);    // back to the shooting window size
            }
        });

        // Feathers waiting out of view: diamonds on the world map (one of each tier's species in the garden).
        shots.Scene("map-feathers", () =>
        {
            List<Feather> dropped = new();
            try
            {
                Vector2 c = engine.View.Center;
                foreach ((Species species, int i) in Birds.All.Select((s, i) => (s, i)))
                {
                    float edge = engine.View.WorldHalfWidth + 2f;    // just outside the view square
                    Feather f = new Feather(new Vector3(c.X + edge + i * 1.5f, 1f, c.Y - edge + i * 2f), species);
                    World.Instance.AddEntity(f);
                    dropped.Add(f);
                }
                Frames(90);    // they drift down and land
                ParkMouse();
                shots.Picture("map-feathers");
            }
            finally { foreach (Feather f in dropped) f.Collect(); Frames(2); }
        });

        // The Esc menu worked by keyboard: the focus outline on a main-page button and on a Settings slider.
        shots.Scene("menu-keys", () =>
        {
            try
            {
                ParkMouse();
                engine.Menu.ShowPageForShot(engine, "Main", focusAt: 4);    // Settings
                Frames(2);
                shots.Picture("menu-keys-main");
                engine.Menu.ShowPageForShot(engine, "Settings", focusAt: 1);    // the Hologram hum slider
                Frames(2);
                shots.Picture("menu-keys-settings");
            }
            finally { engine.Menu.HideForShot(engine); }
        });

        // Nested tips on the bird card: a trait row's tip once it locks, then its scale's tip opened from the link in
        // it, then a third from a trait listed on the scale's tip.
        shots.Scene("tips", () =>
        {
            Bird bird = World.Instance.GetAllEntities<Bird>().FirstOrDefault(b => !b.FlockMember && b.Personality.Count > 0) ?? throw new InvalidOperationException("no bird with a trait");
            try
            {
                engine.SelectedBird = bird;
                Frames(4);
                Trait first = Traits.Clean(bird.Personality)[0];
                Hover(engine.Hud.TraitRowsDrawn[0]);
                Frames(15);    // half a second: the lock bar half full
                shots.Picture("tips-opening");
                Frames(30);    // past the lock
                shots.Picture("tips-locked");

                HoverLink(Glossary.ScaleKey(Traits.Get(first).Scale));
                Frames(75);
                Trait? other = Traits.Stops(Traits.Get(first).Scale).FirstOrDefault(t => t != null && t != first);
                if (other is Trait next) { HoverLink(Glossary.TraitKey(next)); Frames(30); }
                shots.Picture("tips-nested");
            }
            finally
            {
                ParkMouse();
                engine.Tips.Close();
                engine.SelectedBird = null;
            }
        });

        shots.Finish();
    }

    // Puts the mouse on the middle of a panel rectangle (panel pixels, as UiSpace lays them out).
    private static void Hover(Rectangle r)
    {
        Vector2 at = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f) * UiSpace.Scale;
        Input.SetMousePosition((int)at.X, (int)at.Y);
        Frames(2);
    }

    // Puts the mouse on the newest tip's link to key.
    private static void HoverLink(string key)
    {
        Rectangle link = engine.Tips.LinkRect(key) ?? throw new InvalidOperationException($"no link to {key} on the open tip");
        Hover(link);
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
