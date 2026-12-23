using System.Numerics;
using BirbEngine;

// Rules that must hold in every frame of any world, checked by the tool runs that play the game for a while: the
// playtest bot (PlaytestBot.cs) and chaos mode (ChaosRun.cs). Each returns null while it holds, or what broke.
public static class GameRules
{
    private const float RockMargin = 0.15f;                  // inside a rock by more than this counts
    private const float SinkMargin = 0.3f;                   // under the ground by more than this counts
    private const float DeepWater = 1f;                      // standing this far inside the waterline counts
    private const float FarOutside = 40f;                    // beyond the world's edge by more than this counts

    // Every rule, by name.
    public static List<(string Name, Func<string?> Broken)> All(GameEngine engine) => new()
    {
        ("no bird inside a rock", () =>
        {
            foreach (Bird b in World.Instance.GetAllEntities<Bird>())
            {
                Rock? rock = Rock.At(b.Position, -RockMargin);
                if (rock != null && b.Position.Y < rock.HeightAt(b.Position) - RockMargin) return $"{b.Name} {rock.HeightAt(b.Position) - b.Position.Y:0.00} under a rock's top at {Where(b.Position)}";
            }
            return null;
        }),
        ("no bird standing in deep water", () =>
        {
            foreach (Bird b in World.Instance.GetAllEntities<Bird>())
            {
                if (!b.IsFlying && Pool.Distance(b.Position) < -DeepWater) return $"{b.Name} ({b.State}) {-Pool.Distance(b.Position):0.00} inside the waterline at {Where(b.Position)}";
            }
            return null;
        }),
        ("nothing under the ground", () =>
        {
            foreach (Entity thing in World.Instance.Entities)
            {
                if (thing is Bird or Food or Feather && thing.Position.Y < Terrain.HeightAt(thing.Position) - SinkMargin)
                    return $"{thing.GetType().Name} {Terrain.HeightAt(thing.Position) - thing.Position.Y:0.00} under the ground at {Where(thing.Position)}";
            }
            return null;
        }),
        ("birds within the limit", () =>
        {
            int count = World.Instance.GetAllEntities<Bird>().Count(b => !b.FlockMember);
            return count > SimTuning.Now.MaxBirds ? $"{count} birds, the limit is {SimTuning.Now.MaxBirds}" : null;
        }),
        ("seed piles within the limit", () =>
        {
            int count = World.Instance.GetAllEntities<Food>().Count;
            return count > SimTuning.Now.MaxFood ? $"{count} piles, the limit is {SimTuning.Now.MaxFood}" : null;
        }),
        ("no negative feathers or seed", () =>
        {
            foreach (FeatherTier tier in FeatherTiers.All)
            {
                if (engine.Feathers.CountOf(tier) < 0) return $"{engine.Feathers.CountOf(tier)} {tier.FeatherName}s";
            }
            foreach ((SeedType seed, float amount) in engine.Bucket.BagSupply)
            {
                if (amount < -0.001f) return $"the {seed} bag holds {amount:0.000}";
            }
            float inBucket = engine.Bucket.Bucket.Total;
            return inBucket < -0.001f || inBucket > SeedBucket.Capacity + 0.01f ? $"the bucket holds {inBucket:0.00}" : null;
        }),
        ("all positions are numbers", () =>
        {
            foreach (Entity thing in World.Instance.Entities)
            {
                Vector3 p = thing.Position;
                if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return $"a {thing.GetType().Name}";
            }
            return null;
        }),
        ("nothing far outside the world", () =>
        {
            float limit = engine.World.HalfSize + FarOutside;
            foreach (Entity thing in World.Instance.Entities)
            {
                if (MathF.Abs(thing.Position.X) > limit || MathF.Abs(thing.Position.Z) > limit) return $"a {thing.GetType().Name} at {Where(thing.Position)}";
            }
            return null;
        }),
    };

    private static string Where(Vector3 p) => $"({p.X:0.0}, {p.Z:0.0})";
}
