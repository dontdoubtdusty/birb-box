using System.Numerics;

// The Hawk's Shadow (a Big event): a hawk's soft shadow glides across the garden in a straight line through the focus
// and the bird nearest to it, so it always has someone to frighten.
// The only tension in the game, and nobody gets hurt. Each bird the shadow comes near reacts once, by its nerve:
//  - a Watchman sees it coming from farther off and calls the alarm, and every bird reacts from farther off after that;
//  - Faint-hearted birds scatter into the fog, Wary ones a third of the time, average ones now and then; the rest freeze for a moment;
//  - a Stout-hearted bird eating at a feeder holds its place; elsewhere it freezes only briefly;
//  - bathers burst out of the water and scatter; nappers wake up first. Sleeping Night Owls sleep through it.
// A bird that scatters freezes for a beat first, with its call, then bolts. The first bird to react never scatters (unless it
// is bathing), so even a nearly empty garden shows the fright and the shake after it (5.87.3).
// Only the first couple scatter (MaxFled): after that even the timid freeze, so the garden never empties (5.66.0).
// Birds that scattered come back by air near their homes half a minute or so after the shadow has passed, one by one.
// Each bird that reacted gets a line in its record. State only: the shadow is drawn from Active (HawkSilhouette, HologramRenderer, hologram.fs).
public class HawkShadow : StoryEvent
{
    public override string Key => "hawk";
    public override string Name => "The Hawk's Shadow";
    public override StoryCategory Category => StoryCategory.Big;

    // TUNING
    private const float Speed = 5.5f;               // world units per second along its line
    private const float Overshoot = 6f;             // it starts and ends this far past the world's edge
    private const float FadeReach = 4f;             // the shadow fades in and out over this much distance at the edge
    private const float Reach = 8f;                 // how near the shadow comes before a bird reacts
    private const float WatchmanReach = 12f;        // a Watchman spots it from this far
    private const float AlarmReach = 1.25f;         // once the alarm is up, every bird reacts from this many times Reach
    private const float FreezeMin = 2f, FreezeMax = 5f;           // seconds a frozen bird keeps still
    private const float BriefFreezeMin = 1f, BriefFreezeMax = 2f; // a Stout-hearted bird's
    private const float BoltMin = 0.7f, BoltMax = 1.2f;           // a scattering bird's, before it takes off
    private const float WaryScatter = 0.35f;        // chance a Wary bird scatters (the rest freeze)
    private const float AverageScatter = 0.15f;     // chance an average bird scatters
    private const float ReturnDelayMin = 15f, ReturnDelayMax = 25f;    // after the shadow has gone, before the first bird comes back
    private const float ReturnGapMin = 1f, ReturnGapMax = 4f;          // between birds coming back
    private const float GiveUpAfter = 120f;         // seconds after the shadow has gone; any still away come back like ordinary regulars
    private const float MaxRain = 0.5f;             // hawks don't hunt in heavier rain than this
    private const int MinGroundBirds = 4;
    public const int MaxFled = 2;                   // no more birds than this scatter; past that they freeze, so the garden never empties
    private const float MinGap = 45f * 60f;         // sim seconds between two hawks (the shared Big cooldown is shorter; not saved)

    // FOR DRAWING: the hawk overhead right now, or null
    public static HawkShadow? Active { get; private set; }
    public Vector2 Position { get; private set; }   // world X, Z
    public Vector2 Direction { get; private set; }  // which way it flies (unit length)
    public float Strength { get; private set; }     // 0 to 1: fades in and out at the world's edge
    public float Bank => MathF.Sin(travelled * 0.13f) * 16f;    // degrees it leans to one side, gently back and forth as it glides

    private Vector2 start;
    private float? lastSeen;                        // GameEngine.SimTime when the last one came, or null
    private float travelled, length;
    private bool passed;
    private float returnTimer, sincePassed;
    private bool creepingLogged;
    private Vector3 alarmSpot;
    private string? alarmName;
    private int froze, held;
    public int Fled { get; private set; }           // how many it has scattered, and how many it has stopped where they stood
    public int Froze => froze;
    private readonly HashSet<int> reacted = new();
    private readonly List<(string Name, string SpeciesKey)> scattered = new();

    public override bool CanFire(StoryContext ctx) => ctx.Daytime && ctx.Rain < MaxRain && ctx.GroundBirds >= MinGroundBirds && !JustSeen();

    // A hawk came by not long ago. A clock behind the last visit means another world was loaded, so that one doesn't count.
    private bool JustSeen() => lastSeen is float seen && GameEngine.Instance.SimTime >= seen && GameEngine.Instance.SimTime < seen + MinGap;

    // A busier garden makes a hawk likelier.
    public override float Weight(StoryContext ctx) => 0.5f + ctx.Busy;

    public override void Start(StoryContext ctx)
    {
        Reset();
        float angle = Rng.Range(0f, MathF.PI * 2f);
        Direction = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
        Vector2 focus = MathEx.Flat(ctx.Focus);
        Bird? nearest = World.Instance.GetAllEntities<Bird>().Where(CanReact).MinBy(bird => MathEx.FlatDistance(bird.Position, ctx.Focus));
        if (nearest != null && MathEx.Flat(nearest.Position) - focus is var toBird && toBird.Length() > 0.5f) Direction = Vector2.Normalize(toBird);

        // From past the world's edge on one side, through the focus, to past the edge on the other
        float before = EdgeDistance(focus, -Direction) + Overshoot;
        start = focus - Direction * before;
        length = before + EdgeDistance(focus, Direction) + Overshoot;
        Position = start;
        Active = this;
        lastSeen = GameEngine.Instance.SimTime;

        Storyteller.Instance.Announce("A hawk's shadow passes over", ctx.Focus);
    }

    public override bool Update(float dt)
    {
        if (!passed)
        {
            travelled += Speed * dt;
            Position = start + Direction * MathF.Min(travelled, length);
            Strength = EdgeFade(Position);
            React();
            if (travelled >= length) Pass();
            return false;
        }

        // The ones that scattered creep back one by one. One still on its way out, or with the garden full, waits its turn again;
        // after GiveUpAfter the rest come back like any regular.
        if (scattered.Count == 0) return true;
        sincePassed += dt;
        if (sincePassed > GiveUpAfter) return true;
        returnTimer -= dt;
        if (returnTimer > 0f) return false;

        (string name, string key) = scattered[0];
        scattered.RemoveAt(0);
        returnTimer = Rng.Range(ReturnGapMin, ReturnGapMax);
        if (StillFlyingOff(name, key) || GardenFull())
        {
            scattered.Add((name, key));
            return false;
        }
        if (BirdSpawner.Instance.CallBack(name, key) != null && !creepingLogged)
        {
            EventLog.Add("The birds that scattered are creeping back.");
            creepingLogged = true;
        }
        return scattered.Count == 0;
    }

    // The garden is at the bird limit (new arrivals filled it while the scattered were away): the next one waits for room.
    private static bool GardenFull() => World.Instance.GetAllEntities<Bird>().Count >= SimTuning.Now.MaxBirds;

    // The scattered bird hasn't left the world yet (it's still flying up and away).
    private static bool StillFlyingOff(string name, string key) =>
        World.Instance.GetAllEntities<Bird>().Any(bird => bird.Name == name && Birds.SameKey(bird.Species.Key, key));

    // Stopped early: the scattered birds stay with the regulars and come back like any of them.
    public override void Drop()
    {
        Reset();
    }

    private void Reset()
    {
        Active = null;
        Strength = 0f;
        travelled = 0f;
        sincePassed = 0f;
        passed = false;
        creepingLogged = false;
        alarmName = null;
        froze = 0;
        held = 0;
        Fled = 0;
        reacted.Clear();
        scattered.Clear();
    }

    // The shadow has gone past: one line saying what happened, then the scattered birds' wait begins.
    private void Pass()
    {
        passed = true;
        Active = null;
        Strength = 0f;
        returnTimer = Rng.Range(ReturnDelayMin, ReturnDelayMax);

        if (reacted.Count == 0)
        {
            EventLog.Add("A hawk's shadow passed over, far from any bird.");
            return;
        }
        List<string> parts = new();
        if (scattered.Count > 0) parts.Add($"{scattered.Count} scattered");
        if (froze > 0) parts.Add($"{froze} froze");
        if (held > 0) parts.Add(held == 1 ? "1 held its feeder" : $"{held} held their feeders");
        string what = string.Join(", ", parts);
        EventLog.Add(alarmName != null
            ? $"A hawk's shadow passed over. {alarmName} called the alarm; {what}."
            : $"A hawk's shadow passed over: {what}.");
    }

    // Every bird the shadow has come near reacts, once. A Watchman first, from farther off.
    private void React()
    {
        if (Strength <= 0f) return;
        Vector3 shadow = new Vector3(Position.X, Terrain.HeightAt(Position.X, Position.Y), Position.Y);
        List<Bird> birds = World.Instance.GetAllEntities<Bird>().Where(CanReact).ToList();

        if (alarmName == null)
        {
            Bird? watchman = birds.FirstOrDefault(bird => bird.Personality.Contains(Trait.Watchman) && MathEx.FlatDistance(bird.Position, shadow) <= WatchmanReach);
            if (watchman != null) RaiseAlarm(watchman);
        }

        float reach = alarmName != null ? Reach * AlarmReach : Reach;
        foreach (Bird bird in birds)
        {
            if (reacted.Contains(bird.EntityID)) continue;
            bool near = MathEx.FlatDistance(bird.Position, shadow) <= reach;
            bool heardAlarm = alarmName != null && MathEx.FlatDistance(bird.Position, alarmSpot) <= Reach;
            if (near || heardAlarm) ReactOne(bird);
        }
    }

    // The Watchman calls out and keeps watch where it stands.
    private void RaiseAlarm(Bird watchman)
    {
        alarmName = watchman.Name;
        alarmSpot = watchman.Position;
        reacted.Add(watchman.EntityID);
        watchman.Startle();
        watchman.CryOut();
        watchman.Freeze(Rng.Range(FreezeMin, FreezeMax));
        watchman.AddRecord("Called the alarm at the Hawk's Shadow");
    }

    // One bird's reaction, by its nerve.
    private void ReactOne(Bird bird)
    {
        reacted.Add(bird.EntityID);
        bool atFeeder = bird.State == BirdState.Eating && bird.TargetFood?.Feeder != null;
        IReadOnlyList<Trait> traits = bird.Personality;

        bool scatter;
        if (bird.Mover.IsBathTrip) scatter = true;
        else if (traits.Contains(Trait.FaintHearted)) scatter = true;
        else if (traits.Contains(Trait.Wary)) scatter = Rng.Chance(WaryScatter);
        else if (traits.Contains(Trait.StoutHearted))
        {
            if (atFeeder)
            {
                held++;
                bird.AddRecord("Held its feeder under the Hawk's Shadow");
                return;
            }
            bird.Startle();
            bird.Freeze(Rng.Range(BriefFreezeMin, BriefFreezeMax));
            froze++;
            bird.AddRecord("Froze under the Hawk's Shadow");
            return;
        }
        else scatter = Rng.Chance(AverageScatter);
        bool firstToReact = froze == 0 && alarmName == null;
        if (Fled >= MaxFled || (firstToReact && !bird.Mover.IsBathTrip)) scatter = false;

        if (scatter)
        {
            bird.AddRecord("Fled the Hawk's Shadow");    // before it leaves, so the record goes with it to the regulars
            bird.Quiet = true;
            bird.Startle();
            if (bird.Mover.IsBathTrip)
            {
                if (!Sounds.AlarmNearby(bird.Position)) bird.CryOut();
                bird.StartLeaving(null);
            }
            else bird.Bolt(Rng.Range(BoltMin, BoltMax));
            scattered.Add((bird.Name, bird.Species.Key));
            Fled++;
        }
        else
        {
            bird.Startle();
            bird.Freeze(Rng.Range(FreezeMin, FreezeMax));
            froze++;
            bird.AddRecord("Froze under the Hawk's Shadow");
        }
    }

    // Birds going about their day: not arriving, leaving, flying between places, roosting for the night or passing in a flock.
    // A bird eating up on a feeder counts. Close thunderclaps use the same test (SkyEvents).
    public static bool CanReact(Bird bird)
    {
        if (bird.FlockMember || bird.Roosting) return false;
        if (bird.State is BirdState.Arriving or BirdState.Leaving) return false;
        if (bird.IsFlying && bird.State != BirdState.Eating) return false;
        return true;
    }

    // How far from this point to the world's edge, going this way.
    private static float EdgeDistance(Vector2 from, Vector2 dir)
    {
        float half = World.Instance.HalfSize;
        float best = float.MaxValue;
        if (MathF.Abs(dir.X) > 0.0001f) best = MathF.Min(best, ((dir.X > 0 ? half : -half) - from.X) / dir.X);
        if (MathF.Abs(dir.Y) > 0.0001f) best = MathF.Min(best, ((dir.Y > 0 ? half : -half) - from.Y) / dir.Y);
        return MathF.Max(0f, best);
    }

    // 1 inside the world, fading to 0 just past its edge.
    private static float EdgeFade(Vector2 at)
    {
        float outside = MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Y)) - World.Instance.HalfSize;
        return Math.Clamp(1f - outside / FadeReach, 0f, 1f);
    }
}
