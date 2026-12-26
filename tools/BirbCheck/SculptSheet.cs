using System.Numerics;
using System.Reflection;
using BirbEngine;
using Raylib_cs;
using static SheetTools;

// Picture sheets of the storybook birds, drawn by the game's own BirdSculptDrawing, bird.vs and hologram.fs.
// Plain "sculpt" makes the overview, out/sculpt.png: every BirdSculpt in BirdSculpt.cs, one row each (Birb Engine's ModelSheet).
// It is for comparing the birds; each is too small there to judge. With BIRB_SCULPT (part of a look's name, or all) it makes
// close-ups instead, five sheets per bird:
//   sculpt-<look>.png          the eight views, large        sculpt-<look>-clay.png     the same in plain clay, to judge the shape
//   sculpt-<look>-details.png  the spots where flaws hid     sculpt-<look>-photos.png   approved photos beside the model (PhotoPairs.cs)
//   sculpt-<look>-eyes.png     the eyes up close: looked at from around, by the way the head turns, and partway through a blink
// BIRB_SHEETS picks some of them (views, details, eyes, photos, clay; a comma between), which is much quicker.
// The sheet from the run before is kept as <name>-before.png. The light is set here and there is no glow pass, so colors
// come out a little calmer than in the game: check those there.
public static class SculptSheet
{
    private const float Bottom = -1.09f;    // where the feet stand

    // target and distance are for the close-up sheets
    private record View(string Name, Vector3 From, BirbMotion Motion, Vector3 Target, float Distance);

    private static readonly BirbMotion Flying = new() { WingSpread = 80f, WingFlap = 10f, LegTuck = 55f };
    private static readonly View[] views =
    {
        new("three-quarter", new(0.9f, 0.25f, 1f), default, new(0f, 0.2f, -0.35f), 8.6f),
        new("side", new(1f, 0.08f, 0f), default, new(0f, 0.2f, -0.5f), 10.4f),
        new("front", new(0f, 0.1f, 1f), default, new(0f, 0.25f, 0f), 7.4f),
        new("back", new(0.6f, 0.5f, -1f), default, new(0f, 0f, -0.55f), 8.8f),
        new("head turned", new(0.3f, 0.15f, 1f), new() { HeadYaw = 60f, HeadTilt = 12f }, new(0f, 0.25f, 0f), 7.4f),
        new("wings open", new(0.5f, 0.8f, 1f), Flying, new(0f, 0.2f, -0.3f), 11.2f),
        new("peck", new(1f, 0.15f, 0.5f), new() { BodyPitch = 33f, HeadPitch = 56f, TailPitch = 8f }, new(0f, 0.35f, -0.3f), 13f),
        new("asleep", new(0.9f, 0.25f, 1f), new() { EyeClose = 1f, Fluff = 0.12f }, new(0f, 0.3f, -0.35f), 9.2f),
    };

    private static readonly View[] details =
    {
        new("far eye", new(0.95f, 0.1f, 0.85f), default, new(0f, 0.95f, 0.95f), 3.2f),
        new("far eye, from the front", new(0.35f, 0.15f, 1f), default, new(0f, 0.95f, 0.95f), 3.2f),
        new("asleep", new(0.9f, 0.2f, 0.8f), new() { EyeClose = 1f }, new(0f, 0.95f, 0.95f), 3.2f),
        new("wing shoulder", new(1f, 0.3f, 0.4f), default, new(0.6f, 0.15f, 0.2f), 3.2f),
        new("wing tips", new(0.75f, 0.7f, -0.8f), default, new(0f, 0.2f, -1.15f), 3.6f),
        new("wing tips, from above", new(0.05f, 1f, -0.5f), default, new(0f, 0.1f, -1.15f), 4.2f),
        new("tail end", new(0.6f, 0.6f, -0.8f), default, new(0f, -0.1f, -2.0f), 3.4f),
        new("tail end, from below", new(0.6f, -0.45f, -0.6f), default, new(0f, -0.1f, -2.0f), 3.4f),
    };

    private static readonly Vector3 HeadMiddle = new(0f, 0.92f, 0.95f), EyeSpot = new(0.27f, 0.91f, 1f);
    private static readonly View[] eyes =
    {
        new("side", new(1f, 0.1f, 0.25f), default, EyeSpot, 1.5f),
        new("three-quarter", new(0.9f, 0.15f, 1f), default, EyeSpot, 1.5f),
        new("front", new(0f, 0.1f, 1f), default, HeadMiddle, 3.2f),
        new("head turned to you", new(1f, 0.12f, 0.3f), new() { HeadYaw = 35f, HeadTilt = 10f }, HeadMiddle, 3.2f),
        new("head turned away", new(1f, 0.12f, 0.3f), new() { HeadYaw = -30f }, HeadMiddle, 3.2f),
        new("a third shut", new(1f, 0.1f, 0.5f), new() { EyeClose = 0.35f }, EyeSpot, 1.5f),
        new("nearly shut", new(1f, 0.1f, 0.5f), new() { EyeClose = 0.7f }, EyeSpot, 1.5f),
        new("shut", new(1f, 0.1f, 0.5f), new() { EyeClose = 1f }, EyeSpot, 1.5f),
    };

    // Everything one color but the eyes, lit softly from above with no hologram, so only the shape shows.
    private const string ClayCode = @"#version 330
in vec3 fragPosition; in vec3 fragNormal; uniform vec3 viewPos; uniform vec3 birdMain; out vec4 finalColor;
void main()
{
    vec3 n = normalize(fragNormal), eye = normalize(viewPos - fragPosition);
    if (dot(n, eye) < 0.0) n = -n;
    float sun = max(dot(n, normalize(vec3(0.45, 0.9, 0.5))), 0.0), sky = 0.5 + 0.5 * n.y;
    float shine = pow(max(dot(n, normalize(normalize(vec3(0.45, 0.9, 0.5)) + eye)), 0.0), 30.0);
    finalColor = vec4(birdMain * (0.30 + 0.25 * sky + 0.50 * sun) + 0.10 * shine, 1.0);
}";
    private static readonly Color IconTile = new(17, 24, 28, 255);
    private static readonly Color Clay = new(196, 184, 172, 255);

    public static bool Render(string outDir)
    {
        string only = Environment.GetEnvironmentVariable("BIRB_SCULPT") ?? "";
        string part = only.Equals("all", StringComparison.OrdinalIgnoreCase) ? "" : only;
        var looks = typeof(BirdSculpt).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(BirdSculpt) && f.Name.Contains(part, StringComparison.OrdinalIgnoreCase))
            .Select(f => (f.Name, Look: (BirdSculpt)f.GetValue(null)!)).ToList();
        if (looks.Count == 0) { Console.WriteLine($"No storybook bird called {only}"); return false; }

        string sheets = Environment.GetEnvironmentVariable("BIRB_SHEETS") ?? "";
        bool Wants(string sheet) => sheets == "" || sheets.Split(',').Contains(sheet);

        string birdCode = File.ReadAllText(Assets.PathTo("shaders/bird.vs"));
        string code = File.ReadAllText(Assets.PathTo("shaders/hologram.fs")).Replace("#version 330", "#version 330\n#define STORYBOOK");
        Shader shader = Raylib.LoadShaderFromMemory(birdCode, code);
        SetLight(shader, Environment.GetEnvironmentVariable("BIRB_LIGHT") ?? "day");

        BirdSculptDrawing.Load(shader);
        if (sheets == "icon") IconHead(outDir, looks[0].Look, shader);
        else if (only == "") Overview(outDir, looks, shader);
        else
            foreach (var (name, look) in looks)
            {
                if (Wants("views")) CloseUp(outDir, name, "", look, shader, views);
                if (Wants("details")) CloseUp(outDir, name, "-details", look, shader, details);
                if (Wants("eyes")) CloseUp(outDir, name, "-eyes", look, shader, eyes);
                if (Wants("photos")) Photos(outDir, name, look, shader);
            }
        BirdSculptDrawing.Unload();
        if (only == "" || sheets == "icon" || !Wants("clay")) return true;

        Shader clay = Raylib.LoadShaderFromMemory(birdCode, ClayCode);
        BirdSculptDrawing.Load(clay);
        foreach (var (name, look) in looks)
            CloseUp(outDir, name, "-clay", new BirdSculpt(look.Model, look.Frame, Clay, Clay, Clay, Clay, Clay, Clay, Clay), clay, views);
        BirdSculptDrawing.Unload();
        return true;
    }

    private static void Overview(string outDir, List<(string Name, BirdSculpt Look)> looks, Shader shader)
    {
        using ModelSheet sheet = new(views.Select(v => (v.Name, v.From)).ToArray())
        {
            Target = new(0f, 0.15f, -0.25f), Distance = 10.2f, Background = Background,
        };
        foreach (var (name, look) in looks)
            sheet.Row(name, (camera, view) => DrawBird(look, shader, camera, views[view].Motion));
        Console.WriteLine(sheet.Save(Path.Combine(outDir, "sculpt.png")));
    }

    // One bird from every view, four in a row. Says so if a bird touches the side of its picture.
    private static void CloseUp(string outDir, string name, string kind, BirdSculpt look, Shader shader, View[] from)
    {
        Image sheet = Blank(from.Length);
        for (int i = 0; i < from.Length; i++)
        {
            View view = from[i];
            Image picture = Picture(CellWidth, CellHeight, view.Target, view.From, view.Distance, camera => DrawBird(look, shader, camera, view.Motion));
            if (from == views && Box(picture) is var box && (box.X < 1 || box.Y < 1 || box.X + box.Width > CellWidth - 1 || box.Y + box.Height > CellHeight - 1))
                Console.WriteLine($"{name}{kind}: \"{view.Name}\" runs out of its picture");
            Place(ref sheet, ref picture, i, i == 0 ? $"{name}, {view.Name}" : view.Name);
        }
        Save(sheet, outDir, $"sculpt-{name}{kind}.png");
    }

    // The head for the app's icon (BIRB_SCULPT=EmberwingCock, BIRB_SHEETS=icon), on the icon tile's dark color.
    // tools/make_icon.py puts it in the frame and writes the icon files.
    private static void IconHead(string outDir, BirdSculpt look, Shader shader)
    {
        Image head = Picture(1024, 1024, new(0f, 0.78f, 0.62f), new(-0.85f, 0.10f, 0.62f), 5.0f, camera => DrawBird(look, shader, camera, new BirbMotion()), IconTile);
        Save(head, outDir, "icon-head.png");
    }

    // Each approved photo with the model beside it, seen from the same side in the same pose.
    private static void Photos(string outDir, string name, BirdSculpt look, Shader shader)
    {
        string folder = Path.GetFullPath(Path.Combine(Assets.ProjectFolder!, "..", "birb-references"));
        if (!PhotoPairs.ByLook.TryGetValue(name, out PhotoPair[]? pairs)) { Console.WriteLine($"{name}: no photos listed in PhotoPairs.cs"); return; }

        Image sheet = Blank(pairs.Length * 2);
        for (int i = 0; i < pairs.Length; i++)
        {
            PhotoPair pair = pairs[i];
            string file = Path.Combine(folder, pair.Photo);
            if (!File.Exists(file)) { Console.WriteLine($"{name}: {file} is missing"); continue; }
            Image photo = CroppedPhoto(outDir, file, pair.Crop);
            if (pair.Mirrored) Raylib.ImageFlipHorizontal(ref photo);

            // The model is drawn large and cut to its own outline, so it fills its cell as the bird fills the photo
            float a = pair.Around * Raylib.DEG2RAD, up = pair.Above * Raylib.DEG2RAD;
            Vector3 from = new(MathF.Sin(a) * MathF.Cos(up), MathF.Sin(up), MathF.Cos(a) * MathF.Cos(up));
            Image model = Picture(1400, 1400, pair.Head ? new(0f, 0.95f, 0.85f) : new(0f, 0.1f, -0.4f), from, pair.Head ? 3.8f : 11f, camera => DrawBird(look, shader, camera, pair.Motion));
            Raylib.ImageCrop(ref model, Box(model));

            string label = Path.GetFileNameWithoutExtension(pair.Photo) + (pair.Mirrored ? " (mirrored)" : "");
            Place(ref sheet, ref photo, i * 2, label);
            Place(ref sheet, ref model, i * 2 + 1, i == 0 ? name : "");
        }
        Save(sheet, outDir, $"sculpt-{name}-photos.png");
    }

    private static void DrawBird(BirdSculpt look, Shader shader, Camera3D camera, BirbMotion motion)
    {
        Set(shader, "viewPos", camera.Position);
        BirdSculptDrawing.Draw(look, Matrix4x4.Identity, Bottom, Color.White, motion);
    }

    // Roughly the game's midday, low sun or full night (DayLight.cs), far from the cube's walls and fog.
    private static void SetLight(Shader shader, string light)
    {
        bool night = light == "night", sunset = light == "sunset";
        foreach ((string name, float value) in new[]
        {
            ("holoHalfWidth", 7.2f), ("fogStart", 0.97f), ("reveal", 1f), ("cubeHeight", 7.2f), ("viewZoom", 1f), ("worldHalfSize", 50f),
            ("worldHalf", 60f), ("rimGlow", 0.45f), ("edgeWidth", 0.5f), ("golden", sunset ? 1f : 0f), ("nightLevel", night ? 1f : 0f),
        }) Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Float);

        Set(shader, "holoColor", new(0.36f, 0.86f, 0.82f));
        Set(shader, "hazeColor", new(0.2f, 0.5f, 0.5f));
        Set(shader, "lightDir", sunset ? new(0.9f, 0.35f, 0.4f) : new(0.45f, 0.9f, 0.5f));
        Set(shader, "ambientLight", night ? new(0.13f, 0.16f, 0.27f) : new(0.45f));
        Set(shader, "directLight", night ? new(0.12f, 0.15f, 0.22f) : sunset ? new(0.85f, 0.55f, 0.30f) : new(0.65f));
        Set(shader, "skyZenith", night ? new(0.02f, 0.04f, 0.12f) : sunset ? new(0.35f, 0.32f, 0.55f) : new(0.25f, 0.5f, 0.8f));
        Set(shader, "skyHorizon", night ? new(0.06f, 0.09f, 0.2f) : sunset ? new(1f, 0.55f, 0.35f) : new(0.7f, 0.85f, 0.92f));
        Set(shader, "shadeColor", sunset ? new(0.75f, 0.68f, 1f) : Vector3.One);
    }

    private static void Set(Shader shader, string name, Vector3 value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Vec3);
}
