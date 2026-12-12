using Raylib_cs;
using Raykit;

// --run colors: writes the game's text colors and what they sit on (Raykit ColorPairs, kit format in
// ../claude/kit/tools/README.md, "Accessibility") to <out>/colors.txt, for contrast-check.js (Contrast.bat).
// Panels are see-through, so each pair is written over what is behind it: the brass recess for the side panels,
// and both the darkest (the room at night) and the brightest (the garden at noon) backdrop for the cards, the Esc
// menu and the ImGui windows. The hologram color is the default teal; a player's own color is not checked.
public static class ColorsRun
{
    private static readonly Color DarkBackdrop = new(9, 11, 18, 255);       // the room's walls (check picture "room")
    private static readonly Color BrightBackdrop = new(112, 170, 60, 255);  // the garden's grass at noon (check picture "garden")
    private static readonly Color MenuShade = new(0, 0, 0, 140);            // PauseMenu's shade over the screen

    public static void Run(GameEngine e, ToolRun run)
    {
        var pairs = new ColorPairs();
        Color accent = Palette.ToColor(e.Renderer.HoloColor);

        // The side panels: a see-through panel over the brass recess.
        Color[] inSlot = { Palette.BrassDark };
        pairs.Add("panel.text", Palette.Text, Palette.PanelFill, false, inSlot);
        pairs.Add("panel.dim-text", Palette.DimText, Palette.PanelFill, false, inSlot);
        pairs.Add("panel.dim-text-faded", Raylib.Fade(Palette.DimText, 0.7f), Palette.PanelFill, false, inSlot);    // "Nothing stands out"
        pairs.Add("panel.header", accent, Palette.PanelFill, false, inSlot);
        pairs.Add("panel.trait-word", Palette.BrassLight, Palette.PanelFill, false, inSlot);
        pairs.Add("tip.link", accent, Palette.PanelFill, false, inSlot);                                           // linked words in tips (Glossary)
        pairs.Add("panel.text-on-bar", Palette.Text, Palette.PanelDark);                                          // bag rows, need bars
        pairs.Add("panel.text-on-fill", Palette.Text, Raylib.Fade(accent, 0.8f), false, Palette.PanelDark);       // a full need or feeder bar
        pairs.Add("panel.button", Palette.Text, Raylib.Fade(accent, 0.18f), false, Palette.PanelFill, Palette.BrassDark);
        pairs.Add("panel.button-lit", Palette.BrassDark, Raylib.Fade(accent, 0.8f), false, Palette.PanelFill, Palette.BrassDark);
        pairs.Add("speed-button", Palette.Text, Palette.Brass);                                                    // the round pause and speed buttons
        pairs.Add("speed-button-hovered", Palette.Text, Palette.BrassLight);
        pairs.Add("speed-button-lit", Palette.BrassDark, Raylib.Fade(accent, 0.8f), false, Palette.Brass);

        // The bird and feeder cards float over the garden, so both backdrops.
        foreach (var (name, behind) in new[] { ("dark", DarkBackdrop), ("bright", BrightBackdrop) })
        {
            pairs.Add($"card-{name}.text", Palette.Text, Palette.PanelFill, false, behind);
            pairs.Add($"card-{name}.dim-text", Palette.DimText, Palette.PanelFill, false, behind);
            pairs.Add($"card-{name}.name", Palette.BrassLight, Palette.PanelFill, true, behind);
            pairs.Add($"menu-{name}.text", Palette.Text, Palette.PanelFill, false, MenuShade, behind);
            pairs.Add($"menu-{name}.dim-text", Palette.DimText, Palette.PanelFill, false, MenuShade, behind);
            pairs.Add($"menu-{name}.title", accent, Palette.PanelFill, true, MenuShade, behind);
            pairs.AddImGuiStyle(behind, $"imgui-{name}");
        }

        string file = pairs.Write(Path.Combine(run.OutFolder, "colors.txt"), $"{GameEngine.Version} colors (--run colors)");
        run.Report.Check("colors written", pairs.Count > 0, $"{pairs.Count} pairs in {file}");
        run.Report.Line("Next", "node ../claude/tools/contrast-check.js on that file (Contrast.bat does both)");
    }
}
