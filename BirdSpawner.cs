using System.Numerics;

// Decides when new birds arrive. More seed in the world attracts more birds,
// and which birds come depends on which seeds are lying around (see the tastes in Seeds.cs). A good pour can draw one
// in at once (GOOD POURS), and a regular that learned where you feed it flies straight there (Bird.Spots.cs).
public class BirdSpawner
{
    public static BirdSpawner Instance { get; set; } = null!;

    // SETTINGS (hunger, arrivals, max birds and regulars are in SimTuning)
    public float MinArrivalGap = 5f;                 // seconds; at most one new bird this often, however much food is down
    public float AirArrivalChance = 0.35f;           // the rest walk in from the edge

    private const float ArrivalCheckInterval = 1f;    // seconds between arrival rolls

    // WALKING IN (SetupEdgeArrival): a walker starts past the edge and heads this far in, on a line kept this far from the
    // water; after this many tries without a dry line it flies in instead.
    private const float EdgeWalk = 8f;
    private const float EdgeWaterRoom = 0.5f;
    private const int EdgeTries = 8;

    // DAY AND NIGHT (see WorldClock.ArrivalShare): arrivals follow the time of day. At night only Night Owls come,
    // at this share of the day's rate, and more of the kinds that lean that way (Dusk Doves); by day no Night Owls come
    // (they're asleep, since 5.10). When a bird's waking hours come round, one that flew off to sleep is almost always
    // the one that comes back.
    private const float NightOwlShare = 0.15f;
    private const float BackFromNightChance = 0.9f;

    // RAIN (see Weather.cs): fewer birds come in steady rain, and a new bird that does come is often Rain-proud.
    private const float RainArrivalCut = 0.6f;       // share of arrivals the rain keeps away, at full rain
    private const float RainProudArrival = 0.6f;     // chance a new arrival in full rain is Rain-proud (drizzle: a share)
    private const float StormArrivalCut = 0.85f;     // share of the rest a full thunderstorm keeps away; a new bird that comes is Rain-proud
    private float arrivalTimer = 0f;
    private float sinceLastArrival = 0f;

    // By species key, so a species whose file is gone keeps its count in case it comes back.
    private readonly Dictionary<string, int> nameCounters = new(StringComparer.OrdinalIgnoreCase);

    // GOOD POURS (Core 1, 5.47.0): one unbroken pour of at least GoodPour piles may draw a bird in out of the mist a few
    // seconds after you stop, gliding low to where the seed landed. An away regular that eats the seed comes first (its
    // favorite seed in the pour counts most); otherwise a new bird of a kind the seed draws. Chance: SimTuning.PourCallChance,
    // more for a bigger pour, cut by night and rain like any arrival. Not saved: a call waiting at a reload is dropped.
    private const float GoodPour = 3f;               // piles (FoodSpawner.PileAmount) in one pour before it can draw a bird
    private const float FullPour = 8f;               // from this many piles it has the full chance
    private const float PourCallRest = 90f;          // seconds after a bird came for a pour before another can
    private const float PourCallDelayMin = 2f, PourCallDelayMax = 5f;
    private const float FavoriteInPour = 3f;         // a regular whose favorite seed is in the pour is this much likelier to be the one
    private const float MistDistance = 24f;          // how far off it starts, out in the fog past the view
    private const float MistHeightMin = 5f, MistHeightMax = 7f;
    private float pourCallRest;
    private Vector3 pourCallSpot;
    private Dictionary<SeedType, float>? pourCallSeed;    // the pour that is drawing a bird in, while waiting
    private float pourCallDelay;

    // THE FIRST BIRD (5.80.0): a world no bird has ever come to gets its first one a few seconds after you start watching.
    // It flies down inside the view, near wild seed if there is some, and settles there. Until then no other bird sets out,
    // so the first one is never somewhere out of sight. Nothing is saved for it: "none ever" is read from the name counters.
    private const float FirstBirdDelay = 5f;         // seconds of the garden showing before it sets out
    private const float FirstBirdRoom = 0.6f;        // it lands within this share of the way from the view's middle to its sides
    private float watchedEmpty;                      // seconds the garden has been showing with no bird yet

    // REGULARS: birds that left (not of old age) and may come back under the same name.
    private readonly List<BirdSave> regulars = new();
    private const int MaxRegulars = 40;           // the longest-gone are forgotten past this

    public BirdSpawner()
    {
        Instance = this;
    }

    // Adding up every pile's pull is the slow part, so it only happens once per ArrivalCheckInterval.
    // watching: the view while it shows the garden, or null (the box is off, or shows the store).
    public void Update(float dt, ViewWindow? watching)
    {
        UpdatePourCall(dt);
        if (nameCounters.Count == 0)
        {
            WaitForFirstBird(dt, watching);
            return;
        }
        arrivalTimer += dt;
        if (arrivalTimer < ArrivalCheckInterval) return;
        float elapsed = arrivalTimer;
        arrivalTimer = 0f;
        sinceLastArrival += elapsed;

        // Every pile pulls on the birds that like its seed. Amounts are measured in
        // poured piles, so one pile of a seed a bird loves pulls about 1.
        Dictionary<Species, float> pull = new();
        foreach (Food food in World.Instance.GetAllEntities<Food>())
        {
            foreach (SeedLayer layer in food.Layers)
            {
                if (food.IsSpoiled(layer)) continue;
                if (food.Feeder == null) Seeds.AddAttraction(pull, layer.Seed, layer.Amount / FoodSpawner.PileAmount);
                else AddFeederAttraction(pull, food.Feeder, layer.Seed, layer.Amount / FoodSpawner.PileAmount);
            }
        }

        bool night = IsNightArrival();
        if (night)
        {
            foreach (Species kind in pull.Keys.ToList()) pull[kind] *= kind.LeanFor(Trait.NightOwl);
        }

        float totalPull = pull.Values.Sum();
        if (totalPull <= 0f) return;

        if (sinceLastArrival < MinArrivalGap) return;
        if (World.Instance.GetAllEntities<Bird>().Count >= SimTuning.Now.MaxBirds) return;

        // The square root gives diminishing returns: 30 piles pull about 5x as hard as one, not 30x.
        float chance = MathF.Sqrt(totalPull) * SimTuning.Now.ArrivalsPerFoodPerMinute / 60f * elapsed;
        chance *= night ? NightOwlShare : WorldClock.Instance.ArrivalShare;
        chance *= 1f - RainArrivalCut * Weather.Instance.Rain;
        chance *= 1f - StormArrivalCut * Weather.Instance.Storm;

        if (Rng.Chance(chance))
        {
            SpawnArrival(PickByPull(pull, totalPull), night);
            sinceLastArrival = 0f;
        }
    }

    // Counts the time the empty garden has been showing, then sends the first bird down into the view.
    private void WaitForFirstBird(float dt, ViewWindow? watching)
    {
        if (watching == null) return;
        watchedEmpty += dt;
        if (watchedEmpty < FirstBirdDelay) return;

        // Seed on the ground well inside the view, and a bird that likes it; a common bird on open ground if there is none
        float reach = watching.WorldHalfWidth * FirstBirdRoom;
        List<Food> near = World.Instance.GetAllEntities<Food>()
            .Where(food => ViewWindow.EdgeAmount(food.Position.X - watching.Center.X, food.Position.Z - watching.Center.Y, reach) <= 1f).ToList();
        Dictionary<Species, float> pull = new();
        foreach (Food food in near)
        {
            foreach (SeedLayer layer in food.Layers) Seeds.AddAttraction(pull, layer.Seed, layer.Amount / FoodSpawner.PileAmount);
        }
        Species kind = pull.Count > 0 ? PickByPull(pull, pull.Values.Sum()) : GetRandomBirdType();
        Bird bird = MakeArrival(CreateBird(kind), isRegular: false, IsNightArrival());

        List<Food> meals = near.Where(bird.CanEat).ToList();
        Vector3 landing = meals.Count > 0 ? meals[Rng.Next(meals.Count)].Position : new Vector3(watching.Center.X, 0f, watching.Center.Y);
        FlyDownTo(bird, landing);
        bird.SetHome(landing);
        EventLog.Add($"{bird.Name} flew down from the sky, the first to find this place.");

        World.Instance.AddEntity(bird);
        watchedEmpty = 0f;
        sinceLastArrival = 0f;
    }

    // Seed in a feeder pulls harder on the birds that like that feeder, and not at all on birds that can't use it.
    private static void AddFeederAttraction(Dictionary<Species, float> pull, Feeder feeder, SeedType seed, float amount)
    {
        Dictionary<Species, float> plain = new();
        Seeds.AddAttraction(plain, seed, amount);
        foreach ((Species bird, float score) in plain)
        {
            pull.TryGetValue(bird, out float current);
            pull[bird] = current + score * feeder.Info.AppealFor(bird) * Feeders.PullBonus;
        }
    }

    // Bigger pull means a better chance of being the bird that shows up.
    private Species PickByPull(Dictionary<Species, float> pull, float totalPull)
    {
        float roll = Rng.Range(0f, totalPull);
        Species last = Species.Emberwing;
        foreach ((Species bird, float amount) in pull)
        {
            last = bird;
            roll -= amount;
            if (roll <= 0f) return bird;
        }
        return last;
    }

    // Too dark for day birds to come: only Night Owls arrive now.
    private static bool IsNightArrival() => WorldClock.Instance.ArrivalShare < NightOwlShare;

    // With no type given, picks one of the common birds. nightOwl: a night arrival, always a Night Owl
    // (null: decided by the time of day, for the tools panel's buttons).
    // Often it's a regular of that kind coming back instead of a new bird.
    public Bird SpawnArrival(Species? type = null, bool? nightOwl = null)
    {
        Species birdType = type ?? GetRandomBirdType();
        bool night = nightOwl ?? IsNightArrival();
        Bird? regular = TakeRegular(birdType, night);
        Bird bird = MakeArrival(regular ?? CreateBird(birdType), regular != null, night);
        string who = regular != null ? $"{bird.Name} is back, and" : bird.Name;

        // A regular that learned where you feed it flies straight there (Bird.Spots.cs)
        if (regular != null && bird.BestSpot is FeedingSpot spot)
        {
            FlyDownTo(bird, World.Instance.PullInside(spot.Spot + new Vector3(Rng.Range(-1f, 1f), 0f, Rng.Range(-1f, 1f)), 2f));
            EventLog.Add(bird.ComeBackToSpot(spot));
        }
        // Rare birds (Frostcrests and the like) always fly straight to their lure; walking in from the edge they might never find it.
        else if (IsLured(bird.Species) || Rng.Chance(AirArrivalChance))
        {
            SetupAirArrival(bird);
            EventLog.Add(night ? $"{who} flew in out of the night." : $"{who} flew down from the sky.");
        }
        else if (SetupEdgeArrival(bird))
        {
            EventLog.Add($"{who} walked in from the edge of the world.");
        }
        else
        {
            SetupAirArrival(bird);
            EventLog.Add(night ? $"{who} flew in out of the night." : $"{who} flew down from the sky.");
        }

        World.Instance.AddEntity(bird);
        return bird;
    }

    // Readies a bird to arrive: a new one takes the hours of the time it comes (and in rain is often Rain-proud);
    // a regular keeps its own. Either way it comes hungry.
    private static Bird MakeArrival(Bird bird, bool isRegular, bool night)
    {
        if (!isRegular)
        {
            if (night) bird.BecomeNightOwl();
            else bird.BecomeDayBird();
            if (!bird.Nature.RainProud && Rng.Chance(MathF.Max(RainProudArrival * Weather.Instance.Rain, Weather.Instance.Storm))) bird.BecomeRainProud();
        }
        bird.State = BirdState.Arriving;
        bird.ArriveHungry();
        return bird;
    }

    // Starts the bird just past a random edge, walking in. The creek runs out through the fog, so a start whose walk in
    // would touch the water (at its widest, when the ground is soaked) is tried again elsewhere on the edge.
    // False if no dry way in turned up (the caller flies it in instead).
    private bool SetupEdgeArrival(Bird bird)
    {
        float edge = World.Instance.HalfSize + 2f;
        for (int attempt = 0; attempt < EdgeTries; attempt++)
        {
            float along = Rng.Range(-edge, edge);
            Vector3 start = Rng.Next(4) switch
            {
                0 => new Vector3(along, 0, -edge),
                1 => new Vector3(along, 0, edge),
                2 => new Vector3(-edge, 0, along),
                _ => new Vector3(edge, 0, along),
            };
            Vector3 inward = Vector3.Normalize(new Vector3(-start.X, 0, -start.Z));
            Vector3 target = start + inward * EdgeWalk;
            if (!DryWalk(start, target)) continue;

            bird.Position = new Vector3(start.X, bird.StandY(start.X, start.Z), start.Z);
            bird.FlightTarget = target;
            bird.ArrivingByAir = false;
            return true;
        }
        return false;
    }

    // Whether a straight walk between two spots stays clear of the water, even with the creek at its widest.
    private static bool DryWalk(Vector3 from, Vector3 to)
    {
        Pool? pool = Pool.Current;
        if (pool == null) return true;
        for (float t = 0f; t <= 1f; t += 0.05f)
        {
            if (pool.DistanceAt(Vector3.Lerp(from, to, t), Pool.MaxSwell) < EdgeWaterRoom) return false;
        }
        return true;
    }

    private void SetupAirArrival(Bird bird)
    {
        // Aim near a pile this bird can eat from, if there is one.
        List<Food> foods = World.Instance.GetAllEntities<Food>().Where(bird.CanEat).ToList();
        Vector3 landing = foods.Count > 0
            ? foods[Rng.Next(foods.Count)].Position
            : World.Instance.RandomGroundPoint();

        landing += new Vector3(Rng.Range(-3f, 3f), 0, Rng.Range(-3f, 3f));
        FlyDownTo(bird, landing);
    }

    // Starts the bird high up and a way off, flying down to land at this spot (moved off any rock and out of the water).
    // fromAngle: which side it comes in from (radians around the spot); random if not given. A flock shares one.
    // distance and the heights: how far off and how high it starts (a bird drawn by a pour glides in low from farther out).
    public static void FlyDownTo(Bird bird, Vector3 landing, float? fromAngle = null, float distance = 15f, float minHeight = 10f, float maxHeight = 13f)
    {
        landing = Obstacles.PushOut(landing, 0.3f, 0.4f);
        landing.Y = bird.StandY(landing.X, landing.Z);

        float angle = fromAngle ?? Rng.Range(0f, MathF.PI * 2f);
        Vector3 start = landing + new Vector3(MathF.Sin(angle) * distance, 0, MathF.Cos(angle) * distance);
        start.Y = Rng.Range(minHeight, maxHeight);

        bird.Position = start;
        bird.FlightTarget = landing;
        bird.ArrivingByAir = true;
    }

    // The Birb Designer's Release button: a new bird wearing a saved design flies down near a spot (the middle of the view).
    // Always a new bird, never a regular coming back. At night it comes as a Night Owl, like every night arrival.
    public Bird Release(Species type, BirdLook look, Vector3 spot)
    {
        Bird bird = CreateBird(type);
        bird.UseLook(look);
        // So it doesn't fly off to sleep the moment it lands
        if (IsNightArrival()) bird.BecomeNightOwl();
        else bird.BecomeDayBird();
        bird.State = BirdState.Arriving;
        bird.ArriveHungry();

        Vector3 landing = spot + new Vector3(Rng.Range(-1f, 1f), 0, Rng.Range(-1f, 1f));
        FlyDownTo(bird, World.Instance.PullInside(landing));
        EventLog.Add($"{bird.Name} was released into the cube.");

        World.Instance.AddEntity(bird);
        return bird;
    }

    // Names count up per type and never repeat, even after birds leave.
    private Bird CreateBird(Species type)
    {
        nameCounters.TryGetValue(type.Key, out int count);
        count++;
        nameCounters[type.Key] = count;
        return new Bird(type, $"{type.Name} #{count}");
    }

    // ---------------- GOOD POURS ----------------

    // Pouring calls this when you let go: where the pour landed (world space, its middle by amount) and what was in it.
    // A good one rolls whether a bird comes for it.
    public void PourFinished(Vector3 spot, Dictionary<SeedType, float> seed)
    {
        float piles = seed.Values.Sum() / FoodSpawner.PileAmount;
        if (piles < GoodPour || pourCallRest > 0f || pourCallSeed != null) return;

        float chance = SimTuning.Now.PourCallChance * MathF.Min(1f, piles / FullPour);
        chance *= IsNightArrival() ? NightOwlShare : WorldClock.Instance.ArrivalShare;
        chance *= 1f - RainArrivalCut * Weather.Instance.Rain;
        chance *= 1f - StormArrivalCut * Weather.Instance.Storm;
        if (!Rng.Chance(chance)) return;

        pourCallSpot = spot;
        pourCallSeed = new(seed);
        pourCallDelay = Rng.Range(PourCallDelayMin, PourCallDelayMax);
    }

    private void UpdatePourCall(float dt)
    {
        pourCallRest = MathF.Max(0f, pourCallRest - dt);
        if (pourCallSeed == null) return;
        pourCallDelay -= dt;
        if (pourCallDelay > 0f) return;

        Dictionary<SeedType, float> seed = pourCallSeed;
        pourCallSeed = null;
        if (World.Instance.GetAllEntities<Bird>().Count >= SimTuning.Now.MaxBirds) return;
        if (CallInByPour(pourCallSpot, seed) == null) return;
        pourCallRest = PourCallRest;
        sinceLastArrival = 0f;
    }

    // The bird that comes for a good pour: an away regular that eats the seed (weighted by how much it likes the pour,
    // whether its favorite is in it, and how likely it is to return), else a new bird by the pour's pull. It glides in low
    // from out in the mist. Null when the seed draws nobody right now.
    private Bird? CallInByPour(Vector3 spot, Dictionary<SeedType, float> seed)
    {
        bool night = IsNightArrival();
        Dictionary<Species, float> pull = new();
        foreach ((SeedType kind, float amount) in seed) Seeds.AddAttraction(pull, kind, amount / FoodSpawner.PileAmount);
        if (night)
        {
            foreach (Species kind in pull.Keys.ToList()) pull[kind] *= kind.LeanFor(Trait.NightOwl);
        }
        foreach (Species kind in pull.Where(pair => pair.Value <= 0f).Select(pair => pair.Key).ToList()) pull.Remove(kind);
        if (pull.Count == 0) return null;

        Bird? regular = TakeRegularForPour(pull, seed, night);
        Bird bird = MakeArrival(regular ?? CreateBird(PickByPull(pull, pull.Values.Sum())), regular != null, night);

        Vector3 landing = World.Instance.PullInside(spot + new Vector3(Rng.Range(-1.5f, 1.5f), 0f, Rng.Range(-1.5f, 1.5f)), 2f);
        FlyDownTo(bird, landing, distance: MistDistance, minHeight: MistHeightMin, maxHeight: MistHeightMax);
        bird.SetHome(landing);
        EventLog.Add(regular != null ? $"{bird.Name} is back, drawn out of the mist by your pour." : $"{bird.Name} came in out of the mist, drawn by your pour.");

        World.Instance.AddEntity(bird);
        return bird;
    }

    // An away regular the pour draws, or null when none is. Regulars come first: any that eats the seed is picked over a new bird.
    private Bird? TakeRegularForPour(Dictionary<Species, float> pull, Dictionary<SeedType, float> seed, bool night)
    {
        List<(BirdSave Save, float Weight)> away = new();
        foreach (BirdSave save in regulars)
        {
            if (Birds.Find(save.Type) is not Species kind || !pull.TryGetValue(kind, out float draw)) continue;
            if (Traits.EffectsOf(save.Traits).NightOwl != night) continue;
            float weight = draw * Traits.EffectsOf(save.Traits).ReturnWeight;
            if (save.FavoriteSeed is SeedType favorite && seed.ContainsKey(favorite)) weight *= FavoriteInPour;
            away.Add((save, weight));
        }
        if (away.Count == 0) return null;

        float roll = Rng.Range(0f, away.Sum(pair => pair.Weight));
        BirdSave pick = away[^1].Save;
        foreach ((BirdSave save, float weight) in away)
        {
            roll -= weight;
            if (roll <= 0f)
            {
                pick = save;
                break;
            }
        }

        regulars.Remove(pick);
        Bird bird = Bird.FromSave(pick);
        bird.StartNewVisit();
        return bird;
    }

    // ---------------- REGULARS ----------------

    // Called when a bird leaves the world for now (Bird.Remove). A bird past its lifespan is gone for good instead.
    public void AddRegular(Bird bird)
    {
        if (bird.Age >= bird.Lifespan) return;
        regulars.Add(bird.ToSave());
        if (regulars.Count > MaxRegulars) regulars.RemoveAt(0);
    }

    // Half the time, if any bird of this kind is away, one of them comes back. Null means a new bird comes instead.
    // Hearthbound birds are likelier to be the one, Wayfarers less (TraitEffects.ReturnWeight).
    // At night only Night Owls come back, by day only the others. A bird that flew off to sleep nearly always comes back first.
    private Bird? TakeRegular(Species type, bool night)
    {
        List<BirdSave> away = regulars.Where(save => Birds.SameKey(save.Type, type.Key)
                                                    && Traits.EffectsOf(save.Traits).NightOwl == night).ToList();
        if (away.Count == 0) return null;

        List<BirdSave> backFromNight = away.Where(save => save.NightAway).ToList();
        BirdSave pick;
        if (backFromNight.Count > 0 && Rng.Chance(BackFromNightChance)) pick = PickByReturnWeight(backFromNight);
        else if (Rng.Chance(SimTuning.Now.RegularChance)) pick = PickByReturnWeight(away);
        else return null;

        regulars.Remove(pick);
        Bird bird = Bird.FromSave(pick);
        bird.StartNewVisit();
        return bird;
    }

    // A bird the Hawk's Shadow scared off flies back down near its home, quietly, as part of the same visit.
    // Nothing happens if it's no longer among the regulars (forgotten, or already back).
    public Bird? CallBack(string name, string speciesKey)
    {
        BirdSave? save = regulars.LastOrDefault(s => s.Name == name && Birds.SameKey(s.Type, speciesKey));
        if (save == null || Birds.Find(save.Type) is not { CanAppear: true }) return null;

        regulars.Remove(save);
        Bird bird = Bird.FromSave(save);
        bird.StartNewVisit(countVisit: false);
        bird.Quiet = true;
        bird.State = BirdState.Arriving;
        Vector3 home = bird.HasHome ? bird.Home : World.Instance.RandomGroundPointNearMiddle();
        FlyDownTo(bird, World.Instance.PullInside(home + new Vector3(Rng.Range(-2f, 2f), 0f, Rng.Range(-2f, 2f)), 2f));
        World.Instance.AddEntity(bird);
        return bird;
    }

    private static BirdSave PickByReturnWeight(List<BirdSave> away)
    {
        List<float> weights = away.Select(save => Traits.EffectsOf(save.Traits).ReturnWeight).ToList();
        float roll = Rng.Range(0f, weights.Sum());
        for (int i = 0; i < away.Count; i++)
        {
            roll -= weights[i];
            if (roll <= 0f) return away[i];
        }
        return away[^1];
    }

    public List<BirdSave> SaveRegulars() => new(regulars);

    public void RestoreRegulars(List<BirdSave> saved)
    {
        regulars.Clear();
        regulars.AddRange(saved);
    }

    // A rare species with a lure: comes only for it until seen, and always flies straight in.
    private static bool IsLured(Species species) => !species.Common && species.Lure != null;

    // The first bird of a rare species to enter the view unlocks its other tastes (see Birds.IsDiscovered).
    public void CheckRareSeen(ViewWindow view)
    {
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            Species species = bird.Species;
            if (Birds.IsDiscovered(species) || bird.State == BirdState.Leaving || !view.Contains(bird.Position)) continue;

            Birds.MarkSeen(species);
            EventLog.Add($"A {species.Name} has been spotted! Now that they know this place, {OtherSeedsText(species)}");
        }
    }

    // "corn may draw them in too." for a Frostcrest: the seeds other than its lure, or a plain line if there are none.
    private static string OtherSeedsText(Species species)
    {
        List<string> others = Seeds.All.Where(seed => seed != species.Lure && species.Eats(seed))
                                       .Select(seed => Seeds.Get(seed).Name.ToLowerInvariant()).ToList();
        if (others.Count == 0) return "they may come back now and then.";
        string list = others.Count == 1 ? others[0] : string.Join(", ", others.Take(others.Count - 1)) + " or " + others[^1];
        return $"{list} may draw them in too.";
    }

    // Saving (see SaveGame.cs): the name counters, so a loaded world never repeats a name.
    public Dictionary<string, int> SaveNameCounters() => new(nameCounters);

    public void RestoreNameCounters(Dictionary<string, int> counters)
    {
        nameCounters.Clear();
        watchedEmpty = 0f;
        foreach ((string key, int count) in counters) nameCounters[key] = count;
    }

    // Can return a Designer species only once it has a design to wear (Birds.Common checks).
    public static Species GetRandomBirdType()
    {
        List<Species> common = Birds.Common;
        return common[Rng.Next(common.Count)];
    }
}
