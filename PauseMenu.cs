using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The Esc menu. Opening it pauses the box; closing it puts the pause state back how it was.
// Drawn with plain Raylib in the same panel style as the HUD. Works by mouse or by keyboard: arrow keys (or Tab)
// move a visible focus, Enter or Space picks, Left and Right move a slider. On the skin tone wheel (Hands page) Enter
// takes hold of it, the arrows move it, and Enter lets go.
public class PauseMenu
{
    private enum Page { Main, Settings, Hands, Accessibility, Controls, ConfirmQuit, ConfirmNewWorld }
    private enum Choice { Resume, Designer, Wiki, Fullscreen, Settings, FullscreenType, NameTags, Hands, Rainbow, GroeningYellow, SkinTone, Quality, Lightning, TableSet, Accessibility, ColorAid, TextSize, Controls, NewWorld, Quit, Back, YesQuit, YesNewWorld }

    public bool IsOpen { get; private set; }
    public bool QuitRequested { get; private set; }
    public bool ShowingHands => IsOpen && page == Page.Hands;    // both hands are held up to show their color

    private Page page = Page.Main;
    private bool wasPaused;    // the pause state from before the menu opened

    // LAYOUT, in pixels at 100% text size; the player's text size (Birb Engine TextSize) scales all of it.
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
    private static int Px(float pixels) => BirbEngine.TextSize.Px(pixels);

    // SLIDERS (Settings page, and the rainbow on the Hands page). The volume ones read and write a level in Sounds.
    // Func is "a bit of code that returns a value", Action is "a bit of code that takes one".
    // IsHandColor: drawn as a rainbow strip instead of a percent bar.
    private record Slider(string Label, Func<float> Get, Action<float> Set, bool IsHandColor = false);
    private static readonly Slider[] sliders =
    {
        new("Master", () => Sounds.Master, v => Sounds.Master = v),
        new("Hologram hum", () => Sounds.HumLevel, v => Sounds.HumLevel = v),
        new("Birds", () => Sounds.BirdLevel, v => Sounds.BirdLevel = v),
        new("Effects", () => Sounds.EffectsLevel, v => Sounds.EffectsLevel = v),
    };
    private static readonly Slider vitiligo = new("Vitiligo", () => GameEngine.Instance.Hands.Vitiligo, v => GameEngine.Instance.Hands.Vitiligo = v);
    private static readonly Slider[] rainbowSliders = { new("Hand color", () => GameEngine.Instance.Hands.Hue, v => GameEngine.Instance.Hands.Hue = v, IsHandColor: true), vitiligo };
    private static readonly Slider[] handSliders = { vitiligo };
    private static readonly Slider[] none = Array.Empty<Slider>();
    private Slider[] PageSliders => page switch
    {
        Page.Settings => sliders,
        Page.Hands when GameEngine.Instance.Hands.Coloring == HandColoring.Rainbow => rainbowSliders,
        Page.Hands => handSliders,
        _ => none,
    };


    private int draggingSlider = -1;    // which slider the mouse is holding, -1 for none

    // THE SKIN TONE WHEEL (Hands page, natural skin tones). It is the page's first item for the keyboard.
    private bool WheelShown => page == Page.Hands && GameEngine.Instance.Hands.Coloring == HandColoring.Skin;
    private bool draggingWheel;    // the mouse is holding it
    private bool wheelHeld;        // the keyboard is: the arrows move the tone instead of the focus
    private const float WheelStep = 0.03f;
    private int FirstSlider => WheelShown ? 1 : 0;    // where the sliders start in the keyboard's order
    private int Pickers => FirstSlider + PageSliders.Length;    // and the buttons

    // Room for the wheel or the rainbow, kept in every choice so nothing jumps. It gives way in a small window with large
    // text, so the page stays one column wide and the hands show on both sides of it.
    private int PickerHeight()
    {
        if (page != Page.Hands) return 0;
        int others = Height(HandButtons, 0, 1, 0);
        return Math.Clamp(Raylib.GetScreenHeight() - ScreenMargin * 2 - others, Px(110), Px(196));
    }
    private const int HandButtons = 4;
    public float HandsPageHalfWidth => ShowingHands ? PanelWidth / 2f : 0f;

    // KEYBOARD FOCUS: an index into the page's sliders, then its buttons; -1 when the mouse is in use (no outline).
    private int focus = -1;
    private const float SliderStep = 0.05f;    // how far Left or Right moves a focused slider

    // ---------------- UPDATE (no drawing) ----------------

    // Esc opens the menu, steps back from a sub-page, or closes it from the main page.
    public void Update(GameEngine engine)
    {
        if (Input.IsKeyPressed(KeyboardKey.Escape))
        {
            if (!IsOpen) Open(engine);
            else if (wheelHeld) wheelHeld = false;
            else if (page == Page.Hands) GoTo(Page.Settings, engine);
            else if (page != Page.Main) GoTo(Page.Main, engine);
            else Close(engine);
            return;
        }

        if (!IsOpen) return;

        List<(Choice choice, string label)> buttons = Buttons(engine);
        if (UpdateKeys(engine, buttons)) return;
        Rectangle panel = PanelRect(buttons.Count, PageText().Length, SliderCount());
        UpdateSliders(panel);
        if (UpdateWheel(panel)) return;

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

    // Keyboard: Up/Down (also W/S, Tab and Shift+Tab) move the focus round the page, Left/Right (A/D) move a focused
    // slider, Enter or Space picks a focused button. The first key shows the focus; moving the mouse hides it again.
    // True when a button was picked, since the page may have changed under the list.
    private bool UpdateKeys(GameEngine engine, List<(Choice choice, string label)> buttons)
    {
        if (Input.GetMouseDelta() != Vector2.Zero || Input.IsMouseButtonPressed(MouseButton.Left)) focus = -1;
        if (focus != 0 || !WheelShown) wheelHeld = false;
        if (UpdateWheelKeys()) return false;

        int count = Pickers + buttons.Count;
        bool shift = Input.IsKeyDown(KeyboardKey.LeftShift) || Input.IsKeyDown(KeyboardKey.RightShift);
        bool tab = Pressed(KeyboardKey.Tab);
        int move = 0;
        if (Pressed(KeyboardKey.Down) || Pressed(KeyboardKey.S) || (tab && !shift)) move = 1;
        if (Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.W) || (tab && shift)) move = -1;
        if (move != 0)
        {
            focus = focus < 0 ? (move > 0 ? 0 : count - 1) : (focus + move + count) % count;
            return false;
        }
        if (focus < 0) return false;
        focus = Math.Min(focus, count - 1);

        if (focus >= FirstSlider && focus < Pickers)
        {
            int nudge = (Pressed(KeyboardKey.Right) || Pressed(KeyboardKey.D) ? 1 : 0) - (Pressed(KeyboardKey.Left) || Pressed(KeyboardKey.A) ? 1 : 0);
            if (nudge != 0) PageSliders[focus - FirstSlider].Set(Math.Clamp(PageSliders[focus - FirstSlider].Get() + nudge * SliderStep, 0f, 1f));
            return false;
        }

        if (focus >= Pickers && PickPressed())
        {
            Pick(buttons[focus - Pickers].choice, engine);
            return true;
        }
        return false;
    }

    private static bool PickPressed() => Pressed(KeyboardKey.Enter) || Pressed(KeyboardKey.KpEnter) || Pressed(KeyboardKey.Space);

    // Enter on the focused wheel takes hold of it or lets go. While held, the arrows (WASD) move the tone across it.
    // True when the keys were for the wheel.
    private bool UpdateWheelKeys()
    {
        if (!WheelShown || focus != 0) return false;
        if (PickPressed())
        {
            wheelHeld = !wheelHeld;
            return true;
        }
        if (!wheelHeld) return false;
        Vector2 move = new Vector2(
            (Pressed(KeyboardKey.Right) || Pressed(KeyboardKey.D) ? 1 : 0) - (Pressed(KeyboardKey.Left) || Pressed(KeyboardKey.A) ? 1 : 0),
            (Pressed(KeyboardKey.Down) || Pressed(KeyboardKey.S) ? 1 : 0) - (Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.W) ? 1 : 0));
        if (move != Vector2.Zero)
        {
            Hands hands = GameEngine.Instance.Hands;
            SetTone(Vector2.Zero, 1f, SkinTones.Spot(Vector2.Zero, 1f, hands.SkinDepth, hands.SkinUndertone) + move * WheelStep);
        }
        return !Pressed(KeyboardKey.Tab);
    }

    private static void SetTone(Vector2 center, float radius, Vector2 spot) =>
        (GameEngine.Instance.Hands.SkinDepth, GameEngine.Instance.Hands.SkinUndertone) = SkinTones.Read(center, radius, spot);

    // Press on the wheel to grab the tone, drag to move it, let go to drop it. True while the mouse has it.
    private bool UpdateWheel(Rectangle panel)
    {
        if (!WheelShown || !Input.IsMouseButtonDown(MouseButton.Left)) draggingWheel = false;
        if (!WheelShown) return false;
        (Vector2 center, float radius) = Wheel(panel);
        if (Input.IsMouseButtonPressed(MouseButton.Left) && Vector2.Distance(Input.GetMousePosition(), center) <= radius + Px(4)) draggingWheel = true;
        if (draggingWheel) SetTone(center, radius, Input.GetMousePosition());
        return draggingWheel;
    }

    // A key pressed this frame, or held long enough to repeat.
    private static bool Pressed(KeyboardKey key) => Input.IsKeyPressed(key) || Input.IsKeyPressedRepeat(key);

    // Changes page. With the keyboard in use the focus lands somewhere useful: back on the button that led to the
    // page you leave, on Cancel in a "are you sure" page (so a stray Enter never quits), else on the first item.
    private void GoTo(Page next, GameEngine engine)
    {
        Page from = page;
        page = next;
        if (focus < 0) return;

        List<(Choice choice, string label)> buttons = Buttons(engine);
        int index = 0;
        if (next == Page.Main)
        {
            Choice cameFrom = from switch
            {
                Page.Settings => Choice.Settings,
                Page.Accessibility => Choice.Accessibility,
                Page.Controls => Choice.Controls,
                Page.ConfirmQuit => Choice.Quit,
                Page.ConfirmNewWorld => Choice.NewWorld,
                _ => Choice.Resume,
            };
            index = Math.Max(0, buttons.FindIndex(b => b.choice == cameFrom)) + Pickers;
        }
        else if (from == Page.Hands) index = Pickers + buttons.FindIndex(b => b.choice == Choice.Hands);
        else if (next is Page.ConfirmQuit or Page.ConfirmNewWorld)
        {
            index = Pickers + buttons.Count - 1;
        }
        focus = index;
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
            PageSliders[draggingSlider].Set(Math.Clamp((mouse.X - track.X) / track.Width, 0f, 1f));
        }
    }

    private int SliderCount() => PageSliders.Length;

    private void Open(GameEngine engine)
    {
        IsOpen = true;
        page = Page.Main;
        focus = 0;    // opened with Esc, so the keyboard is in hand: show where Enter goes
        wasPaused = engine.Paused;
        engine.Paused = true;
        engine.HoveredBird = null;
    }

    // Tool runs (check pictures): show one page by name ("Settings", "Accessibility"), and shut the menu without
    // saving settings, since a tool run never writes the player's files.
    // focusAt: the keyboard focus to show (an index into the page's sliders, then buttons), -1 for none.
    internal void ShowPageForShot(GameEngine engine, string name, int focusAt = -1)
    {
        if (!IsOpen) Open(engine);
        page = Enum.Parse<Page>(name);
        focus = focusAt;
    }
    internal (Vector2 Center, float Radius) WheelForShot => Wheel(PanelRect(HandButtons, 0, SliderCount()));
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
            case Choice.Settings: GoTo(Page.Settings, engine); break;
            case Choice.FullscreenType: engine.Window.SetTrueFullscreen(!engine.Window.TrueFullscreen); break;
            case Choice.NameTags: CycleNameTags(engine.Renderer.ChatMessages); break;
            case Choice.Hands: GoTo(Page.Hands, engine); break;
            case Choice.Rainbow: SetColoring(engine, HandColoring.Rainbow); break;
            case Choice.GroeningYellow: SetColoring(engine, HandColoring.Yellow); break;
            case Choice.SkinTone: SetColoring(engine, HandColoring.Skin); break;
            case Choice.Quality: CycleQuality(engine.Renderer); break;
            case Choice.Lightning: CycleLightning(engine.Renderer); break;
            case Choice.TableSet: engine.PutOnTable(engine.OnTable == TableSetKind.Radio ? TableSetKind.Tv : TableSetKind.Radio); break;
            case Choice.Accessibility: GoTo(Page.Accessibility, engine); break;
            case Choice.ColorAid: ColorFilter.Cycle(); break;
            case Choice.TextSize: BirbEngine.TextSize.Cycle(); break;
            case Choice.Controls: GoTo(Page.Controls, engine); break;
            case Choice.NewWorld: GoTo(Page.ConfirmNewWorld, engine); break;
            case Choice.YesNewWorld:
                engine.Saves.StartNewWorld(engine);
                engine.Saves.Save(engine);
                EventLog.Add("The old patch fades into the fog. A new one flickers into view.");
                Close(engine);
                break;
            case Choice.Quit: GoTo(Page.ConfirmQuit, engine); break;
            case Choice.Back: GoTo(page == Page.Hands ? Page.Settings : Page.Main, engine); break;
            case Choice.YesQuit: QuitRequested = true; break;
        }
    }

    // The slider or wheel above the buttons comes and goes with the choice, so the keyboard focus moves along with its button.
    private void SetColoring(GameEngine engine, HandColoring coloring)
    {
        int before = Pickers;
        engine.Hands.Coloring = coloring;
        if (focus >= 0) focus += Pickers - before;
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
                    (Choice.Hands, "Hands"),
                    (Choice.Quality, QualityLabel(engine.Renderer.Quality)),
                    (Choice.Lightning, LightningLabel(engine.Renderer.LightningGlow)),
                    (Choice.TableSet, engine.OnTable == TableSetKind.Tv ? "On the table: TV" : "On the table: Radio"),
                    (Choice.Back, "Back"),
                };
            case Page.Hands:
                string On(HandColoring coloring) => engine.Hands.Coloring == coloring ? " (on)" : "";
                return new()
                {
                    (Choice.Rainbow, "Rainbow" + On(HandColoring.Rainbow)),
                    (Choice.GroeningYellow, "Groening yellow" + On(HandColoring.Yellow)),
                    (Choice.SkinTone, "Skin tones" + On(HandColoring.Skin)),
                    (Choice.Back, "Back"),
                };
            case Page.Accessibility:
                return new()
                {
                    (Choice.ColorAid, ColorFilter.Label),
                    (Choice.TextSize, BirbEngine.TextSize.Label),
                    (Choice.Back, "Back"),
                };
            case Page.ConfirmQuit:
                return new() { (Choice.YesQuit, "Yes, quit"), (Choice.Back, "Cancel") };
            case Page.ConfirmNewWorld:
                return new() { (Choice.YesNewWorld, "Yes, start over"), (Choice.Back, "Cancel") };
            default:
                List<(Choice, string)> main = new()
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
                if (BirbDesigner.Shelved) main.RemoveAll(button => button.Item1 == Choice.Designer);
                return main;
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
            case Page.Hands: return "HANDS";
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
            case Page.Hands: return Array.Empty<string>();
            case Page.Accessibility: return new[] { "Colorblind aid shifts the colors that eye mixes up", "into ones it can tell apart.", "Text size changes the panels and menus." };
            case Page.ConfirmQuit: return new[] { "Your terrarium is saved and will be here next time." };
            case Page.ConfirmNewWorld: return new[] { "The birds, seed, feeders, feathers and bags here", "will be gone for good." };
            default: return new[] { GameEngine.Version };
        }
    }

    // ---------------- LAYOUT ----------------

    // Title, then text lines, then sliders, then buttons, centered on screen. The panel grows to fit; when one
    // column would run off the window (large text, small window), the sliders and buttons go in two.
    private Rectangle PanelRect(int buttonCount, int textLines, int sliderCount)
    {
        int columns = Columns(buttonCount, textLines, sliderCount);
        int width = columns == 1 ? PanelWidth : PanelWidth * 2 - Pad;
        int height = Height(ButtonRows(buttonCount, columns), textLines, page == Page.Hands ? 1 : ButtonRows(sliderCount, columns), PickerHeight());
        float x = (Raylib.GetScreenWidth() - width) / 2f;
        float y = MathF.Max(ScreenMargin, (Raylib.GetScreenHeight() - height) / 2f);
        return new Rectangle(x, y, width, height);
    }

    private static int Height(int buttonRows, int textLines, int sliderRows, int pickerHeight) =>
        Pad + TitleSize + Pad + textLines * LineHeight + Pad + sliderRows * SliderRowHeight + pickerHeight
        + buttonRows * (ButtonHeight + ButtonGap) - ButtonGap + Pad;

    // One column unless that is taller than the window allows.
    private int Columns(int buttonCount, int textLines, int sliderCount) =>
        page != Page.Hands && Height(buttonCount, textLines, sliderCount, 0) > Raylib.GetScreenHeight() - ScreenMargin * 2 && buttonCount > 1 ? 2 : 1;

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
        if (page == Page.Hands)    // the rainbow in the middle of the picker's room, vitiligo under it
        {
            Rectangle room = PickerRoom(panel);
            bool rainbow = index < PageSliders.Length - 1;
            return new Rectangle(room.X, rainbow ? room.Y + (room.Height - SliderRowHeight) / 2f : room.Y + room.Height, room.Width, SliderRowHeight);
        }
        int columns = panel.Width > PanelWidth ? 2 : 1;
        int rows = ButtonRows(SliderCount(), columns);
        float columnWidth = columns == 1 ? panel.Width - Pad * 2 : (panel.Width - Pad * 3) / 2f;
        float top = panel.Y + Pad + TitleSize + Pad + PageText().Length * LineHeight + Pad;
        int row = index % rows, column = index / rows;
        return new Rectangle(panel.X + Pad + column * (columnWidth + Pad), top + row * SliderRowHeight, columnWidth, SliderRowHeight);
    }

    // The Hands page's room for the rainbow or the wheel, between the title and the buttons, one column wide.
    private Rectangle PickerRoom(Rectangle panel)
    {
        float width = PanelWidth - Pad * 2;
        return new Rectangle(panel.X + (panel.Width - width) / 2f, panel.Y + Pad + TitleSize + Pad, width, PickerHeight());
    }

    private (Vector2 Center, float Radius) Wheel(Rectangle panel)
    {
        Rectangle room = PickerRoom(panel);
        return (new Vector2(room.X + room.Width / 2f, room.Y + room.Height / 2f - Px(8)), room.Height / 2f - Px(20));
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
        if (page == Page.Hands) engine.Renderer.DrawHands(engine.Hands);    // over the shade, or its color would not match the slider's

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
            Rectangle row = SliderRect(panel, i);
            DrawSlider(row, PageSliders[i], accent, held: i == draggingSlider || i == focus);
            if (i + FirstSlider == focus) DrawFocus(row);
        }
        if (WheelShown) DrawWheel(panel, engine.Hands, accent);

        for (int i = 0; i < buttons.Count; i++)
        {
            Rectangle r = ButtonRect(panel, i, buttons.Count);
            DrawButton(r, buttons[i].label, accent);
            if (i + Pickers == focus) DrawFocus(r);
        }
    }

    // The keyboard focus: a bright outline drawn just outside the item, thicker than any hover border.
    private static void DrawFocus(Rectangle r)
    {
        float grow = Px(4);
        Raylib.DrawRectangleLinesEx(new Rectangle(r.X - grow, r.Y - grow, r.Width + grow * 2, r.Height + grow * 2), Px(3), Palette.Text);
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

    // The track is a strip of every color the slider can pick; the knob is filled with the hands' color right now.
    private static void DrawHandColorSlider(Rectangle row, Slider slider, Color accent, bool held)
    {
        bool hovered = held || Raylib.CheckCollisionPointRec(Input.GetMousePosition(), row);
        UiText.Draw(slider.Label, (int)row.X, (int)row.Y + Px(4), BodySize, Palette.Text);

        Rectangle track = TrackRect(row);
        const int Steps = 96;
        float stepWidth = track.Width / Steps;
        for (int i = 0; i < Steps; i++)
            Raylib.DrawRectangleRec(new Rectangle(track.X + i * stepWidth, track.Y, stepWidth + 1f, track.Height), Hands.HueColor((i + 0.5f) / Steps));

        DrawPickKnob(new Vector2(track.X + track.Width * slider.Get(), track.Y + track.Height / 2f), accent, hovered);
    }

    // The skin tone wheel, its knob filled with the hands' tone. By keyboard: the outline, and what Enter and the arrows do.
    private void DrawWheel(Rectangle panel, Hands hands, Color accent)
    {
        (Vector2 center, float radius) = Wheel(panel);
        SkinTones.Draw(center, radius);
        Raylib.DrawRing(center, radius - 0.5f, radius + Px(1.5f), 0f, 360f, 64, Raylib.Fade(accent, 0.6f));    // so the deepest tones don't sink into the panel
        bool hovered = draggingWheel || wheelHeld || Vector2.Distance(Input.GetMousePosition(), center) <= radius;
        DrawPickKnob(SkinTones.Spot(center, radius, hands.SkinDepth, hands.SkinUndertone), accent, hovered);
        if (focus != 0) return;
        Raylib.DrawRing(center, radius + Px(3), radius + Px(6), 0f, 360f, 64, Palette.Text);
        string hint = wheelHeld ? "Arrows move, Enter lets go" : "Enter, then the arrows";
        UiText.Draw(hint, (int)(center.X - UiText.Measure(hint, BodySize) / 2f), (int)(center.Y + radius + Px(8)), BodySize, Palette.DimText);
    }

    private static void DrawPickKnob(Vector2 at, Color accent, bool hovered)
    {
        float radius = hovered ? 8f : 7f;
        Raylib.DrawCircleV(at, radius + 2.5f, Palette.PanelDark);    // so it shows on the lightest tones too
        Raylib.DrawCircleV(at, radius + 1.5f, accent);
        Raylib.DrawCircleV(at, radius, GameEngine.Instance.Hands.SkinColor);
    }

    // The shared flat button plus a border, so the choices stand out over the shaded screen.
    private static void DrawButton(Rectangle r, string label, Color accent)
    {
        UiDraw.Button(r, label, accent, textSize: Px(20));
        bool hovered = Raylib.CheckCollisionPointRec(Input.GetMousePosition(), r);
        Raylib.DrawRectangleLinesEx(r, 1f, Raylib.Fade(accent, hovered ? 0.9f : 0.4f));
    }
}
