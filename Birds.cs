using Raylib_cs;

// The built-in species, one entry each: name, looks, size, color, tier (0 common, 1 uncommon, 2 rare), then the seeds it eats,
// the feeders it uses and how its personalities lean. Their keys must never change (saves and sound files use them).
// To add a built-in bird: give it an entry here and add it to Birds.builtIn below.
public partial class Species
{
    public static readonly Species Emberwing = new(
        "Emberwing", "Emberwing", new[] { BirdSculpt.EmberwingCock, BirdSculpt.EmberwingHen },
        0.33f, new Color(227, 74, 74, 255), tier: 0,
        tastes: new() { [SeedType.Corn] = 1.0f, [SeedType.Wild] = 0.4f },
        feeders: new() { [FeederStyle.Tray] = 0.8f, [FeederStyle.Tube] = 0.8f },
        leans: new() { [Trait.StoutHearted] = 2.5f, [Trait.FaintHearted] = 0.4f, [Trait.TownCrier] = 1.5f, [Trait.EarlyRiser] = 1.5f, [Trait.RainProud] = 1.5f },
        featherName: "Ember Plume");

    public static readonly Species DuskDove = new(
        "DuskDove", "Dusk Dove", new[] { BirdSculpt.DuskDove },
        0.4f, new Color(212, 209, 199, 255), tier: 0,
        tastes: new() { [SeedType.Millet] = 1.0f, [SeedType.Wild] = 0.4f },
        feeders: new() { [FeederStyle.Tray] = 1.0f },
        leans: new() { [Trait.FaintHearted] = 2.5f, [Trait.Wary] = 1.5f, [Trait.StoutHearted] = 0.4f, [Trait.Hushed] = 1.5f, [Trait.NightOwl] = 2.5f, [Trait.EarlyRiser] = 0.5f, [Trait.RainProud] = 0.5f },
        featherName: "Dusk Down");

    public static readonly Species Gildfinch = new(
        "Gildfinch", "Gildfinch", new[] { BirdSculpt.Gildfinch },
        0.2f, new Color(240, 158, 38, 255), tier: 1,
        tastes: new() { [SeedType.Millet] = 0.3f, [SeedType.Thistle] = 1.0f, [SeedType.Wild] = 0.4f },
        feeders: new() { [FeederStyle.Tray] = 0.4f, [FeederStyle.Tube] = 1.0f },
        leans: new() { [Trait.Dainty] = 2f, [Trait.TownCrier] = 1.5f, [Trait.Wayfarer] = 1.5f, [Trait.EarlyRiser] = 1.5f },
        featherName: "Gild Quill");

    // Rare: only Blue Barley draws it until the first one has been seen (Birds.IsDiscovered).
    public static readonly Species Frostcrest = new(
        "Frostcrest", "Frostcrest", new[] { BirdSculpt.Frostcrest },
        0.33f, new Color(80, 130, 240, 255), tier: 2,
        tastes: new() { [SeedType.Corn] = 0.05f, [SeedType.BlueBarley] = 1.0f },
        feeders: new() { [FeederStyle.Tray] = 0.6f, [FeederStyle.Tube] = 0.6f },
        leans: new() { [Trait.Wayfarer] = 2f, [Trait.Hushed] = 2f, [Trait.Wary] = 1.5f, [Trait.NightOwl] = 1.5f, [Trait.RainProud] = 2f },
        lure: SeedType.BlueBarley, featherName: "Rime Feather");
}

// Every species in the game (built-in, then the files in resources/species), finding one by its key,
// and which rare species have been seen.
public static class Birds
{
    private static readonly Species[] builtIn = { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Frostcrest };

    // In this order everywhere a list of species is shown (the pedestal LEDs, the tips):
    // the built-in ones first, then the files' in A-Z order of their names.
    private static readonly List<Species> all = new(builtIn);

    public static IReadOnlyList<Species> All => all;

    // Goes up whenever the list or the seen set changes, so cached lists know to refresh.
    public static int Version { get; private set; }

    // Common species that have a look to wear (a species file with no model can't show up).
    public static List<Species> Common => all.Where(species => species.Common && species.CanAppear).ToList();

    // The species with this key (capital letters ignored), or null if there's none.
    public static Species? Find(string? key) =>
        key == null ? null : all.Find(species => SameKey(species.Key, key));

    public static bool SameKey(string? a, string? b) =>
        a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ---------------- RARE SPECIES ----------------

    // The keys of rare species seen in the view at least once (saved with the world).
    private static readonly HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

    // A common species, or a rare one with no lure, or one already seen: all its tastes count.
    // Otherwise only its lure draws it in.
    public static bool IsDiscovered(Species species) =>
        species.Common || species.Lure == null || seen.Contains(species.Key);

    public static void MarkSeen(Species species)
    {
        if (seen.Add(species.Key)) Version++;
    }

    public static List<string> SaveSeen() => seen.Order().ToList();

    public static void RestoreSeen(IEnumerable<string> keys)
    {
        seen.Clear();
        foreach (string key in keys) seen.Add(key);
        Version++;
    }

    // ---------------- SPECIES FILES ----------------

    // Reads every species file. Called once at start, before the world loads.
    public static void LoadAll()
    {
        foreach (string key in SpeciesFiles.List())
        {
            SpeciesFile? file = SpeciesFiles.Load(key);
            if (file == null) continue;
            if (builtIn.Any(species => SameKey(species.Key, key)))
            {
                EventLog.Add($"Species file {key}.json has the same name as a built-in species, so it was left out.");
                continue;
            }
            file.Clean();
            Species species = new(file);
            if (!species.CanAppear) EventLog.Add($"There's no model for the {species.Name}, so it stays out of the cube.");
            all.Add(species);
        }
        Sort();
    }

    private static void Sort()
    {
        List<Species> fromFiles = all.Where(species => !species.BuiltIn).OrderBy(species => species.Name, StringComparer.OrdinalIgnoreCase).ToList();
        all.Clear();
        all.AddRange(builtIn);
        all.AddRange(fromFiles);
        Version++;
    }
}
