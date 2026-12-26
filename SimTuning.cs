// The simulation numbers the tools panel (Tab) can change (the Storyteller's pace too). Saved in the settings file (see Settings.cs),
// so they survive a restart and a New world. Defaults keeps the values as written here, for the panel's
// "Default:" hints and right-click reset. Fields rather than properties, so ImGui sliders can take them by ref.
public class SimTuning
{
    public static SimTuning Now { get; set; } = new();
    public static readonly SimTuning Defaults = new();

    // BIRDS
    public float HungerRate = 6f;                  // seconds per 5% hunger lost (about 2 minutes from full to empty)
    public float ArrivalsPerFoodPerMinute = 0.4f;
    public int MaxBirds = 15;

    // NEEDS (see the NEEDS block in Bird.cs): thirst and tiredness, alongside hunger
    public float ThirstRate = 15f;                 // seconds per 5% thirst (about 5 minutes from quenched to parched)
    public float RestRate = 25f;                   // seconds awake per 5% rest (about 8 minutes from rested to worn out)

    // BIRD LIFETIMES
    public float LifespanMinMinutes = 60f, LifespanMaxMinutes = 180f;
    public float LoseInterestMinutes = 45f;        // on average, while food is about (sooner when there's none)
    public float RegularChance = 0.5f;             // share of arrivals that are a regular, when one of that kind is away
    public float PourCallChance = 0.5f;            // chance a big pour draws a bird in out of the mist (smaller good pours a share; see BirdSpawner GOOD POURS)

    // BIRD BEHAVIOR
    public float CallDelayMin = 30f, CallDelayMax = 90f;    // seconds between a bird's own calls
    public float PerchChance = 0.3f;               // chance a pause near a rock becomes a sit on top of it
    public float MealPerchChance = 0.5f;           // chance a bird flies up to a rock when it has finished a meal
    public float MealPerchReach = 12f;             // how far it goes for one
    public float SitChance = 0.2f;                 // chance a standing pause (not a peck) becomes a long sit (BirdMover.SitMin-SitMax)
    public float HomeRadius = 7f;                  // a wandering bird roams this far from home before turning back
    public float NoticeRange = 14f;                // hungry birds this close look up when your seed lands, then come for it (see Noticing)
    public float SquabbleChance = 0.35f;           // chance a bird reaching fresh seed with another bird already at it squabbles (times both birds' Boldness)

    // FEATHERS
    public float FeatherDropChance = 0.22f;        // chance to drop a feather after a full meal (about 1 in 4.5; regulars and named birds 1.5x)
    public float FeatherLifetime = 60f;            // seconds a feather lasts in view (out of view it waits, up to 10 minutes in all)

    // FOOD AND WORLD
    public bool NaturalDrops = true;
    public float DropsPerMinute = 3.5f;             // about 5 seed a minute (WildPileAmount each)
    public int MaxFood = 200;
    public float SpoilSpeed = 1f;                  // times as fast as the spoil times in Seeds.cs
    public float WearSpeed = 1f;                   // times as fast as the wear rates in GroundWear.cs
    public float RegrowSpeed = 1f;                 // times as fast as the regrowth in GroundWear.cs
    public float RegrowSpring = 1.5f;              // the season's share of the regrowth above (lush spring, slow autumn, almost none in winter)
    public float RegrowSummer = 1f;
    public float RegrowAutumn = 0.6f;
    public float RegrowWinter = 0.2f;

    // THE GROUND (see Terrain.cs)
    public float TerrainHeight = 1f;               // the highest the ground rises in the next New world (0 = flat); a world keeps the height it was rolled with

    // DAY AND NIGHT (see WorldClock.cs)
    public float DayMinutes = 15f;                 // one full day and night, in sim minutes (a RimWorld day, rounded down)
    public float NightBrightness = 1f;             // times the night light: lower is darker (the day isn't touched)
    public float RoostChance = 0.25f;              // chance a bird stays the night (perched on a rock or the ground) instead of flying off
    public int MaxRoosting = 5;                    // at most this many birds stay the night

    // WEATHER (see Weather.cs)
    public float RainOften = 1f;                   // times: how often rain comes (2 = dry spells half as long)
    public float StormOften = 1f;                  // times: how often a rain spell is a thunderstorm (0 = never)
    public float RainSpoil = 2.5f;                 // times as fast seed on the ground spoils in steady rain

    // THE POOL (see Pool.cs and the WATER section of BirdMover.cs)
    public float DrinkChance = 0.08f;              // chance a pause near the pool becomes a walk down to sip
    public float BathChance = 0.04f;               // chance it becomes a bath instead
    public int MaxBathers = 3;                     // at most this many birds bathe at once
    public float ThirstyBathShare = 0.25f;         // chance a thirsty bird's trip to the pool is a bath (a Dabbler's is 3x)

    // SPROUTS (see Sprout.cs)
    public float SproutChancePerSeed = 0.05f;      // chance each rotted seed comes up as a sprout (1 seed 5%, 10 seed 40%)
    public float SproutMinutes = 15f;              // how long a sprout lives, give or take a little
    public int MaxSprouts = 12;

    // THE STORYTELLER (see Storyteller.cs): the rhythm is quiet, light beat, quiet, Big beat, rest
    public float StoryPace = 1f;                   // times as often as below; 0 turns events off
    public float StoryQuietMinutes = 5f;           // sim minutes of quiet before each beat (give or take 30%)
    public float StoryRestMinutes = 10f;           // the longer rest after a Big beat (give or take 20%)
    public float BigCooldownMinutes = 20f;         // at least this long between two Big events (the hawk)
    public float GiftCooldownMinutes = 6f;         // and between two Gifts or Small ones

    // How much of the regrowth the given season allows (1 is the plain rate).
    public float RegrowFor(Season season) => season switch
    {
        Season.Spring => RegrowSpring,
        Season.Summer => RegrowSummer,
        Season.Autumn => RegrowAutumn,
        _ => RegrowWinter,
    };

    // Keeps every number usable, in case the file was edited by hand or a min slider passed its max.
    public void Clamp()
    {
        HungerRate = MathF.Max(0.1f, HungerRate);
        ArrivalsPerFoodPerMinute = MathF.Max(0f, ArrivalsPerFoodPerMinute);
        MaxBirds = Math.Clamp(MaxBirds, 1, 500);
        ThirstRate = MathF.Max(0.1f, ThirstRate);
        RestRate = MathF.Max(0.1f, RestRate);
        LifespanMinMinutes = MathF.Max(1f, LifespanMinMinutes);
        LifespanMaxMinutes = MathF.Max(LifespanMinMinutes, LifespanMaxMinutes);
        LoseInterestMinutes = MathF.Max(1f, LoseInterestMinutes);
        RegularChance = Math.Clamp(RegularChance, 0f, 1f);
        PourCallChance = Math.Clamp(PourCallChance, 0f, 1f);
        CallDelayMin = MathF.Max(1f, CallDelayMin);
        CallDelayMax = MathF.Max(CallDelayMin, CallDelayMax);
        PerchChance = Math.Clamp(PerchChance, 0f, 1f);
        MealPerchChance = Math.Clamp(MealPerchChance, 0f, 1f);
        MealPerchReach = MathF.Max(0f, MealPerchReach);
        SitChance = Math.Clamp(SitChance, 0f, 1f);
        HomeRadius = MathF.Max(1f, HomeRadius);
        NoticeRange = MathF.Max(0f, NoticeRange);
        SquabbleChance = Math.Clamp(SquabbleChance, 0f, 1f);
        FeatherDropChance = Math.Clamp(FeatherDropChance, 0f, 1f);
        FeatherLifetime = MathF.Max(1f, FeatherLifetime);
        DropsPerMinute = MathF.Max(0f, DropsPerMinute);
        MaxFood = Math.Clamp(MaxFood, 1, 2000);
        SpoilSpeed = MathF.Max(0.01f, SpoilSpeed);
        TerrainHeight = Math.Clamp(TerrainHeight, 0f, 3f);
        WearSpeed = MathF.Max(0f, WearSpeed);
        RegrowSpeed = MathF.Max(0f, RegrowSpeed);
        RegrowSpring = Math.Clamp(RegrowSpring, 0f, 5f);
        RegrowSummer = Math.Clamp(RegrowSummer, 0f, 5f);
        RegrowAutumn = Math.Clamp(RegrowAutumn, 0f, 5f);
        RegrowWinter = Math.Clamp(RegrowWinter, 0f, 5f);
        DayMinutes = MathF.Max(1f, DayMinutes);
        NightBrightness = Math.Clamp(NightBrightness, 0.2f, 3f);
        RoostChance = Math.Clamp(RoostChance, 0f, 1f);
        MaxRoosting = Math.Clamp(MaxRoosting, 0, 100);
        RainOften = Math.Clamp(RainOften, 0.05f, 20f);
        StormOften = Math.Clamp(StormOften, 0f, 8f);
        RainSpoil = Math.Clamp(RainSpoil, 1f, 10f);
        DrinkChance = Math.Clamp(DrinkChance, 0f, 1f);
        BathChance = Math.Clamp(BathChance, 0f, 1f);
        MaxBathers = Math.Clamp(MaxBathers, 0, 50);
        ThirstyBathShare = Math.Clamp(ThirstyBathShare, 0f, 1f);
        SproutChancePerSeed = Math.Clamp(SproutChancePerSeed, 0f, 1f);
        SproutMinutes = MathF.Max(1f, SproutMinutes);
        MaxSprouts = Math.Clamp(MaxSprouts, 0, 200);
        StoryPace = Math.Clamp(StoryPace, 0f, 10f);
        StoryQuietMinutes = MathF.Max(0.1f, StoryQuietMinutes);
        StoryRestMinutes = MathF.Max(0.1f, StoryRestMinutes);
        BigCooldownMinutes = MathF.Max(0f, BigCooldownMinutes);
        GiftCooldownMinutes = MathF.Max(0f, GiftCooldownMinutes);
    }
}
