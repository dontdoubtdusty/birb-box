using System.Numerics;
using Raylib_cs;

// Geometry checker for PartKit. Renders sheets of birbs to PNG in ./out.
// Usage (from tools/BirbCheck): dotnet run -- <sheet> [...]   sheets: slots, markings, fly, recipes, plans (reads plans.txt), one (env BIRB_KEY=<recipe key>, BIRB_ZOOM=<camera distance share>),
//   sculpt (the storybook birds with the game's own drawing and shaders; env BIRB_SCULPT=<part of a name, or all> for large close-ups, BIRB_LIGHT=night or sunset),
//   starter (env BIRB_STARTER=<built-in birb name>, default Gildfinch: six views plus the fly pose)
// Blender parts (resources/parts/*.glb) are loaded by file name, as the game's PartLibrary does.
// PNGs go to tools/BirbCheck/out/ (gitignored).

const int CellW = 260, CellH = 220;
string outDir = Path.Combine(AppContext.BaseDirectory, "../../../out");
Directory.CreateDirectory(outDir);

Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
Raylib.SetConfigFlags(ConfigFlags.HiddenWindow | ConfigFlags.Msaa4xHint);
Raylib.InitWindow(320, 240, "birbcheck");

const string Vs = @"#version 330
in vec3 vertexPosition; uniform mat4 mvp; uniform mat4 matModel; out vec3 fragPos;
void main(){ fragPos = (matModel*vec4(vertexPosition,1.0)).xyz; gl_Position = mvp*vec4(vertexPosition,1.0); }";
const string Fs = @"#version 330
in vec3 fragPos; uniform vec4 colDiffuse; out vec4 finalColor;
void main(){ vec3 n = normalize(cross(dFdx(fragPos), dFdy(fragPos)));
 vec3 l = normalize(vec3(0.5,0.9,0.6)); float d = max(dot(n,l),0.0);
 finalColor = vec4(colDiffuse.rgb*(0.38+0.62*d), 1.0); }";
Shader shader = Raylib.LoadShaderFromMemory(Vs, Fs);

Model sphere = Raylib.LoadModelFromMesh(Raylib.GenMeshSphere(1f, 5, 8));
Model cone = Raylib.LoadModelFromMesh(Raylib.GenMeshCone(1f, 2f, 6));
Model cube = Raylib.LoadModelFromMesh(Raylib.GenMeshCube(2f, 2f, 2f));
foreach (Model m in new[] { sphere, cone, cube }) { Model mm = m; Raylib.SetMaterialShader(ref mm, 0, ref shader); }
Model bodyEgg = ShapeMesh.Body(shader), headEgg = ShapeMesh.Head(shader);
Dictionary<string, Model> bladeModels = ShapeMesh.BladeModels(shader).ToDictionary(b => b.name, b => b.model);
bladeModels[ShapeMesh.FootName] = ShapeMesh.Foot(shader);

// The Blender parts, loaded the way PartLibrary does: by file name, joint already at the origin
Dictionary<string, Model> glbModels = new(StringComparer.OrdinalIgnoreCase);
string partsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../resources/parts"));
if (Directory.Exists(partsDir))
    foreach (string f in Directory.GetFiles(partsDir, "*.glb"))
    {
        Model gm = Raylib.LoadModel(f);
        for (int i = 0; i < gm.MaterialCount; i++) Raylib.SetMaterialShader(ref gm, i, ref shader);
        glbModels[Path.GetFileNameWithoutExtension(f)] = gm;
    }
Matrix4x4 lift = Raymath.MatrixTranslate(0, 1, 0);

float Zoom = float.Parse(Environment.GetEnvironmentVariable("BIRB_ZOOM") ?? "1");
float Lower = float.Parse(Environment.GetEnvironmentVariable("BIRB_LOWER") ?? "0");
RenderTexture2D cell = Raylib.LoadRenderTexture(CellW, CellH);

KitColors Colors(Color body, Color wing) => new KitColors
{
    Body = body, Head = body, Wing = wing, Tail = wing, Crest = body,
    Beak = new Color(235, 150, 70, 255), Legs = new Color(95, 75, 65, 255), Eye = new Color(25, 22, 24, 255),
};
KitPlan Base() => new KitPlan
{
    Body = BodyKind.Round, Head = HeadKind.Round, Neck = NeckKind.Short, Beak = BeakKind.Thick, Crest = CrestKind.None,
    Wings = WingKind.Rounded, Tail = TailKind.Short, Legs = LegKind.Short,
    Colors = Colors(new Color(120, 170, 220, 255), new Color(60, 95, 150, 255)),
};

Vector3 V34 = new(1f, 0.45f, 0.9f), Side = new(1f, 0.12f, 0f), Front = new(0.05f, 0.25f, 1f), Back34 = new(-0.9f, 0.6f, -1f), Top = new(0.02f, 1f, 0.15f), Below = new(0.6f, -0.5f, 0.8f);

foreach (string sheet in args.Length > 0 ? args : new[] { "slots" })
{
    var cells = new List<(string label, BirbShape shape, Vector3 view, bool fly)>();
    switch (sheet)
    {
        case "slots":
            foreach (BodyKind o in Enum.GetValues<BodyKind>()) { var p = Base(); p.Body = o; cells.Add(($"Body {o}", PartKit.Build(p, ""), V34, false)); }
            foreach (HeadKind o in Enum.GetValues<HeadKind>()) { var p = Base(); p.Head = o; cells.Add(($"Head {o}", PartKit.Build(p, ""), V34, false)); }
            foreach (NeckKind o in Enum.GetValues<NeckKind>()) { var p = Base(); p.Neck = o; cells.Add(($"Neck {o}", PartKit.Build(p, ""), V34, false)); }
            foreach (BeakKind o in Enum.GetValues<BeakKind>()) { var p = Base(); p.Beak = o; cells.Add(($"Beak {o}", PartKit.Build(p, ""), Side, false)); }
            foreach (CrestKind o in Enum.GetValues<CrestKind>()) { var p = Base(); p.Crest = o; p.Colors.Crest = new Color(220, 60, 60, 255); cells.Add(($"Crest {o}", PartKit.Build(p, ""), V34, false)); }
            foreach (WingKind o in Enum.GetValues<WingKind>()) { var p = Base(); p.Wings = o; cells.Add(($"Wings {o}", PartKit.Build(p, ""), V34, false)); }
            foreach (TailKind o in Enum.GetValues<TailKind>()) { var p = Base(); p.Tail = o; cells.Add(($"Tail {o}", PartKit.Build(p, ""), Back34, false)); }
            foreach (LegKind o in Enum.GetValues<LegKind>()) { var p = Base(); p.Legs = o; cells.Add(($"Legs {o}", PartKit.Build(p, ""), Side, false)); }
            break;
        case "markings":
            Color mark = new(240, 200, 60, 255);
            foreach (MarkingKind o in Enum.GetValues<MarkingKind>())
            {
                var p = Base(); p.Markings.Add(new KitMarking(o, mark));
                Vector3 view = o is MarkingKind.TailBand ? Back34 : o is MarkingKind.Belly ? Below : V34;
                cells.Add(($"{o}", PartKit.Build(p, ""), view, false));
                if (o is MarkingKind.Cap or MarkingKind.Mask or MarkingKind.Bib or MarkingKind.EyeRing or MarkingKind.EyeStripe or MarkingKind.Cheeks or MarkingKind.Collar or MarkingKind.Breast)
                    cells.Add(($"{o} front", PartKit.Build(p, ""), Front, false));
            }
            { var p = Base(); p.Wings = WingKind.Pointed; p.Markings.Add(new KitMarking(MarkingKind.WingTips, mark)); p.Markings.Add(new KitMarking(MarkingKind.WingBars, Color.White)); cells.Add(("Pointed tips+bars", PartKit.Build(p, ""), V34, false)); }
            { var p = Base(); p.Tail = TailKind.Forked; p.Markings.Add(new KitMarking(MarkingKind.TailBand, mark)); cells.Add(("Forked band", PartKit.Build(p, ""), Back34, false)); }
            { var p = Base(); p.Tail = TailKind.Fan; p.Markings.Add(new KitMarking(MarkingKind.TailBand, mark)); cells.Add(("Fan band", PartKit.Build(p, ""), Back34, false)); }
            { var p = Base(); p.Neck = NeckKind.Long; p.Markings.Add(new KitMarking(MarkingKind.Collar, mark)); cells.Add(("Long neck collar", PartKit.Build(p, ""), V34, false)); }
            break;
        case "fly":
            foreach (WingKind o in Enum.GetValues<WingKind>())
            {
                var p = Base(); p.Wings = o; p.Markings.Add(new KitMarking(MarkingKind.WingTips, new Color(30, 30, 30, 255))); p.Markings.Add(new KitMarking(MarkingKind.WingBars, Color.White));
                cells.Add(($"Fly {o}", PartKit.Build(p, ""), new Vector3(0.3f, 1f, 0.5f), true));
            }
            break;
        case "recipes":
            foreach (string key in RecipeFiles.List())
            {
                BirbRecipe? r = RecipeFiles.Load(key, out string? problem);
                if (r == null) { Console.WriteLine($"{key}: {problem}"); continue; }
                cells.Add((r.Name, MiniRecipes.Build(r.Looks, r.Name), V34, false));
                cells.Add((r.Name + " side", MiniRecipes.Build(r.Looks, r.Name), Side, false));
                cells.Add((r.Name + " front", MiniRecipes.Build(r.Looks, r.Name), Front, false));
                foreach (var v in r.Variants) cells.Add((v.Name, MiniRecipes.Build(v.Over(r.Looks), v.Name), V34, false));
            }
            break;
        case "one":
            {
                string key = Environment.GetEnvironmentVariable("BIRB_KEY") ?? "MallowTeal";
                BirbRecipe? r = RecipeFiles.Load(key, out string? problem);
                if (r == null) { Console.WriteLine(problem); break; }
                foreach ((string n, Vector3 v) in new[] { ("34", V34), ("side", Side), ("front", Front), ("top", Top), ("back", Back34), ("below", Below) })
                    cells.Add((r.Name + " " + n, MiniRecipes.Build(r.Looks, r.Name), v, false));
            }
            break;
        case "starter":
            {
                string want = Environment.GetEnvironmentVariable("BIRB_STARTER") ?? "Gildfinch";
                BirbShape? b = new[] { StarterBirbs.EmberwingCock, StarterBirbs.EmberwingHen, StarterBirbs.Frostcrest, StarterBirbs.DuskDove, StarterBirbs.Gildfinch }
                    .FirstOrDefault(x => x.Name.Equals(want, StringComparison.OrdinalIgnoreCase));
                if (b == null) { Console.WriteLine($"No built-in birb called {want}"); break; }
                foreach ((string n, Vector3 v) in new[] { ("34", V34), ("side", Side), ("front", Front), ("top", Top), ("back", Back34), ("below", Below) })
                    cells.Add((b.Name + " " + n, b, v, false));
                cells.Add((b.Name + " fly", b, V34, true));
            }
            break;
        case "sculpt":
            SculptSheet.Render(outDir);
            continue;    // draws its own sheet, with the game's shaders
        case "attach":
            CheckAttach();
            continue;    // prints a report; there is no picture sheet for this one
        case "plans":
            foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "../../../plans.txt")))
            {
                if (line.Trim().Length == 0 || line.StartsWith('#')) continue;
                (string label, KitPlan plan) = ParsePlan(line);
                cells.Add((label, PartKit.Build(plan, label), V34, false));
                cells.Add((label + " side", PartKit.Build(plan, label), Side, false));
            }
            break;
    }
    RenderSheet(sheet, cells);
}
Raylib.CloseWindow();

// Proves the legs are attached, for every body, leg and neck option and every recipe bird:
//  1. each foot is parented to its leg;
//  2. each foot's joint is exactly the leg's lower end (leg joint plus its own length turned the way it points);
//  3. the leg's top stays inside the body's skin under the worst body motion the animator applies
//     (pitch, squash, fluff and lift; legs are not scaled or tilted with the body, so the body moves around the hip).
// "Inside" means within 90 percent of the body's radius (the body is an 8-sided solid, whose flat faces are at 92 percent).
void CheckAttach()
{
    var birds = new List<(string label, BirbShape shape)>();
    foreach (BodyKind b in Enum.GetValues<BodyKind>())
        foreach (LegKind l in Enum.GetValues<LegKind>())
            foreach (NeckKind n in Enum.GetValues<NeckKind>())
            {
                var p = Base(); p.Body = b; p.Legs = l; p.Neck = n;
                birds.Add(($"{b}/{l}/{n}", PartKit.Build(p, "")));
            }
    foreach (string key in RecipeFiles.List())
    {
        BirbRecipe? r = RecipeFiles.Load(key, out string? _);
        if (r == null) continue;
        birds.Add((r.Name, MiniRecipes.Build(r.Looks, r.Name)));
        foreach (var v in r.Variants) birds.Add((v.Name, MiniRecipes.Build(v.Over(r.Looks), v.Name)));
    }

    int legs = 0, failures = 0;
    float tightest = float.MaxValue;
    string tightestWhere = "";
    void Fail(string label, string what) { failures++; Console.WriteLine($"FAIL {label}: {what}"); }

    foreach ((string label, BirbShape shape) in birds)
    {
        BirbPart? body = shape.Find("Body");
        foreach (string side in new[] { "Left", "Right" })
        {
            BirbPart? leg = shape.Find($"{side} Leg"), foot = shape.Find($"{side} Foot");
            legs++;
            if (body == null || leg == null || foot == null) { Fail(label, $"{side} body, leg or foot is missing"); continue; }
            if (foot.Parent != leg.Name) Fail(label, $"{side} foot is parented to \"{foot.Parent}\", not its leg");
            if (leg.Scale.Y <= 0f) Fail(label, $"{side} leg has no length");

            Vector3 end = leg.Offset + Raymath.Vector3Transform(new Vector3(0f, 2f * leg.Scale.Y, 0f), Raymath.MatrixRotateXYZ(leg.Rotation * Raylib.DEG2RAD));
            float gap = Vector3.Distance(end, foot.Offset);
            if (gap > 1e-3f) Fail(label, $"{side} foot is {gap:0.0000} away from the end of its leg");

            // The hip against the moved body: bring the hip into the body's own frame and test it against the body's shape
            Vector3 j = body.Offset, size = body.Scale;
            // The ranges are the animator's own limits (BirbAnimator.cs: pitch -8 to 30 plus 6 for a preen, squash -0.2 to +0.08
            // with rain and roost on top, fluff up to about 0.13, lift 0.02), padded so a future tweak has room
            for (float pitch = -12f; pitch <= 38f; pitch += 2f)
            for (float squash = -0.3f; squash <= 0.12f; squash += 0.03f)
            foreach (float fluff in new[] { 0f, 0.13f, 0.25f })
            foreach (float lift in new[] { -0.03f, 0.03f })
            {
                float tall = (1f + squash) * (1f + fluff), wide = (1f - squash * 0.5f) * (1f + fluff);
                Matrix4x4 turn = Raymath.MatrixMultiply(Raymath.MatrixScale(wide, tall, wide), Raymath.MatrixRotateX(pitch * Raylib.DEG2RAD));
                Matrix4x4 moved = Raymath.MatrixMultiply(Raymath.MatrixMultiply(Raymath.MatrixTranslate(-j.X, -j.Y, -j.Z), turn), Raymath.MatrixTranslate(j.X, j.Y + lift, j.Z));
                Vector3 p = Raymath.Vector3Transform(leg.Offset, Raymath.MatrixInvert(moved));
                float u = p.Z / size.Z;
                float margin = 0.9f * ShapeMesh.BodyRadius(u) - MathF.Sqrt((p.X / size.X) * (p.X / size.X) + (p.Y / size.Y) * (p.Y / size.Y));
                if (MathF.Abs(u) >= 1f) margin = -1f;
                if (margin < tightest) { tightest = margin; tightestWhere = $"{label}, {side}, pitch {pitch}, squash {squash:0.00}, fluff {fluff}, lift {lift}"; }
                if (margin < 0f)
                {
                    Fail(label, $"{side} hip leaves the body at pitch {pitch}, squash {squash:0.00}, fluff {fluff}, lift {lift}");
                    goto nextLeg;
                }
            }
            nextLeg:;
        }
    }
    Console.WriteLine($"attach: {birds.Count} birds, {legs} legs checked, {failures} failures, tightest hip margin {tightest:0.000} of the body's radius ({tightestWhere})");
}

void RenderSheet(string name, List<(string label, BirbShape shape, Vector3 view, bool fly)> cells)
{
    int cols = Math.Min(6, cells.Count);
    int rows = (cells.Count + cols - 1) / cols;
    Image sheet = Raylib.GenImageColor(cols * CellW, rows * CellH, new Color(28, 30, 36, 255));
    float reach = 0f;
    foreach (var c in cells) { BoundingBox b = c.shape.GetBounds(); reach = MathF.Max(reach, (b.Max - b.Min).Length()); }

    for (int i = 0; i < cells.Count; i++)
    {
        var (label, shape, view, fly) = cells[i];
        BoundingBox b = shape.GetBounds();
        Vector3 lifted = new(0, -b.Min.Y, 0);
        Vector3 middle = (b.Min + b.Max) / 2f + lifted;
        middle.Y *= 1f - Lower;    // BIRB_LOWER (0 to 1) looks lower down, toward the feet
        Camera3D cam = new()
        {
            Target = middle, Position = middle + Vector3.Normalize(view) * reach * 1.45f * Zoom,
            Up = MathF.Abs(view.Y) > 0.9f ? new Vector3(0, 0, 1) : Vector3.UnitY, FovY = 32f, Projection = CameraProjection.Perspective,
        };
        Raylib.BeginTextureMode(cell);
        Raylib.ClearBackground(new Color(40, 44, 52, 255));
        Raylib.BeginMode3D(cam);
        Raylib.DrawGrid(10, 0.5f);
        DrawShape(shape, lifted, fly);
        Raylib.EndMode3D();
        Raylib.EndTextureMode();

        Image img = Raylib.LoadImageFromTexture(cell.Texture);
        Raylib.ImageFlipVertical(ref img);
        Raylib.ImageDraw(ref sheet, img, new Rectangle(0, 0, CellW, CellH), new Rectangle((i % cols) * CellW, (i / cols) * CellH, CellW, CellH), Color.White);
        Raylib.UnloadImage(img);
        Raylib.ImageDrawText(ref sheet, label, (i % cols) * CellW + 6, (i / cols) * CellH + 6, 16, Color.RayWhite);
    }
    string file = Path.GetFullPath(Path.Combine(outDir, name + ".png"));
    Raylib.ExportImage(sheet, file);
    Raylib.UnloadImage(sheet);
    Console.WriteLine(file);
}

void DrawShape(BirbShape shape, Vector3 at, bool fly)
{
    foreach (BirbPart part in shape.Parts)
    {
        Model model = glbModels.TryGetValue(part.Mesh, out Model glb) ? glb
            : part.Mesh == "cone" ? cone : part.Mesh == "cube" ? cube
            : part.Mesh == ShapeMesh.BodyName ? bodyEgg : part.Mesh == ShapeMesh.HeadName ? headEgg
            : bladeModels.TryGetValue(part.Mesh, out Model blade) ? blade : sphere;
        // The cone and the shaped meshes already have their bottom on the joint; the ball and cube are lifted
        bool needsLift = !glbModels.ContainsKey(part.Mesh) && (part.Mesh == "sphere" || part.Mesh == "cube");
        Matrix4x4 baseM = needsLift ? lift : Matrix4x4.Identity;
        Matrix4x4 rest = Raymath.MatrixMultiply(baseM, part.LocalMatrix());
        Matrix4x4 motion = fly ? Total(shape, part, 0) : Matrix4x4.Identity;
        model.Transform = Raymath.MatrixMultiply(Raymath.MatrixMultiply(rest, motion), Raymath.MatrixTranslate(at.X, at.Y, at.Z));
        Raylib.DrawModel(model, Vector3.Zero, 1f, part.Color);
    }
}

// Fly pose only: wings spread 80 and raised 30, legs tucked. Same math as BirbAnimator.PartMotion.
Matrix4x4 Total(BirbShape shape, BirbPart part, int depth)
{
    Matrix4x4 m = Motion(part);
    if (part.Parent == null || depth > 20) return m;
    BirbPart? parent = shape.Find(part.Parent);
    return parent == null ? m : Raymath.MatrixMultiply(m, Total(shape, parent, depth + 1));
}
Matrix4x4 Motion(BirbPart part)
{
    Matrix4x4 turn;
    switch (part.Role)
    {
        case PartRole.Wing:
            turn = Raymath.MatrixMultiply(Raymath.MatrixRotateY(-80f * part.Side * Raylib.DEG2RAD), Raymath.MatrixRotateZ(30f * part.Side * Raylib.DEG2RAD)); break;
        case PartRole.Leg: turn = Raymath.MatrixRotateX(70f * Raylib.DEG2RAD); break;
        default: return Matrix4x4.Identity;
    }
    Vector3 j = part.Offset;
    return Raymath.MatrixMultiply(Raymath.MatrixMultiply(Raymath.MatrixTranslate(-j.X, -j.Y, -j.Z), turn), Raymath.MatrixTranslate(j.X, j.Y, j.Z));
}

// "Label | Body=Plump Head=Small ... Markings=Cap:#hex,Bib Colors=Body:#hex,Wing:#hex"
(string, KitPlan) ParsePlan(string line)
{
    string[] halves = line.Split('|');
    KitPlan p = Base();
    foreach (string pair in halves[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
        string[] kv = pair.Split('=');
        switch (kv[0])
        {
            case "Body": p.Body = Enum.Parse<BodyKind>(kv[1]); break;
            case "Head": p.Head = Enum.Parse<HeadKind>(kv[1]); break;
            case "Neck": p.Neck = Enum.Parse<NeckKind>(kv[1]); break;
            case "Beak": p.Beak = Enum.Parse<BeakKind>(kv[1]); break;
            case "Crest": p.Crest = Enum.Parse<CrestKind>(kv[1]); break;
            case "Wings": p.Wings = Enum.Parse<WingKind>(kv[1]); break;
            case "Tail": p.Tail = Enum.Parse<TailKind>(kv[1]); break;
            case "Legs": p.Legs = Enum.Parse<LegKind>(kv[1]); break;
            case "Markings":
                foreach (string m in kv[1].Split(','))
                {
                    string[] mc = m.Split(':');
                    p.Markings.Add(new KitMarking(Enum.Parse<MarkingKind>(mc[0]), mc.Length > 1 ? Hex(mc[1]) : Color.White));
                }
                break;
            case "Colors":
                foreach (string m in kv[1].Split(','))
                {
                    string[] mc = m.Split(':'); Color c = Hex(mc[1]);
                    switch (mc[0])
                    {
                        case "Body": p.Colors.Body = c; break; case "Head": p.Colors.Head = c; break; case "Wing": p.Colors.Wing = c; break;
                        case "Tail": p.Colors.Tail = c; break; case "Crest": p.Colors.Crest = c; break; case "Beak": p.Colors.Beak = c; break; case "Legs": p.Colors.Legs = c; break;
                    }
                }
                break;
        }
    }
    return (halves[0].Trim(), p);
}
Color Hex(string s) { s = s.TrimStart('#'); return new Color(Convert.ToInt32(s[..2], 16), Convert.ToInt32(s[2..4], 16), Convert.ToInt32(s[4..6], 16), 255); }

// Stand-in for the game's PartLibrary: the primitive names and their boxes.
public static class PartLibrary
{
    public const string Sphere = "sphere";
    public const string Cone = "cone";
    public const string Cube = "cube";
    public static BoundingBox GetBounds(string name) => new(new Vector3(-1, 0, -1), new Vector3(1, 2, 1));
}
