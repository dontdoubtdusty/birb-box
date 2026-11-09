using System.Numerics;

// The garden's pool: a small pond, one per world, placed when a new world is made and saved with it.
// Its shape is a few overlapping circles (Lobes) blended smoothly into one rounded, lobed outline.
// DistanceAt gives how far a spot is from the shore (below 0 is in the water), and the floor shader
// (hologram.fs, waterDistance) runs the very same math, so what you see and where birds wade always match.
// Birds walk around it, sip at the shore and bathe in the shallows (BirdMover). Seed that lands in it sinks (Food).
// A creek runs through it (5.32): points in order downstream, each with a half-width, drawn as tapering capsules joined to
// the lobes by the same smooth blend. A new world's creek flows in from the fog past one edge, through the middle of the pool
// and out past the far edge, 3-4 wide with a few narrow riffles (about 2) where birds hop across. A save from before 5.32 has
// the old little stream instead: from a spring inside the garden down into the pool (its spring still bubbles).
// DistanceAt covers lobes and creek together, so everything that asks "is this water?" treats the creek like the pool.
// The creek widens a little while the ground is soaked (Swell); hologram.fs's waterDistance and streamDistance are the same math.
// It also keeps the ripples and splash droplets, which only the drawing reads.
public class Pool : Entity
{
    // The pool's house-style name, as shown on the bird card and in the log ("the Wellspring" mid-sentence).
    public const string HouseName = "Wellspring";

    // TUNING
    public const int MaxLobes = 3;                // the shader has room for this many circles
    public const int MaxStreamPoints = 25;         // the shader has room for this many creek points (streamPts in hologram.fs)
    private const int HalfPoints = 11;             // points on each half of a new creek inside the world, edge to pool (plus one far out in the fog)
    private const float StreamBlend = 0.8f;        // how softly the creek melts into the pool
    public const float MaxSwell = 0.3f;            // how much wider the creek gets on each side when the ground is soaked
    private const float CreekRadiusMin = 1.6f, CreekRadiusMax = 2f;    // a new creek's half-width (3.2 to 4 across)
    private const float RiffleRadius = 1f;         // half-width at a riffle: about 2 across, narrow enough to hop (BirdMover.HopSpan)
    private const int RifflesMin = 2, RifflesMax = 3;
    private const float FogReach = 24f;            // the creek's ends lie this far past the world's edge, beyond the apron's misty margin
    private const float ExitSpread = 0.7f;         // radians the creek's way out may bend from straight across the pool
    private const float Blend = 0.9f;              // how softly the lobes melt into each other (world units)
    private const float EdgeMargin = 10f;          // the pool's middle stays this far in from the world edge
    private const float FeederGap = 1f;            // space kept between the water and a feeder
    public const float RockGap = 0.8f;             // space kept between the water and a rock
    public const float Shallows = 0.45f;           // how far in from the shore the water is shallow enough to wade
    public const int MaxRipples = 8;               // the shader has room for this many
    public const float RippleLife = 2.2f;          // seconds a ripple ring spreads before it's gone
    private const int MaxDroplets = 80;
    private const float SpringGapMin = 0.7f, SpringGapMax = 1.6f;    // seconds between the spring's bubbles
    private const float SpringStrength = 0.3f;                       // how strong each bubble's ring is (0 to 1)

    private float springWait = 0f;

    public readonly struct Lobe
    {
        public Vector2 Center { get; init; }
        public float Radius { get; init; }
    }

    // One point along the creek: where it is and how wide (half-width). In order downstream: a new creek's first and last points
    // lie out in the fog past the world's edge, with the pool's middle between; an old save's first is its spring, its last in the pool.
    public readonly struct StreamPoint
    {
        public Vector2 Spot { get; init; }
        public float Radius { get; init; }
    }

    // One ripple ring spreading from where something touched the water. Strength 0 to 1.
    public struct Ripple
    {
        public Vector2 Spot;
        public float Age;
        public float Strength;
    }

    // One splash droplet flying up out of the water and falling back.
    public struct Droplet
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Size;
    }

    public IReadOnlyList<Lobe> Lobes => lobes;
    private readonly List<Lobe> lobes;
    public IReadOnlyList<Ripple> Ripples => ripples;
    private readonly List<Ripple> ripples = new();
    public IReadOnlyList<Droplet> Droplets => droplets;
    private readonly List<Droplet> droplets = new();

    public IReadOnlyList<StreamPoint> Stream => stream;
    private List<StreamPoint> stream;

    // How much wider the stream is right now (each side): it swells as the ground soaks and shrinks as it dries.
    public static float Swell => Weather.Instance != null ? MaxSwell * Weather.Instance.GroundWet : 0f;

    public Pool(IEnumerable<Lobe> shape, IEnumerable<StreamPoint>? streamPoints = null)
    {
        lobes = shape.Take(MaxLobes).ToList();
        stream = streamPoints?.Take(MaxStreamPoints).ToList() ?? new();
        Vector2 middle = Vector2.Zero;
        foreach (Lobe lobe in lobes) middle += lobe.Center;
        middle /= Math.Max(1, lobes.Count);
        Position = new Vector3(middle.X, 0f, middle.Y);
    }

    // The pool in this world, or null (a world always has one, but a tools panel or test world may not).
    public static Pool? Current
    {
        get
        {
            IReadOnlyList<Pool> pools = World.Instance.GetAllEntities<Pool>();
            return pools.Count > 0 ? pools[0] : null;
        }
    }

    // Ages the ripples and moves the droplets along. Nothing here changes what the birds do.
    public override void Update(float dt)
    {
        // The spring bubbles up: now and then a small ring spreads from its middle
        springWait -= dt;
        if (springWait <= 0f && Spring is Vector2 spring)
        {
            springWait = Rng.Range(SpringGapMin, SpringGapMax);
            AddRipple(new Vector3(spring.X, 0f, spring.Y), SpringStrength);
        }

        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            Ripple r = ripples[i];
            r.Age += dt;
            if (r.Age >= RippleLife) ripples.RemoveAt(i);
            else ripples[i] = r;
        }

        for (int i = droplets.Count - 1; i >= 0; i--)
        {
            Droplet d = droplets[i];
            d.Velocity.Y -= World.Gravity * dt;
            d.Position += d.Velocity * dt;
            if (d.Position.Y <= Terrain.SurfaceAt(d.Position)) droplets.RemoveAt(i);
            else droplets[i] = d;
        }
    }

    // ---------------- THE SHAPE ----------------

    // How far a spot is from the shore, in world units: below 0 is in the water (how deep in), above 0 on land.
    // A smooth union of the lobes' circles; hologram.fs's waterDistance is the same math.
    public float DistanceAt(Vector2 spot) => DistanceAt(spot, Swell);

    // The same with the stream's swell given (Terrain and the placement checks use MaxSwell, the widest it ever gets).
    public float DistanceAt(Vector2 spot, float swell)
    {
        float d = LobeDistance(spot);
        return stream.Count < 2 ? d : SmoothMin(d, StreamDistance(spot, swell), StreamBlend);
    }

    public float DistanceAt(Vector3 pos) => DistanceAt(MathEx.Flat(pos));

    public float DistanceAt(Vector3 pos, float swell) => DistanceAt(MathEx.Flat(pos), swell);

    // Distance to the pool proper (the blended circles), leaving the stream out.
    public float LobeDistance(Vector2 spot)
    {
        float d = float.MaxValue;
        foreach (Lobe lobe in lobes)
        {
            float here = Vector2.Distance(spot, lobe.Center) - lobe.Radius;
            d = d == float.MaxValue ? here : SmoothMin(d, here, Blend);
        }
        return d;
    }

    // Distance to the stream alone: the nearest of its tapering segments (a segment's width is blended between its two points).
    // A big number when there is no stream.
    public float StreamDistance(Vector2 spot, float swell)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < stream.Count; i++)
        {
            Vector2 a = stream[i].Spot, ab = stream[i + 1].Spot - a;
            float t = Math.Clamp(Vector2.Dot(spot - a, ab) / MathF.Max(Vector2.Dot(ab, ab), 1e-6f), 0f, 1f);
            float radius = stream[i].Radius + (stream[i + 1].Radius - stream[i].Radius) * t + swell;
            best = MathF.Min(best, Vector2.Distance(spot, a + ab * t) - radius);
        }
        return best;
    }

    // True if this spot is in the creek and not in the pool itself.
    public bool InCreek(Vector2 spot) => stream.Count >= 2 && LobeDistance(spot) > 0f && StreamDistance(spot, Swell) < 0f;

    // Which way the creek's water carries something at this spot, at most one unit long: downstream along the nearest stretch,
    // with a pull toward the middle of the bed so what it carries stays on the water. Zero when there is no creek.
    public Vector2 FlowAt(Vector2 spot)
    {
        float best = float.MaxValue;
        Vector2 along = Vector2.Zero, toMiddle = Vector2.Zero;
        for (int i = 0; i + 1 < stream.Count; i++)
        {
            Vector2 a = stream[i].Spot, ab = stream[i + 1].Spot - a;
            float t = Math.Clamp(Vector2.Dot(spot - a, ab) / MathF.Max(Vector2.Dot(ab, ab), 1e-6f), 0f, 1f);
            Vector2 closest = a + ab * t;
            float d = Vector2.Distance(spot, closest);
            if (d >= best || ab.LengthSquared() < 1e-6f) continue;
            best = d;
            along = Vector2.Normalize(ab);
            toMiddle = closest - spot;
        }
        Vector2 flow = along + toMiddle * 2f;
        float length = flow.Length();
        return length > 1f ? flow / length : flow;
    }

    // The spring: where an old save's stream starts (its first point, inside the garden), or null. A new creek starts out in the fog: no spring.
    public Vector2? Spring => stream.Count >= 2 && World.Instance.IsInside(new Vector3(stream[0].Spot.X, 0f, stream[0].Spot.Y), -1f) ? stream[0].Spot : null;

    // How close this spot is to the creek's water, in world units (a big number with no creek). Used for the trickle sound.
    public float CreekDistance(Vector2 spot) => stream.Count >= 2 ? StreamDistance(spot, 0f) : float.MaxValue;

    // The way straight out of the water at this spot (toward land), one unit long.
    public Vector2 OutwardAt(Vector2 spot)
    {
        Vector2 slope = SlopeAt(spot);
        return slope.LengthSquared() > 1e-8f ? Vector2.Normalize(slope) : new Vector2(1f, 0f);
    }

    // How fast DistanceAt grows along X and Z here (about one unit per unit, a little less where the lobes blend).
    private Vector2 SlopeAt(Vector2 spot)
    {
        const float Step = 0.02f;
        return new Vector2(DistanceAt(spot + new Vector2(Step, 0f)) - DistanceAt(spot - new Vector2(Step, 0f)),
                           DistanceAt(spot + new Vector2(0f, Step)) - DistanceAt(spot - new Vector2(0f, Step))) / (2f * Step);
    }

    // The spot moved along the slope until it's exactly `distance` from the shore (negative: that far into the water).
    // A few small corrections (Newton's method), since the blended shore isn't a perfect circle.
    public Vector2 MoveTo(Vector2 spot, float distance)
    {
        for (int i = 0; i < 8; i++)
        {
            float off = DistanceAt(spot) - distance;
            if (MathF.Abs(off) < 0.003f) break;
            Vector2 slope = SlopeAt(spot);
            float steep = slope.LengthSquared();
            if (steep < 1e-6f) slope = new Vector2(1f, 0f);    // dead center of the pool: any way out will do
            spot -= slope * off / MathF.Max(steep, 0.25f);
        }
        return spot;
    }

    // Polynomial smooth minimum: like min(a, b), but rounding off the corner where the two meet.
    private static float SmoothMin(float a, float b, float k)
    {
        float h = MathF.Max(k - MathF.Abs(a - b), 0f) / k;
        return MathF.Min(a, b) - h * h * k * 0.25f;
    }

    // ---------------- LOOKING UP THE WATER (safe with no pool) ----------------

    // How far from the shore (below 0 in the water), or a big number when there's no pool.
    public static float Distance(Vector3 pos) => Current?.DistanceAt(pos) ?? float.MaxValue;

    // True if this spot is in the water, or within margin of it.
    public static bool IsWater(Vector3 pos, float margin = 0f) => Distance(pos) < margin;

    // The same spot moved out onto the shore if it's in the water (at least margin from the waterline;
    // a negative margin allows that far into the shallows). Height is kept.
    public static Vector3 PushOut(Vector3 pos, float margin = 0.15f)
    {
        Pool? pool = Current;
        if (pool == null) return pos;

        Vector2 flat = MathEx.Flat(pos);
        if (pool.DistanceAt(flat) >= margin) return pos;
        flat = pool.MoveTo(flat, margin);
        return new Vector3(flat.X, pos.Y, flat.Y);
    }

    // ---------------- RIPPLES AND SPLASHES ----------------

    // A ripple ring spreading from here. When all rings are taken, the oldest one makes way.
    public void AddRipple(Vector3 pos, float strength)
    {
        if (ripples.Count >= MaxRipples)
        {
            int oldest = 0;
            for (int i = 1; i < ripples.Count; i++) if (ripples[i].Age > ripples[oldest].Age) oldest = i;
            ripples.RemoveAt(oldest);
        }
        ripples.Add(new Ripple { Spot = MathEx.Flat(pos), Age = 0f, Strength = Math.Clamp(strength, 0f, 1f) });
    }

    // A few droplets thrown up from here (a bathing bird's splash).
    public void Splash(Vector3 pos, int count, float power)
    {
        for (int i = 0; i < count && droplets.Count < MaxDroplets; i++)
        {
            float angle = Rng.Range(0f, MathF.Tau);
            float reach = Rng.Range(0.3f, 1f) * power;
            droplets.Add(new Droplet
            {
                Position = new Vector3(pos.X, Terrain.SurfaceAt(pos) + 0.05f, pos.Z),
                Velocity = new Vector3(MathF.Cos(angle) * reach, Rng.Range(1.2f, 2.2f) * power, MathF.Sin(angle) * reach),
                Size = Rng.Range(0.025f, 0.045f),
            });
        }
    }

    // ---------------- SAVING (see SaveGame.cs) ----------------

    public PoolSave ToSave() => new()
    {
        Lobes = lobes.Select(l => new LobeSave { Center = l.Center, Radius = l.Radius }).ToList(),
        Stream = stream.Select(p => new LobeSave { Center = p.Spot, Radius = p.Radius }).ToList(),
    };

    public static Pool FromSave(PoolSave save) =>
        LevelGround(new Pool(save.Lobes.Select(l => new Lobe { Center = l.Center, Radius = l.Radius }),
                             save.Stream.Select(p => new StreamPoint { Spot = p.Center, Radius = p.Radius })));

    // Flattens the ground around a pool that is going into the world.
    private static Pool LevelGround(Pool pool)
    {
        Terrain.FlattenAround(pool);
        return pool;
    }

    // ---------------- A NEW POOL ----------------

    // Lays out a pool: one big lobe toward the middle of the world and two smaller ones off its sides,
    // so it reads as a pond, not a circle. Keeps clear of feeders, rocks and sprouts already there,
    // and of any other spots in avoid (an old save's sprouts, which are loaded after the pool).
    // Tries a number of spots and gives up quietly if none is clear (the world then has no pool).
    public static void PlaceNew(World world, IEnumerable<Vector3>? avoid = null)
    {
        List<Vector3> keepClear = avoid?.ToList() ?? new();
        for (int attempt = 0; attempt < 80; attempt++)
        {
            Vector3 middle = world.RandomGroundPointNearMiddle(EdgeMargin);
            Vector2 c = MathEx.Flat(middle);

            float mainRadius = Rng.Range(2.6f, 3.2f);    // about 1.6x the pre-5.32 pond, so it still reads as a pond on a 3-4 wide creek
            float angle = Rng.Range(0f, MathF.Tau);
            List<Lobe> shape = new() { new Lobe { Center = c, Radius = mainRadius } };
            for (int i = 0; i < 2; i++)
            {
                float a = angle + i * MathF.PI + Rng.Range(-0.7f, 0.7f);
                float dist = mainRadius * Rng.Range(0.8f, 1.1f);
                shape.Add(new Lobe { Center = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dist, Radius = Rng.Range(1.3f, 2f) });
            }

            Pool pool = new Pool(shape);
            if (!pool.IsClear(world) || keepClear.Any(spot => pool.DistanceAt(spot) < Sprout.Reach + 0.3f)) continue;

            pool.GrowStream(world, keepClear);
            world.AddEntity(LevelGround(pool));
            world.FlushChanges();
            return;
        }
    }

    // Gives the pool its creek: tries a number of courses (a way in, and a way out roughly across the pool from it), keeps those
    // clear of feeders, rocks and sprouts, and takes the one whose upstream half lies highest above its downstream half, so the
    // water seems to run downhill. Leaves the pool without a creek if none fits.
    // The course, in order downstream: far out in the fog, in across the world's edge, through the pool's middle, out the far edge.
    private void GrowStream(World world, List<Vector3> keepClear)
    {
        Vector2 middle = lobes[0].Center;
        List<StreamPoint>? best = null;
        float bestDrop = float.MinValue;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float inAngle = Rng.Range(0f, MathF.Tau);
            float outAngle = inAngle + MathF.PI + Rng.Range(-ExitSpread, ExitSpread);
            float radius = Rng.Range(CreekRadiusMin, CreekRadiusMax);
            List<StreamPoint> upper = CourseHalf(world, middle, inAngle, radius);
            List<StreamPoint> lower = CourseHalf(world, middle, outAngle, radius);

            // The higher half is upstream (measured before the ground is levelled along the creek)
            float drop = HeightAlong(upper) - HeightAlong(lower);
            if (drop < 0f) { (upper, lower) = (lower, upper); drop = -drop; }
            upper.Reverse();
            List<StreamPoint> course = new(upper) { new StreamPoint { Spot = middle, Radius = radius } };
            course.AddRange(lower);
            AddRiffles(world, course);

            stream = course;
            if (!IsClear(world) || keepClear.Any(spot => DistanceAt(spot, MaxSwell) < Sprout.Reach + 0.3f)) continue;
            if (drop > bestDrop) { best = course; bestDrop = drop; }
        }
        stream = best ?? new();
    }

    // One half of a new creek, from the pool's middle outward: HalfPoints points swaying side to side (an S-bend that comes back
    // to the straight line at both ends) out to where the line leaves the world, then one far out in the fog past the edge.
    private static List<StreamPoint> CourseHalf(World world, Vector2 middle, float angle, float radius)
    {
        Vector2 along = new(MathF.Cos(angle), MathF.Sin(angle));
        Vector2 side = new(-along.Y, along.X);
        float length = ToEdge(middle, along, world.HalfSize);
        float bow = Rng.Range(-0.12f, 0.12f) * length, sway = Rng.Range(-0.08f, 0.08f) * length;
        List<StreamPoint> half = new();
        for (int i = 1; i <= HalfPoints; i++)
        {
            float t = i / (float)HalfPoints;
            float offset = MathF.Sin(t * MathF.PI) * bow + MathF.Sin(t * MathF.Tau) * sway;    // zero at both ends
            half.Add(new StreamPoint { Spot = middle + along * (length * t) + side * offset, Radius = radius * Rng.Range(0.92f, 1.08f) });
        }
        half.Add(new StreamPoint { Spot = middle + along * (length + FogReach), Radius = radius });
        return half;
    }

    // How far a line from a spot inside the world runs before it crosses the world's edge.
    private static float ToEdge(Vector2 from, Vector2 dir, float halfSize)
    {
        float tx = MathF.Abs(dir.X) > 1e-5f ? ((dir.X > 0f ? halfSize : -halfSize) - from.X) / dir.X : float.MaxValue;
        float tz = MathF.Abs(dir.Y) > 1e-5f ? ((dir.Y > 0f ? halfSize : -halfSize) - from.Y) / dir.Y : float.MaxValue;
        return MathF.Min(tx, tz);
    }

    // The ground's average height along one half of a course: its middle points, away from the pool and the world's edge.
    private static float HeightAlong(List<StreamPoint> half)
    {
        float sum = 0f;
        int count = 0;
        for (int i = 2; i < HalfPoints - 2; i++)
        {
            sum += Terrain.HeightAt(half[i].Spot.X, half[i].Spot.Y);
            count++;
        }
        return count > 0 ? sum / count : 0f;
    }

    // Narrows the creek to a riffle at a few of its points: well away from the pool, inside the world, never two side by side.
    private static void AddRiffles(World world, List<StreamPoint> course)
    {
        int poolIndex = HalfPoints + 1;    // the upstream half (HalfPoints plus its fog end) comes first, then the pool's middle
        List<int> candidates = new();
        for (int i = 1; i + 1 < course.Count; i++)
        {
            Vector2 p = course[i].Spot;
            if (Math.Abs(i - poolIndex) >= 3 && world.IsInside(new Vector3(p.X, 0f, p.Y), -3f)) candidates.Add(i);
        }

        int count = RifflesMin + Rng.Next(RifflesMax - RifflesMin + 1);
        for (int n = 0; n < count && candidates.Count > 0; n++)
        {
            int pick = candidates[Rng.Next(candidates.Count)];
            course[pick] = new StreamPoint { Spot = course[pick].Spot, Radius = RiffleRadius };
            candidates.RemoveAll(i => Math.Abs(i - pick) < 3);
        }
    }

    // Inside the world (by EdgeMargin), and clear of every feeder, rock and sprout.
    private bool IsClear(World world)
    {
        foreach (Lobe lobe in lobes)
        {
            Vector3 c = new Vector3(lobe.Center.X, 0f, lobe.Center.Y);
            if (!world.IsInside(c, -(lobe.Radius + 3f))) return false;    // the whole lobe, plus room to walk around it
        }
        // The creek's two ends lie out in the fog; every point between must stay in (or right at the edge of) the world,
        // so it never wanders out and back in on the way
        for (int i = 1; i + 1 < stream.Count; i++)
        {
            Vector3 c = new Vector3(stream[i].Spot.X, 0f, stream[i].Spot.Y);
            if (!world.IsInside(c, 0.5f)) return false;
        }
        foreach (Feeder feeder in world.GetAllEntities<Feeder>())
        {
            if (DistanceAt(feeder.Position, MaxSwell) < feeder.Info.FootRadius + FeederGap) return false;
        }
        foreach (Rock rock in world.GetAllEntities<Rock>())
        {
            if (DistanceAt(rock.Position, MaxSwell) < rock.Radius + RockGap) return false;
        }
        foreach (Sprout sprout in world.GetAllEntities<Sprout>())
        {
            if (DistanceAt(sprout.Position, MaxSwell) < Sprout.Reach + 0.3f) return false;
        }
        return true;
    }
}
