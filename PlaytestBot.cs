using System.Numerics;
using Raylib_cs;
using BirbEngine;

// The playtest bot (--run playtest --seed <n> [--minutes 60], Playtest.bat; tools plan Phase 3, Stress Test persona).
// A throwaway world from the seed (never saved, no sound) played for a long stretch of sim time by a simple player:
// it powers the box on, keeps the bucket filled from the bags, pours runs of seed near the birds and tops up low
// feeders (a lure seed it bought goes in the bucket first), picks up feathers it can see and now and then jumps the view to one the world map shows, shops every two minutes (a feeder while it has fewer than three, else
// seed for its emptiest bag once one runs low, so it saves feathers otherwise), sets bought feeders down, looks around or follows a bird at 2x for a while, and opens
// the Designer now and then. It calls the game's own methods rather than moving the mouse (chaos mode, Phase 4,
// covers the mouse), so it shops without walking to the store, and a 60-minute run takes well under a minute.
// Birb Engine Bot does the bookkeeping: the rules below are checked after every step, and the report lists milestones,
// walls, resources every five minutes and what the bot did. The same seed and species give the same report apart
// from its second line. It cannot say whether the game is fun.
public static class PlaytestBot
{
    private const float DefaultMinutes = 60f;
    private const float RunSpeed = 4f, FollowSpeed = 2f;     // game speed while playing, and while following a bird
    private const float ShopEvery = 120f;                    // sim seconds between trips to the store
    private const float LookEvery = 60f;                     // between looking around or following a bird
    private const float FollowFor = 40f;
    private const float DesignerEvery = 900f;
    private const int DesignerSteps = 60;                    // steps the Designer stays open
    private const int WantFeeders = 3;
    private const float BagLow = 20f;                        // it buys seed only for a bag under this (a lure jar it has none of counts)
    private const float RefillBelow = 3f;                    // bucket seed under which it scoops from a bag
    private const float FeederLowShare = 0.3f;               // a feeder under this share of its capacity gets topped up
    private const int FewPiles = 3;                          // fewer piles than this in view and it pours
    private const float PileAmount = 0.8f;                   // seed per pile, a long hold
    private const float PileGap = 0.5f;                      // ground between piles in a run
    private const float MapCheckEvery = 30f;                 // sim seconds between glances at the map for feathers out of view

    private static GameEngine engine = null!;
    private static Bot bot = null!;
    private static Random choose = null!;                    // the bot's own choices, so they never shift the game's Rng
    private static readonly Queue<Vector3> pourLeft = new(); // piles still to drop in the pour under way
    private static readonly Dictionary<SeedType, float> runSeed = new();
    private static Vector3 runWeighted;
    private static double nextShop, nextLook, nextPour, nextDesigner, nextMapCheck, followUntil;
    private static readonly HashSet<Feather> feathersKnown = new();    // feathers seen falling, to count the ones that fade unpicked
    private static int feathersFell, feathersPicked, feathersFaded;
    private static int logSeen;
    private static readonly List<string> hawks = new();      // what each Hawk's Shadow did, for the report

    // Plays the run and fills the report.
    public static void Run(GameEngine e, ToolRun run)
    {
        engine = e;
        choose = new Random(run.Seed);
        float minutes = float.TryParse(run.Args.Value("--minutes"), out float m) && m > 0f ? m : DefaultMinutes;
        int steps = 0;
        // One step; the window's messages are read now and then so Windows does not call it frozen.
        void Step(float dt)
        {
            engine.ShotUpdate(dt);
            if (++steps % 60 == 0) Raylib.PollInputEvents();
        }

        Report report = run.Report;
        report.Line("World", $"species in the cube: {string.Join(", ", Birds.All.Select(s => s.Key))}");
        report.Line("World", $"terrain seed {Terrain.Seed}, played {minutes:0} sim minutes at {RunSpeed:0}x");

        engine.Projector.TurnOn();
        bool poweredOn = run.AdvanceUntil(() => engine.Projector.Ready, 20f, Step);
        report.Check("the box powers on", poweredOn);
        engine.SetSpeed(RunSpeed);

        bot = new Bot(run, Step, () => engine.SimTime);
        DeclareRules();
        DeclareMilestones();
        bot.Wall("no feather picked up", 300f);
        bot.Wall("no purchase", 600f);
        bot.Wall("no bird in the garden", 180f);
        DeclareResources();

        double start = engine.SimTime;
        nextShop = start + ShopEvery;
        nextLook = start + LookEvery;
        nextDesigner = start + DesignerEvery;
        nextMapCheck = start + MapCheckEvery;
        nextPour = start;
        logSeen = EventLog.Version;
        bot.Run(minutes * 60f, Decide);
        report.Line("Feathers", $"fell {feathersFell}, picked up {feathersPicked}, faded before anyone picked them up {feathersFaded}, still lying {feathersKnown.Count}");
        report.Line("Hawks", $"{hawks.Count} passed over");
        foreach (string hawk in hawks) report.Line("Hawks", hawk);
        bot.Finish();

        foreach (string line in SmokeTest.WorldLines(engine, engine.SimTime - start)) report.Line("World", line);
        report.Check("no errors", report.ErrorCount == 0, report.ErrorCount == 0 ? "" : $"{report.ErrorCount}, see Errors");
    }

    // ---------------- WHAT IT DOES ----------------

    // One decision, every half sim second: the first thing that needs doing gets done.
    private static void Decide()
    {
        ReadNewLogLines();
        CountFeathers();
        PickUpFeathers();
        if (World.Instance.GetAllEntities<Bird>().Count > 0) bot.Progress("no bird in the garden");

        if (pourLeft.Count > 0) { DropPile(); return; }
        if (engine.Placer.Carried != null) { SetFeederDown(); return; }
        if (bot.Now >= nextShop) { Shop(); nextShop = bot.Now + ShopEvery; return; }
        if (!BirbDesigner.Shelved && bot.Now >= nextDesigner) { VisitDesigner(); nextDesigner = bot.Now + DesignerEvery; return; }
        if (bot.Now >= nextMapCheck) { nextMapCheck = bot.Now + MapCheckEvery; if (GoToFeather()) return; }
        if (engine.FollowedBird != null && bot.Now >= followUntil) StopFollowing();
        if (bot.Now >= nextLook) { LookAround(); nextLook = bot.Now + LookEvery; return; }
        Feed();
    }

    // Notes feathers that have fallen since the last step, and those gone without being picked up (faded).
    private static void CountFeathers()
    {
        IReadOnlyList<Feather> now = World.Instance.GetAllEntities<Feather>();
        foreach (Feather feather in now)
        {
            if (feathersKnown.Add(feather)) feathersFell++;
        }
        feathersFaded += feathersKnown.RemoveWhere(feather => !now.Contains(feather));
    }

    // Jumps the view to the nearest feather out of view, as a player clicking its diamond on the world map. False if none.
    private static bool GoToFeather()
    {
        Vector2 here = engine.View.Center;
        Feather? far = World.Instance.GetAllEntities<Feather>()
            .Where(feather => !engine.View.Contains(feather.Position))
            .OrderBy(feather => Vector2.Distance(here, MathEx.Flat(feather.Position)))
            .FirstOrDefault();
        if (far == null) return false;
        if (engine.FollowedBird != null) StopFollowing();
        engine.View.JumpTo(MathEx.Flat(far.Position));
        bot.Count("jump to a feather on the map");
        return true;
    }

    // Picks up every feather inside the cube's view, as a player clicking the ones they see.
    private static void PickUpFeathers()
    {
        foreach (Feather feather in World.Instance.GetAllEntities<Feather>().ToList())
        {
            if (!engine.View.Contains(feather.Position)) continue;
            feather.Collect();
            feathersKnown.Remove(feather);
            feathersPicked++;
            bot.Count("pick up a feather");
            bot.Progress("no feather picked up");
        }
    }

    // Keeps the bucket filled, tops up a low feeder, or pours a run of seed near the birds when little is in view.
    private static void Feed()
    {
        SeedBucket bucket = engine.Bucket.Bucket;
        if (bucket.Total < RefillBelow)
        {
            // A lure seed it has bought goes in first, as a player buys it to pour it; else the fullest bag.
            HashSet<SeedType> lures = Birds.All.Where(species => species.Lure != null).Select(species => species.Lure!.Value).ToHashSet();
            SeedType? fullest = engine.Bucket.BagSupply.Where(b => b.Value > 0.01f).OrderByDescending(b => lures.Contains(b.Key)).ThenByDescending(b => b.Value).Select(b => (SeedType?)b.Key).FirstOrDefault();
            if (fullest == null) return;
            engine.Bucket.PourFromBag(fullest.Value, SeedBucket.Capacity);
            bot.Count("fill the bucket from a bag");
            return;
        }
        if (bot.Now < nextPour) return;

        Feeder? low = World.Instance.GetAllEntities<Feeder>().Where(f => f.Held < f.Info.Capacity * FeederLowShare).OrderBy(f => f.Held).FirstOrDefault();
        if (low != null)
        {
            engine.View.JumpTo(MathEx.Flat(low.Position));
            for (int i = 0; i < 3; i++) pourLeft.Enqueue(low.Position);
            bot.Count("top up a feeder");
        }
        else
        {
            int pilesInView = World.Instance.GetAllEntities<Food>().Count(f => engine.View.Contains(f.Position));
            if (pilesInView >= FewPiles) return;
            Vector2? spot = ClearSpot(engine.View.Center, 3f, 1f);
            if (spot == null) return;
            float angle = (float)(choose.NextDouble() * MathF.Tau);
            Vector2 along = new(MathF.Cos(angle) * PileGap, MathF.Sin(angle) * PileGap);
            int piles = choose.Next(2, 8);
            for (int i = 0; i < piles; i++) pourLeft.Enqueue(new Vector3(spot.Value.X + along.X * i, 0f, spot.Value.Y + along.Y * i));
            bot.Count(piles >= 3 ? "pour a long run" : "pour a short run");
        }
        nextPour = bot.Now + 15 + choose.Next(0, 25);
    }

    // Drops the next pile of the pour under way from the bucket's lip, as holding the right button does; the last
    // one ends the pour, which hands it to the spawner like letting go (a good pour can draw a bird in).
    private static void DropPile()
    {
        Vector3 spot = pourLeft.Dequeue();
        SeedBucket bucket = engine.Bucket.Bucket;
        if (!bucket.IsEmpty && engine.FoodSpawner.HasRoom)
        {
            Dictionary<SeedType, float> scoop = bucket.Take(PileAmount);
            engine.FoodSpawner.ThrowFood(spot, Pouring.DropHeight(engine.View, spot), scoop);
            foreach ((SeedType seed, float amount) in scoop)
            {
                runSeed[seed] = runSeed.GetValueOrDefault(seed) + amount;
                runWeighted += spot * amount;
            }
        }
        if (pourLeft.Count > 0) return;
        float total = runSeed.Values.Sum();
        if (total > 0f) BirdSpawner.Instance.PourFinished(runWeighted / total, new Dictionary<SeedType, float>(runSeed));
        runSeed.Clear();
        runWeighted = Vector3.Zero;
    }

    // Sets the bought feeder down on clear ground near the middle of the view.
    private static void SetFeederDown()
    {
        Feeder carried = engine.Placer.Carried!;
        for (int tries = 0; tries < 8; tries++)
        {
            Vector2? spot = ClearSpot(engine.View.Center, 4f, carried.Info.FootRadius + 1f);
            if (spot == null) continue;
            if (engine.Placer.TryPlace(Terrain.OnGround(new Vector3(spot.Value.X, 0f, spot.Value.Y))))
            {
                bot.Count("set a feeder down");
                bot.Reach("first feeder set down");
                return;
            }
        }
        LookAround();    // nowhere here; try another part of the garden next time
    }

    // Buys one thing: a feeder while it has fewer than WantFeeders, else seed for its emptiest bag (a sack if it can
    // pay for one). Looks along every page of the shelves, then leaves them on the first.
    private static void Shop()
    {
        SeedStore store = engine.Store;
        int feeders = World.Instance.GetAllEntities<Feeder>().Count + engine.Placer.Bought.Count() + (engine.Placer.Carried != null ? 1 : 0);
        List<(int Page, string Key, ShelfItem Item)> shelf = new();
        while (store.Page > 0) store.TurnPage(-1);
        for (int page = 0; page < store.PageCount; page++)
        {
            if (page > 0) store.TurnPage(1);
            foreach (ShelfItem item in store.Stock)
            {
                if (item.OnShelf && !item.IsControl && CanPay(item)) shelf.Add((page, item.Key, item));
            }
        }

        (int Page, string Key, ShelfItem Item)? pick = null;
        if (feeders < WantFeeders) pick = shelf.Where(s => s.Item.IsFeeder).OrderBy(s => s.Item.Price).Cast<(int, string, ShelfItem)?>().FirstOrDefault();
        pick ??= shelf.Where(s => !s.Item.IsFeeder && engine.Bucket.BagSupply.GetValueOrDefault(s.Item.Seed) < BagLow)
            .OrderBy(s => engine.Bucket.BagSupply.GetValueOrDefault(s.Item.Seed))
            .ThenByDescending(s => s.Item.IsSack)
            .Cast<(int, string, ShelfItem)?>().FirstOrDefault();

        if (pick != null)
        {
            while (store.Page > pick.Value.Page) store.TurnPage(-1);
            while (store.Page < pick.Value.Page) store.TurnPage(1);
            ShelfItem? item = store.Stock.Find(i => i.Key == pick.Value.Key);
            if (item != null && store.TryBuy(item))
            {
                bot.Count(item.IsFeeder ? "buy a feeder" : "buy seed");
                bot.Reach("first purchase");
                bot.Progress("no purchase");
            }
        }
        else
        {
            bot.Count("shop with nothing it could pay for");
        }
        while (store.Page > 0) store.TurnPage(-1);
    }

    // True when the purse holds enough of the right feathers.
    private static bool CanPay(ShelfItem item) => item.PaidWith != null
        ? engine.Feathers.CountOf(item.PaidWith) >= item.Price
        : engine.Feathers.Total >= item.Price;

    // Turns to the birds: half the time it follows one at 2x for a while, else it centres the view on the crowd.
    private static void LookAround()
    {
        List<Bird> birds = World.Instance.GetAllEntities<Bird>().Where(b => !b.FlockMember).ToList();
        if (birds.Count == 0) return;
        if (choose.Next(2) == 0)
        {
            engine.FollowedBird = birds[choose.Next(birds.Count)];
            engine.SetSpeed(FollowSpeed);
            followUntil = bot.Now + FollowFor;
            bot.Count("follow a bird");
            bot.Count("change speed");
        }
        else
        {
            Vector3 middle = birds.Aggregate(Vector3.Zero, (sum, b) => sum + b.Position) / birds.Count;
            engine.View.JumpTo(MathEx.Flat(middle));
            bot.Count("look at the crowd");
        }
    }

    // Stops following and goes back to the playing speed.
    private static void StopFollowing()
    {
        engine.FollowedBird = null;
        engine.SetSpeed(RunSpeed);
        bot.Count("change speed");
    }

    // Opens the Designer (which pauses the garden), leaves it open a moment, and closes it.
    private static void VisitDesigner()
    {
        engine.Designer.Open(engine);
        bot.Steps(DesignerSteps);
        engine.Designer.Close(engine);
        bot.Count("open the Designer");
    }

    // A spot within reach of the middle with no water within the margin and no rock under it, or null.
    private static Vector2? ClearSpot(Vector2 middle, float reach, float margin)
    {
        for (int i = 0; i < 16; i++)
        {
            float angle = (float)(choose.NextDouble() * MathF.Tau), r = (float)(choose.NextDouble() * reach);
            Vector3 p = new(middle.X + MathF.Cos(angle) * r, 0f, middle.Y + MathF.Sin(angle) * r);
            if (!Pool.IsWater(p, margin) && Rock.At(p, margin) == null && engine.View.Contains(p, -0.5f)) return MathEx.Flat(p);
        }
        return null;
    }

    // ---------------- WHAT IT WATCHES ----------------

    // Rules that must hold after every step (GameRules.cs, shared with chaos mode).
    private static void DeclareRules()
    {
        foreach ((string name, Func<string?> broken) in GameRules.All(engine)) bot.Rule(name, broken);
    }

    // Milestones in the order a player would hope to meet them.
    private static void DeclareMilestones()
    {
        double firstDay = engine.Clock.Days;
        bot.Milestone("first bird arrives", () => World.Instance.GetAllEntities<Bird>().Count > 0);
        bot.Milestone("first feather picked up", () => engine.Feathers.CollectedCount > 0);
        bot.Milestone("first purchase");
        bot.Milestone("first feeder set down");
        bot.Milestone("5 birds at once", () => World.Instance.GetAllEntities<Bird>().Count >= 5);
        bot.Milestone("10 birds at once", () => World.Instance.GetAllEntities<Bird>().Count >= 10);
        bot.Milestone("a bird comes in for a good pour");
        bot.Milestone("a regular comes back");
        bot.Milestone("a regular flies straight to its spot");
        bot.Milestone("a sprout comes up", () => World.Instance.GetAllEntities<Sprout>().Count > 0);
        bot.Milestone("a whole day passes", () => engine.Clock.Days >= firstDay + 1.0);
        bot.Milestone("a rare species is spotted");
        foreach (FeatherTier tier in FeatherTiers.All) bot.Milestone($"first {tier.FeatherName}", () => engine.Feathers.Has(tier));
        foreach (Species species in Birds.All) bot.Milestone($"first {species.Name}", () => World.Instance.GetAllEntities<Bird>().Any(b => b.Species == species));
    }

    // Milestones the game only says in its log.
    private static void ReadNewLogLines()
    {
        int fresh = Math.Min(EventLog.Version - logSeen, EventLog.Entries.Count);
        logSeen = EventLog.Version;
        for (int i = EventLog.Entries.Count - fresh; i < EventLog.Entries.Count; i++)
        {
            string line = EventLog.Entries[i];
            if (line.Contains("by your pour")) bot.Reach("a bird comes in for a good pour");
            if (line.Contains(" is back")) bot.Reach("a regular comes back");
            if (line.Contains("flew straight to")) bot.Reach("a regular flies straight to its spot");
            if (line.Contains("has been spotted")) bot.Reach("a rare species is spotted");
            if (line.Contains("A hawk's shadow passed over")) hawks.Add($"{TimeSpan.FromSeconds(bot.Now):h\\:mm\\:ss}  {line} {StayingBirds()} birds still about.");
        }
    }

    // Garden birds that are not on their way out and not part of a passing flock.
    private static int StayingBirds() => World.Instance.GetAllEntities<Bird>().Count(b => !b.FlockMember && b.State != BirdState.Leaving);

    // The columns of the Resources table, sampled every five sim minutes.
    private static void DeclareResources()
    {
        bot.Resource("birds", () => World.Instance.GetAllEntities<Bird>().Count);
        bot.Resource("regulars", () => World.Instance.GetAllEntities<Bird>().Count(b => b.Visits >= 2));
        bot.Resource("species", () => World.Instance.GetAllEntities<Bird>().Select(b => b.Species).Distinct().Count());
        bot.Resource("feathers", () => engine.Feathers.Total);
        bot.Resource("bag seed", () => Math.Round(engine.Bucket.BagSupply.Values.Sum()));
        bot.Resource("bucket", () => Math.Round(engine.Bucket.Bucket.Total));
        bot.Resource("piles", () => World.Instance.GetAllEntities<Food>().Count);
        bot.Resource("feeders", () => World.Instance.GetAllEntities<Feeder>().Count);
        bot.Resource("sprouts", () => World.Instance.GetAllEntities<Sprout>().Count);
    }
}
