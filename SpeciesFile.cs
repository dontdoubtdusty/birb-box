using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

// A species that is not written into the game: everything about the kind of bird except its looks and size, which come
// from BirdLook.ForFile (a Size in an older file is not read). Each species is one .json file in resources/species/, named by its key.
// Plain text, so it can be read and carefully hand-edited. Delete the file and the species is gone from the game.
public class SpeciesFile
{
    public int FormatVersion = 1;
    public string Key = "";                       // never changes once made: saves and sound files point at it
    public string Name = "";
    public Color MapColor = new Color(200, 200, 200, 255);
    public int Tier = 0;                          // its rarity: an index into FeatherTiers.All (0 common, 1 uncommon, 2 rare)
    public bool? Common;                          // old files only: false meant rare. Read once by Clean, never written
    public SeedType? Lure;                        // a rare species' lure (see Species.Lure); ignored below the rare tier
    public Dictionary<SeedType, float> Tastes = new();
    public Dictionary<FeederStyle, float> Feeders = new();
    public Dictionary<Trait, float> Leans = new();
    public string? Voice;                         // the built-in species whose calls it borrows
    public float VoicePitch = 1f;

    // Keeps hand-edited numbers in range and drops what makes no sense: zero tastes and appeals, a lure it doesn't eat.
    public void Clean()
    {
        Name = Name.Trim();
        if (Name.Length == 0) Name = Key;
        MapColor = new Color(MapColor.R, MapColor.G, MapColor.B, (byte)255);
        Tastes = Tastes.Where(pair => pair.Value > 0f).ToDictionary(pair => pair.Key, pair => Math.Min(pair.Value, 1f));
        Feeders = Feeders.Where(pair => pair.Value > 0f).ToDictionary(pair => pair.Key, pair => Math.Min(pair.Value, 1f));
        Leans = Leans.Where(pair => pair.Value != 1f).ToDictionary(pair => pair.Key, pair => Math.Clamp(pair.Value, 0f, 4f));
        if (Common == false && Tier == 0) Tier = FeatherTiers.LureTier;    // an old file that said "not common"
        Common = null;
        Tier = FeatherTiers.Clamp(Tier);
        bool lured = Tier >= FeatherTiers.LureTier;
        if (!lured || Lure is not SeedType lure || !Tastes.ContainsKey(lure)) Lure = lured ? BestSeed() : null;
        VoicePitch = Math.Clamp(VoicePitch, 0.5f, 2f);
        if (Birds.Find(Voice) is not { BuiltIn: true }) Voice = Species.Emberwing.Key;
    }

    // The seed it likes most, or null if it eats nothing.
    public SeedType? BestSeed() =>
        Tastes.Count == 0 ? null : Tastes.MaxBy(pair => pair.Value).Key;
}

// Finding and loading species files. The game never writes them.
public static class SpeciesFiles
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    // The project's resources/species while developing, the game's own resources folder otherwise.
    public static string Folder => Assets.ProjectFolder != null
        ? Path.Combine(Assets.ProjectFolder, "resources", "species")
        : Assets.PathTo("species");

    // The species files' names (their keys), in A-Z order.
    public static List<string> List()
    {
        if (!Directory.Exists(Folder)) return new List<string>();
        return Directory.GetFiles(Folder, "*.json")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order()
            .ToList();
    }

    // Returns null (and says why in the log) if the file can't be read as a species.
    // The key always comes from the file name, so renaming the file renames the key (and orphans its birds).
    public static SpeciesFile? Load(string key)
    {
        try
        {
            List<string> unknown = new();
            string text = SafeFile.ReadText(PathFor(key)) ?? throw new FileNotFoundException("there is no such file");
            SpeciesFile species = KnownNames.Read<SpeciesFile>(text, Options, unknown);
            if (unknown.Count > 0) EventLog.Add($"{key}.json has names this version doesn't know ({string.Join(", ", unknown)}), so those were left out.");
            species.Key = key;
            species.Name ??= key;
            species.Tastes ??= new();
            species.Feeders ??= new();
            species.Leans ??= new();
            return species;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or InvalidDataException)
        {
            EventLog.Add($"Couldn't open species file {key}.json: {e.Message}");
            return null;
        }
    }

    private static string PathFor(string key) => Path.Combine(Folder, key + ".json");
}
