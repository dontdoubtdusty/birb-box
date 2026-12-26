using System.Globalization;
using Raylib_cs;

// One recipe after building: its looks, its species details, and notes for the Designer's gallery.
public class CompiledRecipe
{
    public BirbRecipe Recipe = new();
    public string Key => Recipe.Key;
    public bool Draft => Recipe.Draft;
    public SpeciesFile Details = new();           // the species' details as the recipe gives them, cleaned
    public List<BirdLook> Looks = new();          // the base look, then one per variant; empty if the file couldn't be read
    public List<string> Notes = new();            // what's wrong or worth knowing about it
    public Species? Live;                         // its species in the game, or null (a draft, or refused)
}

// Turns the recipe files (BirbRecipe.cs) into species with looks. Birds.LoadAll calls LoadAll at start, after the
// species files and before the Designer saves (so a save can name a recipe species). The Designer's Reload button
// calls Reload: looks change in place, so birds already in the world take on the new shape at once.
//
// A recipe species is an ordinary Designer species underneath (BuiltIn false), with its recipe looks as its built-in
// looks (File null, saved by number), so the Designer can edit its details and save extra looks for it as usual.
public static class Recipes
{
    // Shelved 2026-12-23 (claude/decisions.md): no recipe is read when the game starts. The code and the files in
    // resources/recipes stay. Set this to false to bring them back.
    public static readonly bool Shelved = true;

    // Defaults for colors a recipe leaves out
    private static readonly Color DefaultBody = new(180, 180, 180, 255);
    private static readonly Color DefaultBeak = new(227, 154, 80, 255);
    private static readonly Color DefaultLegs = new(95, 75, 65, 255);
    private static readonly Color DefaultEye = new(25, 22, 24, 255);
    private static readonly Color DefaultDark = new(28, 26, 30, 255);
    private static readonly Color DefaultPale = new(242, 238, 228, 255);
    private const float WingShade = 0.72f;        // a wing with no color of its own is the body's, this much darker

    private static List<CompiledRecipe> all = new();
    public static IReadOnlyList<CompiledRecipe> All => all;

    // Goes up on every load, so the gallery knows to rebuild.
    public static int Version { get; private set; }

    // One line for the Designer: how many recipes, how many in the game.
    public static string Summary { get; private set; } = "No recipes loaded.";

    public static void LoadAll() => Load(reloading: false);

    // Reads every recipe again. New live recipes join the game; live ones change their looks and details in place.
    // A recipe made a draft again (or deleted) stays in the game until the next start.
    public static void Reload() => Load(reloading: true);

    private static void Load(bool reloading)
    {
        List<CompiledRecipe> fresh = new();
        foreach (string key in RecipeFiles.List())
        {
            BirbRecipe? recipe = RecipeFiles.Load(key, out string? problem);
            if (recipe == null)
            {
                EventLog.Add($"Couldn't read recipe {key}.json: {problem}");
                CompiledRecipe broken = new() { Recipe = new BirbRecipe { Key = key, Name = key } };
                broken.Notes.Add($"Couldn't read the file: {problem}");
                fresh.Add(broken);
                continue;
            }
            fresh.Add(Compile(recipe));
        }

        foreach (CompiledRecipe c in fresh)
        {
            if (!c.Draft && c.Looks.Count > 0) BringIn(c, reloading);
        }

        int stranded = 0;
        foreach (CompiledRecipe old in all.Where(old => old.Live != null))
        {
            if (fresh.Any(c => Birds.SameKey(c.Key, old.Key) && c.Live != null)) continue;
            stranded++;
            EventLog.Add($"The {old.Live!.Name} recipe is a draft now (or gone), but the species stays in the game until the next start.");
        }

        all = fresh.OrderBy(c => c.Recipe.Name, StringComparer.OrdinalIgnoreCase).ToList();
        int live = all.Count(c => c.Live != null), drafts = all.Count(c => c.Draft);
        Summary = $"{all.Count} recipes: {live} in the game, {drafts} drafts"
                  + (stranded > 0 ? $", {stranded} waiting for a restart to leave" : "") + ".";
        Version++;
    }

    // ---------------- BUILDING ----------------

    // A recipe's looks (the base, then each variant) and species details.
    private static CompiledRecipe Compile(BirbRecipe recipe)
    {
        CompiledRecipe c = new() { Recipe = recipe };
        c.Looks.Add(new BirdLook(BuildShape(recipe.Looks, recipe.Name, c.Notes), LookSize(recipe.Size)));
        for (int i = 0; i < recipe.Variants.Count; i++)
        {
            RecipeVariant variant = recipe.Variants[i];
            string name = string.IsNullOrWhiteSpace(variant.Name) ? $"{recipe.Name} {i + 2}" : variant.Name.Trim();
            c.Looks.Add(new BirdLook(BuildShape(variant.Over(recipe.Looks), name, c.Notes), LookSize(variant.Size ?? recipe.Size)));
        }
        c.Details = Details(recipe, c.Notes);
        return c;
    }

    private static float LookSize(float size) => Math.Clamp(size, 0.1f, 0.6f);

    // One look as a birb shape. Problems (a bad color, a marking named twice) go into notes.
    public static BirbShape BuildShape(RecipeLooks looks, string name, List<string> notes)
    {
        KitColors colors = ResolveColors(looks.Colors, notes);
        KitPlan plan = new()
        {
            Body = looks.Body, Head = looks.Head, Neck = looks.Neck, Beak = looks.Beak, Crest = looks.Crest,
            Wings = looks.Wings, Tail = looks.Tail, Legs = looks.Legs, Colors = colors, Motion = looks.Motion,
            Gait = looks.Gait ?? (looks.Legs == LegKind.Long || looks.Motion == MotionKind.Steady ? Gait.Walk : Gait.Hop),
        };
        HashSet<MarkingKind> added = new();
        foreach (RecipeMarking marking in looks.Markings)
        {
            if (marking == null) continue;
            if (!added.Add(marking.Kind))
            {
                AddNote(notes, $"{name}: {marking.Kind} is listed twice; only the first counts.");
                continue;
            }
            Color color = marking.Color == null ? MarkingColor(marking.Kind, looks.Colors, notes) : Parse(marking.Color, DefaultPale, notes);
            plan.Markings.Add(new KitMarking(marking.Kind, color));
        }
        return PartKit.Build(plan, name);
    }

    // Every part's color: the ones the recipe gives, the rest worked out from the body.
    private static KitColors ResolveColors(RecipeColors c, List<string> notes)
    {
        Color body = Parse(c.Body, DefaultBody, notes);
        Color head = Parse(c.Head, body, notes);
        Color wing = Parse(c.Wing, Shade(body, WingShade), notes);
        return new KitColors
        {
            Body = body,
            Head = head,
            Wing = wing,
            Tail = Parse(c.Tail, wing, notes),
            Crest = Parse(c.Crest, c.Accent != null ? Parse(c.Accent, head, notes) : head, notes),
            Beak = Parse(c.Beak, DefaultBeak, notes),
            Legs = Parse(c.Legs, DefaultLegs, notes),
            Eye = Parse(c.Eye, DefaultEye, notes),
        };
    }

    // A marking's usual color: dark ones take Dark, pale ones Pale, the rest Accent (or Pale if there's no accent).
    private static Color MarkingColor(MarkingKind kind, RecipeColors c, List<string> notes) => kind switch
    {
        MarkingKind.Mask or MarkingKind.EyeStripe or MarkingKind.Speckles or MarkingKind.WingTips => Parse(c.Dark, DefaultDark, notes),
        MarkingKind.EyeRing or MarkingKind.WingBars or MarkingKind.TailBand or MarkingKind.Collar => Parse(c.Pale, DefaultPale, notes),
        _ => Parse(c.Accent, Parse(c.Pale, DefaultPale, notes), notes),
    };

    // The species' details, cleaned as a species file is. Anything Clean had to change gets a note.
    private static SpeciesFile Details(BirbRecipe recipe, List<string> notes)
    {
        Color body = ResolveColors(recipe.Looks.Colors, new List<string>()).Body;
        SpeciesFile file = new()
        {
            Key = recipe.Key, Name = recipe.Name.Trim(), Size = LookSize(recipe.Size),
            MapColor = Parse(recipe.MapColor, body, notes),
            Tier = recipe.Tier, Lure = recipe.Lure,
            Tastes = new(recipe.Tastes), Feeders = new(recipe.Feeders), Leans = new(recipe.Leans),
            Voice = recipe.Voice ?? Species.Emberwing.Key, VoicePitch = recipe.VoicePitch,
        };
        file.Clean();

        if (recipe.Voice != null && !Birds.SameKey(file.Voice, recipe.Voice))
            notes.Add($"There's no built-in species called {recipe.Voice} to borrow calls from, so it uses the Emberwing's.");
        if (file.Tastes.Count == 0) notes.Add("It eats no seed, so it never comes. Give it Tastes.");
        if (file.Tier >= FeatherTiers.LureTier && recipe.Lure != null && file.Lure != recipe.Lure)
            notes.Add($"Its lure {recipe.Lure} isn't among its tastes, so its best seed is the lure.");
        if (file.Tier != recipe.Tier) notes.Add($"Tier {recipe.Tier} isn't on the table, so it's {FeatherTiers.Get(file.Tier).Name}.");
        return file;
    }

    // ---------------- INTO THE GAME ----------------

    // Adds a live recipe's species, or updates it if it's already in the game (a Reload, or a species file of the
    // same key, which keeps its own details).
    private static void BringIn(CompiledRecipe c, bool reloading)
    {
        Species? existing = Birds.Find(c.Key);
        if (existing is { BuiltIn: true })
        {
            c.Notes.Add("It has the same key as a built-in species, so it stays out of the game. Rename the file.");
            return;
        }
        if (Birds.All.Any(other => !Birds.SameKey(other.Key, c.Key) && string.Equals(other.Name, c.Details.Name, StringComparison.OrdinalIgnoreCase)))
            c.Notes.Add($"Another species is also called {c.Details.Name}.");

        if (existing == null)
        {
            Species made = new(c.Details);
            made.Looks.AddRange(c.Looks);
            Birds.Add(made);
            c.Live = made;
            if (reloading) EventLog.Add($"The {made.Name} came into the game from its recipe.");
            return;
        }

        c.Live = existing;
        if (SpeciesFiles.List().Any(key => Birds.SameKey(key, c.Key)))
            c.Notes.Add("Its species file (edited in the Designer) holds its details; the recipe gives only its looks.");
        else existing.CopyFrom(c.Details);
        c.Looks = UpdateLooks(existing, c.Looks);
        Birds.Changed();
        if (!reloading) return;    // at start there are no birds yet

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (bird.Species == existing) bird.Remeasure();
        }
    }

    // Puts the recipe's looks into the species: the ones it already has are changed in place (birds wearing them follow),
    // new variants are added after them, and variants no longer in the recipe are taken out (their birds keep them).
    // Returns the species' recipe looks as they now are.
    private static List<BirdLook> UpdateLooks(Species species, List<BirdLook> looks)
    {
        List<BirdLook> current = species.BuiltInLooks;
        for (int i = 0; i < looks.Count; i++)
        {
            if (i < current.Count)
            {
                current[i].Shape = looks[i].Shape;
                current[i].Size = looks[i].Size;
            }
            else
            {
                species.Looks.Insert(current.Count, looks[i]);
                current.Add(looks[i]);
            }
        }
        foreach (BirdLook extra in current.Skip(looks.Count).ToList()) species.Looks.Remove(extra);
        return current.Take(looks.Count).ToList();
    }

    // ---------------- COLORS ----------------

    // "#RRGGBB" (the # can be left out) as a color, or the fallback if there's none; a bad one gets a note.
    private static Color Parse(string? text, Color fallback, List<string> notes)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        string hex = text.Trim().TrimStart('#');
        if (hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return new Color((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255, 255);
        }
        AddNote(notes, $"\"{text}\" isn't a color; write it as #RRGGBB.");
        return fallback;
    }

    private static Color Shade(Color c, float share) =>
        new((int)(c.R * share), (int)(c.G * share), (int)(c.B * share), 255);

    // Notes are listed once each, however many looks share the problem.
    private static void AddNote(List<string> notes, string note)
    {
        if (!notes.Contains(note)) notes.Add(note);
    }
}
