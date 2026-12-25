// The things a bird does once, for a reason, a partial class with Bird.cs (5.83.0). Each holds it where it is for a moment
// in a pose of its own (BirbAnimator draws it from PosePhase) and may come with a call:
// - Greet: a regular is back. Once it has come in, a wing stretch, a tail flick and two notes; a heart over an old friend.
// - Fright: the hawk's shadow or close thunder. Thin, tall and dead still with one sharp call for as long as it is frozen,
//   then Relief: a big shake, and its feathers puff up and settle. One that bolts flies off instead of shaking.
// - Delight: the first bite of your seed when it is its favorite. Two happy hops and a tail wag under the heart, and a chirp.
public partial class Bird
{
    private const float GreetTime = 1.9f;          // seconds each one lasts
    private const float ReliefTime = 1.7f;
    private const float DelightTime = 1.3f;
    private const int OldFriendVisits = 8;         // from this visit on, a regular's greeting has a heart (about 1 greeting in 7)

    private BirdPose? act;                         // the one it is in the middle of (not Fright, which lasts as long as frozenTimer)
    private float actAge;
    private bool bolts;                            // it flies off when its fright ends
    private bool greetsOnLanding;                  // a regular on its way in (not saved: one loaded in mid-air doesn't greet)

    // What the animator times the pose by: how far through its act it is (0 to 1), or its hop and peck rhythm.
    public float PosePhase => act is BirdPose pose ? Math.Clamp(actAge / ActLength(pose), 0f, 1f) : HopPhase;

    private static float ActLength(BirdPose pose) => pose switch
    {
        BirdPose.Greet => GreetTime,
        BirdPose.Relief => ReliefTime,
        _ => DelightTime,
    };

    private void StartAct(BirdPose pose)
    {
        act = pose;
        actAge = 0f;
    }

    // Keeps it in its act. False when it isn't in one, or something bigger came up (it leaves, falls asleep or takes off).
    private bool UpdateAct(float dt)
    {
        if (act is not BirdPose pose) return false;
        actAge += dt;
        if (actAge >= ActLength(pose) || Asleep || Mover.Flitting || State is BirdState.Arriving or BirdState.Leaving)
        {
            act = null;
            return false;
        }
        Pose = pose;
        return true;
    }

    // A regular has just come in: it says hello. Old friends show a heart.
    private void Greet()
    {
        greetsOnLanding = false;
        StartAct(BirdPose.Greet);
        Sounds.PlayCall(this, BirdCall.Greeting);
        if (Visits >= OldFriendVisits) ShowMark(BirdMark.Heart);
    }

    // Its favorite seed, from you. The heart is shown by UpdateEating.
    private void ShowDelight()
    {
        if (FlockMember) return;
        StartAct(BirdPose.Delight);
        Sounds.PlayCall(this, BirdCall.Delight);
    }

    // Keeps dead still for this long (the Hawk's Shadow, close thunder). Needs and age still run. It gives one sharp call
    // as it freezes, unless a bird close by just did, so a fright never turns into a din.
    public void Freeze(float seconds)
    {
        if (!Frozen && !Sounds.AlarmNearby(Position)) CryOut();
        act = null;
        frozenTimer = MathF.Max(frozenTimer, seconds);
    }

    // Frozen with fright for a beat, then it flies off.
    public void Bolt(float seconds)
    {
        Freeze(seconds);
        bolts = true;
    }

    // One sharp alarm call.
    public void CryOut() => Sounds.PlayCall(this, BirdCall.Alarm);

    // Frozen with fright: thin, tall and still where it is. Once that is over it shakes itself out, then carries on with
    // what it was doing, or flies off if it bolts. False when it isn't frozen (or is in the air: it freezes once it is down).
    private bool UpdateFright(float dt)
    {
        if (frozenTimer <= 0f || Mover.Flitting || State is BirdState.Arriving or BirdState.Leaving) return false;
        frozenTimer -= dt;
        Pose = BirdPose.Fright;
        if (frozenTimer <= 0f)
        {
            if (bolts) StartLeaving(null);
            else StartAct(BirdPose.Relief);
        }
        return true;
    }
}
