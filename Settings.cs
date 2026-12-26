using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BirbEngine;

// The player's settings, kept between runs in their own small file next to the save (birbcube-settings.json).
// Separate from the world save, so starting a New world keeps them.
// Read once on start; written when the Esc menu closes and on quit.
// Also holds the tools panel's numbers: the SimTuning values, the hologram look, and where the radio is tuned.
// And which set is on the table (radio or TV) with the TV's volume and channel.
public static class Settings
{
    public const string FileName = "birbcube-settings.json";
    public static string FilePath => Path.Combine(Assets.ProjectFolder ?? AppContext.BaseDirectory, FileName);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IncludeFields = true,                              // SimTuning and Vector3 keep their numbers in fields
        Converters = { new JsonStringEnumConverter() },    // "Named" instead of 1
    };

    // The settings as the game starts, before the file is read. The tools panel shows these as the hologram sliders' defaults.
    public static SettingsData Defaults { get; private set; } = new();

    private static readonly SafeFile file = new(FilePath);
    private static bool unread;    // the file is there but couldn't be opened: it is left alone until the next start

    // No file yet means the defaults, which the game already starts with. A name this version doesn't know costs only
    // that setting (KnownNames); a file that is no good is kept, and the one before it is used (SafeFile).
    public static void Load(GameEngine engine)
    {
        Defaults = Capture(engine);
        Defaults.Tuning = SimTuning.Defaults;    // not the live values, which change as you play
        unread = false;
        List<string> unknown = new();
        try
        {
            SafeFile.Found found = file.Load(text => Apply(KnownNames.Read<SettingsData>(text, Options, unknown), engine));
            if (found == SafeFile.Found.Previous) EventLog.Add($"Your settings couldn't be read ({file.Problem}), so the ones from the time before are in use.");
            if (found == SafeFile.Found.Broken) EventLog.Add($"Your settings couldn't be read ({file.Problem}), so the defaults are in use.");
            if (unknown.Count > 0) EventLog.Add($"Your settings have names this version doesn't know ({string.Join(", ", unknown)}), so those are at their defaults.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            unread = true;
            EventLog.Add($"Another program has your settings open ({e.Message}), so the defaults are in use, and changes to them won't be kept this time.");
        }
    }

    // Written in the background; Finish waits for it.
    public static void Save(GameEngine engine)
    {
        if (unread) return;
        if (file.Failure is string why) EventLog.Add($"Your settings couldn't be saved last time: {why}");
        file.Write(JsonSerializer.Serialize(Capture(engine), Options));
    }

    public static void Finish() => file.Finish();

    private static SettingsData Capture(GameEngine engine)
    {
        return new SettingsData
        {
            MasterVolume = Sounds.Master,
            HumVolume = Sounds.HumLevel,
            BirdVolume = Sounds.BirdLevel,
            EffectsVolume = Sounds.EffectsLevel,
            RadioVolume = engine.Radio.Player.Volume,
            Fullscreen = engine.Window.IsFullscreen,
            TrueFullscreen = engine.Window.TrueFullscreen,
            NameTags = engine.Renderer.ChatMessages.NameLabels,
            HandHue = engine.Hands.Hue,
            HandColoring = engine.Hands.Coloring,
            SkinDepth = engine.Hands.SkinDepth,
            SkinUndertone = engine.Hands.SkinUndertone,
            Vitiligo = engine.Hands.Vitiligo,
            Tuning = SimTuning.Now,
            HoloColor = engine.Renderer.HoloColor,
            Glow = engine.Renderer.GlowStrength,
            RimGlow = engine.Renderer.RimGlow,
            Scanlines = engine.Renderer.ScanlineStrength,
            Quality = engine.Renderer.Quality,
            ShowProjector = engine.Renderer.ShowProjector,
            CubeWidth = engine.View.CubeScale,
            FogStart = engine.View.FogStart,
            EdgeWidth = engine.Renderer.EdgeWidth,
            EdgeStrength = engine.Renderer.EdgeStrength,
            LightningGlow = engine.Renderer.LightningGlow,
            RadioDial = engine.Radio.Player.Tuning,
            OnTable = engine.OnTable,
            TvVolume = engine.Tv.Volume,
            TvChannel = engine.Tv.Channel,
            ColorVision = ColorFilter.Vision,
            TextSize = BirbEngine.TextSize.Scale,
            Planet = engine.Renderer.Backdrop.Space.Look.Colors.Name,
        };
    }

    // Numbers are kept in range in case the file was edited by hand.
    private static void Apply(SettingsData data, GameEngine engine)
    {
        Sounds.Master = Math.Clamp(data.MasterVolume, 0f, 1f);
        Sounds.HumLevel = Math.Clamp(data.HumVolume, 0f, 1f);
        Sounds.BirdLevel = Math.Clamp(data.BirdVolume, 0f, 1f);
        Sounds.EffectsLevel = Math.Clamp(data.EffectsVolume, 0f, 1f);
        engine.Radio.Player.Volume = Math.Clamp(data.RadioVolume, 0f, 1f);
        engine.Renderer.ChatMessages.NameLabels = data.NameTags;
        engine.Hands.Hue = Math.Clamp(data.HandHue, 0f, 1f);
        engine.Hands.Coloring = data.HandYellow ? HandColoring.Yellow : data.HandColoring;    // files from before the Hands page say yellow or not
        engine.Hands.SkinDepth = Math.Clamp(data.SkinDepth, 0f, 1f);
        engine.Hands.SkinUndertone = Math.Clamp(data.SkinUndertone, 0f, 1f);
        engine.Hands.Vitiligo = Math.Clamp(data.Vitiligo, 0f, 1f);

        SimTuning.Now = data.Tuning;
        SimTuning.Now.Clamp();
        engine.Renderer.HoloColor = Vector3.Clamp(data.HoloColor, Vector3.Zero, Vector3.One);
        engine.Renderer.GlowStrength = Math.Clamp(data.Glow, 0f, 3f);
        engine.Renderer.RimGlow = Math.Clamp(data.RimGlow, 0f, 1.5f);
        engine.Renderer.ScanlineStrength = Math.Clamp(data.Scanlines, 0f, 0.5f);
        engine.Renderer.Quality = Math.Clamp(data.Quality, 1f, 2f);
        engine.Renderer.ShowProjector = data.ShowProjector;
        engine.View.CubeScale = Math.Clamp(data.CubeWidth, 0.5f, ViewWindow.MaxCubeScale);
        engine.View.FogStart = Math.Clamp(data.FogStart, 0.3f, 0.99f);
        engine.Renderer.EdgeWidth = Math.Clamp(data.EdgeWidth, 0.1f, 2.5f);
        engine.Renderer.EdgeStrength = Math.Clamp(data.EdgeStrength, 0f, 2f);
        engine.Renderer.LightningGlow = Math.Clamp(data.LightningGlow, 0f, 1f);
        if (data.RadioDial is float dial) engine.Radio.Player.Tuning = Math.Clamp(dial, 0f, 1f);
        engine.PutOnTable(data.OnTable);
        engine.Tv.Volume = Math.Clamp(data.TvVolume, 0f, 1f);
        engine.Tv.Channel = Math.Clamp(data.TvChannel, Tv.LowestChannel, Tv.HighestChannel);
        ColorFilter.Vision = Enum.IsDefined(data.ColorVision) ? data.ColorVision : ColorVision.Normal;
        BirbEngine.TextSize.Set(data.TextSize);
        engine.Renderer.Backdrop.Space.LastTime = data.Planet;

        engine.Window.SetTrueFullscreen(data.TrueFullscreen);
        if (data.Fullscreen != engine.Window.IsFullscreen) engine.Window.ToggleFullscreen();
    }
}

// What goes in the settings file. A setting missing from the file keeps the default given here.
public class SettingsData
{
    public float MasterVolume { get; set; } = 1f;
    public float HumVolume { get; set; } = 1f;
    public float BirdVolume { get; set; } = 1f;
    public float EffectsVolume { get; set; } = 1f;
    public float RadioVolume { get; set; } = 0.5f;
    public bool Fullscreen { get; set; } = false;
    public bool TrueFullscreen { get; set; } = false;
    public NameLabelMode NameTags { get; set; } = NameLabelMode.Named;
    public float HandHue { get; set; } = Hands.StartHue;
    public bool HandYellow { get; set; } = false;    // only read, from older files
    public HandColoring HandColoring { get; set; } = HandColoring.Rainbow;
    public float SkinDepth { get; set; } = 0.5f;
    public float SkinUndertone { get; set; } = 0.2f;
    public float Vitiligo { get; set; } = 0f;

    // Tools panel (Tab)
    public SimTuning Tuning { get; set; } = new();
    public Vector3 HoloColor { get; set; } = new Vector3(0.36f, 0.86f, 0.82f);
    public float Glow { get; set; } = 0.7f;
    public float RimGlow { get; set; } = 0.45f;       // the rim on models' edges (hologram.fs); missing in older files, so it starts as built
    public float Scanlines { get; set; } = 0.12f;
    public float Quality { get; set; } = 2f;          // hologram quality, 1 to 2 (Esc menu Settings)
    public bool ShowProjector { get; set; } = true;
    public float CubeWidth { get; set; } = 0.7f;
    public float FogStart { get; set; } = 0.97f;
    public float EdgeWidth { get; set; } = 0.8f;      // the hologram edge look (hologram.fs): how far in from the walls, in box units
    public float EdgeStrength { get; set; } = 1f;     // ...and how strong
    public float LightningGlow { get; set; } = 1f;    // the lightning's glow (Esc menu Settings): 1 soft, 0.5 faint, 0 off
    public float? RadioDial { get; set; } = null;    // 0..1 along the dial; missing means the radio's own start
    public TableSetKind OnTable { get; set; } = TableSetKind.Radio;    // the radio or the TV beside the pedestal
    public float TvVolume { get; set; } = 0.4f;
    public int TvChannel { get; set; } = 3;
    public ColorVision ColorVision { get; set; } = ColorVision.Normal;    // colorblind aid over the whole screen (Birb Engine ColorFilter)
    public float TextSize { get; set; } = 1f;                            // 1, 1.25 or 1.5 (Birb Engine TextSize): ImGui and the flat panels
    public string? Planet { get; set; } = null;                          // the planet outside the window (PlanetColors.Name), so the next start brings another
}
