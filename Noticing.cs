using System.Numerics;

// Picks which birds notice your seed when it lands (called by Food when seed poured from the bucket lands on the ground
// or in a feeder). Every hungry bird within SimTuning.NoticeRange (times its Nature.FoodRange) looks up and comes;
// a feeder you just filled also draws a rush of up to RushBirds birds that are only peckish, nearest first.
// Birds that don't come still answer a pour: the GlanceBirds nearest ones turn their heads, and now and then the nearest hops
// closer for a look (Bird.Glance). Once a pour, however long you hold it (5.98.0).
// Each bird's looking and going is in Bird.Reactions.cs.
public static class Noticing
{
    private const int RushBirds = 3;
    private const int GlanceBirds = 3;
    private const float GlanceRange = 10f;         // birds this near may glance over
    private const float CloserChance = 0.3f;       // the nearest of them comes for a look
    private const float SamePourTime = 1.5f, SamePourReach = 3f;    // seed landing this soon after and this near the last is the same pour

    private static float lastLanded = float.MinValue;    // sim time and place of the last poured seed
    private static Vector2 lastSpot;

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

        float now = GameEngine.Instance.SimTime;
        bool samePour = now >= lastLanded && now - lastLanded < SamePourTime && Vector2.Distance(at, lastSpot) < SamePourReach;
        lastLanded = now;
        lastSpot = at;
        if (samePour) return;

        int glancing = 0;
        foreach ((Bird bird, float distance) in byDistance)
        {
            if (glancing >= GlanceBirds || distance > GlanceRange) break;
            if (!bird.CouldGlance()) continue;
            bird.Glance(food.Position, comesCloser: glancing == 0 && Rng.Chance(CloserChance));
            glancing++;
        }
    }
}
