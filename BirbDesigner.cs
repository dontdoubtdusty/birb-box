using System.Numerics;
using ImGuiNET;
using Raylib_cs;

// The Birb Designer: build a birb out of parts and watch it move.
// While it's open the world pauses and the hologram shows only the birb being designed, standing in the middle.
// Dragging still turns the hologram, so the birb can be seen from every side.
// It edits a copy, so birds already in the world keep their shape until the design is saved.
// Designs are saved as .json files in resources/birbs/ (see BirbFile.cs). Each save is one more look for its
// species in the world, and birds already wearing it switch to the saved version (see Birds.AddDesign).
// Release saves the design and sends one bird wearing it into the middle of the view.
// The Recipes section lists the recipe birbs (resources/recipes) and can show them all as a gallery (RecipeGallery.cs).
// Opened with B or from the Esc menu.
public class BirbDesigner
{
    // Shelved 2026-12-22 (claude/decisions.md): no key or menu button opens it. The code stays, the tool runs still open it
    // directly, and saved designs for built-in species stay out of the garden (Birds.LoadDesigns). Set this to false to bring
    // it all back.
    public static readonly bool Shelved = true;

    public bool IsOpen { get; private set; }

    // The birb being designed: its shape, which species wears it (by key) and its size.
    private BirbFile design = FromBird(Species.Emberwing, Species.Emberwing.BuiltInLooks[0]);
    public BirbShape Shape => design.Shape;

    // SPECIES: the design's species' details while it's a Designer species (null for a built-in one, which can't be
    // edited here). Every finished edit is saved to its species file straight away (CommitSpecies).
    private SpeciesFile? speciesEdit;
    private bool speciesCommit;           // an edit finished this frame: save it at the end of the section
    private bool creatingSpecies;         // the New species row is showing
    private string newSpeciesName = "";
    private Species newSpeciesBase = Species.Emberwing;

    // SAVING
    private string? currentFile;          // the file this design was opened from or last saved to
    private string? pendingReplace;       // waiting for "Replace?" to be answered for this file name
    private string status = "Not saved yet.";
    private bool releasePending;          // Release was pressed: release once the save goes through
    private BirdLook? releaseLook;        // saved and ready to release (handled in DrawWindow, which has the engine)

    // PREVIEW
    private float previewZoom = 1f;       // times the fitted size: 1 = the birb fills PreviewFit of the cube's height, whatever the world zoom is
    private const float PreviewFit = 0.4f;    // how much of the cube's height the birb's longest side takes at Zoom 1
    private bool highlightSelected = true;
    private BirdPose testPose = BirdPose.Idle;
    private float clock;                  // preview animation time
    private float phase;                  // stands in for a bird's HopPhase

    // How fast the phase runs in each pose, about what BirdMover gives a bird of middling speed.
    private const float HopRate = 8.4f;
    private const float WalkRate = 5.6f;
    private const float ActRate = 0.6f;    // a greeting, relief or delight, over and over
    private const float PeckRate = 6f;

    // PART EDITING
    private int selected = 0;             // index into Shape.Parts, -1 for none
    private string nameBuffer = "";       // the part name being typed, applied when the box is left
    private int nameBufferFor = -1;       // which part nameBuffer was filled from

    private bool wasPaused;               // the pause state from before the Designer opened

    // RECIPES: the Recipes section and the gallery that can stand in for the preview (RecipeGallery.cs)
    private readonly RecipeGallery gallery = new();

    private BirbPart? SelectedPart => selected >= 0 && selected < Shape.Parts.Count ? Shape.Parts[selected] : null;

    // ---------------- OPEN / CLOSE ----------------

    public void Toggle(GameEngine engine)
    {
        if (IsOpen) Close(engine);
        else Open(engine);
    }

    public void Open(GameEngine engine)
    {
        if (IsOpen) return;
        IsOpen = true;
        wasPaused = engine.Paused;
        engine.Paused = true;
        engine.SelectedBird = null;
        engine.HoveredBird = null;
    }

    public void Close(GameEngine engine)
    {
        if (!IsOpen) return;
        IsOpen = false;
        engine.Paused = wasPaused;
    }

    // ---------------- UPDATE (no drawing) ----------------

    public void Update(float dt)
    {
        clock += dt;
        switch (testPose)
        {
            case BirdPose.Hop: phase += dt * HopRate; break;
            case BirdPose.Walk: phase += dt * WalkRate; break;
            case BirdPose.Peck: phase += dt * PeckRate; break;
            case BirdPose.Sip: phase += dt * BirdMover.SipRate; break;
            case BirdPose.Bathe: phase += dt * BirdMover.BathRate; break;
            case BirdPose.Greet or BirdPose.Relief or BirdPose.Delight: phase = clock * ActRate; break;
        }
    }

    // ---------------- PREVIEW (draw only) ----------------

    // Draws the birb standing in the middle of the hologram. Called by HologramRenderer inside its 3D pass.
    public void DrawPreview(ViewWindow view)
    {
        if (gallery.Showing)
        {
            gallery.Draw(view, testPose, clock, phase);
            return;
        }
        gallery.Hidden();

        BirbMotion motion = BirbAnimator.PoseMotion(testPose, clock, phase, Shape.Style);
        // Sized to fit the cube (not by the world zoom), so a tiny wren and a long-legged wader are both easy to see
        BoundingBox bounds = Shape.GetBounds();
        Vector3 extent = bounds.Max - bounds.Min;
        float longest = MathF.Max(0.01f, MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z)));
        float magnify = PreviewFit * view.Height / (longest * design.Size) * previewZoom;
        float scale = design.Size * magnify;

        // Feet on the floor, like Bird.GroundY, plus the hop
        Vector3 position = new Vector3(0f, -bounds.Min.Y * scale + motion.Bounce * magnify, 0f);

        BirbPart? highlight = highlightSelected ? SelectedPart : null;
        BirbBuilder.Draw(Shape, position, view.Yaw, scale, Color.White, motion, highlight);
    }

    // ---------------- WINDOW ----------------

    public void DrawWindow(GameEngine engine)
    {
        if (!IsOpen) return;

        BirbEngine.TextSize.PlaceNextWindow("Birb Designer", new Vector2(12, 60), BirbEngine.TextSize.Px(new Vector2(380, 680)));    // grows with the text size
        bool stayOpen = true;
        ImGui.SetNextWindowBgAlpha(1f);    // solid, unlike the other tool windows: it sits over the Seed Bucket panel, whose text would show through
        ImGui.Begin("Birb Designer", ref stayOpen);

        DrawTopSection();
        if (releaseLook != null) Release(engine, releaseLook);
        if (ImGui.CollapsingHeader("Preview", ImGuiTreeNodeFlags.DefaultOpen)) DrawPreviewSection();
        if (ImGui.CollapsingHeader("Recipes")) gallery.DrawSection(file => UseDesign(file, null));
        if (ImGui.CollapsingHeader("Species")) DrawSpeciesSection();
        if (ImGui.CollapsingHeader("Movement")) DrawMovementSection();
        if (ImGui.CollapsingHeader("Parts", ImGuiTreeNodeFlags.DefaultOpen)) DrawPartsSection();

        ImGui.End();
        if (!stayOpen) Close(engine);
    }

    private void DrawTopSection()
    {
        ImGui.InputText("Birb name", ref Shape.Name, 40);

        // Starting over from one of the birbs built into the box
        if (ImGui.BeginCombo("Start from", "Pick a birb..."))
        {
            foreach (Species type in Birds.All)
            {
                foreach (BirdLook starter in type.BuiltInLooks)
                {
                    if (ImGui.Selectable(starter.Shape.Name)) UseDesign(FromBird(type, starter), null);
                }
            }
            ImGui.EndCombo();
        }

        // Opening a saved birb. The folder is read only while the list is open.
        if (ImGui.BeginCombo("Open saved", "Pick a file..."))
        {
            List<string> files = BirbFiles.List();
            if (files.Count == 0) ImGui.TextDisabled("No saved birbs yet.");
            foreach (string file in files)
            {
                if (ImGui.Selectable(file)) OpenFile(file);
            }
            ImGui.EndCombo();
        }

        DrawSaveButtons();
        ImGui.TextDisabled(status);
    }

    // Save and Release, or Replace / Cancel while waiting for an answer.
    // Asks only when the file belongs to a different birb, not when saving back to the file this one came from.
    // Release saves first, so the released bird's look is in a file and survives the world being saved.
    private void DrawSaveButtons()
    {
        string fileName = BirbFiles.FileNameFor(Shape.Name);
        if (pendingReplace != null && pendingReplace != fileName)    // the name changed
        {
            pendingReplace = null;
            releasePending = false;
        }

        if (pendingReplace != null)
        {
            ImGui.Text($"Replace {pendingReplace}.json?");
            ImGui.SameLine();
            if (ImGui.Button("Replace")) SaveAs(pendingReplace);
            ImGui.SameLine();
            if (ImGui.Button("Cancel"))
            {
                pendingReplace = null;
                releasePending = false;
            }
            return;
        }

        bool save = ImGui.Button("Save");
        ImGui.SameLine();
        bool release = ImGui.Button("Release into the Cube");
        if (!save && !release) return;

        releasePending = release;
        if (fileName.Length == 0)
        {
            status = "Give the birb a name first.";
            releasePending = false;
        }
        else if (fileName != currentFile && BirbFiles.Exists(fileName)) pendingReplace = fileName;
        else SaveAs(fileName);
    }

    // Writes the file, then puts the design among its species' looks and updates birds already wearing it.
    private void SaveAs(string fileName)
    {
        pendingReplace = null;
        if (!BirbFiles.Save(design, fileName))
        {
            status = "Couldn't save. See the Bird Log (Tab) for why.";
            releasePending = false;
            return;
        }
        currentFile = fileName;
        status = $"Saved {fileName}.json";
        EventLog.Add($"{Shape.Name} was saved to {Path.Combine(BirbFiles.Folder, fileName)}.json");

        BirdLook? look = Birds.AddDesign(design, fileName);
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>()) bird.RefreshLook();
        if (look == null) status = $"Saved, but there's no {design.Species} species, so it stays out of the cube.";

        if (releasePending && look != null) releaseLook = look;
        releasePending = false;
    }

    // Closes the Designer and sends one bird wearing the saved look down into the middle of the view.
    private void Release(GameEngine engine, BirdLook look)
    {
        releaseLook = null;
        Close(engine);
        Vector3 middle = new Vector3(engine.View.Center.X, 0f, engine.View.Center.Y);
        Species? species = Birds.Find(design.Species);
        if (species != null) engine.BirdSpawner.Release(species, look, middle);
    }

    private void OpenFile(string fileName)
    {
        BirbFile? loaded = BirbFiles.Load(fileName);
        if (loaded == null)
        {
            status = $"Couldn't open {fileName}.json. See the Bird Log (Tab) for why.";
            return;
        }
        UseDesign(loaded, fileName);
        status = $"Opened {fileName}.json";
    }

    // Swaps in a different design and resets the part selection. file is null for an unsaved design.
    private void UseDesign(BirbFile newDesign, string? file)
    {
        design = newDesign;
        currentFile = file;
        EditSpecies(Birds.Find(design.Species));
        pendingReplace = null;
        if (file == null) status = "Not saved yet.";
        selected = 0;
        nameBufferFor = -1;
    }

    // Shows one of a species' looks in the preview at this zoom, standing still with no part highlighted (the wiki's
    // pictures, WikiShots).
    public void ShowBird(Species type, BirdLook look, float zoom)
    {
        design = FromBird(type, look);
        design.Shape.Sculpt = look.Shape.Sculpt;    // pictures show the bird as the garden does; designing one works on its parts
        selected = -1;
        testPose = BirdPose.Idle;
        currentFile = null;
        previewZoom = zoom;
    }

    // A built-in birb as a design: a copy of its shape plus its species details from the bird table.
    private static BirbFile FromBird(Species type, BirdLook look)
    {
        return new BirbFile
        {
            Species = type.Key, Size = look.Size, Shape = look.Shape.Copy(),
        };
    }

    private void DrawPreviewSection()
    {
        EnumCombo("Test pose", ref testPose);
        ImGui.SliderFloat("Zoom", ref previewZoom, 0.5f, 3f, "%.1fx");    // 1 = fitted to the cube
        ImGui.Checkbox("Highlight selected part", ref highlightSelected);

        BoundingBox b = Shape.GetBounds();
        Vector3 size = (b.Max - b.Min) * design.Size;
        ImGui.TextDisabled($"In the world: {size.X:0.00} wide, {size.Y:0.00} tall, {size.Z:0.00} long");
    }

    // Which kind of bird wears this look in the world, and how big it is. Picking a species starts the size at its own.
    // A Designer species' details can be edited here (built-in ones live in Birds.cs), and New species makes one.
    private void DrawSpeciesSection()
    {
        Species? current = Birds.Find(design.Species);
        if (ImGui.BeginCombo("Species##SpeciesCombo", current?.Name ?? $"{design.Species} (missing)"))
        {
            foreach (Species type in Birds.All)
            {
                if (!ImGui.Selectable(type.Name, type == current) || type == current) continue;
                design.Species = type.Key;
                design.Size = type.Size;
                EditSpecies(type);
                current = type;
            }
            ImGui.EndCombo();
        }
        if (current is { BuiltIn: false } && speciesEdit?.Key != current.Key) EditSpecies(current);    // keep the editor on this species
        ImGui.SameLine();
        if (ImGui.Button(creatingSpecies ? "Cancel##NewSpecies" : "New...")) creatingSpecies = !creatingSpecies;
        if (creatingSpecies) DrawNewSpeciesRow();

        ImGui.SliderFloat("Size", ref design.Size, 0.1f, 0.6f, "%.2f");
        if (current != null) ImGui.TextDisabled($"{current.Name} size is {current.Size:0.00}.");

        if (current == null)
        {
            ImGui.TextWrapped($"There's no {design.Species} species file, so this birb stays out of the cube. Pick a species for it.");
        }
        else if (current.BuiltIn || speciesEdit == null)    // speciesEdit is only null for a built-in species
        {
            ImGui.TextDisabled("A built-in species: its details are written in Birds.cs.");
        }
        else
        {
            if (!current.CanAppear) ImGui.TextWrapped($"No designs yet: save this birb to give the {current.Name} its first look.");
            DrawSpeciesDetails(speciesEdit);
            if (speciesCommit) CommitSpecies(current);
        }
    }

    // Name and starting point for a new species. Its tastes, feeders, leans and voice are copied from the one it's based on.
    private void DrawNewSpeciesRow()
    {
        ImGui.InputText("Name##NewSpeciesName", ref newSpeciesName, 30);
        if (ImGui.BeginCombo("Based on", newSpeciesBase.Name))
        {
            foreach (Species type in Birds.All)
            {
                if (ImGui.Selectable(type.Name, type == newSpeciesBase)) newSpeciesBase = type;
            }
            ImGui.EndCombo();
        }
        if (ImGui.Button("Make species")) MakeSpecies();
    }

    private void MakeSpecies()
    {
        string name = newSpeciesName.Trim();
        string key = SpeciesFiles.NewKey(name);
        if (key.Length == 0)
        {
            status = "Give the species a name with letters in it.";
            return;
        }
        if (Birds.All.Any(type => string.Equals(type.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            status = $"There's already a species called {name}.";
            return;
        }

        SpeciesFile file = SpeciesFile.From(newSpeciesBase);
        file.Key = key;
        file.Name = name;
        file.Clean();
        if (!SpeciesFiles.Save(file))
        {
            status = "Couldn't save the species. See the Bird Log (Tab) for why.";
            return;
        }

        Species made = new Species(file);
        Birds.Add(made);
        design.Species = made.Key;
        design.Size = made.Size;
        EditSpecies(made);
        creatingSpecies = false;
        newSpeciesName = "";
        status = $"Made the {name}. Save a birb for it to bring it into the cube.";
        EventLog.Add($"A new species, the {name}, was written to {Path.Combine(SpeciesFiles.Folder, key)}.json");
    }

    // Starts editing a species' details: a copy for a Designer species, nothing for a built-in one.
    private void EditSpecies(Species? species)
    {
        speciesEdit = species is { BuiltIn: false } ? SpeciesFile.From(species) : null;
        speciesCommit = false;
    }

    // The editable details of a Designer species. Each slider saves when let go, each box and list straight away.
    private void DrawSpeciesDetails(SpeciesFile edit)
    {
        ImGui.SeparatorText("Species details");
        ImGui.InputText("Species name", ref edit.Name, 30);
        Finished();

        Vector3 color = ToVector(edit.MapColor);
        if (ImGui.ColorEdit3("Map color", ref color)) edit.MapColor = ToColor(color);
        Finished();

        DrawTierCombo(edit);
        if (edit.Tier >= FeatherTiers.LureTier) DrawLureCombo(edit);

        if (ImGui.TreeNode("Seed tastes"))
        {
            ImGui.TextDisabled("0 means it won't eat that seed.");
            foreach (SeedType seed in Seeds.All)
            {
                edit.Tastes.TryGetValue(seed, out float taste);
                if (ImGui.SliderFloat(Seeds.Get(seed).Name, ref taste, 0f, 1f, "%.2f")) edit.Tastes[seed] = taste;
                Finished();
            }
            ImGui.TreePop();
        }

        if (ImGui.TreeNode("Feeders"))
        {
            ImGui.TextDisabled("0 means it can't use that feeder.");
            foreach (FeederStyle style in Enum.GetValues<FeederStyle>())
            {
                edit.Feeders.TryGetValue(style, out float appeal);
                if (ImGui.SliderFloat(style.ToString(), ref appeal, 0f, 1f, "%.2f")) edit.Feeders[style] = appeal;
                Finished();
            }
            ImGui.TreePop();
        }

        if (ImGui.TreeNode("Trait leans"))
        {
            ImGui.TextDisabled("1 is no lean; 2 makes a trait twice as likely, 0 never.");
            foreach (TraitScale scale in Traits.Scales)
            {
                ImGui.SeparatorText(scale.ToString());
                foreach (Trait? stop in Traits.Stops(scale))
                {
                    if (stop is not Trait trait) continue;
                    float lean = edit.Leans.TryGetValue(trait, out float value) ? value : 1f;
                    if (ImGui.SliderFloat(Traits.Get(trait).Name, ref lean, 0f, 4f, "%.1fx")) edit.Leans[trait] = lean;
                    Finished();
                }
            }
            ImGui.TreePop();
        }

        DrawVoiceCombo(edit);
        ImGui.SliderFloat("Voice pitch", ref edit.VoicePitch, 0.5f, 2f, "%.2f");
        Finished();
        ImGui.TextDisabled($"Calls named call_{edit.Key.ToLowerInvariant()}_1.wav (and _2...) in sounds replace the borrowed voice.");
    }

    // A rare species' lure: the one seed that brings it until it's been seen. Only seeds it eats can be picked.
    // How rare the species is: it decides the feather it drops, what its seed costs, and (for the rarest tier) that only its lure seed draws it.
    private void DrawTierCombo(SpeciesFile edit)
    {
        FeatherTier current = FeatherTiers.Get(edit.Tier);
        if (!ImGui.BeginCombo("Rarity", current.Name)) return;
        foreach (FeatherTier tier in FeatherTiers.All)
        {
            if (Finished(ImGui.Selectable(tier.Name, tier == current), instant: true)) edit.Tier = tier.Index;
        }
        ImGui.EndCombo();
    }

    private void DrawLureCombo(SpeciesFile edit)
    {
        string shown = edit.Lure is SeedType lure && edit.Tastes.GetValueOrDefault(lure) > 0f ? Seeds.Get(lure).Name : "(its best seed)";
        if (!ImGui.BeginCombo("Lure seed", shown)) return;
        foreach (SeedType seed in Seeds.All.Where(seed => edit.Tastes.GetValueOrDefault(seed) > 0f))
        {
            if (Finished(ImGui.Selectable(Seeds.Get(seed).Name, seed == edit.Lure), instant: true)) edit.Lure = seed;
        }
        ImGui.EndCombo();
    }

    // Whose calls it borrows: any built-in species.
    private void DrawVoiceCombo(SpeciesFile edit)
    {
        Species voice = Birds.Find(edit.Voice) is { BuiltIn: true } found ? found : Species.Emberwing;
        if (!ImGui.BeginCombo("Voice", voice.Name)) return;
        foreach (Species type in Birds.All.Where(type => type.BuiltIn))
        {
            if (Finished(ImGui.Selectable(type.Name, type == voice), instant: true)) edit.Voice = type.Key;
        }
        ImGui.EndCombo();
    }

    // Marks the species for saving when the widget just drawn has finished an edit: let go of a slider or left a
    // text box (or, with instant, the moment a box is ticked or a list item picked). Returns changed, for chaining.
    private bool Finished(bool changed = false, bool instant = false)
    {
        if (instant ? changed : ImGui.IsItemDeactivatedAfterEdit()) speciesCommit = true;
        return changed;
    }

    // Tidies the edited details, writes the species file and hands the details to the species in the game,
    // so arrivals, the bucket's ATTRACTS list, map dots and LEDs follow at once.
    private void CommitSpecies(Species species)
    {
        speciesCommit = false;
        if (speciesEdit == null) return;
        speciesEdit.Clean();
        if (!SpeciesFiles.Save(speciesEdit))
        {
            status = "Couldn't save the species. See the Bird Log (Tab) for why.";
            return;
        }
        species.CopyFrom(speciesEdit);
        Birds.Changed();
        status = $"Saved the {species.Name} species.";
    }

    private void DrawMovementSection()
    {
        EnumCombo("Gait", ref Shape.Gait);

        MotionStyle s = Shape.Style;
        ImGui.SliderFloat("Hop height", ref s.HopHeight, 0f, 0.4f, "%.2f");
        ImGui.SliderFloat("Head bob", ref s.HeadBob, 0f, 0.4f, "%.2f");
        ImGui.SliderFloat("Step swing", ref s.StepSwing, 0f, 45f, "%.0f deg");
        ImGui.SliderFloat("Wing spread", ref s.WingSpread, 0f, 120f, "%.0f deg");
        ImGui.SliderFloat("Flap angle", ref s.FlapAngle, 0f, 90f, "%.0f deg");
        ImGui.SliderFloat("Flap speed", ref s.FlapSpeed, 2f, 40f, "%.0f");
        ImGui.SliderFloat("Look angle", ref s.LookAngle, 0f, 90f, "%.0f deg");
        ImGui.SliderFloat("Look step", ref s.LookStep, 0.2f, 2f, "%.2f s");
        ImGui.SliderFloat("Tail flick", ref s.TailFlick, 0f, 90f, "%.0f deg");
    }

    // ---------------- PARTS ----------------

    // The parts by name (the selected one's mesh and role are in its editor below), then the add and remove buttons.
    private void DrawPartsSection()
    {
        if (ImGui.BeginListBox("##parts", new Vector2(-1, 170)))
        {
            for (int i = 0; i < Shape.Parts.Count; i++)
            {
                BirbPart p = Shape.Parts[i];
                ImGui.PushID(i);
                if (ImGui.Selectable(p.Name, i == selected)) selected = i;
                ImGui.PopID();
            }
            ImGui.EndListBox();
        }

        if (ImGui.Button("Add")) AddPart();
        ImGui.SameLine();
        ImGui.BeginDisabled(SelectedPart == null);
        if (ImGui.Button("Duplicate")) DuplicateSelected();
        ImGui.SameLine();
        if (ImGui.Button("Mirror")) MirrorSelected();
        ImGui.SameLine();
        if (ImGui.Button("Remove")) RemoveSelected();
        ImGui.EndDisabled();
        ImGui.TextDisabled("Mirror makes or refreshes the twin: Left Wing <-> Right Wing.");

        BirbPart? part = SelectedPart;
        if (part == null) return;

        ImGui.SeparatorText(part.Name);
        DrawPartEditor(part);
    }

    private void DrawPartEditor(BirbPart part)
    {
        // The name is applied when you leave the box, so children are re-pointed once, not per letter.
        if (nameBufferFor != selected)
        {
            nameBuffer = part.Name;
            nameBufferFor = selected;
        }
        ImGui.InputText("Name", ref nameBuffer, 40);
        if (ImGui.IsItemDeactivatedAfterEdit()) RenamePart(part, nameBuffer);

        if (ImGui.BeginCombo("Mesh", part.Mesh))
        {
            foreach (string mesh in PartLibrary.Names)
            {
                if (ImGui.Selectable(mesh, mesh == part.Mesh)) part.Mesh = mesh;
            }
            ImGui.EndCombo();
        }

        EnumCombo("Role", ref part.Role);
        DrawParentCombo(part);

        ImGui.DragFloat3("Joint", ref part.Offset, 0.01f);
        ImGui.DragFloat3("Scale", ref part.Scale, 0.01f, 0.01f, 3f);
        ImGui.DragFloat3("Turn", ref part.Rotation, 1f, -360f, 360f, "%.0f");

        Vector3 color = ToVector(part.Color);
        if (ImGui.ColorEdit3("Color", ref color)) part.Color = ToColor(color);
        ImGui.TextDisabled("Joint and turn are from the birb's middle. +Z forward, +Y up, +X left.");
    }

    // A part can't follow itself or anything that already follows it (that would make a loop).
    private void DrawParentCombo(BirbPart part)
    {
        if (!ImGui.BeginCombo("Follows", part.Parent ?? "(nothing)")) return;

        if (ImGui.Selectable("(nothing)", part.Parent == null)) part.Parent = null;
        foreach (BirbPart other in Shape.Parts)
        {
            if (other == part || HangsFrom(other, part)) continue;
            if (ImGui.Selectable(other.Name, other.Name == part.Parent)) part.Parent = other.Name;
        }
        ImGui.EndCombo();
    }

    private void AddPart()
    {
        BirbPart part = new BirbPart(UniqueName("New Part"), PartLibrary.Sphere,
            new Vector3(0f, 0.5f, 0.5f), new Vector3(0.2f, 0.2f, 0.2f), Vector3.Zero, Color.White);
        if (Shape.Find("Body") != null) part.Parent = "Body";

        Shape.Parts.Add(part);
        selected = Shape.Parts.Count - 1;
    }

    private void DuplicateSelected()
    {
        BirbPart copy = SelectedPart!.Copy();
        copy.Name = UniqueName(copy.Name + " Copy");
        Shape.Parts.Insert(selected + 1, copy);
        selected++;
    }

    // Makes the part's twin on the other side, or refreshes it if it's already there.
    // The twin follows the matching part on its own side when there is one (a right foot follows the right leg).
    private void MirrorSelected()
    {
        BirbPart part = SelectedPart!;
        string twinName = SwapSide(part.Name);
        if (twinName == part.Name) twinName = UniqueName(part.Name + " Mirror");

        string? twinParent = part.Parent;
        if (twinParent != null && Shape.Find(SwapSide(twinParent)) != null) twinParent = SwapSide(twinParent);

        BirbPart twin = part.Mirrored(twinName, twinParent);
        int existing = Shape.Parts.FindIndex(p => p.Name == twinName);
        if (existing >= 0) Shape.Parts[existing] = twin;
        else Shape.Parts.Insert(selected + 1, twin);
    }

    // Parts that followed the removed one now follow whatever it followed.
    private void RemoveSelected()
    {
        BirbPart part = SelectedPart!;
        foreach (BirbPart p in Shape.Parts)
        {
            if (p.Parent == part.Name) p.Parent = part.Parent;
        }
        Shape.Parts.RemoveAt(selected);
        selected = Math.Min(selected, Shape.Parts.Count - 1);
        nameBufferFor = -1;
    }

    // Blank or already-used names are refused and the box goes back to the old name.
    private void RenamePart(BirbPart part, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0 || newName == part.Name || Shape.Find(newName) != null)
        {
            nameBuffer = part.Name;
            return;
        }
        foreach (BirbPart p in Shape.Parts)
        {
            if (p.Parent == part.Name) p.Parent = newName;
        }
        part.Name = newName;
    }

    // ---------------- HELPERS ----------------

    // True if 'other' follows 'part', directly or through a chain of parents.
    private bool HangsFrom(BirbPart other, BirbPart part)
    {
        string? parent = other.Parent;
        for (int steps = 0; parent != null && steps < Shape.Parts.Count; steps++)
        {
            if (parent == part.Name) return true;
            parent = Shape.Find(parent)?.Parent;
        }
        return false;
    }

    // "Left Wing" -> "Right Wing" and back. Names with neither side come back unchanged.
    private static string SwapSide(string name)
    {
        if (name.Contains("Left")) return name.Replace("Left", "Right");
        if (name.Contains("Right")) return name.Replace("Right", "Left");
        return name;
    }

    // "New Part", then "New Part 2", "New Part 3"... until one isn't taken.
    private string UniqueName(string name)
    {
        string tryName = name;
        for (int n = 2; Shape.Find(tryName) != null; n++) tryName = $"{name} {n}";
        return tryName;
    }

    // A dropdown of every value of an enum. Also used by RecipeGallery.
    internal static void EnumCombo<T>(string label, ref T value) where T : struct, Enum
    {
        if (!ImGui.BeginCombo(label, value.ToString())) return;
        foreach (T option in Enum.GetValues<T>())
        {
            if (ImGui.Selectable(option.ToString(), option.Equals(value))) value = option;
        }
        ImGui.EndCombo();
    }

    // ImGui's color pickers use 0..1 numbers; Raylib colors use 0..255.
    private static Vector3 ToVector(Color c) => new Vector3(c.R, c.G, c.B) / 255f;
    private static Color ToColor(Vector3 v) => new Color(ToByte(v.X), ToByte(v.Y), ToByte(v.Z), 255);
    private static int ToByte(float x) => (int)MathF.Round(Math.Clamp(x, 0f, 1f) * 255f);
}
