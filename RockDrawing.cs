using System.Numerics;
using Raylib_cs;

// The rocks, as part of WorldDrawer: the Blender models in resources/rocks (tools/blender/make_rocks.py), drawn with
// hologram.fs built with ROCKS, which paints the stone, moss and lichen. Which model a rock is comes from RockShape.
// Its stone, how much moss and lichen it has and the lichen's color come from its Look, so it always looks the same.
public partial class WorldDrawer
{
    private const string RockFolder = "rocks";

    // Each stone's two tones: gray granite, tan sandstone, blue-gray slate, warm brown-gray
    private static readonly (Color First, Color Second)[] Stones =
    {
        (new(112, 104, 94, 255), new(82, 77, 73, 255)), (new(132, 108, 80, 255), new(100, 80, 62, 255)),
        (new(86, 88, 98, 255), new(62, 64, 76, 255)), (new(103, 88, 74, 255), new(76, 64, 55, 255)),
    };
    private static readonly Color[] Lichens = { new(146, 88, 44, 255), new(142, 120, 52, 255), new(120, 128, 96, 255) };    // orange, yellow, gray-green

    private readonly Dictionary<string, Model> rockModels = new();
    private Shader rockShader;
    private int locStoneB, locMoss, locLichen, locLichenColor;

    // Loads every shape. A missing file is said in the log, and its rocks are drawn as plain balls.
    private void LoadRocks(Shader rock)
    {
        rockShader = rock;
        locStoneB = Raylib.GetShaderLocation(rock, "stoneB");
        locMoss = Raylib.GetShaderLocation(rock, "moss");
        locLichen = Raylib.GetShaderLocation(rock, "lichen");
        locLichenColor = Raylib.GetShaderLocation(rock, "lichenColor");
        foreach (RockShape shape in RockShape.All)
        {
            string file = Assets.PathTo(Path.Combine(RockFolder, shape.Name + ".glb"));
            bool found = File.Exists(file);
            if (!found) EventLog.Add($"Rock model {shape.Name}.glb is missing from resources/{RockFolder}; using a plain shape instead.");
            Model model = found ? Raylib.LoadModel(file) : Raylib.LoadModelFromMesh(Raylib.GenMeshSphere(0.8f, 8, 12));
            Shader shader = found ? rock : holoShader;    // the plain ball has none of the masks the rock shader reads
            for (int i = 0; i < model.MaterialCount; i++) Raylib.SetMaterialShader(ref model, i, ref shader);
            rockModels[shape.Name] = model;
        }
    }

    private void UnloadRocks()
    {
        foreach (Model model in rockModels.Values) Raylib.UnloadModel(model);
        rockModels.Clear();
    }

    private void DrawRocks(ViewWindow view)
    {
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            if (view.IsShown(rock.Position, rock.Radius + 0.5f)) DrawStone(view, rock.Shape, rock.Position, rock.Radius, rock.Turn, rock.Look);
        }
    }

    // One rock of this shape and look standing at a world position.
    private void DrawStone(ViewWindow view, RockShape shape, Vector3 position, float radius, float turn, int look)
    {
        (Color first, Color second) = Stones[(int)(Rng.Fixed(look, 4, 1, 0) * Stones.Length) % Stones.Length];
        Color lichen = Lichens[(int)(Rng.Fixed(look, 4, 4, 0) * Lichens.Length) % Lichens.Length];
        Raylib.SetShaderValue(rockShader, locStoneB, new Vector3(second.R, second.G, second.B) / 255f, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(rockShader, locMoss, Rng.Fixed(look, 4, 2, 0), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(rockShader, locLichen, Rng.Fixed(look, 4, 3, 0), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(rockShader, locLichenColor, new Vector3(lichen.R, lichen.G, lichen.B) / 255f, ShaderUniformDataType.Vec3);
        Raylib.DrawModelEx(rockModels[shape.Name], view.BoxToScene(view.ToLocal(position)), Vector3.UnitY,
                           turn * 180f / MathF.PI + view.YawDegrees, Vector3.One * radius * view.Zoom, first);
        DrawStats.CountModel();
    }

    // An old save's spring: a loose ring of small stones round the stream's head, open on the downstream side where the water leaves.
    // Pure decoration (birds walk through them); where they lie comes from the spring's position, so they never move.
    private const int SpringStones = 6;
    private const float SpringStoneRing = 0.95f;    // how far from the spring's middle the stones lie
    private void DrawSpringStones(ViewWindow view)
    {
        // Only an old save's stream has a spring; a 5.32 creek flows in from the fog
        if (Pool.Current is not Pool pool || pool.Spring is not Vector2 spring) return;

        if (!view.IsShown(new Vector3(spring.X, 0f, spring.Y), SpringStoneRing + 1f)) return;
        Vector2 downstream = Vector2.Normalize(pool.Stream[1].Spot - spring);
        float open = MathF.Atan2(downstream.Y, downstream.X);    // the gap in the ring points this way
        int look = (int)(spring.X * 73f + spring.Y * 31f);
        RockShape round = RockShape.All.First(shape => shape.Name == "round_a");

        for (int i = 0; i < SpringStones; i++)
        {
            const float Gap = 0.8f;    // half-angle left open, in radians
            float angle = open + Gap + (MathF.Tau - 2f * Gap) * (i + 0.5f) / SpringStones + (Rng.Fixed(look, 3, i, 0) - 0.5f) * 0.3f;
            float ring = SpringStoneRing * (0.9f + 0.25f * Rng.Fixed(look, 3, i, 1));
            float x = spring.X + MathF.Cos(angle) * ring, z = spring.Y + MathF.Sin(angle) * ring;
            float radius = 0.14f + 0.1f * Rng.Fixed(look, 3, i, 2);
            DrawStone(view, round, new Vector3(x, Terrain.SurfaceAt(x, z), z), radius, Rng.Fixed(look, 3, i, 4) * MathF.Tau, look + i);
        }
    }
}
