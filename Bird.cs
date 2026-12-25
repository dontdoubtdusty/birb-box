using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Raylib_cs;

// What a bird is and the course of its life: identity, looks, personality, saving, the update that picks what it does, leaving,
// and what events do to it. The rest of the class: Bird.Needs.cs (hunger, thirst, rest, eating), Bird.Night.cs (bedtime and
// waking), Bird.Voice.cs (calls), Bird.Reactions.cs (your seed), Bird.Acts.cs (greeting, fright, delight), Bird.Spots.cs (where
// you feed it).
public partial class Bird : Entity
{
    // IDENTITY
    public string Name { get; private set; }
    public bool IsNamed { get; private set; }      // the player renamed it
    public int Visits { get; private set; } = 1;   // 2 and up: a regular that came back
    public Species Species { get; private set; }       // its kind (see Birds.cs)
    public BirdLook Look { get; private set; }         // its shape and base size: built in, or a Birb Designer save
    public BirbShape Shape => Look.Shape;
    public BoundingBox Bounds { get; private set; }    // around the shape, before Size is applied

    // PERSONALITY (see Traits.cs): rolled on its first arrival, kept for life, saved.
    public IReadOnlyList<Trait> Personality => personality;
    private List<Trait> personality = new();
    public TraitEffects Nature { get; private set; } = new();    // the numbers its traits change
    public SeedType FavoriteSeed { get; private set; }           // a mild pull toward piles that have it
    private const float FavoritePull = 1.5f;                     // its favorite seed counts as this many times closer

    // LOOKS: rolled once when it's first made, saved, kept by regulars, so no two birds of a kind are quite alike.
    public float Build { get; private set; } = 1f;         // times its look's size
    public float Shade { get; private set; } = 1f;         // how bright its feathers are (1 as designed, lower is darker)
    public float Warmth { get; private set; }              // -1 cooler (a little less red) to 1 warmer (a little less blue)
    public Color Plumage { get; private set; } = Color.White;    // Shade and Warmth as a tint on every part (see WorldDrawer)
    private const float BuildSpread = 0.1f;                // size up to this share bigger or smaller, before its traits' lean
    private const float ShadeMin = 0.84f;
    private const float WarmthStrength = 0.12f;            // how much of the other end's color a fully warm or cool bird loses

    // BODY
    public float Size { get; private set; }        // birb units to world units (its look's size times Build)
    public BirdBody Body { get; private set; }     // the room it takes up on the ground, in world units (BirdMover.Bodies.cs)
    public float Speed { get; private set; }       // walking speed, units per second
    public float Heading { get; set; }             // radians, 0 = facing +Z
    public float HopPhase { get; set; }
    public float GroundY { get; private set; }     // Y that puts the feet on the dirt

    // LIFE & HUNGER
    public float Age { get; private set; }         // seconds of simulation time
    public float Lifespan { get; private set; }
    public float Hunger { get; private set; } = 1f;     // 1 = full, 0 = starving (it gets hungry below Nature.HungryAt)
    private const float StarveLimit = 25f;         // seconds at zero hunger before leaving
    private float starveTimer = 0f;
    private const float OldSaveLifespan = 3600f;   // saves from before 4.54 had shorter lifespans; those birds get a new one
    // Lifespan, losing interest, feather chance and call delay are tunable: see SimTuning.
    private const float RegularFeatherBonus = 1.5f;    // regulars and birds you've named drop feathers this many times as often

    // HOME: the patch a bird keeps coming back to (see BirdMover.HomeForce). Set when it arrives, moved after each meal.
    public Vector3 Home { get; private set; }
    public bool HasHome { get; private set; }
    private const float HomeEdgeMargin = 8f;       // a home is never closer than this to the world's edge

    // LOSING INTEREST: now and then a wandering bird just leaves, sooner when there's nothing it likes to eat.
    private const float InterestCheckInterval = 15f;
    private const float ScarceFoodFactor = 4f;         // how much sooner when there's no seed it can eat
    private float interestTimer;
    private bool returnsLater = true;                  // false once it leaves for good (old age)

    // RAIN (see Weather.cs): in steady rain a bird that isn't Rain-proud calls less and tires of the garden sooner.
    // These are at full rain; drizzle does a share of it.
    private const float RainCalls = 2.5f;              // times the call delay
    private const float RainLeave = 2.5f;              // times as likely to lose interest
    // THUNDERSTORMS: on top of the rain, at a full storm (see SkyEvents for close thunderclaps)
    private const float StormCalls = 2f;               // times the call delay again
    private const float StormLeave = 2f;               // times as likely again to lose interest
    public bool MindsRain => !Nature.RainProud && Weather.Instance.IsRaining;

    // STATE
    public BirdState State { get; set; } = BirdState.Wandering;
    public BirdPose Pose { get; set; } = BirdPose.Idle;    // set by the mover, drawn by BirbAnimator
    public Gait Gait => Shape.Gait;
    public Food? TargetFood { get; set; }
    public Vector3? EatingAt => State == BirdState.Eating ? perchSpot : null;    // its place at a feeder, taken as soon as it flies up to it
    private Vector3? perchSpot;                     // where it stands while eating at a feeder
    public Vector3 FlightTarget { get; set; }
    public bool ArrivingByAir { get; set; }
    public bool IsFlying => Position.Y > StandY(Position.X, Position.Z) + 0.05f;

    // The Y that puts this bird's feet on the ground at a spot (the ground's height plus the feet offset).
    public float StandY(float x, float z) => Terrain.HeightAt(x, z) + GroundY;
    public BirdMover Mover { get; private set; }

    private bool removed = false;

    // STORYTELLER EVENTS (see Storyteller.cs)
    public bool FlockMember { get; private set; }      // passing through with a murmuration: stays hungry, no feathers, never a regular
    public bool Quiet { get; set; }                     // gets no "entered / left the chat" label (flock birds, birds scattered by the hawk)
    private float frozenTimer;                          // > 0: keeping dead still (the Hawk's Shadow, close thunder; Bird.Acts.cs)
    public bool Frozen => frozenTimer > 0f;
    // RECORDS: what it lived through ("Fled the Hawk's Shadow, day 12"), newest last; saved and carried with regulars
    private const int MaxRecords = 8;
    private readonly List<string> records = new();
    public IReadOnlyList<string> Records => records;

    public Bird(Species type, string name)
    {
        Species = type;
        Name = name;
        SetPersonality(Traits.Roll(type));
        FavoriteSeed = Seeds.RollFavorite(type);
        RollLooks();
        Speed = Rng.Range(0.45f, 1f);
        Lifespan = NewLifespan();
        Hunger = Rng.Range(0.5f, 1f);
        Thirst = Rng.Range(0.5f, 1f);
        Rest = Rng.Range(0.6f, 1f);
        Heading = Rng.Range(0f, MathF.PI * 2f);
        HopPhase = Rng.Range(0f, 10f);
        needTimer = Rng.Range(0f, NeedInterval);    // staggered so birds don't all search on one frame
        VoicePitch = Rng.Range(0.92f, 1.08f);
        callTimer = NextCallDelay();
        interestTimer = Rng.Range(0f, InterestCheckInterval);
        Mover = new BirdMover(this);

        UseLook(Species.Looks[Rng.Next(Species.Looks.Count)]);
    }

    // Takes on a look and works out its size and how high it stands.
    // The origin is not at the feet, so the bottom of the box tells how high to lift the bird.
    [MemberNotNull(nameof(Look))]
    public void UseLook(BirdLook look)
    {
        Look = look;
        Bounds = Shape.GetBounds();
        Size = look.Size * Build;
        GroundY = -Bounds.Min.Y * Size;
        Body = BirdBody.Of(Shape, Bounds).Scaled(Size);
    }

    // After a design is saved again in the Designer: a bird wearing it switches to the new version.
    // A bird standing on the ground stays on the ground, even if the new version stands taller or shorter.
    public void RefreshLook()
    {
        if (Look.File == null) return;
        BirdLook? fresh = Species.Looks.Find(look => Birds.SameFile(look.File, Look.File));
        if (fresh == null || fresh == Look) return;

        bool onGround = !IsFlying;
        UseLook(fresh);
        if (onGround) Position = new Vector3(Position.X, StandY(Position.X, Position.Z), Position.Z);
    }

    // After a recipe Reload changed its look in place: measures the shape again, keeping a standing bird on the ground.
    public void Remeasure()
    {
        bool onGround = !IsFlying;
        UseLook(Look);
        if (onGround) Position = new Vector3(Position.X, StandY(Position.X, Position.Z), Position.Z);
    }

    // The look a save names: its Designer file if that still belongs to this species, otherwise a built-in look by number.
    // A design that was deleted or moved to another species gives a random look of this species instead.
    private BirdLook SavedLook(string? file, int index)
    {
        if (file != null)
        {
            return Species.Looks.Find(look => Birds.SameFile(look.File, file)) ?? Species.Looks[Rng.Next(Species.Looks.Count)];
        }
        List<BirdLook> builtIn = Species.BuiltInLooks;
        if (builtIn.Count == 0) return Species.Looks[Rng.Next(Species.Looks.Count)];    // a Designer species has only designs
        return builtIn[Math.Clamp(index, 0, builtIn.Count - 1)];
    }

    // A size, shade and warmth of its own. Its traits can lean the size (Trencherbirds bigger, Dainty birds smaller).
    private void RollLooks()
    {
        float build = Rng.Range(1f - BuildSpread, 1f + BuildSpread) * Nature.BuildLean;
        SetLooks(build, Rng.Range(ShadeMin, 1f), Rng.Range(-1f, 1f));
    }

    // Sets the build and the feather tint. Call UseLook afterward, since its size and how high it stands depend on Build.
    private void SetLooks(float build, float shade, float warmth)
    {
        Build = build;
        Shade = Math.Clamp(shade, 0f, 1f);
        Warmth = Math.Clamp(warmth, -1f, 1f);

        float red = Shade * (1f - WarmthStrength * MathF.Max(0f, -Warmth));
        float blue = Shade * (1f - WarmthStrength * MathF.Max(0f, Warmth));
        Plumage = new Color((int)(red * 255f), (int)(Shade * 255f), (int)(blue * 255f), 255);
    }

    // Takes on a set of traits and works out the numbers they change.
    private void SetPersonality(IEnumerable<Trait> traits)
    {
        personality = Traits.Clean(traits);
        Nature = Traits.EffectsOf(personality);
    }

    // Dev only (tools panel): a fresh personality and favorite seed, as if it had just arrived for the first time.
    public void RerollPersonality()
    {
        SetPersonality(Traits.Roll(Species));
        FavoriteSeed = Seeds.RollFavorite(Species);
        callTimer = NextCallDelay();
    }

    // ---------------- SAVING (see SaveGame.cs) ----------------

    public BirdSave ToSave() => new()
    {
        Type = Species.Key,
        Name = Name,
        ShapeIndex = Math.Max(0, Species.BuiltInLooks.IndexOf(Look)),
        ShapeFile = Look.File,
        Position = Position,
        Speed = Speed,
        Heading = Heading,
        HopPhase = HopPhase,
        Age = Age,
        Lifespan = Lifespan,
        Hunger = Hunger,
        State = State,
        FlightTarget = FlightTarget,
        ArrivingByAir = ArrivingByAir,
        VoicePitch = VoicePitch,
        IsNamed = IsNamed,
        Visits = Visits,
        HasHome = HasHome,
        Home = Home,
        Traits = new(personality),
        FavoriteSeed = FavoriteSeed,
        Build = Build,
        Shade = Shade,
        Warmth = Warmth,
        Roosting = Roosting,
        NightAway = leftForNight,
        Thirst = Thirst,
        Rest = Rest,
        Napping = Napping,
        Records = records.Count > 0 ? new(records) : null,
        Flock = FlockMember,
        Spots = SaveSpots(),
    };

    // A bird that was heading for or eating some seed goes back to wandering; it finds its food again in a moment.
    // One that was up on a feeder flutters down first, like after any meal there.
    // A save from before the long lives gets a new lifespan in the new range.
    // A save from before personalities (4.85) keeps the traits and favorite seed rolled when it was made here,
    // and one from before looks (4.88) keeps the size and tint rolled here.
    // The save's species must be there and have a look (SaveGame drops birds whose species is gone).
    public static Bird FromSave(BirdSave save)
    {
        Species species = Birds.Find(save.Type) ?? throw new InvalidDataException($"no species {save.Type}");
        Bird bird = new Bird(species, save.Name);
        if (save.Build > 0f) bird.SetLooks(save.Build, save.Shade, save.Warmth);
        bird.UseLook(bird.SavedLook(save.ShapeFile, save.ShapeIndex));
        bird.Position = save.Position;
        bird.Speed = save.Speed;
        bird.Heading = save.Heading;
        bird.HopPhase = save.HopPhase;
        bird.Age = save.Age;
        bird.Lifespan = save.Lifespan >= OldSaveLifespan ? save.Lifespan : NewLifespan();
        bird.Hunger = save.Hunger;
        if (save.Thirst is float thirst) bird.Thirst = thirst;    // saves from before 5.10 keep the level rolled above
        if (save.Rest is float rest) bird.Rest = rest;
        bird.State = save.State is BirdState.SeekingFood or BirdState.Eating ? BirdState.Wandering : save.State;
        bird.FlightTarget = save.FlightTarget;
        bird.ArrivingByAir = save.ArrivingByAir;
        bird.VoicePitch = save.VoicePitch;
        bird.IsNamed = save.IsNamed;
        bird.Visits = Math.Max(1, save.Visits);
        bird.HasHome = save.HasHome;
        bird.Home = save.Home;
        if (save.Traits != null) bird.SetPersonality(save.Traits);
        if (save.FavoriteSeed is SeedType favorite && species.Eats(favorite)) bird.FavoriteSeed = favorite;
        bird.leftForNight = save.NightAway;
        if (save.Records != null) bird.records.AddRange(save.Records.TakeLast(MaxRecords));
        bird.RestoreSpots(save.Spots);    // null in a save from before 5.47.0: no spots learned yet
        if (save.Flock) bird.JoinFlock();    // a flock saved mid-visit; Storyteller.AfterLoad sends it off
        if (save.Roosting && bird.State == BirdState.Wandering)
        {
            bird.Roosting = true;
            bird.nightDecided = true;
            bird.Mover.ResumeRoost();    // back on the rock it was sleeping on, if it was on one
        }
        else if (save.Napping && bird.State == BirdState.Wandering)
        {
            bird.Napping = true;
            bird.Mover.ResumeRoost();
        }
        bird.callTimer = bird.NextCallDelay();
        return bird;
    }

    public override void Update(float dt)
    {
        Age += dt;
        TickDownNeeds(dt);
        TickReactions(dt);
        TickSpots(dt);

        if (State != BirdState.Leaving)
        {
            if (Age >= Lifespan)
            {
                StartLeaving($"{Name} has grown old and flew off for good.", returns: false);
            }
            else if (starveTimer >= StarveLimit)
            {
                StartLeaving($"{Name} got too hungry and left to find food elsewhere.");
            }
            else if (thirstTimer >= NeedLimit)
            {
                StartLeaving($"{Name} grew parched and left to find water elsewhere.");
            }
            else if (tiredTimer >= NeedLimit)
            {
                StartLeaving($"{Name} was worn out and flew off to find a quiet roost.");
            }
            else
            {
                CheckInterest(dt);
                UpdateNight();
            }
        }

        // Frozen with fright, squaring up to another bird over fresh seed (Bird.Reactions.cs), or in the middle of an act
        // like a greeting (Bird.Acts.cs): it does only that
        if (UpdateFright(dt) || UpdateSquabble(dt) || UpdateAct(dt)) return;

        switch (State)
        {
            case BirdState.Arriving:
                Mover.UpdateArriving(dt);
                if (greetsOnLanding && State == BirdState.Wandering) Greet();
                break;

            case BirdState.Wandering:
                if (Napping) UpdateNap();
                if (UpdateNoticing(dt)) break;    // looking up at seed you just poured (Bird.Reactions.cs)
                // Not while up on a feeder or a rock (it gets down first, see BirdMover), asleep, on its way to the water or mid-flit
                if (!IsFlying && !Asleep && !Mover.OnWaterTrip && !Mover.Flitting)
                {
                    needTimer -= dt;
                    if (needTimer <= 0f)
                    {
                        needTimer = NeedInterval;
                        SeeToNeeds();
                    }
                }
                Mover.UpdateWalking(dt);
                break;

            case BirdState.SeekingFood:
                UpdateSeeking(dt);
                break;

            case BirdState.Eating:
                UpdateEating(dt);
                break;

            case BirdState.Leaving:
                Mover.UpdateLeaving(dt);
                break;
        }

        UpdateVoice(dt);

        // A bird that walks past the world edge has wandered off to somewhere else (rare: BirdMover turns them back).
        if (State != BirdState.Arriving && !World.Instance.IsInside(Position, 3f))
        {
            if (State != BirdState.Leaving)
            {
                EventLog.Add($"{Name} wandered off past the edge of the world.");
            }
            Remove();
        }
    }

    // Removes the bird from the world once, even if two things ask in the same frame.
    // Unless it left for good, it joins the regulars who may come back later (see BirdSpawner).
    public void Remove()
    {
        if (removed) return;
        removed = true;
        World.Instance.RemoveEntity(this);
        if (returnsLater) BirdSpawner.Instance.AddRegular(this);
    }

    // Every so often a wandering bird may lose interest and leave. Much likelier when nothing it eats is lying about.
    private void CheckInterest(float dt)
    {
        if (State != BirdState.Wandering || IsFlying || Asleep || FlockMember) return;    // a flock leaves together (Murmuration)

        interestTimer -= dt;
        if (interestTimer > 0f) return;
        interestTimer = InterestCheckInterval;

        bool scarce = !World.Instance.GetAllEntities<Food>().Any(food => !food.IsFullyEaten && CanEat(food));
        float chance = InterestCheckInterval / (SimTuning.Now.LoseInterestMinutes * 60f) * (scarce ? ScarceFoodFactor : 1f) * Nature.LoseInterest;
        bool rain = MindsRain;
        float storm = rain ? Weather.Instance.Storm : 0f;
        if (rain) chance *= float.Lerp(1f, RainLeave, Weather.Instance.Rain) * float.Lerp(1f, StormLeave, storm);
        if (!Rng.Chance(chance)) return;

        if (storm > 0.25f) StartLeaving($"{Name} went looking for shelter from the storm.");
        else if (rain) StartLeaving($"{Name} went looking for shelter from the rain.");
        else StartLeaving(scarce ? $"{Name} found the pickings slim and flew off." : $"{Name} lost interest and flew off.");
    }

    // Moves its home patch to here, kept well inside the world.
    public void SetHome(Vector3 spot)
    {
        Home = World.Instance.PullInside(new Vector3(spot.X, 0f, spot.Z), HomeEdgeMargin);
        HasHome = true;
    }

    // A regular coming back for another visit (see BirdSpawner.TakeRegular).
    // countVisit: false for a bird coming back after the hawk scared it off, which is still the same visit.
    public void StartNewVisit(bool countVisit = true)
    {
        if (countVisit)
        {
            Visits++;
            greetsOnLanding = true;
            FadeSpots();    // old habits fade a little each visit (Bird.Spots.cs)
        }
        returnsLater = true;
        starveTimer = 0f;
        thirstTimer = 0f;
        tiredTimer = 0f;
        Rest = leftForNight ? 1f : MathF.Max(Rest, Rng.Range(0.7f, 1f));    // slept while it was away
        Thirst = MathF.Max(Thirst, Rng.Range(0.5f, 1f));                      // and drank somewhere
        leftForNight = false;
        Roosting = false;
        Napping = false;
        nightDecided = false;
    }

    // Takes away its Night Owl trait, if it has one: a new bird that comes by day isn't one (see BirdSpawner.SpawnArrival).
    public void BecomeDayBird()
    {
        if (!Nature.NightOwl) return;
        SetPersonality(Traits.AsDayBird(personality, Species));
        callTimer = NextCallDelay();
    }

    // Makes it a Night Owl: every bird that arrives at night is one (see BirdSpawner.SpawnArrival).
    public void BecomeNightOwl()
    {
        SetPersonality(Traits.AsNightOwl(personality));
        callTimer = NextCallDelay();
    }

    // Makes it Rain-proud: some birds that arrive in the rain are (see BirdSpawner.SpawnArrival).
    public void BecomeRainProud()
    {
        SetPersonality(Traits.AsRainProud(personality));
        callTimer = NextCallDelay();
    }

    // Seconds this bird will live, from the tuned range in minutes.
    private static float NewLifespan() => Rng.Range(SimTuning.Now.LifespanMinMinutes, SimTuning.Now.LifespanMaxMinutes) * 60f;

    // Blank names are ignored, so the bird keeps its old one.
    public void Rename(string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0 || newName == Name) return;

        EventLog.Add($"{Name} shall henceforth be known as {newName}.");
        Name = newName;
        IsNamed = true;
    }

    // returns: false when it's gone for good (old age), so it never comes back as a regular.
    // reason: the log line, or null to leave quietly (an event writes its own line). A flock bird never comes back.
    public void StartLeaving(string? reason, bool returns = true)
    {
        if (State == BirdState.Leaving) return;

        returnsLater = returns && !FlockMember;
        State = BirdState.Leaving;
        Roosting = false;
        Napping = false;
        frozenTimer = 0f;
        bolts = false;
        act = null;
        TargetFood = null;
        Mover.PickLeavingTarget();
        if (reason != null) EventLog.Add(reason);
    }

    // ---------------- STORYTELLER EVENTS ----------------

    // Something gave it a fright: a napping bird wakes up.
    public void Startle()
    {
        if (!Napping) return;
        Napping = false;
        Mover.EndRoost();
    }

    // Becomes one of a passing flock (Murmuration): unnamed, unlabeled, wide awake and not thirsty, never a regular.
    public void JoinFlock()
    {
        FlockMember = true;
        Quiet = true;
        returnsLater = false;
        Thirst = 1f;
        Rest = 1f;
    }

    // Adds a line to what it lived through, with the day: "Fled the Hawk's Shadow, day 12". Flock birds keep none.
    public void AddRecord(string what)
    {
        if (FlockMember) return;
        records.Add($"{what}, day {WorldClock.Instance.DayNumber}");
        if (records.Count > MaxRecords) records.RemoveAt(0);
    }

    // How far the tip of its beak sticks out in front of its middle (for sitting the right distance from a feeding port).
    public float BeakReach => Bounds.Max.Z * Size;

    // Roughly how far the bird reaches out from its middle when seen from above (for the selection ring).
    public float FootprintRadius => MathF.Max(Bounds.Max.X - Bounds.Min.X, Bounds.Max.Z - Bounds.Min.Z) * 0.5f * Size;

    public string FormatAge()
    {
        return $"{FormatTime(Age)} of {FormatTime(Lifespan)}";
    }

    // "1h 05m" past an hour, "12m 30s" below it.
    private static string FormatTime(float seconds)
    {
        if (seconds >= 3600f) return $"{(int)(seconds / 3600)}h {(int)(seconds % 3600 / 60):00}m";
        return $"{(int)(seconds / 60)}m {(int)(seconds % 60):00}s";
    }
}
