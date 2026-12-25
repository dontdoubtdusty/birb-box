using BirbEngine;
using System.Numerics;
using Raylib_cs;

// Which of its calls a bird gives: its everyday song, or a short one that goes with a reaction (Bird.Acts.cs).
public enum BirdCall { Song, Greeting, Alarm, Delight }

// Every sound in the game is loaded and played from here, except the radio's music and static (see RadioPlayer).
public static class Sounds
{
    // PLAYER VOLUME (the Settings page in the Esc menu). 0 = silent, 1 = full.
    public static float Master = 1f;
    public static float HumLevel = 1f;
    public static float BirdLevel = 1f;
    public static float EffectsLevel = 1f;    // feathers, dial clicks, buttons and the projector

    private static Sound dialClick;
    private static Sound featherLand;
    private static Sound featherPickup;
    private static Sound radioButton;
    private static Sound projectorStart;
    private static Sound projectorStop;
    private const float ProjectorVolume = 0.5f;
    private static float projectorWait = -1f;      // seconds until a delayed projector sound starts; below 0 when none is waiting
    private static bool projectorWaitingOn;        // which one is waiting: start (true) or stop

    // The power button (the logo). Your own sounds/power_click.wav if it's there, otherwise the radio's button click.
    // The projector's whir starts PowerClickLead seconds after it, so the click is heard on its own first.
    private static Sound powerClick;
    private static bool hasPowerClick;
    private const float PowerClickVolume = 0.8f;
    public const float PowerClickLead = 0.1f;

    // The BIRBS / SHOP rocker. Your own sounds/rocker_clack.wav if it's there (played as it is); otherwise
    // sounds/rocker_click.wav, or failing that the radio's button click, played lower and louder so the chunky switch
    // sounds heavy.
    private static Sound rockerClick;
    private static bool hasRockerClick, rockerIsClack;
    private const float RockerVolume = 0.95f;
    private const float RockerPitch = 0.72f;    // how far the borrowed click is lowered (1 = as recorded)

    // The hum is streamed as Music, so it loops on its own without a gap
    private static Music holoHum;
    private const float HumVolume = 0.22f;
    private const float HumQuietVolume = 0.08f;    // while the Esc menu or the Designer is open
    private const float HumFadeRate = 3f;          // how quickly it eases between the two

    // THE HOLOGRAM VIEW: standing in the garden, the birds and the rain come forward and the box's hum steps back
    private const float ObserverHumShare = 0.35f;
    private const float ObserverBirdBoost = 1.35f;
    private static float humVolume = 0f;           // starts silent and fades in

    // RAIN on the garden (sounds/rain.wav, a seamless loop, streamed like the hum). Heard with the birds:
    // it follows the Birds volume, fades out with them in the store, and grows with how hard it's raining.
    private static Music rainLoop;
    private static bool hasRain;
    private const float RainVolume = 0.3f;
    private const float RainQuietShare = 0.4f;     // while the Esc menu or the Designer is open
    private const float StormRainLouder = 0.35f;   // a full thunderstorm's rain is this much louder

    // THUNDER (thunder_far_1.wav, thunder_near_1.wav... any count; placeholders from tools/make_thunder.py).
    // Heard with the birds, like the rain; far rolls quieter and lower, close cracks louder (see SkyEvents).
    private static SoundPool[] thunderFar = null!;
    private static SoundPool[] thunderNear = null!;
    private const float ThunderFarVolume = 0.35f;     // at the near edge of "far"; fades to a share of it at the far edge
    private const float ThunderNearVolume = 0.6f;

    // BIRDS. Each species has one or more calls; see tools/make_sounds.py for how they're made.
    // By file name without its number: call_emberwing, greet_emberwing... (CallName). The short calls that go with
    // reactions are made by tools/make_reaction_calls.py. A Designer species' are loaded the first time one of its birds calls (CallsFor).
    private static readonly Dictionary<string, SoundPool[]> calls = new();
    private static SoundPool flapTakeoff = null!;
    private static SoundPool flapLand = null!;
    private static SoundPool[] pecks = null!;
    private static SoundPool[] sips = null!;       // a bird drinking at the pool (sip_1.wav, sip_2.wav...)
    private static SoundPool[] splashes = null!;   // a bird bathing (splash_1.wav, ...)

    private const float CallVolume = 0.15f;
    private const float AlarmVolume = 0.2f;
    private const float FlapVolume = 0.35f;
    private const float PeckVolume = 0.18f;
    private const float SipVolume = 0.12f;
    private const float SplashVolume = 0.16f;

    // CROWD HUSH: a bird holds its call if another bird called within this distance in the last few seconds
    private const float HushRadius = 5f;
    private const float HushTime = 4f;
    private static readonly List<(Vector3 Position, double Time)> recentCalls = new();
    private const float AlarmHushTime = 1f;       // the same for alarm calls, so one bird cries out for its neighbors
    private static readonly List<(Vector3 Position, double Time)> recentAlarms = new();

    // Birds past the hologram's edge are heard softly, fading out over this share of its radius
    private const float OffscreenStartVolume = 0.4f;
    private const float FadeShare = 1f;

    // Bird sounds fade out while the store is showing (the birds keep living, just out of earshot)
    private static float birdVolume = 1f;

    public static void Load()
    {
        Raylib.InitAudioDevice();
        dialClick = Raylib.LoadSound(Assets.PathTo("sounds/dial_click.wav"));
        featherLand = Raylib.LoadSound(Assets.PathTo("sounds/feather_land.wav"));
        featherPickup = Raylib.LoadSound(Assets.PathTo("sounds/feather_pickup.wav"));
        radioButton = Raylib.LoadSound(Assets.PathTo("sounds/radio_button.wav"));
        projectorStart = Raylib.LoadSound(Assets.PathTo("sounds/projector_start.wav"));
        projectorStop = Raylib.LoadSound(Assets.PathTo("sounds/projector_stop.wav"));
        string rockerFile = Assets.PathTo("sounds/rocker_clack.wav");
        rockerIsClack = File.Exists(rockerFile);
        if (!rockerIsClack) rockerFile = Assets.PathTo("sounds/rocker_click.wav");
        hasRockerClick = File.Exists(rockerFile);
        if (hasRockerClick) rockerClick = Raylib.LoadSound(rockerFile);
        string powerFile = Assets.PathTo("sounds/power_click.wav");
        hasPowerClick = File.Exists(powerFile);
        if (hasPowerClick) powerClick = Raylib.LoadSound(powerFile);

        holoHum = Raylib.LoadMusicStream(Assets.PathTo("sounds/holo_hum.wav"));
        Raylib.SetMusicVolume(holoHum, 0f);
        Raylib.PlayMusicStream(holoHum);

        string rainFile = Assets.PathTo("sounds/rain.wav");
        hasRain = File.Exists(rainFile);
        if (hasRain)
        {
            rainLoop = Raylib.LoadMusicStream(rainFile);
            Raylib.SetMusicVolume(rainLoop, 0f);
            Raylib.PlayMusicStream(rainLoop);
        }
        Ambience.Load();
        CreekSound.Load();
        SeedSounds.Load();

        // Calls are found by species key: call_emberwing_1.wav, call_emberwing_2.wav, and so on.
        foreach (Species type in Birds.All.Where(species => species.BuiltIn))
        {
            foreach (BirdCall kind in Enum.GetValues<BirdCall>()) calls[CallName(type, kind)] = LoadNumbered(CallName(type, kind));
        }
        flapTakeoff = new SoundPool("sounds/flap_takeoff.wav");
        flapLand = new SoundPool("sounds/flap_land.wav");
        pecks = LoadNumbered("peck");
        sips = LoadNumbered("sip");
        splashes = LoadNumbered("splash");
        thunderFar = LoadNumbered("thunder_far");
        thunderNear = LoadNumbered("thunder_near");
    }

    // Every file named <prefix>_1.wav, <prefix>_2.wav, ... until a number is missing.
    // quiet: no log line when there are none (a Designer species borrowing a voice usually has no files of its own).
    private static SoundPool[] LoadNumbered(string prefix, bool quiet = false)
    {
        var found = new List<SoundPool>();
        for (int i = 1; File.Exists(Assets.PathTo($"sounds/{prefix}_{i}.wav")); i++)
        {
            found.Add(new SoundPool($"sounds/{prefix}_{i}.wav"));
        }
        if (found.Count == 0 && !quiet) EventLog.Add($"No sound files found for {prefix}.");
        return found.ToArray();
    }

    public static void Unload()
    {
        Raylib.UnloadSound(dialClick);
        Raylib.UnloadSound(featherLand);
        Raylib.UnloadSound(featherPickup);
        Raylib.UnloadSound(radioButton);
        Raylib.UnloadSound(projectorStart);
        Raylib.UnloadSound(projectorStop);
        if (hasRockerClick) Raylib.UnloadSound(rockerClick);
        if (hasPowerClick) Raylib.UnloadSound(powerClick);
        Raylib.UnloadMusicStream(holoHum);
        if (hasRain) Raylib.UnloadMusicStream(rainLoop);
        Ambience.Unload();
        CreekSound.Unload();
        SeedSounds.Unload();

        foreach (SoundPool[] pools in calls.Values)
        {
            foreach (SoundPool pool in pools) pool.Unload();
        }
        flapTakeoff.Unload();
        flapLand.Unload();
        foreach (SoundPool pool in pecks) pool.Unload();
        foreach (SoundPool pool in sips) pool.Unload();
        foreach (SoundPool pool in splashes) pool.Unload();
        foreach (SoundPool pool in thunderFar) pool.Unload();
        foreach (SoundPool pool in thunderNear) pool.Unload();

        Raylib.CloseAudioDevice();
    }

    // Called every frame. Keeps the hum fed and eases its volume toward loud or quiet.
    // birdsShowing: false while the store is up, which fades the birds out. powerOn: false while the box is off, which
    // also fades out calls and thunder already sounding, then stops them, so a switched-off box is silent.
    // power: how far the projector is on (0 to 1); the hum follows it. rain: how hard it's raining in the garden (0 to 1).
    // observer: how far into the Hologram View the player is (0 to 1).
    // daylight: 1 by day, fading to 0 through dusk (the forest's ambience is only heard by day).
    // radioHeard: how loud the radio is right now (0 to 1); the forest steps back behind it.
    // creekNear: how near the view is to the creek (0 to 1, from CreekSound.Nearness).
    public static void Update(float dt, bool quiet, bool birdsShowing, bool powerOn, float power, float rain, float observer,
                              float daylight, float radioHeard, float creekNear)
    {
        Raylib.SetMasterVolume(Master);

        float target = (quiet ? HumQuietVolume : HumVolume) * power * (1f - (1f - ObserverHumShare) * observer);
        humVolume += (target - humVolume) * MathF.Min(1f, HumFadeRate * dt);
        Raylib.SetMusicVolume(holoHum, humVolume * HumLevel);
        Raylib.UpdateMusicStream(holoHum);

        float birdTarget = birdsShowing && powerOn ? 1f + (ObserverBirdBoost - 1f) * observer : 0f;
        birdVolume += (birdTarget - birdVolume) * MathF.Min(1f, HumFadeRate * dt);

        SoundPool.FadeAll(powerOn, dt);

        Ambience.Update(dt, observer, daylight, rain, quiet, birdVolume * BirdLevel, radioHeard);
        CreekSound.Update(dt, creekNear, quiet, birdVolume * BirdLevel, radioHeard);

        if (hasRain)
        {
            float rainLevel = RainVolume * rain * (1f + StormRainLouder * Weather.Instance.Storm) * birdVolume * BirdLevel * (quiet ? RainQuietShare : 1f);
            Raylib.SetMusicVolume(rainLoop, rainLevel);
            Raylib.UpdateMusicStream(rainLoop);
        }

        // A projector sound waiting behind the power button's click
        if (projectorWait >= 0f)
        {
            projectorWait -= dt;
            if (projectorWait < 0f) StartProjectorSound(projectorWaitingOn);
        }
    }

    public static float GardenLevel => birdVolume;    // how loud the garden's own sounds are now, before the player's Birds volume

    // The bezel ring passing a notch (see Dial)
    public static void PlayDialClick()
    {
        Raylib.SetSoundVolume(dialClick, EffectsLevel);
        Raylib.PlaySound(dialClick);
    }

    // The Birb Cube switching on (a click and a rising whir) or off (a click and a falling one).
    // Whichever is playing (or waiting) stops, so switching quickly never stacks them.
    // delay: seconds before it starts (the power button's click goes first).
    public static void PlayProjector(bool on, float delay = 0f)
    {
        Raylib.StopSound(projectorStart);
        Raylib.StopSound(projectorStop);
        projectorWait = -1f;
        if (delay > 0f)
        {
            projectorWait = delay;
            projectorWaitingOn = on;
        }
        else StartProjectorSound(on);
    }

    private static void StartProjectorSound(bool on)
    {
        Sound sound = on ? projectorStart : projectorStop;
        Raylib.SetSoundVolume(sound, ProjectorVolume * EffectsLevel);
        Raylib.PlaySound(sound);
    }

    // The power button (the logo) going in
    public static void PlayPowerClick()
    {
        if (hasPowerClick) PlayVaried(powerClick, PowerClickVolume);
        else PlayVaried(radioButton, 0.7f);
    }

    // A push button on the radio going down
    public static void PlayRadioButton() => PlayVaried(radioButton, 0.7f);

    // The rocker switch snapping over to the other scene
    public static void PlayRocker()
    {
        if (!hasRockerClick) PlayVaried(radioButton, RockerVolume, RockerPitch);
        else if (rockerIsClack) PlayVaried(rockerClick, RockerVolume);
        else PlayVaried(rockerClick, RockerVolume, RockerPitch);
    }

    // A bird's feather settling on the dirt, and the player collecting one.
    // A small random pitch shift keeps a run of feathers from sounding identical.
    public static void PlayFeatherLand() => PlayVaried(featherLand, 0.4f);
    public static void PlayFeatherPickup() => PlayVaried(featherPickup, 0.6f);

    // pitch: 1 as recorded; lower is deeper. A small random shift is added on top.
    private static void PlayVaried(Sound sound, float volume, float pitch = 1f)
    {
        Raylib.SetSoundPitch(sound, pitch * Rng.Loose.Range(0.94f, 1.06f));
        Raylib.SetSoundVolume(sound, volume * EffectsLevel);
        Raylib.PlaySound(sound);
    }

    // ---------------- BIRDS ----------------

    // One of the bird's species calls, at its own voice pitch. Remembered for the crowd hush, even when too far to hear.
    public static void PlayCall(Bird bird, BirdCall kind = BirdCall.Song)
    {
        recentCalls.Add((bird.Position, Input.GetTime()));
        if (kind == BirdCall.Alarm) recentAlarms.Add((bird.Position, Input.GetTime()));
        SoundPool[] options = CallsFor(bird.Species, kind);
        if (options.Length == 0) return;
        float pitch = bird.VoicePitch * bird.Species.VoicePitch * Rng.Loose.Range(0.97f, 1.03f);
        PlayBird(options[Rng.Loose.Next(options.Length)], bird.Position, kind == BirdCall.Alarm ? AlarmVolume : CallVolume, pitch);
    }

    // A kind of call's file name for a species, without the number.
    private static string CallName(Species species, BirdCall kind)
    {
        string start = kind switch { BirdCall.Greeting => "greet", BirdCall.Alarm => "alarm", BirdCall.Delight => "delight", _ => "call" };
        return $"{start}_{species.Key.ToLowerInvariant()}";
    }

    // A species' own calls (call_<key>_N.wav) if it has any, otherwise those of the built-in species whose voice it borrows.
    private static SoundPool[] CallsFor(Species species, BirdCall kind)
    {
        string name = CallName(species, kind);
        if (!calls.TryGetValue(name, out SoundPool[]? own))
        {
            own = LoadNumbered(name, quiet: true);
            calls[name] = own;
        }
        if (own.Length > 0 || species.BuiltIn) return own;
        return Birds.Find(species.VoiceKey) is { BuiltIn: true } voice ? CallsFor(voice, kind) : own;
    }

    // True if some bird called within HushRadius of this spot in the last HushTime seconds.
    public static bool CalledNearby(Vector3 position) => HeardNearby(recentCalls, HushTime, position);

    // The same for alarm calls, over the last AlarmHushTime seconds.
    public static bool AlarmNearby(Vector3 position) => HeardNearby(recentAlarms, AlarmHushTime, position);

    // Forgets the calls older than this many seconds, then looks for one close by among the rest.
    private static bool HeardNearby(List<(Vector3 Position, double Time)> recent, float seconds, Vector3 position)
    {
        double now = Input.GetTime();
        recent.RemoveAll(call => now - call.Time > seconds);
        foreach ((Vector3 calledAt, _) in recent)
        {
            if (Vector3.Distance(calledAt, position) < HushRadius) return true;
        }
        return false;
    }

    // takeoff: true when leaving the ground, false when touching down
    public static void PlayFlap(Vector3 position, bool takeoff)
    {
        PlayBird(takeoff ? flapTakeoff : flapLand, position, FlapVolume, Rng.Loose.Range(0.9f, 1.1f));
    }

    public static void PlayPeck(Vector3 position)
    {
        if (pecks.Length == 0) return;
        PlayBird(pecks[Rng.Loose.Next(pecks.Length)], position, PeckVolume, Rng.Loose.Range(0.85f, 1.15f));
    }

    // At the pool: a tiny sip as the beak touches the water, and a splash while bathing.
    public static void PlaySip(Vector3 position)
    {
        if (sips.Length == 0) return;
        PlayBird(sips[Rng.Loose.Next(sips.Length)], position, SipVolume, Rng.Loose.Range(0.9f, 1.15f));
    }

    public static void PlaySplash(Vector3 position)
    {
        if (splashes.Length == 0) return;
        PlayBird(splashes[Rng.Loose.Next(splashes.Length)], position, SplashVolume, Rng.Loose.Range(0.85f, 1.15f));
    }

    // Thunder after a lightning strike. distance: 0 overhead to 1 far off (see Weather.CloseBelow for "close").
    // Follows the Birds volume, so it's gone in the store or with the box off.
    public static void PlayThunder(float distance)
    {
        bool close = distance < Weather.CloseBelow;
        SoundPool[] pools = close && thunderNear.Length > 0 ? thunderNear : thunderFar;
        if (pools.Length == 0) return;
        float volume = close ? ThunderNearVolume : ThunderFarVolume * float.Lerp(1f, 0.35f, MathEx.Smooth(0.4f, 1f, distance));
        float heard = volume * birdVolume * BirdLevel;
        if (heard < 0.01f) return;
        float pitch = Rng.Loose.Range(0.9f, 1.08f) * (close ? 1f : float.Lerp(1f, 0.85f, distance));    // farther rolls sound deeper
        pools[Rng.Loose.Next(pools.Length)].Play(heard, pitch);
    }

    // Any sound made in the garden (seed landing, see SeedSounds): heard like the birds, softer out in the fog.
    public static void PlayInGarden(SoundPool pool, Vector3 position, float volume, float pitch) => PlayBird(pool, position, volume, pitch);

    private static void PlayBird(SoundPool pool, Vector3 position, float volume, float pitch)
    {
        float heard = volume * HeardShare(position) * birdVolume * BirdLevel;
        if (heard < 0.01f) return;    // too far away to hear, so don't use up a voice
        pool.Play(heard, pitch);
    }

    // How loud something at this world position sounds: 1 inside the hologram,
    // then quieter the further out into the fog it is, and 0 well past the edge.
    private static float HeardShare(Vector3 worldPos)
    {
        ViewWindow view = GameEngine.Instance.View;
        float edge = ViewWindow.EdgeAmount(worldPos.X - view.Center.X, worldPos.Z - view.Center.Y, view.WorldHalfWidth);
        if (edge <= 1f) return 1f;

        float pastEdge = (edge - 1f) / FadeShare;
        return MathF.Max(0f, OffscreenStartVolume * (1f - pastEdge));
    }
}

// A Raylib Sound can only play once at a time; playing it again restarts it.
// A pool keeps a few "aliases" of the same sound (they share the loaded audio)
// and takes turns between them, so several birds can chirp at once.
public class SoundPool
{
    private const int DefaultVoices = 4;
    private const float FadeRate = 3f;         // how quickly sounds already playing go when the box is switched off (as Sounds.HumFadeRate)
    private const float SilentBelow = 0.02f;   // faded this far, they stop
    private static readonly List<SoundPool> all = new();
    private static float share = 1f;           // how much of their own volume the voices get: 1 while the box is on
    private readonly Sound source;
    private readonly Sound[] aliases;
    private readonly float[] volumes;          // what each voice was last played at
    private int next = 0;

    public SoundPool(string file, int voices = DefaultVoices) : this(Raylib.LoadSound(Assets.PathTo(file)), voices) { }

    // From a sound already loaded (or made in code, see SeedSounds). The pool owns it from here on.
    public SoundPool(Sound loaded, int voices = DefaultVoices)
    {
        source = loaded;
        aliases = new Sound[voices];
        volumes = new float[voices];
        all.Add(this);
        for (int i = 0; i < voices; i++) aliases[i] = Raylib.LoadSoundAlias(source);
    }

    public void Play(float volume, float pitch)
    {
        Sound voice = aliases[next];
        volumes[next] = volume;
        next = (next + 1) % aliases.Length;
        Raylib.SetSoundVolume(voice, volume * share);
        Raylib.SetSoundPitch(voice, pitch);
        Raylib.PlaySound(voice);
    }

    // Every garden sound still ringing (a call, a long roll of thunder) fades and stops with the power. Switched back on,
    // new sounds play at full volume at once.
    public static void FadeAll(bool powerOn, float dt)
    {
        if (powerOn)
        {
            share = 1f;
            return;
        }
        if (share <= 0f) return;    // already silent
        share -= share * MathF.Min(1f, FadeRate * dt);
        bool stop = share < SilentBelow;
        if (stop) share = 0f;
        foreach (SoundPool pool in all) pool.ApplyShare(stop);
    }

    private void ApplyShare(bool stop)
    {
        for (int i = 0; i < aliases.Length; i++)
        {
            if (stop) Raylib.StopSound(aliases[i]);
            else Raylib.SetSoundVolume(aliases[i], volumes[i] * share);
        }
    }

    public void Unload()
    {
        all.Remove(this);
        foreach (Sound alias in aliases) Raylib.UnloadSoundAlias(alias);
        Raylib.UnloadSound(source);
    }
}
