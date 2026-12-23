// The sound of seed pouring off the bucket's lip, made in code (5.63), a chunk of samples at a time. No Raylib in here:
// SeedSounds feeds it to the audio stream, and it can be rendered to a file on its own.
//
// Seed is thousands of small dry knocks, none with a note of its own. So: random impulses, many faint and a few loud,
// each sent through one of a handful of wide filters (Bands) that rings for about one wave and dies. Every knock shifts
// its filter a little, so no pitch settles in. The knocks come in small clumps (the flow), over a quiet rustle of noise.
public class PourSynth
{
    private const float KnocksSlow = 220f, KnocksFast = 1500f;    // knocks a second, barely tipped to fully tipped
    private const float KnockLevel = 1.9f;
    private const float RustleLevel = 0.06f;
    private const float Width = 1.3f;              // how wide each filter is (its Q): higher rings longer and starts to sound like a note
    private const float BandDrift = 0.18f;         // how far a knock can shift its filter, as a share of its pitch
    private const float FlowRate = 9f;             // how fast the flow thickens and thins, times a second
    private const float FlowDepth = 0.45f;
    private const float RateSlew = 0.04f, PitchSlew = 0.15f;    // seconds to follow a change

    // The filters' middles in Hz and how much of each: mostly dry husk, a little body underneath
    private static readonly (float Hz, float Level)[] Bands =
        { (900f, 0.5f), (1700f, 0.8f), (2700f, 1f), (3900f, 0.9f), (5400f, 0.7f), (7600f, 0.4f) };

    // A band-pass filter: b and a are its settings, z its memory of the last samples.
    private struct Filter
    {
        public float B, A1, A2, Z1, Z2;
    }

    private readonly int sampleRate;
    private readonly Random noise;
    private readonly Filter[] filters = new Filter[Bands.Length];
    private float flow = 1f, flowTarget = 1f, rustleLow, rustleSlow;

    public float Rate { get; private set; }        // how hard it is running now, 0 to 1, smoothed
    public float Pitch { get; private set; } = 1f;

    public PourSynth(int sampleRate, Random noise)
    {
        this.sampleRate = sampleRate;
        this.noise = noise;
        for (int i = 0; i < filters.Length; i++) Tune(i);
    }

    // Fills one chunk. rateTarget: how hard the seed runs (0 none, 1 flat out). thickness: 0 a trickle of knocks, 1 the most.
    // pitchTarget: 1 is normal, higher as a feeder fills.
    public void Fill(float[] chunk, float rateTarget, float thickness, float pitchTarget)
    {
        float rateStep = 1f - MathF.Exp(-1f / (RateSlew * sampleRate));
        float pitchStep = 1f - MathF.Exp(-1f / (PitchSlew * sampleRate));
        float flowStep = 1f - MathF.Exp(-FlowRate * 3f / sampleRate);
        float knocks = float.Lerp(KnocksSlow, KnocksFast, Math.Clamp(thickness, 0f, 1f));

        for (int i = 0; i < chunk.Length; i++)
        {
            Rate += (rateTarget - Rate) * rateStep;
            Pitch += (pitchTarget - Pitch) * pitchStep;
            if (noise.NextDouble() < FlowRate / sampleRate) flowTarget = 1f + FlowDepth * Signed();
            flow += (flowTarget - flow) * flowStep;

            // At most one knock starts per sample; the rest of the filters just keep ringing
            int struck = -1;
            float knock = 0f;
            if (Rate > 0.001f && noise.NextDouble() < knocks * flow / sampleRate)
            {
                struck = noise.Next(filters.Length);
                float size = (float)noise.NextDouble();
                knock = (0.12f + 0.88f * size * size * size) * (noise.Next(2) == 0 ? 1f : -1f) * Rate * KnockLevel;
                Tune(struck);
            }

            float s = 0f;
            for (int f = 0; f < filters.Length; f++) s += Ring(ref filters[f], f == struck ? knock : 0f) * Bands[f].Level;

            // The rustle under them: noise with the lows and the very highs taken off
            rustleLow += (Signed() - rustleLow) * 0.45f;
            rustleSlow += (rustleLow - rustleSlow) * 0.12f;
            s += (rustleLow - rustleSlow) * RustleLevel * Rate * flow;

            chunk[i] = MathF.Tanh(s * 1.5f) / 1.5f;    // soft limit, so a burst never clips hard
        }
    }

    // Sets a filter near its band's pitch, a little off each time.
    private void Tune(int band)
    {
        float hz = MathF.Min(Bands[band].Hz * Pitch * (1f + BandDrift * Signed()), sampleRate * 0.45f);
        float w = MathF.Tau * hz / sampleRate;
        float alpha = MathF.Sin(w) / (2f * Width);
        ref Filter filter = ref filters[band];
        filter.B = alpha / (1f + alpha);
        filter.A1 = -2f * MathF.Cos(w) / (1f + alpha);
        filter.A2 = (1f - alpha) / (1f + alpha);
    }

    // One sample through a filter. An impulse comes out quieter in the low bands, so it is evened out by 1 / B.
    private static float Ring(ref Filter filter, float x)
    {
        float input = x / MathF.Max(filter.B, 0.02f) * 0.12f;
        float y = filter.B * input + filter.Z1;
        filter.Z1 = -filter.A1 * y + filter.Z2;
        filter.Z2 = -filter.B * input - filter.A2 * y;
        return y;
    }

    private float Signed() => (float)noise.NextDouble() * 2f - 1f;
}
