using System.Numerics;

// Picks which birds notice your seed when it lands (called by Food when seed poured from the bucket lands on the ground
// or in a feeder). Every hungry bird within SimTuning.NoticeRange (times its Nature.FoodRange) looks up and comes;
// a feeder you just filled also draws a rush of up to RushBirds birds that are only peckish, nearest first.
// Each bird's looking and going is in Bird.Reactions.cs.
public static class Noticing
{
    private const int RushBirds = 3;

    public static void SeedLanded(Food food)
    {
        float range = SimTuning.Now.NoticeRange;
        if (range <= 0f) return;

        bool rush = food.Feeder != null;
        int peckish = 0;
        Vector2 at = MathEx.Flat(food.Position);
        IEnumerable<(Bird Bird, float Distance)> byDistance = World.Instance.GetAllEntities<Bird>()
            .Select(bird => (bird, Vector2.Distance(at, MathEx.Flat(bird.Position))))
            .OrderBy(pair => pair.Item2);

        foreach ((Bird bird, float distance) in byDistance)
        {
            if (distance > range * bird.Nature.FoodRange || !bird.CouldNotice(food, rush)) continue;
            if (!bird.IsHungry())
            {
                if (peckish >= RushBirds) continue;
                peckish++;
            }
            bird.Notice(food, distance);
        }
    }
}
