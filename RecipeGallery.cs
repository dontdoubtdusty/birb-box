using System.Numerics;
using ImGuiNET;
using Raylib_cs;

// The Birb Designer's Recipes section and gallery (draft recipes included). The gallery replaces the single birb in the
// hologram with a wall of birbs facing you, all at one scale so their sizes compare, turning together with the ring
// and moving in the Designer's test pose. Two sheets:
//  - All recipes: every recipe's look (and its variants), in the order the list shows.
//  - One slot: the selected recipe with each option of one slot in turn (every beak, every tail...), for judging the kit.
// Reload re-reads the recipe files, so a recipe edited while the game runs shows at once.
// State and the window first, drawing at the end.
public class RecipeGallery
{
    private enum Sheet { AllRecipes, OneSlot }
    private enum Slot { Body, Head, Neck, Beak, Crest, Wings, Tail, Legs, Markings }

    public bool Showing;                  // the gallery is in the hologram instead of the design
    private bool wasShowing;
    private Sheet sheet = Sheet.AllRecipes;
    private Slot slot = Slot.Beak;
    private bool withVariants = true;
    private string? selectedKey;          // the recipe picked in the list
    private string status = "";

    // THE WALL (scene units): inside the cube however far it's turned, under its ceiling
    private const float WallHalfWidth = 4.3f;
    private const float WallBottom = 0.35f;
    private const float WallTop = 6.9f;
    private const float FacingTurn = 0.8f;    // radians: the birbs start turned three-quarters toward you
    private float yawAtStart;                 // the ring's turn when the gallery was opened

    // WHAT'S ON THE WALL, rebuilt when the recipes or the choices change
    private readonly List<(string label, BirbShape shape, float size)> items = new();
    private string order = "";
    private (int version, Sheet sheet, Slot slot, bool variants, string? key) builtFor = (-1, Sheet.AllRecipes, Slot.Body, false, null);

    private CompiledRecipe? Selected =>
        Recipes.All.FirstOrDefault(c => Birds.SameKey(c.Key, selectedKey)) ?? Recipes.All.FirstOrDefault();

    // ---------------- WINDOW ----------------

    // The Recipes section of the Designer window. open: shows a look in the Designer for hand-editing.
    public void DrawSection(Action<BirbFile> open)
    {
        ImGui.TextWrapped("Birbs written as short text files in resources/recipes (see BirbRecipe.cs). Drafts show only here.");
        ImGui.TextDisabled(Recipes.Summary);
        if (ImGui.Button("Reload recipes"))
        {
            Recipes.Reload();
            status = "Reloaded. Problems are listed under each recipe.";
        }
        ImGui.SameLine();
        ImGui.Checkbox("Show gallery", ref Showing);

        if (ImGui.RadioButton("All recipes", sheet == Sheet.AllRecipes)) sheet = Sheet.AllRecipes;
        ImGui.SameLine();
        if (ImGui.RadioButton("Every option of one slot", sheet == Sheet.OneSlot)) sheet = Sheet.OneSlot;
        if (sheet == Sheet.AllRecipes) ImGui.Checkbox("Include variants", ref withVariants);
        else BirbDesigner.EnumCombo("Slot", ref slot);

        DrawRecipeList();
        CompiledRecipe? recipe = Selected;
        if (recipe != null) DrawRecipeDetails(recipe, open);

        if (Showing && order.Length > 0)
        {
            ImGui.SeparatorText("On the wall, left to right, top row first");
            ImGui.TextWrapped(order);
        }
        if (status.Length > 0) ImGui.TextDisabled(status);
    }

    private void DrawRecipeList()
    {
        if (Recipes.All.Count == 0)
        {
            ImGui.TextDisabled($"No recipes yet in {RecipeFiles.Folder}.");
            return;
        }
        CompiledRecipe? current = Selected;
        if (!ImGui.BeginListBox("##recipes", new Vector2(-1, 150))) return;
        foreach (CompiledRecipe c in Recipes.All)
        {
            string flags = (c.Draft ? "  (draft)" : "") + (c.Notes.Count > 0 ? "  (see notes)" : "");
            if (ImGui.Selectable($"{c.Recipe.Name}{flags}##{c.Key}", c == current)) selectedKey = c.Key;
        }
        ImGui.EndListBox();
    }

    // The picked recipe: where it stands, its notes, and a button to open its looks in the Designer.
    private void DrawRecipeDetails(CompiledRecipe c, Action<BirbFile> open)
    {
        string where = c.Live != null ? "in the game" : c.Draft ? "a draft (gallery only)" : "kept out of the game";
        ImGui.TextDisabled($"{c.Key}.json: {where}, {c.Looks.Count} look(s), {FeatherTiers.Get(c.Details.Tier).Name}");
        foreach (string note in c.Notes) ImGui.TextWrapped($"- {note}");

        for (int i = 0; i < c.Looks.Count; i++)
        {
            if (i > 0) ImGui.SameLine();
            if (!ImGui.Button($"Open {c.Looks[i].Shape.Name}##open{i}")) continue;
            BirdLook look = c.Looks[i];
            open(new BirbFile { Species = c.Key, Size = look.Size, Shape = look.Shape.Copy() });
            Showing = false;
            status = $"Opened {look.Shape.Name} in the Designer. Saving it makes a Designer look, separate from the recipe.";
        }
    }

    // ---------------- WHAT'S ON THE WALL ----------------

    // Rebuilds the wall's birbs when the recipes or the choices changed since last time.
    private void Rebuild()
    {
        CompiledRecipe? recipe = Selected;
        var wanted = (Recipes.Version, sheet, slot, withVariants, recipe?.Key);
        if (wanted == builtFor) return;
        builtFor = wanted;
        items.Clear();

        if (sheet == Sheet.AllRecipes)
        {
            foreach (CompiledRecipe c in Recipes.All)
            {
                foreach (BirdLook look in withVariants ? c.Looks : c.Looks.Take(1))
                {
                    items.Add((look.Shape.Name, look.Shape, look.Size));
                }
            }
        }
        else if (recipe != null && recipe.Looks.Count > 0)
        {
            foreach ((string label, RecipeLooks looks) in SlotOptions(recipe.Recipe.Looks))
            {
                items.Add((label, Recipes.BuildShape(looks, label, new List<string>()), recipe.Looks[0].Size));
            }
        }
        order = string.Join(", ", items.Select((item, i) => $"{i + 1} {item.label}"));
    }

    // The recipe's looks once per option of the chosen slot. Markings: each one it doesn't have yet, added on its own.
    private IEnumerable<(string, RecipeLooks)> SlotOptions(RecipeLooks baseLooks)
    {
        switch (slot)
        {
            case Slot.Body: return Each<BodyKind>(baseLooks, (l, o) => l.Body = o);
            case Slot.Head: return Each<HeadKind>(baseLooks, (l, o) => l.Head = o);
            case Slot.Neck: return Each<NeckKind>(baseLooks, (l, o) => l.Neck = o);
            case Slot.Beak: return Each<BeakKind>(baseLooks, (l, o) => l.Beak = o);
            case Slot.Crest: return Each<CrestKind>(baseLooks, (l, o) => l.Crest = o);
            case Slot.Wings: return Each<WingKind>(baseLooks, (l, o) => l.Wings = o);
            case Slot.Tail: return Each<TailKind>(baseLooks, (l, o) => l.Tail = o);
            case Slot.Legs: return Each<LegKind>(baseLooks, (l, o) => l.Legs = o);
            default:
                return Enum.GetValues<MarkingKind>()
                    .Where(kind => baseLooks.Markings.All(m => m.Kind != kind))
                    .Select(kind =>
                    {
                        RecipeLooks l = baseLooks.Copy();
                        l.Markings.Add(new RecipeMarking(kind));
                        return (kind.ToString(), l);
                    });
        }
    }

    private static IEnumerable<(string, RecipeLooks)> Each<T>(RecipeLooks baseLooks, Action<RecipeLooks, T> set) where T : struct, Enum
    {
        foreach (T option in Enum.GetValues<T>())
        {
            RecipeLooks l = baseLooks.Copy();
            set(l, option);
            yield return (option.ToString(), l);
        }
    }

    // ---------------- DRAWING ----------------

    // Draws the wall in the hologram, in place of the design. Called by BirbDesigner.DrawPreview inside the 3D pass.
    public void Draw(ViewWindow view, BirdPose pose, float clock, float phase)
    {
        if (!wasShowing) yawAtStart = view.Yaw;
        wasShowing = true;
        Rebuild();
        if (items.Count == 0) return;

        int columns = (int)MathF.Ceiling(MathF.Sqrt(items.Count * 1.4f));
        int rows = (items.Count + columns - 1) / columns;
        float cellWide = 2f * WallHalfWidth / columns;
        float cellTall = (WallTop - WallBottom) / rows;

        // One scale for every birb, so sizes compare: the one that needs the most room just fits its cell,
        // turned any way (its reach is measured around its middle, which it turns on).
        float fit = float.MaxValue;
        foreach (var (_, shape, size) in items)
        {
            BoundingBox b = shape.GetBounds();
            float reachX = MathF.Max(MathF.Abs(b.Min.X), MathF.Abs(b.Max.X));
            float reachZ = MathF.Max(MathF.Abs(b.Min.Z), MathF.Abs(b.Max.Z));
            float reach = MathF.Sqrt(reachX * reachX + reachZ * reachZ) * size;
            float tall = (b.Max.Y - b.Min.Y) * size;
            fit = MathF.Min(fit, MathF.Min(cellWide * 0.45f / reach, cellTall * 0.82f / tall));
        }

        float yaw = FacingTurn + view.Yaw - yawAtStart;
        for (int i = 0; i < items.Count; i++)
        {
            var (_, shape, size) = items[i];
            BoundingBox b = shape.GetBounds();
            float scale = size * fit;
            // Each birb a little out of step with the next, so the wall doesn't move as one
            BirbMotion motion = BirbAnimator.PoseMotion(pose, clock + i * 0.37f, phase + i * 0.9f, shape.Style);

            float x = -WallHalfWidth + cellWide * (i % columns + 0.5f);
            float floor = WallTop - cellTall * (i / columns + 1) + cellTall * 0.06f;
            Vector3 position = new(x, floor - b.Min.Y * scale + motion.Bounce * fit, 0f);
            BirbBuilder.Draw(shape, position, yaw, scale, Color.White, motion);
        }
    }

    // Call each frame the gallery isn't drawn, so it faces you again when next shown.
    public void Hidden() => wasShowing = false;
}
