using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

// A recipe: a whole species written as a short text file in resources/recipes/, named by its key (Rimewing.json).
// It picks one part-kit option per slot plus markings and colors (the looks, built by PartKit), optional variants
// (a hen, a winter coat: extra looks that change only what they name), and the species' details, as in a species file.
// Recipes.cs turns each one into a species with its looks when the game starts (and on Reload in the Designer).
//
// Draft recipes only show in the Designer's gallery; set "Draft": false to bring the species into the game.
// Colors are written "#RRGGBB". Comments (// ...) are allowed. Anything left out takes its default (below).
// A species file with the same key (made by editing the species in the Designer) wins over the recipe's details;
// the recipe still gives the looks.
public class BirbRecipe
{
    public int FormatVersion = 1;
    [JsonIgnore] public string Key = "";          // the file name; never written
    public string Name = "";
    public bool Draft = true;                     // true: gallery only
    public float Size = 0.3f;                     // birb units to world units (the Emberwing's is 0.33)
    public RecipeLooks Looks = new();
    public List<RecipeVariant> Variants = new();

    // THE SPECIES (see SpeciesFile.cs for what each one does)
    public int Tier = 0;                          // 0 common, 1 uncommon, 2 rare (rare needs a lure seed)
    public SeedType? Lure;
    public Dictionary<SeedType, float> Tastes = new();
    public Dictionary<FeederStyle, float> Feeders = new();
    public Dictionary<Trait, float> Leans = new();
    public string? Voice;                         // a built-in species' key whose calls it borrows
    public float VoicePitch = 1f;
    public string? MapColor;                      // name text, map dots and LEDs; the body color if left out
}

// How the birb looks: one option per slot (PartKit.cs lists them), its markings and colors, and how it moves.
public class RecipeLooks
{
    public BodyKind Body = BodyKind.Round;
    public HeadKind Head = HeadKind.Round;
    public NeckKind Neck = NeckKind.Short;
    public BeakKind Beak = BeakKind.Short;
    public CrestKind Crest = CrestKind.None;
    public WingKind Wings = WingKind.Rounded;
    public TailKind Tail = TailKind.Short;
    public LegKind Legs = LegKind.Short;
    public List<RecipeMarking> Markings = new();
    public RecipeColors Colors = new();
    public Gait? Gait;                            // left out: walks on long legs or with the Steady motion, hops otherwise
    public MotionKind Motion = MotionKind.Perky;

    public RecipeLooks Copy()
    {
        RecipeLooks copy = (RecipeLooks)MemberwiseClone();
        copy.Markings = Markings.Select(m => m with { }).ToList();
        copy.Colors = Colors.Copy();
        return copy;
    }
}

// One marking; its color is the marking's usual one if left out (Recipes.MarkingColor).
public record RecipeMarking(MarkingKind Kind, string? Color = null);

// Colors by part, "#RRGGBB". Only Body is needed: the rest follow from it (Recipes.ResolveColors says how).
public class RecipeColors
{
    public string? Body, Head, Wing, Tail, Crest, Beak, Legs, Eye;
    public string? Accent;                        // caps, bibs, breasts, bellies and cheeks; the crest too, if it has no color
    public string? Dark;                          // masks, eye stripes, speckles and wing tips
    public string? Pale;                          // eye rings, wing bars, tail bands and collars

    public RecipeColors Copy() => (RecipeColors)MemberwiseClone();

    // These colors, with any the other names laid over them.
    public RecipeColors With(RecipeColors? over)
    {
        if (over == null) return Copy();
        return new RecipeColors
        {
            Body = over.Body ?? Body, Head = over.Head ?? Head, Wing = over.Wing ?? Wing, Tail = over.Tail ?? Tail,
            Crest = over.Crest ?? Crest, Beak = over.Beak ?? Beak, Legs = over.Legs ?? Legs, Eye = over.Eye ?? Eye,
            Accent = over.Accent ?? Accent, Dark = over.Dark ?? Dark, Pale = over.Pale ?? Pale,
        };
    }
}

// Another look of the same species: anything it names replaces the base look's, the rest stays.
// Markings, if given, replace the whole list.
public class RecipeVariant
{
    public string Name = "";
    public float? Size;
    public BodyKind? Body;
    public HeadKind? Head;
    public NeckKind? Neck;
    public BeakKind? Beak;
    public CrestKind? Crest;
    public WingKind? Wings;
    public TailKind? Tail;
    public LegKind? Legs;
    public List<RecipeMarking>? Markings;
    public RecipeColors? Colors;
    public Gait? Gait;
    public MotionKind? Motion;

    // The base looks with this variant laid over them.
    public RecipeLooks Over(RecipeLooks baseLooks)
    {
        RecipeLooks l = baseLooks.Copy();
        l.Body = Body ?? l.Body;
        l.Head = Head ?? l.Head;
        l.Neck = Neck ?? l.Neck;
        l.Beak = Beak ?? l.Beak;
        l.Crest = Crest ?? l.Crest;
        l.Wings = Wings ?? l.Wings;
        l.Tail = Tail ?? l.Tail;
        l.Legs = Legs ?? l.Legs;
        if (Markings != null) l.Markings = Markings.ToList();
        l.Colors = l.Colors.With(Colors);
        l.Gait = Gait ?? l.Gait;
        l.Motion = Motion ?? l.Motion;
        return l;
    }
}

// Finding and reading recipe files. The game never writes them: they are hand-written (by you or Claude).
public static class RecipeFiles
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Next to the designs and species: the project's resources/recipes while developing, the game's own otherwise.
    public static string Folder { get; } = Assets.ProjectFolder != null
        ? Path.Combine(Assets.ProjectFolder, "resources", "recipes")
        : Assets.PathTo("recipes");

    // The recipe files' names (their keys), in A-Z order.
    public static List<string> List()
    {
        if (!Directory.Exists(Folder)) return new List<string>();
        return Directory.GetFiles(Folder, "*.json")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order()
            .ToList();
    }

    // The recipe, or null with the reason (a typo in a slot name shows up here, naming the line).
    public static BirbRecipe? Load(string key, out string? problem)
    {
        problem = null;
        try
        {
            BirbRecipe? recipe = JsonSerializer.Deserialize<BirbRecipe>(File.ReadAllText(PathFor(key)), Options);
            if (recipe == null)
            {
                problem = "the file is empty";
                return null;
            }
            // Hand-written files might leave things out (or write null); fill the gaps instead of crashing later.
            recipe.Key = key;
            if (string.IsNullOrWhiteSpace(recipe.Name)) recipe.Name = key;
            recipe.Looks ??= new();
            recipe.Looks.Markings ??= new();
            recipe.Looks.Colors ??= new();
            recipe.Variants ??= new();
            recipe.Tastes ??= new();
            recipe.Feeders ??= new();
            recipe.Leans ??= new();
            return recipe;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            problem = e.Message;
            return null;
        }
    }

    private static string PathFor(string key) => Path.Combine(Folder, key + ".json");
}
