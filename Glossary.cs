using Raylib_cs;
using Raykit;

// The words the game's tips can link to (Raykit NestedTips), and the tips themselves: every trait and trait scale,
// every seed, the three needs, feathers, regulars and favorite seeds. Trait, scale and seed tips are built from
// their tables (Traits, Seeds), so they never disagree with the game; the rest is written here.
// Link from any tip text with [key|words] or [key]. Keys: "trait.<Trait>", "scale.<TraitScale>", "seed.<SeedType>",
// "food", "water", "rest", "feathers", "regular", "favorite-seed".
public static class Glossary
{
    // Effect lines on a trait tip whose label explains itself through another tip (labels from Traits.EffectLines).
    private static readonly Dictionary<string, string> effectTerms = new()
    {
        ["Hunger speed"] = "food",
        ["Looks for food below"] = "food",
        ["Stops eating at"] = "food",
        ["Thirst speed"] = "water",
        ["Tiring speed"] = "rest",
        ["Feather drops"] = "feathers",
        ["Chance to return as a regular"] = "regular",
        ["Holds out for its favorite seed"] = "favorite-seed",
    };

    // The written tips.
    private static readonly Dictionary<string, TipText> written = new()
    {
        ["food"] = new TipText("Food",
            "How fed a bird is: the Food bar on its card. It drains as the bird goes about its day. Once it runs low the " +
            "bird goes looking for seed and the bar turns orange. It leans toward piles with its [favorite-seed|favorite seed]."),
        ["water"] = new TipText("Water",
            "How long since a bird last drank: the Water bar on its card. Once it runs low the bird goes down to the " +
            "pool, or a rain puddle nearby, to sip or bathe, and the bar turns orange."),
        ["rest"] = new TipText("Rest",
            "How rested a bird is: the Rest bar on its card. Once it runs low the bird stops for a nap and the bar turns " +
            "orange. Most birds roost at night; a [trait.NightOwl] keeps the other hours."),
        ["feathers"] = new TipText("Feathers",
            "Birds sometimes leave a feather when they finish a meal; regulars and birds you have named leave them more often. Pick them up to " +
            "spend at the store. Rarer birds leave rarer feathers."),
        ["regular"] = new TipText("Regulars",
            "A bird that leaves may come back another day as a regular: the same bird, with its name, traits and the " +
            "feeding spots it learned. An [trait.OathKeeper] comes back more often than most; a [trait.Wayfarer] less."),
        ["favorite-seed"] = new TipText("Favorite seed",
            "Every bird has one favorite seed, shown on its card as Fond of. It counts piles with that seed as nearer " +
            "when it looks for food, and its first bite of your seed brings up a pink heart if it is the favorite. " +
            "A [trait.Particular] bird holds out for it.",
            Seeds.Bags.Select(seed => new TipRow($"[{SeedKey(seed)}]", "")).ToList()),
    };

    public static string TraitKey(Trait trait) => $"trait.{trait}";
    public static string ScaleKey(TraitScale scale) => $"scale.{scale}";
    public static string SeedKey(SeedType seed) => $"seed.{seed}";

    // The tip for a key, or null when there is none.
    public static TipText? Lookup(string key)
    {
        if (written.TryGetValue(key, out TipText? text)) return text;
        if (key.StartsWith("trait.") && Enum.TryParse(key[6..], out Trait trait)) return TraitTip(trait);
        if (key.StartsWith("scale.") && Enum.TryParse(key[6..], out TraitScale scale)) return ScaleTip(scale);
        if (key.StartsWith("seed.") && Enum.TryParse(key[5..], out SeedType seed)) return SeedTip(seed);
        return null;
    }

    // A trait: its line, the scale it sits on, then what it changes (labels linked where a tip explains them).
    private static TipText TraitTip(Trait trait)
    {
        TraitInfo info = Traits.Get(trait);
        List<TipRow> rows = Traits.EffectLines(trait)
            .Select(line => new TipRow(effectTerms.TryGetValue(line.Label, out string? term) ? $"[{term}|{line.Label}]" : line.Label, line.Value))
            .ToList();
        return new TipText(info.Name, $"{info.Flavor}\nOn the [{ScaleKey(info.Scale)}|{info.Scale}] scale.", rows);
    }

    // A scale: what an average bird is like on it, then each trait it can hold there.
    private static TipText ScaleTip(TraitScale scale)
    {
        List<TipRow> rows = Traits.Stops(scale)
            .Where(stop => stop != null)
            .Select(stop => new TipRow($"[{TraitKey(stop!.Value)}]", ""))
            .ToList();
        return new TipText(scale.ToString(),
            $"Average: {Traits.AverageNote(scale)}\nA bird holds at most one trait on each scale; most are average on most.", rows);
    }

    // A seed: its bag label.
    private static TipText SeedTip(SeedType seed)
    {
        SeedInfo info = Seeds.Get(seed);
        return new TipText(info.Name, info.Label);
    }

    // The game's tip stack, drawn in its panel look. accent gives the hologram color for panel edges; links and the
    // lock bar take it each frame from SetAccent.
    public static NestedTips MakeTips(Func<Color> accent, int width)
    {
        TipStyle style = new TipStyle
        {
            Measure = UiText.Measure,
            Text = UiText.Draw,
            Panel = (rect, locked) => UiDraw.Panel(rect, locked ? accent() : Raylib.Fade(accent(), 0.6f)),
            Width = width,
            Size = 14,
            LineHeight = 17,
            TitleColor = Palette.BrassLight,
            TextColor = Palette.Text,
            LabelColor = Palette.DimText,
            ValueColor = Palette.BrassLight,
            LinkHoverColor = Palette.Text,
        };
        return new NestedTips(style, Lookup);
    }

    // Links and the lock bar in the hologram's current color (it changes with the power and the room).
    public static void SetAccent(NestedTips tips, Color accent)
    {
        tips.Style.LinkColor = accent;
        tips.Style.BarColor = accent;
    }
}
