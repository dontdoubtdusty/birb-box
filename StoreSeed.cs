using System.Numerics;
using Raylib_cs;

// The seed in the store: what fills the jars, lies in the open sacks and heaps up in the barrel, made of the seeds' own
// models (SeedMeshes.cs). The store's seed never moves, so each filling is built once at load as a single mesh (StoreMesh): a dark core
// with grains lying against its outside, leaving out whatever the core hides. Every jar of one seed is then one instanced
// draw with the grain shader (grain.vs), which takes each jar's color from its transform, like the garden's grains.
// StoreRenderer decides what stands where (Add) and calls Draw. Sizes here are store units (SeedStore.Scale).
public class StoreSeed
{
    // What a filling goes into
    public enum Place { Jar, Sack, Barrel }

    // THE GRAINS
    private const float GrainShare = 0.8f;          // their size next to the garden's, so a jar holds a good handful
    private const float ToStore = GrainShare / SeedStore.Scale;
    private const float WallCover = 1.25f;          // grains against the glass: how many times over they would cover it
    private const float HeapCover = 1.7f;           // and on top of a heap
    private const float HeapTilt = 0.45f;           // how far grains on a heap lean over (radians)
    private const float LeastShade = 0.82f;         // the darkest grain; the lightest is 1
    private static readonly Color Core = new Color(133, 133, 133, 255);    // the core's shade of the seed's color, seen in the gaps between grains
    private const int StoreGrains = -7310;          // stands in for a layer's number in Rng.Fixed, so every start gives the same grains

    // THE JAR'S SEED: inside the glass (StoreRenderer.JarGlass)
    private const float JarInside = 0.077f, JarFloor = 0.006f, JarLevel = 0.152f, JarMound = 0.014f;

    // THE HEAPS: how wide each way, how high in the middle, and the height of its foot
    private readonly record struct Heap(float Wide, float Deep, float High, float Foot);
    private static readonly Dictionary<Place, Heap> Heaps = new()
    {
        [Place.Sack] = new Heap(0.112f, 0.112f, 0.032f, 0.212f),    // just under the cuff (MarketStall.SackCuff)
        [Place.Barrel] = new Heap(0.172f, 0.172f, 0.04f, 0.498f),
    };

    private readonly Dictionary<(Place, SeedType), StoreBatch> fillings = new();

    // Builds every filling the store can need. The seed models must be loaded (WorldDrawer).
    public void Load(WorldDrawer seedModels)
    {
        foreach (SeedType seed in Seeds.All)
        {
            fillings[(Place.Jar, seed)] = BuildJar(seed, seedModels);
            fillings[(Place.Sack, seed)] = BuildHeap(seed, Heaps[Place.Sack], seedModels);
        }
        fillings[(Place.Barrel, SeedType.Corn)] = BuildHeap(SeedType.Corn, Heaps[Place.Barrel], seedModels);
    }

    public void Unload()
    {
        foreach (StoreBatch filling in fillings.Values) filling.Unload();
        fillings.Clear();
    }

    // Puts a filling in the thing standing at this spot, for this frame. turn (radians) shows another side of it, so jars in a row differ.
    public void Add(Place place, SeedType seed, SeedStore store, Vector3 position, Color color, float turn = 0f) =>
        fillings[(place, seed)].Add(store, position, color, turn);

    // Draws everything added since the last time, one draw per filling.
    public void Draw(Material material)
    {
        foreach (StoreBatch filling in fillings.Values) filling.Draw(material);
    }

    // ---------------- BUILDING ----------------

    // A jarful: rows of grains lying flat against the glass, any way round, and a low heap on top.
    private static StoreBatch BuildJar(SeedType seed, WorldDrawer models)
    {
        StoreMesh build = new StoreMesh();
        GrainLook look = Seeds.Get(seed).Grain;
        Vector3 size = look.Size * ToStore;
        float core = JarInside - size.Y * 0.75f;
        build.Lathe(Vector3.Zero, [new(core, JarFloor), new(core, JarLevel), new(core * 0.6f, JarLevel + JarMound * 0.64f), new(0f, JarLevel + JarMound)], 20, Core);

        float tall = JarLevel - JarFloor, across = MathF.Sqrt(size.X * size.Z);
        float wanted = WallCover * MathF.Tau * JarInside * tall / (size.X * size.Z * MathF.PI / 4f);
        int rows = Math.Max(1, (int)MathF.Round(tall / across * MathF.Sqrt(WallCover * 4f / MathF.PI)));
        int perRow = (int)MathF.Ceiling(wanted / rows);
        int g = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int i = 0; i < perRow; i++, g++)
            {
                float angle = (i + 0.5f * (row % 2) + 0.8f * (Roll(seed, g, 1) - 0.5f)) / perRow * MathF.Tau;
                float y = JarFloor + size.X * 0.5f + (row + 0.5f + 0.7f * (Roll(seed, g, 2) - 0.5f)) / rows * (tall - size.X * 0.5f);
                float reach = JarInside - size.Y * (0.5f + 0.35f * Roll(seed, g, 3));    // some lie a little deeper
                Quaternion turn = Quaternion.Concatenate(Quaternion.Concatenate(
                    Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, Roll(seed, g, 4) * MathF.Tau)),
                    Quaternion.CreateFromAxisAngle(Vector3.UnitY, -angle));
                Vector3 spot = new Vector3(MathF.Cos(angle) * reach, y, MathF.Sin(angle) * reach);
                build.Grain(models.SeedMesh(look.Shape(Roll(seed, g, 5))), size, turn, spot, ShadeOf(seed, g),
                            v => v.X * v.X + v.Z * v.Z < core * core && v.Y < JarLevel);
            }
        }
        float topRadius = JarInside - size.Z * 0.5f;
        HeapGrains(build, seed, look, size, new Heap(topRadius, topRadius, JarMound, JarLevel), models, g);
        return build.Finish();
    }

    private static StoreBatch BuildHeap(SeedType seed, Heap heap, WorldDrawer models)
    {
        StoreMesh build = new StoreMesh();
        GrainLook look = Seeds.Get(seed).Grain;
        Vector2[] dome = new Vector2[6];
        for (int i = 0; i < dome.Length; i++)
        {
            float out01 = 1f - i / (dome.Length - 1f);
            dome[i] = new Vector2(heap.Wide * out01, heap.Foot + heap.High * (1f - out01 * out01));
        }
        build.Lathe(Vector3.Zero, dome, 20, Core, heap.Deep / heap.Wide);
        HeapGrains(build, seed, look, look.Size * ToStore, heap, models, 0);
        return build.Finish();
    }

    // Grains spread evenly over a heap in a sunflower spiral, each nudged and turned its own way. first: the first grain's number.
    private static void HeapGrains(StoreMesh build, SeedType seed, GrainLook look, Vector3 size, Heap heap, WorldDrawer models, int first)
    {
        const float GoldenAngle = 2.39996f;
        int count = (int)MathF.Ceiling(HeapCover * heap.Wide * heap.Deep * 4f / (size.X * size.Z));
        for (int i = 0; i < count; i++)
        {
            int g = first + i;
            float out01 = MathF.Sqrt((i + Roll(seed, g, 1)) / count);
            float angle = i * GoldenAngle + 0.6f * Roll(seed, g, 2);
            Vector3 spot = new Vector3(MathF.Cos(angle) * out01 * heap.Wide,
                                       heap.Foot + heap.High * (1f - out01 * out01) + size.Y * (0.1f + 0.35f * Roll(seed, g, 3)),
                                       MathF.Sin(angle) * out01 * heap.Deep);
            float around = Roll(seed, g, 6) * MathF.Tau;
            Quaternion turn = Quaternion.Concatenate(
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, Roll(seed, g, 4) * MathF.Tau),
                Quaternion.CreateFromAxisAngle(new Vector3(MathF.Cos(around), 0f, MathF.Sin(around)), Roll(seed, g, 7) * HeapTilt));
            build.Grain(models.SeedMesh(look.Shape(Roll(seed, g, 5))), size, turn, spot, ShadeOf(seed, g), Under);
        }

        // Below the core's surface, where nobody can see it
        bool Under(Vector3 v)
        {
            float out01 = MathF.Sqrt(v.X * v.X / (heap.Wide * heap.Wide) + v.Z * v.Z / (heap.Deep * heap.Deep));
            return out01 < 0.9f && v.Y < heap.Foot + heap.High * (1f - out01 * out01) - size.Y * 0.25f;
        }
    }

    private static float Roll(SeedType seed, int g, int purpose) => Rng.Fixed(StoreGrains, (int)seed, g, purpose);
    private static float ShadeOf(SeedType seed, int g) => LeastShade + (1f - LeastShade) * Roll(seed, g, 8);
}
