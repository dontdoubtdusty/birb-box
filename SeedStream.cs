using System.Numerics;

// The falling seed of one poured pile, for drawing only (5.98.0). The pile itself is a Food that lands all at once; its
// grains leave the bucket's lip one after another over ReleaseTime, which is the time until the next pile, so a held pour
// is one unbroken stream. Each grain starts where the lip was as it left (the bucket keeps moving) and speeds up under
// gravity until it reaches the ground, where the heap takes it over (SeedDrawing.cs).
// FoodSpawner makes, times and drops these; Pouring tells the newest one where the lip is.
public class SeedStream
{
    public const float StartSpeed = 1f;            // how fast seed leaves the lip, world units a second (the pile's too)
    public const float LipSlide = 0.07f;           // seconds a grain slides over the lip before it falls
    private const float LastDrops = 0.35f;         // when the pour stops, what had not left yet does so in this share of the time
    private const float SettleTime = 0.6f;         // seconds after its last grain lands before it is done

    public Vector3 Target { get; }                 // where the pile lands (world)
    public float HeapTop { get; init; }            // how high the heap already there stands: extra grains bounce off that
    public IReadOnlyList<SeedLayer> Layers { get; }
    public IReadOnlyList<int> Grains { get; }      // how many grains each layer started with
    public float ReleaseTime { get; }              // seconds from its first grain leaving the lip to its last
    public float Now { get; private set; }         // seconds since the first grain left
    public bool Done => Now > EndsAt;

    private readonly List<(float Time, Vector3 Lip, float Tip)> track = new();    // where the lip was, and how far the bucket was tipped
    private float? stopped;                        // when the pour ended or the next pile took over

    public SeedStream(Vector3 lip, float floor, IReadOnlyList<SeedLayer> layers, float releaseTime, float tip)
    {
        Target = new Vector3(lip.X, floor, lip.Z);
        Layers = layers;
        Grains = layers.Select(layer => SeedHeap.GrainCount(layer.Amount)).ToList();
        ReleaseTime = MathF.Max(0.05f, releaseTime);
        track.Add((0f, lip, tip));
    }

    private float EndsAt => ReleaseTime + FallTime(track[^1].Lip.Y) + SettleTime;

    public void Advance(float dt) => Now += dt;

    // The bucket moved. No more once it has stopped.
    public void Follow(Vector3 lip, float tip)
    {
        if (stopped != null) return;
        if (Now <= track[^1].Time) track[^1] = (track[^1].Time, lip, tip);
        else track.Add((Now, lip, tip));
    }

    // Nothing more is poured into it: the grains still on their way over the lip come off quickly.
    public void Stop() => stopped ??= Now;

    // When a grain leaves the lip. place: 0 for the first grain of the pile, 1 for the last.
    public float LeavesAt(float place)
    {
        float time = place * ReleaseTime;
        return stopped is float end && time > end ? end + (time - end) * LastDrops : time;
    }

    public (Vector3 Lip, float Tip) LipAt(float time)
    {
        for (int i = track.Count - 1; i >= 0; i--)
        {
            if (track[i].Time > time) continue;
            if (i == track.Count - 1) break;
            float t = (time - track[i].Time) / (track[i + 1].Time - track[i].Time);
            return (Vector3.Lerp(track[i].Lip, track[i + 1].Lip, t), float.Lerp(track[i].Tip, track[i + 1].Tip, t));
        }
        return (track[^1].Lip, track[^1].Tip);
    }

    public float LandsAt(float place)
    {
        float leaves = LeavesAt(place);
        return leaves + FallTime(LipAt(leaves).Lip.Y);
    }

    // Seconds to fall from this height to where the pile lands, and how far a grain has fallen after some of them.
    public float FallTime(float height)
    {
        float drop = MathF.Max(0f, height - Target.Y);
        return (MathF.Sqrt(StartSpeed * StartSpeed + 2f * World.Gravity * drop) - StartSpeed) / World.Gravity;
    }

    public static float Fallen(float seconds) => StartSpeed * seconds + 0.5f * World.Gravity * seconds * seconds;
}
