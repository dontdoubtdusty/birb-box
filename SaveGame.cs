using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BirbEngine;

// Keeps the terrarium between runs. There is one save file: it's written every couple of minutes and on quit,
// and read back when the game starts. "New world" in the Esc menu starts over.
//
// A garden is never lost to its file: see SafeFile (a file in use, a broken one, the copy before it) and KnownNames (a
// trait, seed or feeder this version doesn't know). LoadCheck.cs tests all of that; run it after any change here.
//
// The file is plain JSON next to the game (the project folder while developing, beside the .exe in a Release copy),
// so it can be opened and read. Everything saved goes into the plain "...Save" classes at the bottom of this file.
// Each game class turns itself into one (ToSave) and back (FromSave), since only it can reach its private parts.
public class SaveGame
{
    public const string FileName = "birbcube-save.json";
    private const float AutosaveInterval = 120f;    // seconds of real time
    private const int FormatVersion = 3;           // goes up if the file's layout changes in a way old saves can't follow

    public static string FilePath => Path.Combine(Assets.ProjectFolder ?? AppContext.BaseDirectory, FileName);

    private float autosaveTimer = AutosaveInterval;
    private bool warnedFailure = false;
    private readonly SafeFile file = new(FilePath);

    // What the player has to know about how the garden loaded (GameEngine.Run shows it), or null when all is well.
    public string? Notice { get; private set; }

    // Never writes the file (the wiki's pictures run a throwaway world; see WikiShots).
    public bool Off;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IncludeFields = true,                                                  // Vector2 and Vector3 keep X, Y, Z in fields
        Converters = { new JsonStringEnumConverter() },                         // "Emberwing" instead of 0
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,    // saves from before 4.79 have a sold scraper restocking at "Infinity"
    };

    // Counts down real time, paused or not, and saves when it runs out. The game doesn't wait for the file.
    public void Update(float dt, GameEngine engine)
    {
        WarnFailure();
        autosaveTimer -= dt;
        if (autosaveTimer > 0f) return;

        autosaveTimer = AutosaveInterval;
        StartWriting(engine);
    }

    // Saves now and waits until it is on the disk (on quit, and for a new world).
    public void Save(GameEngine engine)
    {
        StartWriting(engine);
        file.Finish();
        WarnFailure();
    }

    // Puts the save together (needs the game to stand still) and leaves the writing to the background.
    private void StartWriting(GameEngine engine)
    {
        if (Off) return;
        try { file.Write(SaveText(engine)); }
        catch (Exception e) { EventLog.Add($"The terrarium couldn't be saved: {e.Message}"); }
    }

    // Says once that saving doesn't work, until it works again.
    private void WarnFailure()
    {
        if (file.Failure is string why && !warnedFailure) EventLog.Add($"The terrarium couldn't be saved: {why}");
        warnedFailure = file.Failure != null;
    }

    // What Save writes, as text (chaos mode runs it mid-drag, as closing the window would).
    public string SaveText(GameEngine engine) => JsonSerializer.Serialize(Capture(engine), Options);

    // A file the garden needs that another program has open, or null. Asked before the game starts (Program.Main), since a
    // garden that can't be opened must not turn into a new one. Birds whose species or look is missing leave for good, so
    // those files count too.
    public static (string File, string Why)? InUse()
    {
        IEnumerable<string> files = new[] { FilePath };
        foreach (string folder in new[] { SpeciesFiles.Folder, BirbFiles.Folder })
        {
            if (Directory.Exists(folder)) files = files.Concat(Directory.GetFiles(folder, "*.json"));
        }
        foreach (string path in files)
        {
            try { SafeFile.ReadText(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (path, e.Message); }
        }
        return null;
    }

    // On start: the saved world if there is one, otherwise a fresh one. A save that is no good is kept under another name
    // and the one before it is used. Throws if the save is there but can't be opened: the game must stop then.
    public void LoadOrStartNew(GameEngine engine)
    {
        List<string> unknown = new();
        int format = 0;
        SafeFile.Found found = file.Load(text =>
        {
            unknown.Clear();
            SaveData data = KnownNames.Read<SaveData>(text, Options, unknown);
            Apply(data, engine);
            format = data.FormatVersion;
        });
        bool loaded = found is SafeFile.Found.File or SafeFile.Found.Previous;
        if (!loaded) StartNewWorld(engine);
        else EventLog.Add("The terrarium flickers back to life, just as you left it.");
        // A save from before 5.32 holds a smaller world (56x56) with a little stream: it loads as it was, and is offered the new land once
        if (loaded && format < 3) EventLog.Add("This garden is from a smaller land. Pick New world in the Esc menu for a wider one with a creek running through it (its birds and feathers stay behind with it).");

        List<string> notices = new();
        if (found == SafeFile.Found.Previous) notices.Add($"Your last save couldn't be read, so the garden is back to the save before it, usually a few minutes earlier. The one that couldn't be read is kept as {file.BrokenName}.");
        if (found == SafeFile.Found.Broken) notices.Add($"The old save couldn't be read ({file.Problem}), so a new garden was started. The old one is kept as {file.BrokenName}.");
        if (loaded && unknown.Count > 0) notices.Add($"Your save has names this version doesn't know ({string.Join(", ", unknown)}), so those things were left out. The save as it was is kept as {file.KeepAs("old")}.");
        foreach (string notice in notices) EventLog.Add(notice);
        Notice = notices.Count > 0 ? string.Join("\n\n", notices) : null;
    }

    // Everything back to how a first run starts: an empty SaveData is a brand-new world, then wild seed is scattered.
    // The world's random sequence starts from the seed (a tool run's --seed), or a fresh one.
    public void StartNewWorld(GameEngine engine, int? seed = null)
    {
        Rng.Start(seed ?? GameRandom.FreshSeed());
        TerrainSave terrain = Terrain.Roll(engine.World.HalfSize);    // a new world rolls fresh ground from the sequence
        ViewSave view = new() { Yaw = ViewWindow.NewWorldYaw };    // only here: a save from before the turn was saved keeps facing north
        Apply(new SaveData { Terrain = terrain, Random = Rng.ToSave(), View = view }, engine);
        engine.SeedStartingWorld();
    }

    // ---------------- GAME -> SAVE ----------------

    private static SaveData Capture(GameEngine engine)
    {
        engine.World.FlushChanges();    // so nothing waiting to be added is missed

        SaveData data = new()
        {
            FormatVersion = FormatVersion,
            GameVersion = GameEngine.Version,
            SavedAt = DateTime.Now,
            SimTime = engine.SimTime,
            Random = Rng.ToSave(),
            ClockDays = engine.Clock.Days,
            Weather = engine.Weather.ToSave(),
            Story = engine.Story.ToSave(),
            FeatherCounts = engine.Feathers.ToSave(),
            FrostcrestSeen = Birds.IsDiscovered(Species.Frostcrest),    // also in SeenSpecies; kept so older versions still read it
            SeenSpecies = Birds.SaveSeen(),
            VisitedStore = engine.Store.VisitedBefore,
            Keeper = engine.Store.Keeper.ToSave(),
            View = new ViewSave
            {
                Center = engine.View.Center,
                Zoom = engine.View.Zoom,
                Yaw = engine.View.Yaw,
                StoreYaw = engine.Store.Yaw,
            },
            BagSupply = new(engine.Bucket.BagSupply),
            Bucket = engine.Bucket.Bucket.ToSave(),
            NameCounters = engine.BirdSpawner.SaveNameCounters(),
            Regulars = engine.BirdSpawner.SaveRegulars(),
            BoughtFeeders = engine.Placer.Bought.ToList(),
            CarriedFeeder = engine.Placer.Carried?.ToSave(),
            Log = EventLog.Entries.ToList(),
            GroundWear = engine.Wear.ToSave(),
            Rocks = new(),
            Pool = Pool.Current?.ToSave(),
            Terrain = Terrain.ToSave(),
        };

        // Seed sitting in a feeder is saved with its feeder, and seed on a sprout's heads with its sprout.
        foreach (Entity entity in engine.World.Entities)
        {
            switch (entity)
            {
                case Bird bird: data.Birds.Add(bird.ToSave()); break;
                case Food food when food.Feeder == null && food.Plant == null: data.Seed.Add(food.ToSave()); break;
                case Sprout sprout: data.Sprouts.Add(sprout.ToSave()); break;
                case Feeder feeder: data.Feeders.Add(feeder.ToSave()); break;
                case Feather feather: data.LooseFeathers.Add(feather.ToSave()); break;
                case Rock rock: data.Rocks.Add(rock.ToSave()); break;
                // the pool is saved on its own, above
            }
        }
        return data;
    }

    // ---------------- SAVE -> GAME ----------------

    // Replaces the whole world and the player's things with what's in the save.
    private static void Apply(SaveData data, GameEngine engine)
    {
        World world = engine.World;
        world.Clear();
        Rng.Restore(data.Random);    // first: everything below may roll (a save from before 5.49 gets a fresh seed)
        Terrain.FromSave(data.Terrain, world.HalfSize);    // first: everything below stands on it (no terrain saved = flat ground)
        engine.SelectedBird = null;
        engine.SelectedFeeder = null;
        engine.HoveredBird = null;

        engine.SimTime = data.SimTime;
        // A new world starts at dawn on Day 1; a save from before days (it has birds) at mid-morning of Day 1
        if (data.ClockDays is double days) engine.Clock.Days = days;
        else engine.Clock.Reset(data.Birds.Count > 0 ? WorldClock.OldSaveStartHour : WorldClock.StartHour);
        engine.Clock.Refresh();                                         // before the birds load, so roosting birds stay roosting
        engine.Weather.Restore(data.Weather);                           // a new world, or a save from before 4.96, starts fair and dry
        engine.Story.Restore(data.Story);                               // a running event is dropped; a new world starts with a quiet stretch
        engine.Feathers.Restore(data.FeatherCounts, data.Feathers);    // a save from before tiers holds counts by species, which are summed into tiers
        Birds.RestoreSeen(data.FrostcrestSeen ? data.SeenSpecies.Append(Species.Frostcrest.Key) : data.SeenSpecies);
        engine.Store.VisitedBefore = data.VisitedStore;
        engine.Store.Keeper.Restore(data.Keeper);                      // after the clock, the seed and the species seen, which a new keeper is picked by

        engine.View.Zoom = Math.Clamp(data.View.Zoom, ViewWindow.ZoomLevels[0], ViewWindow.ZoomLevels[^1]);
        engine.View.JumpTo(data.View.Center);    // after the zoom, so the center is kept inside the world for it
        engine.View.Yaw = data.View.Yaw;
        engine.Store.Yaw = data.View.StoreYaw;

        // A bag missing from the save (a seed added since) starts with its usual supply.
        foreach (SeedType seed in Seeds.Bags)
        {
            engine.Bucket.BagSupply[seed] = data.BagSupply.TryGetValue(seed, out float left) ? left : Seeds.Get(seed).StartingSupply;
        }
        engine.Bucket.Bucket.Restore(data.Bucket);
        engine.BirdSpawner.RestoreNameCounters(data.NameCounters);
        int looks = 0;    // tubes saved before they had colors take them in turn
        int NextLook(FeederSave feeder) => feeder.Style == FeederStyle.Tube ? looks++ % FeederModel.TubeLooks : 0;
        engine.Placer.Restore(data.BoughtFeeders, data.CarriedFeeder != null ? Feeder.FromSave(data.CarriedFeeder, NextLook(data.CarriedFeeder)) : null);
        EventLog.Restore(data.Log);
        engine.BirdSpawner.RestoreRegulars(KeepKnownSpecies(data.Regulars, away: true));    // after the log, which it may add to
        engine.Wear.Restore(data.GroundWear, world.HalfSize);

        // The pool of a saved world goes in before anything stands on the ground: it levels the ground around itself (Terrain.FlattenAround).
        if (data.Pool != null) world.AddEntity(Pool.FromSave(data.Pool));
        world.FlushChanges();

        // Feeders go in first, so seed that was still falling can find the feeder below it.
        // A save from a bigger world can have things past the edge: they're pulled back inside (see PullInside).
        foreach (FeederSave feeder in data.Feeders) Feeder.FromSave(feeder, NextLook(feeder)).PlaceAt(world.PullInside(feeder.Position));
        world.FlushChanges();

        // Rocks and the pool next, so nothing else ends up inside them. A new world gets the pool first and then rocks
        // around it (clear of the feeders). A save from before rocks gets fresh rocks; one from before the pool (4.93)
        // gets a pool placed clear of its rocks, feeders and sprouts. The lush grass around them is worked out from where they are.
        if (data.Rocks != null) foreach (RockSave rock in data.Rocks) world.AddEntity(Rock.FromSave(rock));
        world.FlushChanges();
        if (data.Rocks == null && data.Pool == null) Pool.PlaceNew(world);
        if (data.Rocks == null) Rock.PlaceNew(world);
        if (data.Rocks != null && data.Pool == null) Pool.PlaceNew(world, avoid: data.Sprouts.Select(sprout => sprout.Position));
        engine.Wear.RebuildLush(world);

        // Sprouts, kept off the rocks and out of the water (their heads come in with them)
        foreach (SproutSave sprout in data.Sprouts)
        {
            sprout.Position = Obstacles.PushOut(world.PullInside(sprout.Position), Sprout.Reach, Sprout.Reach);
            Sprout.FromSave(sprout).AddToWorld(world);
        }

        // Seed lying on the ground is moved off any rock and out of the water; seed still falling rolls off or sinks by itself.
        foreach (FoodSave food in data.Seed)
        {
            food.Position = world.PullInside(food.Position);
            if (food.Position.Y <= Terrain.HeightAt(food.Position)) food.Position = Terrain.OnGround(Obstacles.PushOut(food.Position));
            world.AddEntity(Food.FromSave(food));
        }
        foreach (FeatherSave feather in data.LooseFeathers)
        {
            Species? species = Birds.Find(feather.Species);
            if (species == null) continue;    // its species' file is gone
            feather.Position = Obstacles.PushOut(world.PullInside(feather.Position), Feather.Radius, Feather.Radius);
            if (feather.Landed) feather.Position = Terrain.OnGround(feather.Position, Feather.RestHeight);
            world.AddEntity(Feather.FromSave(feather, species));
        }
        data.Birds.RemoveAll(save => save.Flock);    // a passing flock from before 5.95 has flown on
        foreach (BirdSave save in KeepKnownSpecies(data.Birds, away: false))
        {
            Bird bird = Bird.FromSave(save);
            BringBirdInside(bird, world);
            if (!bird.IsFlying) bird.Position = Terrain.OnGround(Pool.PushOut(bird.Position), bird.GroundY);    // a bird that was wading steps out onto the shore
            world.AddEntity(bird);
        }
        world.FlushChanges();
    }

    // Birds of a species that's gone (its file deleted or renamed), or that has no look left to wear, leave for good:
    // they're dropped, with one line in the log naming them. away: these are regulars, not birds in the cube.
    private static List<BirdSave> KeepKnownSpecies(List<BirdSave> saves, bool away)
    {
        List<BirdSave> gone = saves.Where(save => Birds.Find(save.Type) is not { CanAppear: true }).ToList();
        if (gone.Count > 0)
        {
            string names = string.Join(", ", gone.Select(save => save.Name));
            EventLog.Add(away ? $"{names} won't be back: their species is no longer in the cube."
                              : $"{names} flew off for good: their species is no longer in the cube.");
        }
        return saves.Except(gone).ToList();
    }

    // A bird from a bigger world that's now past the edge walks back in from just outside it, like a new arrival.
    // Flying arrivals land inside instead; leaving birds just carry on flying off.
    private static void BringBirdInside(Bird bird, World world)
    {
        if (bird.State == BirdState.Leaving) return;

        if (bird.State == BirdState.Arriving && bird.ArrivingByAir)
        {
            bird.FlightTarget = world.PullInside(bird.FlightTarget, 2f);
            return;
        }

        if (world.IsInside(bird.Position, -1f)) return;

        // Just outside the edge, on the side the bird was on, heading straight in.
        float edge = world.HalfSize + 2f;
        Vector3 start = new Vector3(Math.Clamp(bird.Position.X, -edge, edge), bird.StandY(Math.Clamp(bird.Position.X, -edge, edge), Math.Clamp(bird.Position.Z, -edge, edge)), Math.Clamp(bird.Position.Z, -edge, edge));
        Vector3 inward = Vector3.Normalize(new Vector3(-start.X, 0f, -start.Z));
        bird.Position = start;
        bird.FlightTarget = start + inward * 8f;
        bird.ArrivingByAir = false;
        bird.State = BirdState.Arriving;
    }
}

// ---------------- WHAT'S IN THE FILE ----------------
// Plain values only. Every field has a default, so a save from an older version still loads:
// anything it doesn't have yet just starts at the default.

public class SaveData
{
    public int FormatVersion { get; set; }
    public string GameVersion { get; set; } = "";
    public DateTime SavedAt { get; set; }

    // THE PLAYER
    public float SimTime { get; set; }
    public RandomSave? Random { get; set; }                           // the world's random sequence (Rng); null before 5.49 (a fresh seed)
    public TerrainSave? Terrain { get; set; }                         // the ground's seed and height; null before 5.23 (flat ground)
    public double? ClockDays { get; set; }                          // the world's calendar (WorldClock.Days); null before 4.92
    public WeatherSave? Weather { get; set; }                         // the rain, the clouds, the wet ground and its puddles; null before 4.96
    public StorySave? Story { get; set; }                             // the Storyteller's timers (not a running event); null before 5.22
    public List<int> FeatherCounts { get; set; } = new();              // how many of each tier's feather, in tier order, -1 for a tier never collected (FeatherPurse)
    public Dictionary<string, int> Feathers { get; set; } = new();    // old saves only: feathers by species key; no longer written (empty)
    public bool FrostcrestSeen { get; set; }                          // from before 4.99; now also in SeenSpecies
    public List<string> SeenSpecies { get; set; } = new();            // keys of rare species seen at least once (Birds.IsDiscovered)
    public bool VisitedStore { get; set; }
    public KeeperSave? Keeper { get; set; }                           // this season's shopkeeper; null before 5.68 (one is picked)
    public ViewSave View { get; set; } = new();
    public Dictionary<SeedType, float> BagSupply { get; set; } = new();
    public BucketSave Bucket { get; set; } = new();
    public List<FeederStyle> BoughtFeeders { get; set; } = new();    // bought, not yet handed over
    public FeederSave? CarriedFeeder { get; set; }                    // in hand, waiting to be set down

    // THE STORE AND THE LOG
    public Dictionary<string, int> NameCounters { get; set; } = new();    // by species key; kept for species that are gone, too
    public List<float> RestockTimers { get; set; } = new();          // no longer written (5.15: shelves change with the feathers held); older saves still have it
    public List<string> Log { get; set; } = new();

    // THE WORLD
    public List<BirdSave> Birds { get; set; } = new();
    public List<FoodSave> Seed { get; set; } = new();                 // piles on the dirt, or still falling
    public List<FeederSave> Feeders { get; set; } = new();
    public List<FeatherSave> LooseFeathers { get; set; } = new();
    public List<SproutSave> Sprouts { get; set; } = new();
    public string GroundWear { get; set; } = "";                      // worn grass, one byte per cell (GroundWear.ToSave)
    public List<RockSave>? Rocks { get; set; }                        // null in a new world or a save from before rocks: new ones are placed
    public PoolSave? Pool { get; set; }                               // null in a new world or a save from before the pool (4.93): one is placed
    public List<BirdSave> Regulars { get; set; } = new();             // birds away for now that may come back (BirdSpawner)
}

public class ViewSave
{
    public Vector2 Center { get; set; }
    public float Zoom { get; set; } = 1f;
    public float Yaw { get; set; }
    public float StoreYaw { get; set; }
}

public class KeeperSave
{
    public int Season { get; set; }              // WorldClock.SeasonNumber
    public string Species { get; set; } = "";    // the species key
    public int Look { get; set; }
    public string Name { get; set; } = "";
}

public class BucketSave
{
    public List<LayerSave> Layers { get; set; } = new();
    public Dictionary<SeedType, float> Mixed { get; set; } = new();
}

public class LayerSave
{
    public SeedType Seed { get; set; }
    public float Amount { get; set; }
}

public class BirdSave
{
    public string Type { get; set; } = "Emberwing";    // its species key ("Emberwing", "DuskDove"...); missing in very old saves
    public string Name { get; set; } = "";
    public int ShapeIndex { get; set; }              // which built-in look (used when ShapeFile is null)
    public string? ShapeFile { get; set; }           // the Birb Designer save it wears; null for a built-in look
    public Vector3 Position { get; set; }
    public float Speed { get; set; }
    public float Heading { get; set; }
    public float HopPhase { get; set; }
    public float Age { get; set; }
    public float Lifespan { get; set; }
    public float Hunger { get; set; }
    public BirdState State { get; set; } = BirdState.Wandering;    // also what a state this version doesn't know becomes
    public Vector3 FlightTarget { get; set; }
    public bool ArrivingByAir { get; set; }
    public float VoicePitch { get; set; } = 1f;
    public bool IsNamed { get; set; }
    public int Visits { get; set; } = 1;
    public bool HasHome { get; set; }
    public Vector3 Home { get; set; }
    public List<Trait>? Traits { get; set; }        // null in a save from before personalities: rolled on load
    public SeedType? FavoriteSeed { get; set; }
    public float Build { get; set; }                 // 0 in a save from before looks: rolled on load
    public float Shade { get; set; }
    public float Warmth { get; set; }
    public bool Roosting { get; set; }               // staying the night (Bird.Roosting)
    public bool NightAway { get; set; }              // a regular who flew off to sleep: comes back first when its hours come round
    public float? Thirst { get; set; }               // null in a save from before 5.10: rolled on load
    public float? Rest { get; set; }
    public bool Napping { get; set; }
    public List<string>? Records { get; set; }       // what it lived through (Bird.Records); null when none, or before 5.22
    public bool Flock { get; set; }                  // only in saves from before 5.95: one of a passing flock, left out on load
    public List<FeedingSpot>? Spots { get; set; }    // where it learned you feed it (Bird.Spots.cs); null when none, or before 5.47.0
}

public class FoodSave
{
    public Vector3 Position { get; set; }
    public Dictionary<SeedType, float> Contents { get; set; } = new();
    public float FallSpeed { get; set; }
    public float Age { get; set; }                         // only read from saves before layers (all layers this old)
    public List<SeedLayerSave>? Layers { get; set; }       // bottom first; null in a save from before layers
}

public class SeedLayerSave
{
    public SeedType Seed { get; set; }
    public float Amount { get; set; }
    public float Age { get; set; }
}

public class FeederSave
{
    public FeederStyle Style { get; set; }
    public int? Look { get; set; }                           // null in a save from before 5.77
    public Vector3 Position { get; set; }
    public Dictionary<SeedType, float>? Seed { get; set; }    // null when empty
}

public class RockSave
{
    public Vector3 Position { get; set; }
    public float Radius { get; set; }
    public float Height { get; set; }
    public int Look { get; set; }
}

public class WeatherSave
{
    public bool Raining { get; set; }
    public float Strength { get; set; } = 1f;
    public float HoursLeft { get; set; }
    public float Cloud { get; set; }
    public float Rain { get; set; }
    public float GroundWet { get; set; }
    public float? FairCover { get; set; }                  // the dry spell's cloudiness; null before 5.05
    public float? Cover { get; set; }                      // the drifting clouds' cover right now; null before 5.05
    public bool? Stormy { get; set; }                      // this rain spell is a thunderstorm; null before 5.29
    public float? Storm { get; set; }                      // how far the storm has built; null before 5.29
    public float? RainAway { get; set; }                   // rain still falling where it moved off; null before 5.30
    public float? RainFrontX { get; set; }                 // which way it moved off (world X, Z); null before 5.30
    public float? RainFrontZ { get; set; }
    public List<PuddleSave> Puddles { get; set; } = new();
}

// The Storyteller's pacing (see Storyteller.cs). A running event isn't saved.
public class StorySave
{
    public bool BigBeatNext { get; set; }
    public float NextBeatIn { get; set; }                               // sim seconds
    public Dictionary<string, float> Cooldowns { get; set; } = new();   // seconds left, by StoryCategory name
}

public class PuddleSave
{
    public Vector2 Spot { get; set; }
    public float Size { get; set; }
    public float Fill { get; set; }
}

public class PoolSave
{
    public List<LobeSave> Lobes { get; set; } = new();
    public List<LobeSave> Stream { get; set; } = new();    // the stream's points (Center = where, Radius = half-width); empty for none
}

public class LobeSave
{
    public Vector2 Center { get; set; }
    public float Radius { get; set; }
}

public class SproutSave
{
    public Vector3 Position { get; set; }
    public SeedType Seed { get; set; }
    public float Age { get; set; }
    public float Lifespan { get; set; }
    public int Look { get; set; }
    public float HeadSeed { get; set; }      // seed left on its heads
    public float ShedTimer { get; set; }
}

public class FeatherSave
{
    public Vector3 Position { get; set; }
    public Vector3 Velocity { get; set; }
    public float LifeLeft { get; set; }
    public float Waited { get; set; }            // seconds since it fell (older saves: 0)
    public bool Landed { get; set; }
    public float Heading { get; set; }
    public string Species { get; set; } = "";    // the species key
}
