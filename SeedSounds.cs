using System.Numerics;
using Raylib_cs;

// The sounds of seed (5.42), made in code until there are recordings.
//
// THE POUR: a live stream, generated a chunk at a time. A soft hiss of grains sliding off the lip with separate grain
// ticks on top, thicker the further the bucket tips and thinning out as it empties, plus a faint hologram shimmer
// (three soft tones with a slow tremolo and an occasional high sparkle). Pouring into a feeder raises the pitch as the
// feeder fills, like filling a bottle. Your own sounds/pour.wav (a seamless loop) replaces the rattle; the shimmer stays.
//
// THE LANDING: each pile that lands sets off a short patter of ticks, spread over about a third of a second, in a
// voice that depends on what it hit: dirt (a dull tap), a tray (wood), a tube feeder (glass) or a rock (a hard click).
// Seed landing in water already plips (Food.SinkInWater). Ticks into a feeder rise in pitch as it fills. A full feeder
// that overflows gives a short spill. Recordings seed_dirt_N.wav, seed_tray_N.wav, seed_tube_N.wav, seed_rock_N.wav and
// seed_spill_N.wav in resources/sounds replace the made ones.
//
// VOICE LIMITS (see claude/game-perf-lessons.md): ticks of one surface never start closer than MinGap apart (late ones
// wait a moment, then are dropped), at most MaxPending wait at once, and each surface has a fixed number of voices.
// So a heavy pour patters instead of stacking into one loud crack.
//
// Landing ticks are garden sounds (Birds volume, faded in the fog, gone in the store); the pour is the player's own
// sound (Effects volume).
public static class SeedSounds
{
    public enum Surface { Dirt, Tray, Tube, Rock }

    private const int SampleRate = 44100;
    private const int ChunkFrames = 2048;          // about 46 ms per chunk; the stream holds two

    // LEVELS
    private const float PourVolume = 0.8f;
    private const float PourRecordedVolume = 0.6f;
    private const float TickVolume = 0.5f;
    private const float SpillVolume = 0.45f;

    // THE POUR'S MIX (inside the stream, before PourVolume)
    private const float HissLevel = 0.05f;
    private const float GrainsSlow = 40f, GrainsFast = 380f;    // grain ticks a second, barely tipped to fully tipped
    private const float GrainAmpMin = 0.04f, GrainAmpMax = 0.14f;
    private const float GrainFreqMin = 1800f, GrainFreqMax = 5200f;
    private const float GrainDecayMin = 0.002f, GrainDecayMax = 0.006f;    // seconds for a grain to fade to about a third
    private const float ShimmerLevel = 0.014f;
    private const float ShimmerBase = 1320f;
    private const float TremoloRate = 5.5f;
    private const float SparklesPerSecond = 6f;
    private const float ThinBelow = 0.15f;         // the bucket share below which the stream thins out as it empties
    private const float FeederPitchRise = 0.45f;   // pouring into a full feeder sounds this much higher than into an empty one
    private const float RateSlew = 0.04f, PitchSlew = 0.15f;    // seconds to follow a change

    // THE PATTER
    private const float PatterSpread = 0.32f;      // seconds a landing's ticks are spread over
    private const float MinGap = 0.022f;           // the closest two ticks of one surface may start
    private const float MaxLate = 0.15f;           // a tick held back longer than this is dropped
    private const int MaxPending = 48;
    private const float TickPitchRise = 0.35f;     // ticks into a full feeder, this much higher than into an empty one
    private const float SpillGap = 0.25f;
    private const int TickVoices = 6;
    private const float HearingMargin = 6f;        // world units past the view's edge where a landing can still be heard

    private struct Grain
    {
        public float Phase, Step, Amp, Fade;
    }

    private struct PendingTick
    {
        public double At;
        public Surface Surface;
        public Vector3 Position;
        public float Volume, Pitch;
    }

    private static readonly Random noise = new();    // its own generator, so sound never shifts the game's random rolls
    private static AudioStream stream;
    private static bool loaded;
    private static readonly float[] chunk = new float[ChunkFrames];
    private static readonly Grain[] grains = new Grain[40];
    private static int grainCount;
    private static float rate, rateTarget, pitch = 1f, pitchTarget = 1f, density;
    private static float hissLow, hissSlow, shimmer1, shimmer2, shimmer3, tremolo;

    private static Music pourLoop;
    private static bool hasPourLoop;

    private static readonly SoundPool[][] tickPools = new SoundPool[4][];
    private static SoundPool[] spillPools = Array.Empty<SoundPool>();
    private static readonly List<PendingTick> pending = new();
    private static readonly double[] lastTick = new double[4];
    private static double lastSpill;

    // ---------------- LOADING ----------------

    // Makes (or loads) every sound and starts the pour stream silent. After the audio device is up.
    public static void Load()
    {
        var synth = new Random(5420);    // the same made sounds every run
        foreach (Surface surface in Enum.GetValues<Surface>())
        {
            string name = surface.ToString().ToLowerInvariant();
            SoundPool[] recorded = LoadRecorded($"seed_{name}");
            tickPools[(int)surface] = recorded.Length > 0 ? recorded
                : Enumerable.Range(0, 4).Select(_ => new SoundPool(MakeSound(MakeTick(surface, synth)), TickVoices)).ToArray();
        }
        SoundPool[] spills = LoadRecorded("seed_spill");
        spillPools = spills.Length > 0 ? spills : new[] { new SoundPool(MakeSound(MakeSpill(synth)), 2) };

        string loopFile = Assets.PathTo("sounds/pour.wav");
        hasPourLoop = File.Exists(loopFile);
        if (hasPourLoop)
        {
            pourLoop = Raylib.LoadMusicStream(loopFile);
            Raylib.SetMusicVolume(pourLoop, 0f);
            Raylib.PlayMusicStream(pourLoop);
        }

        Raylib.SetAudioStreamBufferSizeDefault(ChunkFrames);
        stream = Raylib.LoadAudioStream(SampleRate, 32, 1);
        Raylib.SetAudioStreamBufferSizeDefault(0);
        Raylib.SetAudioStreamVolume(stream, 0f);
        Raylib.PlayAudioStream(stream);
        loaded = true;
    }

    public static void Unload()
    {
        if (!loaded) return;
        Raylib.UnloadAudioStream(stream);
        if (hasPourLoop) Raylib.UnloadMusicStream(pourLoop);
        foreach (SoundPool[] pools in tickPools) foreach (SoundPool pool in pools) pool.Unload();
        foreach (SoundPool pool in spillPools) pool.Unload();
        loaded = false;
    }

    // Every file named <prefix>_1.wav, <prefix>_2.wav, ... until a number is missing (none is fine: the made ones are used).
    private static SoundPool[] LoadRecorded(string prefix)
    {
        var found = new List<SoundPool>();
        for (int i = 1; File.Exists(Assets.PathTo($"sounds/{prefix}_{i}.wav")); i++) found.Add(new SoundPool($"sounds/{prefix}_{i}.wav", TickVoices));
        return found.ToArray();
    }

    // ---------------- EVERY FRAME ----------------

    // Follows the pour and plays the ticks that are due. quiet: the Esc menu or the Designer is open.
    public static void Update(Pouring pour, SeedBucket bucket, bool quiet)
    {
        if (!loaded) return;

        // How hard the seed is running, thinning as the bucket empties; the pitch climbs as the target feeder fills
        float share = bucket.Total / SeedBucket.Capacity;
        float thin = share >= ThinBelow ? 1f : float.Lerp(0.2f, 1f, share / ThinBelow);
        bool running = pour.IsPouring && !bucket.IsEmpty && pour.Shown > 0.3f;
        rateTarget = running ? float.Lerp(0.35f, 1f, pour.Tilt) * thin : 0f;
        density = float.Lerp(GrainsSlow, GrainsFast, pour.Tilt) * thin;
        float feederFull = pour.Target is Feeder feeder ? feeder.Held / feeder.Info.Capacity : 0f;
        pitchTarget = 1f + FeederPitchRise * Math.Clamp(feederFull, 0f, 1f);

        float level = quiet ? 0f : Sounds.EffectsLevel;
        Raylib.SetAudioStreamVolume(stream, PourVolume * level);
        for (int i = 0; i < 2 && Raylib.IsAudioStreamProcessed(stream); i++)
        {
            FillPourChunk();
            Raylib.UpdateAudioStream<float>(stream, chunk, ChunkFrames);
        }
        if (hasPourLoop)
        {
            Raylib.SetMusicVolume(pourLoop, rate * PourRecordedVolume * level);
            Raylib.SetMusicPitch(pourLoop, pitch);
            Raylib.UpdateMusicStream(pourLoop);
        }

        PlayDueTicks();
    }

    // ---------------- THE PATTER ----------------

    // A pile of seed has just hit something. amount: how much seed (a full pour pile is 1). feederFull: how full the
    // feeder now is (0 to 1), for ticks into a feeder.
    public static void Landed(Vector3 worldPos, Surface surface, float amount, float feederFull = 0f)
    {
        if (!loaded || pending.Count >= MaxPending) return;
        if (!GameEngine.Instance.View.Contains(worldPos, HearingMargin)) return;    // too far out in the fog to hear: don't queue
        double now = Raylib.GetTime();
        int ticks = Math.Clamp((int)(2 + amount * 9f), 2, 12);
        float pitchBase = surface is Surface.Tray or Surface.Tube ? 1f + TickPitchRise * Math.Clamp(feederFull, 0f, 1f) : 1f;
        float weight = 0.6f + 0.4f * MathF.Min(amount, 1f);
        for (int k = 0; k < ticks && pending.Count < MaxPending; k++)
        {
            // The first tick is the hit; the rest trail off, closer together at the start
            float delay = k == 0 ? 0f : PatterSpread * MathF.Pow(k / (float)ticks, 1.6f) * Range(0.7f, 1.3f);
            float volume = TickVolume * weight * (k == 0 ? 1f : Range(0.3f, 0.75f));
            pending.Add(new PendingTick { At = now + delay, Surface = surface, Position = worldPos, Volume = volume, Pitch = pitchBase * Range(0.92f, 1.08f) });
        }
    }

    // A full feeder overflowing onto the dirt.
    public static void Spill(Vector3 worldPos)
    {
        if (!loaded) return;
        double now = Raylib.GetTime();
        if (now - lastSpill < SpillGap) return;
        lastSpill = now;
        Sounds.PlayInGarden(spillPools[noise.Next(spillPools.Length)], worldPos, SpillVolume, Range(0.92f, 1.08f));
    }

    // Starts the ticks whose time has come, keeping each surface's ticks at least MinGap apart.
    private static void PlayDueTicks()
    {
        double now = Raylib.GetTime();
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            PendingTick tick = pending[i];
            if (tick.At > now) continue;
            int s = (int)tick.Surface;
            if (now - lastTick[s] < MinGap)
            {
                if (now - tick.At > MaxLate) pending.RemoveAt(i);    // waited too long: dropped
                continue;
            }
            lastTick[s] = now;
            SoundPool[] pools = tickPools[s];
            Sounds.PlayInGarden(pools[noise.Next(pools.Length)], tick.Position, tick.Volume, tick.Pitch);
            pending.RemoveAt(i);
        }
    }

    // ---------------- THE POUR STREAM ----------------

    // One chunk of the pour: hiss, grain ticks and shimmer, each following the smoothed pour rate.
    private static void FillPourChunk()
    {
        float rateStep = 1f - MathF.Exp(-1f / (RateSlew * SampleRate));
        float pitchStep = 1f - MathF.Exp(-1f / (PitchSlew * SampleRate));
        float twoPi = MathF.PI * 2f;
        bool rattle = !hasPourLoop;
        for (int i = 0; i < ChunkFrames; i++)
        {
            rate += (rateTarget - rate) * rateStep;
            pitch += (pitchTarget - pitch) * pitchStep;
            float s = 0f;

            if (rate > 0.001f)
            {
                if (rattle)
                {
                    // Hiss: white noise with the lows and the very highs taken off
                    float n = (float)noise.NextDouble() * 2f - 1f;
                    hissLow += (n - hissLow) * 0.45f;
                    hissSlow += (hissLow - hissSlow) * 0.12f;
                    s += (hissLow - hissSlow) * HissLevel * rate;

                    if (noise.NextDouble() < density * rate / SampleRate)
                    {
                        AddGrain(Range(GrainFreqMin, GrainFreqMax) * pitch, Range(GrainAmpMin, GrainAmpMax) * rate, Range(GrainDecayMin, GrainDecayMax));
                    }
                }
                if (noise.NextDouble() < SparklesPerSecond * rate / SampleRate)
                {
                    AddGrain(Range(4000f, 7000f) * pitch, 0.03f * rate, 0.06f);
                }

                // Shimmer: three soft tones, a slow tremolo
                float f = ShimmerBase * pitch / SampleRate * twoPi;
                shimmer1 = (shimmer1 + f) % twoPi;
                shimmer2 = (shimmer2 + f * 1.5f) % twoPi;
                shimmer3 = (shimmer3 + f * 2.01f) % twoPi;
                tremolo = (tremolo + TremoloRate / SampleRate * twoPi) % twoPi;
                float tones = MathF.Sin(shimmer1) + 0.6f * MathF.Sin(shimmer2) + 0.35f * MathF.Sin(shimmer3);
                s += tones * ShimmerLevel * rate * (0.6f + 0.4f * MathF.Sin(tremolo));
            }

            // Grains ring out even after the pour stops
            for (int g = grainCount - 1; g >= 0; g--)
            {
                ref Grain grain = ref grains[g];
                s += MathF.Sin(grain.Phase) * grain.Amp;
                grain.Phase += grain.Step;
                grain.Amp *= grain.Fade;
                if (grain.Amp < 0.0005f) grains[g] = grains[--grainCount];
            }

            chunk[i] = MathF.Tanh(s * 1.5f) / 1.5f;    // soft limit, so a burst never clips hard
        }
    }

    // A ringing tick at this pitch, fading to about a third in decay seconds. Ignored when every slot is busy.
    private static void AddGrain(float frequency, float amp, float decay)
    {
        if (grainCount >= grains.Length) return;
        grains[grainCount++] = new Grain
        {
            Phase = 0f,
            Step = frequency / SampleRate * MathF.PI * 2f,
            Amp = amp,
            Fade = MathF.Exp(-1f / (decay * SampleRate)),
        };
    }

    private static float Range(float min, float max) => min + (float)noise.NextDouble() * (max - min);

    // ---------------- MAKING THE ONE-SHOTS ----------------

    // One tick for a surface: a short click of noise plus the ringing that surface makes.
    private static float[] MakeTick(Surface surface, Random r)
    {
        float[] samples = new float[(int)(SampleRate * (surface == Surface.Tube ? 0.12f : 0.08f))];
        float Rand(float min, float max) => min + (float)r.NextDouble() * (max - min);
        (float freq, float decay, float amp)[] rings = surface switch
        {
            Surface.Dirt => new[] { (Rand(140f, 220f), 0.018f, 0.5f) },
            Surface.Tray => new[] { (Rand(750f, 950f), 0.022f, 0.7f), (Rand(1600f, 1900f), 0.014f, 0.4f) },
            Surface.Tube => new[] { (Rand(2800f, 3400f), 0.045f, 0.6f), (Rand(4600f, 5300f), 0.03f, 0.35f) },
            _ => new[] { (Rand(1900f, 2400f), 0.01f, 0.6f), (Rand(3300f, 3900f), 0.008f, 0.4f) },
        };
        float clickDecay = surface == Surface.Dirt ? 0.006f : 0.0015f;
        float clickAmp = surface == Surface.Dirt ? 0.9f : 0.5f;
        float filter = surface == Surface.Dirt ? 0.25f : 0.8f;    // dirt's click is duller
        float low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)SampleRate;
            float n = (float)r.NextDouble() * 2f - 1f;
            low += (n - low) * filter;
            float s = low * clickAmp * MathF.Exp(-t / clickDecay);
            foreach ((float freq, float decay, float amp) in rings) s += MathF.Sin(t * freq * MathF.PI * 2f) * amp * MathF.Exp(-t / decay);
            samples[i] = s;
        }
        return Normalized(samples, 0.85f);
    }

    // A half-second spill: a quick run of wood and dirt ticks over a soft hiss, thinning out.
    private static float[] MakeSpill(Random r)
    {
        float[] samples = new float[(int)(SampleRate * 0.5f)];
        for (int g = 0; g < 26; g++)
        {
            float start = 0.4f * MathF.Pow((float)r.NextDouble(), 1.8f);
            float[] tick = MakeTick(g % 3 == 0 ? Surface.Tray : Surface.Dirt, r);
            float gain = 0.25f + 0.5f * (float)r.NextDouble();
            int offset = (int)(start * SampleRate);
            for (int i = 0; i < tick.Length && offset + i < samples.Length; i++) samples[offset + i] += tick[i] * gain;
        }
        float low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)SampleRate;
            low += ((float)r.NextDouble() * 2f - 1f - low) * 0.3f;
            samples[i] += low * 0.08f * MathF.Exp(-t / 0.15f);
        }
        return Normalized(samples, 0.85f);
    }

    private static float[] Normalized(float[] samples, float peak)
    {
        float max = samples.Max(MathF.Abs);
        if (max > 0f) for (int i = 0; i < samples.Length; i++) samples[i] *= peak / max;
        return samples;
    }

    // A Raylib sound from samples (-1 to 1), by way of a 16-bit mono WAV held in memory.
    private static Sound MakeSound(float[] samples)
    {
        using var memory = new MemoryStream();
        using (var w = new BinaryWriter(memory, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            int dataBytes = samples.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + dataBytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(dataBytes);
            foreach (float s in samples) w.Write((short)(Math.Clamp(s, -1f, 1f) * 32767f));
        }
        Wave wave = Raylib.LoadWaveFromMemory(".wav", memory.ToArray());
        Sound sound = Raylib.LoadSoundFromWave(wave);
        Raylib.UnloadWave(wave);
        return sound;
    }
}
