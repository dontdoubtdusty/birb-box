using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The small gauge beside a feeder: how full it is, without opening its card. Shows while you pour into the feeder and
// while the mouse rests on it. A bar in the color of the seed inside, amber once it is nearly full, and the share in
// numbers ("FULL" at the top). Drawn over the hologram with the panels, so it stays sharp at any zoom, and kept
// on screen when the feeder's top is out of view (a tube in the Hologram View).
public static class FeederGauge
{
    public const float NearlyFull = 0.85f;         // amber from here (the pour's landing ring too)
    public const float Full = 0.99f;
    public static readonly Color Amber = new Color(255, 170, 60, 255);

    private const int Width = 58, Height = 104, BarWidth = 16, Pad = 8, TextSize = 14;
    private const float SideGap = 14f;             // panel pixels between the feeder and the gauge

    public static Feeder? Shown { get; private set; }    // the feeder it was last drawn for (read by the check shots)

    // Called while the panels are drawn, inside UiSpace and under the side columns.
    public static void Draw(GameEngine engine, Color accent)
    {
        Shown = null;
        if (engine.Menu.IsOpen || engine.Designer.IsOpen || engine.Mode.InStore) return;
        Pouring pour = engine.Pour;
        Feeder? feeder = pour.IsPouring ? pour.Target : engine.Renderer.HoveredFeeder;
        if (feeder == null || !feeder.InWorld) return;
        if (!pour.IsPouring && feeder == engine.SelectedFeeder) return;    // its card is open and says the same
        if (Place(engine, feeder) is not Rectangle box) return;
        Shown = feeder;

        float full = Math.Clamp(feeder.ShownHeld / feeder.Info.Capacity, 0f, 1f);
        Color level = full >= NearlyFull ? Amber : feeder.Seed != null ? Seeds.Get(feeder.Seed.MainSeed).Color : accent;
        UiDraw.Panel(box, accent, Palette.CardFill);

        int barX = (int)(box.X + (box.Width - BarWidth) / 2f), barY = (int)box.Y + Pad;
        int barHeight = Height - Pad * 3 - TextSize;
        int filled = full > 0f ? Math.Max(2, (int)MathF.Round(barHeight * full)) : 0;
        Raylib.DrawRectangle(barX, barY, BarWidth, barHeight, Palette.PanelDark);
        Raylib.DrawRectangle(barX, barY + barHeight - filled, BarWidth, filled, level);
        Raylib.DrawRectangleLines(barX - 1, barY - 1, BarWidth + 2, barHeight + 2, Palette.DimText);

        string words = full >= Full ? "FULL" : $"{full * 100f:0}%";
        UiText.Draw(words, (int)(box.X + (box.Width - UiText.Measure(words, TextSize)) / 2f), (int)box.Y + Height - Pad - TextSize,
                    TextSize, full >= NearlyFull ? Amber : Palette.Text);
    }

    // Where it goes: to the right of the feeder as it shows on screen, at the height of its seed. Null when the feeder is behind the eye.
    private static Rectangle? Place(GameEngine engine, Feeder feeder)
    {
        ViewWindow view = engine.View;
        Camera3D camera = engine.Camera.HologramCamera;
        Vector3 seed = view.BoxToScene(view.ToLocal(feeder.Position + new Vector3(0f, feeder.Info.SeedHeight, 0f)));
        Vector3 into = Vector3.Normalize(camera.Target - camera.Position);
        if (Vector3.Dot(seed - camera.Position, into) <= 0.1f) return null;

        Vector3 right = Vector3.Normalize(Vector3.Cross(into, camera.Up));
        Vector2 edge = Raylib.GetWorldToScreen(seed + right * feeder.Info.CatchRadius * view.Zoom, camera) / UiSpace.Scale;
        float x = Math.Clamp(edge.X + SideGap, Pad, UiSpace.ScreenWidth - Width - Pad);
        float y = Math.Clamp(edge.Y - Height / 2f, Pad, UiSpace.ScreenHeight - Height - Pad);
        return new Rectangle(MathF.Round(x), MathF.Round(y), Width, Height);
    }
}
