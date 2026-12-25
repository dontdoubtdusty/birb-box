using System.Numerics;
using BirbEngine;
using static ShotStage;

// The crowding check (--run crowd --seed <n>): does any bird stand, walk or eat inside another? A throwaway garden (never
// saved, no sound), then hungry birds around one pile of seed, around one tray, and twenty minutes of a full garden left alone.
// Ten times a sim second it measures every pair of birds that is down (on the ground, a feeder or a rock, not flying) with
// their real bodies (BirdBody). It also counts finished meals, because birds that keep apart but can't reach the seed are no fix.
public static class CrowdRun
{
    private const float LookEvery = 0.1f;          // sim seconds between looks
    private const float Touching = 0.05f;          // bodies this far into each other only brush (a fifth of an Emberwing's half-width)
    private const float SameHeight = 0.35f;        // birds further apart than this in height are above each other, not inside
    private const float LongestAllowed = 1f;       // seconds one bird may be inside another (a landing sorting itself out)
    private const float ShareAllowed = 0.01f;      // of the time birds are down that they may spend inside another
    private const int Crowd = 8;

    private static Report report = null!;

    public static void Run(GameEngine e, ToolRun run)
    {
        report = run.Report;
        Stage(e);
        Garden();

        Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the crowd");
        Vector3 middle = Terrain.OnGround(new Vector3(spot.X, 0f, spot.Y));
        engine.View.JumpTo(spot);

        Gather(middle);
        Watch("pile", 60f, () => TopUp(middle, 0.5f), minMeals: 2);

        Gather(middle);
        PlaceFeeder(FeederStyle.Tray, spot, SeedType.Millet);
        Feeder tray = World.Instance.GetAllEntities<Feeder>().OrderBy(f => Vector2.Distance(MathEx.Flat(f.Position), spot)).First();
        Gather(middle);
        Watch("tray", 60f, () => { if (tray.Held < 3f) TopUp(middle, tray.Info.CatchHeight + 0.5f); }, minMeals: 2);

        // As many birds as the garden holds, with the two feeders and a new pile now and then
        engine.View.JumpTo(home);
        for (int i = 0; i < 100 && World.Instance.GetAllEntities<Bird>().Count < SimTuning.Now.MaxBirds; i++)
        {
            engine.BirdSpawner.SpawnArrival();
            engine.World.FlushChanges();
        }
        engine.Clock.Held = false;
        float sincePour = 0f;
        Watch("garden", 1200f, () =>
        {
            sincePour += LookEvery;
            if (sincePour < 20f) return;
            sincePour = 0f;
            engine.FoodSpawner.ScatterInView(2, engine.View);
        }, minMeals: 30);
    }

    // Only these birds: eight hungry ones of every kind in a ring around the spot, looking in.
    internal static void Gather(Vector3 middle)
    {
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>()) World.Instance.RemoveEntity(bird);
        foreach (Food food in World.Instance.GetAllEntities<Food>().Where(f => f.Feeder == null)) World.Instance.RemoveEntity(food);
        Species[] kinds = { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Emberwing };
        for (int i = 0; i < Crowd; i++)
        {
            float angle = i * MathF.Tau / Crowd;
            Bird bird = new(kinds[i % kinds.Length], $"Bird {i + 1}") { Quiet = true, Heading = angle + MathF.PI };
            Vector3 at = middle + 2.5f * new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
            bird.Position = new Vector3(at.X, bird.StandY(at.X, at.Z), at.Z);
            bird.ArriveHungry();
            World.Instance.AddEntity(bird);
        }
        World.Instance.FlushChanges();
    }

    // Seed for every kind here (corn for the Emberwings, millet for the rest), whenever there is little left.
    internal static void TopUp(Vector3 middle, float height)
    {
        float lying = World.Instance.GetAllEntities<Food>().Where(f => Vector2.Distance(MathEx.Flat(f.Position), MathEx.Flat(middle)) < 1f).Sum(f => f.Total);
        if (lying < 3f) engine.FoodSpawner.ThrowFood(middle, middle.Y + height, new() { [SeedType.Millet] = 2f, [SeedType.Corn] = 2f });
    }

    // Lets the garden run and measures it.
    private static void Watch(string scene, float seconds, Action look, int minMeals)
    {
        Dictionary<(Bird, Bird), float> inside = new();          // how long each pair has been in each other without a break
        Dictionary<Bird, BirdState> was = new();
        Dictionary<string, float> doing = new();
        float down = 0f, overlapping = 0f, deepest = 0f, longest = 0f, seeking = 0f;
        int meals = 0;
        string worst = "";

        for (float t = 0f; t < seconds; t += LookEvery)
        {
            look();
            Advance(LookEvery);
            IReadOnlyList<Bird> birds = World.Instance.GetAllEntities<Bird>();
            HashSet<Bird> caught = new();
            for (int i = 0; i < birds.Count; i++)
            {
                Bird a = birds[i];
                if (was.GetValueOrDefault(a) == BirdState.Eating && a.State == BirdState.Wandering && a.Hunger >= a.Nature.FullAt - 0.02f) meals++;
                was[a] = a.State;
                if (a.State == BirdState.SeekingFood) seeking += LookEvery;
                if (!Down(a)) continue;
                down += LookEvery;
                for (int j = i + 1; j < birds.Count; j++)
                {
                    Bird b = birds[j];
                    if (!Down(b)) continue;
                    float depth = MathF.Abs(a.Position.Y - a.GroundY - b.Position.Y + b.GroundY) > SameHeight ? 0f
                        : BirdBody.Overlap(a.Body, MathEx.Flat(a.Position), a.Heading, b.Body, MathEx.Flat(b.Position), b.Heading, out _);
                    if (depth <= Touching) { inside.Remove((a, b)); continue; }

                    caught.Add(a);
                    caught.Add(b);
                    string pair = string.Join(" + ", new[] { Doing(a), Doing(b) }.Order());
                    doing[pair] = doing.GetValueOrDefault(pair) + LookEvery;
                    float so = inside[(a, b)] = inside.GetValueOrDefault((a, b)) + LookEvery;
                    if (so > longest) { longest = so; worst = pair; }
                    deepest = MathF.Max(deepest, depth);
                }
            }
            overlapping += caught.Count * LookEvery;
        }

        float share = overlapping / MathF.Max(1f, down);
        report.Line(scene, $"birds were down for {down:0} bird-seconds, {overlapping:0.0} of them inside another bird ({share:P2}); deepest {deepest:0.00}, longest {longest:0.0} s ({worst})");
        report.Line(scene, $"meals finished {meals}, bird-seconds spent looking for food {seeking:0}");
        foreach ((string pair, float time) in doing.OrderByDescending(p => p.Value).Take(8)) report.Line(scene, $"  {time:0.0} s {pair}");
        report.Check($"{scene}: birds keep out of each other", share <= ShareAllowed, $"{share:P2} of the time");
        report.Check($"{scene}: no bird stays inside another", longest <= LongestAllowed, $"longest {longest:0.0} s");
        report.Check($"{scene}: birds still get to eat", meals >= minMeals, $"{meals} meals");
    }

    private static bool Down(Bird bird) => bird.Pose != BirdPose.Fly && bird.State != BirdState.Leaving;

    private static string Doing(Bird bird) =>
        bird.Mover.IsPerched ? "on a rock" : bird.Asleep ? "asleep" : bird.Mover.OnWaterTrip ? "at the water"
        : bird.State == BirdState.Eating && bird.TargetFood?.Feeder != null ? "eating at a feeder" : $"{bird.State} {bird.Pose}";
}
