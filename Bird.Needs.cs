using System.Numerics;

// What a bird needs and how it sees to it, a partial class with Bird.cs: hunger, thirst and rest running down, naps, finding
// seed and eating it. Going to the water is BirdMover.Water.cs.
public partial class Bird
{
    // NEEDS: thirst and rest, alongside hunger (5.10). Each is 1 when met and runs down. Below its line the bird goes to
    // see to it (water, or a nap); with more than one, the need furthest below its line goes first (SeeToNeeds).
    // At zero for NeedLimit seconds it leaves, like hunger. How fast they run down: SimTuning.ThirstRate, RestRate.
    public float Thirst { get; private set; } = 1f;     // 1 = quenched, 0 = parched
    public float Rest { get; private set; } = 1f;       // 1 = rested, 0 = worn out
    public bool Napping { get; private set; }           // a short sleep while the others are up (see StartNap)
    public bool Asleep => Roosting || Napping;
    private const float ThirstyAt = 0.35f;              // goes for water below this
    private const float TiredAt = 0.3f;                 // takes a nap below this
    private const float RestedAt = 0.95f;               // a nap ends here
    private const float NapRest = 1f / 60f;             // rest gained per second napping (empty to full in a minute)
    private const float RoostRest = 1f / 90f;           // and per second roosting
    private const float UrgentNeed = 0.1f;              // hunger or thirst this low wakes a napper, and hunger this low ends a trip to the water
    private const float NeedLimit = 40f;                // seconds at zero thirst or rest before leaving
    private float thirstTimer = 0f;
    private float tiredTimer = 0f;

    // TIMERS
    private float eatTimer = 0f;
    private const float BiteInterval = 1.5f;
    private float needTimer;                        // a bird sees to its needs (food, water, a nap) only when this runs out
    private const float NeedInterval = 0.5f;

    // ---------------- NEEDS ----------------

    // Hunger and thirst run down (slowly while asleep). Rest runs down while awake and comes back while asleep.
    // Each one's timer counts the seconds it has sat at zero (see Update: the bird leaves at the limit).
    private void TickDownNeeds(float dt)
    {
        // The slider values are "seconds per 5%".
        float sleepy = Asleep ? RoostHunger : 1f;
        Hunger = MathF.Max(0f, Hunger - 0.05f / SimTuning.Now.HungerRate * Nature.HungerSpeed * sleepy * dt);
        Thirst = MathF.Max(0f, Thirst - 0.05f / SimTuning.Now.ThirstRate * Nature.ThirstSpeed * sleepy * dt);
        if (Napping) Rest = MathF.Min(1f, Rest + NapRest * dt);
        else if (Roosting) Rest = MathF.Min(1f, Rest + RoostRest * dt);
        else Rest = MathF.Max(0f, Rest - 0.05f / SimTuning.Now.RestRate * Nature.RestSpeed * dt);

        starveTimer = Hunger <= 0f ? starveTimer + dt : 0f;
        thirstTimer = Thirst <= 0f ? thirstTimer + dt : 0f;
        tiredTimer = Rest <= 0f ? tiredTimer + dt : 0f;
    }

    public bool IsHungry() => Hunger < Nature.HungryAt;
    public bool IsThirsty() => Thirst < ThirstyAt;
    public bool IsTired() => Rest < TiredAt;

    // A sip or a bath (see BirdMover's WATER section).
    public void Drink(float amount) => Thirst = MathF.Min(1f, Thirst + amount);

    // Hunger or thirst so low it can't wait (a trip to the water gives way to food at this point, and a napper wakes).
    public bool IsStarving() => Hunger < UrgentNeed;

    // Sees to whichever need is furthest below its line: food, water or a nap. If that one can't be met right now
    // (no seed it eats in reach, no water it can reach), it tries the next.
    private void SeeToNeeds()
    {
        List<(float urgency, Func<bool> act)> needs = new();
        if (IsHungry()) needs.Add((Hunger / Nature.HungryAt, TryFindFood));
        if (IsThirsty()) needs.Add((Thirst / ThirstyAt, Mover.StartThirstVisit));
        if (IsTired()) needs.Add((Rest / TiredAt, StartNap));
        foreach ((float _, Func<bool> act) in needs.OrderBy(need => need.urgency))
        {
            if (act()) return;
        }
    }

    // A nap: it settles down where it is, or on a rock close by (the same spots as a night's roost), in the Roost pose.
    private bool StartNap()
    {
        Napping = true;
        Mover.StartRoost();
        return true;
    }

    // It wakes once rested, or when hunger or thirst gets too pressing to sleep through.
    private void UpdateNap()
    {
        if (Rest < RestedAt && Hunger >= UrgentNeed && Thirst >= UrgentNeed) return;
        Napping = false;
        Mover.EndRoost();
    }

    // Birds drawn in by seed arrive ready to eat it.
    public void ArriveHungry()
    {
        Hunger = MathF.Max(0.05f, Nature.HungryAt - Rng.Range(0.05f, 0.15f));
    }

    // Not hungry at all (planned scenes).
    public void EatUp() => Hunger = 1f;

    // A bird only eats seed it has a taste for (see the seed table in Seeds.cs).
    public bool CanEat(Food food) => food.FavoriteFor(Species) != null;

    // True when it found some and set off for it: in reach it walks, farther off it flies.
    private bool TryFindFood()
    {
        Food? nearest = Mover.FindNearestFood(10f * Nature.FoodRange, FavoriteSeed, FavoritePull);
        if (nearest == null) return TryCheckSpot() || TryFlyToFarFood();    // none in reach: a spot where you fed it before, or seed farther off
        TargetFood = nearest;
        State = BirdState.SeekingFood;
        return true;
    }

    // Nothing in reach and no spot to check: it flies to the best seed for it anywhere in the garden, as a thirsty bird
    // does for water. False when there's none.
    private bool TryFlyToFarFood()
    {
        Food? far = Mover.FindNearestFood(float.MaxValue, FavoriteSeed, FavoritePull);
        if (far == null) return false;
        FlyOverTo(far);
        return true;
    }

    // Sets off for this seed; farther than FlyOverReach it flies, landing just inside eating reach on its own side.
    private void FlyOverTo(Food food)
    {
        TargetFood = food;
        State = BirdState.SeekingFood;

        Vector2 fromFood = MathEx.Flat(Position) - MathEx.Flat(food.Position);
        float distance = fromFood.Length();
        if (distance <= FlyOverReach) return;
        Vector2 side = fromFood / distance * EatReach(food) * 0.85f;
        Mover.FlitTo(food.Position + new Vector3(side.X, 0f, side.Y), FlyOverSpeed);
    }

    private void UpdateSeeking(float dt)
    {
        if (TargetFood == null || !CanEat(TargetFood))
        {
            TargetFood = null;
            State = BirdState.Wandering;
            return;
        }

        // Still flying over to seed it noticed: it lands first
        if (Mover.Flitting)
        {
            Mover.UpdateWalking(dt);
            return;
        }

        // Close enough to a feeder to flutter up onto it, or to a pile to start pecking (just outside a big heap)
        Feeder? feeder = TargetFood.Feeder;
        if (Mover.IsCloseTo(TargetFood.Position, EatReach(TargetFood)))
        {
            perchSpot = feeder?.TakePerch(this);
            if (feeder != null && perchSpot == null)
            {
                ForgetFood();    // every perch got taken on the way; it looks again in a moment
                return;
            }
            State = BirdState.Eating;
            eatTimer = 0f;
            markedThisMeal = false;
            ateYoursThisMeal = false;
            if (feeder == null) TryStartSquabble();    // a bird already at fresh seed may square up to it (Bird.Reactions.cs)
            return;
        }

        // No way in past the birds around it: it leaves that pile be for a while and looks for other seed
        if (feeder == null && Mover.WaitForRoom(TargetFood, dt))
        {
            ShunPile(TargetFood, CrowdShunTime);
            return;
        }

        Mover.UpdateWalking(dt);
    }

    private void UpdateEating(float dt)
    {
        if (TargetFood == null || !CanEat(TargetFood))
        {
            TargetFood = null;
            State = BirdState.Wandering;
            return;
        }

        // At a feeder, it flies up to its perch before it starts eating
        if (perchSpot != null && !Mover.FlyToward(perchSpot.Value, dt)) return;

        Mover.PeckAt(TargetFood.Position, dt, perched: perchSpot != null);

        eatTimer += dt;
        if (eatTimer >= BiteInterval * Nature.BiteTime)
        {
            eatTimer = 0f;
            if (TargetFood.TakeBite(Species, FavoriteSeed, out SeedType eaten, out bool poured))
            {
                Hunger = MathF.Min(1f, Hunger + Food.NutritionPerBite * Nature.Nourish);
                if (poured && !markedThisMeal)    // your seed: a mark over it, and a happy wiggle for its favorite
                {
                    ShowMark(eaten == FavoriteSeed ? BirdMark.Heart : BirdMark.Seed);
                    if (eaten == FavoriteSeed) ShowDelight();
                }
                markedThisMeal = true;    // only a meal's first bite can show one
                ateYoursThisMeal |= poured;
            }

            if (Hunger >= Nature.FullAt)
            {
                if (ateYoursThisMeal) LearnSpot(TargetFood.Position);    // you fed it here (Bird.Spots.cs)
                TargetFood = null;
                State = BirdState.Wandering;
                SetHome(Position);
                if (Rng.Chance(SimTuning.Now.FeatherDropChance * Species.FeatherTier.DropFactor * Nature.FeatherDrop * (IsNamed || Visits > 1 ? RegularFeatherBonus : 1f)))
                {
                    World.Instance.AddEntity(new Feather(Position + new Vector3(0, 0.3f, 0), Species));
                }
                if (act == null) Mover.TryPerchAfterMeal();    // (not in the middle of a happy wiggle)
            }
        }
    }

    // How close it gets before it starts eating: near enough a feeder to flutter up onto it, or just outside a pile's heap.
    private static float EatReach(Food food) => food.Feeder != null ? food.Feeder.Info.PerchRadius + 0.5f : MathF.Max(0.6f, food.HeapRadius + 0.3f);

    // Stops going for its food, e.g. when the feeder it was eating from gets picked up.
    public void ForgetFood()
    {
        TargetFood = null;
        act = null;    // a feeder it stood on may be gone
        if (State == BirdState.SeekingFood || State == BirdState.Eating) State = BirdState.Wandering;
    }
}
