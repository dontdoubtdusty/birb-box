using System.Numerics;

// The bird world's weather (Step 10b): rain, thunderstorms and rainbows. It moves with sim time, like the clock, and is saved.
// Dry spells and rain spells take turns: a dry spell lasts about a day (shorter in spring, longer in summer),
// a rain spell a few hours, as drizzle or steady rain. Clouds gather before the rain starts and clear after it stops,
// so the light dims first and comes back last. Rain soaks the ground (GroundWet), which fills puddles on bare dirt
// (Puddles.cs) and dries out slowly afterward, faster under the sun.
// Thunderstorms (5.29) are a heavier kind of rain spell, mostly in summer: a downpour that builds into a storm (Storm)
// over about an hour, with lightning strikes near and far (Flash, the strike's distance and direction), then eases back
// into rain before it clears. The strikes run on real seconds, so a faster clock never turns the glow into flashing.
// Rainbows (5.30): when a rain spell ends, its rain moves off downwind and keeps falling over there for a while
// (RainAway, RainFront). With the sun out, lower than 42 degrees and that rain on the side opposite it, Rainbow rises.
// Only the hologram's bird world has weather: the cabin and the store's floor stay dry (the store's light dims with the clouds).
// State only: the renderer, the floor shader, the birds and the HUD read it.
public class Weather
{
    public static Weather Instance { get; private set; } = null!;

    // SPELLS (world hours; a world hour is SimTuning.DayMinutes / 24 of sim time)
    private const float RainMinHours = 2f, RainMaxHours = 6f;
    // The three rain levels: how hard each falls (Rain eases up to this) and how often a new rain spell rolls it
    public const float DrizzleStrength = 0.35f;        // Light: Mizzling
    public const float ShowersStrength = 0.65f;        // Showers
    public const float DownpourStrength = 1f;          // Downpour
    private const float DrizzleShare = 0.40f, ShowersShare = 0.35f;    // the rest are downpours
    private const float DrizzleLongerBy = 1.3f;        // light rain lingers a little longer
    private const float FirstDryMin = 3f, FirstDryMax = 10f;    // a new world's first dry spell, so rain comes on the first day
    // Average dry hours between rains by season (spring showers, dry summers); each spell is 0.5 to 1.5 times this,
    // then divided by SimTuning.RainOften
    private static readonly Dictionary<Season, float> DryHours = new()
    {
        [Season.Spring] = 20f,
        [Season.Summer] = 36f,
        [Season.Autumn] = 24f,
        [Season.Winter] = 30f,
    };

    // THUNDERSTORMS: the share of rain spells that are storms, by season (none in winter), times SimTuning.StormOften
    private static readonly Dictionary<Season, float> StormShare = new()
    {
        [Season.Spring] = 0.125f,
        [Season.Summer] = 0.25f,
        [Season.Autumn] = 0.125f,
        [Season.Winter] = 0f,
    };
    private const float StormMinHours = 3f, StormMaxHours = 6f;    // a storm spell, start to end (plain rain on both sides of the storm)
    private const float StormRate = 1f;                // the storm builds or eases (per world hour): about an hour each way
    private const float StormTail = 1.2f;              // world hours before the spell ends that it eases back into plain rain
    private const float StormDimsSun = 0.35f;          // a full storm takes this much more of the sun's light away (darker clouds)
    private const float StormDimsSky = 0.25f;          // ...and this much of the light from all around
    private static readonly Vector3 StormHaze = new Vector3(0.10f, 0.11f, 0.14f);    // the fog's haze in a storm, by day
    private const float StormHazeShare = 0.5f;

    // LIGHTNING (real seconds, not sim time; see UpdateLightning)
    private const float StrikesFrom = 0.15f;           // no strikes until the storm is this far built
    private const float StrikeGapCalm = 26f;           // average seconds between strikes as the storm starts...
    private const float StrikeGapPeak = 7f;            // ...and at its height
    private const float CloseShare = 0.35f;            // at its height, this share of strikes are close; fewer while it builds
    public const float CloseBelow = 0.3f;              // a strike nearer than this (0 overhead, 1 far off) is a close one
    private const float BoltShare = 0.5f;              // share of far strikes whose bolt shows over the treeline
    private const float GlowRise = 0.22f;              // seconds the glow takes to swell...
    private const float GlowFall = 1.1f;               // ...and to fade
    private const float SecondSwellAt = 0.3f;          // a smaller second swell this long after the first, overlapping it
    private const float SecondSwell = 0.55f;           // ...this strong (lightning often flickers twice; no dark gap between)
    private const float FarGlow = 0.6f;                // a strike at the far edge glows this much less than one overhead

    // RAINBOWS
    private const float RainAwayRate = 0.6f;           // the rain that moved off thins out over about an hour and a half (per world hour)
    private const float BowSunMax = 42f;               // degrees: a higher sun puts the whole bow below the horizon
    private const float BowSunFade = 10f;              // ...and it fades out over this many degrees below that

    // EASING (per world hour)
    private const float CloudRate = 1.2f;              // clouds gather or clear: a little under an hour from none to full
    private const float RainRate = 2f;                 // rain builds up or eases off: about half an hour
    private const float RainNeedsCloud = 0.6f;         // rain only falls once the clouds are this thick
    private const float WetRate = 0.9f;                // steady rain soaks the ground in a little over an hour
    private const float DryRateSun = 0.3f;             // the ground dries in about 3 hours by day...
    private const float DryRateNight = 0.1f;           // ...and much slower at night

    // THE LIGHT UNDER CLOUD (see Overcast and Haze)
    private const float CloudDimsSun = 0.6f;           // full cloud takes this share of the sun's (or moon's) light away
    private const float CloudGraysSky = 0.55f;         // and turns the light from all around this far toward plain gray
    private const float CloudBrightensSky = 1.05f;     // a touch brighter all round, since the sky itself glows gray
    private static readonly Vector3 RainHaze = new Vector3(0.16f, 0.18f, 0.20f);    // the fog's haze in rain, by day
    private const float RainHazeShare = 0.5f;

    // BROKEN CLOUDS (5.05): the drifting clouds whose shadows cross the garden and whose shapes fill the Hologram View's sky.
    // Each dry spell picks how cloudy its fair weather is; before rain the cover fills in to a solid deck.
    private const float ClearDayShare = 0.35f;         // share of dry spells with a clear sky (no clouds at all)
    private const float FairCoverMin = 0.25f, FairCoverMax = 0.6f;    // how cloudy the other dry spells are (0 none, 1 solid)
    private const float CoverRate = 1.0f;              // cover fills in or breaks up: about an hour from none to full
    private const float WindSpeed = 0.12f;             // how fast the clouds drift (world units per sim second)
    private const float WindTurn = 0.6f;               // how far (radians) the wind may swing at the start of each spell

    // STATE (saved)
    public bool Raining { get; private set; }           // in a rain spell (the rain itself may still be building up)
    public float Strength { get; private set; } = 1f;   // this spell's rain: DrizzleStrength, ShowersStrength or DownpourStrength
    public float HoursLeft { get; private set; }        // world hours left of this rain or dry spell
    public float Cloud { get; private set; }            // 0 clear sky, 1 full cloud
    public float Rain { get; private set; }             // how hard it's raining right now: 0 none, 1 steady rain
    public float GroundWet { get; private set; }        // 0 dry ground, 1 soaked
    public Puddles Puddles { get; } = new();
    public bool Held;                                   // dev (tools panel): the weather stays as it is
    public float RainClock { get; private set; }        // sim seconds of falling rain, for drawing the drops (not saved)
    public float FairCover { get; private set; }        // this dry spell's cloudiness when fair (0 clear to FairCoverMax)
    public float Cover { get; private set; }            // how much of the sky the drifting clouds cover right now (0 to 1)
    public Vector2 CloudDrift { get; private set; }     // how far the clouds have drifted (world units; not saved)
    private float windAngle;                            // which way the wind blows (not saved; rolled in Reset)

    // Which way the wind blows, as a unit direction in world X and Z (the rain slants this way).
    public Vector2 Wind => new Vector2(MathF.Cos(windAngle), MathF.Sin(windAngle));

    public bool Stormy { get; private set; }            // this rain spell is a thunderstorm (saved)
    public float Storm { get; private set; }            // how far the storm has built right now: 0 plain rain, 1 full storm (saved)
    public int Strikes { get; private set; }            // lightning strikes so far; a change means a new one (not saved)
    public float StrikeDistance { get; private set; } = 1f;    // the last strike: 0 overhead, 1 far off
    public Vector2 StrikeDirection { get; private set; } = Vector2.UnitX;    // which way it was, world X and Z (unit length)
    public bool StrikeBolt { get; private set; }        // whether its bolt shows over the treeline (far strikes only)
    public float StrikeSeed { get; private set; }       // shapes its bolt
    private float sinceStrike = 99f;                    // real seconds since the last strike
    private float strikeTimer = 5f;                     // real seconds until the next one

    public float RainAway { get; private set; }         // rain still falling off past the garden after a spell ends (0 to 1; saved)
    public Vector2 RainFront { get; private set; } = Vector2.UnitX;    // which way it moved off, world X and Z (saved)
    public float Rainbow { get; private set; }          // how strongly a rainbow shows right now, 0 to 1 (worked out each update)

    public Weather()
    {
        Instance = this;
        Reset();
    }

    // A new world (or a save from before weather): fair, dry, with rain due some hours into the first day.
    public void Reset()
    {
        Raining = false;
        Strength = 1f;
        HoursLeft = Rng.Range(FirstDryMin, FirstDryMax);
        Cloud = 0f;
        Rain = 0f;
        GroundWet = 0f;
        FairCover = RollFairCover();
        Cover = FairCover;
        Stormy = false;
        Storm = 0f;
        RainAway = 0f;
        Rainbow = 0f;
        Puddles.Clear();
        windAngle = Rng.Range(0f, MathF.Tau);    // here, not when the weather is made, so the world's seed decides it
        CloudDrift = Vector2.Zero;
    }

    // ---------------- TIME PASSING ----------------

    // Moves the weather on by sim time: the spell runs down, the clouds and rain ease toward it, the ground wets or dries,
    // and the puddles follow the ground.
    public void Update(float simDt, WorldClock clock, World world, GroundWear wear)
    {
        float hours = simDt * 24f / (SimTuning.Now.DayMinutes * 60f);

        if (!Held)
        {
            HoursLeft -= hours;
            if (HoursLeft <= 0f)
            {
                if (Raining) StartDrySpell(clock.Season);
                else if (Rng.Chance(MathF.Min(1f, StormShare[clock.Season] * SimTuning.Now.StormOften))) StartStormSpell();
                else StartRainSpell(RollStrength());
            }
        }

        float cloudTarget = Raining ? float.Lerp(0.7f, 1f, Strength) : 0f;
        Cloud = MathEx.Approach(Cloud, cloudTarget, CloudRate * hours);
        float rainTarget = Raining && Cloud >= RainNeedsCloud ? Strength : 0f;
        Rain = MathEx.Approach(Rain, rainTarget, RainRate * hours);

        // A storm builds once its rain is falling hard, and eases back into plain rain before the spell ends
        float stormTarget = Stormy && Rain >= Strength * 0.8f && HoursLeft > StormTail ? 1f : 0f;
        Storm = MathEx.Approach(Storm, stormTarget, StormRate * (Raining ? 1f : 4f) * hours);    // cut short (dev Clear up): gone in minutes

        // The rain that moved off thins out, and is gone at once if rain comes back here
        RainAway = Raining ? 0f : MathEx.Approach(RainAway, 0f, RainAwayRate * hours);
        Rainbow = RainbowNow(clock);

        if (Rain > 0.01f) GroundWet = MathF.Min(1f, GroundWet + Rain * WetRate * hours);
        else GroundWet = MathF.Max(0f, GroundWet - (clock.SunElevation > 0f ? DryRateSun : DryRateNight) * hours);

        // The drifting clouds: they fill in to a solid deck as the rain spell's clouds gather, and break up after
        float coverTarget = MathF.Max(FairCover, Raining ? 1f : 0f);
        Cover = MathF.Max(MathEx.Approach(Cover, coverTarget, CoverRate * hours), Cloud);
        CloudDrift += new Vector2(MathF.Cos(windAngle), MathF.Sin(windAngle)) * WindSpeed * simDt;

        if (Rain > 0f) RainClock += simDt;
        Puddles.Update(simDt, this, world, wear);
    }

    private void StartRainSpell(float strength)
    {
        Raining = true;
        Stormy = false;
        Strength = strength;
        HoursLeft = Rng.Range(RainMinHours, RainMaxHours) * (strength <= DrizzleStrength ? DrizzleLongerBy : 1f);
        windAngle += Rng.Range(-WindTurn, WindTurn);
    }

    // Picks how hard a new rain spell falls: light, showers or downpour.
    private static float RollStrength()
    {
        float roll = Rng.Range(0f, 1f);
        if (roll < DrizzleShare) return DrizzleStrength;
        return roll < DrizzleShare + ShowersShare ? ShowersStrength : DownpourStrength;
    }

    // A thunderstorm: a downpour that builds into a storm once it's falling, longer than most rain spells.
    private void StartStormSpell()
    {
        StartRainSpell(DownpourStrength);
        Stormy = true;
        HoursLeft = Rng.Range(StormMinHours, StormMaxHours);
    }

    // The rain moves off downwind (where a rainbow can show), then the dry spell rolls its own fair weather and wind.
    private void StartDrySpell(Season season)
    {
        if (Raining)
        {
            RainAway = MathF.Max(RainAway, MathF.Max(Rain, Strength * 0.7f));
            RainFront = new Vector2(MathF.Cos(windAngle), MathF.Sin(windAngle));
        }
        Raining = false;
        Stormy = false;
        HoursLeft = DryHours[season] * Rng.Range(0.5f, 1.5f) / MathF.Max(0.05f, SimTuning.Now.RainOften);
        FairCover = RollFairCover();
        windAngle += Rng.Range(-WindTurn, WindTurn);
    }

    // How cloudy a dry spell's fair weather is: some are clear, the rest have scattered clouds.
    private static float RollFairCover() => Rng.Chance(ClearDayShare) ? 0f : Rng.Range(FairCoverMin, FairCoverMax);

    // Dev (tools panel): this spell's fair-weather cloudiness, eased into like any change.
    public void SetFairCover(float cover) => FairCover = Math.Clamp(cover, 0f, 1f);

    // Dev (tools panel): rain now (drizzle or steady), or clear up now. The clouds still gather or part at their usual pace.
    public void StartRain(float strength) => StartRainSpell(strength);
    public void ClearUp(Season season) => StartDrySpell(season);
    public void Soak() => GroundWet = 1f;    // puddles still need rain falling to form

    // Dev (tools panel): a thunderstorm now. It still builds from rain at its usual pace.
    public void StartStorm() => StartStormSpell();

    // Dev (tools panel): a lightning strike now, close or far, even with no storm.
    public void StrikeNow(bool close) => Strike(close);

    // Dev (tools panel): the rain has just moved off on the side opposite the sun and the sky is clear here,
    // so a rainbow shows if the sun is up and lower than 42 degrees (set the hour if it isn't).
    public void RainMovesOff(WorldClock clock)
    {
        Raining = false;
        Stormy = false;
        Storm = 0f;
        Rain = 0f;
        Cloud = 0f;
        Cover = MathF.Min(Cover, 0.3f);
        RainAway = 1f;
        Vector2 sun = MathEx.Flat(clock.SunDirection);
        RainFront = sun.LengthSquared() > 0.0001f ? -Vector2.Normalize(sun) : Vector2.UnitX;
    }

    // ---------------- LIGHTNING ----------------

    // Moves the lightning on by real seconds (called each frame unless paused): in a storm, strikes come every so often,
    // more often and more of them close as it builds. Real time, so the glow keeps its soft pace at any clock speed.
    public void UpdateLightning(float dt)
    {
        sinceStrike += dt;
        if (Storm < StrikesFrom) return;
        strikeTimer -= dt;
        if (strikeTimer > 0f) return;
        Strike(Rng.Chance(CloseShare * Storm * Storm));
        strikeTimer = float.Lerp(StrikeGapCalm, StrikeGapPeak, Storm) * Rng.Range(0.6f, 1.4f);
    }

    // A strike somewhere around the garden: close ones light the whole sky, far ones only their side of it,
    // and some far ones show a faint bolt over the treeline.
    private void Strike(bool close)
    {
        StrikeDistance = close ? Rng.Range(0.05f, CloseBelow) : Rng.Range(0.4f, 1f);
        float angle = Rng.Range(0f, MathF.Tau);
        StrikeDirection = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        StrikeBolt = !close && Rng.Chance(BoltShare);
        StrikeSeed = Rng.Range(0f, 100f);
        sinceStrike = 0f;
        Strikes++;
    }

    // The lightning's glow right now, 0 to 1: a soft swell and fade after each strike (never a hard flash),
    // with a smaller second swell overlapping it; weaker the farther off it struck.
    public float Flash
    {
        get
        {
            if (Strikes == 0) return 0f;
            float first = Swell(sinceStrike);
            float second = Swell(sinceStrike - SecondSwellAt) * SecondSwell;
            return MathF.Max(first, second) * (1f - FarGlow * StrikeDistance);
        }
    }

    // One swell of the glow, t seconds after it began: eases up over GlowRise, then down over GlowFall.
    private static float Swell(float t)
    {
        if (t <= 0f || t >= GlowRise + GlowFall) return 0f;
        if (t < GlowRise) return MathEx.Smooth(t / GlowRise);
        return 1f - MathEx.Smooth((t - GlowRise) / GlowFall);
    }

    // ---------------- RAINBOWS ----------------

    // How strongly a rainbow shows: rain still falling where it moved off, the sun out here and up but lower than
    // 42 degrees, and that rain on the side of the sky opposite the sun (where the bow stands).
    private float RainbowNow(WorldClock clock)
    {
        if (RainAway <= 0.01f) return 0f;
        float elevation = clock.SunElevation;
        float sunUp = MathEx.Smooth(0f, 4f, elevation) * (1f - MathEx.Smooth(BowSunMax - BowSunFade, BowSunMax, elevation));
        float sunshine = MathEx.Smooth(0.7f, 0.2f, Cloud);
        Vector2 sun = MathEx.Flat(clock.SunDirection);
        if (sun.LengthSquared() < 0.0001f) return 0f;
        float opposite = MathEx.Smooth(0.1f, 0.6f, Vector2.Dot(-Vector2.Normalize(sun), RainFront));
        return Math.Clamp(RainAway * 1.3f, 0f, 1f) * sunUp * sunshine * opposite;
    }

    // ---------------- WHAT IT DOES ----------------

    // Rain falling hard enough to matter (birds hunch, baths wait, seed spoils faster).
    public bool IsRaining => Rain > 0.15f;

    // How many times as fast seed on the ground spoils right now (SimTuning.RainSpoil in steady rain).
    public float SpoilFactor => 1f + (SimTuning.Now.RainSpoil - 1f) * Rain;

    // This spell's rain level: 1 light, 2 showers, 3 downpour (0 in a dry spell). It stays put as the rain builds or eases.
    public int Level => !Raining ? 0 : Strength <= DrizzleStrength + 0.1f ? 1 : Strength <= ShowersStrength + 0.1f ? 2 : 3;

    // The word for the HUD, in the house style: Fair skies, Gathering, Mizzling, Showers, Downpour, Thunderstorm, Mending.
    // ("Thunderstorm" is a placeholder until the flair pass.)
    public string Word
    {
        get
        {
            if (Storm > 0.25f) return "Thunderstorm";
            if (Rain > 0.05f) return Raining ? (Level == 1 ? "Mizzling" : Level == 2 ? "Showers" : "Downpour") : "Mending";
            if (Raining) return "Gathering";
            return Cloud > 0.1f ? "Mending" : "Fair skies";
        }
    }

    // The time of day's light under this much cloud: the sun (or moon) dimmed, the light from all around grayer.
    public DayLight Overcast(DayLight light)
    {
        if (Cloud <= 0f) return light;
        Vector3 ambient = light.Ambient;
        float lum = Vector3.Dot(ambient, new Vector3(0.299f, 0.587f, 0.114f));
        Vector3 gray = new Vector3(lum) * CloudBrightensSky;
        light.Ambient = Vector3.Lerp(ambient, gray, CloudGraysSky * Cloud);
        light.Direct *= 1f - CloudDimsSun * Cloud;
        light.Direct *= 1f - StormDimsSun * Storm;                    // a storm's clouds are darker still
        light.Ambient *= 1f - StormDimsSky * Storm;
        light.Golden *= 1f - Cloud;                                    // no golden hour under cloud
        light.Shade = Vector3.Lerp(light.Shade, Vector3.One, Cloud);  // flat, even light: no warm and cool sides
        return light;
    }

    // The fog's haze under cloud: toward a soft rain gray (darker in a storm), less so at night (when it's already deep blue).
    public Vector3 Haze(Vector3 haze, DayLight light)
    {
        Vector3 gray = RainHaze * (1f - 0.75f * light.Darkness);
        haze = Vector3.Lerp(haze, gray, RainHazeShare * Cloud);
        Vector3 storm = StormHaze * (1f - 0.75f * light.Darkness);
        return Vector3.Lerp(haze, storm, StormHazeShare * Storm);
    }

    // ---------------- SAVING (see SaveGame.cs) ----------------

    public WeatherSave ToSave() => new()
    {
        Raining = Raining,
        Strength = Strength,
        HoursLeft = HoursLeft,
        Cloud = Cloud,
        Rain = Rain,
        GroundWet = GroundWet,
        FairCover = FairCover,
        Cover = Cover,
        Stormy = Stormy,
        Storm = Storm,
        RainAway = RainAway,
        RainFrontX = RainFront.X,
        RainFrontZ = RainFront.Y,
        Puddles = Puddles.ToSave(),
    };

    // A save from before weather (null) starts fair, like a new world.
    public void Restore(WeatherSave? save)
    {
        Reset();
        if (save == null) return;
        Raining = save.Raining;
        Strength = Math.Clamp(save.Strength, 0.1f, 1f);
        HoursLeft = MathF.Max(0f, save.HoursLeft);
        Cloud = Math.Clamp(save.Cloud, 0f, 1f);
        Rain = Math.Clamp(save.Rain, 0f, 1f);
        GroundWet = Math.Clamp(save.GroundWet, 0f, 1f);
        if (save.FairCover is float fair) FairCover = Math.Clamp(fair, 0f, 1f);    // a save from before 5.05 keeps the cover Reset rolled
        Cover = Math.Clamp(save.Cover ?? FairCover, 0f, 1f);
        Stormy = save.Stormy ?? false;                                 // saves from before 5.29 have no storm or rain moving off
        Storm = Stormy ? Math.Clamp(save.Storm ?? 0f, 0f, 1f) : 0f;
        RainAway = Math.Clamp(save.RainAway ?? 0f, 0f, 1f);
        Vector2 front = new Vector2(save.RainFrontX ?? 1f, save.RainFrontZ ?? 0f);
        RainFront = front.LengthSquared() > 0.0001f ? Vector2.Normalize(front) : Vector2.UnitX;
        Puddles.Restore(save.Puddles);
    }
}
