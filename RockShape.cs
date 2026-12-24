using System.Numerics;
using System.Text.Json;

// The shapes a rock can have, and what the simulation needs to know of each: how high its top is anywhere, and where a bird
// can sit. Read from resources/rocks/rocks.json, which tools/blender/make_rocks.py writes along with the models.
// Everything here is in rock radii: the footprint is a circle of 1 around the middle. The drawing is in RockDrawing.cs.
public class RockShape
{
    // TUNING
    private const float BigFrom = 0.7f;            // rocks at least this wide (radius) take a shape from Big, others from Small
    private const float PerchHigh = 0.8f;          // birds sit on the parts at least this share of the way up...
    private const float PerchLevel = 0.7f;         // ...that rise at most this much per step sideways...
    private const float PerchEdge = 0.8f;          // ...and lie this near the middle

    // A rock's look picks from these by number, so changing a list changes rocks in saved gardens
    private static readonly string[] Big = { "round_a", "round_b", "blocky_a", "blocky_b", "tall_a", "tall_b" };
    private static readonly string[] Small = { "round_a", "blocky_a", "cluster_a", "cluster_b", "cluster_a", "cluster_b", "tall_a", "round_b" };

    private static readonly Dictionary<string, RockShape> all = Load();
    public static IEnumerable<RockShape> All => all.Values;

    public string Name { get; private init; } = "";    // the model's file name, without .glb
    public float Top { get; private init; }
    public Vector2[] Perches { get; private init; } = Array.Empty<Vector2>();    // places to sit, never empty
    public bool OneBird => Name.StartsWith("tall") || Name.StartsWith("cluster");    // too narrow on top to share

    private readonly float[] heights;
    private readonly int cells;                    // corners of the height map each way...
    private readonly float reach;                  // ...over a square from -reach to reach

    private RockShape(string name, float[] heights, int cells, float reach)
    {
        this.heights = heights;
        this.cells = cells;
        this.reach = reach;
        Name = name;
        Top = heights.Max();
        List<Vector2> level = new();
        for (int i = 0; i < heights.Length; i++)
            if (IsPerch(CornerAt(i))) level.Add(CornerAt(i));
        if (level.Count == 0) level.Add(CornerAt(Array.IndexOf(heights, Top)));
        Perches = level.ToArray();
    }

    public static bool IsBig(float radius) => radius >= BigFrom;

    // The shape a rock of this size and look has.
    public static RockShape For(float radius, int look)
    {
        string[] pick = IsBig(radius) ? Big : Small;
        return all[pick[(int)(Rng.Fixed(look, 4, 0, 0) * pick.Length) % pick.Length]];
    }

    // The height of the top at a spot, 0 beside the stone.
    public float HeightAt(Vector2 spot)
    {
        float x = (spot.X + reach) / (2f * reach) * (cells - 1), z = (spot.Y + reach) / (2f * reach) * (cells - 1);
        if (x < 0f || z < 0f || x >= cells - 1 || z >= cells - 1) return 0f;
        int i = (int)z * cells + (int)x;
        float fx = x - (int)x, fz = z - (int)z;
        return float.Lerp(float.Lerp(heights[i], heights[i + 1], fx), float.Lerp(heights[i + cells], heights[i + cells + 1], fx), fz);
    }

    // Whether a bird can sit here: high up, fairly level, not out at the edge.
    public bool IsPerch(Vector2 spot)
    {
        const float Step = 0.08f;
        if (spot.Length() > PerchEdge || HeightAt(spot) < Top * PerchHigh) return false;
        float across = HeightAt(spot + new Vector2(Step, 0f)) - HeightAt(spot - new Vector2(Step, 0f));
        float along = HeightAt(spot + new Vector2(0f, Step)) - HeightAt(spot - new Vector2(0f, Step));
        return new Vector2(across, along).Length() / (2f * Step) <= PerchLevel;
    }

    private Vector2 CornerAt(int i) => new Vector2(i % cells, i / cells) * (2f * reach / (cells - 1)) - new Vector2(reach);

    // rocks.json: every shape's height map, row by row, in thousandths
    private class RockFile
    {
        public int cells { get; set; }
        public float reach { get; set; }
        public Dictionary<string, float[]> heights { get; set; } = new();
    }

    private static Dictionary<string, RockShape> Load()
    {
        RockFile file = JsonSerializer.Deserialize<RockFile>(File.ReadAllText(Assets.PathTo("rocks/rocks.json")))!;
        return file.heights.ToDictionary(shape => shape.Key, shape => new RockShape(shape.Key, shape.Value.Select(h => h / 1000f).ToArray(), file.cells, file.reach));
    }
}
