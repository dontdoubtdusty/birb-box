using System.Numerics;
using Raylib_cs;

// Geometry checker for PartKit. Renders sheets of birbs to PNG in ./out.
// Usage (from tools/BirbCheck): dotnet run -- <sheet> [...]   sheets: slots, markings, fly, recipes, plans (reads plans.txt), one (env BIRB_KEY=<recipe key>, BIRB_ZOOM=<camera distance share>)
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
Matrix4x4 lift = Raymath.MatrixTranslate(0, 1, 0);

float Zoom = float.Parse(Environment.GetEnvironmentVariable("BIRB_ZOOM") ?? "1");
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
        Model model = part.Mesh == "cone" ? cone : part.Mesh == "cube" ? cube : sphere;
        Matrix4x4 baseM = part.Mesh == "cone" ? Matrix4x4.Identity : lift;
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
