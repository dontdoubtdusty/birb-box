// A bird's voice, a partial class with Bird.cs: when it calls, what makes it call more or less, and the flap as it takes off or lands.
public partial class Bird
{
    // VOICE
    public float VoicePitch { get; private set; }  // each bird sounds a little higher or lower than the rest
    private float callTimer;                        // seconds until it calls out on its own
    private const float HushRetryMin = 4f, HushRetryMax = 12f;     // wait after holding a call for a nearby one
    private bool? wasFlying;                        // null until the first update, so a bird spawned in the air doesn't flap
    private const float DawnChorusCalls = 0.3f;        // times the call delay during the dawn chorus (more calls)
    private const float DawnChorusIgnoreHush = 0.4f;   // and this much likelier to call over a neighbor
    private const float EveningCalls = 2.5f;           // times the call delay toward dusk (fewer calls)
    private const float NightOwlNightCalls = 1.5f;     // a Night Owl at night calls a little less than by day

    // Calls out now and then, and flaps when it leaves or touches the ground.
    // If another bird called close by a moment ago, it holds its call and tries again a little later
    // (a Town Crier sometimes calls anyway).
    private void UpdateVoice(float dt)
    {
        if (!Asleep) callTimer -= dt;    // a sleeping bird is quiet
        if (callTimer <= 0f)
        {
            float ignoreHush = Nature.IgnoreHush + (WorldClock.Instance.IsDawnChorus ? DawnChorusIgnoreHush : 0f);
            if (Sounds.CalledNearby(Position) && !Rng.Chance(ignoreHush)) callTimer = Rng.Range(HushRetryMin, HushRetryMax);
            else Call();
        }

        bool flying = IsFlying;
        if (wasFlying != null && flying != wasFlying) Sounds.PlayFlap(Position, takeoff: flying);
        wasFlying = flying;
    }

    // Also used when the player clicks the bird.
    public void Call()
    {
        Sounds.PlayCall(this);
        callTimer = NextCallDelay();
    }

    private float NextCallDelay() => Rng.Range(SimTuning.Now.CallDelayMin, SimTuning.Now.CallDelayMax) * Nature.CallDelay * CallsByTimeOfDay() * CallsByWeather();

    // Out in the rain most birds keep quiet, and quieter still in a storm; a Rain-proud one sings as usual.
    private float CallsByWeather() => Nature.RainProud ? 1f
        : float.Lerp(1f, RainCalls, Weather.Instance.Rain) * float.Lerp(1f, StormCalls, Weather.Instance.Storm);

    // The dawn chorus fills the garden with calls; toward dusk it goes quiet. A Night Owl keeps calling at night.
    private float CallsByTimeOfDay()
    {
        WorldClock clock = WorldClock.Instance;
        if (Nature.NightOwl && clock.Phase == DayPhase.Night) return NightOwlNightCalls;
        if (clock.IsDawnChorus) return DawnChorusCalls;
        if (clock.IsQuietEvening) return EveningCalls;
        return 1f;
    }
}
