// A bird's nights, a partial class with Bird.cs: at bedtime it stays or flies off to roost, and it wakes at its own hour.
public partial class Bird
{
    // NIGHT (see WorldClock): at bedtime a bird either stays the night (Roosting) or flies off, and is back first
    // thing in the morning. Night Owls keep the other hours: their bedtime is the middle of the day (5.10; they used to
    // never sleep). Tunable: SimTuning.RoostChance, MaxRoosting.
    public bool Roosting { get; private set; }
    private bool nightDecided;                         // has made its choice for tonight
    private bool leftForNight;                         // flew off at bedtime (BirdSpawner brings these back first at dawn)
    private readonly float bedJitter = Rng.Range(-0.3f, 0.3f);    // hours: not every bird keeps quite the same hours
    private const float RoostHunger = 0.05f;           // times as fast it gets hungry while roosting

    // ---------------- NIGHT ----------------

    // At bedtime (its own hours: WorldClock.IsBedtime, moved by an Early Riser's shift and a little jitter),
    // a wandering bird either stays the night or flies off to roost out of view. Most fly off; a few stay
    // (Hearthbound ones more often, never a hungry one, and only up to MaxRoosting). At its waking hour a
    // roosting bird gets up and calls. A Night Owl does the same through the middle of the day (WorldClock.IsOwlBedtime).
    // A bird napping when bedtime comes either sleeps on where it is or wakes and flies off.
    private void UpdateNight()
    {
        bool owl = Nature.NightOwl;
        WorldClock clock = WorldClock.Instance;
        bool bedtime = owl ? clock.IsOwlBedtime(bedJitter) : clock.IsBedtime(Nature.HourShift + bedJitter);
        if (Roosting)
        {
            if (!bedtime) WakeUp();
            return;
        }
        if (!bedtime)
        {
            nightDecided = false;
            return;
        }
        if (nightDecided || State != BirdState.Wandering || (IsFlying && !Mover.IsPerched)) return;
        nightDecided = true;

        bool stays = !IsHungry()
            && Rng.Chance(SimTuning.Now.RoostChance * Nature.RoostChance)
            && RoostingCount() < SimTuning.Now.MaxRoosting;
        if (stays)
        {
            if (!Napping) Mover.StartRoost();    // a napper sleeps on where it is
            Napping = false;
            Roosting = true;
            EventLog.Add(owl ? $"{Name} has settled in to sleep the day away." : $"{Name} has settled in for the night.");
        }
        else
        {
            leftForNight = true;
            StartLeaving(owl ? $"{Name} flew off to sleep the day away." : $"{Name} flew off to roost for the night.");
        }
    }

    private void WakeUp()
    {
        Roosting = false;
        Mover.EndRoost();
        callTimer = Rng.Range(0.5f, 6f);    // a call soon after waking: the dawn chorus
    }

    private static int RoostingCount() => World.Instance.GetAllEntities<Bird>().Count(bird => bird.Roosting);
}
