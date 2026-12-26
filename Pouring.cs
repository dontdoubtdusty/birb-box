using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The seed bucket in the garden: while right mouse is held, a small hologram bucket hangs low over the spot under the
// mouse, with a ring on the ground (or around a feeder) showing where its seed will land. Pointing anywhere on a feeder
// aims at that feeder: the bucket slides over its middle and rises to clear its top, then sinks again past it. Holding tips it
// and pours: a quick tap drops a pinch, holding tips it further and pours faster. Seed falls from the bucket's
// lip in one unbroken stream (SeedStream). The bucket glides after the mouse rather than jumping, so it has a little weight. It is hidden the rest of
// the time (and whenever the box is off, the store is showing or the mouse is over something else). Each unbroken
// pour is handed to BirdSpawner.PourFinished when you let go, since a good one can draw a bird in.
// State only; WorldDrawer.DrawPourBucket draws it.
public class Pouring
{
    // WHERE IT HANGS (box units, so it's the same size at any zoom)
    public const float BucketRadius = 0.4f;         // from the lip to the bucket's middle (the pail is modeled to it, resources/bucket)
    private const float LowHang = 1.1f;             // the lip's height over bare ground (low enough to see from inside the garden)
    private const float LowHangWorld = 0.8f;        // and never less than this in world units, so seed has room to fall when leaned in
    private const float FeederClearance = 0.4f;     // over a feeder: this far above where it catches seed
    private const float Rise = 12f;                 // how quickly it rises and sinks
    private const float Follow = 10f;               // how quickly it glides after the mouse

    // POURING
    private const float PinchAmount = 0.3f;         // a quick tap
    private const float FullAmount = 1f;            // one pile at full tilt (FoodSpawner.PileAmount)
    private const float SlowInterval = 0.45f, FastInterval = 0.25f;    // seconds between piles, barely tipped to fully tipped
    private const float PileSpacing = 0.35f;        // mouse travel between piles
    private const float TipTime = 1.1f;             // seconds of holding to tip all the way
    private const float StartTip = 0.25f;
    private const float FadeInRate = 18f, FadeRate = 5f;    // it is there almost at once, so no seed falls from thin air

    // STATE (read by the drawing)
    public Vector3 Spot { get; private set; }       // box space, on the ground under the bucket
    public float Lip { get; private set; }          // box space, how high the bucket's lip is now
    public float Tip { get; private set; }          // 0 upright, 1 fully tipped
    public float Tilt => Math.Clamp((Tip - StartTip) / (1f - StartTip), 0f, 1f);    // 0 a pinch, 1 pouring flat out
    public float Shown { get; private set; }        // 0 hidden, 1 pouring
    public bool IsPouring { get; private set; }
    public Feeder? Target { get; private set; }     // the feeder its seed would land in, if any

    private Vector3? lastPilePoint;                 // box space, null when not pouring
    private float pileTimer;
    private bool warnedEmptyBucket;
    private SeedStream? stream;                     // the seed coming out now
    private bool placed;                            // Spot has been set at least once since it was last hidden

    // THE RUN: one unbroken pour, press to release. When you let go it goes to BirdSpawner.PourFinished (a good pour can
    // draw a bird in).
    private readonly Dictionary<SeedType, float> runSeed = new();
    private Vector3 runWeighted;                    // world-space landing points times the amount poured at each

    // How high the lip hangs over a spot (box space): low over the ground or a rock, above the top of a feeder.
    private static float HangHeight(ViewWindow view, Vector3 boxSpot, Feeder? over)
    {
        float low = boxSpot.Y + MathF.Max(LowHang, LowHangWorld * view.Zoom);
        if (Rock.At(view.ToWorld(boxSpot)) is Rock rock) low += rock.Height * view.Zoom;
        return over == null ? low : MathF.Max(low, CatchTop(view, over) + FeederClearance);
    }

    // The height a feeder catches seed at, in box space.
    private static float CatchTop(ViewWindow view, Feeder feeder) => view.ToLocal(feeder.Position).Y + feeder.Info.CatchHeight * view.Zoom;

    // The world height seed falls from when poured over this world spot (tool runs that pour without the mouse).
    public static float DropHeight(ViewWindow view, Vector3 worldSpot)
    {
        Vector3 ground = new Vector3(worldSpot.X, Terrain.SurfaceAt(worldSpot), worldSpot.Z);
        return view.ToWorld(new Vector3(0f, HangHeight(view, view.ToLocal(ground), FoodSpawner.FeederUnder(worldSpot)), 0f)).Y;
    }

    // Gone at once, upright, not pouring: for frames the update doesn't run (Esc menu). A pour cut off this way counts for nothing.
    public void Hide()
    {
        Shown = 0f;
        Tip = 0f;
        IsPouring = false;
        stream?.Stop();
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
        Feeder? aimed = null;
        Vector3? point = blocked ? null : mouse.PourPoint(out aimed);
        bool down = Input.IsMouseButtonDown(MouseButton.Right) && point != null;

        // Glide toward the mouse; shown only while pouring. Hovering hides it and keeps its spot right under the mouse,
        // so it appears there when the button goes down.
        bool wasPlaced = placed;
        if (point != null)
        {
            Spot = placed ? Vector3.Lerp(Spot, point.Value, MathF.Min(1f, Follow * dt)) : point.Value;
            placed = true;
        }
        float shownTarget = down ? 1f : 0f;
        Shown += (shownTarget - Shown) * MathF.Min(1f, (down ? FadeInRate : FadeRate) * dt);
        if (Shown < 0.01f) placed = false;

        // It starts rising as soon as you point at a feeder, so it is clear of the top by the time it gets there
        Target = point != null ? FoodSpawner.FeederUnder(view.ToWorld(Spot)) : null;
        float hang = HangHeight(view, Spot, aimed ?? Target);
        Lip = wasPlaced ? Lip + (hang - Lip) * MathF.Min(1f, Rise * dt) : hang;
        Vector3 lipWorld = view.ToWorld(new Vector3(Spot.X, Lip, Spot.Z));
        stream?.Follow(lipWorld, Tip);

        if (!down)
        {
            if (IsPouring) EndRun();
            stream?.Stop();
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

        // Still rising over a feeder: the seed waits until the lip is above it, or it would fall past
        if (Target != null && Lip <= CatchTop(view, Target) + 0.01f) return;

        lastPilePoint = Spot;
        pileTimer = SlowInterval + (FastInterval - SlowInterval) * tilt;

        if (bucket.IsEmpty)
        {
            if (!warnedEmptyBucket) ClickNotes.Say("The seed bucket is empty. Click a seed bag on the bucket panel to fill it.");
            warnedEmptyBucket = true;
            return;
        }
        if (!spawner.HasRoom) return;

        float amount = justPressed ? PinchAmount : PinchAmount + (FullAmount - PinchAmount) * tilt;
        Dictionary<SeedType, float> scoop = bucket.Take(amount);
        stream?.Stop();
        stream = spawner.ThrowFood(view.ToWorld(Spot), lipWorld.Y, scoop, pileTimer * MathF.Max(1f, GameEngine.Instance.SimSpeed), Tip);
        AddToRun(view.ToWorld(Spot), scoop);
    }
}
