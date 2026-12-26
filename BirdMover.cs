using System.Numerics;

// Handles HOW a bird moves: steering, hopping, flocking and flying.
// The Bird decides WHAT it wants to do; the mover carries it out.
public partial class BirdMover
{
    public Bird ParentBird { get; private set; }

    // WANDERING
    private float wanderAngle;
    private float pauseTimer = 0f;       // > 0 means standing still
    private float nextPauseIn;
    private BirdPose pausePose;          // what the bird does while it stands still
    private bool sitting;                // this pause is a long sit (looks about, turns a little)
    private float sitLookTimer;          // seconds until a sitting bird looks somewhere else
    private Vector3? landingSpot;        // where it's fluttering down to after eating up on a feeder or sitting on a rock

    // FLITTING: a short low flight to a spot on the ground (flying over to seed it noticed or found far off, flapping off after losing a squabble)
    private bool flitting;
    private Vector3 flitFrom, flitTo;
    private float flitSpeed;
    // True during any short low flight: a flit, a hop over the creek (BirdMover.Crossing.cs) or the way up to a rock. Nothing else starts
    // until it lands; such a flight can skim lower than IsFlying notices, so the bird code asks this instead.
    public bool Flitting => flitting || crossing || (perchRock != null && !perchSeated);

    // The water state (visits to the pool and to rain puddles) and its code are in BirdMover.Water.cs.
    // The perching state (sitting on a rock, roosting) and the steering around rocks are in BirdMover.Rocks.cs.

    // TUNING
    private const float TurnRate = 4f;            // radians per second
    private const float FlySpeed = 3.2f;
    private const float NeighborRadius = 3f;      // how far a bird looks for its flock
    private const float SeparationRadius = 0.7f;  // personal space of an average bird (times Nature.PersonalSpace)
    private const float RockRoom = 0.12f;         // how close a bird's middle gets to a rock's edge
    private const float BusyFoodPenalty = 4f;     // food with a bird it minds at it counts as this many times farther (Nature.Company)
    // Perch chance and home radius are tunable: see SimTuning.
    private const float ArrivalLook = 2f;         // this near the ground an arriving bird checks its landing spot is free
    private const float EdgeMargin = 5f;          // birds turn back this far from the world's edge
    // THE POOL (drink and bath chances, max bathers: SimTuning)
    private const float PoolRoom = 0.15f;         // how close a bird's middle gets to the waterline, unless it's wading in
    private const float PoolSteerReach = 1f;      // how far from the water birds start steering around it
    private const float WadeDepth = 0.3f;         // how far into the shallows a bather goes (under Pool.Shallows)
    private const float SinkShare = 0.55f;        // how much of its standing height goes under the surface at WadeDepth
    private const float SitMin = 10f, SitMax = 40f;    // seconds a long sit lasts (how often: SimTuning.SitChance)
    // HopPhase speeds: how fast the bird's rhythm runs (BirbAnimator draws from it)
    private const float PeckRate = 6f;
    private const float HopRate = 12f;            // times walking speed
    private const float WalkRate = 8f;            // times walking speed; one step per half turn of the phase

    // Each hop is one half turn of HopPhase: in the air for this share of it, then resting on the ground.
    public const float HopAirShare = 0.6f;

    public BirdMover(Bird bird)
    {
        ParentBird = bird;
        wanderAngle = bird.Heading;
        nextPauseIn = Rng.Range(3f, 8f);
    }

    // ---------------- WALKING ----------------

    public void UpdateWalking(float dt)
    {
        Bird bird = ParentBird;

        // A bird still up on a feeder (done eating, or the feeder was moved) flutters down first,
        // backing away from the feeder it was facing.
        if (perchRock != null)
        {
            UpdatePerching(dt);
            return;
        }

        // On its way to far-off water: flying, then it walks the last bit like any visit
        if (waterFlight)
        {
            if (FlyArc(flightFrom, flightLanding, dt)) waterFlight = false;
            return;
        }

        // Flying over to seed it noticed, or flapping off after a squabble
        if (flitting)
        {
            if (FlyArc(flitFrom, flitTo, dt, flitSpeed)) flitting = false;
            return;
        }

        // Fluttering over the stream to the far bank
        if (crossing)
        {
            UpdateCrossing(dt);
            return;
        }

        if (bird.IsFlying)
        {
            Vector2 back = -HeadingVector(bird.Heading) * 0.5f;
            landingSpot ??= ClearOfBirds(GroundedAt(Obstacles.PushOut(new Vector3(bird.Position.X + back.X, 0f, bird.Position.Z + back.Y), RockRoom, PoolRoom)));
            if (FlyToward(landingSpot.Value, dt)) landingSpot = null;
            return;
        }
        landingSpot = null;

        // Asleep on the ground (roosting, or a nap): it sits still where it is until it wakes
        if (bird.Asleep)
        {
            bird.Pose = BirdPose.Roost;
            PutOnGround();
            return;
        }

        if (water != WaterVisit.None && UpdateWaterVisit(dt))
        {
            return;
        }

        if (bird.State == BirdState.Wandering && UpdatePausing(dt))
        {
            return;
        }

        if (TryStartCrossing(dt))
        {
            return;
        }

        Vector2 desired;
        if (bird.State == BirdState.SeekingFood && bird.TargetFood != null)
        {
            desired = DirectionTo(bird.TargetFood.Position) * 2f + SeparationForce() + AroundBirds() + RockForce() + PoolForce();
        }
        else
        {
            wanderAngle += Rng.Range(-1f, 1f) * dt * 2.5f;
            desired = HeadingVector(bird.Heading)
                    + HeadingVector(wanderAngle) * 0.6f
                    + FlockForce()
                    + AroundBirds()
                    + RockForce()
                    + PoolForce()
                    + HomeForce();
        }

        TurnToward(desired, dt);
        StepForward(bird.Speed, dt);
    }

    // Wandering birds stop now and then to peck at the ground, look around, or just stand.
    private bool UpdatePausing(float dt)
    {
        if (pauseTimer > 0f)
        {
            if (sitting && ParentBird.IsHungry()) pauseTimer = 0f;    // hunger ends a sit (thirst and naps end it on their own)
            pauseTimer -= dt;
            if (sitting) LookAboutWhileSitting(dt);
            ParentBird.Pose = pausePose;
            if (pausePose == BirdPose.Peck) AdvancePeck(dt);
            PutOnGround();
            return true;
        }

        nextPauseIn -= dt;
        if (nextPauseIn <= 0f && (TryStartPerch() || TryStartWaterVisit()))
        {
            nextPauseIn = Rng.Range(3f, 9f);
            return true;
        }
        if (nextPauseIn <= 0f)
        {
            pauseTimer = Rng.Range(0.8f, 2.5f);
            nextPauseIn = Rng.Range(3f, 9f);
            pausePose = PickPausePose();
            sitting = pausePose != BirdPose.Peck && Rng.Chance(SimTuning.Now.SitChance);
            if (sitting)
            {
                pauseTimer = Rng.Range(SitMin, SitMax);
                sitLookTimer = 0f;
            }
        }
        return false;
    }

    // A long sit: every few seconds it looks another way or just stands, and turns a little on the spot
    // (the same as sitting on a rock). The animator's idle acts (preen, scratch...) play in between.
    private void LookAboutWhileSitting(float dt)
    {
        sitLookTimer -= dt;
        if (sitLookTimer <= 0f)
        {
            sitLookTimer = Rng.Range(1.2f, 3f);
            pausePose = Rng.Chance(0.6) ? BirdPose.LookAround : BirdPose.Idle;
            wanderAngle = ParentBird.Heading + Rng.Range(-1.5f, 1.5f);
        }
        TurnToward(HeadingVector(wanderAngle), dt * 0.4f);
    }

    private static BirdPose PickPausePose()
    {
        float roll = Rng.Range(0f, 1f);
        if (roll < 0.5f) return BirdPose.Peck;
        if (roll < 0.8f) return BirdPose.LookAround;
        return BirdPose.Idle;
    }

    // perched: eating up on a feeder, so it stays at the height it's at instead of standing on the dirt.
    public void PeckAt(Vector3 foodPos, float dt, bool perched)
    {
        TurnToward(DirectionTo(foodPos), dt);
        AdvancePeck(dt);
        ParentBird.Pose = BirdPose.Peck;
        if (!perched) PutOnGround();
    }

    // Moves the peck rhythm along, with a tap sound each time the beak reaches the ground.
    // BirbAnimator draws the head lowest when sin(HopPhase) is at its peak or trough,
    // which is once every half turn (PI), starting a quarter turn in.
    private void AdvancePeck(float dt)
    {
        float before = ParentBird.HopPhase;
        ParentBird.HopPhase += dt * PeckRate;
        if (BeakTaps(before) != BeakTaps(ParentBird.HopPhase)) Sounds.PlayPeck(ParentBird.Position);
    }

    private static int BeakTaps(float phase) => (int)MathF.Floor((phase - MathF.PI / 2f) / MathF.PI);

    // The bird stays on the ground; the hop you see is added when it's drawn (BirbAnimator).
    private void StepForward(float speed, float dt)
    {
        Bird bird = ParentBird;
        Vector2 dir = HeadingVector(bird.Heading);
        float travel;

        if (bird.Gait == Gait.Walk)
        {
            bird.HopPhase += dt * speed * WalkRate;
            bird.Pose = BirdPose.Walk;
            travel = speed;
        }
        else
        {
            bird.HopPhase += dt * speed * HopRate;
            bird.Pose = BirdPose.Hop;
            // Only moves while in the air, faster to make up for the rests, so the average speed is the same.
            travel = HopProgress(bird.HopPhase) < HopAirShare ? speed / HopAirShare : 0f;
        }

        bird.Position = OnGround(new Vector3(bird.Position.X + dir.X * travel * dt, 0f, bird.Position.Z + dir.Y * travel * dt));
        LeaveWadeRipple(dt);
    }

    // How far through the current hop the bird is, 0 to 1.
    public static float HopProgress(float phase)
    {
        float hops = phase / MathF.PI;
        return hops - MathF.Floor(hops);
    }

    private void PutOnGround()
    {
        ParentBird.Position = OnGround(ParentBird.Position);
    }

    // The same spot with its Y set so this bird's feet touch the ground there.
    private Vector3 GroundedAt(Vector3 spot) => new Vector3(spot.X, ParentBird.StandY(spot.X, spot.Z), spot.Z);

    // A spot on the ground kept off the rocks and out of the water, at the height its feet stand.
    // A bather may go into the shallows (up to WadeDepth). Any other bird that's in the water (a bath cut short)
    // can't go any deeper than it is, and PoolForce walks it out; a roosting one steps straight out.
    // In the water it stands lower, so its legs are under the surface.
    private Vector3 OnGround(Vector3 spot)
    {
        Bird bird = ParentBird;
        spot = Rock.PushOut(spot, RockRoom);

        float now = Pool.Distance(bird.Position);
        bool wading = bathTrip && (water == WaterVisit.Going || water == WaterVisit.Bathing);
        float margin = wading ? -WadeDepth : bird.Asleep ? PoolRoom : MathF.Min(PoolRoom, now - 0.001f);
        bool sipping = !bathTrip && (water == WaterVisit.Going || water == WaterVisit.Sipping);
        if (sipping) margin = MathF.Min(margin, waterStand);
        spot = Pool.PushOut(spot, margin);

        float depth = -Pool.Distance(spot);
        float sink = depth > 0f ? Math.Clamp(depth / WadeDepth, 0f, 1f) * SinkShare * bird.GroundY : 0f;
        return new Vector3(spot.X, bird.StandY(spot.X, spot.Z) - sink, spot.Z);
    }

    // ---------------- FLOCKING ----------------

    // Same-type birds nearby pull together (cohesion) and face the same way (alignment).
    // All birds push apart when too close (separation). One loop does all three.
    private Vector2 FlockForce()
    {
        Bird bird = ParentBird;
        Vector2 center = Vector2.Zero;
        Vector2 alignment = Vector2.Zero;
        Vector2 force = Vector2.Zero;
        int neighbors = 0;

        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == bird || other.IsFlying) continue;

            Vector2 away = MathEx.Flat(bird.Position) - MathEx.Flat(other.Position);
            float dist = away.Length();
            force += SeparationPush(away, dist, bird.Nature.PersonalSpace);

            if (other.Species == bird.Species && dist < NeighborRadius)
            {
                center += MathEx.Flat(other.Position);
                alignment += HeadingVector(other.Heading);
                neighbors++;
            }
        }

        if (neighbors > 0)
        {
            center /= neighbors;
            Vector2 toCenter = center - MathEx.Flat(bird.Position);
            if (toCenter.LengthSquared() > 0.0001f)
            {
                force += Vector2.Normalize(toCenter) * 0.5f;
            }
            force += Vector2.Normalize(alignment + new Vector2(0.0001f, 0)) * 0.4f;
        }
        return force;
    }

    private Vector2 SeparationForce()
    {
        Bird bird = ParentBird;
        Vector2 push = Vector2.Zero;

        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == bird || other.IsFlying) continue;

            Vector2 away = MathEx.Flat(bird.Position) - MathEx.Flat(other.Position);
            push += SeparationPush(away, away.Length(), bird.Nature.PersonalSpace);
        }
        return push;
    }

    // The push away from one other bird: zero outside personal space, stronger the closer it is.
    // space: how much room this bird wants (1 average). A shy bird's space is wider and pushes harder at the same distance.
    private static Vector2 SeparationPush(Vector2 away, float dist, float space)
    {
        if (dist <= 0.001f || dist >= SeparationRadius * space) return Vector2.Zero;
        return away / (dist * dist) * 0.15f * space;
    }

    // The same for the pool: a push out and along the shore, so birds walk around the water instead of into it.
    // Strongest for a bird already in it (a bath cut short), so it wades out.
    private Vector2 PoolForce()
    {
        Pool? pool = Pool.Current;
        if (pool == null) return Vector2.Zero;

        Vector2 here = MathEx.Flat(ParentBird.Position);
        float d = pool.DistanceAt(here);
        if (d >= PoolSteerReach) return Vector2.Zero;

        Vector2 outward = pool.OutwardAt(here);
        if (d < 0f) return outward * 3f;
        Vector2 around = new Vector2(-outward.Y, outward.X);
        if (Vector2.Dot(around, HeadingVector(ParentBird.Heading)) < 0f) around = -around;
        return (outward + around) * (1f - d / PoolSteerReach) * 3f;
    }

    // A pull back toward home once the bird strays past SimTuning.HomeRadius, growing the further it goes,
    // plus a strong push inward near the world's edge, so wandering birds stay where they can be seen again.
    private Vector2 HomeForce()
    {
        Bird bird = ParentBird;
        Vector2 force = Vector2.Zero;

        if (bird.HasHome)
        {
            Vector2 toHome = MathEx.Flat(bird.Home) - MathEx.Flat(bird.Position);
            float dist = toHome.Length();
            float homeRadius = SimTuning.Now.HomeRadius * bird.Nature.HomeRadius;
            if (dist > homeRadius) force += toHome / dist * MathF.Min((dist - homeRadius) / homeRadius, 1f) * 1.5f;
        }

        float limit = World.Instance.HalfSize - EdgeMargin;
        Vector2 pos = MathEx.Flat(bird.Position);
        if (MathF.Abs(pos.X) > limit) force.X -= MathF.Sign(pos.X) * (MathF.Abs(pos.X) - limit) / EdgeMargin * 3f;
        if (MathF.Abs(pos.Y) > limit) force.Y -= MathF.Sign(pos.Y) * (MathF.Abs(pos.Y) - limit) / EdgeMargin * 3f;
        return force;
    }

    // True if another bird is eating at this food, or on its way to it, that this bird minds (see Company).
    // Seed in a feeder is one food, so this also covers the free perch beside a taken one.
    private bool IsBusy(Food food)
    {
        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == ParentBird || other.TargetFood != food) continue;
            if ((other.State is BirdState.SeekingFood or BirdState.Eating) && Minds(other)) return true;
        }
        return false;
    }

    // Whether this bird would rather not be near the other one.
    private bool Minds(Bird other)
    {
        return ParentBird.Nature.Company switch
        {
            Company.Alone => true,
            Company.KinOnly => other.Species != ParentBird.Species,
            _ => false,
        };
    }

    // ---------------- ARRIVING & LEAVING ----------------

    public void UpdateArriving(float dt)
    {
        Bird bird = ParentBird;

        if (bird.ArrivingByAir)
        {
            // Almost down: beside whoever is standing there by now
            if (Vector3.Distance(bird.Position, bird.FlightTarget) < ArrivalLook) bird.FlightTarget = ClearOfBirds(bird.FlightTarget);
            if (FlyToward(bird.FlightTarget, dt))
            {
                PutOnGround();
                bird.State = BirdState.Wandering;
                if (!bird.HasHome) bird.SetHome(bird.Position);
            }
        }
        else
        {
            TurnToward(DirectionTo(bird.FlightTarget), dt);
            StepForward(bird.Speed, dt);

            if (World.Instance.IsInside(bird.Position, -3f))
            {
                bird.State = BirdState.Wandering;
                if (!bird.HasHome) bird.SetHome(bird.Position);
            }
        }
    }

    public void PickLeavingTarget()
    {
        // Fly off in roughly the direction the bird is already facing, up and out of the world.
        perchRock = null;
        flitting = false;
        crossing = false;
        EndWaterVisit();
        float angle = ParentBird.Heading + Rng.Range(-0.8f, 0.8f);
        Vector2 dir = HeadingVector(angle);
        float dist = World.Instance.HalfSize * 2f;
        ParentBird.FlightTarget = new Vector3(
            ParentBird.Position.X + dir.X * dist, 14f, ParentBird.Position.Z + dir.Y * dist);
    }

    public void UpdateLeaving(float dt)
    {
        FlyToward(ParentBird.FlightTarget, dt);

        if (ParentBird.Position.Y >= 12f)
        {
            ParentBird.Remove();
        }
    }

    // Moves straight toward a 3D point. Returns true on arrival.
    public bool FlyToward(Vector3 target, float dt)
    {
        Bird bird = ParentBird;
        bird.Pose = BirdPose.Fly;
        Vector3 toTarget = target - bird.Position;
        float dist = toTarget.Length();
        float step = FlySpeed * dt;

        if (dist <= step)
        {
            bird.Position = target;
            return true;
        }

        Vector3 dir = toTarget / dist;
        Vector3 next = bird.Position + dir * step;
        next.Y = MathF.Max(next.Y, StandOrRockY(next.X, next.Z));    // over a rock it skims the top instead of cutting through
        bird.Position = next;
        TurnToward(MathEx.Flat(dir), dt);
        return false;
    }

    // ---------------- HELPERS ----------------

    // The best food within range. Tastier food counts as closer, so a bird will walk past
    // seed it barely likes to reach seed it loves (distance is divided by taste).
    // A feeder the bird likes counts as closer still (divided by the feeder's appeal too),
    // and so does food holding the bird's own favorite seed (divided by favoritePull), and food at one of its learned
    // feeding spots (divided by Bird.SpotPull).
    // A shy bird (Nature.Company) counts food with a bird it minds at it as farther, so it eats elsewhere when it can.
    // A Particular bird goes for the best pile that has its favorite seed over any other, unless it is starving.
    public Food? FindNearestFood(float range, SeedType favoriteSeed, float favoritePull)
    {
        bool shy = ParentBird.Nature.Company != Company.Anyone;
        Food? best = null;
        float bestScore = float.MaxValue;
        Food? bestWithFavorite = null;
        float bestFavoriteScore = float.MaxValue;
        Species type = ParentBird.Species;

        foreach (Food food in World.Instance.GetAllEntities<Food>())
        {
            if (!food.IsLanded || food.IsFullyEaten) continue;
            if (food == ParentBird.ShunnedFood) continue;    // it just lost a squabble there
            if (food.Feeder != null && !food.Feeder.HasRoomFor(ParentBird)) continue;    // every perch taken

            SeedType? favorite = food.FavoriteFor(type);
            if (favorite == null) continue;

            float dist = Vector2.Distance(MathEx.Flat(food.Position), MathEx.Flat(ParentBird.Position));
            if (dist > range) continue;

            float score = dist / (type.TasteFor(favorite.Value) * food.AppealFor(type));
            bool hasFavorite = food.HasFresh(favoriteSeed);
            if (hasFavorite) score /= favoritePull;
            if (ParentBird.AtSpot(food.Position)) score /= Bird.SpotPull;    // where it learned you feed it (Bird.Spots.cs)
            if (shy && score < bestScore && IsBusy(food)) score *= BusyFoodPenalty;
            if (score < bestScore)
            {
                best = food;
                bestScore = score;
            }
            if (hasFavorite && score < bestFavoriteScore)
            {
                bestWithFavorite = food;
                bestFavoriteScore = score;
            }
        }

        if (ParentBird.Nature.Particular && bestWithFavorite != null && !ParentBird.IsStarving()) return bestWithFavorite;
        return best;
    }

    // A short low flight to a spot on the ground beside this one, kept off the rocks and out of the water.
    // UpdateWalking flies it; Flitting is true until it lands.
    public void FlitTo(Vector3 spot, float speed = FlySpeed)
    {
        flitFrom = ParentBird.Position;
        flitTo = ClearOfBirds(GroundedAt(Obstacles.PushOut(new Vector3(spot.X, 0f, spot.Z), RockRoom, PoolRoom)));
        flitSpeed = speed;
        flitting = true;
        crossing = false;    // a flit replaces a creek hop, never runs beside it
    }

    // Turns on the spot toward a point (looking up at seed it noticed, squaring up to a rival).
    public void FaceToward(Vector3 point, float dt) => TurnToward(DirectionTo(point), dt);

    // A step on foot toward a point, around birds, rocks and water.
    public void HopToward(Vector3 point, float dt)
    {
        TurnToward(DirectionTo(point) * 2f + SeparationForce() + AroundBirds() + RockForce() + PoolForce(), dt);
        StepForward(ParentBird.Speed, dt);
    }

    public bool IsCloseTo(Vector3 point, float distance)
    {
        return Vector2.Distance(MathEx.Flat(point), MathEx.Flat(ParentBird.Position)) <= distance;
    }

    private void TurnToward(Vector2 desired, float dt)
    {
        if (desired.LengthSquared() < 0.0001f) return;

        float targetAngle = MathF.Atan2(desired.X, desired.Y);
        float diff = targetAngle - ParentBird.Heading;
        diff = MathF.Atan2(MathF.Sin(diff), MathF.Cos(diff));   // wrap to -PI..PI

        float maxTurn = TurnRate * dt;
        ParentBird.Heading += Math.Clamp(diff, -maxTurn, maxTurn);
    }

    private Vector2 DirectionTo(Vector3 point)
    {
        Vector2 d = MathEx.Flat(point) - MathEx.Flat(ParentBird.Position);
        return d.LengthSquared() > 0.0001f ? Vector2.Normalize(d) : Vector2.Zero;
    }

    private static Vector2 HeadingVector(float angle) => new Vector2(MathF.Sin(angle), MathF.Cos(angle));
}
