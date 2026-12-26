using System.Numerics;

// What a bird shows over its head when it starts eating seed you poured: a small sparkle, or a heart when it's its favorite seed.
// An old friend coming back shows the heart too (Bird.Acts.cs).
public enum BirdMark { None, Seed, Heart }

// The bird's reactions to the seed you pour (Core 1, 5.43), a partial class with Bird.cs:
// - Noticing: your seed lands and it looks up toward it for a moment, then hops over, or flies if it's far (Noticing.cs picks who).
// - Glancing: a bird that has no use for your seed right now still turns its head as it lands; now and then one hops closer,
//   looks again and leaves it be (Noticing.cs picks who, once a pour).
// - Squabbling: reaching fresh seed with another bird already eating there, the two may square up; the bolder bird
//   (Nerve, TraitEffects.Boldness, then size) keeps the pile, the other flaps off and keeps away from it for a while.
// - The mark: a sparkle or a heart over it on the first bite of a meal that's your seed (ChatMessages draws it). No log line.
public partial class Bird
{
    // NOTICING
    private Food? noticed;                         // seed it has seen land and is looking up at
    private float noticeLeft;                      // seconds of looking before it sets off
    private const float LookMin = 0.4f;            // the shortest look, for a bird right beside the seed
    private const float LookPerUnit = 0.05f;       // farther birds look a little longer, so the nearest set off first
    private const float LookJitter = 0.5f;
    private const float FlyOverReach = 6f;         // farther than this from the seed, it flies over instead of hopping
    private const float FlyOverSpeed = 3.6f;
    private const float PeckishMargin = 0.25f;     // a just-filled feeder draws birds this far below full, not only hungry ones

    // GLANCING
    private Vector3? glanceAt;                     // where the seed it turns its head to landed
    private float glanceWait;                      // seconds until it does (each bird its own, so they don't all turn at once)
    private float glanceLeft;                      // seconds of looking left
    private bool goesCloser;                       // then it hops over for a look
    private float closerLeft;                      // seconds it gives itself to get there
    private float glanceRest;                      // it won't glance again until this runs out
    private const float GlanceWaitMin = 0.2f, GlanceWaitMax = 0.45f;
    private const float GlanceMin = 0.8f, GlanceMax = 1.4f;
    private const float GlanceRest = 10f;
    private const float CloserStop = 1.1f, CloserTime = 6f;    // how near the seed it stops, and how long it tries

    // SQUABBLING
    private Bird? rival;                           // the bird it's squaring up to, or null
    private float squabbleLeft;
    private bool losesSquabble;                    // decided when it starts, so both birds agree
    private float squabbleCooldown;                // it won't squabble again until this runs out
    public Food? ShunnedFood { get; private set; } // the pile it just lost; BirdMover.FindNearestFood skips it until shunLeft runs out
    private float shunLeft;
    private const float SquabbleTime = 1.1f;
    private const float SquabbleRest = 20f;        // seconds before the same bird squabbles again
    private const float ShunTime = 12f;
    private const float CrowdShunTime = 6f;        // the same after finding no room at a pile
    private const float FreshAge = 30f;            // seed younger than this (seconds since it landed) is worth a squabble
    private const float RivalReach = 1.2f;         // how close the other bird must be
    private const float BackOff = 1.6f, BackOffSpeed = 2.4f;    // how far and how fast the loser flaps away

    // THE MARK (read by ChatMessages)
    public BirdMark Mark { get; private set; }
    public float MarkAge { get; private set; }     // seconds since it appeared
    public const float MarkLife = 2.4f;
    private bool markedThisMeal;                   // only a meal's first bite can show one

    // Timers that run whatever the bird is doing: the mark fades, the squabble rest and the shunned pile wear off.
    private void TickReactions(float dt)
    {
        if (Mark != BirdMark.None)
        {
            MarkAge += dt;
            if (MarkAge >= MarkLife) Mark = BirdMark.None;
        }
        squabbleCooldown = MathF.Max(0f, squabbleCooldown - dt);
        glanceRest = MathF.Max(0f, glanceRest - dt);
        if (shunLeft > 0f)
        {
            shunLeft -= dt;
            if (shunLeft <= 0f) ShunnedFood = null;
        }
    }

    // ---------------- NOTICING ----------------

    // Whether it would look up at your seed landing here: wandering on the ground, awake, not busy with water, a hawk
    // or another flight, and hungry (or only peckish, when rush is set: a feeder you just filled). A Particular bird
    // only turns its head for its favorite seed, unless it is starving.
    public bool CouldNotice(Food food, bool rush)
    {
        if (State != BirdState.Wandering || noticed != null || Asleep || IsFlying || Frozen) return false;
        if (Mover.OnWaterTrip || Mover.Flitting) return false;
        if (food == ShunnedFood || !CanEat(food)) return false;
        if (food.Feeder != null && !food.Feeder.HasRoomFor(this)) return false;
        if (Nature.Particular && !food.HasFresh(FavoriteSeed) && !IsStarving()) return false;
        return IsHungry() || (rush && Hunger < Nature.FullAt - PeckishMargin);
    }

    // It has seen your seed land this far away: it looks toward it for a moment before it goes.
    public void Notice(Food food, float distance)
    {
        noticed = food;
        noticeLeft = LookMin + distance * LookPerUnit + Rng.Range(0f, LookJitter);
    }

    // Looking up at seed it saw land: it stands and turns toward it, then sets off, flying over if it's far.
    // False when it isn't looking at any (or the seed went), so the rest of its wandering update runs.
    private bool UpdateNoticing(float dt)
    {
        if (noticed == null) return false;
        if (noticed.IsGone || noticed.IsFullyEaten || !CanEat(noticed) || Asleep || IsFlying)
        {
            noticed = null;
            return false;
        }

        Mover.FaceToward(noticed.Position, dt);
        Pose = BirdPose.LookAround;
        noticeLeft -= dt;
        if (noticeLeft > 0f) return true;

        Food food = noticed;
        noticed = null;
        FlyOverTo(food);
        return true;
    }

    // ---------------- GLANCING ----------------

    // Whether it would turn its head for seed it isn't coming for: up and about on the ground with nothing pressing.
    public bool CouldGlance() => State == BirdState.Wandering && noticed == null && glanceAt == null && glanceRest <= 0f && act == null
        && !Asleep && !IsFlying && !Frozen && !Mover.OnWaterTrip && !Mover.Flitting;

    public void Glance(Vector3 at, bool comesCloser)
    {
        glanceAt = at;
        glanceWait = Rng.Range(GlanceWaitMin, GlanceWaitMax);
        glanceLeft = Rng.Range(GlanceMin, GlanceMax);
        goesCloser = comesCloser;
        closerLeft = CloserTime;
        glanceRest = GlanceRest;
    }

    // Standing and looking, then maybe hopping over for another look. False while it isn't doing either, so the rest of its
    // wandering update runs; a need or anything bigger ends it.
    private bool UpdateGlance(float dt)
    {
        if (glanceAt is not Vector3 at) return false;
        if (Asleep || IsFlying || Mover.OnWaterTrip || Mover.Flitting || IsHungry())
        {
            glanceAt = null;
            return false;
        }
        glanceWait -= dt;
        if (glanceWait > 0f) return false;

        if (glanceLeft > 0f)
        {
            glanceLeft -= dt;
            Mover.FaceToward(at, dt);
            Pose = BirdPose.LookAround;
            return true;
        }
        if (goesCloser && closerLeft > 0f && !Mover.IsCloseTo(at, CloserStop))
        {
            closerLeft -= dt;
            Mover.HopToward(at, dt);
            return true;
        }
        if (goesCloser)
        {
            goesCloser = false;    // there, or as near as it gets: one more look
            glanceLeft = GlanceMin;
            return true;
        }
        glanceAt = null;
        return false;
    }

    // ---------------- SQUABBLING ----------------

    // Just reached fresh seed on the ground: if another bird is already eating it close by, the two may square up
    // (SimTuning.SquabbleChance, times both birds' Boldness). One roll per arrival.
    private void TryStartSquabble()
    {
        if (TargetFood is not Food food || squabbleCooldown > 0f || !IsFresh(food)) return;

        foreach (Bird other in World.Instance.GetAllEntities<Bird>())
        {
            if (other == this || other.TargetFood != food || other.State != BirdState.Eating) continue;
            if (other.rival != null || other.squabbleCooldown > 0f || other.IsFlying) continue;
            if (!Mover.IsCloseTo(other.Position, RivalReach)) continue;

            float chance = SimTuning.Now.SquabbleChance * (Nature.Boldness + other.Nature.Boldness) * 0.5f;
            if (!Rng.Chance(chance)) return;

            float mine = Nature.Boldness * Size * Rng.Range(0.8f, 1.2f);
            float theirs = other.Nature.Boldness * other.Size * Rng.Range(0.8f, 1.2f);
            StartSquabble(other, mine < theirs);
            other.StartSquabble(this, mine >= theirs);
            return;
        }
    }

    private void StartSquabble(Bird other, bool loses)
    {
        rival = other;
        losesSquabble = loses;
        squabbleLeft = SquabbleTime;
        act = null;
        squabbleCooldown = SquabbleRest;
    }

    // Leaves a pile and keeps off it for a while.
    private void ShunPile(Food food, float seconds)
    {
        ShunnedFood = food;
        shunLeft = seconds;
        ForgetFood();
    }

    // Seed on this pile landed within FreshAge seconds.
    private static bool IsFresh(Food food) => food.Layers.Any(layer => layer.Amount > 0.01f && layer.Age < FreshAge);

    // Facing its rival, puffed up, for a moment. Then the loser flaps off a little way and keeps off that pile for a while;
    // the winner calls out and goes back to eating. False when it isn't squabbling.
    private bool UpdateSquabble(float dt)
    {
        if (rival == null) return false;
        if (State != BirdState.Eating || TargetFood is not Food food)
        {
            rival = null;    // something else came up (it left, the pile was eaten or moved)
            return false;
        }

        Mover.FaceToward(rival.Position, dt);
        Pose = BirdPose.Squabble;
        squabbleLeft -= dt;
        if (squabbleLeft > 0f) return true;

        rival = null;
        if (losesSquabble)
        {
            ShunPile(food, ShunTime);
            Vector2 away = MathEx.Flat(Position) - MathEx.Flat(food.Position);
            if (away.LengthSquared() < 0.0001f) away = new Vector2(MathF.Sin(Heading), MathF.Cos(Heading));
            away = Vector2.Normalize(away) * BackOff;
            Mover.FlitTo(Position + new Vector3(away.X, 0f, away.Y), BackOffSpeed);
        }
        else
        {
            Call();
            eatTimer = 0f;
        }
        return true;
    }

    // ---------------- THE MARK ----------------

    // Starts the mark over its head.
    private void ShowMark(BirdMark mark)
    {
        Mark = mark;
        MarkAge = 0f;
    }
}
