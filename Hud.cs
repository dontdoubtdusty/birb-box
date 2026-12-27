using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The fixed on-screen HUD, drawn with plain Raylib on top of the hologram:
// the stats screen in the right side column (see SidePanels; with the time of day: a 24-hour dial, the word for it,
// the day and the season; and the weather's word), and the selected bird or feeder card
// floating at the top of the middle area. The world map is its own class (MiniMap).
// Clickable parts of the bird card: the name (click to rename), and the Follow and Center buttons.
// The bird card's activity word, Visit, need bars, Age and Fond of open their own tips beside them (GameEngine.TipArea).
// The bird card also shows the traits that make the bird stand out as slider rows, one per trait scale (hold Left Alt for
// every scale; hover a row for its tip, which opens to the card's right through GameEngine.Tips and Glossary: a trait's
// line and what it changes, or a scale's traits; its linked words open tips of their own), and its favorite seed.
// The feeder card shows the seed inside and has Move and Center buttons; its name, fill bar and seed lines open tips.
// The stats' Birds, Food, time, date, dial, weather row and feather dots open tips too.
public class Hud
{
    // LAYOUT
    private const int Margin = 12;
    private const int Pad = 10;
    private const int HeaderSize = 12;
    private const int NameSize = 20;
    public const int CardWidth = 300;    // also the width of every tip (Glossary.MakeTips)
    private const int CardBaseHeight = 192;    // the bird card without its trait rows; each shown row adds SliderRowHeight
    private const int TraitSize = 16;                                         // the "Fond of" line

    // TRAIT SLIDERS: one row per scale (name, brass track, the trait's word), a glowing pip on the bird's spot.
    private const int SliderRowHeight = 22;
    private const int RecordsShown = 3, RecordLineHeight = 17, RecordGap = 6, RecordSize = 14;    // the bird's last records, under "Fond of"
    private const int NeedGap = 6;                                    // between the three need bars
    private const int NeedHeight = 20, NeedBarHeight = 5;             // a need's label plus its bar; the bar alone
    private const int AgeSize = 16;
    public static readonly Color NeedLow = new Color(240, 158, 38, 255);     // a need the bird is going to see to
    private const int SliderWordSize = 14;
    private const int SliderGap = 10;               // between the name, the track and the word
    private const float PipRadius = 4f;
    private const float PipGlow = 9f;               // outer glow radius
    private const float PipSlide = 8f;              // how quickly pips slide to their spot (higher is quicker)
    private const float PipPulseSpeed = 2.5f;       // gentle breathing of the glow
    private readonly float[] pipSpots = new float[Traits.Scales.Length];    // 0..1 along each track, eased in Update
    private Bird? pipBird;                                                  // whose spots they are
    private const int SeedLineHeight = 20;
    private const int CardButtonHeight = 24, CardButtonGap = 6;

    // THE CLOCK DIAL: 24 hours around, midnight at the bottom and noon at the top. The lit arc runs from sunrise to sunset,
    // so it grows in summer and shrinks in winter; a dimmer band on either side is the first and last glow.
    private const float DialRadius = 30f;
    private const int DialTimeSize = 12;
    private static readonly Color DialNight = new Color(18, 26, 48, 255);
    private static readonly Color DialGlow = new Color(120, 84, 110, 255);
    private static readonly Color DialDay = new Color(196, 158, 92, 255);

    // THE WEATHER ROW (stats screen): a sky glyph, the word, three drops, and a strip of falling streaks on the right
    private const int WeatherRowHeight = 32;            // the stats screen's height counts this (SidePanels.StatsBaseHeight)
    private const int WeatherGlyphSize = 26;
    private const float DropsTwoAt = 0.5f, DropsThreeAt = 0.85f;    // how hard it rains for the second and third drop to light
    private const int StreakStripWidth = 84;
    private const float StreakMax = 16f;                // streaks in the strip at full rain
    private const float StreakSpeed = 36f, StreakSpeedGain = 44f;   // pixels a second: light rain, plus this much more at full rain
    private const float StreakLength = 7f, StreakSplat = 0.12f;     // pixels; seconds a splash lingers

    // Screen rectangles, recalculated every frame so they follow window resizes.
    private Rectangle statsRect;
    private Rectangle cardRect, nameRect, followButton, centerButton;
    internal Rectangle NameForShot => nameRect;    // where a tool run clicks to rename
    public readonly List<Rectangle> TraitRowsDrawn = new();    // the bird card's trait rows as last drawn, for the shots run
    private bool cardVisible;
    private bool showAllTraits;      // Left Alt held: a row for every scale, not just the ones the bird stands out on
    private Feeder? feeder;         // the selected feeder this frame, when its card is showing instead of a bird's

    // NAME EDITING: while this is on, the keyboard types into the name instead of steering the game.
    public bool IsEditingName { get; private set; }
    private string nameDraft = "";
    private Bird? editingBird;    // stops editing if a different bird gets selected
    private const int NameMaxWidth = CardWidth - Pad * 2 - 12;    // leaves room for the cursor

    // ---------------- UPDATE (no drawing) ----------------

    // Runs at the very start of the frame, before anything else reads the keyboard,
    // so Esc, Space, WASD and the rest go into the name instead of the game.
    public void UpdateTyping(GameEngine engine)
    {
        if (!IsEditingName) return;
        Layout(engine);

        Bird? bird = engine.SelectedBird;
        if (bird == null || bird != editingBird)
        {
            IsEditingName = false;
            return;
        }

        // GetCharPressed hands back each typed character once. Only plain ASCII letters and symbols are kept.
        int c = Input.GetCharPressed();
        while (c > 0)
        {
            string longer = nameDraft + (char)c;
            if (c >= 32 && c <= 126 && UiText.Measure(longer, NameSize) <= NameMaxWidth) nameDraft = longer;
            c = Input.GetCharPressed();
        }

        bool backspace = Input.IsKeyPressed(KeyboardKey.Backspace) || Input.IsKeyPressedRepeat(KeyboardKey.Backspace);
        if (backspace && nameDraft.Length > 0) nameDraft = nameDraft[..^1];

        bool enter = Input.IsKeyPressed(KeyboardKey.Enter) || Input.IsKeyPressed(KeyboardKey.KpEnter);
        bool clickedAway = Input.IsMouseButtonPressed(MouseButton.Left)
                           && !Raylib.CheckCollisionPointRec(UiSpace.Mouse, nameRect);

        if (enter || clickedAway)
        {
            bird.Rename(nameDraft);
            IsEditingName = false;
        }
        else if (Input.IsKeyPressed(KeyboardKey.Escape))
        {
            IsEditingName = false;
        }
    }

    public void Update(GameEngine engine, bool mouseBlockedByImGui)
    {
        Layout(engine);
        HandleCardClicks(engine, mouseBlockedByImGui);
        UpdatePips(engine.SelectedBird);
    }

    // Slides the slider pips toward the bird's spots. A newly selected bird's pips start in the middle and slide out.
    private void UpdatePips(Bird? bird)
    {
        if (bird == null)
        {
            pipBird = null;
            return;
        }
        if (bird != pipBird)
        {
            pipBird = bird;
            for (int i = 0; i < pipSpots.Length; i++) pipSpots[i] = AverageSpot(Traits.Scales[i]);
        }

        float ease = MathF.Min(1f, Input.GetFrameTime() * PipSlide);
        for (int i = 0; i < pipSpots.Length; i++)
        {
            pipSpots[i] += (SpotOf(bird, Traits.Scales[i]) - pipSpots[i]) * ease;
        }
    }

    // The scales that get a row: all of them while Alt is held, otherwise only those where the bird holds a trait.
    private List<TraitScale> ShownScales(Bird bird)
    {
        if (showAllTraits) return Traits.Scales.ToList();
        return Traits.Scales.Where(scale => TraitOn(bird, scale) != null).ToList();
    }

    // The bird card grows and shrinks with its rows (at least one, for the "nothing stands out" line).
    // Its last few records add a line each under "Fond of".
    private int BirdCardHeight(Bird? bird)
    {
        int rows = bird == null ? 1 : Math.Max(1, ShownScales(bird).Count);
        int records = bird == null ? 0 : Math.Min(RecordsShown, bird.Records.Count);
        return CardBaseHeight + rows * SliderRowHeight + (records > 0 ? RecordGap + records * RecordLineHeight : 0);
    }

    // The trait a bird holds on a scale, or null when it's average there.
    private static Trait? TraitOn(Bird bird, TraitScale scale)
    {
        foreach (Trait trait in bird.Personality)
        {
            if (Traits.Get(trait).Scale == scale) return trait;
        }
        return null;
    }

    // Where a bird sits along a scale's track, 0 (left end) to 1 (right end).
    private static float SpotOf(Bird bird, TraitScale scale) => StopSpot(scale, TraitOn(bird, scale));

    private static float AverageSpot(TraitScale scale) => StopSpot(scale, null);

    private static float StopSpot(TraitScale scale, Trait? trait)
    {
        IReadOnlyList<Trait?> stops = Traits.Stops(scale);
        int index = Math.Max(0, stops.ToList().IndexOf(trait));
        return stops.Count > 1 ? index / (float)(stops.Count - 1) : 0.5f;
    }

    // True when the mouse is over the selected bird card. The side columns are covered by SidePanels.IsMouseOver.
    public bool IsMouseOver(GameEngine engine)
    {
        Layout(engine);
        return cardVisible && Raylib.CheckCollisionPointRec(UiSpace.Mouse, cardRect);
    }

    // The stats rectangle comes from the side column, which lays itself out first each frame.
    // The card sits in the top-left corner of the middle area, just right of the left column.
    private void Layout(GameEngine engine)
    {
        statsRect = engine.Sides.StatsSlot;

        feeder = engine.SelectedFeeder;
        cardVisible = engine.SelectedBird != null || feeder != null;
        showAllTraits = Input.IsKeyDown(KeyboardKey.LeftAlt);
        Rectangle left = engine.Sides.LeftColumn;
        int height = feeder != null ? FeederCardHeight(feeder) : BirdCardHeight(engine.SelectedBird);
        cardRect = new Rectangle(left.X + left.Width + Margin, Margin, CardWidth, height);

        float x = cardRect.X + Pad;
        float innerWidth = CardWidth - Pad * 2;
        nameRect = new Rectangle(x - 4, cardRect.Y + Pad + HeaderSize + 3, innerWidth + 8, NameSize + 6);

        float buttonWidth = (innerWidth - CardButtonGap) / 2f;
        float buttonTop = cardRect.Y + cardRect.Height - Pad - CardButtonHeight;
        followButton = new Rectangle(x, buttonTop, buttonWidth, CardButtonHeight);
        centerButton = new Rectangle(x + buttonWidth + CardButtonGap, buttonTop, buttonWidth, CardButtonHeight);
    }

    private void HandleCardClicks(GameEngine engine, bool mouseBlockedByImGui)
    {
        if (feeder != null)
        {
            HandleFeederCardClicks(engine, feeder, mouseBlockedByImGui);
            return;
        }

        Bird? bird = engine.SelectedBird;
        if (bird == null || mouseBlockedByImGui || !Input.IsMouseButtonPressed(MouseButton.Left)) return;

        Vector2 mouse = UiSpace.Mouse;
        if (Raylib.CheckCollisionPointRec(mouse, followButton))
        {
            engine.FollowedBird = engine.FollowedBird == bird ? null : bird;
        }
        else if (Raylib.CheckCollisionPointRec(mouse, centerButton))
        {
            engine.JumpToBird(bird);
        }
        else if (Raylib.CheckCollisionPointRec(mouse, nameRect) && !IsEditingName)
        {
            IsEditingName = true;
            editingBird = bird;
            nameDraft = bird.Name;
        }
    }

    // The feeder card's buttons share the bird card's spots: Move on the left, Center on the right.
    private void HandleFeederCardClicks(GameEngine engine, Feeder selected, bool mouseBlockedByImGui)
    {
        if (mouseBlockedByImGui || !Input.IsMouseButtonPressed(MouseButton.Left)) return;

        Vector2 mouse = UiSpace.Mouse;
        if (Raylib.CheckCollisionPointRec(mouse, followButton)) engine.MoveSelectedFeeder();
        else if (Raylib.CheckCollisionPointRec(mouse, centerButton)) engine.JumpToSpot(selected.Position);
    }

    // Header, name, label, fill bar, one line per seed (at least one, for "Empty"), the birds eating there, buttons.
    private static int FeederCardHeight(Feeder selected)
    {
        int seedLines = Math.Max(1, SeedsIn(selected).Count);
        return Pad + HeaderSize + 6 + 24 + 22 + NeedHeight + 8 + seedLines * SeedLineHeight + 24 + CardButtonHeight + Pad;
    }

    // The seed in a feeder that's worth listing, most first.
    private static List<(SeedType Seed, float Amount)> SeedsIn(Feeder selected)
    {
        if (selected.Seed == null) return new();
        return selected.Seed.Contents.Where(pair => pair.Value > 0.01f)
                                     .OrderByDescending(pair => pair.Value)
                                     .Select(pair => (pair.Key, pair.Value)).ToList();
    }

    // ---------------- DRAW (no simulation changes) ----------------

    public void Draw(GameEngine engine, Color accent)
    {
        Layout(engine);
        DrawStats(engine, accent);
        if (feeder != null) DrawFeederCard(engine, feeder, accent);
        else if (cardVisible) DrawSelectedCard(engine, engine.SelectedBird!, accent);
    }

    private void DrawFeederCard(GameEngine engine, Feeder selected, Color accent)
    {
        UiDraw.Panel(cardRect, accent, Palette.CardFill);
        int x = (int)cardRect.X + Pad;
        int y = (int)cardRect.Y + Pad;
        int innerWidth = CardWidth - Pad * 2;
        FeederInfo info = selected.Info;

        UiText.Draw("FEEDER", x, y, HeaderSize, accent);
        y += HeaderSize + 6;
        UiText.Draw(info.Name, x, y, NameSize, Palette.BrassLight);
        engine.TipArea(new Rectangle(x, y, UiText.Measure(info.Name, NameSize), NameSize), Glossary.FeederKey(info.Style));
        y += 24;
        UiText.Draw(info.Label, x, y, HeaderSize, Palette.DimText);
        y += 22;

        // How full it is: the words on the card, a thin bar under them (like a bird's needs)
        float full = Math.Clamp(selected.Held / info.Capacity, 0f, 1f);
        UiText.Draw($"Holds {selected.Held:0.0} of {info.Capacity:0}", x, y, HeaderSize, Palette.Text);
        int barY = y + NeedHeight - NeedBarHeight;
        Raylib.DrawRectangle(x, barY, innerWidth, NeedBarHeight, Palette.PanelDark);
        Raylib.DrawRectangle(x, barY, (int)(innerWidth * full), NeedBarHeight, accent);
        engine.TipArea(new Rectangle(x, y, innerWidth, NeedHeight), Glossary.FeederKey(info.Style));
        y += NeedHeight + 8;

        // What's inside, with a swatch of each seed's color
        List<(SeedType Seed, float Amount)> inside = SeedsIn(selected);
        if (inside.Count == 0)
        {
            UiText.Draw("Empty", x, y, 18, Palette.DimText);
            y += SeedLineHeight;
        }
        foreach ((SeedType seed, float amount) in inside)
        {
            SeedInfo seedInfo = Seeds.Get(seed);
            Raylib.DrawRectangle(x, y + 4, 4, 12, seedInfo.Color);
            UiText.Draw(seedInfo.Name, x + 10, y, 18, Palette.Text);
            engine.TipArea(new Rectangle(x, y, innerWidth, 18), Glossary.SeedKey(seed));
            string value = amount.ToString("0.0");
            UiText.Draw(value, x + innerWidth - UiText.Measure(value, 18), y, 18, Palette.DimText);
            y += SeedLineHeight;
        }

        int eating = World.Instance.GetAllEntities<Bird>().Count(b => b.State == BirdState.Eating && b.TargetFood != null && b.TargetFood == selected.Seed);
        UiText.Draw(eating == 1 ? "1 bird eating here" : $"{eating} birds eating here", x, y + 2, HeaderSize, Palette.DimText);

        UiDraw.Button(followButton, "Move", accent);
        UiDraw.Button(centerButton, "Center", accent);
    }

    private void DrawStats(GameEngine engine, Color accent)
    {
        UiDraw.Panel(statsRect, accent);
        int x = (int)statsRect.X + Pad;
        int y = (int)statsRect.Y + Pad;

        UiText.Draw("BIRB CUBE", x, y, HeaderSize, accent);
        string help = "Tab: tools  RMB: pour";
        UiText.Draw(help, (int)(statsRect.X + statsRect.Width) - Pad - UiText.Measure(help, HeaderSize), y, HeaderSize, Palette.DimText);
        y += HeaderSize + 8;

        int birdCount = World.Instance.GetAllEntities<Bird>().Count;
        int foodCount = World.Instance.GetAllEntities<Food>().Count;
        DrawRow("Birds", birdCount.ToString(), x, y);
        engine.TipArea(new Rectangle(x, y, 70 + UiText.Measure(birdCount.ToString(), 20), 20), "bird-count");
        y += 22;
        DrawRow("Food", foodCount.ToString(), x, y);
        engine.TipArea(new Rectangle(x, y, 70 + UiText.Measure(foodCount.ToString(), 20), 20), "food-count");
        y += 24;

        // The time of day: the word in the hologram color, then the day and season
        WorldClock clock = engine.Clock;
        UiText.Draw(clock.Phase.ToString(), x, y, 20, accent);
        string date = clock.DateText;
        int dateX = x + UiText.Measure(clock.Phase.ToString(), 20) + 10;
        UiText.Draw(date, dateX, y + 4, 16, Palette.DimText);
        engine.TipArea(new Rectangle(x, y, dateX - x, 20), "daynight");
        engine.TipArea(new Rectangle(dateX, y + 4, UiText.Measure(date, 16), 16), "seasons");
        y += 24;

        // The weather under it: a little sky glyph, the word, the rain level, and rain falling beside them
        DrawWeather(engine.Weather, clock, x, y, (int)statsRect.Width - Pad * 2, accent);
        engine.TipArea(new Rectangle(x, y, (int)statsRect.Width - Pad * 2, WeatherRowHeight), "weather");
        y += WeatherRowHeight;

        DrawFeatherGrid(engine, x, y);

        Vector2 center = new Vector2(statsRect.X + statsRect.Width - Pad - DialRadius, statsRect.Y + Pad + HeaderSize + 8 + DialRadius + 4);
        DrawDial(clock, center, accent);
        engine.TipArea(new Rectangle(center.X - DialRadius, center.Y - DialRadius, DialRadius * 2, DialRadius * 2), "daynight");
    }

    // The weather row: a glyph (sun or moon, dimmed and covered by cloud), the weather word, three drops lit by how hard
    // it rains, and a strip on the right where streaks fall (more of them, and faster, the harder it rains).
    private void DrawWeather(Weather weather, WorldClock clock, int x, int y, int width, Color accent)
    {
        float time = (float)Input.GetTime();
        float rain = weather.Rain;
        bool wet = rain > 0.05f;

        DrawSkyGlyph(new Vector2(x + WeatherGlyphSize * 0.5f, y + WeatherRowHeight * 0.5f - 3f), clock.SunElevation > 0f,
                     weather.Cloud, weather.Cover, time);

        int wordX = x + WeatherGlyphSize + 8;
        string word = weather.Word;
        UiText.Draw(word, wordX, y + 4, 16, wet ? Palette.Text : Palette.DimText);

        // Three drops: one lit for light rain, two for showers, three for a downpour
        float dropX = wordX + UiText.Measure(word, 16) + 10f;
        int lit = !wet ? 0 : rain > DropsThreeAt ? 3 : rain > DropsTwoAt ? 2 : 1;
        if (wet)
            for (int i = 0; i < 3; i++) DrawDrop(new Vector2(dropX + i * 9f, y + 12f), i < lit ? accent : Palette.PanelDark);

        if (wet) DrawFallingStreaks(weather, x + width - StreakStripWidth, y + 2, StreakStripWidth, WeatherRowHeight - 6);
    }

    // The sun (rays slowly turning) or a crescent moon, dimmed as the cloud thickens, with a cloud lump in front that grows
    // with the sky's cover and grays with the cloud.
    private static void DrawSkyGlyph(Vector2 center, bool day, float cloud, float cover, float time)
    {
        Vector2 orb = center + new Vector2(-4f, -3f);
        float orbFade = 1f - 0.8f * cloud;
        if (day)
        {
            Color sun = Raylib.Fade(new Color(240, 200, 110, 255), orbFade);
            Raylib.DrawCircleV(orb, 5f, sun);
            for (int i = 0; i < 8; i++)
            {
                float angle = time * 0.4f + i * MathF.Tau / 8f;
                Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Raylib.DrawLineEx(orb + dir * 7f, orb + dir * 10f, 1.5f, sun);
            }
        }
        else
        {
            Raylib.DrawCircleV(orb, 6f, Raylib.Fade(new Color(200, 214, 230, 255), orbFade));
            Raylib.DrawCircleV(orb + new Vector2(3.5f, -2.5f), 5.5f, new Color(14, 20, 28, 255));    // bites out the crescent
        }

        if (cover < 0.05f) return;
        float s = 0.55f + 0.45f * cover;
        Color body = Raylib.Fade(Color.Lerp(new Color(196, 210, 220, 255), new Color(106, 120, 134, 255), cloud), MathF.Min(1f, cover * 2f));
        Vector2 c = center + new Vector2(3f + MathF.Sin(time * 0.7f), 4f);    // drifts a little
        Raylib.DrawCircleV(c + new Vector2(-5f, 1f) * s, 4.5f * s, body);
        Raylib.DrawCircleV(c + new Vector2(0f, -1.5f) * s, 6f * s, body);
        Raylib.DrawCircleV(c + new Vector2(5.5f, 1f) * s, 4.5f * s, body);
        Raylib.DrawRectangleRec(new Rectangle(c.X - 5.5f * s, c.Y + 1f * s, 11f * s, 4.5f * s), body);
    }

    // One small raindrop: a round bottom with a point on top.
    private static void DrawDrop(Vector2 center, Color color)
    {
        Raylib.DrawCircleV(center + new Vector2(0f, 2f), 2.6f, color);
        Raylib.DrawTriangle(center + new Vector2(0f, -4f), center + new Vector2(-2.4f, 1.5f), center + new Vector2(2.4f, 1.5f), color);
    }

    // Streaks falling inside a strip. Where each one is comes from the weather's rain clock and its number (the same idea as
    // WorldDrawer.AddRain), so nothing is stored and they stand still while the game is paused.
    private static void DrawFallingStreaks(Weather weather, float left, float top, float width, float height)
    {
        int count = (int)MathF.Ceiling(StreakMax * weather.Rain);
        float bottom = top + height;
        float clock = weather.RainClock;
        Color streak = new Color(158, 184, 209, 255);

        for (int i = 0; i < count; i++)
        {
            // Speed follows the spell's strength, not the rain right now: it must not change as the rain eases, or the
            // clock-based position would run backwards
            float speed = (StreakSpeed + StreakSpeedGain * weather.Strength) * (0.85f + 0.3f * Rng.Fixed(i, 0, 0, 91));
            float fallTime = height / speed;
            float round = clock / (fallTime + StreakSplat) + Rng.Fixed(i, 0, 0, 92);
            int k = (int)MathF.Floor(round);
            float since = (round - k) * (fallTime + StreakSplat);
            float x = left + 3f + Rng.Fixed(i, k, 1, 93) * (width - 6f);

            if (since < fallTime)
            {
                float head = top + since * speed;
                Raylib.DrawLineEx(new Vector2(x, MathF.Max(top, head - StreakLength)), new Vector2(x, head), 1.5f, Raylib.Fade(streak, 0.85f));
            }
            else
            {
                float grow = (since - fallTime) / StreakSplat;
                Raylib.DrawLineEx(new Vector2(x - 1f - 2f * grow, bottom), new Vector2(x + 1f + 2f * grow, bottom), 1f, Raylib.Fade(streak, 0.6f * (1f - grow)));
            }
        }
    }

    // The 24-hour dial: night all round, the glow and the daylight as arcs, an hour hand, and the time in the middle.
    private static void DrawDial(WorldClock clock, Vector2 center, Color accent)
    {
        Raylib.DrawCircleV(center, DialRadius, DialNight);
        DrawDialArc(center, clock.FirstGlow, clock.LastGlow, DialGlow);
        DrawDialArc(center, clock.Sunrise, clock.Sunset, DialDay);
        Raylib.DrawCircleV(center, DialRadius - 7f, Palette.PanelFill);
        Raylib.DrawCircleLines((int)center.X, (int)center.Y, DialRadius, Palette.Brass);

        // A notch every 6 hours
        for (int h = 0; h < 24; h += 6)
        {
            Vector2 dir = DialDirection(h);
            Raylib.DrawLineEx(center + dir * (DialRadius - 4f), center + dir * DialRadius, 2f, Palette.BrassLight);
        }

        Vector2 hand = DialDirection(clock.Hour);
        Raylib.DrawLineEx(center + hand * 4f, center + hand * (DialRadius - 2f), 2f, accent);
        Raylib.DrawCircleV(center + hand * (DialRadius - 3.5f), 3f, accent);

        string time = clock.TimeText;
        UiText.Draw(time, (int)(center.X - UiText.Measure(time, DialTimeSize) / 2f), (int)center.Y - DialTimeSize / 2, DialTimeSize, Palette.Text);
    }

    // An arc of the dial's ring from one hour to another, going clockwise.
    private static void DrawDialArc(Vector2 center, float fromHour, float toHour, Color color)
    {
        float start = DialAngle(fromHour);
        float end = DialAngle(toHour);
        if (end < start) end += 360f;
        Raylib.DrawRing(center, DialRadius - 7f, DialRadius, start, end, 32, color);
    }

    // Raylib's angles: 0 points right and they grow clockwise on screen. Midnight is at the bottom (90), noon at the top.
    private static float DialAngle(float hour) => 90f + hour / 24f * 360f;

    private static Vector2 DialDirection(float hour)
    {
        float radians = DialAngle(hour) * MathF.PI / 180f;
        return new Vector2(MathF.Cos(radians), MathF.Sin(radians));
    }

    // The feathers you hold: a dot in each collected tier's color with its count, four to a row. A tier shows once its
    // first feather has been collected (so rare ones stay hidden until met). Hover a cell for its tier's tip.
    private void DrawFeatherGrid(GameEngine engine, int x, int y)
    {
        List<FeatherTier> collected = engine.Feathers.Collected();
        if (collected.Count == 0) return;

        int shown = Math.Min(collected.Count, SidePanels.FeatherMaxShown);
        for (int i = 0; i < shown; i++)
        {
            FeatherTier tier = collected[i];
            int cellX = x + (i % SidePanels.FeatherColumns) * SidePanels.FeatherCellWidth;
            int cellY = y + (i / SidePanels.FeatherColumns) * SidePanels.FeatherRowHeight;

            Raylib.DrawCircle(cellX + 4, cellY + 9, 4f, tier.Color);
            UiText.Draw(engine.Feathers.CountOf(tier).ToString(), cellX + 14, cellY, 16, Palette.Text);

            Rectangle cell = new Rectangle(cellX, cellY, SidePanels.FeatherCellWidth, SidePanels.FeatherRowHeight);
            engine.TipArea(cell, Glossary.TierKey(tier));
        }

        if (collected.Count > shown)
        {
            int rows = (shown + SidePanels.FeatherColumns - 1) / SidePanels.FeatherColumns;
            UiText.Draw($"+{collected.Count - shown} more", x, y + rows * SidePanels.FeatherRowHeight, 14, Palette.DimText);
        }

    }

    private void DrawRow(string label, string value, int x, int y)
    {
        UiText.Draw(label, x, y, 20, Palette.DimText);
        UiText.Draw(value, x + 70, y, 20, Palette.Text);
    }

    private void DrawSelectedCard(GameEngine engine, Bird bird, Color accent)
    {
        UiDraw.Panel(cardRect, accent, Palette.CardFill);
        int x = (int)cardRect.X + Pad;
        int y = (int)cardRect.Y + Pad;
        int innerWidth = CardWidth - Pad * 2;
        bool nameHovered = Raylib.CheckCollisionPointRec(UiSpace.Mouse, nameRect);

        UiText.Draw("SELECTED", x, y, HeaderSize, accent);
        string hint = IsEditingName ? "ENTER: SAVE   ESC: CANCEL" : nameHovered ? "CLICK TO RENAME" : "";
        UiText.Draw(hint, x + innerWidth - UiText.Measure(hint, HeaderSize), y, HeaderSize, Palette.DimText);
        y += HeaderSize + 6;

        DrawNameField(bird, x, y, nameHovered, accent);
        y += 24;
        // Parts of the card besides the trait rows open a tip beside themselves (GameEngine.TipArea), so the tip covers
        // their neighbors and the mouse can move straight into it without passing over them

        (string doing, string doingKey) = DoingWords(bird);
        UiText.Draw(doing, x, y, 20, Palette.DimText);
        engine.TipArea(new Rectangle(x, y, UiText.Measure(doing, 20), 20), doingKey);
        if (bird.Visits > 1)
        {
            string visit = $"Visit {bird.Visits}";
            int visitWidth = UiText.Measure(visit, 20);
            UiText.Draw(visit, x + innerWidth - visitWidth, y, 20, Palette.DimText);
            engine.TipArea(new Rectangle(x + innerWidth - visitWidth, y, visitWidth, 20), "visits");
        }
        y += 28;

        // Its three needs side by side: food, water, rest
        int barWidth = (innerWidth - 2 * NeedGap) / 3;
        DrawNeedBar("Food", bird.Hunger, bird.IsHungry(), x, y, barWidth, accent);
        DrawNeedBar("Water", bird.Thirst, bird.IsThirsty(), x + barWidth + NeedGap, y, barWidth, accent);
        DrawNeedBar("Rest", bird.Rest, bird.IsTired(), x + 2 * (barWidth + NeedGap), y, barWidth, accent);
        engine.TipArea(new Rectangle(x, y, barWidth, NeedHeight), "food");
        engine.TipArea(new Rectangle(x + barWidth + NeedGap, y, barWidth, NeedHeight), "water");
        engine.TipArea(new Rectangle(x + 2 * (barWidth + NeedGap), y, barWidth, NeedHeight), "rest");
        y += NeedHeight + 8;

        // Age in the small font: a detail, so it sits below the name, activity and needs
        string age = $"Age {bird.FormatAge()}";
        UiText.Draw(age, x, y, AgeSize, Palette.DimText);
        engine.TipArea(new Rectangle(x, y, UiText.Measure(age, AgeSize), AgeSize), "age");
        y += AgeSize + 6;

        List<TraitScale> shown = ShownScales(bird);
        (TraitScale Scale, Trait? Trait, Rectangle Row)? hoveredRow = DrawTraitSliders(bird, shown, x, y, innerWidth, !engine.Tips.Covers(UiSpace.Mouse));
        y += Math.Max(1, shown.Count) * SliderRowHeight + 4;

        SeedInfo favorite = Seeds.Get(bird.FavoriteSeed);
        Raylib.DrawRectangle(x, y + 3, 4, 12, favorite.Color);
        string fondOf = $"Fond of {favorite.Name}";
        UiText.Draw(fondOf, x + 10, y, TraitSize, Palette.DimText);
        engine.TipArea(new Rectangle(x, y, 10 + UiText.Measure(fondOf, TraitSize), TraitSize), Glossary.SeedKey(bird.FavoriteSeed));
        string altHint = showAllTraits ? "ALL TRAITS" : "HOLD ALT: ALL TRAITS";
        UiText.Draw(altHint, x + innerWidth - UiText.Measure(altHint, HeaderSize), y + 3, HeaderSize, Palette.DimText);
        DrawRecords(bird, x, y + TraitSize + RecordGap, innerWidth);

        bool following = engine.FollowedBird == bird;
        UiDraw.Button(followButton, following ? "Following" : "Follow", accent, lit: following);
        UiDraw.Button(centerButton, "Center", accent);

        // The hovered row's tip (Glossary): the trait, or on an average row the scale; it opens to the card's right
        if (hoveredRow is { } hovered)
        {
            string key = hovered.Trait is Trait held ? Glossary.TraitKey(held) : Glossary.ScaleKey(hovered.Scale);
            engine.Tips.Source(key, new Rectangle(cardRect.X, hovered.Row.Y, cardRect.Width, hovered.Row.Height));
        }
    }

    // The card's line for what the bird is doing, and the tip that explains it.
    private static (string Words, string Key) DoingWords(Bird bird)
    {
        if (bird.Frozen) return ("Frozen still", "frozen");
        if (bird.Roosting) return ("Roosting", "roost");
        if (bird.Napping) return ("Napping", "rest");
        if (bird.Mover.WaterActivity is string water) return (water, "water");
        string key = bird.State switch
        {
            BirdState.Arriving => "arrivals",
            BirdState.Leaving => "leaving",
            BirdState.SeekingFood or BirdState.Eating => "food",
            _ => "home",
        };
        return (bird.State.ToString(), key);
    }

    // The bird's last few records, newest first, each cut short with "..." if it doesn't fit.
    private static void DrawRecords(Bird bird, int x, int y, int innerWidth)
    {
        int shown = 0;
        for (int i = bird.Records.Count - 1; i >= 0 && shown < RecordsShown; i--, shown++)
        {
            string line = bird.Records[i];
            if (UiText.Measure(line, RecordSize) > innerWidth)
            {
                while (line.Length > 1 && UiText.Measure(line + "...", RecordSize) > innerWidth) line = line[..^1];
                line += "...";
            }
            UiText.Draw(line, x, y + shown * RecordLineHeight, RecordSize, Palette.DimText);
        }
    }

    // One need: its label and percent on the card itself, a thin bar under it. Hologram color normally; label and bar
    // turn orange once the bird goes to see to it. No text sits on the bar, so it reads at any fill.
    private static void DrawNeedBar(string label, float level, bool low, int x, int y, int width, Color accent)
    {
        UiText.Draw($"{label} {level * 100:0}%", x, y, HeaderSize, low ? NeedLow : Palette.Text);
        int barY = y + NeedHeight - NeedBarHeight;
        Raylib.DrawRectangle(x, barY, width, NeedBarHeight, Palette.PanelDark);
        Raylib.DrawRectangle(x, barY, (int)(width * level), NeedBarHeight, low ? NeedLow : accent);
    }

    // One row per scale: its name, a brass track with a tick per stop (a small ring marks average),
    // the bird's glowing pip, and its trait's word (or "average"). Draws a row for each scale in `shown`.
    // Returns the scale, trait and rectangle of the row under the mouse (trait is null on an average row), if any;
    // mouseFree is false while a tip covers the mouse, so rows under it do not light up.
    private (TraitScale Scale, Trait? Trait, Rectangle Row)? DrawTraitSliders(Bird bird, List<TraitScale> shown, int x, int y, int innerWidth, bool mouseFree)
    {
        int nameColumn = Traits.Scales.Max(scale => UiText.Measure(scale.ToString().ToUpper(), HeaderSize));
        int wordColumn = Traits.All.Max(trait => UiText.Measure(Traits.Get(trait).Name, SliderWordSize));
        float trackLeft = x + nameColumn + SliderGap + PipGlow / 2f;
        float trackRight = x + innerWidth - wordColumn - SliderGap - PipGlow / 2f;
        Vector2 mouse = UiSpace.Mouse;
        float time = (float)Input.GetTime();
        (TraitScale Scale, Trait? Trait, Rectangle Row)? hovered = null;

        TraitRowsDrawn.Clear();
        if (shown.Count == 0) UiText.Draw("Nothing stands out", x, y + 3, SliderWordSize, Palette.FaintText);

        for (int r = 0; r < shown.Count; r++)
        {
            TraitScale scale = shown[r];
            int i = Array.IndexOf(Traits.Scales, scale);
            Trait? trait = TraitOn(bird, scale);
            int rowY = y + r * SliderRowHeight;
            float midY = rowY + SliderRowHeight / 2f - 1f;

            Rectangle row = new Rectangle(x - 3, rowY, innerWidth + 6, SliderRowHeight);
            TraitRowsDrawn.Add(row);
            bool over = mouseFree && Raylib.CheckCollisionPointRec(mouse, row);
            if (over)
            {
                hovered = (scale, trait, row);
                Raylib.DrawRectangleRec(row, Palette.PanelDark);
            }

            UiText.Draw(scale.ToString().ToUpper(), x, (int)midY - HeaderSize / 2, HeaderSize, Palette.DimText);
            DrawTrack(scale, trackLeft, trackRight, midY);

            float pipX = trackLeft + (trackRight - trackLeft) * pipSpots[i];
            if (trait != null) DrawPip(new Vector2(pipX, midY), bird.Species.Color, time * PipPulseSpeed + i * 1.7f);
            else Raylib.DrawCircleLines((int)pipX, (int)midY, PipRadius, Palette.DimText);

            string word = trait is Trait held ? Traits.Get(held).Name : "average";
            Color wordColor = trait == null ? Palette.FaintText : over ? Palette.Text : Palette.BrassLight;
            UiText.Draw(word, x + innerWidth - wordColumn, (int)midY - SliderWordSize / 2, SliderWordSize, wordColor);
        }
        return hovered;
    }

    // The brass line with a notch at each stop. The average stop is a small open ring instead of a notch.
    private static void DrawTrack(TraitScale scale, float left, float right, float midY)
    {
        Raylib.DrawLineEx(new Vector2(left, midY), new Vector2(right, midY), 2f, Palette.Brass);

        IReadOnlyList<Trait?> stops = Traits.Stops(scale);
        for (int s = 0; s < stops.Count; s++)
        {
            float stopX = left + (right - left) * (stops.Count > 1 ? s / (float)(stops.Count - 1) : 0.5f);
            if (stops[s] == null)
            {
                Raylib.DrawCircleV(new Vector2(stopX, midY), 3f, Palette.PanelFill);
                Raylib.DrawCircleLines((int)stopX, (int)midY, 3f, Palette.Brass);
            }
            else
            {
                Raylib.DrawRectangle((int)stopX - 1, (int)midY - 4, 2, 8, Raylib.Fade(Palette.BrassLight, 0.7f));
            }
        }
    }

    // A softly breathing glow in the bird's color, a solid core, and a small bright glint.
    private static void DrawPip(Vector2 at, Color color, float phase)
    {
        float breathe = 0.5f + 0.5f * MathF.Sin(phase);
        Raylib.DrawCircleV(at, PipGlow + breathe * 1.5f, Raylib.Fade(color, 0.10f + 0.08f * breathe));
        Raylib.DrawCircleV(at, PipRadius + 2f, Raylib.Fade(color, 0.35f));
        Raylib.DrawCircleV(at, PipRadius, color);
        Raylib.DrawCircleV(at + new Vector2(-1.2f, -1.2f), 1.3f, Palette.Lighten(color, 0.6f));
    }

    // The name, or while renaming, a text box with a blinking cursor.
    private void DrawNameField(Bird bird, int x, int y, bool hovered, Color accent)
    {
        Color nameColor = bird.Species.Color;

        if (!IsEditingName)
        {
            if (hovered) Raylib.DrawRectangleLinesEx(nameRect, 1f, Raylib.Fade(accent, 0.4f));
            UiText.Draw(bird.Name, x, y, NameSize, nameColor);
            return;
        }

        Raylib.DrawRectangleRec(nameRect, Palette.PanelDark);
        Raylib.DrawRectangleLinesEx(nameRect, 1f, accent);
        UiText.Draw(nameDraft, x, y, NameSize, nameColor);

        bool cursorOn = (int)(Input.GetTime() * 2.0) % 2 == 0;
        if (cursorOn)
        {
            int cursorX = x + UiText.Measure(nameDraft, NameSize) + 2;
            Raylib.DrawRectangle(cursorX, y, 2, NameSize, Palette.Text);
        }
    }
}
