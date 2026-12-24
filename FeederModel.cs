using System.Numerics;
using Raylib_cs;

// Draws the feeders: the Blender models in resources/feeders (tools/blender/make_feeders.py) with hologram.fs built with
// FEEDERS, which paints the wood, the ports' color and every single seed. Used in the bird world, in the store, and for the
// see-through feeder that follows the mouse while placing one. Nothing in here changes the simulation.
// Sizes are world units; scale turns them into scene units (the view's zoom in the world, SeedStore.FeederShopScale in the store).
public class FeederModel
{
    private const string Folder = "feeders";

    // THE TUBE'S LOOKS: the model (each has its own port shape) and the paint of its cap, dish, ports and perch ends.
    // Feeder.Look picks one by number, so changing their order changes the tubes in saved gardens.
    private static readonly (string Model, Vector3 Paint)[] Tubes =
    {
        ("tube_drop", new(0.07f, 0.27f, 0.38f)),     // blue, tear-shaped ports
        ("tube_arch", new(0.45f, 0.09f, 0.07f)),     // barn red, little arched doors with an awning
        ("tube_petal", new(0.58f, 0.37f, 0.06f)),    // gold, ports like a flower
    };
    public static int TubeLooks => Tubes.Length;

    // THE TRAY'S SEED BED: a layer of seed that widens and thickens as the tray fills, level with the rim when full,
    // so its level reads from any side. Loose grains lie on top (SeedDrawing).
    private const float TrayFloor = 0.209f, TrayInside = 0.6f, TrayRim = 0.034f;
    public static float TrayBedHeight(float fill) => TrayRim * Math.Clamp(fill, 0f, 1f);
    public static float TrayBedSide(float fill) => TrayInside * MathF.Sqrt(Math.Clamp(fill, 0f, 1f));

    private const float TubeFloor = 0.56f, TubeTall = 0.38f, SeedTall = 0.37f, SeedRadius = 0.081f, GlassRadius = 0.0865f;
    private const float GlassAlpha = 0.3f;
    private const int MostSeeds = 6;    // stripes at once; the shader's lists are this long

    private enum Part { Frame, TraySeed, TubeSeed, Glass }    // hologram.fs, FEEDERS

    private readonly Dictionary<string, Model> models = new();
    private Shader shader;
    private int locPart, locPaint, locPaler, locSeedCount, locSeedColors, locSeedTops, locSeedSize;
    private int locBoxYaw, locLampPos, locLampColor, locLampReach;
    private readonly Vector3[] seedColors = new Vector3[MostSeeds];
    private readonly float[] seedTops = new float[MostSeeds];

    public void Load(Shader feederShader)
    {
        shader = feederShader;
        locPart = Raylib.GetShaderLocation(shader, "part");
        locPaint = Raylib.GetShaderLocation(shader, "paint");
        locPaler = Raylib.GetShaderLocation(shader, "paler");
        locSeedCount = Raylib.GetShaderLocation(shader, "seedCount");
        locSeedColors = Raylib.GetShaderLocation(shader, "seedColors");
        locSeedTops = Raylib.GetShaderLocation(shader, "seedTops");
        locSeedSize = Raylib.GetShaderLocation(shader, "seedSize");
        locBoxYaw = Raylib.GetShaderLocation(shader, "boxYaw");
        locLampPos = Raylib.GetShaderLocation(shader, "lampPos");
        locLampColor = Raylib.GetShaderLocation(shader, "lampColor");
        locLampReach = Raylib.GetShaderLocation(shader, "lampReach");
        foreach (string name in Tubes.Select(tube => tube.Model).Concat(new[] { "tray", "tray_seed", "tube_seed", "tube_glass" }))
        {
            string file = Assets.PathTo(Path.Combine(Folder, name + ".glb"));
            if (!File.Exists(file)) EventLog.Add($"Feeder model {name}.glb is missing from resources/{Folder}; that part is drawn as a box.");
            Model model = File.Exists(file) ? Raylib.LoadModel(file) : Raylib.LoadModelFromMesh(Raylib.GenMeshCube(0.1f, 0.1f, 0.1f));
            for (int i = 0; i < model.MaterialCount; i++) Raylib.SetMaterialShader(ref model, i, ref shader);
            models[name] = model;
        }
    }

    public void Unload()
    {
        foreach (Model model in models.Values) Raylib.UnloadModel(model);
        models.Clear();
    }

    // The store has its own turn and its own lamp. The caller puts the birds' uniforms back afterward (HologramRenderer).
    public void SetStoreLight(float yaw, Vector3 lampPos, Vector3 lampColor, float lampReach)
    {
        Raylib.SetShaderValue(shader, locBoxYaw, yaw, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(shader, locLampPos, lampPos, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampColor, lampColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampReach, lampReach, ShaderUniformDataType.Float);
    }

    // basePos: the middle of the feeder's foot, in the scene. look: which of the Tubes (a tray has only one).
    // fill: 0 empty to 1 full. seeds: what is inside, bottom first, each a color and its share (adding up to 1): stripes in
    // the tube, mixed in the tray. tint is multiplied onto every part; lighten moves every part toward white (hovered).
    public void Draw(Vector3 basePos, float scale, float yawDegrees, FeederStyle style, int look, float fill,
                     IReadOnlyList<(Color Color, float Share)> seeds, Color tint, float lighten = 0f)
    {
        (string tube, Vector3 paint) = Tubes[Math.Clamp(look, 0, Tubes.Length - 1)];
        Raylib.SetShaderValue(shader, locPaint, paint, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locPaler, lighten, ShaderUniformDataType.Float);
        bool hasSeed = fill > 0.001f && SetSeeds(seeds);

        if (style == FeederStyle.Tray)
        {
            Draw("tray", Part.Frame, 0f, Vector3.One, tint);
            float side = TrayBedSide(fill);
            if (hasSeed) Draw("tray_seed", Part.TraySeed, TrayFloor, new Vector3(side, TrayBedHeight(fill), side), tint);
        }
        else
        {
            // The seed is drawn before the clear tube so it shows through
            Draw(tube, Part.Frame, 0f, Vector3.One, tint);
            if (hasSeed) Draw("tube_seed", Part.TubeSeed, TubeFloor, new Vector3(SeedRadius, SeedTall * fill, SeedRadius), tint);
            Draw("tube_glass", Part.Glass, TubeFloor, new Vector3(GlassRadius, TubeTall, GlassRadius), new Color(tint.R, tint.G, tint.B, (byte)(tint.A * GlassAlpha)));
        }

        void Draw(string name, Part part, float up, Vector3 size, Color color)
        {
            Raylib.SetShaderValue(shader, locPart, (int)part, ShaderUniformDataType.Int);
            Raylib.SetShaderValue(shader, locSeedSize, size, ShaderUniformDataType.Vec3);
            Raylib.DrawModelEx(models[name], basePos + new Vector3(0f, up * scale, 0f), Vector3.UnitY, yawDegrees, size * scale, color);
            DrawStats.CountModel();
        }
    }

    // A round clear thing in the same glass as the tube, spun from a side profile (LatheMesh): the store's jars.
    // Draw it after what stands inside and behind it. The caller unloads the model.
    public Model MakeGlass(Vector2[] profile, int segments) => LatheMesh.Build(profile, segments, shader);

    public void DrawGlass(Model glass, Vector3 basePos, float scale, float yawDegrees, float lighten)
    {
        Raylib.SetShaderValue(shader, locPart, (int)Part.Glass, ShaderUniformDataType.Int);
        Raylib.SetShaderValue(shader, locPaler, lighten, ShaderUniformDataType.Float);
        Raylib.DrawModelEx(glass, basePos, Vector3.UnitY, yawDegrees, new Vector3(scale), new Color(255, 255, 255, (int)(255 * GlassAlpha)));
        DrawStats.CountModel();
    }

    // Hands the shader the seeds' colors and where each one's share ends, counted from the bottom. False if there are none.
    private bool SetSeeds(IReadOnlyList<(Color Color, float Share)> seeds)
    {
        int count = Math.Min(seeds.Count, MostSeeds);
        if (count == 0) return false;
        float top = 0f;
        for (int i = 0; i < count; i++)
        {
            seedColors[i] = new Vector3(seeds[i].Color.R, seeds[i].Color.G, seeds[i].Color.B) / 255f;
            top += seeds[i].Share;
            seedTops[i] = top;
        }
        Raylib.SetShaderValue(shader, locSeedCount, count, ShaderUniformDataType.Int);
        Raylib.SetShaderValueV(shader, locSeedColors, seedColors, ShaderUniformDataType.Vec3, count);
        Raylib.SetShaderValueV(shader, locSeedTops, seedTops, ShaderUniformDataType.Float, count);
        return true;
    }
}
