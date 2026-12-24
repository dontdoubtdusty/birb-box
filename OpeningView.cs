using System.Numerics;

// Picks where a new world's view opens: dry, open ground with wild seed in it, as near the land's middle as that allows
// (5.80.0; it used to be the exact middle, which could be the creek). Loaded worlds keep the view they were saved with.
// It only looks, it never rolls, so the world itself comes out the same whatever it picks. The first bird of a new world
// comes down in this view: see THE FIRST BIRD in BirdSpawner.cs.
public static class OpeningView
{
    // TUNING
    private const float SpotStep = 1.5f;           // world units between the spots tried
    private const float SampleStep = 0.25f;        // the view is checked for water on a grid this fine, as a share of its half-width
    private const float MiddleRoom = 1.5f;         // the middle, where a first pour goes, stays this far from water and rocks
    private const int EnoughSeed = 5;              // piles past this many don't make a spot any better
    private const float SeedWorth = 1f;            // what one pile in view adds to a spot's score
    private const float WaterCost = 12f;           // what a view full of water takes off
    private const float MiddleCost = 10f;          // what a wet or rocky middle takes off
    private const float DistanceCost = 0.08f;      // what each unit away from the land's middle takes off

    // The best spot to open on, as a view center. Needs the ground, water, rocks and scattered seed to be in the world already.
    public static Vector2 Pick(World world, ViewWindow view)
    {
        List<Vector2> seed = world.GetAllEntities<Food>().Select(food => MathEx.Flat(food.Position)).ToList();
        int reach = (int)(MathF.Max(0f, world.HalfSize - view.WorldHalfWidth) / SpotStep);
        Vector2 best = Vector2.Zero;
        float bestScore = float.MinValue;
        for (int x = -reach; x <= reach; x++)
        {
            for (int z = -reach; z <= reach; z++)
            {
                Vector2 spot = new Vector2(x, z) * SpotStep;
                float score = Score(spot, view.WorldHalfWidth, seed);
                if (score > bestScore) { best = spot; bestScore = score; }
            }
        }
        return best;
    }

    // How good a spot is to open on: seed in view counts for it; water, a blocked middle and distance count against it.
    private static float Score(Vector2 spot, float halfWidth, List<Vector2> seed)
    {
        int piles = seed.Count(pile => ViewWindow.EdgeAmount(pile.X - spot.X, pile.Y - spot.Y, halfWidth) <= 1f);
        float score = SeedWorth * Math.Min(piles, EnoughSeed) - DistanceCost * spot.Length();

        Vector3 middle = new(spot.X, 0f, spot.Y);
        if (Pool.IsWater(middle, MiddleRoom) || Rock.At(middle, MiddleRoom) != null) score -= MiddleCost;
        return score - WaterCost * WaterShare(spot, halfWidth);
    }

    // The share of the view that is water (0 to 1).
    private static float WaterShare(Vector2 spot, float halfWidth)
    {
        int wet = 0, all = 0;
        for (float x = -1f; x <= 1f; x += SampleStep)
        {
            for (float z = -1f; z <= 1f; z += SampleStep)
            {
                all++;
                if (Pool.IsWater(new Vector3(spot.X + x * halfWidth, 0f, spot.Y + z * halfWidth))) wet++;
            }
        }
        return wet / (float)all;
    }
}
