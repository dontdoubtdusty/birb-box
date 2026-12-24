using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The answer to something you just clicked ("Too close to a rock."), on a small card beside the pointer for a few seconds
// (5.81.0; these lines used to show only in the Bird Log). Say also writes the line in the log. For lines that answer the
// player's own click and that nothing else on screen shows: arrivals, weather and the like go to EventLog.Add alone.
// One card at a time: a new answer takes the old one's place. It never takes the mouse, so clicks go through it.
public static class ClickNotes
{
    // LOOK (panel pixels, so it grows with the player's text size)
    private const int TextSize = 14, LineHeight = 20, Pad = 10, MaxTextWidth = 280;
    private const int MaxTextWidthAbove = 420;    // above a row there is room for one long line, not two
    private const float PointerGap = 28f;         // from the pointer to the card
    private const float ClearGap = 12f;           // from a panel it was asked to keep clear of
    private const float AboveGap = 6f;
    private const float ScreenMargin = 8f;

    // TIMING (seconds; it waits while the Esc menu is open)
    private const float BaseTime = 3f, TimePerLetter = 0.045f;    // longer lines stay longer
    private const float FadeTime = 0.4f;

    private static string text = "";
    private static float left;                    // seconds it has left
    private static Vector2 pointer;               // panel pixels, where the mouse was when it was said
    private static Rectangle? clear;
    private static bool above;                    // its foot is level with the top of clear, not beside the pointer

    // The line showing now, or null, and its card as last drawn in panel pixels (read by the check shots).
    public static string? Showing => left > 0f ? text : null;
    public static Rectangle Card { get; private set; }

    // Shows this line beside the pointer and writes it in the Bird Log. keepClear: a panel (panel pixels) the card goes beside;
    // riseAbove also keeps it higher than that, for a row whose tip opens right beside it.
    public static void Say(string line, Rectangle? keepClear = null, bool riseAbove = false)
    {
        EventLog.Add(line);
        text = line;
        left = BaseTime + line.Length * TimePerLetter;
        pointer = UiSpace.Mouse;
        clear = keepClear;
        above = riseAbove;
    }

    // Takes the card away early, once what it said no longer holds (the feeder is down, the bucket has seed).
    public static void Clear() => left = 0f;

    public static void Update(float dt) => left = MathF.Max(0f, left - dt);

    // Called while the panels are drawn, inside UiSpace, over them.
    public static void Draw(Color accent)
    {
        if (left <= 0f) return;
        List<string> lines = UiText.Wrap(text, TextSize, above ? MaxTextWidthAbove : MaxTextWidth);
        Card = Place(lines.Max(line => UiText.Measure(line, TextSize)) + Pad * 2, lines.Count * LineHeight + Pad * 2 - (LineHeight - TextSize));

        float fade = MathF.Min(1f, left / FadeTime);
        UiDraw.Panel(Card, Raylib.Fade(accent, fade), Raylib.Fade(Palette.CardFill, fade * Palette.CardFill.A / 255f));
        for (int i = 0; i < lines.Count; i++)
        {
            UiText.Draw(lines[i], (int)Card.X + Pad, (int)Card.Y + Pad + i * LineHeight, TextSize, Raylib.Fade(Palette.Text, fade));
        }
    }

    // To the right of the pointer (or of the panel to keep clear), or to the left where the window ends, always on screen.
    private static Rectangle Place(float width, float height)
    {
        float right = clear is Rectangle c ? c.X + c.Width + ClearGap : pointer.X + PointerGap;
        float leftSide = (clear is Rectangle k ? k.X - ClearGap : pointer.X - PointerGap) - width;
        float x = right + width <= UiSpace.ScreenWidth - ScreenMargin ? right : leftSide;
        x = Math.Clamp(x, ScreenMargin, MathF.Max(ScreenMargin, UiSpace.ScreenWidth - width - ScreenMargin));
        float top = above && clear is Rectangle row ? row.Y - AboveGap - height : pointer.Y - height / 2f;
        float y = Math.Clamp(top, ScreenMargin, MathF.Max(ScreenMargin, UiSpace.ScreenHeight - height - ScreenMargin));
        return new Rectangle(MathF.Round(x), MathF.Round(y), width, height);
    }
}
