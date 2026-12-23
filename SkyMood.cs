using System.Numerics;

// What makes one sunrise or sunset differ from the next: the colors it leans toward, and how many high, wispy clouds
// there are to catch them. All of it is worked out from the day's number, so nothing is saved, no gameplay roll is used,
// and a day looks the same after loading. HorizonSky blends a mood in while the sun is low; full day and night have none.
// Draw-only.
public readonly record struct SkyMood(
    Vector3 Horizon,    // multiplies the horizon's color (1, 1, 1 leaves it as it is)
    Vector3 Glow,       // the glow along the horizon on the sun's side
    Vector3 High,       // the second glow above it, reaching higher up the sky
    Vector3 Belt)       // the soft band on the far side of the sky while the sun is at the horizon
{
    // THE MOODS
    private static readonly SkyMood Gold = new(new(1.04f, 0.98f, 0.82f), new(0.64f, 0.36f, 0.10f), new(0.20f, 0.10f, 0.07f), new(0.20f, 0.11f, 0.12f));
    private static readonly SkyMood Rose = new(new(1.05f, 0.89f, 0.94f), new(0.62f, 0.26f, 0.20f), new(0.20f, 0.06f, 0.12f), new(0.24f, 0.08f, 0.15f));
    private static readonly SkyMood Peach = new(new(1.07f, 0.95f, 0.88f), new(0.66f, 0.34f, 0.19f), new(0.22f, 0.11f, 0.11f), new(0.24f, 0.11f, 0.12f));
    private static readonly SkyMood Violet = new(new(0.95f, 0.87f, 1.06f), new(0.50f, 0.25f, 0.21f), new(0.12f, 0.05f, 0.17f), new(0.17f, 0.07f, 0.20f));
    private static readonly SkyMood Ember = new(new(1.10f, 0.78f, 0.70f), new(0.86f, 0.25f, 0.06f), new(0.40f, 0.09f, 0.10f), new(0.28f, 0.08f, 0.12f));    // the rare blazing one

    // HOW OFTEN: each mood's share of sunrises (cooler and pinker) and of sunsets (deeper and warmer); each list adds up to 1
    private static readonly (SkyMood Mood, float Share)[] Sunrises = { (Ember, 0.03f), (Rose, 0.35f), (Peach, 0.27f), (Violet, 0.20f), (Gold, 0.15f) };
    private static readonly (SkyMood Mood, float Share)[] Sunsets = { (Ember, 0.10f), (Gold, 0.32f), (Peach, 0.22f), (Rose, 0.21f), (Violet, 0.15f) };
    private const float MostBlend = 0.45f;       // each leans up to this far toward a second mood, so no two are quite alike

    // THE HIGH CLOUDS
    private const float WispsClearBelow = 0.2f;  // a day whose roll is under this has none

    // This morning's or this evening's mood. It changes over at noon and midnight, when none of it shows.
    public static SkyMood For(double days)
    {
        int day = (int)Math.Floor(days);
        bool evening = days - day >= 0.5;
        int seed = day * 2 + (evening ? 1 : 0);
        var moods = evening ? Sunsets : Sunrises;
        SkyMood main = Pick(moods, Roll(seed, 1));
        return main == Ember ? main : Blend(main, Pick(moods, Roll(seed, 2)), Roll(seed, 3) * MostBlend);
    }

    // How many high, wispy clouds there are right now, 0 to 1: drifting from one day's amount to the next, never jumping.
    public static float Wisps(double days)
    {
        int day = (int)Math.Floor(days);
        float roll = float.Lerp(Roll(day, 4), Roll(day + 1, 4), MathEx.Smooth((float)(days - day)));
        return Math.Clamp((roll - WispsClearBelow) / (1f - WispsClearBelow) * 1.3f, 0f, 1f);
    }

    // The mood a roll (0 to 1) lands on.
    private static SkyMood Pick((SkyMood Mood, float Share)[] moods, float roll)
    {
        foreach ((SkyMood mood, float share) in moods)
        {
            if (roll < share) return mood;
            roll -= share;
        }
        return moods[^1].Mood;
    }

    private static SkyMood Blend(SkyMood a, SkyMood b, float t) =>
        new(Vector3.Lerp(a.Horizon, b.Horizon, t), Vector3.Lerp(a.Glow, b.Glow, t), Vector3.Lerp(a.High, b.High, t), Vector3.Lerp(a.Belt, b.Belt, t));

    // A fixed roll from 0 to 1 for this number: the same every time, with neighboring numbers unrelated.
    private static float Roll(int number, int salt)
    {
        uint h = (uint)number * 374761393u + (uint)salt * 668265263u;
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        h *= 2246822519u;
        return (h ^ (h >> 15)) / 4294967296f;
    }
}
