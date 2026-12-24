using System.Numerics;
using Raylib_cs;

// The seeds' own shapes, as part of WorldDrawer: the Blender models in resources/seeds (tools/blender/make_seeds.py), one
// instanced batch per shape. Which shapes a seed mixes is in Seeds.cs (GrainLook.Shapes). Each model fits a box 1 unit wide,
// high and long, and is stretched to the grain's size. Its markings are in its vertex colors, read by grain.vs.
// AddGrain (SeedDrawing.cs) fills the batches and DrawFood draws them.
public partial class WorldDrawer
{
    private const string SeedFolder = "seeds";

    private static readonly Dictionary<GrainMesh, string> SeedFiles = new()
    {
        [GrainMesh.CornWhole] = "corn_whole",
        [GrainMesh.CornCrackedA] = "corn_cracked_a",
        [GrainMesh.CornCrackedB] = "corn_cracked_b",
        [GrainMesh.MilletA] = "millet_a",
        [GrainMesh.MilletB] = "millet_b",
        [GrainMesh.ThistleA] = "thistle_a",
        [GrainMesh.ThistleB] = "thistle_b",
        [GrainMesh.BlueBarleyA] = "bluebarley_a",
        [GrainMesh.BlueBarleyB] = "bluebarley_b",
        [GrainMesh.WildBuckwheat] = "wild_buckwheat",
        [GrainMesh.WildMilo] = "wild_milo",
        [GrainMesh.WildOat] = "wild_oat",
    };

    // One shape's model and the grains waiting to be drawn with it this frame
    private class SeedBatch
    {
        public Model Model;
        public Matrix4x4[] Grains = new Matrix4x4[256];
        public int Count;
    }

    private readonly Dictionary<GrainMesh, SeedBatch> seedBatches = new();

    // Loads every shape. A missing file is said in the log, and its grains are drawn as plain balls.
    private void LoadSeedMeshes()
    {
        foreach ((GrainMesh shape, string name) in SeedFiles)
        {
            string file = Assets.PathTo(Path.Combine(SeedFolder, name + ".glb"));
            if (!File.Exists(file))
            {
                EventLog.Add($"Seed model {name}.glb is missing from resources/{SeedFolder}; using a plain shape instead.");
                continue;
            }
            Model model = Raylib.LoadModel(file);
            if (model.MeshCount > 0) seedBatches[shape] = new SeedBatch { Model = model };
        }
    }

    private void UnloadSeedMeshes()
    {
        foreach (SeedBatch batch in seedBatches.Values) Raylib.UnloadModel(batch.Model);
        seedBatches.Clear();
    }

    // One shape's mesh, for the store's fillings (StoreSeed); null if its file is missing.
    public Mesh? SeedMesh(GrainMesh shape) =>
        seedBatches.TryGetValue(shape, out SeedBatch? batch) ? batch.Model.MeshesAsSpan()[0] : null;

    private void ClearSeedBatches()
    {
        foreach (SeedBatch batch in seedBatches.Values) batch.Count = 0;
    }

    private void AddToSeedBatch(GrainMesh shape, Matrix4x4 transform)
    {
        if (seedBatches.TryGetValue(shape, out SeedBatch? batch)) AddToBatch(ref batch.Grains, ref batch.Count, transform);
        else AddToBatch(ref roundBatch, ref roundCount, transform);
    }

    // Draws this frame's seeds, one instanced draw per shape in use.
    private void DrawSeedBatches()
    {
        foreach (SeedBatch batch in seedBatches.Values)
        {
            if (batch.Count == 0) continue;
            Raylib.DrawMeshInstanced(batch.Model.MeshesAsSpan()[0], grainMaterial, batch.Grains, batch.Count);
            DrawStats.CountModel();
        }
    }
}
