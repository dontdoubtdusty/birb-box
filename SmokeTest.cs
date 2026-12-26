using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using BirbEngine;

// The smoke test (BirbCube.exe --run smoke --seed <n>): a fresh world from the seed, the box powered on, then five
// sim minutes left to run on its own, checked every sim second. It is a quick "does the game still run" check
// after a change, not a test of any one feature. The report (Reports\smoke\last.txt beside the exe) lists the
// checks, what the world looked like at the end, and any errors; the same seed gives the same report apart from
// its second line, as long as the same species are in the cube (species files are the player's own, so the
// installed copy and the dev build can differ). Never saved, no sound. The window shows while it runs; its input is
// scripted (Birb Engine Input), so touching the mouse or keyboard does not change the run.
public static class SmokeTest
{
    private const float Minutes = 5f;              // sim time run after the box is up
    private const float PowerOnLimit = 20f;        // sim seconds the box gets to power on
    private const float FirstBirdLimit = 30f;      // sim seconds after that before a bird must have come into the opening view
    private const float CheckEvery = 1f;           // sim seconds between checks of the whole world

    // Runs the test and fills the report.
    public static void Run(GameEngine engine, ToolRun run)
    {
        int steps = 0;
        // One sim step; the window's messages are read now and then so Windows does not call it frozen.
        void Step(float dt)
        {
            engine.ShotUpdate(dt);
            if (++steps % 60 == 0) Raylib.PollInputEvents();
        }

        Input.SetMousePosition(Raylib.GetScreenWidth() / 2, 4);    // over the cabin wall, away from every control
        Report report = run.Report;
        // Species files count too: the same seed gives the same run only with the same species in the cube.
        report.Line("World", $"species in the cube: {string.Join(", ", Birds.All.Select(s => s.Key))}");
        report.Line("World", $"terrain seed {Terrain.Seed}, {World.Instance.GetAllEntities<Food>().Count} piles of wild seed at the start");

        float facing = engine.View.Yaw;    // as it opens, before anything turns it
        engine.Projector.TurnOn();
        bool poweredOn = run.AdvanceUntil(() => engine.Projector.Ready, PowerOnLimit, Step);
        report.Check("the box powers on", poweredOn, poweredOn ? "" : $"not up after {PowerOnLimit} s");

        string keeper = engine.Store.Keeper.Name;
        HashSet<Bird> arrived = new();
        int mostAtOnce = 0, badPositions = 0;
        string firstBad = "";
        double boxOn = run.SimSeconds;
        double? firstSeen = null;
        bool dryMiddle = Pool.Distance(new Vector3(engine.View.Center.X, 0f, engine.View.Center.Y)) >= 0f;
        double end = run.SimSeconds + Minutes * 60f;
        while (run.SimSeconds < end)
        {
            run.Advance(CheckEvery, Step);
            IReadOnlyList<Bird> birds = World.Instance.GetAllEntities<Bird>();
            foreach (Bird bird in birds) arrived.Add(bird);
            if (birds.Any(bird => engine.View.Contains(bird.Position))) firstSeen ??= run.SimSeconds - boxOn;
            mostAtOnce = Math.Max(mostAtOnce, birds.Count);
            foreach (Entity entity in World.Instance.Entities)
            {
                if (IsFinite(entity.Position)) continue;
                if (badPositions++ == 0) firstBad = $"{entity.GetType().Name} at {run.SimSeconds:0} s";
            }
        }

        report.Check("birds arrived", arrived.Count > 0, $"{arrived.Count} in {Minutes:0} minutes, {mostAtOnce} at once at most");
        report.Check("the opening view's middle is dry", dryMiddle);
        report.Check("a new world faces south", facing == ViewWindow.NewWorldYaw, $"turned {facing * Raylib.RAD2DEG:0} degrees");
        report.Check($"a bird in the opening view within {FirstBirdLimit:0} s", firstSeen <= FirstBirdLimit, firstSeen is double seen ? $"{seen:0} s after the box was up" : $"none in {Minutes:0} minutes");
        report.Check("no positions that are not numbers", badPositions == 0, badPositions == 0 ? "" : $"{badPositions} found, first a {firstBad}");
        List<string> brokenLinks = Glossary.BrokenLinks();
        report.Check("every tip link leads to a tip", brokenLinks.Count == 0, string.Join(", ", brokenLinks));
        report.Check("no errors", report.ErrorCount == 0, report.ErrorCount == 0 ? "" : $"{report.ErrorCount}, see Errors");

        foreach (string line in WorldLines(engine, run.SimSeconds)) report.Line("World", line);
        CheckWindfall(engine, run, Step);
        CheckFarSeed(run, Step);
        CheckGlance(engine, run, Step);
        CheckLurePrice(report);
        CheckPlanets(run);
        CheckPowerOff(engine, run, Step);
        CheckKeeper(engine, run, keeper, Step);    // last: it jumps to the next season
    }

    // Off means off: a minute with the box switched off moves nothing in the garden and no time passes there; switched
    // on again, it goes on from the same moment.
    private static void CheckPowerOff(GameEngine engine, ToolRun run, Action<float> step)
    {
        const float OffSeconds = 60f;
        string Garden() => string.Join(";", World.Instance.Entities.Select(e => $"{e.EntityID} {e.Position} {(e as Bird)?.Heading}"));
        engine.Projector.Toggle();
        float stopped = engine.SimTime;
        double hour = engine.Clock.Days;
        string garden = Garden();
        run.Advance(OffSeconds, step);
        bool still = engine.SimTime == stopped && engine.Clock.Days == hour && Garden() == garden;
        run.Report.Check("the garden stands still while the box is off", still, $"{engine.SimTime - stopped:0.0} s of garden time passed in {OffSeconds:0} s");
        run.Report.Check("the garden is silent while the box is off", Sounds.GardenLevel < 0.001f, $"level {Sounds.GardenLevel:0.000}");

        engine.Projector.TurnOn();
        run.AdvanceUntil(() => engine.Projector.Ready, PowerOnLimit, step);
        run.Advance(5f, step);
        run.Report.Check("it goes on when switched on again", engine.SimTime > stopped && engine.SimTime < stopped + OffSeconds, $"{engine.SimTime - stopped:0.0} s later");
    }

    // A windfall's seed is wild: nothing it drops counts as poured by the player (nobody pours in this run).
    private static void CheckWindfall(GameEngine engine, ToolRun run, Action<float> step)
    {
        engine.Story.Fire("windfall");
        bool fired = engine.Story.Running is Windfall;
        int fell = 0, poured = 0;
        for (int i = 0; i < 60; i++)    // looked at often, so each pile is seen in the air
        {
            run.Advance(0.1f, step);
            IReadOnlyList<Food> foods = World.Instance.GetAllEntities<Food>();
            fell = Math.Max(fell, foods.Count(food => !food.IsLanded));
            poured = Math.Max(poured, foods.Count(food => food.IsPoured));
        }
        run.Report.Check("a windfall is wild seed, not poured", fired && fell > 0 && poured == 0, $"{poured} piles counted as poured");
    }

    // A hungry bird with the only seed far across the garden gets to it and eats, instead of starving at home.
    private static void CheckFarSeed(ToolRun run, Action<float> step)
    {
        const float Limit = 40f;    // seconds; a bird left without food goes after more than this
        World world = World.Instance;
        FoodSpawner.ClearGroundSeed();
        bool Clear(Vector3 at) => !Pool.IsWater(at, 1f) && Rock.At(at, 1f) == null;
        Vector3 Dry(float x, float z)
        {
            Vector3 at = new(x, 0f, z);
            while (!Clear(at) && at.X < world.HalfSize - 6f) at.X += 1f;
            return Terrain.OnGround(at);
        }

        Vector3 start = Dry(-26f, -26f), far = Dry(4f, 22f);
        Bird bird = new(Species.Emberwing, "Far-off bird") { Quiet = true, State = BirdState.Wandering };
        bird.Position = new Vector3(start.X, bird.StandY(start.X, start.Z), start.Z);
        bird.SetHome(start);
        bird.ArriveHungry();
        world.AddEntity(bird);
        world.AddEntity(new Food(far, new() { [bird.FavoriteSeed] = 20f }));
        bool ate = run.AdvanceUntil(() => bird.State == BirdState.Eating && MathEx.FlatDistance(bird.Position, far) < 3f, Limit, step);
        run.Report.Check("a hungry bird flies to seed far off", ate, $"{MathEx.FlatDistance(start, far):0} away, {(ate ? "eating" : $"still {MathEx.FlatDistance(bird.Position, far):0} off")} within {Limit:0} s");
    }

    // Birds that aren't hungry turn toward seed poured near them, and leave it be.
    private static void CheckGlance(GameEngine engine, ToolRun run, Action<float> step)
    {
        World world = World.Instance;
        Vector3 spot = Terrain.OnGround(new Vector3(-20f, 0f, 20f));
        while ((Pool.IsWater(spot, 4f) || Rock.At(spot, 4f) != null) && spot.X < world.HalfSize - 6f) spot = Terrain.OnGround(spot with { X = spot.X + 1f });
        List<Bird> full = new();
        for (int i = 0; i < 3; i++)
        {
            Vector3 at = spot + 3f * new Vector3(MathF.Sin(i * 2.1f), 0f, MathF.Cos(i * 2.1f));
            Bird bird = new(Species.Emberwing, $"Full bird {i + 1}") { Quiet = true, State = BirdState.Wandering, Heading = i * 2.1f };    // facing away
            bird.Position = new Vector3(at.X, bird.StandY(at.X, at.Z), at.Z);
            bird.EatUp();
            world.AddEntity(bird);
            full.Add(bird);
        }
        world.FlushChanges();
        engine.FoodSpawner.ThrowFood(spot, spot.Y + 1f, new() { [SeedType.Corn] = 1f });

        HashSet<Bird> looked = new();
        bool ate = false;
        for (int i = 0; i < 40; i++)
        {
            run.Advance(0.1f, step);
            foreach (Bird bird in full)
            {
                Vector2 to = Vector2.Normalize(MathEx.Flat(spot) - MathEx.Flat(bird.Position));
                if (Vector2.Dot(to, new Vector2(MathF.Sin(bird.Heading), MathF.Cos(bird.Heading))) > 0.95f && bird.Pose == BirdPose.LookAround) looked.Add(bird);
                ate |= bird.State == BirdState.Eating;
            }
        }
        run.Report.Check("birds that aren't hungry look at a pour", looked.Count >= 2 && !ate, $"{looked.Count} of {full.Count} looked{(ate ? ", and one ate" : "")}");
    }

    // Paying the lure's price with a mix takes exactly what it costs, change included.
    private static void CheckLurePrice(Report report)
    {
        FeatherTier common = FeatherTiers.All[0], uncommon = FeatherTiers.All[1];
        int price = ShelfItem.LureCratePrice, rate = FeatherPurse.TierStep;

        FeatherPurse mixed = new();
        mixed.Add(common, 1);
        mixed.Add(uncommon, price / rate);
        bool paid = mixed.TrySpendWorth(price);
        report.Check("a mix pays the lure's price exactly", paid && mixed.Worth == 1, $"{mixed.Worth} left of {price + 1}");
    }

    // Many game starts in a row: never the same kind of planet twice running, every one turns up, and none covers the floating title.
    private static void CheckPlanets(ToolRun run)
    {
        const int Starts = 2000;
        Random random = new(run.Seed);
        HashSet<string> seen = new();
        string? last = null;
        PlanetKind? lastKind = null;
        int repeats = 0, covering = 0, all = PlanetLook.ColorSets.Sum(sets => sets.Length);
        for (int i = 0; i < Starts; i++)
        {
            PlanetLook look = PlanetLook.RollNew(random, last);
            if (look.Kind == lastKind) repeats++;
            lastKind = look.Kind;
            if (look.HitsTitle()) covering++;
            seen.Add(last = look.Colors.Name);
        }
        run.Report.Check("every start brings another kind of planet, clear of the title", repeats == 0 && covering == 0 && seen.Count == all, $"{repeats} repeats, {covering} over the title, {seen.Count} of {all} seen in {Starts} starts");
    }

    // The shopkeeper stays for the season, comes back from the save file's text, and hands over when the season turns.
    private static void CheckKeeper(GameEngine engine, ToolRun run, string atStart, Action<float> step)
    {
        Shopkeeper keeper = engine.Store.Keeper;
        run.Report.Check("the shopkeeper stays for the season", keeper.Name == atStart, $"{atStart}, then {keeper.Name}");

        using JsonDocument saved = JsonDocument.Parse(engine.Saves.SaveText(engine));
        Shopkeeper loaded = new();
        loaded.Restore(saved.RootElement.GetProperty(nameof(SaveData.Keeper)).Deserialize<KeeperSave>());
        run.Report.Check("the save brings the same shopkeeper back", loaded.Name == keeper.Name && loaded.Type == keeper.Type, loaded.Name);

        engine.Clock.NextSeason();
        run.Advance(1f, step);
        run.Report.Check("a new season brings a new shopkeeper", keeper.Name != atStart, keeper.Name);
        loaded.Update(0.01f, null);
        run.Report.Check("a save from last season brings the same new one", loaded.Name == keeper.Name, loaded.Name);
    }

    // What the world looks like now, so two runs can be compared line by line (the replay uses these too).
    public static List<string> WorldLines(GameEngine engine, double simSeconds)
    {
        IReadOnlyList<Bird> now = World.Instance.GetAllEntities<Bird>();
        Vector3 sum = now.Aggregate(Vector3.Zero, (total, b) => total + b.Position);
        return new()
        {
            $"after {simSeconds:0} sim seconds: day {engine.Clock.Days:0.000}, {now.Count} birds, {World.Instance.Entities.Count} things in all",
            $"birds by species: {string.Join(", ", now.GroupBy(b => b.Species.Key).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))}",
            $"seed piles {World.Instance.GetAllEntities<Food>().Count}, loose feathers {World.Instance.GetAllEntities<Feather>().Count}, sprouts {World.Instance.GetAllEntities<Sprout>().Count}",
            $"rain {engine.Weather.Rain:0.00}, cloud {engine.Weather.Cloud:0.00}",
            $"birds' positions add up to ({sum.X:0.000}, {sum.Y:0.000}, {sum.Z:0.000})",    // changes if any bird moved differently
        };
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
