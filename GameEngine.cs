using System.Numerics;
using Raylib_cs;
using rlImGui_cs;
using ImGuiNET;
using BirbEngine;

public class GameEngine
{
    public static GameEngine Instance { get; private set; } = null!;

    // Shown in the window title and printed on top of the pedestal's bezel ring. Bump it as the build changes.
    public const string Version = "Birb Cube 5.82.0 Alpha";

    // SYSTEMS
    public World World { get; private set; }
    public BirdSpawner BirdSpawner { get; private set; }
    public FoodSpawner FoodSpawner { get; private set; }
    public GroundWear Wear { get; private set; }
    public HoloCamera Camera { get; private set; }
    public Dial Dial { get; private set; }
    public ViewWindow View { get; private set; }
    public HologramRenderer Renderer { get; private set; }
    public Hud Hud { get; private set; }
    public NestedTips Tips { get; private set; }    // tips with linked words that open tips of their own (Glossary)
    public readonly List<(Rectangle Area, string Key)> TipAreas = new();    // the panel parts with a tip, as last drawn (TipArea; the shots run finds them here)
    public MiniMap Map { get; private set; }
    public BucketPanel Bucket { get; private set; }
    public SidePanels Sides { get; private set; }
    public UIHandler UI { get; private set; }
    public PauseMenu Menu { get; private set; }
    public BoxMode Mode { get; private set; }
    public SeedStore Store { get; private set; }
    public PriceTag Tag { get; private set; }
    public Ledger Ledger { get; private set; }
    public BirbDesigner Designer { get; private set; }
    public FeederPlacer Placer { get; private set; }
    public Radio Radio { get; private set; }
    public Tv Tv { get; private set; }
    public TableSetKind OnTable { get; private set; } = TableSetKind.Radio;    // which one stands beside the pedestal (Esc menu)
    public ITableSet TableSet => OnTable == TableSetKind.Tv ? Tv : Radio;
    public Projector Projector { get; private set; }
    public SaveGame Saves { get; private set; }
    public Hands Hands { get; private set; }
    public Rocker Rocker { get; private set; }
    public FramePacing Pacing { get; private set; }
    public GameWindow Window { get; private set; }
    private readonly BugReport bugs;    // F8 (BugKey)
    public MousePicking Mouse { get; private set; }
    public Pouring Pour { get; private set; }
    public WorldClock Clock { get; private set; }
    public Weather Weather { get; private set; }
    public Storyteller Story { get; private set; }
    public SkyEvents Sky { get; private set; }    // thunder, close claps and the rainbow's log line

    // SIMULATION STATE
    public bool Paused = false;
    public float SimSpeed = 1f;
    public float SimTime { get; set; }    // set directly only when loading a save

    // The sim speeds the keys and the side column's buttons pick from, slowest first.
    // (The tools panel's slider can still set anything in between.)
    public static readonly float[] SpeedSteps = { 0.5f, 1f, 2f, 4f };

    // OFF-SCREEN BIRDS update less often, with a bigger time step, to save work.
    private const int OffscreenStep = 3;           // update every 3rd frame
    private const float OffscreenMargin = 2f;      // past the hologram's edge plus this much fog
    private long simFrame = 0;

    // PERFORMANCE (shown in the tools panel)
    public float UpdateMs { get; private set; }    // time spent in Update(), smoothed
    public float DrawMs { get; private set; }      // time spent issuing Draw() on the CPU, smoothed (the wait for the screen is left out)
    private readonly System.Diagnostics.Stopwatch updateClock = new();
    private readonly System.Diagnostics.Stopwatch drawClock = new();

    // ECONOMY
    public FeatherPurse Feathers = new();

    // SELECTION. A bird or a feeder can be selected, never both: picking one clears the other.
    // Following is separate from selecting (see FollowedBird), so clicking away keeps the camera on its bird.
    private Bird? selectedBird;
    public Bird? SelectedBird
    {
        get => selectedBird;
        set
        {
            selectedBird = value;
            if (value != null) selectedFeeder = null;
        }
    }
    private Feeder? selectedFeeder;
    public Feeder? SelectedFeeder
    {
        get => selectedFeeder;
        set
        {
            selectedFeeder = value;
            if (value != null) SelectedBird = null;
        }
    }
    public Bird? HoveredBird;          // set by the UI when hovering a name in the tracker

    // PLACING FEEDERS: where a carried feeder would go (box space), or null when the mouse isn't over clear floor
    public Vector3? PlacingSpot { get; private set; }
    private bool featherCursorOn;          // the pointing-hand cursor is showing because the mouse is over a feather or feeder
    // FOLLOWING: the bird the view slides along with, selected or not. Only a manual move of the view
    // (WASD, dragging the world map, Center on something else) or the bird leaving the world stops it.
    public Bird? FollowedBird;

    // What this frame's input is free to do and what the mouse is on. Filled in as Update goes, phase by phase,
    // so each phase can see what the ones before it found.
    private struct FrameInput
    {
        public bool TypingName;        // editing a bird's name on the card
        public bool MouseOverImGui;
        public bool MouseOverTip;      // on an open tip (Tips): panels underneath ignore it
        public bool MouseBlocked;      // over an ImGui window, the bird card, a side column, the price tag, or the radio
        public bool KeyboardBlocked;   // typing, in the name field or an ImGui box
        public bool HandsFree;         // false while a drag turns the ring: the hands stay on it
        public bool MouseOverLogo;
        public BoxScene? RockerHalf;   // the rocker half under the mouse, if any
        public bool BoxReady;          // the projector is fully on
        public bool InStore;
        public bool BirdsShowing;      // the bird scene is up, not mid-switch, and the box is ready
        public bool MouseOverBox;      // over the hologram itself, not a control in front of it
        public bool DoubleClickFollowed;   // this frame's double-click picked a bird to follow

        public readonly bool MouseOverRocker => RockerHalf != null;
    }

    public GameEngine()
    {
        Instance = this;
        World = new World();
        BirdSpawner = new BirdSpawner();
        FoodSpawner = new FoodSpawner();
        Wear = new GroundWear();
        Wear.Reset(World.HalfSize);
        Camera = new HoloCamera();
        Dial = new Dial();
        View = new ViewWindow();
        Renderer = new HologramRenderer();
        Hud = new Hud();
        Tips = Glossary.MakeTips(() => Palette.ToColor(Renderer.HoloColor), Hud.CardWidth);
        Map = new MiniMap();
        Bucket = new BucketPanel();
        Sides = new SidePanels();
        UI = new UIHandler();
        Menu = new PauseMenu();
        Mode = new BoxMode();
        Store = new SeedStore();
        Tag = new PriceTag();
        Ledger = new Ledger();
        Designer = new BirbDesigner();
        Placer = new FeederPlacer();
        Radio = new Radio();
        Tv = new Tv();
        Projector = new Projector();
        Saves = new SaveGame();
        Hands = new Hands();
        Rocker = new Rocker();
        Pacing = new FramePacing();
        Window = new GameWindow();
        bugs = BugKey.Make(this);
        Mouse = new MousePicking(Camera, View, World);
        Pour = new Pouring();
        Clock = new WorldClock();
        Weather = new Weather();
        Story = new Storyteller(View, FoodSpawner);
        Sky = new SkyEvents();
    }

    // Plays the game: loads the save, runs frames until the window closes, saves.
    public void Run()
    {
        Load();
        Saves.LoadOrStartNew(this);
        Settings.Load(this);    // after the window is up, since it may go fullscreen
        SetUpTofu();
        WarmUp();

        while (!Raylib.WindowShouldClose() && !Menu.QuitRequested)
        {
            Input.NextFrame();    // this frame's keys, mouse and frame time (Birb Engine Input; the real devices here)
            float dt = Input.GetFrameTime();
            Pacing.Update(dt);
            LogSlowFrame(dt);
            Update(dt);
            Draw();
        }

        Saves.Save(this);    // closing the window or quitting from the menu both end up here
        Settings.Save(this);
        Shutdown();
    }

    // A tool run (--run <mode>, Program.cs): a fresh world from the run's seed with default settings and no sound,
    // never saved over the player's; the mode steps it itself (through ShotUpdate and ShotDraw, or PlayFrame), then
    // the game closes. Input is scripted (idle, mouse parked over the cabin wall) unless the mode swaps the source,
    // and ImGui keeps no window layout, so every run starts the same.
    public void RunTool(ToolRun run, Action<ToolRun> mode)
    {
        Load();
        SetUpTofu();
        ImGuiHost.SetLayoutFile(null);
        Saves.Off = true;
        Sounds.Master = 0f;
        Raylib.SetMasterVolume(0f);
        Saves.StartNewWorld(this, run.Seed);
        ScriptedInput script = new(run.Step);
        script.SetMousePosition(Raylib.GetScreenWidth() / 2, 4);
        Input.Use(script);
        Input.NextFrame();
        WarmUp();
        try { mode(run); }
        finally { Shutdown(); }
    }

    // Opens the window and loads everything the game needs before a world.
    private void Load()
    {
        Window.Open(Version);
        Pacing.Start();    // vsync paces the frames; no timer on top (see FramePacing)
        Splash.Show(new SplashOptions { AppName = "Birb Cube" });    // the Birb Engine splash, about 2 s, any key skips; none in tool runs

        Sounds.Load();
        Radio.Load();
        Tv.Load();
        Renderer.Load(View);
        Hands.Load(Renderer.Backdrop);
        Rocker.Load(Renderer.Backdrop.RoomShader);    // after the Renderer, whose room shader it uses
        BirbBuilder.Load(Renderer.HoloShader, Renderer.BirdShader);
        Birds.LoadAll();    // Designer species and saves join the list before the world (and its birds) loads

        // Fonts added between Begin and End come before ImGui's built-in one, so the first becomes the default.
        rlImGui.BeginInitImGui();
        ImGui.StyleColorsDark();
        UIHandler.LoadFont();
        rlImGui.EndInitImGui();
        UI.ApplyStyle();
    }

    // Lets go of everything the game loaded and closes the window.
    private void Shutdown()
    {
        BackgroundWriter.Flush();    // the radio's station files are written in the background
        rlImGui.Shutdown();
        Bucket.Unload();
        Hands.Unload();
        SkinTones.Unload();
        Renderer.Unload();
        Rocker.Unload();
        BirbBuilder.Unload();
        UiText.Unload();
        ColorFilter.Unload();
        Radio.Unload();
        Tv.Unload();
        Sounds.Unload();
        Raylib.CloseWindow();
    }

    // Draws two frames with the projector pretending to be fully up, before the first real frame. While the box is
    // off the hologram pass is skipped, so its shaders, buffers and textures were first used on the player's first
    // click of the power button, and the graphics driver's first-use work stalled that frame. Done here, the stall
    // happens during start-up instead. Draw only; nothing is simulated.
    private void WarmUp()
    {
        Projector.Warming = true;
        for (int i = 0; i < 2; i++) Draw();
        Projector.Warming = false;
    }

    // Slow-frame log (slowframes.txt next to the exe, at most MaxSlowLines lines): one line for each frame that took
    // longer than SlowFrameSeconds, with what the box was doing, so a stall like the first-click lag can be traced.
    private const float SlowFrameSeconds = 0.1f;
    private const int MaxSlowLines = 200;
    private int slowLines;
    private int framesRun;
    private float rawUpdateMs, rawDrawMs;
    private readonly FramePhases phases = new();        // which update step was slowest, for the slow-frame log
    private readonly FramePhases drawPhases = new();    // and which draw step
    private readonly int[] gcCountSeen = new int[3];    // garbage collections per generation, as of the last check
    private TimeSpan gcPauseSeen;                       // total time the garbage collector has paused the game, as of the last check

    private void LogSlowFrame(float dt)
    {
        // Garbage collections during the previous frame (checked every frame, so the numbers belong to that frame)
        int gen0 = GC.CollectionCount(0) - gcCountSeen[0];
        int gen1 = GC.CollectionCount(1) - gcCountSeen[1];
        int gen2 = GC.CollectionCount(2) - gcCountSeen[2];
        for (int g = 0; g < 3; g++) gcCountSeen[g] = GC.CollectionCount(g);
        TimeSpan pauseNow = GC.GetTotalPauseDuration();
        double gcPauseMs = (pauseNow - gcPauseSeen).TotalMilliseconds;
        gcPauseSeen = pauseNow;

        framesRun++;
        if (framesRun < 5 || dt < SlowFrameSeconds || slowLines >= MaxSlowLines) return;    // the first frames are start-up
        slowLines++;
        try
        {
            string line = $"{DateTime.Now:HH:mm:ss} {Version} frame {dt * 1000f:0} ms (previous frame: update {rawUpdateMs:0}, draw {rawDrawMs:0}) " +
                          $"on={Projector.IsOn} cube={Projector.Cube:0.00} scene={Mode.Showing} slowest update step: {phases.Worst}; slowest radio step: {Radio.Player.Phases.Worst}; slowest web step: {Radio.Player.Web.Phases.Worst}; " +
                          $"slowest draw step: {drawPhases.Worst}; slowest renderer step: {Renderer.Phases.Worst}; labels made: {Renderer.ChatMessages.LabelsMade}; " +
                          $"GC gen0/1/2: {gen0}/{gen1}/{gen2}, paused {gcPauseMs:0} ms{Environment.NewLine}";
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "slowframes.txt"), line);
        }
        catch (IOException) { }    // a log that can't be written is not worth a crash
        catch (UnauthorizedAccessException) { }
    }

    // A new world starts with wild seed and no birds; every bird arrives because of seed. The view opens on dry ground
    // with some of that seed in it, and the first bird comes down there (BirdSpawner, THE FIRST BIRD).
    public void SeedStartingWorld()
    {
        FoodSpawner.ScatterAcrossWorld(40);
        World.FlushChanges();
        View.JumpTo(OpeningView.Pick(World, View));
        FoodSpawner.ScatterInView(6, View);
        World.FlushChanges();
    }

    // ---------------- UPDATE (no drawing) ----------------

    // Everything, then the hands, which go wherever this frame's update asked them to (see Hands).
    private void Update(float dt)
    {
        updateClock.Restart();
        phases.Begin();

        UpdateSystems(dt);
        phases.Mark("the rest of the update");
        Hands.Update(dt, Camera.Camera, besideMenu: Menu.HandsPageHalfWidth);
        phases.Mark("Hands");
        phases.Finish();

        // Smoothed so the number is readable instead of flickering
        float ms = (float)updateClock.Elapsed.TotalMilliseconds;
        rawUpdateMs = ms;
        UpdateMs += (ms - UpdateMs) * 0.05f;
    }

    // The tofu test (Birb Engine Tofu): F7 plays the garden as plain blocks with no sound; turning it off asks for a note,
    // saved under tofu\ beside the save. Its text and boxes look like the other debug windows (UIHandler.ApplyStyle).
    private void SetUpTofu()
    {
        Tofu.Setup(new TofuOptions
        {
            Folder = Path.GetDirectoryName(SaveGame.FilePath) ?? AppContext.BaseDirectory,
            Version = Version,
            State = () => new[]
            {
                $"day {WorldClock.Instance.Days:0.00}, hour {WorldClock.Instance.Hour:0.0}",
                $"birds {World.Instance.GetAllEntities<Bird>().Count()}, feeders {World.Instance.GetAllEntities<Feeder>().Count()}, feathers {Feathers.Total}",
            },
            Style = UIHandler.TofuLook(),
        });
    }

    // The frame in phases, in order. The menu or the Designer, while open, stop it partway.
    private void UpdateSystems(float dt)
    {
        UpdateBackground(dt);
        if (!Tofu.IsOpen) bugs.Update();    // F8; not while the tofu note box has the keys
        if (bugs.IsOpen) return;            // the same as the tofu box: it takes the keys, and the garden waits
        Tofu.Update();
        if (Tofu.IsOpen) return;    // the note box takes the keys, and the garden waits
        FrameInput input = ReadInput();
        phases.Mark("ReadInput");

        // While the menu is open it takes all input and the rest of the box waits.
        // (Skipped while typing a name, so the Esc that cancels the name doesn't also open the menu.)
        if (!input.TypingName) Menu.Update(this);
        if (Menu.IsOpen)
        {
            Pour.Hide();    // the bucket isn't updated behind the menu, so it goes
            return;
        }

        UpdateRoomControls(ref input);

        // The Birb Designer takes over the hologram while it's open (see BirbDesigner.cs).
        if (!BirbDesigner.Shelved && !input.KeyboardBlocked && Input.IsKeyPressed(KeyboardKey.B))
        {
            Designer.Toggle(this);
            if (Designer.IsOpen) Camera.LeaveHologramView();    // the Designer works from the room view
        }
        if (Designer.IsOpen)
        {
            Pour.Hide();
            UpdateDesigning(dt, input.MouseBlocked);
            return;
        }
        designerLeanedIn = false;

        if (!input.KeyboardBlocked) UpdateTimeKeys();
        if (!input.KeyboardBlocked && Input.IsKeyPressed(KeyboardKey.Tab))
        {
            UI.ShowTools = !UI.ShowTools;
        }

        phases.Mark("menu, room controls, keys");
        UpdateScene(dt, ref input);
        phases.Mark("scene");
        UpdateCameraAndRing(dt, ref input);
        phases.Mark("camera and ring");
        UpdateBoxClicks(dt, input);
        phases.Mark("box clicks");
        UpdateSimulation(dt, input.BirdsShowing);
        phases.Mark("simulation");
        UpdatePanels(dt, input);
        phases.Mark("panels");
    }

    // The time keys: P or Space pause, 1 / 2 / 3 pick 1x / 2x / 4x, - and + step one speed slower or faster.
    // Picking a speed also unpauses. Both the number row and the keypad work; + also works unshifted (the = key).
    private void UpdateTimeKeys()
    {
        if (Input.IsKeyPressed(KeyboardKey.P) || Input.IsKeyPressed(KeyboardKey.Space)) Paused = !Paused;

        if (Input.IsKeyPressed(KeyboardKey.One) || Input.IsKeyPressed(KeyboardKey.Kp1)) SetSpeed(1f);
        if (Input.IsKeyPressed(KeyboardKey.Two) || Input.IsKeyPressed(KeyboardKey.Kp2)) SetSpeed(2f);
        if (Input.IsKeyPressed(KeyboardKey.Three) || Input.IsKeyPressed(KeyboardKey.Kp3)) SetSpeed(4f);

        if (Input.IsKeyPressed(KeyboardKey.Minus) || Input.IsKeyPressed(KeyboardKey.KpSubtract)) StepSpeed(-1);
        if (Input.IsKeyPressed(KeyboardKey.Equal) || Input.IsKeyPressed(KeyboardKey.KpAdd)) StepSpeed(1);
    }

    // Runs the sim at this speed (and unpauses it).
    public void SetSpeed(float speed)
    {
        SimSpeed = speed;
        Paused = false;
    }

    // One step along SpeedSteps (-1 slower, +1 faster). From a speed between steps (set with the slider),
    // it goes to the nearest step that way. At either end it stays put, but still unpauses.
    public void StepSpeed(int direction)
    {
        float next = SimSpeed;
        if (direction > 0)
        {
            foreach (float step in SpeedSteps)
            {
                if (step > SimSpeed + 0.001f) { next = step; break; }
            }
        }
        else
        {
            for (int i = SpeedSteps.Length - 1; i >= 0; i--)
            {
                if (SpeedSteps[i] < SimSpeed - 0.001f) { next = SpeedSteps[i]; break; }
            }
        }
        SetSpeed(next);
    }

    // What keeps going no matter what: sounds, the radio, the projector and the autosave.
    // The hum runs even while paused; it just ducks quieter behind the menu or the Designer, and follows the power.
    // Bird sounds fade out while the store is showing or the box is off.
    private void UpdateBackground(float dt)
    {
        float radioHeard = MathF.Max(Radio.Heard, Tv.Heard);    // how loud the radio or TV is now
        float creekNear = CreekSound.Nearness(Pool.Current?.CreekDistance(View.Center) ?? float.MaxValue);    // how near the view is to the creek
        phases.Mark("start of update");
        Sounds.Update(dt, Menu.IsOpen || Designer.IsOpen, Mode.Showing == BoxScene.Birds && Projector.IsOn, Projector.Lens, Weather.Rain,
                      Camera.Immersion, 1f - Clock.Light.Darkness, radioHeard, creekNear);
        SeedSounds.Update(Pour, Bucket.Bucket, Menu.IsOpen || Designer.IsOpen);
        phases.Mark("Sounds");
        Radio.Update(dt, ducked: Menu.IsOpen, Camera.Immersion);    // keeps playing, quieter, behind the Esc menu and in the Hologram View
        phases.Mark("Radio");
        Tv.Update(dt, ducked: Menu.IsOpen, Camera.Immersion);       // the one put away is off, but still cools down
        phases.Mark("Tv");
        Projector.Update(dt);                     // keeps starting up or shutting down behind the menu too
        phases.Mark("Projector");
        Saves.Update(dt, this);                   // autosave, on real time
        phases.Mark("Saves");
    }

    // Who has the mouse and keyboard this frame, plus the keys that work everywhere (F fullscreen, F9 screenshot).
    // The mouse is "blocked" for the hologram when it's over an ImGui window, the bird card, a side column or the price tag.
    // The keyboard is blocked while typing, either a bird's name or in an ImGui box.
    private FrameInput ReadInput()
    {
        FrameInput input = new FrameInput();
        // In the Hologram View the side columns slide off the screen and peek back when the mouse nears an edge
        Sides.UpdateSlide(Input.GetFrameTime(), hideable: Camera.RoomHidden && !Menu.IsOpen);
        Sides.Layout();
        input.TypingName = Hud.IsEditingName;
        Hud.UpdateTyping(this);
        input.MouseOverImGui = ImGui.GetIO().WantCaptureMouse;
        input.MouseOverTip = Tips.Covers(UiSpace.Mouse);
        input.MouseBlocked = input.MouseOverImGui || input.MouseOverTip || Hud.IsMouseOver(this) || Sides.IsMouseOver() || Tag.IsMouseOver(Store) || Ledger.IsMouseOver();
        input.KeyboardBlocked = input.TypingName || ImGui.GetIO().WantCaptureKeyboard;

        if (!input.KeyboardBlocked && Input.IsKeyPressed(KeyboardKey.F))
        {
            Window.ToggleFullscreen();
        }
        // Only typing blocks screenshots, not a focused slider or panel
        bool typingAnywhere = input.TypingName || ImGui.GetIO().WantTextInput;
        if (!typingAnywhere && Input.IsKeyPressed(KeyboardKey.F9))
        {
            Window.RequestScreenshot();
        }
        if (!input.KeyboardBlocked && Input.IsKeyPressed(KeyboardKey.F1))
        {
            Wiki.OpenInBrowser();
        }
        return input;
    }

    // The controls in the room: the radio on the table and the power button (the logo on the pedestal's front).
    // The right hand comes up to whichever one the mouse is on.
    private void UpdateRoomControls(ref FrameInput input)
    {
        // While a drag is turning the ring, the hands stay on the ring: none reaches for a button or knob the mouse passes
        input.HandsFree = !Camera.IsTurning;

        // In the Hologram View the room has faded away, so the radio and the power button can't be reached
        bool roomHidden = Camera.RoomHidden;

        // The radio or TV has the mouse while it's over it or holding one of its controls
        TableSet.HandleInput(Mouse.RayInRoom(), input.MouseBlocked || roomHidden);
        input.MouseBlocked |= TableSet.UsingMouse;
        if (input.HandsFree && !roomHidden) ReachForTableSet();

        // The power button is the logo button on the control deck
        input.MouseOverLogo = !input.MouseBlocked && !roomHidden && ControlDeck.RayHitsPower(Mouse.RayInRoom());
        Projector.LogoHovered = input.MouseOverLogo;
        if (input.MouseOverLogo && input.HandsFree)
        {
            Vector3 face = ControlDeck.PowerFace(out Vector3 facing);
            Hands.Press(HandSide.Right, face, facing, pushed: Camera.IsHolding);
        }
    }

    // The box shows either the bird world or the store; the rocker on the control deck switches.
    // The right hand comes up to press whichever half the mouse is on.
    // While the store is showing, the birds ignore the mouse and WASD (see ClickInStore for its clicks).
    // Nothing in the box takes the mouse or WASD until the projector is fully on (the rocker won't budge either).
    private void UpdateScene(float dt, ref FrameInput input)
    {
        input.BoxReady = Projector.Ready;
        if (!input.MouseBlocked && !Camera.RoomHidden && Rocker.RayHits(Mouse.RayInRoom(), out BoxScene half)) input.RockerHalf = half;
        if (input.RockerHalf != null && input.HandsFree)
        {
            Vector3 face = Rocker.FacePoint(input.RockerHalf.Value, out Vector3 facing);
            Hands.Press(HandSide.Right, face, facing, pushed: Camera.IsHolding);
        }
        if (Mode.Update(dt)) OnSceneSwapped();
        Rocker.Update(dt, Mode.Heading, input.RockerHalf, holding: Camera.IsHolding && input.BoxReady && !Mode.IsSwitching);
        input.InStore = Mode.InStore;
        input.BirdsShowing = Mode.Showing == BoxScene.Birds && !Mode.IsSwitching && input.BoxReady;
        if (!Projector.IsOn)    // no price tag or ledger hanging off a switched-off box
        {
            Store.SelectedItem = null;
            Ledger.Close();
        }

        Store.Update(dt, showing: input.InStore);
        bool storeActive = input.InStore && input.BoxReady && !Mode.IsSwitching && !input.MouseBlocked && !input.MouseOverRocker;
        Store.UpdateHover(Mouse.RayInHologram(), active: storeActive);
        Tag.Update(Store);
        Ledger.Update(Store);
    }

    // The camera, the wheel, double-clicks, the ring and panning.
    // Room view: the wheel zooms the hologram (and map) when the mouse is over the birds, otherwise the outer camera.
    // Hologram View: the wheel always zooms the bird world (the camera stays where it stands in the garden).
    private void UpdateCameraAndRing(float dt, ref FrameInput input)
    {
        bool overControl = input.MouseBlocked || input.MouseOverRocker || input.MouseOverLogo;
        input.MouseOverBox = !overControl && View.RayHitsHologram(Mouse.RayInBox());
        float wheel = Input.GetMouseWheelMove();
        bool wheelZoomsWorld = input.BirdsShowing
            && (Camera.InHologramView ? !input.MouseBlocked : input.MouseOverBox);
        float eyeTarget = Terrain.HeightAt(View.Center.X, View.Center.Y) * View.Zoom;    // the observer stands on the ground, eased so panning over a slope glides
        Camera.EyeRise += (eyeTarget - Camera.EyeRise) * MathF.Min(1f, dt * 5f);
        Camera.Update(input.MouseBlocked, wheelZoomsWorld);
        View.Immersion = Camera.Immersion;    // stepping into the garden opens up the misty margin past the walls
        if (wheelZoomsWorld) View.ZoomBy(wheel);
        // A double-click on a bird follows it; anywhere else on the box it enters or leaves the Hologram View
        input.DoubleClickFollowed = input.BirdsShowing && !overControl && FollowBirdOnDoubleClick();
        UpdateHologramView(overControl || input.DoubleClickFollowed, input.BirdsShowing && input.MouseOverBox);
        // Both hands part as the cube grows, and turn around to press it back together as it shrinks
        if (Camera.IsChangingView) Hands.Spread(Camera.Growth, closing: !Camera.InHologramView);

        // A sideways drag turns the bezel ring, and with it whatever the box is showing (see Dial).
        // The store sits in the world with its front to the south, so its turn is the birds' turn less a half turn:
        // at View.Yaw = PI (facing south) its opening faces the camera. Heading to the store turns the ring there (PressRocker).
        Dial.Turn(ref View.Yaw, dt, Camera.TurnThisFrame, Camera.IsHolding);
        Store.Yaw = View.Yaw - MathF.PI;
        if (Camera.IsTurning && !Camera.RoomHidden) Hands.HoldRing(RingHand(), View, Camera.TurnThisFrame);    // no ring to hold in the garden

        if (!input.KeyboardBlocked && input.BirdsShowing && View.HandlePanInput(dt))
        {
            FollowedBird = null;    // manual panning takes over from following
        }
    }

    // Clicks and pouring: carrying a feeder, pressing the logo or the rocker, the store's shelves,
    // and clicking or pouring seed on the birds' floor.
    private void UpdateBoxClicks(float dt, FrameInput input)
    {
        Placer.Update(input.BirdsShowing);
        PlacingSpot = Placer.Carried != null && input.BirdsShowing && !input.MouseBlocked && !input.MouseOverRocker ? Mouse.FloorPoint() : null;
        bool pointing = Placer.Carried == null && input.BirdsShowing && !input.MouseBlocked && !input.MouseOverRocker && !Mode.InStore;
        Ray pointRay = Mouse.RayInBox();
        Renderer.HoveredFeather = pointing ? Mouse.PickFeather(pointRay) : null;    // lifts under the mouse (WorldDrawer.DrawFeathers)
        // The feeder a click would select: not while pouring, and not when a feather or bird is in front (they win the click)
        bool feederFree = pointing && !Pour.IsPouring && Renderer.HoveredFeather == null && Mouse.PickBird(pointRay) == null;
        Renderer.HoveredFeeder = feederFree ? Mouse.PickFeeder(pointRay) : null;    // drawn lighter (WorldDrawer.DrawFeeders)
        bool overClickable = Renderer.HoveredFeather != null || Renderer.HoveredFeeder != null;
        if (overClickable != featherCursorOn) Raylib.SetMouseCursor(overClickable ? MouseCursor.PointingHand : MouseCursor.Default);    // only on change, so ImGui keeps its own cursors
        featherCursorOn = overClickable;

        if (Camera.ClickedThisFrame && !input.MouseBlocked)
        {
            if (input.MouseOverLogo)
            {
                Projector.PressButton();
                Hands.Tap(HandSide.Right);
            }
            else if (input.RockerHalf != null)
            {
                Hands.Tap(HandSide.Right);
                PressRocker(input.RockerHalf.Value, input.BoxReady);
            }
            else if (input.InStore && input.BoxReady) ClickInStore();
            else if (input.BirdsShowing && !input.DoubleClickFollowed) HandleClick();    // the double-click's second click already picked its bird
        }
        bool pourBlocked = input.MouseBlocked || !input.BirdsShowing || input.MouseOverRocker;
        Pour.Update(dt, pourBlocked, Mouse, Bucket.Bucket, FoodSpawner, View);
    }

    // SIM STEPS: a slow frame never becomes one big leap. A frame counts for at most MaxSimFrame of real time (the rest
    // of a hitch is dropped, not caught up), and its sim time is cut into equal steps no longer than MaxSimStep, each a
    // full pass of the world. So a hitch at 4x can't carry a bird through a rock or across the creek in one jump.
    private const float MaxSimFrame = 0.1f;
    private const float MaxSimStep = 1f / 30f;

    // The bird world, its clock, its weather and the Storyteller's events move on (unless paused), then birds that left
    // are forgotten by the selection. birdsShowing: you're watching the garden, so events may center on the view.
    private void UpdateSimulation(float dt, bool birdsShowing)
    {
        if (!Paused)
        {
            float simDt = MathF.Min(dt, MaxSimFrame) * SimSpeed;
            int steps = Math.Max(1, (int)MathF.Ceiling(simDt / MaxSimStep));
            for (int i = 0; i < steps; i++) StepWorld(simDt / steps, birdsShowing);

            Weather.UpdateLightning(dt);    // real seconds, so the glow never quickens at higher speeds
            Sky.Update(dt);
            BirdSpawner.CheckRareSeen(View);
        }

        World.FlushChanges();
        Clock.Refresh();    // also while paused, so the tools panel's hour slider shows at once

        if (SelectedBird != null && !World.Contains(SelectedBird)) SelectedBird = null;
        if (FollowedBird != null && !World.Contains(FollowedBird)) FollowedBird = null;
        if (SelectedFeeder != null && !SelectedFeeder.InWorld) SelectedFeeder = null;
        if (HoveredBird != null && !World.Contains(HoveredBird)) HoveredBird = null;
    }

    // One sim step of the whole world. Adds and removes are applied after each step, so the next step sees them.
    private void StepWorld(float simDt, bool birdsShowing)
    {
        SimTime += simDt;
        Clock.Advance(simDt);
        Clock.Refresh();
        Weather.Update(simDt, Clock, World, Wear);
        UpdateEntities(simDt);
        BirdSpawner.Update(simDt, birdsShowing ? View : null);
        Story.Update(simDt, birdsShowing);
        FoodSpawner.Update(simDt);
        Bucket.Trickle(simDt);
        Wear.Update(simDt, World);
        World.FlushChanges();
    }

    // The screen panels and labels, and the view following its bird.
    private void UpdatePanels(float dt, FrameInput input)
    {
        bool panelMouseTaken = input.MouseOverImGui || input.MouseOverTip;
        Sides.Update(this, panelMouseTaken);
        Hud.Update(this, panelMouseTaken);
        Map.Update(this, panelMouseTaken);
        foreach ((string text, Vector3 spot) in Story.TakeAnnouncements()) Renderer.ChatMessages.Announce(text, spot);
        Renderer.ChatMessages.Update(View, dt, Paused ? 0f : dt);    // the sleeping z's hold still while paused
        ClickNotes.Update(dt);
        Bucket.Update(dt, panelMouseTaken);

        if (FollowedBird != null && !input.InStore)
        {
            View.Follow(FollowedBird.Position, dt);
        }
    }

    // Pressing the raised half of the rocker switches to its scene with a click. The half already pushed in,
    // a box that isn't fully on, or one already mid-switch doesn't budge.
    private void PressRocker(BoxScene half, bool boxReady)
    {
        if (!boxReady || Mode.IsSwitching || half == Mode.Showing) return;
        Mode.SwitchTo(half);
        Sounds.PlayRocker();
        if (half == BoxScene.Store) Dial.TurnToFace(MathF.PI);    // bring the shop's front (south) around; going back to the birds leaves the ring where it is
    }

    // Double-clicking the box enters the Hologram View (only while it shows the birds: it's for watching them);
    // double-clicking anywhere (but a control) leaves it.
    // Switching the box off leaves it too, since there's nothing left to look at.
    private void UpdateHologramView(bool mouseOnSomethingElse, bool mouseOverReadyBox)
    {
        if (Camera.InHologramView && !Projector.IsOn)
        {
            Camera.LeaveHologramView();
            return;
        }
        if (!Camera.DoubleClickedThisFrame || mouseOnSomethingElse) return;

        if (Camera.InHologramView) Camera.LeaveHologramView();
        else if (mouseOverReadyBox)
        {
            Camera.EnterHologramView();
        }
    }

    // On a double-click, the bird under the mouse (if any) is selected and followed. Not while carrying a feeder.
    private bool FollowBirdOnDoubleClick()
    {
        if (!Camera.DoubleClickedThisFrame || Placer.Carried != null) return false;

        Bird? bird = Mouse.PickBird(Mouse.RayInBox());
        if (bird == null) return false;
        SelectedBird = bird;
        FollowedBird = bird;
        return true;
    }

    // The hand that turns the ring: the right one for a drag that started toward the right, else the left.
    private HandSide RingHand() => Camera.TurnStartedRight ? HandSide.Right : HandSide.Left;

    // Puts the radio or the TV beside the pedestal; the other is switched off and put away.
    public void PutOnTable(TableSetKind kind)
    {
        if (kind == OnTable) return;
        TableSet.SwitchOff();
        OnTable = kind;
    }

    // The right hand reaches for whichever radio or TV control the mouse is on: a finger for the buttons, a grip for the knobs.
    private void ReachForTableSet()
    {
        if (!TableSet.HandTarget(out Vector3 point, out Vector3 facing, out bool isKnob, out bool holding, out float twist)) return;
        if (isKnob) Hands.GripKnob(HandSide.Right, point, facing, holding, twist);
        else Hands.Press(HandSide.Right, point, facing, holding);
    }

    // While designing, the box stays on and shows the birds (fogging back from the store if the Designer was
    // opened there), and the rocker follows it back. Dragging still turns and tilts the hologram and the wheel
    // moves the camera. Nothing else in the box reacts: no panning, clicking, pouring or simulation.
    private bool designerLeanedIn;    // the camera has been eased in for this opening of the Designer

    private void UpdateDesigning(float dt, bool mouseBlocked)
    {
        if (!designerLeanedIn)
        {
            Camera.LeanIn();    // once per opening, so the birb is easy to see; the wheel still zooms back out
            designerLeanedIn = true;
        }
        Projector.TurnOn();
        Mode.SwitchTo(BoxScene.Birds);
        if (Mode.Update(dt)) OnSceneSwapped();
        Rocker.Update(dt, Mode.Heading, hovered: null, holding: false);

        Camera.Update(mouseBlocked, wheelUsedElsewhere: false);
        Dial.Turn(ref View.Yaw, dt, Camera.TurnThisFrame, Camera.IsHolding);
        if (Camera.IsTurning) Hands.HoldRing(RingHand(), View, Camera.TurnThisFrame);
        Designer.Update(dt);
    }

    // Birds far outside the view take turns: each one updates every OffscreenStep frames
    // with OffscreenStep times the time step, so it still covers the same ground.
    private void UpdateEntities(float simDt)
    {
        simFrame++;
        foreach (Entity entity in World.Entities)
        {
            bool farOffscreen = entity is Bird && !View.Contains(entity.Position, OffscreenMargin);
            if (!farOffscreen)
            {
                entity.Update(simDt);
            }
            else if ((simFrame + entity.EntityID) % OffscreenStep == 0)
            {
                entity.Update(simDt * OffscreenStep);
            }
        }
    }

    // Called on the frame the fog is thickest and the box changes scene.
    private void OnSceneSwapped()
    {
        if (Mode.InStore) Store.OnEnter();
        else Store.OnLeave();
        Ledger.Close();
    }

    // In the store, clicking a jar, sack or feeder hangs its price tag where you clicked; the ledger on the counter opens
    // the feather swap, and the arrows at the ends of the shelf turn its page.
    // Clicking anything else just closes an open tag or ledger; only the rocker leaves the store.
    private void ClickInStore()
    {
        ShelfItem? hit = Store.HoveredItem;
        switch (hit?.Kind)
        {
            case null:
                Store.SelectedItem = null;
                Ledger.Close();
                break;
            case ItemKind.Ledger:
                Store.SelectedItem = null;
                Ledger.Open(Input.GetMousePosition());
                break;
            case ItemKind.PageBack:
                Store.TurnPage(-1);
                break;
            case ItemKind.PageNext:
                Store.TurnPage(1);
                break;
            default:
                Ledger.Close();
                Store.SelectedItem = hit;
                Tag.HangAt(Input.GetMousePosition());
                break;
        }
    }

    // A click sets down a carried feeder. Otherwise it picks up a feather, selects a bird, or selects a feeder
    // (its card has a Move button). Clicking empty floor deselects.
    private void HandleClick()
    {
        if (Placer.Carried != null)
        {
            if (PlacingSpot != null) Placer.TryPlace(View.ToWorld(PlacingSpot.Value));
            return;
        }

        Ray ray = Mouse.RayInBox();

        Feather? hitFeather = Mouse.PickFeather(ray);
        if (hitFeather != null)
        {
            hitFeather.Collect();
            return;
        }

        Bird? hitBird = Mouse.PickBird(ray);
        if (hitBird != null)
        {
            SelectedBird = hitBird;
            hitBird.Call();
            return;
        }

        Feeder? hitFeeder = Mouse.PickFeeder(ray);
        if (hitFeeder != null)
        {
            SelectedFeeder = hitFeeder;
            return;
        }

        SelectedBird = null;
        SelectedFeeder = null;
    }

    // ---------------- DRAW (no simulation changes) ----------------

    // Tool runs (WikiShots, SmokeTest) step the game themselves: one update with a set step, or one drawn frame.
    // HideUi leaves out the side columns, panels and windows, so a picture shows only the room and the hologram.
    // ShotUpdate reads the next scripted input frame first. PlayFrame is a whole frame for record and replay, which
    // read the input frame themselves (InputRuns).
    internal void ShotUpdate(float dt)
    {
        Input.NextFrame();
        Update(dt);
    }
    internal void ShotDraw() => Draw();
    internal void PlayFrame(float dt)
    {
        Update(dt);
        Draw();
    }
    public bool HideUi;

    private void Draw()
    {
        drawClock.Restart();
        drawPhases.Begin();
        Raylib.BeginDrawing();
            Color accent = Palette.ToColor(Renderer.HoloColor);
            TableSet.PrepareDraw();    // the TV paints its screen before the 3D passes
            drawPhases.Mark("TV screen");
            Renderer.Draw(Camera, View, Mode, Store, SelectedBird, HoveredBird, Designer, TableSet, Projector, Hands, Rocker);
            drawPhases.Mark("renderer");
            if (!HideUi) DrawPanels(accent);
            else Tips.Close();
            ColorFilter.Apply();    // the colorblind aid, over everything drawn (Esc > Accessibility)
            UiSpace.Begin();    // grows with the player's text size, like the side panels
            Tofu.Draw();        // its tag, the note box, and the picture of the last tofu frame
            UiSpace.End();
            bugs.Draw();        // the F8 note box; takes its picture first, so nothing covers the frame
            drawPhases.Mark("colorblind aid");
            drawPhases.Finish();

            // Measured before EndDrawing, which waits for the screen to be ready.
            float ms = (float)drawClock.Elapsed.TotalMilliseconds;
            rawDrawMs = ms;
            DrawMs += (ms - DrawMs) * 0.05f;
            DrawStats.EndFrame();

            Window.TakeRequestedScreenshot();
        Raylib.EndDrawing();
    }

    // The tips the panels asked for this frame, over them (Birb Engine NestedTips: links lock after a second, or at once
    // on a middle click). None while the Esc menu or the Designer is open.
    private void DrawTips(Color accent)
    {
        if (Menu.IsOpen || Designer.IsOpen)
        {
            Tips.Close();
            return;
        }
        Glossary.SetAccent(Tips, accent);
        Rectangle bounds = new Rectangle(0, 0, UiSpace.ScreenWidth, UiSpace.ScreenHeight);
        Tips.Update(UiSpace.Mouse, Input.GetFrameTime(), bounds, Input.IsMouseButtonPressed(MouseButton.Middle));
        Tips.Draw();
    }

    // A part of a panel whose tip (Glossary key) opens beside it while the mouse rests on it, unless a tip covers it.
    // Panels call it as they draw, in UiSpace.
    public void TipArea(Rectangle area, string key)
    {
        TipAreas.Add((area, key));
        if (Raylib.CheckCollisionPointRec(UiSpace.Mouse, area) && !Tips.Covers(UiSpace.Mouse)) Tips.Source(key, area);
    }

    // The 2D layer over the room: side columns, HUD, map, bucket, store panels, ImGui windows and the Esc menu.
    private void DrawPanels(Color accent)
    {
        TipAreas.Clear();
        UiSpace.Begin();    // the columns, HUD, map and bucket, grown with the player's text size (SidePanels.Layout)
            FeederGauge.Draw(this, accent);    // first, so the columns cover it
            Sides.Draw(this, accent);
            Hud.Draw(this, accent);
            Map.Draw(this, accent);
            Bucket.Draw(accent);
            DrawTips(accent);
        UiSpace.End();
        Tag.Draw(Store, Camera.HologramCamera, accent);    // the tag's string runs to an item in the hologram
        Ledger.Draw(Store, Camera.HologramCamera, accent);    // and the ledger's to the book
        TableSet.DrawLabel(Camera.Camera, accent);
        UiSpace.Begin();
            if (!Menu.IsOpen && !Designer.IsOpen) ClickNotes.Draw(accent);    // after the tag and ledger, so neither covers it
        UiSpace.End();
        drawPhases.Mark("panels");

        ImGuiHost.Begin();    // fed from Birb Engine Input, so a replay drives the ImGui windows too
            if (!Menu.IsOpen && !Designer.IsOpen) UI.Draw(this);
            if (!Menu.IsOpen && !Designer.IsOpen && OnTable == TableSetKind.Radio) Radio.Finder.Draw();    // the station finder, opened from the radio's dial
            if (!Menu.IsOpen) Designer.DrawWindow(this);
        ImGuiHost.End();
        drawPhases.Mark("ImGui");
        Menu.Draw(this, accent);
        drawPhases.Mark("menu");
    }

    // ---------------- ASKED FOR BY THE PANELS ----------------

    // Center on a bird. Centering on any bird but the followed one stops following.
    public void JumpToBird(Bird bird)
    {
        if (bird != FollowedBird) FollowedBird = null;
        View.JumpTo(MathEx.Flat(bird.Position));
    }

    // Center on a spot (the feeder card's Center). Stops following, like any manual move of the view.
    public void JumpToSpot(Vector3 worldPos)
    {
        FollowedBird = null;
        View.JumpTo(MathEx.Flat(worldPos));
    }

    // The feeder card's Move button: lift the selected feeder so the next click on the dirt sets it down.
    public void MoveSelectedFeeder()
    {
        if (SelectedFeeder == null || Placer.Carried != null) return;
        Placer.PickUp(SelectedFeeder);
        SelectedFeeder = null;
    }
}
