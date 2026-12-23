using System.Numerics;
using System.Reflection;
using BirbEngine;
using Raylib_cs;

// A picture sheet of the storybook birds: every BirdSculpt in BirdSculpt.cs, one row each, drawn by the game's own
// BirdSculptDrawing, bird.vs and hologram.fs. A new look shows up here on its own, before any species wears it.
// Writes out/sculpt.png; the sheet from the run before is kept as out/sculpt-before.png to compare with (Birb Engine's ModelSheet).
// The light is set here and there is no glow pass, so colors come out a little calmer than in the game: check those there.
public static class SculptSheet
{
    private static readonly (string name, Vector3 from, BirbMotion motion)[] views =
    {
        ("three-quarter", new(0.9f, 0.25f, 1f), default),
        ("side", new(1f, 0.08f, 0f), default),
        ("front", new(0f, 0.1f, 1f), default),
        ("back", new(0.6f, 0.5f, -1f), default),
        ("head turned", new(0.3f, 0.15f, 1f), new BirbMotion { HeadYaw = 60f, HeadTilt = 12f }),
        ("wings open", new(0.5f, 0.8f, 1f), new BirbMotion { WingSpread = 80f, WingFlap = 10f, LegTuck = 55f }),
        ("peck", new(1f, 0.15f, 0.5f), new BirbMotion { BodyPitch = 33f, HeadPitch = 56f, TailPitch = 8f }),
        ("asleep", new(0.9f, 0.25f, 1f), new BirbMotion { EyeClose = 1f, Fluff = 0.12f }),
    };

    public static void Render(string outDir)
    {
        string only = Environment.GetEnvironmentVariable("BIRB_SCULPT") ?? "";
        var looks = typeof(BirdSculpt).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(BirdSculpt) && f.Name.Contains(only, StringComparison.OrdinalIgnoreCase))
            .Select(f => (f.Name, Look: (BirdSculpt)f.GetValue(null)!)).ToList();
        if (looks.Count == 0) { Console.WriteLine($"No storybook bird called {only}"); return; }

        string code = File.ReadAllText(Assets.PathTo("shaders/hologram.fs")).Replace("#version 330", "#version 330\n#define STORYBOOK");
        Shader shader = Raylib.LoadShaderFromMemory(File.ReadAllText(Assets.PathTo("shaders/bird.vs")), code);
        SetLight(shader, Environment.GetEnvironmentVariable("BIRB_LIGHT") ?? "day");
        BirdSculptDrawing.Load(shader);

        using ModelSheet sheet = new(views.Select(v => (v.name, v.from)).ToArray())
        {
            Target = new(0f, 0.15f, -0.25f), Distance = 10.2f, Background = new(24, 40, 46, 255),
        };
        foreach (var (name, look) in looks)
            sheet.Row(name, (camera, view) =>
            {
                Set(shader, "viewPos", camera.Position);
                BirdSculptDrawing.Draw(look, Matrix4x4.Identity, -1.09f, Color.White, views[view].motion);
            });
        Console.WriteLine(sheet.Save(Path.Combine(outDir, "sculpt.png")));
        BirdSculptDrawing.Unload();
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
        Set(shader, "shadeColor", sunset ? new(0.75f, 0.68f, 1f) : Vector3.One);
    }

    private static void Set(Shader shader, string name, Vector3 value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Vec3);
}
