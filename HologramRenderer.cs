using System.Numerics;
using Raylib_cs;
using BirbEngine;

// Draws the whole scene. Nothing in here changes the simulation.
//
// Five steps:
//  1. The hologram is drawn into an off-screen texture (sceneTarget) with a clear background, through the
//     lifted HologramCamera so it floats above the pedestal, and grows in the Hologram View (see HoloCamera).
//     Things inside it use hologram.fs for tint, fog and scan bands. Its contents and the cube's edges
//     are turned by view.Yaw (or the store's Yaw). Nothing is drawn while the projector is off,
//     and while it starts up the picture rises from the floor ('reveal' in hologram.fs).
//     The box shows either the bird world or the store (see BoxMode). While it shows the store,
//     the bird world is also drawn into a small "garden camera" texture for the world map panel.
//     Before either, the shadows on the ground are drawn into a texture of their own (GroundShadows).
//  2. The room is drawn straight to the screen: the backdrop (the cabin, the table, the radio and the other
//     things on it), then the pedestal, its rocker switch and the projector's beams. They're lit by room.fs, which also gets
//     the box's own light while it's on. No glow or scanlines here.
//  3. The hologram texture is laid over the room through post.fs for glow and scanlines.
//     The camera always looks down on the pedestal, so nothing of the pedestal is ever in front of the hologram.
//  4. The name tags and chat labels (see ChatMessages), on top of the hologram, so its glow doesn't blur their letters.
//  5. The player's hands (see Hands), in the room's 3D space again, on top of the hologram.
//
// The Hologram View (the observer mode, see HoloCamera): as the camera steps into the garden, the cube's edges fade out,
// the fog moves out past the walls (the whole cube clear, the same patch as before, with a misty margin beyond; observer
// in hologram.fs), and the room behind it fades into a sky
// (HorizonSky: the time of day's sky with a misty treeline), whose horizon color the fog takes on, so the garden melts
// into it at every edge. Once the room is gone it isn't drawn.
//
// The pieces live in their own files: WorldDrawer (birds, food, floor...), FieldEdges (the cube's glowing edges and beams),
// StoreRenderer, Pedestal and Backdrop. This file sets up the passes and the shaders they share.
//
// Smooth edges: the window's anti-aliasing (MSAA) doesn't reach an off-screen texture, so instead the scene
// is drawn bigger than the screen (Quality: 2x on High, 1.5x on Medium, 1x on Low) and shrunk back down,
// which blends neighboring pixels together. Lower quality draws far fewer pixels.
public class HologramRenderer
{
    // LOOK SETTINGS (changed from the ImGui panel)
    public Vector3 HoloColor = new Vector3(0.36f, 0.86f, 0.82f);
    public float GlowStrength = 0.7f;          // the soft bloom post.fs spreads around bright things
    public float RimGlow = 0.45f;              // the hologram-colored rim on the edges of birds, rocks and feeders (hologram.fs)
    public float ScanlineStrength = 0.12f;
    public bool ShowProjector = true;          // the pedestal, its lens and the beams
    public float Quality = 2f;         // the hologram is drawn at this many times the screen size (1, 1.5 or 2; Esc menu Settings)
    public float WallStrength = 1f;    // the scanline walls of the field; 0 hides them
    public float EdgeWidth = 0.8f;     // things this close to a wall (box units) start turning into plain hologram (hologram.fs edge look)
    public float EdgeStrength = 1f;    // how strong that edge look is: 0 off, 1 normal, 2 strong
    public float LightningGlow = 1f;   // how much a lightning strike's glow lights the garden, fog and sky (Esc menu Settings: 1 soft, 0.5 faint, 0 off)

    private const int MaxSceneSize = 8192;    // biggest texture to ask the graphics card for
    private const float CurtainHeight = 1.7f; // how high the curtain of light rises up the cube's sides
    private const float HoloLightHeight = 0.3f;    // the hologram's light on the room comes from this far above its floor
    private static readonly Vector3 NightHaze = new Vector3(0.03f, 0.06f, 0.15f);    // the fog's haze at full night
    private const float NightHazeShare = 0.85f;                                       // how far toward it the haze goes
    private const float TwilightSkyHaze = 0.55f;    // at dawn, dusk and the blue hour the room view's haze takes the sky's horizon color, this bright (5.04)
    private const float TwilightSkyShare = 0.85f;   // how far toward it the haze goes at the peak of golden hour or the blue hour
    private const float CloudShadowDepth = 0.75f;    // how much of the sun a drifting cloud's shadow takes away (5.05)
    private const float NightShadowFade = 0.85f;    // at full night the shadows fade by this share (moonlight casts faint ones)
    private const float HawkWingspan = 9f;          // the Hawk's Shadow's size on the ground, world units (its shape: HawkSilhouette.cs)
    // LIGHTNING (5.29): a strike's soft glow lifts the light all around and the fog (Weather.Flash; the sky's own glow is in horizon.fs)
    private static readonly Vector3 FlashColor = new Vector3(0.62f, 0.68f, 0.85f);    // a cool blue-white
    private const float FlashLight = 0.28f;         // at a full close strike, this much of it is added to the light from all around
    private const float FlashHaze = 0.16f;          // ...and to the fog's haze

    public Shader HoloShader { get; private set; }
    private Shader grainShader;    // seed grains, many in one draw (grain.vs with hologram.fs); gets the same uniforms as HoloShader
    public Shader BirdShader { get; private set; }    // the storybook birds (bird.vs with hologram.fs); gets the same uniforms too
    private Shader postShader;
    private RenderTexture2D sceneTarget;
    private readonly HawkSilhouette hawkSilhouette = new();

    // GARDEN CAMERA: a fixed camera looking down into the bird world, used while the box shows the store
    public const int FeedSize = 200;
    public RenderTexture2D FeedTexture { get; private set; }
    private Camera3D feedCamera = new Camera3D
    {
        Position = new Vector3(0f, 8f, 10f),
        Target = new Vector3(0f, 0.5f, 0f),
        Up = Vector3.UnitY,
        FovY = 42f,
        Projection = CameraProjection.Perspective
    };

    private readonly Pedestal pedestal = new Pedestal();
    private readonly ControlDeck deck = new ControlDeck();
    private readonly DayDial dayDial = new DayDial();
    private readonly StoreRenderer storeRenderer = new StoreRenderer();
    private readonly WorldDrawer worldDrawer = new WorldDrawer();
    private readonly FieldEdges fieldEdges = new FieldEdges();
    private readonly HorizonSky sky = new HorizonSky();
    private readonly SkyOrbs skyOrbs = new SkyOrbs();    // the sun and moon under the cube's ceiling in the room view (5.06)
    public Backdrop Backdrop { get; } = new Backdrop();
    public ChatMessages ChatMessages { get; } = new ChatMessages();
    public Feather? HoveredFeather { get => worldDrawer.HoveredFeather; set => worldDrawer.HoveredFeather = value; }
    public Feeder? HoveredFeeder { get => worldDrawer.HoveredFeeder; set => worldDrawer.HoveredFeeder = value; }

    // Shader uniform locations
    private HoloUniforms holoUniforms = null!, grainUniforms = null!, birdUniforms = null!, rockUniforms = null!, feederUniforms = null!;
    private Shader rockShader;                        // hologram.fs with ROCKS (RockDrawing.cs)
    private Shader feederShader;                      // and with FEEDERS (FeederModel.cs)
    private readonly FeederModel feeders = new();     // shared by the bird world and the store
    private const float RockRim = 0.45f;              // share of the rim glow rocks get, so stone looks solid
    private DayLight light = DayLight.Noon;    // this frame's light inside the hologram
    private Vector3 haze;                      // this frame's fog haze (SetHologramUniforms); the sky's horizon in the Hologram View
    private bool weatherShows;                 // false while the Designer is open (its birb is always seen at a clear midday)
    private float flash;                       // this frame's lightning glow, softened by the Settings switch (0 none)
    private int locResolution, locPostTime, locGlow, locScanlines, locAlphaFix;

    public void Load(ViewWindow view)
    {
        HoloShader = Raylib.LoadShader(Assets.PathTo("shaders/hologram.vs"), Assets.PathTo("shaders/hologram.fs"));
        holoUniforms = new HoloUniforms(HoloShader);

        // Raylib finds grain.vs's per-grain transform (instanceTransform) by its name on its own
        grainShader = Raylib.LoadShader(Assets.PathTo("shaders/grain.vs"), Assets.PathTo("shaders/hologram.fs"));
        grainUniforms = new HoloUniforms(grainShader);
        Raylib.SetShaderValue(grainShader, Raylib.GetShaderLocation(grainShader, "useVertexColor"), 1, ShaderUniformDataType.Int);

        // hologram.fs again with STORYBOOK defined, which leaves out the ground and water (the #define must follow the #version line)
        string birdCode = File.ReadAllText(Assets.PathTo("shaders/hologram.fs")).Replace("#version 330", "#version 330\n#define STORYBOOK");
        BirdShader = Raylib.LoadShaderFromMemory(File.ReadAllText(Assets.PathTo("shaders/bird.vs")), birdCode);
        birdUniforms = new HoloUniforms(BirdShader);

        // And with ROCKS: stone, moss and lichen
        string rockCode = File.ReadAllText(Assets.PathTo("shaders/hologram.fs")).Replace("#version 330", "#version 330\n#define ROCKS");
        rockShader = Raylib.LoadShaderFromMemory(File.ReadAllText(Assets.PathTo("shaders/hologram.vs")), rockCode);
        rockUniforms = new HoloUniforms(rockShader);

        // And with FEEDERS: weathered wood, painted ports and single seeds
        string feederCode = File.ReadAllText(Assets.PathTo("shaders/hologram.fs")).Replace("#version 330", "#version 330\n#define FEEDERS");
        feederShader = Raylib.LoadShaderFromMemory(File.ReadAllText(Assets.PathTo("shaders/hologram.vs")), feederCode);
        feederUniforms = new HoloUniforms(feederShader);
        feeders.Load(feederShader);

        postShader = Raylib.LoadShader(Assets.PathTo("shaders/post.vs"), Assets.PathTo("shaders/post.fs"));
        locResolution = Raylib.GetShaderLocation(postShader, "resolution");
        locPostTime = Raylib.GetShaderLocation(postShader, "time");
        locGlow = Raylib.GetShaderLocation(postShader, "glowStrength");
        locScanlines = Raylib.GetShaderLocation(postShader, "scanlineStrength");
        locAlphaFix = Raylib.GetShaderLocation(postShader, "alphaFix");

        LoadingScreen.Show();    // the shaders: slow the first time after an update or a new graphics driver
        hawkSilhouette.Load();
        fieldEdges.Load();
        sky.Load();
        skyOrbs.Load();
        worldDrawer.Load(HoloShader, grainShader, rockShader, feeders, view);
        LoadingScreen.Show();
        ChatMessages.LoadModels(HoloShader);
        storeRenderer.Load(HoloShader, grainShader, feeders, worldDrawer);    // after the WorldDrawer, whose seed models it uses
        LoadingScreen.Show();
        Backdrop.Load();
        LoadingScreen.Show();
        pedestal.Load(Backdrop.RoomShader);    // after the Backdrop, whose room shader it uses
        deck.Load(Backdrop.RoomShader);
        dayDial.Load(Backdrop.RoomShader);
        FeedTexture = Raylib.LoadRenderTexture(FeedSize, FeedSize);
    }

    public void Unload()
    {
        worldDrawer.Unload();
        hawkSilhouette.Unload();
        fieldEdges.Unload();
        sky.Unload();
        skyOrbs.Unload();
        pedestal.Unload();
        deck.Unload();
        dayDial.Unload();
        storeRenderer.Unload();
        Backdrop.Unload();
        Raylib.UnloadRenderTexture(FeedTexture);
        ChatMessages.Unload();
        Raylib.UnloadShader(HoloShader);
        Raylib.UnloadShader(grainShader);
        Raylib.UnloadShader(BirdShader);
        Raylib.UnloadShader(rockShader);
        feeders.Unload();
        Raylib.UnloadShader(feederShader);
        Raylib.UnloadShader(postShader);
        if (sceneTarget.Id != 0) Raylib.UnloadRenderTexture(sceneTarget);
    }

    // Which pass of the last Draw was slowest (for the slow-frame log). Times are on the CPU side: a pass that waits
    // for the graphics card shows up as slow even when the card is what's busy.
    public readonly FramePhases Phases = new();

    // While the Birb Designer is open, its birb is drawn in place of the world's food, feathers and birds.
    public void Draw(HoloCamera holoCamera, ViewWindow view, BoxMode mode, SeedStore store, Bird? selected, Bird? hovered,
                     BirbDesigner designer, ITableSet tableSet, Projector projector, Hands hands, Rocker rocker)
    {
        Phases.Begin();
        int width = Raylib.GetRenderWidth();
        int height = Raylib.GetRenderHeight();
        float scale = Quality;
        while (scale > 1f && (width * scale > MaxSceneSize || height * scale > MaxSceneSize)) scale -= 0.5f;
        Camera3D roomCamera = holoCamera.Camera;
        Camera3D camera = holoCamera.HologramCamera;    // everything in the hologram pass is seen through this one
        if (Tofu.On && !mode.InStore && !designer.IsOpen)
        {
            DrawTofu(holoCamera, view, selected, hovered, projector, rocker, mode, (int)(width * scale), (int)(height * scale));
            return;
        }

        // The birds and the store follow the time of day, dimmed under cloud; the Birb Designer always shows its birb at midday
        weatherShows = !designer.IsOpen;
        light = weatherShows ? Weather.Instance.Overcast(WorldClock.Instance.Light) : DayLight.Noon;
        flash = weatherShows ? Weather.Instance.Flash * LightningGlow : 0f;
        if (weatherShows)
        {
            WorldClock clock = WorldClock.Instance;
            Weather weather = Weather.Instance;
            sky.Refresh(clock.Days, clock.SunElevation, clock.SunDirection, clock.MoonSkyDirection, clock.MoonLit, light, weather.Cloud, weather.Storm, HoloColor);
            sky.SetClouds(weather.Cover, weather.CloudDrift, view.Center);
            sky.SetLightning(flash, weather.StrikeDirection, weather.StrikeDistance, weather.StrikeBolt ? flash : 0f, weather.StrikeSeed);
            sky.SetRainbow(weather.Rainbow, weather.RainFront);
            skyOrbs.Refresh(clock, weather.Cloud, view, HoloColor);
        }
        else
        {
            sky.Refresh(0.5, 45f, DayLight.Noon.Direction, -DayLight.Noon.Direction, 1f, light, cloud: 0f, storm: 0f, HoloColor);
            sky.SetClouds(0f, Vector2.Zero, view.Center);
            sky.SetLightning(0f, Vector2.UnitX, 1f, 0f, 0f);
            sky.SetRainbow(0f, Vector2.UnitX);
        }
        light.Ambient += FlashColor * FlashLight * flash;    // after the sky's colors, which take their own glow in horizon.fs
        EnsureTargetSize((int)(width * scale), (int)(height * scale));
        Phases.Mark("sky and target");

        // These draw into their own small textures, so they must happen before the scene pass.
        ChatMessages.PrepareTextures();
        if (mode.InStore) storeRenderer.PrepareLettering(store.Keeper.Name);
        Phases.Mark("label textures");
        if (projector.Showing && !designer.IsOpen) worldDrawer.Shadows.Refresh(view, light, Weather.Instance.Cloud);
        if (projector.Showing) hawkSilhouette.Refresh();
        Phases.Mark("ground shadows");
        if (mode.InStore && projector.Showing) DrawGardenCamera(view, selected);
        Phases.Mark("garden camera");

        float immersion = holoCamera.Immersion;
        SetHologramUniforms(camera, view, mode.Swallow, projector.Cube, edges: !mode.InStore, immersion, clouds: !mode.InStore);    // the store has no edge look, and a roof
        fieldEdges.SetUniforms(camera, view.Height);

        // The bezel ring, the cube and its beams all turn with the box (the birds and the store share one turn)
        float ringYaw = view.Yaw;

        Raylib.BeginTextureMode(sceneTarget);
            Raylib.ClearBackground(Color.Blank);
            if (projector.Showing)
            {
                Rlgl.SetLineWidth(scale);    // so wire outlines aren't thinner when the scene is drawn bigger
                Raylib.BeginMode3D(camera);
                    if (mode.InStore)
                    {
                        storeRenderer.Draw(store, letters: projector.Cube * (1f - mode.Swallow));
                        SetHologramUniforms(camera, view, mode.Swallow, projector.Cube, edges: false, immersion, clouds: false);    // the store changed the turn to its own
                    }
                    else
                    {
                        worldDrawer.DrawFloor(view, plain: designer.IsOpen);
                        // The sun and moon: only in the room view, fading as the camera dives in and while the scene switches
                        if (!designer.IsOpen) skyOrbs.Draw(camera, view, projector.Cube * (1f - immersion) * (1f - mode.Swallow));
                        if (designer.IsOpen) designer.DrawPreview(view);
                        else worldDrawer.DrawContents(view, view.SceneToBox(camera.Position), selected, hovered, Palette.ToColor(HoloColor));
                    }
                    fieldEdges.Draw(view.HalfWidth, view.Height, ringYaw, CurtainHeight, projector.Cube, HoloColor, WallStrength, camera.Position,
                                    shown: 1f - immersion);
                    if (!designer.IsOpen && !mode.InStore) ChatMessages.DrawMarksAndSleepers(camera, view, HoloColor);
                Raylib.EndMode3D();
                Rlgl.SetLineWidth(1f);
            }
        Raylib.EndTextureMode();
        Phases.Mark("hologram pass");

        // The box's light on the room: from the hologram (as far as the cube is up) and from the lens
        Vector3 lens = Pedestal.LensSpot();
        Vector3 holoLight = new Vector3(0f, holoCamera.HoloFloorY + HoloLightHeight * holoCamera.HoloScale, 0f);
        Backdrop.SetProjectorLights(holoLight, HoloColor * projector.Cube, lens, HoloColor * projector.Beams, Pedestal.LightReach(view));
        tableSet.LightRoom(Backdrop);    // the TV screen's light, or none

        // Standing in the garden the room has faded away completely, so only its haze is drawn
        if (immersion >= 0.999f) Raylib.ClearBackground(Color.Blank);
        else Backdrop.Draw(roomCamera, Pedestal.HalfSize, tableSet);
        Phases.Mark("room");
        if (ShowProjector && immersion < 0.999f)
        {
            Raylib.BeginMode3D(roomCamera);
                pedestal.Draw(Backdrop, view, ringYaw, Palette.ToColor(HoloColor), projector);
                deck.Draw(Backdrop, Palette.ToColor(HoloColor), projector);
                rocker.Draw(Backdrop, mode.Heading, projector.Lens, Palette.ToColor(HoloColor));
                dayDial.Draw(Backdrop, WorldClock.Instance, projector);
                if (projector.Beams > 0f)
                {
                    // The beams reach the cube's floor corners as it is right now, grown or on the pedestal
                    FieldEdges.DrawProjection(lens, view.HalfWidth * holoCamera.HoloScale, ringYaw, holoCamera.HoloFloorY,
                                              HoloColor, projector.Beams, roomCamera.Position);
                }
            Raylib.EndMode3D();
        }
        Phases.Mark("puck, deck and beams");

        if (immersion > 0f) sky.Draw(camera, view.Yaw, HoloColor, immersion);
        Phases.Mark("Hologram View sky");

        // The scene's colors are already multiplied by their alpha, so it's laid over the backdrop
        // with premultiplied blending. The post shader is given the screen size, not the scene texture's,
        // so the glow spreads the same distance either way.
        SetPostUniforms(width, height, immersion);
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.BeginShaderMode(postShader);
            // Render textures are stored upside down, so flip the source height.
            Rectangle source = new Rectangle(0, 0, sceneTarget.Texture.Width, -sceneTarget.Texture.Height);
            Rectangle dest = new Rectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
            Raylib.DrawTexturePro(sceneTarget.Texture, source, dest, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Raylib.EndBlendMode();
        Phases.Mark("glow and scanlines");

        // 4. The labels, seen through the hologram's camera
        if (projector.Showing && !designer.IsOpen && !mode.InStore)
        {
            Raylib.BeginMode3D(camera);
                ChatMessages.DrawText(camera, view);
            Raylib.EndMode3D();
        }
        Phases.Mark("labels");

        // 5. The hands, in front of the hologram. Laying the hologram over the room didn't touch the room's depth,
        //    so the radio and the pedestal still hide whatever part of a hand is behind them.
        //    On the menu's Hands page the menu draws them instead, over its shade.
        handsCamera = roomCamera;
        if (!GameEngine.Instance.Menu.ShowingHands) DrawHands(hands);
        Phases.Mark("hands");
        Phases.Finish();
    }

    // The hands in the room's 3D space, as the room was last seen.
    private Camera3D handsCamera;
    public void DrawHands(Hands hands)
    {
        Raylib.BeginMode3D(handsCamera);
            hands.Draw(Backdrop);
        Raylib.EndMode3D();
    }

    // The tofu test (Birb Engine Tofu, F7): the garden as plain blocks (WorldDrawer.DrawTofu) into the scene texture, laid
    // over a flat background with no glow or scanlines. Of the room only the device's controls stay (pedestal, deck,
    // switch, dial); no cabin, table, sky, sun and moon, chat lines or hands. Name tags stay:
    // which bird is which is information.
    private void DrawTofu(HoloCamera holoCamera, ViewWindow view, Bird? selected, Bird? hovered, Projector projector, Rocker rocker,
                          BoxMode mode, int targetWidth, int targetHeight)
    {
        EnsureTargetSize(targetWidth, targetHeight);
        ChatMessages.PrepareTextures();    // the name tags; must be made outside any other texture drawing
        float immersion = holoCamera.Immersion;
        Raylib.BeginTextureMode(sceneTarget);
            Raylib.ClearBackground(Color.Blank);
            if (projector.Showing)
            {
                Raylib.BeginMode3D(holoCamera.HologramCamera);
                    worldDrawer.DrawTofu(view, selected, hovered, wallsShown: (1f - immersion) * projector.Cube);
                Raylib.EndMode3D();
            }
        Raylib.EndTextureMode();
        Phases.Mark("tofu garden");

        Raylib.ClearBackground(Tofu.Background);
        if (ShowProjector && immersion < 0.999f)
        {
            Raylib.BeginMode3D(holoCamera.Camera);
                pedestal.Draw(Backdrop, view, view.Yaw, Tofu.You, projector);
                deck.Draw(Backdrop, Tofu.You, projector);
                rocker.Draw(Backdrop, mode.Heading, projector.Lens, Tofu.You);
                dayDial.Draw(Backdrop, WorldClock.Instance, projector);
            Raylib.EndMode3D();
        }
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
            Rectangle source = new Rectangle(0, 0, sceneTarget.Texture.Width, -sceneTarget.Texture.Height);
            Rectangle dest = new Rectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
            Raylib.DrawTexturePro(sceneTarget.Texture, source, dest, Vector2.Zero, 0f, Color.White);
        Raylib.EndBlendMode();
        if (projector.Showing)
        {
            Raylib.BeginMode3D(holoCamera.HologramCamera);
                ChatMessages.DrawText(holoCamera.HologramCamera, view, namesOnly: true);
            Raylib.EndMode3D();
        }
        Phases.Mark("tofu controls");
        Phases.Finish();
    }

    // The bird world as seen by the fixed garden camera, drawn into FeedTexture.
    // Clear background, the same hologram shader and fog, no glowing edges.
    private void DrawGardenCamera(ViewWindow view, Bird? selected)
    {
        SetHologramUniforms(feedCamera, view, swallow: 0f, reveal: 1f, observer: 0f);
        Raylib.BeginTextureMode(FeedTexture);
            Raylib.ClearBackground(new Color(12, 16, 22, 255));
            Raylib.BeginMode3D(feedCamera);
                worldDrawer.DrawFloor(view);
                worldDrawer.DrawContents(view, view.SceneToBox(feedCamera.Position), selected, hovered: null, Palette.ToColor(HoloColor));
            Raylib.EndMode3D();
        Raylib.EndTextureMode();
    }

    // Additive blending makes overlapping glow brighter; skipping depth writes
    // keeps the see-through glow from hiding things behind it.
    public static void BeginGlowDrawing()
    {
        Rlgl.DrawRenderBatchActive();
        Raylib.BeginBlendMode(BlendMode.Additive);
        Rlgl.DisableDepthMask();
    }

    public static void EndGlowDrawing()
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Raylib.EndBlendMode();
    }

    // ---------------- SETUP HELPERS ----------------

    // reveal: how far the projector has the picture up (see hologram.fs); 1 when fully on.
    // Every hologram shader gets the same values, so grains, rocks and storybook birds fog and tint like everything else.
    // The light comes from this frame's DayLight: its direction is turned with the hologram, since the sun stays put
    // in the bird world while the ring turns it.
    // edges: whether things near the walls get the edge look (off for the store, whose floor runs into the fog).
    // observer: how far the camera has stepped into the garden (the Hologram View). The edge look fades away with it
    // (no wall should show), the fog moves out past the walls (see hologram.fs), and its haze becomes the sky's horizon color.
    // clouds: whether the drifting clouds' shadows fall here (not in the store, which has a roof, nor in the Designer).
    // The Hawk's Shadow falls in the same places.
    private void SetHologramUniforms(Camera3D camera, ViewWindow view, float swallow, float reveal, bool edges = true, float observer = 0f,
                                     bool clouds = true)
    {
        float time = (float)Input.GetTime();
        haze = Vector3.Lerp(HoloColor * 0.3f, NightHaze, light.Darkness * NightHazeShare);
        // Dawn, dusk and the blue hour: the fog takes the sky's own color (rose, gold, violet), dimmed, so a warm
        // morning isn't framed in teal. Midday and full night keep their haze. twilight peaks at golden hour and halfway into the dark.
        float twilight = MathF.Max(light.Golden, 4f * light.Darkness * (1f - light.Darkness));
        haze = Vector3.Lerp(haze, sky.Horizon * TwilightSkyHaze, twilight * TwilightSkyShare);
        if (weatherShows) haze = Weather.Instance.Haze(haze, light);    // grayer under rain clouds
        haze = Vector3.Lerp(haze, sky.Horizon, observer);               // standing in the garden, things fade into the sky
        haze += FlashColor * FlashHaze * flash;                         // a lightning strike glows in the fog
        Vector3 lightDir = Vector3.Transform(light.Direction, Matrix4x4.CreateRotationY(view.Yaw));
        float edgeStrength = (edges ? EdgeStrength : 0f) * (1f - observer);

        // The clouds' shadows: fading as the deck closes over (the whole sky is shade then, already in the light)
        // and mostly gone at night
        float cover = 0f, shadow = 0f;
        Vector2 drift = Vector2.Zero;
        if (clouds && weatherShows)
        {
            Weather weather = Weather.Instance;
            cover = weather.Cover;
            drift = weather.CloudDrift;
            shadow = CloudShadowDepth * (1f - weather.Cloud) * (1f - NightShadowFade * light.Darkness);
        }
        // The Hawk's Shadow, while one is overhead (only in the bird world, where the clouds' shadows fall too)
        Vector4 hawk = Vector4.Zero;
        Vector2 hawkDir = Vector2.UnitY;
        if (clouds && weatherShows && HawkShadow.Active is HawkShadow h)
        {
            hawk = new Vector4(h.Position.X, h.Position.Y, HawkWingspan, h.Strength);
            hawkDir = h.Direction;
        }
        var shared = new SharedValues(light, lightDir, haze, edgeStrength, observer, cover, drift, shadow, hawk, hawkDir, sky);
        holoUniforms.Set(camera, view, swallow, reveal, HoloColor, RimGlow, time, EdgeWidth, shared);
        grainUniforms.Set(camera, view, swallow, reveal, HoloColor, RimGlow, time, EdgeWidth, shared);
        birdUniforms.Set(camera, view, swallow, reveal, HoloColor, RimGlow, time, EdgeWidth, shared);
        rockUniforms.Set(camera, view, swallow, reveal, HoloColor, RimGlow * RockRim, time, EdgeWidth, shared);
        feederUniforms.Set(camera, view, swallow, reveal, HoloColor, RimGlow * RockRim, time, EdgeWidth, shared);
    }

    // This frame's values that depend on the time of day, the weather and where the camera is, handed to each hologram shader
    private readonly record struct SharedValues(DayLight Light, Vector3 SceneLightDir, Vector3 Haze, float EdgeStrength, float Observer,
                                                float CloudCover, Vector2 CloudDrift, float CloudShadow, Vector4 Hawk, Vector2 HawkDir, HorizonSky Sky);

    // The uniforms every hologram shader shares, found once per shader
    private class HoloUniforms
    {
        private readonly Shader shader;
        private readonly int origin, boxYaw, halfWidth, fogStart, swallow, reveal, cubeHeight, viewCenter, viewZoom, viewPos, holoColor, rimGlow, time, isFloor;
        private readonly int lightDir, ambientLight, directLight, hazeColor, edgeWidth, edgeStrength, observer, worldHalf, lampColor, selfLit;
        private readonly int skyZenith, skyHorizon, sunGlow, highGlow, skySunDir;
        private readonly int shadeColor, golden, nightLevel, cloudCover, cloudDrift, cloudShadow, hawkShadow, hawkDir, hawkMap;

        public HoloUniforms(Shader shader)
        {
            this.shader = shader;
            origin = Raylib.GetShaderLocation(shader, "holoOrigin");
            boxYaw = Raylib.GetShaderLocation(shader, "boxYaw");
            halfWidth = Raylib.GetShaderLocation(shader, "holoHalfWidth");
            fogStart = Raylib.GetShaderLocation(shader, "fogStart");
            swallow = Raylib.GetShaderLocation(shader, "swallow");
            reveal = Raylib.GetShaderLocation(shader, "reveal");
            cubeHeight = Raylib.GetShaderLocation(shader, "cubeHeight");
            viewCenter = Raylib.GetShaderLocation(shader, "viewCenter");
            viewZoom = Raylib.GetShaderLocation(shader, "viewZoom");
            viewPos = Raylib.GetShaderLocation(shader, "viewPos");
            holoColor = Raylib.GetShaderLocation(shader, "holoColor");
            rimGlow = Raylib.GetShaderLocation(shader, "rimGlow");
            time =Raylib.GetShaderLocation(shader, "time");
            isFloor = Raylib.GetShaderLocation(shader, "isFloor");
            lightDir = Raylib.GetShaderLocation(shader, "lightDir");
            ambientLight = Raylib.GetShaderLocation(shader, "ambientLight");
            directLight = Raylib.GetShaderLocation(shader, "directLight");
            hazeColor = Raylib.GetShaderLocation(shader, "hazeColor");
            edgeWidth = Raylib.GetShaderLocation(shader, "edgeWidth");
            edgeStrength = Raylib.GetShaderLocation(shader, "edgeStrength");
            observer = Raylib.GetShaderLocation(shader, "observer");
            worldHalf = Raylib.GetShaderLocation(shader, "worldHalf");
            lampColor = Raylib.GetShaderLocation(shader, "lampColor");
            selfLit = Raylib.GetShaderLocation(shader, "selfLit");
            shadeColor = Raylib.GetShaderLocation(shader, "shadeColor");
            golden = Raylib.GetShaderLocation(shader, "golden");
            nightLevel = Raylib.GetShaderLocation(shader, "nightLevel");
            cloudCover = Raylib.GetShaderLocation(shader, "cloudCover");
            cloudDrift = Raylib.GetShaderLocation(shader, "cloudDrift");
            cloudShadow = Raylib.GetShaderLocation(shader, "cloudShadow");
            hawkShadow = Raylib.GetShaderLocation(shader, "hawkShadow");
            skyZenith = Raylib.GetShaderLocation(shader, "skyZenith");
            skyHorizon = Raylib.GetShaderLocation(shader, "skyHorizon");
            sunGlow = Raylib.GetShaderLocation(shader, "sunGlow");
            highGlow = Raylib.GetShaderLocation(shader, "highGlow");
            skySunDir = Raylib.GetShaderLocation(shader, "skySunDir");
            hawkDir = Raylib.GetShaderLocation(shader, "hawkDir");
            hawkMap = Raylib.GetShaderLocation(shader, "hawkMap");
        }

        public void Set(Camera3D camera, ViewWindow view, float swallowAmount, float revealAmount, Vector3 color, float rimGlowAmount, float seconds,
                        float edgeWidthAmount, SharedValues v)
        {
            DayLight light = v.Light;
            Raylib.SetShaderValue(shader, origin, Vector3.Zero, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, boxYaw, view.Yaw, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, halfWidth, view.HalfWidth, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, fogStart, view.FogStart, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, swallow, swallowAmount, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, reveal, revealAmount, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, cubeHeight, view.Height, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, viewCenter, view.Center, ShaderUniformDataType.Vec2);
            Raylib.SetShaderValue(shader, viewZoom, view.Zoom, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, viewPos, camera.Position, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, holoColor, color, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, rimGlow, rimGlowAmount, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, time, seconds, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, isFloor, 0, ShaderUniformDataType.Int);
            Raylib.SetShaderValue(shader, lightDir, v.SceneLightDir, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, ambientLight, light.Ambient, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, directLight, light.Direct, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, hazeColor, v.Haze, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, edgeWidth, edgeWidthAmount, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, edgeStrength, v.EdgeStrength, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, observer, v.Observer, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, worldHalf, World.Instance.HalfSize + WorldDrawer.ApronWidth(view), ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, lampColor, Vector3.Zero, ShaderUniformDataType.Vec3);    // only the store lights its lamp
            Raylib.SetShaderValue(shader, selfLit, 0f, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, shadeColor, light.Shade, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, golden, light.Golden, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, nightLevel, light.Darkness, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, cloudCover, v.CloudCover, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, cloudDrift, v.CloudDrift, ShaderUniformDataType.Vec2);
            Raylib.SetShaderValue(shader, cloudShadow, v.CloudShadow, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, hawkShadow, v.Hawk, ShaderUniformDataType.Vec4);
            Raylib.SetShaderValue(shader, skyZenith, v.Sky.Zenith, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, skyHorizon, v.Sky.Horizon, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, sunGlow, v.Sky.Glow, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, highGlow, v.Sky.HighGlow, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, skySunDir, v.Sky.SunDirection, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, hawkDir, v.HawkDir, ShaderUniformDataType.Vec2);
            Raylib.SetShaderValue(shader, hawkMap, HawkSilhouette.Slot, ShaderUniformDataType.Int);
        }
    }

    // alphaFix: how far the camera has stepped into the garden (see post.fs)
    private void SetPostUniforms(int width, int height, float alphaFix)
    {
        Raylib.SetShaderValue(postShader, locResolution, new Vector2(width, height), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(postShader, locPostTime, (float)Input.GetTime(), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(postShader, locGlow, GlowStrength, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(postShader, locScanlines, ScanlineStrength, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(postShader, locAlphaFix, alphaFix, ShaderUniformDataType.Float);
    }

    // Recreate the off-screen texture when the window size changes (resize or fullscreen).
    private void EnsureTargetSize(int width, int height)
    {
        if (sceneTarget.Id != 0 && sceneTarget.Texture.Width == width && sceneTarget.Texture.Height == height)
        {
            return;
        }
        if (sceneTarget.Id != 0) Raylib.UnloadRenderTexture(sceneTarget);
        sceneTarget = Raylib.LoadRenderTexture(width, height);
        Raylib.SetTextureFilter(sceneTarget.Texture, TextureFilter.Bilinear);
    }
}
