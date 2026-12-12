using System.Numerics;

// The rock half of BirdMover: steering around rocks (and around gaps between rocks too tight to walk through),
// hopping up to perch on one, and roosting or napping on one (Bird.UpdateNight). The rest of the mover is in BirdMover.cs.
public partial class BirdMover
{
    // PERCHING on a rock
    private Rock? perchRock;             // the rock it's going up to or sitting on, or null
    private Vector3 perchSpot;           // where on top of it
    private bool perchSeated;            // false while still fluttering up
    private float perchTimer;            // seconds left to sit
    private float perchLookTimer;        // seconds until it looks somewhere else
    public bool IsPerched => perchRock != null;
    public Rock? PerchRock => perchRock;

    // TUNING (rock room, RockRoom, is in BirdMover.cs because every step on the ground uses it)
    private const float RockSteerReach = 0.9f;    // how far past a rock's edge birds start steering around it
    private const float PerchReach = 2.5f;        // how near a rock's edge a bird has to be to hop up
    private const float SoloPerchSpread = 0.35f;  // share of a rock's radius a lone bird's sitting spot can be from the middle
    private const float SharedPerchSpread = 0.55f;    // the same on a rock with room for several, so they can sit apart
    private const int PerchSpotTries = 12;        // sitting spots tried, to find the one farthest from the birds already up there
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

        SetPerch(rock, SpotOnTop(rock), seated: false);
        return true;
    }

    private void SetPerch(Rock rock, Vector3 spot, bool seated)
    {
        perchRock = rock;
        perchSpot = spot;
        perchSeated = seated;
        perchTimer = Rng.Range(5f, 14f) * ParentBird.Nature.PerchStay;
        perchLookTimer = 0f;
    }

    // A spot near the top of a rock, not right on the edge, at this bird's standing height.
    // On a rock that holds more than one bird it tries several spots and takes the one farthest from the birds already there,
    // so two birds never sit on top of each other.
    private Vector3 SpotOnTop(Rock rock)
    {
        float spread = rock.PerchRoom > 1 ? SharedPerchSpread : SoloPerchSpread;
        Vector3 best = rock.Position;
        float bestClearance = -1f;
        for (int i = 0; i < PerchSpotTries; i++)
        {
            float angle = Rng.Range(0f, MathF.PI * 2f);
            float r = rock.Radius * spread * MathF.Sqrt(Rng.Range(0f, 1f));
            Vector3 spot = rock.Position + new Vector3(MathF.Cos(angle) * r, 0f, MathF.Sin(angle) * r);

            float clearance = float.MaxValue;
            foreach (Bird other in World.Instance.GetAllEntities<Bird>())
            {
                if (other == ParentBird || other.Mover.perchRock != rock) continue;
                clearance = MathF.Min(clearance, Vector2.Distance(MathEx.Flat(spot), MathEx.Flat(other.Mover.perchSpot)));
            }
            if (clearance > bestClearance)
            {
                best = spot;
                bestClearance = clearance;
            }
        }
        best.Y = rock.HeightAt(best) + ParentBird.GroundY;
        return best;
    }

    // ---------------- ROOSTING (see Bird.UpdateNight) ----------------

    // Bedtime, or a nap (Bird.StartNap): a bird already up on a rock sleeps there. Otherwise it flies to the nearest rock within RoostReach
    // that has room and company it's happy with, or, with none about, sleeps on the ground where it is.
    public void StartRoost()
    {
        pauseTimer = 0f;
        EndWaterVisit();
        if (perchRock != null) return;

        Rock? best = null;
        float bestDistance = float.MaxValue;
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            float distance = Vector2.Distance(MathEx.Flat(ParentBird.Position), rock.Flat) - rock.Radius;
            if (distance > RoostReach || distance >= bestDistance) continue;
            if (BirdsOn(rock) >= rock.PerchRoom || !WillShare(rock)) continue;
            best = rock;
            bestDistance = distance;
        }
        if (best != null) SetPerch(best, SpotOnTop(best), seated: false);
    }

    // Loading a save: a roosting bird that was up on a rock sits on it again, already settled.
    public void ResumeRoost()
    {
        Bird bird = ParentBird;
        if (!bird.IsFlying) return;
        Rock? rock = Rock.At(bird.Position);
        if (rock != null) SetPerch(rock, bird.Position, seated: true);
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
            if (FlyToward(perchSpot, dt))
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

    // Picks a spot on the ground just past the rock's edge, the way the bird is facing, and flutters down to it
    // (the flying part of UpdateWalking carries it there).
    private void GetDownFromRock()
    {
        Bird bird = ParentBird;
        Rock rock = perchRock!;
        perchRock = null;

        Vector2 dir = HeadingVector(bird.Heading);
        Vector2 flat = rock.Flat + dir * (rock.Radius + 0.35f);
        landingSpot = GroundedAt(Obstacles.PushOut(new Vector3(flat.X, 0f, flat.Y), RockRoom, PoolRoom));
        if (!bird.IsFlying) landingSpot = null;    // never got off the ground
    }
}
