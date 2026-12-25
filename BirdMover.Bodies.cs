using System.Numerics;

// The part of BirdMover that keeps birds out of each other (5.87.1). Steering (SeparationForce, FlockForce) only leans birds
// apart; this is what makes their bodies solid (BirdBody), the way Rock.PushOut and Pool.PushOut do for rocks and water:
// - KeepApart, after every sim step: two birds on the ground that are into each other are moved apart. A walking bird gives
//   way to one that is standing, eating, sipping or asleep; two that both stand still shuffle apart.
// - AroundBirds: a bird on its way somewhere walks around the birds in front of it instead of up against them.
// - ClearOfBirds: a flight comes down beside a bird, not on it.
// - WaitForRoom: a bird that can't get at a pile for the birds around it looks for other seed for a while.
// Birds in the air pass over; birds up on a rock or a feeder have places of their own (SpotOnTop, Feeder.TakePerch).
public partial class BirdMover
{
    private float crowdedFor;                     // seconds it has been next to its seed without getting at it

    // TUNING (bodies)
    private const float BodyReach = 0.3f;         // how far from another's body a bird starts walking around it
    private const float StandsFirm = 0.05f;       // how much of the giving way a standing bird does when a walking one bumps it
    private const float GiveWaySpeed = 2.5f;      // the fastest a walking bird is moved aside (a little over the fastest hop)
    private const float ShuffleSpeed = 0.6f;      // and a standing one
    private const float LandingRoom = 0.05f;      // gap left beside a bird when landing
    private const int LandingRings = 6, LandingSides = 12;    // places tried around a taken landing spot
    private const float CrowdReach = 1.3f;        // this near its seed counts as being next to it
    private const float CrowdPatience = 5f;       // seconds it tries before it looks elsewhere

    // On the ground, with a body others have to walk around.
    private bool TakesUpGround => perchRock == null && !Flitting && !waterFlight && !ParentBird.IsFlying
                                  && ParentBird.State != BirdState.Leaving && ParentBird.Pose != BirdPose.Fly;

    private bool IsWalking => ParentBird.Pose is BirdPose.Walk or BirdPose.Hop;

    // Moves every two birds that are into each other apart. Uses no randomness, so seeded runs repeat.
    public static void KeepApart(float dt)
    {
        IReadOnlyList<Bird> birds = World.Instance.GetAllEntities<Bird>();
        for (int i = 0; i < birds.Count; i++)
        {
            Bird a = birds[i];
            if (!a.Mover.TakesUpGround) continue;
            for (int j = i + 1; j < birds.Count; j++)
            {
                Bird b = birds[j];
                float reach = a.Body.Reach + b.Body.Reach;
                if (MathF.Abs(a.Position.X - b.Position.X) >= reach || MathF.Abs(a.Position.Z - b.Position.Z) >= reach) continue;
                if (!b.Mover.TakesUpGround) continue;

                float depth = BirdBody.Overlap(a.Body, MathEx.Flat(a.Position), a.Heading, b.Body, MathEx.Flat(b.Position), b.Heading, out Vector2 wayOut);
                if (depth <= 0f) continue;
                float weightA = a.Mover.IsWalking ? 1f : StandsFirm, weightB = b.Mover.IsWalking ? 1f : StandsFirm;
                float shareA = weightA / (weightA + weightB);
                a.Mover.GiveWay(wayOut, depth * shareA, dt);
                b.Mover.GiveWay(-wayOut, depth * (1f - shareA), dt);
            }
        }
    }

    private void GiveWay(Vector2 way, float distance, float dt)
    {
        Vector2 step = way * MathF.Min(distance, (IsWalking ? GiveWaySpeed : ShuffleSpeed) * dt);
        ParentBird.Position = OnGround(ParentBird.Position + new Vector3(step.X, 0f, step.Y));
    }

    // A push out from and along the bodies close by, whichever way around the bird already faces.
    private Vector2 AroundBirds()
    {
        Bird bird = ParentBird;
        Vector2 here = MathEx.Flat(bird.Position), heading = HeadingVector(bird.Heading), push = Vector2.Zero;
        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == bird || !other.Mover.TakesUpGround) continue;
            Vector2 away = here - MathEx.Flat(other.Position);
            if (Vector2.Dot(away, heading) > 0f) continue;    // behind it
            push += SteerAround(away, bird.Body.Radius + other.Body.Reach + BodyReach, heading);
        }
        return push;
    }

    // The spot itself, or the nearest one around it where this bird would come down clear of every bird on the ground.
    // With none near, the spot as it was: KeepApart sorts them out after the landing.
    private Vector3 ClearOfBirds(Vector3 spot)
    {
        if (IsClearOfBirds(spot)) return spot;
        float ring = ParentBird.Body.Reach * 0.75f;
        Vector2 from = MathEx.Flat(ParentBird.Position) - MathEx.Flat(spot);
        float first = from.LengthSquared() > 0.0001f ? MathF.Atan2(from.X, from.Y) : ParentBird.Heading;    // its own side first
        for (int r = 1; r <= LandingRings; r++)
        {
            for (int k = 0; k < LandingSides; k++)
            {
                float angle = first + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * MathF.Tau / LandingSides;
                Vector2 side = HeadingVector(angle) * ring * r;
                Vector3 other = GroundedAt(Obstacles.PushOut(spot + new Vector3(side.X, 0f, side.Y), RockRoom, PoolRoom));
                if (IsClearOfBirds(other)) return other;
            }
        }
        return spot;
    }

    // Whichever way it ends up facing; the others as they stand now.
    private bool IsClearOfBirds(Vector3 spot)
    {
        BirdBody round = new(0f, 0f, ParentBird.Body.Reach + LandingRoom);
        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == ParentBird) continue;
            Vector2 at;
            if (other.Mover.TakesUpGround) at = MathEx.Flat(other.Position);
            else if (other.Mover.ComingDownAt is Vector3 landing) at = MathEx.Flat(landing);
            else continue;
            if (BirdBody.Overlap(round, MathEx.Flat(spot), 0f, other.Body, at, other.Heading, out _) > 0f) return false;
        }
        return true;
    }

    // Where a bird in the air is about to land, so two don't pick the same spot.
    private Vector3? ComingDownAt => flitting ? flitTo : crossing ? crossTo : waterFlight ? flightLanding
        : ParentBird.State == BirdState.Arriving && ParentBird.ArrivingByAir ? ParentBird.FlightTarget : landingSpot;

    // Called while it walks to seed on the ground. True when the birds around it have kept it off for too long.
    public bool WaitForRoom(Food food, float dt)
    {
        crowdedFor = IsCloseTo(food.Position, CrowdReach + food.HeapRadius) ? crowdedFor + dt : 0f;
        if (crowdedFor < CrowdPatience) return false;
        crowdedFor = 0f;
        return true;
    }
}
