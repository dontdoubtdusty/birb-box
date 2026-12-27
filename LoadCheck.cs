using System.Diagnostics;
using System.Text.Json.Nodes;
using BirbEngine;

// The load check (BirbCube.exe --run load-check --seed <n> [--save <file>]): what must never happen is a good garden
// replaced by a fresh one. It makes a garden, saves it, then does to the file what happens to files in real life
// (another program has it open, it is cut short, it holds a name this version doesn't know) and loads it again each time.
// Everything is written in a sandbox folder beside the report, never in the player's own files.
// --save <file>: start from a copy of this save, with at least one bird in it, instead of a made-up garden (the file
// itself is only read).
// The report also says how long an autosave holds up the game. Run it after any change to saving or loading.
public static class LoadCheck
{
    private const int LockMs = 150;            // how long another program has the file, when it lets go in time
    private const int TimedSaves = 60;

    private static GameEngine engine = null!;
    private static Report report = null!;
    private static string garden = "";         // the good save's text
    private static string gardenIs = "";       // and what it looks like once loaded (Describe)

    // Runs every case and fills the report.
    public static void Run(GameEngine game, ToolRun run)
    {
        engine = game;
        report = run.Report;
        garden = MakeGarden(run);

        Start(garden);
        Load();
        gardenIs = Describe();
        report.Line("World", $"the garden: {gardenIs}, {garden.Length / 1024} KB{(run.Args.Value("--save") is string from ? $", from {Path.GetFileName(from)}" : "")}");

        Case("locked", Locked);
        Case("broken", Broken);
        Case("unknown names", UnknownNames);
        Case("settings", SettingsFile);
        Case("species files", Species);
        Case("radio stations", Stations);
        Case("timing", Timing);
        report.Check("no errors", report.ErrorCount == 0, report.ErrorCount == 0 ? "" : $"{report.ErrorCount}, see Errors");
    }

    // One group of checks; an error in it is a failure, and the next group still runs.
    private static void Case(string name, Action checks)
    {
        try { checks(); }
        catch (Exception e)
        {
            report.Error(e, 0);
            report.Check($"{name}: ran to the end", false, e.Message);
        }
    }

    // ---------------- THE CASES ----------------

    private static void Locked()
    {
        Start(garden);
        SaveGame? going;
        using (Lock(SaveGame.FilePath)) going = LoadLocked();
        going?.Save(engine);    // if the game went on, this is its next autosave
        report.Check("a save that stays locked is left as it was", File.ReadAllText(SaveGame.FilePath) == garden, "after the next save");

        Start(garden);
        Task held = LockFor(SaveGame.FilePath);
        Load();
        held.Wait();
        Same("a save locked for a moment loads");

        SaveGame saves = Load();
        held = LockFor(SaveGame.FilePath);
        DateTime before = File.GetLastWriteTimeUtc(SaveGame.FilePath);
        saves.Save(engine);
        held.Wait();
        report.Check("a save locked for a moment is still written", File.GetLastWriteTimeUtc(SaveGame.FilePath) > before);
    }

    private static void Broken()
    {
        // Cut short, with a good save made before it
        Start(garden);
        SaveGame saves = Load();
        saves.Save(engine);
        saves.Save(engine);
        string first = garden[..(garden.Length / 2)];
        File.WriteAllText(SaveGame.FilePath, first);
        saves = Load();
        Same("a broken save goes back to the one before it");
        report.Check("the player is told", LogSays("couldn't be read"));

        // Broken again, twice in a row and in another way: every broken file is kept, and the good copy is never lost
        saves.Save(engine);
        string second = new('\0', 5000);
        File.WriteAllText(SaveGame.FilePath, second);
        saves = Load();
        saves.Save(engine);
        Same("and again the next time");
        report.Check("both broken saves are kept", KeptCopy(first) && KeptCopy(second));

        // Broken with nothing to go back to: a fresh world, and the file kept
        Start(first);
        saves = Load();
        saves.Save(engine);
        report.Check("a broken save with none before it is kept too", KeptCopy(first));
        report.Check("and a new world starts", engine.World.GetAllEntities<Rock>().Count > 0);
    }

    // A name this version doesn't know (a trait, seed or feeder renamed or removed) costs only the thing that has it.
    private static void UnknownNames()
    {
        Changed("a bird with an unknown trait stays, with its other traits", save => FirstBird(save)["Traits"] = new JsonArray("Wary", "Sunstruck"),
            () => Describe() == gardenIs && FirstBirdNow().ToSave().Traits is [Trait.Wary]);
        Changed("a bird with an unknown favorite seed stays", save => FirstBird(save)["FavoriteSeed"] = "Sunflower", () => Describe() == gardenIs);
        Changed("a bird in an unknown state stays", save => FirstBird(save)["State"] = "Juggling", () => Describe() == gardenIs);
        Changed("an unknown feeder goes, the others stay", save => save["Feeders"]!.AsArray().Add(FeederAt("Dome", 9f)), () => Describe() == gardenIs);
        Changed("an unknown feeder in hand goes", save => save["CarriedFeeder"] = FeederAt("Dome", 0f), () => Describe() == gardenIs && engine.Placer.Carried == null);
        Changed("a bought feeder of an unknown kind goes, the other stays", save => save["BoughtFeeders"] = new JsonArray("Dome", "Tube"),
            () => Describe() == gardenIs && engine.Placer.Carried?.Style == FeederStyle.Tube | engine.Placer.Bought.SequenceEqual(new[] { FeederStyle.Tube }));
        Changed("a bag of unknown seed goes, the others stay", save =>
        {
            save["BagSupply"]!["Sunflower"] = 12;
            save["BagSupply"]!["Corn"] = 7;
        }, () => Describe() == gardenIs && engine.Bucket.BagSupply[SeedType.Corn] == 7f);
        Changed("unknown seed in a pile goes, the pile stays", save =>
            save["Seed"]!.AsArray().First(pile => pile!["Layers"]!.AsArray().Count > 0)!["Layers"]!.AsArray().Add(new JsonObject { ["Seed"] = "Sunflower", ["Amount"] = 1, ["Age"] = 0 }),
            () => Describe() == gardenIs);

        Changed("a passing flock saved before 5.95 is gone, the garden's birds stay", save =>
        {
            JsonNode passing = FirstBird(save).DeepClone();
            passing["Flock"] = true;
            save["Birds"]!.AsArray().Add(passing);
        }, () => Describe() == gardenIs);

        // Told, and the file as it was is kept, since the next save no longer holds what was left out
        string changed = Change(save => save["Feeders"]!.AsArray().Add(FeederAt("Dome", 9f)));
        Start(changed);
        SaveGame saves = Load();
        report.Check("the player is told which name", LogSays("Dome"));
        saves.Save(engine);
        report.Check("the save from before is kept", KeptCopy(changed));
    }

    private static void SettingsFile()
    {
        const string mine = "{ \"MasterVolume\": 0.25, \"ColorVision\": \"Normal\" }";
        File.WriteAllText(Settings.FilePath, mine);
        using (Lock(Settings.FilePath)) Settings.Load(engine);
        Settings.Save(engine);
        Thread.Sleep(300);    // it may be written in the background
        report.Check("settings that stay locked are left as they were", File.ReadAllText(Settings.FilePath) == mine, "after the next save");

        File.WriteAllText(Settings.FilePath, mine.Replace("Normal", "Sepia"));
        Sounds.Master = 1f;
        Settings.Load(engine);
        report.Check("an unknown name costs one setting", Sounds.Master == 0.25f && ColorFilter.Vision == ColorVision.Normal, $"volume {Sounds.Master:0.00}, saved as 0.25");
        Sounds.Master = 0f;

        // The radio's switch for the next start: kept through a save, and it decides whether the radio is on
        foreach (bool on in new[] { true, false })
        {
            engine.Radio.OnAtStart = on;
            Settings.Save(engine);
            Settings.Finish();
            engine.Radio.OnAtStart = !on;
            engine.Radio.Player.SetOn(false);
            Settings.Load(engine);
            engine.Radio.Start();
            report.Check($"the radio starts {(on ? "on" : "off")} when set so", engine.Radio.Player.On == on, $"on: {engine.Radio.Player.On}");
        }
    }

    // A species that can't be read takes its birds with it, so its file matters as much as the save.
    private static void Species()
    {
        const string key = "LoadCheckThrush";
        string path = Path.Combine(SpeciesFiles.Folder, key + ".json");
        Directory.CreateDirectory(SpeciesFiles.Folder);
        File.WriteAllText(path, "{ \"Name\": \"Thrush\", \"Tastes\": { \"Corn\": 1, \"Sunflower\": 1 }, \"Leans\": { \"Wary\": 2, \"Sunstruck\": 2 } }");
        SpeciesFile? species = SpeciesFiles.Load(key);
        report.Check("a species with unknown names still loads", species != null && species.Tastes.Count == 1 && species.Leans.Count == 1);

        File.WriteAllText(path, "{ \"Name\": \"Thrush\", \"Tastes\": { \"Corn\": 1 } }");
        Task held = LockFor(path);
        species = SpeciesFiles.Load(key);
        held.Wait();
        report.Check("a species file locked for a moment still loads", species != null);
        File.Delete(path);
    }

    // The player's own radio stations. Nothing is looked up on the web here.
    private static void Stations()
    {
        string folder = Path.Combine(Folder, "LoadCheckRadio");
        string path = Path.Combine(folder, "my-stations.json");
        const string mine = "{ \"Stations\": [ { \"Name\": \"Mine\", \"Url\": \"http://example.com/mine\" } ], \"Tags\": [] }";
        WebStations.Info another = new("", "Another", "http://example.com/another", "", "");

        // Starts the radio's list on this file, adds a station (which saves) and gives the background time to write.
        WebStations Play(string text, Func<IDisposable?> during)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, text);
            WebStations radio = new(folder);
            using (during()) radio.LoadDial();
            radio.AddStation(another);
            Thread.Sleep(300);
            return radio;
        }

        Play(mine, () => Lock(path));
        report.Check("radio stations that stay locked are left as they were", File.ReadAllText(path) == mine, "after adding a station");

        Task? held = null;
        WebStations radio = Play(mine, () => { held = LockFor(path); return null; });
        held!.Wait();
        report.Check("radio stations locked for a moment load", radio.MyStations.Count == 2, $"{radio.MyStations.Count} stations, should be 2");

        // Broken after a good save: back to the one before, and the broken one kept
        Play(mine, () => null);
        string cut = mine[..40];
        File.WriteAllText(path, cut);
        radio = new WebStations(folder);
        radio.LoadDial();
        report.Check("broken radio stations go back to the ones before", radio.MyStations.Any(station => station.Name == "Mine"), $"{radio.MyStations.Count} stations");
        report.Check("and the broken file is kept", Directory.GetFiles(folder).Any(file => file != path && File.ReadAllText(file) == cut));
        Thread.Sleep(300);
        Directory.Delete(folder, true);
    }

    // How long an autosave holds the game up: the call the game makes every frame, on the frame that saves.
    private static void Timing()
    {
        Start(garden);
        SaveGame saves = Load();
        saves.Save(engine);
        List<double> held = new(), whole = new();
        for (int i = 0; i < TimedSaves; i++)
        {
            Stopwatch clock = Stopwatch.StartNew();
            saves.Update(1000f, engine);
            held.Add(clock.Elapsed.TotalMilliseconds);
            Thread.Sleep(50);    // the game goes on; a save in the background gets its time
            clock.Restart();
            saves.Save(engine);
            whole.Add(clock.Elapsed.TotalMilliseconds);
        }
        report.Line("Timing", $"an autosave holds the game up for {Spread(held)}");
        report.Line("Timing", $"a save on quit takes {Spread(whole)}");
    }

    private static string Spread(List<double> ms)
    {
        ms.Sort();
        return $"{ms[ms.Count / 2]:0.0} ms (median of {ms.Count}), worst {ms[^1]:0.0} ms";
    }

    // ---------------- THE GARDEN ----------------

    // The garden to test with: a few minutes of a new world, so it has birds and seed, plus two feeders. Or the given save.
    private static string MakeGarden(ToolRun run)
    {
        JsonNode save;
        if (run.Args.Value("--save") is string file) save = JsonNode.Parse(File.ReadAllText(file))!;
        else
        {
            engine.Projector.TurnOn();
            run.AdvanceUntil(() => engine.World.GetAllEntities<Bird>().Count >= 3, 600f, engine.ShotUpdate);
            save = JsonNode.Parse(engine.Saves.SaveText(engine))!;
            save["Feeders"] = new JsonArray(FeederAt("Tray", -9f), FeederAt("Tube", 5f));
        }
        return save.ToJsonString();
    }

    private static JsonNode FeederAt(string style, float x) =>
        new JsonObject { ["Style"] = style, ["Look"] = 0, ["Position"] = new JsonObject { ["X"] = x, ["Y"] = 0, ["Z"] = 9 } };

    // The first bird of a species this copy of the game has (birds of any other kind don't load), in the file and in the garden.
    private static JsonNode FirstBird(JsonNode save) => save["Birds"]!.AsArray().First(bird => Birds.Find((string?)bird!["Type"]) is { CanAppear: true })!;
    private static Bird FirstBirdNow() => engine.World.GetAllEntities<Bird>()[0];

    // What must come back: the ground, every bird by name, and how many feeders, seed piles and feathers.
    private static string Describe()
    {
        World world = engine.World;
        return $"ground {Terrain.Seed}, birds {string.Join(" ", world.GetAllEntities<Bird>().Select(bird => bird.Name))}, {world.GetAllEntities<Feeder>().Count} feeders, " +
               $"{world.GetAllEntities<Food>().Count(food => food.Feeder == null && food.Plant == null)} piles, {engine.Feathers.Total} feathers";
    }

    private static string Change(Action<JsonNode> change)
    {
        JsonNode save = JsonNode.Parse(garden)!;
        change(save);
        return save.ToJsonString();
    }

    // Loads the garden with something changed in its file and checks what came of it.
    private static void Changed(string name, Action<JsonNode> change, Func<bool> good)
    {
        Start(Change(change));
        Load();
        bool ok = good();
        report.Check(name, ok, ok ? "" : Describe());
    }

    private static void Same(string name)
    {
        string now = Describe();
        report.Check(name, now == gardenIs, now == gardenIs ? "" : now);
    }

    // ---------------- FILES ----------------

    // This text as the save, with no other copies beside it.
    private static void Start(string save)
    {
        foreach (string file in Directory.GetFiles(Folder, "birbcube-save*")) File.Delete(file);
        File.WriteAllText(SaveGame.FilePath, save);
    }

    private static string Folder => Path.GetDirectoryName(SaveGame.FilePath)!;

    // Loads as a start of the game does: a SaveGame that has seen nothing yet.
    private static SaveGame Load()
    {
        SaveGame saves = new();
        saves.LoadOrStartNew(engine);
        return saves;
    }

    // A start while the save is locked: the game going on, or null when it stopped there with the save untouched.
    private static SaveGame? LoadLocked()
    {
        try { return Load(); }
        catch (IOException) { return null; }    // Program.Main asks before it gets this far
    }

    private static FileStream Lock(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);

    // Another program has the file for a moment, as a virus scanner or a backup does.
    private static Task LockFor(string path)
    {
        FileStream held = Lock(path);
        return Task.Run(() =>
        {
            Thread.Sleep(LockMs);
            held.Dispose();
        });
    }

    // Whether a file beside the save (not the save itself) still holds exactly this text.
    private static bool KeptCopy(string text) =>
        Directory.GetFiles(Folder, "birbcube-save*").Any(file => file != SaveGame.FilePath && File.ReadAllText(file) == text);

    private static bool LogSays(string words) => EventLog.Entries.Any(line => line.Contains(words));
}
