using Raylib_cs;

// The creek's trickle: a quiet looping stream of running water that swells as the view comes near the creek and fades
// away from it, in the room view and the Hologram View alike. Follows the Birds volume (so it is gone in the store or
// with the box off) and steps back behind the radio and the Esc menu.
// File: resources/sounds/creek.ogg, played on repeat. It is optional: with no file the creek is silent.
// Played from Sounds.Update; Nearness works out how near the view is from the creek.
public static class CreekSound
{
    // LOUDNESS AND REACH
    private const float Volume = 0.08f;
    private const float FullWithin = 2.5f;         // world units from the water's edge where the trickle is at full
    private const float HeardWithin = 14f;         // and where it has faded away
    private const float QuietShare = 0.4f;         // while the Esc menu or the Designer is open
    private const float RadioDuck = 0.5f;          // how much a loud radio covers it
    private const float FadeInRate = 0.9f;         // how quickly it eases in, per second: about 2 s to half, 4 to 5 s to nearly full
    private const float FadeOutRate = 2.5f;        // and out
    private const float AudibleBelow = 0.002f;     // below this the stream is stopped to save work

    private static Music loop;
    private static bool hasLoop;
    private static bool playing;
    private static float level;                    // how much of full it is right now, 0 to 1
    private static float lead;                     // what level follows: it eases toward the target first, so the sound starts from nothing with no jump

    // Loads the loop if its file is there. Called once the audio device is open.
    public static void Load()
    {
        string file = Assets.PathTo("sounds/creek.ogg");
        hasLoop = File.Exists(file);
        if (!hasLoop) return;

        loop = Raylib.LoadMusicStream(file);
        loop.Looping = true;    // a music stream restarts from the top when it ends
        Raylib.SetMusicVolume(loop, 0f);
    }

    public static void Unload()
    {
        if (hasLoop) Raylib.UnloadMusicStream(loop);
    }

    // 0 to 1: how near the view is to the creek, from the distance (world units) between its centre and the water.
    // Full right beside it, nothing past HeardWithin, and nothing at all with no creek.
    public static float Nearness(float distance) => 1f - MathEx.Smooth(distance, FullWithin, HeardWithin);

    // Called every frame from Sounds.Update. nearness: from Nearness. soundShare: the Birds volume (0 in the store or with the box off).
    public static void Update(float dt, float nearness, bool quiet, float soundShare, float radioHeard)
    {
        if (!hasLoop) return;

        float target = nearness * MathF.Min(1f, soundShare) * (1f - RadioDuck * radioHeard) * (quiet ? QuietShare : 1f);
        target = Math.Clamp(target, 0f, 1f);
        lead += (target - lead) * MathF.Min(1f, (target > lead ? FadeInRate : FadeOutRate) * dt);
        level += (lead - level) * MathF.Min(1f, (lead > level ? FadeInRate : FadeOutRate) * dt);

        if (!playing && target > AudibleBelow)
        {
            playing = true;
            Raylib.SetMusicVolume(loop, 0f);
            Raylib.PlayMusicStream(loop);
            Raylib.SeekMusicStream(loop, Rng.Loose.Range(0f, Raylib.GetMusicTimeLength(loop)));    // no two visits start the same
        }
        else if (playing && target <= AudibleBelow && level < AudibleBelow)
        {
            playing = false;
            Raylib.StopMusicStream(loop);
        }
        if (!playing) return;

        Raylib.SetMusicVolume(loop, level * Volume);
        Raylib.UpdateMusicStream(loop);
    }
}
