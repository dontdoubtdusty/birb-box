// What the sky does to the rest of the game, apart from how it looks (the look is HologramRenderer and HorizonSky):
//  - thunder heard a few seconds after each lightning strike, sooner and louder the closer it struck (Sounds.PlayThunder);
//  - a close clap startles the birds by their nerve, the same scale as the Hawk's Shadow: Faint-hearted birds scatter,
//    Wary ones often, average ones now and then, Stout-hearted ones only flinch. Rain-proud birds are half as jumpy.
//    Scattered birds leave as regulars and come back later like any of them (arrivals are few until the storm passes);
//  - a log line when a rainbow shows (they're only seen in the Hologram View's sky, so the log points you there).
// Reads Weather.Instance and changes birds, never the weather. Run with the simulation (GameEngine.UpdateSimulation),
// on real seconds like the lightning, so it waits while paused.
public class SkyEvents
{
    // THUNDER
    private const float DelayNear = 0.3f;          // seconds from the glow to the thunder for a strike overhead...
    private const float DelayFar = 7f;             // ...and for one at the far edge

    // CLOSE CLAPS (by nerve; see HawkShadow)
    private const float WaryScatter = 0.35f;       // chance a Wary bird scatters (the rest freeze)
    private const float AverageScatter = 0.1f;     // chance an average bird scatters
    private const float RainProudNerve = 0.5f;     // a Rain-proud bird's chance of scattering is this share of the rest's
    private const float FreezeMin = 3f, FreezeMax = 8f;           // seconds a startled bird keeps still
    private const float BriefFreezeMin = 1f, BriefFreezeMax = 2f; // a Stout-hearted bird's flinch

    // RAINBOWS
    private const float RainbowLogAt = 0.35f;      // a rainbow this strong gets its log line...
    private const float RainbowGoneAt = 0.02f;     // ...and the next one can once this one has faded below this

    private readonly List<(float Wait, float Distance)> rolling = new();    // thunder on its way: seconds to go, how far
    private int strikesSeen;
    private bool rainbowLogged;

    // Starts the thunder for any new strike, plays what has arrived, and notices a rainbow showing or fading.
    public void Update(float dt)
    {
        Weather weather = Weather.Instance;
        if (weather.Strikes != strikesSeen)
        {
            strikesSeen = weather.Strikes;
            rolling.Add((float.Lerp(DelayNear, DelayFar, weather.StrikeDistance), weather.StrikeDistance));
        }

        for (int i = rolling.Count - 1; i >= 0; i--)
        {
            (float wait, float distance) = rolling[i];
            wait -= dt;
            if (wait > 0f)
            {
                rolling[i] = (wait, distance);
                continue;
            }
            rolling.RemoveAt(i);
            Sounds.PlayThunder(distance);
            if (distance < Weather.CloseBelow) Clap();
        }

        if (!rainbowLogged && weather.Rainbow >= RainbowLogAt)
        {
            rainbowLogged = true;
            EventLog.Add("A rainbow stands over the far trees. Step into the garden to see it.");
        }
        else if (rainbowLogged && weather.Rainbow < RainbowGoneAt) rainbowLogged = false;
    }

    // A close thunderclap: every bird going about its day reacts once, by its nerve. One log line if any scattered.
    private static void Clap()
    {
        int scattered = 0;
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>().Where(HawkShadow.CanReact).ToList())
        {
            IReadOnlyList<Trait> traits = bird.Personality;
            bool stout = traits.Contains(Trait.StoutHearted);
            float chance = traits.Contains(Trait.FaintHearted) ? 1f
                         : traits.Contains(Trait.Wary) ? WaryScatter
                         : stout ? 0f
                         : AverageScatter;
            if (bird.Nature.RainProud) chance *= RainProudNerve;

            bird.Startle();
            if (Rng.Chance(chance))
            {
                bird.AddRecord("Fled a thunderclap");    // before it leaves, so the record goes with it to the regulars
                bird.Quiet = true;
                bird.StartLeaving(null);
                scattered++;
            }
            else if (stout) bird.Freeze(Rng.Range(BriefFreezeMin, BriefFreezeMax));
            else bird.Freeze(Rng.Range(FreezeMin, FreezeMax));
        }
        if (scattered > 0) EventLog.Add(scattered == 1 ? "Thunder cracked overhead; one bird scattered." : $"Thunder cracked overhead; {scattered} birds scattered.");
    }
}
