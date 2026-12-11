using Raykit;
using System.Numerics;
using Raylib_cs;

// The Esc menu. Opening it pauses the box; closing it puts the pause state back how it was.
// Drawn with plain Raylib in the same panel style as the HUD.
public class PauseMenu
{
    private enum Page { Main, Settings, Accessibility, Controls, ConfirmQuit, ConfirmNewWorld }
    private enum Choice { Resume, Designer, Wiki, Fullscreen, Settings, FullscreenType, NameTags, HandYellow, Quality, Lightning, TableSet, Accessibility, ColorAid, TextSize, Controls, NewWorld, Quit, Back, YesQuit, YesNewWorld }

    public bool IsOpen { get; private set; }
    public bool QuitRequested { get; private set; }
    public bool ShowingSettings => IsOpen && page == Page.Settings;    // the right hand is held up to show its color

    private Page page = Page.Main;
    private bool wasPaused;    // the pause state from before the menu opened

    // LAYOUT, in pixels at 100% text size; the player's text size (Raykit TextSize) scales all of it.
    private static int PanelWidth => Px(340);    // one column of buttons
    private static int Pad => Px(20);
    private static int TitleSize => Px(20);
    private static int BodySize => Px(12);
    private static int LineHeight => Px(18);
    private static int ButtonHeight => Px(36);
    private static int ButtonGap => Px(10);
    private static readonly Color Shade = new Color(0, 0, 0, 140);
    private static int SliderRowHeight => Px(38);    // label line plus the track under it
    private static int TrackHeight => Px(6);
    private const int ScreenMargin = 16;             // the panel keeps this far from the window's top and bottom
    private static int Px(float pixels) => Raykit.TextSize.Px(pixels);

    // SLIDERS (Settings page). The volume ones read and write a level in Sounds; the last sets the hands' shade.
    // Func is "a bit of code that returns a value", Action is "a bit of code that takes one".
    // IsHandColor: drawn as a strip of the hand shades instead of a percent bar.
    private record Slider(string Label, Func<float> Get, Action<float> Set, bool IsHandColor = false);
    private static readonly Slider[] sliders =
    {
        new("Master", () => Sounds.Master, v => Sounds.Master = v),
        new("Hologram hum", () => Sounds.HumLevel, v => Sounds.HumLevel = v),
        new("Birds", () => Sounds.BirdLevel, v => Sounds.BirdLevel = v),
        new("Effects", () => Sounds.EffectsLevel, v => Sounds.EffectsLevel = v),
        new("Hand color", () => GameEngine.Instance.Hands.Tone, SetHandTone, IsHandColor: true),
    };

    // Moving the shade slider also leaves Groening yellow.
    private static void SetHandTone(float tone)
    {
        GameEngine.Instance.Hands.Tone = tone;
        GameEngine.Instance.Hands.Yellow = false;
    }
    private int draggingSlider = -1;    // which slider the mouse is holding, -1 for none

    // ---------------- UPDATE (no drawing) ----------------

    // Esc opens the menu, steps back from a sub-page, or closes it from the main page.
    public void Update(GameEngine engine)
    {
        if (Input.IsKeyPressed(KeyboardKey.Escape))
        {
            if (!IsOpen) Open(engine);
            else if (page != Page.Main) page = Page.Main;
            else Close(engine);
            return;
        }

        if (!IsOpen) return;

        List<(Choice choice, string label)> buttons = Buttons(engine);
        Rectangle panel = PanelRect(buttons.Count, PageText().Length, SliderCount());
        UpdateSliders(panel);

        if (!Input.IsMouseButtonPressed(MouseButton.Left)) return;
        for (int i = 0; i < buttons.Count; i++)
        {
            if (Raylib.CheckCollisionPointRec(Input.GetMousePosition(), ButtonRect(panel, i, buttons.Count)))
            {
                Pick(buttons[i].choice, engine);
                return;
            }
        }
    }

    // Press on a slider to grab it, drag to set it, let go to drop it.
    // The value follows the mouse even if it slides off the track while held.
    private void UpdateSliders(Rectangle panel)
    {
        if (!Input.IsMouseButtonDown(MouseButton.Left)) draggingSlider = -1;

        Vector2 mouse = Input.GetMousePosition();
        if (Input.IsMouseButtonPressed(MouseButton.Left))
        {
            for (int i = 0; i < SliderCount(); i++)
            {
                if (Raylib.CheckCollisionPointRec(mouse, SliderRect(panel, i))) draggingSlider = i;
            }
        }

        if (draggingSlider >= 0)
        {
            Rectangle track = TrackRect(SliderRect(panel, draggingSlider));
            sliders[draggingSlider].Set(Math.Clamp((mouse.X - track.X) / track.Width, 0f, 1f));
        }
    }

    private int SliderCount() => page == Page.Settings ? sliders.Length : 0;

    private void Open(GameEngine engine)
    {
        IsOpen = true;
        page = Page.Main;
        wasPaused = engine.Paused;
        engine.Paused = true;
        engine.HoveredBird = null;
    }

    // Tool runs (check pictures): show one page by name ("Settings", "Accessibility"), and shut the menu without
    // saving settings, since a tool run never writes the player's files.
    internal void ShowPageForShot(GameEngine engine, string name)
    {
        if (!IsOpen) Open(engine);
        page = Enum.Parse<Page>(name);
    }
    internal void HideForShot(GameEngine engine)
    {
        IsOpen = false;
        engine.Paused = wasPaused;
    }

    // Settings are only changed in here (or by the F key and the radio knob, caught on quit), so they're saved on the way out.
    private void Close(GameEngine engine)
    {
        IsOpen = false;
        engine.Paused = wasPaused;
        Settings.Save(engine);
    }

    private void Pick(Choice choice, GameEngine engine)
    {
        switch (choice)
        {
            case Choice.Resume: Close(engine); break;
            case Choice.Designer:
                Close(engine);    // first, so the Designer remembers the pause state from before the menu
                engine.Designer.Toggle(engine);
                break;
            case Choice.Wiki: Wiki.OpenInBrowser(); break;    // the menu stays open, so the game waits while you read
            case Choice.Fullscreen: engine.Window.ToggleFullscreen(); break;
            case Choice.Settings: page = Page.Settings; break;
            case Choice.FullscreenType: engine.Window.SetTrueFullscreen(!engine.Window.TrueFullscreen); break;
            case Choice.NameTags: CycleNameTags(engine.Renderer.ChatMessages); break;
            case Choice.HandYellow: engine.Hands.Yellow = !engine.Hands.Yellow; break;
            case Choice.Quality: CycleQuality(engine.Renderer); break;
            case Choice.Lightning: CycleLightning(engine.Renderer); break;
            case Choice.TableSet: engine.PutOnTable(engine.OnTable == TableSetKind.Radio ? TableSetKind.Tv : TableSetKind.Radio); break;
            case Choice.Accessibility: page = Page.Accessibility; break;
            case Choice.ColorAid: ColorFilter.Cycle(); break;
            case Choice.TextSize: Raykit.TextSize.Cycle(); break;
            case Choice.Controls: page = Page.Controls; break;
            case Choice.NewWorld: page = Page.ConfirmNewWorld; break;
            case Choice.YesNewWorld:
                engine.Saves.StartNewWorld(engine);
                engine.Saves.Save(engine);
                EventLog.Add("The old patch fades into the fog. A new one flickers into view.");
                Close(engine);
                break;
            case Choice.Quit: page = Page.ConfirmQuit; break;
            case Choice.Back: page = Page.Main; break;
            case Choice.YesQuit: QuitRequested = true; break;
        }
    }

    // ---------------- PAGE CONTENTS ----------------

    private List<(Choice, string)> Buttons(GameEngine engine)
    {
        switch (page)
        {
            case Page.Controls:
                return new() { (Choice.Back, "Back") };
            case Page.Settings:
                return new()
                {
                    (Choice.FullscreenType, engine.Window.TrueFullscreen ? "Fullscreen type: True" : "Fullscreen type: Window"),
                    (Choice.NameTags, NameTagsLabel(engine.Renderer.ChatMessages.NameLabels)),
                    (Choice.HandYellow, engine.Hands.Yellow ? "Hands: Groening yellow (on)" : "Hands: Groening yellow"),
                    (Choice.Quality, QualityLabel(engine.Renderer.Quality)),
                    (Choice.Lightning, LightningLabel(engine.Renderer.LightningGlow)),
                    (Choice.TableSet, engine.OnTable == TableSetKind.Tv ? "On the table: TV" : "On the table: Radio"),
                    (Choice.Back, "Back"),
                };
            case Page.Accessibility:
                return new()
                {
                    (Choice.ColorAid, ColorFilter.Label),
                    (Choice.TextSize, Raykit.TextSize.Label),
                    (Choice.Back, "Back"),
                };
            case Page.ConfirmQuit:
                return new() { (Choice.YesQuit, "Yes, quit"), (Choice.Back, "Cancel") };
            case Page.ConfirmNewWorld:
                return new() { (Choice.YesNewWorld, "Yes, start over"), (Choice.Back, "Cancel") };
            default:
                return new()
                {
                    (Choice.Resume, "Resume"),
                    (Choice.Designer, engine.Designer.IsOpen ? "Close Birb Designer" : "Birb Designer"),
                    (Choice.Wiki, "Wiki (opens in your browser)"),
                    (Choice.Fullscreen, engine.Window.IsFullscreen ? "Windowed" : "Fullscreen"),
                    (Choice.Settings, "Settings"),
                    (Choice.Accessibility, "Accessibility"),
                    (Choice.Controls, "Controls"),
                    (Choice.NewWorld, "New world"),
                    (Choice.Quit, "Quit"),
                };
        }
    }

    // Named birds, then all birds, then off, then back around.
    private static void CycleNameTags(ChatMessages chat)
    {
        chat.NameLabels = chat.NameLabels switch
        {
            NameLabelMode.Named => NameLabelMode.All,
            NameLabelMode.All => NameLabelMode.Off,
            _ => NameLabelMode.Named,
        };
    }

    // High, then medium, then low, then back around.
    private static void CycleQuality(HologramRenderer renderer)
    {
        renderer.Quality = renderer.Quality >= 2f ? 1.5f : renderer.Quality >= 1.5f ? 1f : 2f;
    }

    // Soft, then faint, then off, then back around.
    private static void CycleLightning(HologramRenderer renderer)
    {
        renderer.LightningGlow = renderer.LightningGlow >= 1f ? 0.5f : renderer.LightningGlow >= 0.5f ? 0f : 1f;
    }

    private static string LightningLabel(float glow) => glow switch
    {
        >= 1f => "Lightning glow: Soft",
        >= 0.5f => "Lightning glow: Faint",
        _ => "Lightning glow: Off",
    };

    private static string QualityLabel(float quality) => quality switch
    {
        >= 2f => "Hologram quality: High",
        >= 1.5f => "Hologram quality: Medium",
        _ => "Hologram quality: Low",
    };

    private static string NameTagsLabel(NameLabelMode mode) => mode switch
    {
        NameLabelMode.Named => "Name tags: Birds you named",
        NameLabelMode.All => "Name tags: All birds",
        _ => "Name tags: Off",
    };

    private string PageTitle()
    {
        switch (page)
        {
            case Page.Controls: return "CONTROLS";
            case Page.Settings: return "SETTINGS";
            case Page.Accessibility: return "ACCESSIBILITY";
            case Page.ConfirmQuit: return "QUIT BIRB CUBE?";
            case Page.ConfirmNewWorld: return "START A NEW WORLD?";
            default: return "PAUSED";
        }
    }

    private string[] PageText()
    {
        switch (page)
        {
            case Page.Controls: return UIHandler.ControlLines;
            case Page.Settings: return new[] { "True fullscreen keeps Windows popups,", "like the volume bar, off the game.", "Settings are kept between runs." };
            case Page.Accessibility: return new[] { "Colorblind aid shifts the colors that eye mixes up", "into ones it can tell apart.", "Text size changes the panels and menus." };
            case Page.ConfirmQuit: return new[] { "Your terrarium is saved and will be here next time." };
            case Page.ConfirmNewWorld: return new[] { "The birds, seed, feeders, feathers and bags here", "will be gone for good." };
            default: return new[] { GameEngine.Version };
        }
    }

    // ---------------- LAYOUT ----------------

    // Title, then text lines, then sliders, then buttons, centered on screen. The panel grows to fit; when one
    // column would run off the window (large text, small window), the sliders and buttons go in two.
    private static Rectangle PanelRect(int buttonCount, int textLines, int sliderCount)
    {
        int columns = Columns(buttonCount, textLines, sliderCount);
        int width = columns == 1 ? PanelWidth : PanelWidth * 2 - Pad;
        int height = Height(ButtonRows(buttonCount, columns), textLines, ButtonRows(sliderCount, columns));
        float x = (Raylib.GetScreenWidth() - width) / 2f;
        float y = MathF.Max(ScreenMargin, (Raylib.GetScreenHeight() - height) / 2f);
        return new Rectangle(x, y, width, height);
    }

    private static int Height(int buttonRows, int textLines, int sliderRows) =>
        Pad + TitleSize + Pad + textLines * LineHeight + Pad + sliderRows * SliderRowHeight
        + buttonRows * (ButtonHeight + ButtonGap) - ButtonGap + Pad;

    // One column unless that is taller than the window allows.
    private static int Columns(int buttonCount, int textLines, int sliderCount) =>
        Height(buttonCount, textLines, sliderCount) > Raylib.GetScreenHeight() - ScreenMargin * 2 && buttonCount > 1 ? 2 : 1;

    private static int ButtonRows(int buttonCount, int columns) => (buttonCount + columns - 1) / columns;

    // Buttons stack up from the bottom of the panel, filling the left column first.
    private static Rectangle ButtonRect(Rectangle panel, int index, int buttonCount)
    {
        int columns = panel.Width > PanelWidth ? 2 : 1;
        int rows = ButtonRows(buttonCount, columns);
        float columnWidth = columns == 1 ? panel.Width - Pad * 2 : (panel.Width - Pad * 3) / 2f;
        float top = panel.Y + panel.Height - Pad - rows * (ButtonHeight + ButtonGap) + ButtonGap;
        int row = index % rows, column = index / rows;
        return new Rectangle(panel.X + Pad + column * (columnWidth + Pad), top + row * (ButtonHeight + ButtonGap), columnWidth, ButtonHeight);
    }

    // Sliders stack down under the text lines, filling the left column first when there are two. The row is the
    // click area; the track sits near its bottom.
    private Rectangle SliderRect(Rectangle panel, int index)
    {
        int columns = panel.Width > PanelWidth ? 2 : 1;
        int rows = ButtonRows(SliderCount(), columns);
        float columnWidth = columns == 1 ? panel.Width - Pad * 2 : (panel.Width - Pad * 3) / 2f;
        float top = panel.Y + Pad + TitleSize + Pad + PageText().Length * LineHeight + Pad;
        int row = index % rows, column = index / rows;
        return new Rectangle(panel.X + Pad + column * (columnWidth + Pad), top + row * SliderRowHeight, columnWidth, SliderRowHeight);
    }

    private static Rectangle TrackRect(Rectangle row)
    {
        return new Rectangle(row.X, row.Y + row.Height - TrackHeight - Px(8), row.Width, TrackHeight);
    }

    // ---------------- DRAW (no simulation changes) ----------------

    public void Draw(GameEngine engine, Color accent)
    {
        if (!IsOpen) return;

        Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Shade);

        List<(Choice choice, string label)> buttons = Buttons(engine);
        string[] lines = PageText();
        Rectangle panel = PanelRect(buttons.Count, lines.Length, SliderCount());
        UiDraw.Panel(panel, accent);

        int x = (int)panel.X + Pad;
        int y = (int)panel.Y + Pad;
        UiText.Draw(PageTitle(), x, y, TitleSize, accent);
        y += TitleSize + Pad;

        foreach (string line in lines)
        {
            UiText.Draw(line, x, y, BodySize, Palette.DimText);
            y += LineHeight;
        }

        for (int i = 0; i < SliderCount(); i++)
        {
            DrawSlider(SliderRect(panel, i), sliders[i], accent, held: i == draggingSlider);
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            DrawButton(ButtonRect(panel, i, buttons.Count), buttons[i].label, accent);
        }
    }

    // Label and percent on top, then a track filled up to the value, with a small knob at the end of the fill.
    private static void DrawSlider(Rectangle row, Slider slider, Color accent, bool held)
    {
        if (slider.IsHandColor)
        {
            DrawHandColorSlider(row, slider, accent, held);
            return;
        }

        float value = slider.Get();
        bool hovered = held || Raylib.CheckCollisionPointRec(Input.GetMousePosition(), row);

        UiText.Draw(slider.Label, (int)row.X, (int)row.Y + Px(4), BodySize, Palette.Text);
        string percent = $"{(int)MathF.Round(value * 100)}%";
        int percentWidth = UiText.Measure(percent, BodySize);
        UiText.Draw(percent, (int)(row.X + row.Width) - percentWidth, (int)row.Y + Px(4), BodySize, Palette.DimText);

        Rectangle track = TrackRect(row);
        Raylib.DrawRectangleRec(track, Palette.PanelDark);
        Raylib.DrawRectangleRec(new Rectangle(track.X, track.Y, track.Width * value, track.Height), Raylib.Fade(accent, hovered ? 0.9f : 0.6f));

        Vector2 knob = new Vector2(track.X + track.Width * value, track.Y + track.Height / 2f);
        Raylib.DrawCircleV(knob, hovered ? 7f : 6f, accent);
    }

    // The track is a strip of every shade the slider can pick; the knob is filled with the hands' color right now.
    // While Groening yellow is on, the strip dims and the label says so.
    private static void DrawHandColorSlider(Rectangle row, Slider slider, Color accent, bool held)
    {
        Hands hands = GameEngine.Instance.Hands;
        bool hovered = held || Raylib.CheckCollisionPointRec(Input.GetMousePosition(), row);

        UiText.Draw(slider.Label, (int)row.X, (int)row.Y + Px(4), BodySize, Palette.Text);
        if (hands.Yellow)
        {
            const string Note = "Groening yellow";
            UiText.Draw(Note, (int)(row.X + row.Width) - UiText.Measure(Note, BodySize), (int)row.Y + Px(4), BodySize, Palette.DimText);
        }

        Rectangle track = TrackRect(row);
        const int Steps = 32;
        float stepWidth = track.Width / Steps;
        float strength = hands.Yellow ? 0.35f : 1f;
        for (int i = 0; i < Steps; i++)
        {
            Color shade = Raylib.Fade(Hands.ToneColor((i + 0.5f) / Steps), strength);
            Raylib.DrawRectangleRec(new Rectangle(track.X + i * stepWidth, track.Y, stepWidth + 1f, track.Height), shade);
        }

        Vector2 knob = new Vector2(track.X + track.Width * slider.Get(), track.Y + track.Height / 2f);
        float radius = hovered ? 8f : 7f;
        Raylib.DrawCircleV(knob, radius + 1.5f, accent);
        Raylib.DrawCircleV(knob, radius, hands.SkinColor);
    }

    // The shared flat button plus a border, so the choices stand out over the shaded screen.
    private static void DrawButton(Rectangle r, string label, Color accent)
    {
        UiDraw.Button(r, label, accent, textSize: Px(20));
        bool hovered = Raylib.CheckCollisionPointRec(Input.GetMousePosition(), r);
        Raylib.DrawRectangleLinesEx(r, 1f, Raylib.Fade(accent, hovered ? 0.9f : 0.4f));
    }
}
