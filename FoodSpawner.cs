using System.Numerics;

// Creates food: poured by the player from the bucket, scattered by buttons, or dropped naturally over time.
public class FoodSpawner
{
    // Natural drops, their rate and the food limit are in SimTuning.
    public const float PileAmount = 1f;        // seed in one poured pile
    public const float WildPileAmount = 1.5f;  // seed in one natural or scattered pile

    // The seed coming out of the bucket right now, for drawing
    public IReadOnlyList<SeedStream> Streams => streams;
    private readonly List<SeedStream> streams = new();

    public bool HasRoom => World.Instance.GetAllEntities<Food>().Count < SimTuning.Now.MaxFood;

    // Natural drops lean toward the middle of the world, so more of them land where you can see.
    public void Update(float dt)
    {
        foreach (SeedStream stream in streams) stream.Advance(dt);
        streams.RemoveAll(stream => stream.Done);

        if (!SimTuning.Now.NaturalDrops) return;

        if (Rng.Chance(SimTuning.Now.DropsPerMinute / 60f * dt))
        {
            SpawnFood(World.Instance.RandomGroundPointNearMiddle());
        }
    }

    // Poured from the bucket: the pile leaves its lip as a stream, which takes releaseTime (sim seconds) to come out.
    // tip: how far the bucket is tipped, 0 to 1. Null when there is no room for more seed.
    public SeedStream? ThrowFood(Vector3 groundPoint, float dropHeight, Dictionary<SeedType, float> contents, float releaseTime = 0.25f, float tip = 0.6f)
    {
        Food? food = SpawnFood(new Vector3(groundPoint.X, dropHeight, groundPoint.Z), contents, poured: true);
        if (food == null || food.IsLanded) return null;
        SeedStream stream = food.StartStream(releaseTime, tip);
        streams.Add(stream);
        return stream;
    }

    // Falls from above like a pour, but it is wild: no bird looks up at it, and it earns no mark and teaches no spot (Windfall).
    public void DropWild(Vector3 groundPoint, float dropHeight, Dictionary<SeedType, float> contents)
    {
        SpawnFood(new Vector3(groundPoint.X, dropHeight, groundPoint.Z), contents);
    }

    public void ScatterAcrossWorld(int count)
    {
        for (int i = 0; i < count; i++)
        {
            SpawnFood(World.Instance.RandomGroundPoint());
        }
    }

    // Tools panel cheat: every pile lying on the dirt is gone (seed in feeders and on sprouts stays). Emptied piles remove themselves next update.
    public static void ClearGroundSeed()
    {
        foreach (Food food in World.Instance.GetAllEntities<Food>())
        {
            if (food.Feeder == null && food.Plant == null) food.ClearAway();
        }
    }

    public void ScatterInView(int count, ViewWindow view)
    {
        float reach = view.HalfWidth * 0.8f;
        for (int i = 0; i < count; i++)
        {
            // A random spot in the clear middle of the cube
            Vector3 local = new Vector3(Rng.Range(-reach, reach), view.Height, Rng.Range(-reach, reach));
            local.Y += Rng.Range(0f, 2f);    // stagger so they don't all land at once
            SpawnFood(view.ToWorld(local));
        }
    }

    // Natural drops and scatter buttons always make Wild Seed. Bagged kinds come from the bucket or a windfall.
    // Seed dropped from above a feeder lands in it. poured: from the player's bucket (birds notice it, see Noticing).
    private Food? SpawnFood(Vector3 position, Dictionary<SeedType, float>? contents = null, bool poured = false)
    {
        if (!HasRoom) return null;

        contents ??= new() { [SeedType.Wild] = WildPileAmount };
        if (position.Y <= Terrain.SurfaceAt(position)) position = Terrain.OnGround(Obstacles.PushOut(position));    // seed placed straight on the ground lands beside a rock or the pool, not in it
        Feeder? below = position.Y > Terrain.SurfaceAt(position) ? FeederBelow(position) : null;
        Food food = new(position, contents, poured: poured) { LandOn = below };
        World.Instance.AddEntity(food);
        return food;
    }

    // The feeder that would catch seed falling from here, if any.
    public static Feeder? FeederBelow(Vector3 position)
    {
        Feeder? feeder = FeederUnder(position);
        return feeder != null && position.Y > feeder.Position.Y + feeder.Info.CatchHeight ? feeder : null;
    }

    // The feeder whose opening is over or under this spot, whatever the height.
    public static Feeder? FeederUnder(Vector3 position)
    {
        foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>())
        {
            float distance = Vector2.Distance(MathEx.Flat(position), MathEx.Flat(feeder.Position));
            if (distance <= feeder.Info.CatchRadius) return feeder;
        }
        return null;
    }
}
