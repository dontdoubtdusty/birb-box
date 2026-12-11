using Raykit;
using System.Numerics;
using Raylib_cs;

// The seed bucket in the garden: while right mouse is held, a small hologram bucket hangs low over the spot under the
// mouse, with a ring on the ground (or around a feeder) showing where its seed will land. Holding tips it
// and pours: a quick tap drops a pinch, holding tips it further and pours faster. Seed falls from the bucket's
// lip. The bucket glides after the mouse rather than jumping, so it has a little weight. It is hidden the rest of
// the time (and whenever the box is off, the store is showing or the mouse is over something else). Each unbroken
// pour is handed to BirdSpawner.PourFinished when you let go, since a good one can draw a bird in.
// State only; WorldDrawer.DrawPourBucket draws it.
public class Pouring
{
    // WHERE IT HANGS (box units, so it's the same size at any zoom)
    public const float BucketRadius = 0.42f, BucketHeight = 0.55f;
    private const float LipShare = 0.25f;           // the lip hangs at this share of the cube's height above the floor
    private const float Follow = 10f;               // how quickly it glides after the mouse

    // POURING
    private const float PinchAmount = 0.3f;         // a quick tap
    private const float FullAmount = 1f;            // one pile at full tilt (FoodSpawner.PileAmount)
    private const float SlowInterval = 0.45f, FastInterval = 0.25f;    // seconds between piles, barely tipped to fully tipped
    private const float PileSpacing = 0.35f;        // mouse travel between piles
    private const float TipTime = 1.1f;             // seconds of holding to tip all the way
    private const float StartTip = 0.25f;
    private const float FadeRate = 5f;

    // STATE (read by the drawing)
    public Vector3 Spot { get; private set; }       // box space, on the ground under the bucket
    // At a share of the cube's height, but never below the tallest feeder's catch point (plus a little clearance),
    // so seed can still be poured into any feeder.
    private static readonly float TallestCatch = Feeders.All.Max(style => Feeders.Get(style).CatchHeight);
    private const float FeederClearance = 0.4f;
    public float Lip(ViewWindow view) => MathF.Max(view.Height * LipShare, TallestCatch * view.Zoom + FeederClearance);
    public float Tip { get; private set; }          // 0 upright, 1 fully tipped
    public float Tilt => Math.Clamp((Tip - StartTip) / (1f - StartTip), 0f, 1f);    // 0 a pinch, 1 pouring flat out
    public float Shown { get; private set; }        // 0 hidden, 1 pouring
    public bool IsPouring { get; private set; }
    public Feeder? Target { get; private set; }     // the feeder its seed would land in, if any

    private Vector3? lastPilePoint;                 // box space, null when not pouring
    private float pileTimer;
    private bool warnedEmptyBucket;
    private bool placed;                            // Spot has been set at least once since it was last hidden

    // THE RUN: one unbroken pour, press to release. When you let go it goes to BirdSpawner.PourFinished (a good pour can
    // draw a bird in).
    private readonly Dictionary<SeedType, float> runSeed = new();
    private Vector3 runWeighted;                    // world-space landing points times the amount poured at each

    // Gone at once, upright, not pouring: for frames the update doesn't run (Esc menu, Designer). A pour cut off this way counts for nothing.
    public void Hide()
    {
        Shown = 0f;
        Tip = 0f;
        IsPouring = false;
        placed = false;
        lastPilePoint = null;
        runSeed.Clear();
        runWeighted = Vector3.Zero;
    }

    // Adds one scoop to this pour's run.
    private void AddToRun(Vector3 worldSpot, Dictionary<SeedType, float> scoop)
    {
        foreach ((SeedType seed, float amount) in scoop)
        {
            runSeed.TryGetValue(seed, out float had);
            runSeed[seed] = had + amount;
            runWeighted += worldSpot * amount;
        }
    }

    // You let go: hands the run to the spawner and starts a fresh one.
    private void EndRun()
    {
        float total = runSeed.Values.Sum();
        if (total > 0f) BirdSpawner.Instance.PourFinished(runWeighted / total, runSeed);
        runSeed.Clear();
        runWeighted = Vector3.Zero;
    }

    // blocked: the mouse is over something else, or the birds aren't showing.
    public void Update(float dt, bool blocked, MousePicking mouse, SeedBucket bucket, FoodSpawner spawner, ViewWindow view)
    {
        Vector3? point = blocked ? null : mouse.FloorPoint();
        bool down = Input.IsMouseButtonDown(MouseButton.Right) && point != null;

        // Glide toward the mouse; shown only while pouring. Hovering hides it and keeps its spot right under the mouse,
        // so it appears there when the button goes down.
        if (point != null)
        {
            Spot = placed ? Vector3.Lerp(Spot, point.Value, MathF.Min(1f, Follow * dt)) : point.Value;
            placed = true;
        }
        float shownTarget = down ? 1f : 0f;
        Shown += (shownTarget - Shown) * MathF.Min(1f, FadeRate * dt);
        if (Shown < 0.01f) placed = false;

        Vector3 lipWorld = view.ToWorld(new Vector3(Spot.X, Lip(view), Spot.Z));
        Target = point != null ? FoodSpawner.FeederBelow(lipWorld) : null;

        if (!down)
        {
            if (IsPouring) EndRun();
            Tip = MathF.Max(0f, Tip - dt * 4f);
            IsPouring = false;
            lastPilePoint = null;
            warnedEmptyBucket = false;
            return;
        }

        // Tip further the longer it's held; the first press pours a pinch straight away
        bool justPressed = !IsPouring;
        IsPouring = true;
        Tip = justPressed ? MathF.Max(Tip, StartTip) : MathF.Min(1f, Tip + dt / TipTime);
        float tilt = Tilt;

        pileTimer -= dt;
        bool movedFar = lastPilePoint != null && Vector3.Distance(Spot, lastPilePoint.Value) >= PileSpacing;
        if (!justPressed && !movedFar && pileTimer > 0f) return;

        lastPilePoint = Spot;
        pileTimer = SlowInterval + (FastInterval - SlowInterval) * tilt;

        if (bucket.IsEmpty)
        {
            if (!warnedEmptyBucket) EventLog.Add("The seed bucket is empty. Click a seed bag on the bucket panel to fill it.");
            warnedEmptyBucket = true;
            return;
        }
        if (!spawner.HasRoom) return;

        float amount = justPressed ? PinchAmount : PinchAmount + (FullAmount - PinchAmount) * tilt;
        Dictionary<SeedType, float> scoop = bucket.Take(amount);
        spawner.ThrowFood(view.ToWorld(Spot), lipWorld.Y, scoop);
        AddToRun(view.ToWorld(Spot), scoop);
    }
}
