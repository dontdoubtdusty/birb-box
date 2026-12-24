using System.Numerics;

// A rock lying in the garden. Placed when a new world is made and saved with it; it never moves.
// Seen from above it's a circle (Radius) to everything that keeps off it. Its shape (RockShape) comes from its size and its
// Look, so it is always the same one, and HeightAt gives the top of it anywhere.
// Birds walk around rocks and sometimes hop up to sit on one (BirdMover). Seed that lands on a rock rolls off (Food).
// The grass under a rock never wears, and grows a little lusher in a ring around it (GroundWear).
public class Rock : Entity
{
    // TUNING
    private const int BigRocks = 3;                // 3 and 4-7 since the 72x72 world (5.32), to keep about the same spread
    private const int SmallRocksMin = 4, SmallRocksMax = 7;
    private const float RockGap = 1.2f;            // space kept between rocks' edges, so birds can pass between
    private const float FeederGap = 0.8f;          // space kept between a rock and a feeder
    private const float NestleChance = 0.5f;       // share of small rocks placed right beside a big one
    private const float EdgeMargin = 4f;           // rocks stay this far in from the world edge
    private const float NestleTouch = 0.05f;       // a nestled rock either touches its big rock (up to this gap)...
    private const float NestleGapMin = 0.5f, NestleGapMax = 0.8f;    // ...or sits clear of it by at least a passable gap
    private const int PushOutPasses = 3;           // PushOut repeats this often so it settles between close rocks

    // Rocks closer than this (edge to edge) leave a gap too tight for a bird, so birds treat the pair as one wall (BirdMover.RockForce).
    public const float PassableGap = 0.5f;

    public float Radius { get; private init; }     // footprint, seen from above
    public int Look { get; private init; }         // picks its shape, how it's turned, and its stone, moss and lichen (RockDrawing.cs)
    public RockShape Shape { get; private init; }
    public float Height => Shape.Top * Radius;     // its highest point above its base
    public float Turn { get; private init; }       // which way it's turned, in radians

    // How many birds can sit on it at once.
    public int PerchRoom => Shape.OneBird ? 1 : Math.Max(1, (int)(Radius * 2.2f));

    public Rock(Vector3 position, float radius, int look)
    {
        Radius = radius;
        Position = new Vector3(position.X, LowestGroundUnder(position, radius), position.Z);    // sits on the lowest ground under it, so no gap shows on the downhill side
        Look = look;
        Shape = RockShape.For(radius, look);
        Turn = Rng.Fixed(look, 0, 0, 3) * MathF.Tau;
    }

    public override void Update(float dt) { }

    public Vector2 Flat => MathEx.Flat(Position);

    // The top of the rock at a world position, or the ground's height where there is no stone.
    public float HeightAt(Vector3 pos)
    {
        float ground = Terrain.HeightAt(pos);
        if (Vector2.Distance(MathEx.Flat(pos), Flat) >= Radius) return ground;
        return MathF.Max(ground, Position.Y + Shape.HeightAt(ToShape(pos)) * Radius);
    }

    // A spot on the shape (in rock radii from its middle) to a world position, and back. Turned as the model is drawn.
    public Vector3 ToWorld(Vector2 spot)
    {
        (float sin, float cos) = MathF.SinCos(Turn);
        return Position + new Vector3(spot.X * cos + spot.Y * sin, 0f, spot.Y * cos - spot.X * sin) * Radius;
    }
    private Vector2 ToShape(Vector3 pos)
    {
        Vector2 off = (MathEx.Flat(pos) - Flat) / Radius;
        (float sin, float cos) = MathF.SinCos(Turn);
        return new Vector2(off.X * cos - off.Y * sin, off.X * sin + off.Y * cos);
    }

    // The middle of the places to sit, on the stone.
    public Vector3 TopSpot
    {
        get
        {
            Vector3 spot = ToWorld(Shape.Perches[Shape.Perches.Length / 2]);
            return spot with { Y = HeightAt(spot) };
        }
    }

    // Whether a bird could sit here: high up and level enough.
    public bool CanPerchAt(Vector3 pos) => Shape.IsPerch(ToShape(pos));

    // The lowest ground height at the centre and eight points around the rim.
    private static float LowestGroundUnder(Vector3 centre, float radius)
    {
        float lowest = Terrain.HeightAt(centre);
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.PI / 4f;
            lowest = MathF.Min(lowest, Terrain.HeightAt(centre.X + MathF.Cos(a) * radius, centre.Z + MathF.Sin(a) * radius));
        }
        return lowest;
    }

    // Saving (see SaveGame.cs)
    public RockSave ToSave() => new() { Position = Position, Radius = Radius, Height = Height, Look = Look };
    // (Height is only written for older versions of the game; the shape decides it now)
    public static Rock FromSave(RockSave save) => new Rock(save.Position, save.Radius, save.Look);

    // ---------------- LOOKING UP ROCKS ----------------

    // The rock whose footprint (grown by margin) covers this spot, or null.
    public static Rock? At(Vector3 pos, float margin = 0f)
    {
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            if (Vector2.Distance(MathEx.Flat(pos), rock.Flat) < rock.Radius + margin) return rock;
        }
        return null;
    }

    // The same spot moved just outside any rock it's on (at least margin from the rock's edge). Height is kept.
    // Repeats a few times, because pushing off one rock can push into the next one beside it.
    public static Vector3 PushOut(Vector3 pos, float margin = 0.15f)
    {
        IReadOnlyList<Rock> rocks = World.Instance.GetAllEntities<Rock>();
        for (int pass = 0; pass < PushOutPasses; pass++)
        {
            bool moved = false;
            foreach (Rock rock in rocks)
            {
                Vector2 away = MathEx.Flat(pos) - rock.Flat;
                float dist = away.Length();
                float min = rock.Radius + margin;
                if (dist >= min) continue;

                Vector2 dir = dist > 0.001f ? away / dist : new Vector2(1f, 0f);
                Vector2 flat = rock.Flat + dir * min;
                pos = new Vector3(flat.X, pos.Y, flat.Y);
                moved = true;
            }
            if (!moved) break;
        }
        return pos;
    }

    // ---------------- A NEW GARDEN ----------------

    // Lays out the rocks for a new world: a few big ones toward the middle, each a different shape, and some small ones,
    // some of them nestled beside a big rock. Keeps clear of the feeders already standing.
    public static void PlaceNew(World world)
    {
        List<Rock> placed = new();
        for (int i = 0; i < BigRocks; i++)
        {
            TryPlace(world, placed, Rng.Range(0.95f, 1.3f), nestle: false);
        }

        int small = SmallRocksMin + Rng.Next(SmallRocksMax - SmallRocksMin + 1);
        for (int i = 0; i < small; i++)
        {
            TryPlace(world, placed, Rng.Range(0.35f, 0.55f), nestle: Rng.Chance(NestleChance));
        }

        foreach (Rock rock in placed) world.AddEntity(rock);
        world.FlushChanges();
    }

    // Tries a number of random spots and keeps the first that's clear. Gives up quietly if none is.
    private static void TryPlace(World world, List<Rock> placed, float radius, bool nestle)
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            Vector3 spot;
            float gap = RockGap;
            Rock? beside = null;
            if (nestle && placed.Count > 0 && attempt < 30)
            {
                // Right beside one of the big rocks: touching it, or far enough off that a bird can pass between (never a tight gap)
                beside = placed[Rng.Next(Math.Min(BigRocks, placed.Count))];
                float angle = Rng.Range(0f, MathF.PI * 2f);
                float apart = Rng.Chance(0.5) ? Rng.Range(0f, NestleTouch) : Rng.Range(NestleGapMin, NestleGapMax);
                float dist = beside.Radius + radius + apart;
                spot = beside.Position + new Vector3(MathF.Cos(angle) * dist, 0f, MathF.Sin(angle) * dist);
                gap = 0f;
            }
            else
            {
                spot = world.RandomGroundPointNearMiddle(EdgeMargin);
            }

            if (!world.IsInside(spot, -EdgeMargin) || !IsClear(world, placed, spot, radius, gap, beside)) continue;

            placed.Add(new Rock(spot, radius, NewLook(placed, radius)));
            return;
        }
    }

    // A look whose shape no big rock has yet, if there is one left. Small rocks may repeat.
    private static int NewLook(List<Rock> placed, float radius)
    {
        int look = Rng.Next(100000);
        for (int i = 0; i < 30 && RockShape.IsBig(radius) && placed.Any(r => r.Shape == RockShape.For(radius, look)); i++) look = Rng.Next(100000);
        return look;
    }

    // Clear of the other rocks (by gap; a nestled rock only needs to not overlap the one it's beside, and keeps RockGap from the rest),
    // of every feeder, and of the pool.
    private static bool IsClear(World world, List<Rock> placed, Vector3 spot, float radius, float gap, Rock? beside)
    {
        Vector2 flat = MathEx.Flat(spot);
        foreach (Rock other in placed)
        {
            float need = other.Radius + radius + (other == beside ? gap : RockGap);
            if (Vector2.Distance(flat, other.Flat) < need) return false;
        }
        foreach (Feeder feeder in world.GetAllEntities<Feeder>())
        {
            float need = feeder.Info.FootRadius + radius + FeederGap;
            if (Vector2.Distance(flat, MathEx.Flat(feeder.Position)) < need) return false;
        }
        if (Pool.Distance(spot) < radius + Pool.RockGap) return false;    // clear of the water, with room to walk between
        return true;
    }
}
