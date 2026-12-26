using System.Numerics;
using Raylib_cs;

// The birb minding the Gilded Granary's counter, standing on a stool so it can just see over.
// A common birb (or a rare one, like a Frostcrest, once one has been spotted) takes the counter for a whole season, and is
// saved with the world, so it's the same one the next time you play. It idles and looks around, watches the item under your mouse, and hops when you buy.
//
// This is the keeper's state and motion; StoreRenderer draws it with BirbBuilder.
public class Shopkeeper
{
    public Species Type { get; private set; } = Species.Emberwing;
    public BirbShape Shape { get; private set; } = null!;
    public string Name { get; private set; } = "";
    public float Size { get; private set; }            // scene units per birb unit, the same as in the bird world

    // The box around the birb's shape, in birb units. Measured the first time it's asked for, not when the shift
    // starts: the first shift starts before the game window opens, and the part meshes it needs only load after that.
    public BoundingBox Bounds => bounds ??= Shape.GetBounds();
    private BoundingBox? bounds;

    // Store units, tall enough that a bit over half the birb shows above the counter
    public float StoolHeight
    {
        get
        {
            float height = (Bounds.Max.Y - Bounds.Min.Y) * Size / SeedStore.Scale;
            return MathF.Max(0.15f, SeedStore.CounterTop - height * 0.55f);
        }
    }

    // MOTION: what BirbBuilder draws this frame
    public BirbMotion Motion { get; private set; }
    public float Turn { get; private set; }            // radians the body is turned away from facing the customer (+Z)

    private int season;                        // the season it's minding, counted from the world's first (WorldClock.SeasonNumber)
    private int lookIndex;                     // which of its species' looks it wears

    // Idle life: the keeper moves between standing, looking around and pecking at the counter
    private BirdPose pose = BirdPose.Idle;
    private float poseTimer;
    private float clock;

    private float happyTimer;                  // counts down after a sale
    private const float HappyTime = 0.9f;

    private static readonly string[] Titles = { "Sir", "Dame", "Master", "Goodwife", "Brother", "Lady" };
    private static readonly string[] GivenNames = { "Aldric", "Maud", "Osric", "Elspeth", "Godwin", "Hild", "Wystan", "Bertilde" };

    // Someone has to stand there until the world is loaded; Restore then brings in the right one.
    public Shopkeeper()
    {
        StartShift(0, null);
    }

    public KeeperSave ToSave() => new() { Season = season, Species = Type.Key, Look = lookIndex, Name = Name };

    // The keeper saved with the world. A new world, a save from before 5.68, or a keeper whose species is gone gets a new one.
    public void Restore(KeeperSave? save)
    {
        if (save != null && Birds.Find(save.Species) is { CanAppear: true } species)
        {
            season = save.Season;    // if that season is over, Update brings in the next keeper
            TakeCounter(species, save.Look, save.Name);
        }
        else StartShift(WorldClock.Instance.SeasonNumber, null);
    }

    // Returns true if a new keeper took over this frame.
    // lookAt: the hovered item, relative to where the keeper stands (store space), or null.
    public bool Update(float dt, Vector3? lookAt)
    {
        clock += dt;
        bool newShift = false;
        int now = WorldClock.Instance.SeasonNumber;
        if (now != season)
        {
            StartShift(now, Type);
            newShift = true;
        }

        UpdateIdlePose(dt);
        BirbMotion target = BirbAnimator.PoseMotion(pose, clock, clock * 5f, Shape.Style);

        // Watching: the body turns part of the way toward the item, and the head does the rest
        float bodyTarget = 0f;
        if (lookAt != null)
        {
            float toItem = MathF.Atan2(lookAt.Value.X, lookAt.Value.Z);
            bodyTarget = Math.Clamp(toItem, -2.2f, 2.2f);
            target.HeadYaw = Math.Clamp((toItem - Turn) * Raylib.RAD2DEG, -60f, 60f);
            target.HeadPitch = -5f;
        }
        Turn += (bodyTarget - Turn) * MathF.Min(1f, dt * 4f);

        // A sale: a little hop with the wings fluttering
        if (happyTimer > 0f)
        {
            happyTimer -= dt;
            float done = 1f - happyTimer / HappyTime;
            target.Bounce = MathF.Sin(done * MathF.PI) * 0.25f;
            target.WingSpread = 45f;
            target.WingFlap = MathF.Sin(clock * 30f) * 35f;
            target.TailPitch = 15f;
        }

        Motion = BirbMotion.Lerp(Motion, target, MathF.Min(1f, dt * 10f));
        return newShift;
    }

    public void Celebrate()
    {
        happyTimer = HappyTime;
    }

    // Every few seconds, a new idle pose: mostly standing or looking around, sometimes a quick peck.
    private void UpdateIdlePose(float dt)
    {
        poseTimer -= dt;
        if (poseTimer > 0f) return;

        float roll = Rng.Range(0f, 1f);
        if (roll < 0.45f) { pose = BirdPose.Idle; poseTimer = Rng.Range(2f, 4f); }
        else if (roll < 0.85f) { pose = BirdPose.LookAround; poseTimer = Rng.Range(2f, 3f); }
        else { pose = BirdPose.Peck; poseTimer = Rng.Range(0.6f, 1.2f); }
    }

    // Picks this season's birb (not the outgoing one's species, if there's a choice) and names it. The picks come from the
    // world's seed and the season, so they use nothing from the world's random sequence.
    private void StartShift(int forSeason, Species? outgoing)
    {
        List<Species> choices = Birds.All.Where(species => species.CanAppear && (species.Common || Birds.IsDiscovered(species))).ToList();
        if (choices.Count > 1 && outgoing != null) choices.Remove(outgoing);

        season = forSeason;
        Species type = choices[Pick(1, choices.Count)];
        TakeCounter(type, Pick(2, type.Looks.Count), $"{Titles[Pick(3, Titles.Length)]} {GivenNames[Pick(4, GivenNames.Length)]} the {type.Name}");

        int Pick(int purpose, int count) => Math.Min((int)(Rng.Fixed(Rng.Seed, forSeason, purpose) * count), count - 1);
    }

    // Puts this birb behind the counter. A look that is gone (a deleted design) becomes the last one left.
    private void TakeCounter(Species type, int look, string name)
    {
        Type = type;
        lookIndex = Math.Clamp(look, 0, type.Looks.Count - 1);
        Shape = type.Looks[lookIndex].Shape;
        Size = type.Looks[lookIndex].Size;
        Name = name;
        bounds = null;    // a new shape, so it gets measured again
        Turn = 0f;
        Motion = new BirbMotion();
    }
}
