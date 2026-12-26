using System.Numerics;

// A feeder standing on the dirt. Seed poured over it is caught (see Food) and kept fresh,
// and birds perch on it to eat. Its seed is an ordinary Food pile sitting inside it,
// so birds find and eat it the same way as seed on the ground.
// A feeder can be picked up and set down somewhere else; its seed goes with it.
public class Feeder : Entity
{
    public FeederStyle Style { get; }
    public FeederInfo Info => Feeders.Get(Style);
    public int Look { get; init; }                // which color and port shape a tube has (FeederModel.Tubes); a tray has only one

    public Food? Seed { get; private set; }       // null when empty
    public float Held => Seed?.Total ?? 0f;
    public bool InWorld { get; private set; }     // false while it's being carried

    // Who is on each perch (only for feeders with perches; not saved, birds find their way back after a load)
    private readonly Bird?[] perched;

    public Feeder(FeederStyle style)
    {
        Style = style;
        perched = new Bird?[Info.Perches];
    }

    // FOR DRAWING ONLY (not saved): the seed level as shown, which rises smoothly to Held as seed runs in instead of
    // jumping, and a springy dip (a share of the full level) when a bird takes a bite, settling back with a small overshoot.
    public float ShownHeld { get; private set; }
    public float Slump { get; private set; }
    private float slumpSpeed;
    private bool shownSet;
    private const float RiseShare = 0.8f;          // of the capacity per second, rising
    private const float FallShare = 2f;            // and going down
    private const float SlumpKick = 0.5f;          // how hard a bite pushes the level down
    private const float SlumpSpring = 120f, SlumpDamping = 9f;

    public override void Update(float dt)
    {
        if (Seed != null && Seed.IsFullyEaten) Seed = null;
        FreeLeftPerches();
        UpdateShownLevel(dt);
    }

    // Eases the shown level toward the real one and lets a bite's dip spring back.
    private void UpdateShownLevel(float dt)
    {
        if (!shownSet) { ShownHeld = Held; shownSet = true; }    // a loaded feeder starts full, not filling
        float rate = (Held > ShownHeld ? RiseShare : FallShare) * Info.Capacity;
        ShownHeld = MathEx.Approach(ShownHeld, Held, rate * dt);
        slumpSpeed += (-SlumpSpring * Slump - SlumpDamping * slumpSpeed) * dt;
        Slump += slumpSpeed * dt;
    }

    // A bird took a bite: the seed level dips.
    public void Nudge() => slumpSpeed += SlumpKick;

    // ---------------- PERCHES ----------------

    // A perch is freed once its bird is gone, is no longer going for this feeder's seed, or has stopped eating.
    private void FreeLeftPerches()
    {
        for (int i = 0; i < perched.Length; i++)
        {
            Bird? bird = perched[i];
            if (bird == null) continue;
            bool stillHere = World.Instance.Contains(bird) && Seed != null && bird.TargetFood == Seed
                             && bird.State is BirdState.SeekingFood or BirdState.Eating;
            if (!stillHere) perched[i] = null;
        }
    }

    // True if the bird already has a perch here, a perch is free, or this feeder has no perches to run out of.
    public bool HasRoomFor(Bird bird)
    {
        if (perched.Length == 0) return FreeSide(bird) != null;
        return Array.IndexOf(perched, bird) >= 0 || Array.IndexOf(perched, null) >= 0;
    }

    // Where the bird stands to eat, or null if every perch is taken.
    // No perches (a tray): on the side it came from, or the nearest side with room, PerchRadius out from the middle.
    // Perches: it takes the free one nearest to it, and stands on the rod's end facing in, as far out as its beak needs
    // to just reach the feeding port (so a big bird sits further out than a small one).
    public Vector3? TakePerch(Bird bird)
    {
        if (perched.Length == 0) return FreeSide(bird) is Vector2 side ? PerchSpot(side, bird.GroundY) : null;

        int slot = Array.IndexOf(perched, bird);
        if (slot < 0)
        {
            float bestDistance = float.MaxValue;
            for (int i = 0; i < perched.Length; i++)
            {
                if (perched[i] != null) continue;
                float distance = Vector3.Distance(bird.Position, RodEnd(i, Info.RodReach));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    slot = i;
                }
            }
            if (slot < 0) return null;
            perched[slot] = bird;
        }

        float reach = Math.Clamp(Info.PortRadius + bird.BeakReach, Info.PortRadius + 0.05f, Info.RodReach);
        return RodEnd(slot, reach) + new Vector3(0f, bird.GroundY, 0f);
    }

    // A point on the rod, this far out on perch slot's side, at the height of its top (where the feet go).
    private Vector3 RodEnd(int slot, float distance)
    {
        float side = slot == 0 ? 1f : -1f;
        return new Vector3(Position.X + side * distance, Position.Y + Info.PerchHeight, Position.Z);
    }

    // Takes as much of the falling seed as fits. Returns what didn't fit, to spill onto the dirt.
    // impactSpeed: how fast it was falling (for the landing bounce in the tray). poured: the player poured it (SeedLayer.Poured), in this stream.
    public Dictionary<SeedType, float> Catch(Dictionary<SeedType, float> falling, float impactSpeed = 0f, bool poured = false, SeedStream? stream = null)
    {
        float total = falling.Values.Sum();
        float share = total <= 0f ? 0f : MathF.Min(1f, (Info.Capacity - Held) / total);

        Dictionary<SeedType, float> taken = new();
        Dictionary<SeedType, float> spilled = new();
        foreach ((SeedType seed, float amount) in falling)
        {
            if (amount * share > 0.01f) taken[seed] = amount * share;
            if (amount * (1f - share) > 0.01f) spilled[seed] = amount * (1f - share);
        }

        if (taken.Count > 0)
        {
            if (Seed == null || Seed.IsFullyEaten)
            {
                Seed = new Food(SeedSpot, taken, this, impactSpeed, poured: poured, stream: stream);
                World.Instance.AddEntity(Seed);
            }
            else
            {
                Seed.AddSeed(taken, impactSpeed, poured, stream);
            }
        }
        return spilled;
    }

    // At a feeder without perches: the side (a direction out from the middle) nearest to where the bird is coming from
    // where it can stand facing in without standing inside a bird already eating there. Null when there is no room.
    private Vector2? FreeSide(Bird bird)
    {
        Vector2 middle = MathEx.Flat(Position);
        Vector2 away = MathEx.Flat(bird.Position) - middle;
        float from = away.LengthSquared() > 0.0001f ? MathF.Atan2(away.X, away.Y) : 0f;
        for (int i = 0; i < SidesTried; i++)
        {
            float angle = from + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * MathF.Tau / SidesTried;
            Vector2 side = new(MathF.Sin(angle), MathF.Cos(angle));
            bool free = true;
            foreach (Bird other in World.Instance.GetAllEntities<Bird>())
            {
                if (other == bird || other.EatingAt is not Vector3 spot || other.TargetFood != Seed) continue;
                Vector2 at = MathEx.Flat(spot), inward = middle - at;
                if (BirdBody.Overlap(bird.Body, middle + side * Info.PerchRadius, angle + MathF.PI, other.Body, at, MathF.Atan2(inward.X, inward.Y), out _) <= 0f) continue;
                free = false;
                break;
            }
            if (free) return side;
        }
        return null;
    }
    private const int SidesTried = 24;

    // Where a bird stands to eat on that side of a feeder without perches.
    private Vector3 PerchSpot(Vector2 away, float birdGroundY)
    {
        return new Vector3(
            Position.X + away.X * Info.PerchRadius,
            Position.Y + Info.PerchHeight + birdGroundY,
            Position.Z + away.Y * Info.PerchRadius);
    }

    // Lifts the feeder (and its seed) out of the world. Birds heading for its seed give up.
    public void PickUp()
    {
        InWorld = false;
        World.Instance.RemoveEntity(this);
        if (Seed == null) return;

        World.Instance.RemoveEntity(Seed);
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (bird.TargetFood == Seed) bird.ForgetFood();
        }
    }

    public void PlaceAt(Vector3 groundPoint)
    {
        Position = Terrain.OnGround(groundPoint);
        InWorld = true;
        World.Instance.AddEntity(this);
        if (Seed == null) return;

        Seed.Position = SeedSpot;
        World.Instance.AddEntity(Seed);
    }

    private Vector3 SeedSpot => Position + new Vector3(0f, Info.SeedHeight, 0f);

    // ---------------- SAVING (see SaveGame.cs) ----------------

    public FeederSave ToSave() => new()
    {
        Style = Style,
        Look = Look,
        Position = Position,
        Seed = Seed != null && !Seed.IsFullyEaten ? new(Seed.Contents) : null,
    };

    // Comes back out of the world, holding its seed: the caller sets it down (PlaceAt) or hands it to the player to carry.
    // look: for a save from before tubes had colors (5.77), which kept none.
    public static Feeder FromSave(FeederSave save, int look)
    {
        Feeder feeder = new Feeder(save.Style) { Position = save.Position, Look = save.Look ?? look };
        if (save.Seed != null && save.Seed.Count > 0)
        {
            feeder.Seed = new Food(feeder.SeedSpot, new(save.Seed), feeder, age: Food.SettledAge);
        }
        return feeder;
    }
}

// Feeders bought at the store wait here until they're set down, then one at a time follows the mouse.
// Clicking a feeder in the box picks it up again to move it.
public class FeederPlacer
{
    private const float MinSpacing = 0.3f;    // gap kept between feeders' edges

    private readonly Queue<FeederStyle> bought = new();
    public Feeder? Carried { get; private set; }

    public void AddBought(FeederStyle style) => bought.Enqueue(style);
    public IEnumerable<FeederStyle> Bought => bought;

    // The look the next tube bought will have: the one the garden has fewest of. The shop shows it.
    public int NextLook() => LookAfter(bought.Count(style => style == FeederStyle.Tube));

    // The rarest look once this many more tubes have been handed over.
    private int LookAfter(int more)
    {
        int[] have = new int[FeederModel.TubeLooks];
        foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>())
            if (feeder.Style == FeederStyle.Tube) have[feeder.Look % have.Length]++;
        if (Carried is { Style: FeederStyle.Tube } inHand) have[inHand.Look % have.Length]++;
        for (; more > 0; more--) have[Array.IndexOf(have, have.Min())]++;
        return Array.IndexOf(have, have.Min());
    }

    // From a save: the feeders still waiting, and the one in hand (or null).
    public void Restore(List<FeederStyle> waiting, Feeder? carried)
    {
        bought.Clear();
        foreach (FeederStyle style in waiting) bought.Enqueue(style);
        Carried = carried;
    }

    // The next bought feeder is handed over once the box shows the birds.
    public void Update(bool birdsShowing)
    {
        if (Carried != null || bought.Count == 0 || !birdsShowing) return;

        FeederStyle style = bought.Dequeue();
        Carried = new Feeder(style) { Look = LookAfter(0) };
        ClickNotes.Say($"Click the dirt to set down the {Carried.Info.Name}.");
    }

    public void PickUp(Feeder feeder)
    {
        if (Carried != null) return;
        feeder.PickUp();
        Carried = feeder;
        ClickNotes.Say($"Picked up the {feeder.Info.Name}. Click the dirt to set it down.");
    }

    // Returns false (and says why) if another feeder, a rock or the pool is in the way.
    public bool TryPlace(Vector3 groundPoint)
    {
        if (Carried == null) return false;

        foreach (Feeder other in World.Instance.GetAllEntities<Feeder>())
        {
            float gap = Vector2.Distance(MathEx.Flat(groundPoint), MathEx.Flat(other.Position));
            if (gap < Carried.Info.FootRadius + other.Info.FootRadius + MinSpacing)
            {
                ClickNotes.Say("Too close to another feeder.");
                return false;
            }
        }

        if (Rock.At(groundPoint, Carried.Info.FootRadius + MinSpacing) != null)
        {
            ClickNotes.Say("Too close to a rock.");
            return false;
        }

        if (Pool.IsWater(groundPoint, Carried.Info.FootRadius + MinSpacing))
        {
            ClickNotes.Say("Too close to the water.");
            return false;
        }

        Carried.PlaceAt(groundPoint);
        Carried = null;
        ClickNotes.Clear();
        return true;
    }
}
