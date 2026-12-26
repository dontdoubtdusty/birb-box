using System.Numerics;

// The rock half of BirdMover: steering around rocks (and around gaps between rocks too tight to walk through),
// hopping up to perch on one, flying up to one after a meal, and roosting or napping on one (Bird.UpdateNight). The rest of the mover is in BirdMover.cs.
public partial class BirdMover
{
    // PERCHING on a rock
    private Rock? perchRock;             // the rock it's going up to or sitting on, or null
    private Vector3 perchSpot;           // where on top of it
    private Vector3 perchFrom;           // where it took off from to get up there
    private bool perchSeated;            // false while still fluttering up
    private float perchTimer;            // seconds left to sit
    private float perchLookTimer;        // seconds until it looks somewhere else
    public bool IsPerched => perchRock != null;
    public Rock? PerchRock => perchRock;
    public bool IsSittingUp => perchRock != null && perchSeated;    // up there and settled, not on its way

    // TUNING (rock room, RockRoom, is in BirdMover.cs because every step on the ground uses it)
    private const float RockSteerReach = 0.9f;    // how far past a rock's edge birds start steering around it
    private const float PerchReach = 2.5f;        // how near a rock's edge a bird has to be to hop up
    private const int PerchSpotTries = 12;        // sitting spots tried, to find the one farthest from the birds already up there
    private const float PerchSqueeze = 0.15f;     // how much closer than out of each other's full reach two birds may sit
    private const int WayDownSides = 12;          // places around a rock tried for coming down
    private const float RoostReach = 8f;          // at bedtime a bird flies this far to a rock to sleep on

    // A push away from rocks the bird is close to, plus a sideways push so it walks around one
    // instead of stopping in front of it. The sideways push goes whichever way the bird is already facing.
    // Two rocks with a gap too narrow to walk through (Rock.PassableGap) count as one wall: the gap itself is
    // steered around like a small rock, so a bird doesn't walk in and get stuck.
    private Vector2 RockForce()
    {
        Vector2 push = Vector2.Zero;
        Vector2 here = MathEx.Flat(ParentBird.Position);
        Vector2 heading = HeadingVector(ParentBird.Heading);
        IReadOnlyList<Rock> rocks = World.Instance.GetAllEntities<Rock>();

        foreach (Rock rock in rocks)
        {
            push += SteerAround(here - rock.Flat, rock.Radius + RockSteerReach, heading);
        }

        for (int i = 0; i < rocks.Count; i++)
        {
            for (int j = i + 1; j < rocks.Count; j++)
            {
                Vector2 line = rocks[j].Flat - rocks[i].Flat;
                float centres = line.Length();
                float gap = centres - rocks[i].Radius - rocks[j].Radius;
                if (centres <= 0.001f || gap >= Rock.PassableGap) continue;

                Vector2 middle = rocks[i].Flat + line / centres * (rocks[i].Radius + gap / 2f);
                float blockRadius = MathF.Max(gap / 2f, 0f) + RockRoom;
                push += SteerAround(here - middle, blockRadius + RockSteerReach, heading);
            }
        }
        return push;
    }

    // The push from one round obstacle: out, plus sideways in the direction the bird is already facing,
    // fading to nothing at reach from the obstacle's middle.
    private static Vector2 SteerAround(Vector2 away, float reach, Vector2 heading)
    {
        float dist = away.Length();
        if (dist <= 0.001f || dist >= reach) return Vector2.Zero;

        Vector2 outward = away / dist;
        Vector2 around = new Vector2(-outward.Y, outward.X);
        if (Vector2.Dot(around, heading) < 0f) around = -around;
        return (outward + around) * (1f - dist / reach) * 3f;
    }

    // The height this bird's feet would be at here: on top of a rock if one is under the spot, else on the ground.
    // Flights never go below it, so a hop up onto a rock, a flutter down off one or a flit past one never cuts through it.
    private float StandOrRockY(float x, float z)
    {
        Vector3 spot = new Vector3(x, 0f, z);
        float ground = ParentBird.StandY(x, z);
        Rock? rock = Rock.At(spot);
        return rock == null ? ground : MathF.Max(ground, rock.HeightAt(spot) + ParentBird.GroundY);
    }

    // ---------------- PERCHING ----------------

    // Sometimes, instead of pausing on the ground, a wandering bird near a rock hops up onto it,
    // if there's room for one more and it's happy with who's up there already (Nature.Company). Returns true when it sets off.
    private bool TryStartPerch()
    {
        Bird bird = ParentBird;
        if (bird.IsHungry() || !Rng.Chance(SimTuning.Now.PerchChance * bird.Nature.PerchChance)) return false;

        Rock? rock = Rock.At(bird.Position, PerchReach);
        if (rock == null || BirdsOn(rock) >= rock.PerchRoom || !WillShare(rock)) return false;

        if (SpotOnTop(rock) is not Vector3 spot) return false;
        SetPerch(rock, spot, seated: false);
        return true;
    }

    // A meal is done (Bird.UpdateEating): often it flies up to the nearest rock with room to sit a while, look about and preen.
    // Its home stays where it ate, so it comes back. A thirsty or tired bird sees to that first.
    public void TryPerchAfterMeal()
    {
        Bird bird = ParentBird;
        if (perchRock != null || bird.IsThirsty() || bird.IsTired()) return;
        if (!Rng.Chance(SimTuning.Now.MealPerchChance * bird.Nature.PerchChance)) return;
        FlyUpToRock(SimTuning.Now.MealPerchReach);
    }

    // Sets off for the nearest rock whose edge is within reach, that has room and company it's happy with. Stays put when there is none.
    private void FlyUpToRock(float reach)
    {
        Rock? best = null;
        Vector3 bestSpot = default;
        float bestDistance = float.MaxValue;
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            float distance = Vector2.Distance(MathEx.Flat(ParentBird.Position), rock.Flat) - rock.Radius;
            if (distance > reach || distance >= bestDistance) continue;
            if (BirdsOn(rock) >= rock.PerchRoom || !WillShare(rock) || SpotOnTop(rock) is not Vector3 spot) continue;
            best = rock;
            bestSpot = spot;
            bestDistance = distance;
        }
        if (best != null) SetPerch(best, bestSpot, seated: false);
    }

    private void SetPerch(Rock rock, Vector3 spot, bool seated)
    {
        perchRock = rock;
        perchSpot = spot;
        perchFrom = ParentBird.Position;
        perchSeated = seated;
        perchTimer = Rng.Range(5f, 14f) * ParentBird.Nature.PerchStay;
        perchLookTimer = 0f;
    }

    // One of the rock's level places near its top (RockShape.Perches), at this bird's standing height.
    // It tries several and takes the one farthest from the birds already there,
    // so two birds never sit on top of each other. Null when even that one is too close to one of them.
    private Vector3? SpotOnTop(Rock rock)
    {
        Vector3? found = null;
        float bestClearance = -PerchSqueeze;
        for (int i = 0; i < PerchSpotTries; i++)
        {
            Vector3 spot = rock.ToWorld(rock.Shape.Perches[Rng.Next(rock.Shape.Perches.Length)]);

            float clearance = float.MaxValue;
            foreach (Bird other in World.Instance.GetAllEntities<Bird>())
            {
                if (other == ParentBird || other.Mover.perchRock != rock) continue;
                float room = ParentBird.Body.Reach + other.Body.Reach;    // both may turn about up there
                clearance = MathF.Min(clearance, Vector2.Distance(MathEx.Flat(spot), MathEx.Flat(other.Mover.perchSpot)) - room);
            }
            if (clearance > bestClearance)
            {
                found = spot;
                bestClearance = clearance;
            }
        }
        return found is Vector3 best ? best with { Y = rock.HeightAt(best) + ParentBird.GroundY } : null;
    }

    // ---------------- ROOSTING (see Bird.UpdateNight) ----------------

    // Bedtime, or a nap (Bird.StartNap): a bird already up on a rock sleeps there. Otherwise it flies to the nearest rock within RoostReach
    // that has room and company it's happy with, or, with none about, sleeps on the ground where it is.
    public void StartRoost()
    {
        pauseTimer = 0f;
        EndWaterVisit();
        if (perchRock == null) FlyUpToRock(RoostReach);
    }

    // Loading a save: a roosting bird that was up on a rock sits on it again, already settled. If that spot is no longer
    // a place to sit (the rock had another shape when it was saved), it gets a new one.
    public void ResumeRoost()
    {
        Bird bird = ParentBird;
        if (!bird.IsFlying) return;
        Rock? rock = Rock.At(bird.Position);
        if (rock == null) return;
        Vector3? spot = rock.CanPerchAt(bird.Position) ? bird.Position with { Y = rock.HeightAt(bird.Position) + bird.GroundY } : SpotOnTop(rock);
        if (spot != null) SetPerch(rock, spot.Value, seated: true);    // else it flutters down (UpdateWalking)
    }

    // Morning, or the end of a nap: a bird up on a rock sits a few seconds more, then hops down (see UpdatePerching).
    public void EndRoost()
    {
        if (perchRock != null) perchTimer = Rng.Range(1f, 4f);
    }

    // Whether this bird will sit with the birds already on the rock.
    private bool WillShare(Rock rock)
    {
        if (ParentBird.Nature.Company == Company.Anyone) return true;

        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other != ParentBird && other.Mover.PerchRock == rock && Minds(other)) return false;
        }
        return true;
    }
    private static int BirdsOn(Rock rock)
    {
        int count = 0;
        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other.Mover.PerchRock == rock) count++;
        }
        return count;
    }

    // Flutters up, sits looking about for a while, then hops down. It gets down early when it turns hungry
    // or something else needs it (seeking food, leaving).
    // A roosting bird stays put all night, tucked in, without looking about.
    private void UpdatePerching(float dt)
    {
        Bird bird = ParentBird;
        bool canStay = bird.State == BirdState.Wandering && (bird.Asleep || !bird.IsHungry());

        if (!perchSeated)
        {
            if (!canStay) { GetDownFromRock(); return; }
            if (FlyArc(perchFrom, perchSpot, dt))
            {
                perchSeated = true;
                bird.Pose = BirdPose.Idle;
            }
            return;
        }

        if (!bird.Asleep) perchTimer -= dt;
        if (perchTimer <= 0f || !canStay)
        {
            GetDownFromRock();
            return;
        }
        if (bird.Asleep)
        {
            bird.Pose = BirdPose.Roost;
            bird.Position = perchSpot;
            return;
        }

        // Now and then it looks another way, or turns a little on the spot
        perchLookTimer -= dt;
        if (perchLookTimer <= 0f)
        {
            perchLookTimer = Rng.Range(1.2f, 3f);
            pausePose = Rng.Chance(0.6) ? BirdPose.LookAround : BirdPose.Idle;
            wanderAngle = bird.Heading + Rng.Range(-1.5f, 1.5f);
        }
        bird.Pose = pausePose;
        TurnToward(HeadingVector(wanderAngle), dt * 0.4f);
        bird.Position = perchSpot;
    }

    // Flutters down to the ground beside the rock (UpdateWalking flies the flit).
    private void GetDownFromRock()
    {
        Bird bird = ParentBird;
        Rock rock = perchRock!;
        perchRock = null;

        if (bird.IsFlying) FlitTo(WayDown(rock));    // (not if it never got off the ground)
    }

    // A spot just past the rock's edge, on the side toward the bird's home (the way it faces if it has none), or as near that
    // side as is dry and clear of other rocks: a bird that comes down between two rocks can get stuck there.
    private Vector3 WayDown(Rock rock)
    {
        Bird bird = ParentBird;
        Vector2 toward = bird.HasHome ? MathEx.Flat(bird.Home) - rock.Flat : HeadingVector(bird.Heading);
        float first = MathF.Atan2(toward.X, toward.Y);
        Vector3 SpotAt(float angle)
        {
            Vector2 flat = rock.Flat + HeadingVector(angle) * (rock.Radius + 0.35f);
            return new Vector3(flat.X, 0f, flat.Y);
        }

        for (int k = 0; k < WayDownSides; k++)
        {
            Vector3 spot = SpotAt(first + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * MathF.Tau / WayDownSides);
            bool clear = World.Instance.GetAllEntities<Rock>().All(other => other == rock || MathEx.FlatDistance(spot, other.Position) >= other.Radius + RockSteerReach);
            if (clear && !Pool.IsWater(spot, PoolRoom)) return spot;
        }
        return SpotAt(first);
    }
}
