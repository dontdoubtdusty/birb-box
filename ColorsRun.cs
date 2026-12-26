using Raylib_cs;
using BirbEngine;

// --run colors: writes the game's text colors and what they sit on (Birb Engine ColorPairs, kit format in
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
        pairs.Add("panel.header", accent, Palette.PanelFill, false, inSlot);
        pairs.Add("panel.trait-word", Palette.BrassLight, Palette.PanelFill, false, inSlot);
        pairs.Add("panel.text-on-bar", Palette.Text, Palette.PanelDark);                                          // a full seed bag row
        pairs.Add("panel.dim-text-on-bar", Palette.DimText, Palette.PanelDark);                                   // an empty bag, the amount left
        pairs.Add("panel.text-on-bar-hovered", Palette.Text, Raylib.Fade(accent, 0.25f), false, Palette.PanelDark); // the bag under the mouse
        pairs.Add("panel.button", Palette.Text, Raylib.Fade(accent, 0.18f), false, Palette.PanelFill, Palette.BrassDark);
        pairs.Add("panel.button-hovered", Palette.Text, Raylib.Fade(accent, 0.35f), false, Palette.PanelFill, Palette.BrassDark);
        pairs.Add("panel.button-lit", Palette.BrassDark, Raylib.Fade(accent, 0.8f), false, Palette.PanelFill, Palette.BrassDark);
        pairs.Add("speed-button", Palette.Text, Palette.Brass);                                                    // the round pause and speed buttons
        pairs.Add("speed-button-hovered", Palette.BrassDark, Palette.BrassLight);
        pairs.Add("speed-button-lit", Palette.BrassDark, Raylib.Fade(accent, 0.8f), false, Palette.Brass);

        // The deck's BIRB and SHOP words, unlit, on its panel (the room's light shifts both a little).
        pairs.Add("deck.word", Rocker.WordBrass, ControlDeck.Panel, true);

        // The cards float over the garden, and the store's tags and ledger over the store, so both backdrops. The bird
        // and feeder cards, tags and ledger use the nearly solid CardFill; tips are solid.
        foreach (var (name, behind) in new[] { ("dark", DarkBackdrop), ("bright", BrightBackdrop) })
        {
            pairs.Add($"card-{name}.text", Palette.Text, Palette.CardFill, false, behind);                       // need labels, tip text, the answers to a click (ClickNotes)
            pairs.Add($"card-{name}.dim-text", Palette.DimText, Palette.CardFill, false, behind);                // activity, age, scale names
            pairs.Add($"card-{name}.faint-text", Palette.FaintText, Palette.CardFill, false, behind);            // average trait words, "Nothing stands out"
            pairs.Add($"card-{name}.need-low", Hud.NeedLow, Palette.CardFill, false, behind);                         // a need the bird will see to
            pairs.Add($"card-{name}.feeder-nearly-full", FeederGauge.Amber, Palette.CardFill, false, behind);        // the feeder gauge's number
            pairs.Add($"card-{name}.header", accent, Palette.CardFill, false, behind);                           // SELECTED, tip links
            pairs.Add($"card-{name}.trait-word", Palette.BrassLight, Palette.CardFill, false, behind);           // trait words, tip titles
            foreach (Species species in Birds.All)
                pairs.Add($"card-{name}.name-{species.Key}", species.Color, Palette.CardFill, true, behind);    // the bird's name, in its species color

            // Price tags (PriceTag) and the ledger (Ledger): seed product names and feather prices in their colors
            foreach (SeedType seed in Seeds.All)
                pairs.Add($"tag-{name}.product-{seed}", Seeds.Get(seed).Color, Palette.CardFill, true, behind);
            foreach (FeatherTier tier in FeatherTiers.All)
                pairs.Add($"tag-{name}.price-{tier.Name}", tier.Color, Palette.CardFill, true, behind);
            pairs.Add($"tag-{name}.warning", PriceTag.Warning, Palette.CardFill, false, behind);                  // "You have 2."
            pairs.Add($"ledger-{name}.row-picked", Palette.Text, Raylib.Fade(accent, 0.35f), false, Palette.CardFill, behind);
            pairs.Add($"ledger-{name}.row-hovered", Palette.Text, Raylib.Fade(accent, 0.18f), false, Palette.CardFill, behind);
            pairs.Add($"ledger-{name}.disabled-button", Palette.DimText, Raylib.Fade(accent, 0.08f), false, Palette.CardFill, behind);

            // Hover tags over the room (the radio): the plain panel
            pairs.Add($"room-tag-{name}.text", Palette.Text, Palette.PanelFill, false, behind);
            pairs.Add($"room-tag-{name}.header", accent, Palette.PanelFill, false, behind);
            pairs.Add($"menu-{name}.text", Palette.Text, Palette.PanelFill, false, MenuShade, behind);
            pairs.Add($"menu-{name}.dim-text", Palette.DimText, Palette.PanelFill, false, MenuShade, behind);
            pairs.Add($"menu-{name}.title", accent, Palette.PanelFill, true, MenuShade, behind);
            pairs.AddImGuiStyle(behind, $"imgui-{name}");
        }

        // Solid backgrounds, the same over any backdrop: the rename box and the tips.
        pairs.Add("card.text-on-dark", Palette.Text, Palette.PanelDark);                            // the rename box
        pairs.Add("tip.text", Palette.Text, Palette.TipFill);
        pairs.Add("tip.dim-text", Palette.DimText, Palette.TipFill);

        // Chat lines over the garden: every letter has a solid dark outline, so the text is checked against it
        // (the plate behind is faint and does not carry the contrast).
        foreach (Species species in Birds.All)
        {
            Color chatName = ChatMessages.Lighten(species.Color);
            pairs.Add($"chat.name-{species.Key}", chatName, ChatMessages.OutlineColor, true);
            pairs.Add($"chat.leaving-name-{species.Key}", Raylib.ColorBrightness(chatName, -0.3f), ChatMessages.OutlineColor, true);
        }
        pairs.Add("chat.text", Palette.Text, ChatMessages.OutlineColor, true);
        pairs.Add("chat.leaving-text", Palette.DimText, ChatMessages.OutlineColor, true);

        string file = pairs.Write(Path.Combine(run.OutFolder, "colors.txt"), $"{GameEngine.Version} colors (--run colors)");
        run.Report.Check("colors written", pairs.Count > 0, $"{pairs.Count} pairs in {file}");
        run.Report.Line("Next", "node ../claude/tools/contrast-check.js on that file (Contrast.bat does both)");
    }
}
