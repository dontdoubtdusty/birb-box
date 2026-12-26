using System.Numerics;
using Raylib_cs;
using BirbEngine;

// All in-game text (everything except the ImGui windows) is drawn through here. Larger text is in Arkhane, the game's
// own font (kept and drawn by Birb Engine's Arkhane; made by tools/make_arkhane.py); small text is in Chakra Petch
// (see SmallMaxSize). Draw and Measure work like Raylib.DrawText and Raylib.MeasureText, so the sizes used around the
// code mean the same thing they did with raylib's built-in font.
public static class UiText
{
    // Small text is hard to read in Arkhane, so sizes up to this use Chakra Petch, a squared-off sans
    // whose cut corners match Arkhane's. Bigger sizes use Arkhane.
    private const int SmallMaxSize = 18;
    private const string SmallFontFile = "fonts/ChakraPetch-Medium.ttf";
    private const float SmallSizeScale = 1.4f;   // Chakra Petch's capitals are short for the size, so it is drawn larger.
    private const float SmallLift = 0.2f;        // Nudges small text up to sit where the old text did.

    // Chakra Petch loaded once per pixel size, the first time that size is used, so every size stays sharp. Inside
    // Birb Engine's UiSpace (the side panels at a larger text size) it is loaded at the size it lands on screen.
    private static readonly Dictionary<int, Font> smallFonts = new();

    // Draws one line of text with its top-left corner at x, y.
    public static void Draw(string text, int x, int y, int size, Color color)
    {
        if (size <= SmallMaxSize)
        {
            Font font = SmallFont(size);
            Raylib.DrawTextEx(font, text, new Vector2(x, y - (int)(size * SmallLift)), font.BaseSize / SpaceScale, 0f, color);
            return;
        }
        Arkhane.Draw(text, x, y, size, color);
    }

    // Width of a line of text in pixels, as Draw would lay it out.
    public static int Measure(string text, int size)
    {
        if (size <= SmallMaxSize)
        {
            Font font = SmallFont(size);
            return (int)Raylib.MeasureTextEx(font, text, font.BaseSize / SpaceScale, 0f).X;
        }
        return Arkhane.Measure(text, size);
    }

    // The text broken into lines that fit maxWidth. A word too long for a line (a folder's path) is cut where it must be.
    public static List<string> Wrap(string text, int size, int maxWidth)
    {
        List<string> lines = new();
        string line = "";
        foreach (string next in text.Split(' '))
        {
            string word = next;
            string attempt = line.Length == 0 ? word : line + " " + word;
            if (Measure(attempt, size) <= maxWidth)
            {
                line = attempt;
                continue;
            }
            if (line.Length > 0) lines.Add(line);
            while (word.Length > 1 && Measure(word, size) > maxWidth)
            {
                int fits = word.Length - 1;
                while (fits > 1 && Measure(word[..fits], size) > maxWidth) fits--;
                lines.Add(word[..fits]);
                word = word[fits..];
            }
            line = word;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private static Font SmallFont(int size)
    {
        int pixelSize = (int)MathF.Round(size * SmallSizeScale * SpaceScale);
        if (!smallFonts.TryGetValue(pixelSize, out Font font))
        {
            font = Raylib.LoadFontEx(Assets.PathTo(SmallFontFile), pixelSize, null!, 0);
            smallFonts[pixelSize] = font;
        }
        return font;
    }

    // A line of white text on clear as a picture in the PC's memory, with this much room around it. Its rows run bottom
    // to top, as a render texture's do. The caller unloads it.
    public static Image MakePicture(string text, int size, int margin)
    {
        RenderTexture2D page = Raylib.LoadRenderTexture(Measure(text, size) + margin * 2, size + margin * 2);
        Raylib.BeginTextureMode(page);
        Raylib.ClearBackground(new Color(255, 255, 255, 0));
        Draw(text, margin, margin, size, Color.White);
        Raylib.EndTextureMode();
        Image picture = Raylib.LoadImageFromTexture(page.Texture);
        Raylib.UnloadRenderTexture(page);
        return picture;
    }

    // How much bigger than its size the text lands on screen (UiSpace's scale while drawing in it, else 1).
    private static float SpaceScale => UiSpace.Active ? UiSpace.Scale : 1f;

    public static void Unload()
    {
        foreach (Font font in smallFonts.Values) Raylib.UnloadFont(font);
        smallFonts.Clear();
        Arkhane.Unload();
    }
}
