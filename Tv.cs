using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The little CRT TV that can stand in the radio's place (Esc menu, Settings): a black plastic set after a
// 1990s 13-inch portable, at true size (about 33 cm wide, 1 unit is about 7.5 cm). A rounded front bezel, a deep
// tapered back for the tube, a curved glass screen, and a strip of buttons under it:
//   [power]   [vol -] [vol +] [ch -] [ch +]   [standby light] [sensor]
// Buttons press on click (volume and channel repeat while held); the wheel over the TV turns the volume.
// Channels (TvChannels) show public-domain shows from the Internet Archive or your own videos, played by
// TvPlayer onto the screen; a channel with nothing on, or one still tuning in, shows snow with hiss.
// Changing channel or volume shows the green on-screen readout. The picture's light falls on the room
// (Backdrop.SetScreenLight).
//
// It's part of the room (drawn in Backdrop's pass, lit by room.fs). Local positions: X across the front,
// Y up from the tabletop, Z out toward the viewer, the same as the radio.
public class Tv : ITableSet
{
    // WHERE IT SITS: the radio's spot, nudged right so its wider cabinet keeps the same gap to the pedestal
    private static readonly Vector3 Spot = new Vector3(10.9f, Backdrop.TableY, -0.5f);
    private const float YawDegrees = -22f;

    // SHAPE (local units)
    private const float Width = 4.4f, Height = 4.0f, FeetHeight = 0.1f;
    private const float ShellBack = -0.8f, Front = 0.8f;      // the front shell, before the tube's back
    private const float BezelFront = Front + 0.1f;
    private const float CornerRadius = 0.3f;
    private const float ScreenY = 2.45f, ScreenHalfWidth = 1.65f, ScreenHalfHeight = 1.24f;    // 4:3
    private const float GlassEdgeZ = BezelFront + 0.01f, GlassBulge = 0.09f;
    private const float FrameZ = BezelFront + 0.03f;           // front of the dark frame around the glass
    private const float ControlY = 0.72f;
    private const float PowerX = -1.65f, PowerHalfWidth = 0.21f, PowerHalfHeight = 0.1f;
    private static readonly float[] SmallButtonX = { -0.6f, -0.2f, 0.2f, 0.6f };    // vol -, vol +, ch -, ch +
    private const float SmallButtonRadius = 0.1f;
    private const float ButtonDepth = 0.07f, ButtonTravel = 0.04f;
    private const float LampX = 1.2f, SensorX = 1.65f;

    // FEEL
    private const float StartVolume = 0.6f;
    private const float VolumeStep = 0.05f;
    private const float RepeatDelay = 0.4f, RepeatGap = 0.12f;    // a held button repeats after this, then every gap
    private const float LabelLinger = 1.5f;
    private const float ReadoutTime = 3f;                         // seconds the green channel / volume readout stays
    public const int LowestChannel = 2, HighestChannel = 13;

    // SOUND
    private const float SnowLevel = 0.45f;       // the hiss at full volume
    private const float DuckedShare = 0.35f;     // behind the Esc menu
    private const float ObserverShare = 0.6f;    // standing in the garden
    private const float DuckRate = 3f;
    private const float WarmUpRate = 1.3f;       // the picture opens from a line over about 0.8 s
    private const float CoolDownRate = 3.5f;     // and collapses faster

    // SCREEN PICTURE
    private const int ScreenPixelsWide = 320, ScreenPixelsHigh = 240;
    private const int SnowWide = 160, SnowHigh = 120;            // the snow's grain, stretched 2x
    private const float SnowFrameGap = 1f / 30f;
    private static readonly Vector3 SnowLight = new Vector3(0.62f, 0.68f, 0.8f);    // the snow's cool light on the room
    private const float RoomLightStrength = 0.45f;

    // COLORS
    private static readonly Color Plastic = new Color(30, 30, 32, 255);
    private static readonly Color PlasticDark = new Color(18, 18, 20, 255);
    private static readonly Color ButtonGray = new Color(44, 44, 47, 255);
    private static readonly Color MarkGray = new Color(150, 150, 152, 255);
    private static readonly Color GlassOff = new Color(34, 39, 37, 255);
    private static readonly Color LampOn = new Color(255, 70, 50, 255);
    private static readonly Color LampOff = new Color(70, 20, 18, 255);
    private static readonly Color Readout = new Color(90, 255, 110, 255);

    // TURNING local positions into the room
    private static readonly Matrix4x4 TurnMatrix = Matrix4x4.CreateRotationY(YawDegrees * Raylib.DEG2RAD);
    private static readonly Matrix4x4 UnturnMatrix = Matrix4x4.CreateRotationY(-YawDegrees * Raylib.DEG2RAD);
    private static readonly Vector3 Right = Vector3.Transform(Vector3.UnitX, TurnMatrix);
    private static readonly Vector3 Forward = Vector3.Transform(Vector3.UnitZ, TurnMatrix);

    private enum Part { None, Body, Screen, Power, VolumeDown, VolumeUp, ChannelDown, ChannelUp }

    // STATE
    public bool On { get; private set; }
    public float Volume = StartVolume;
    public int Channel = 3;
    public float Warmth { get; private set; }    // 0 off, 1 the picture fully open
    private float duck = 1f;
    private Part hovered = Part.None;
    private Part held = Part.None;
    private float heldFor;                       // seconds the held button has been down
    private float nextRepeat;
    private readonly float[] push = new float[8];    // per Part: 0 up, 1 pushed in
    private float labelTimer;
    private float channelReadout, volumeReadout;     // seconds left on each green readout
    private float roll;                              // where the snow's slow rolling band is
    private float flicker = 1f;                      // this frame's snow brightness, for the room light

    // BROADCAST
    private readonly TvChannels channels = new TvChannels();
    private readonly TvPlayer player = new TvPlayer();
    private TvProgram? playing;                      // the program the player was last told to play
    private TvChannel? playingChannel;
    private int failsInARow;
    private Vector3 pictureLight = Vector3.One;      // the picture's average color, for the room light

    // DRAWING RESOURCES
    private Music hiss;
    private Texture2D video;
    private RenderTexture2D screen;
    private Texture2D snow;
    private readonly byte[] snowPixels = new byte[SnowWide * SnowHigh];
    private readonly Random random = new Random();
    private double snowMadeAt;

    public bool UsingMouse => hovered != Part.None || held != Part.None;
    public float Heard => On ? Volume * Volume * Warmth : 0f;
    public Vector3 ShadowCenter => ToScene(0f, 0.02f, -1.0f);
    public float ShadowRadius => 2.4f;

    public void Load()
    {
        hiss = Raylib.LoadMusicStream(Assets.PathTo("sounds/radio_static.wav"));
        Raylib.SetMusicVolume(hiss, 0f);
        Raylib.PlayMusicStream(hiss);

        screen = Raylib.LoadRenderTexture(ScreenPixelsWide, ScreenPixelsHigh);
        Raylib.SetTextureFilter(screen.Texture, TextureFilter.Bilinear);
        Image image = Raylib.GenImageColor(SnowWide, SnowHigh, Color.Black);
        Raylib.ImageFormat(ref image, PixelFormat.UncompressedGrayscale);
        snow = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(snow, TextureFilter.Point);

        channels.Load();
        player.Load();
    }

    public void Unload()
    {
        player.Dispose();
        if (video.Id != 0) Raylib.UnloadTexture(video);
        Raylib.UnloadMusicStream(hiss);
        Raylib.UnloadRenderTexture(screen);
        Raylib.UnloadTexture(snow);
    }

    // ---------------- UPDATE (no drawing) ----------------

    public void Update(float dt, bool ducked, float observer)
    {
        if (ducked)
        {
            hovered = Part.None;
            held = Part.None;
        }

        float warmTarget = On ? 1f : 0f;
        Warmth = Math.Clamp(Warmth + MathF.Sign(warmTarget - Warmth) * (On ? WarmUpRate : CoolDownRate) * dt, 0f, 1f);
        float duckTarget = ducked ? DuckedShare : 1f - (1f - ObserverShare) * observer;
        duck += (duckTarget - duck) * MathF.Min(1f, DuckRate * dt);

        // Buttons stay down while held and spring back once let go; held volume and channel buttons repeat
        for (int i = 0; i < push.Length; i++)
        {
            push[i] = held == (Part)i ? 1f : MathF.Max(0f, push[i] - dt * 8f);
        }
        if (held != Part.None && held != Part.Power)
        {
            heldFor += dt;
            if (heldFor >= nextRepeat)
            {
                Act(held, repeat: true);
                nextRepeat += RepeatGap;
            }
        }

        channelReadout = MathF.Max(0f, channelReadout - dt);
        volumeReadout = MathF.Max(0f, volumeReadout - dt);
        labelTimer = UsingMouse ? LabelLinger : MathF.Max(0f, labelTimer - dt);
        roll = (roll + dt * 0.09f) % 1f;

        channels.Update();
        UpdateBroadcast();
        // VLC's sound doesn't go through Raylib, so the master volume is applied here. VLC's own scale is
        // already gentle, so the volume knob is used straight (squaring it as well left the TV nearly silent).
        float vlcHeard = On ? Volume * Warmth : 0f;
        player.SetVolume(Tofu.On ? 0f : vlcHeard * duck * Sounds.Master);    // VLC is outside Raylib's master volume, which the tofu test mutes
        Raylib.SetMusicVolume(hiss, ShowingVideo ? 0f : Heard * duck * SnowLevel);
        Raylib.UpdateMusicStream(hiss);
    }

    private bool ShowingVideo => On && playing != null && player.HasPicture;

    // Keeps the player on whatever the tuned channel is broadcasting: starts it once the tube has warmed,
    // moves on when a show ends or won't play, and stops it when the set is off or the channel has nothing.
    private void UpdateBroadcast()
    {
        string? startError = player.TakeStartError();
        if (startError != null) EventLog.Add(startError);

        if (!On || !player.Ready)
        {
            StopPlaying();
            return;
        }
        if (Warmth < 0.3f) return;

        TvChannel? channel = channels.Get(Channel);
        if (channel == null)
        {
            StopPlaying();
            return;
        }

        if (channel == playingChannel)
        {
            bool failed = player.TakeFailed();
            if (failed || player.TakeEnded())
            {
                // A show that won't play waits a little longer each time, so a broken channel doesn't spin
                failsInARow = failed ? failsInARow + 1 : 0;
                if (failed) channel.RetryAt = TvChannels.Now + Math.Min(30, 2 * failsInARow);
                if (channel.Program == playing) channels.Advance(channel);
                playing = null;
            }
            else if (player.HasPicture)
            {
                failsInARow = 0;
                // A folder video's length is learned once it plays, so it ends on the channel's clock too
                if (playing != null && playing.Length <= 0 && player.LengthMs > 0 && channel.Program == playing)
                {
                    playing = playing with { Length = player.LengthMs / 1000.0 };
                    channel.Program = playing;
                }
            }
        }

        TvProgram? program = channels.Showing(channel);
        if (program == null)
        {
            StopPlaying();
            playingChannel = channel;
            return;
        }
        if (program != playing || channel != playingChannel)
        {
            player.Play(program.Source, TvChannels.Now - program.StartedAt);
            playing = program;
            playingChannel = channel;
        }
    }

    private void StopPlaying()
    {
        if (playing == null) return;
        player.Stop();
        playing = null;
        playingChannel = null;
    }

    // Switches on or off. On shows the channel readout, like a real set does.
    public void SetOn(bool on)
    {
        if (on == On) return;
        On = on;
        if (on)
        {
            channelReadout = ReadoutTime;
            channels.Load();    // new folders and lineup edits show up each time it's switched on, like the radio
        }
    }

    public void SwitchOff()
    {
        SetOn(false);
        held = Part.None;
        hovered = Part.None;
    }

    // Steps the channel, wrapping around the band.
    private void StepChannel(int step)
    {
        int count = HighestChannel - LowestChannel + 1;
        Channel = LowestChannel + ((Channel - LowestChannel + step) % count + count) % count;
        channelReadout = ReadoutTime;
        volumeReadout = 0f;
    }

    private void StepVolume(float step)
    {
        Volume = Math.Clamp(Volume + step, 0f, 1f);
        volumeReadout = ReadoutTime;
        channelReadout = 0f;
    }

    public void HandleInput(Ray ray, bool blocked)
    {
        if (held != Part.None && !Input.IsMouseButtonDown(MouseButton.Left)) held = Part.None;

        hovered = blocked && held == Part.None ? Part.None : PartUnderMouse(ray);
        if (hovered == Part.None && held == Part.None) return;

        if (held == Part.None && Input.IsMouseButtonPressed(MouseButton.Left)) Press(hovered);

        // The wheel anywhere over the set turns the volume, but only while it's on (there's nothing to show otherwise)
        float wheel = Input.GetMouseWheelMove();
        if (wheel != 0f && On) StepVolume(MathF.Sign(wheel) * VolumeStep);
    }

    // A button goes down: it acts once now, and the volume and channel ones again while held (see Update).
    private void Press(Part part)
    {
        if (part == Part.Body || part == Part.Screen) return;    // the cabinet and glass just keep the click off the hologram
        held = part;
        heldFor = 0f;
        nextRepeat = RepeatDelay;
        Sounds.PlayRadioButton();
        Act(part, repeat: false);
    }

    // What a button does. Volume and channel do nothing while the set is off.
    private void Act(Part part, bool repeat)
    {
        switch (part)
        {
            case Part.Power: if (!repeat) SetOn(!On); break;
            case Part.VolumeDown: if (On) StepVolume(-VolumeStep); break;
            case Part.VolumeUp: if (On) StepVolume(VolumeStep); break;
            case Part.ChannelDown: if (On) StepChannel(-1); break;
            case Part.ChannelUp: if (On) StepChannel(1); break;
        }
    }

    // Which part the mouse ray hits, tested in the set's own unturned space.
    private Part PartUnderMouse(Ray ray)
    {
        Ray local = new Ray(Vector3.Transform(ray.Position - Spot, UnturnMatrix), Vector3.Transform(ray.Direction, UnturnMatrix));

        if (!Hits(local, new Vector3(-Width / 2f - 0.1f, 0f, -3f), new Vector3(Width / 2f + 0.1f, Height + 0.1f, BezelFront + 0.3f))) return Part.None;

        if (HitsFront(local, PowerX, ControlY, PowerHalfWidth + 0.06f, PowerHalfHeight + 0.06f)) return Part.Power;
        Part[] small = { Part.VolumeDown, Part.VolumeUp, Part.ChannelDown, Part.ChannelUp };
        for (int i = 0; i < small.Length; i++)
        {
            if (HitsFront(local, SmallButtonX[i], ControlY, SmallButtonRadius + 0.06f, SmallButtonRadius + 0.08f)) return small[i];
        }
        if (HitsFront(local, 0f, ScreenY, ScreenHalfWidth, ScreenHalfHeight)) return Part.Screen;
        return Part.Body;
    }

    // A box on the front face around (x, y), from the bezel out a little past the buttons.
    private static bool HitsFront(Ray local, float x, float y, float halfWidth, float halfHeight)
    {
        return Hits(local, new Vector3(x - halfWidth, y - halfHeight, Front), new Vector3(x + halfWidth, y + halfHeight, BezelFront + 0.25f));
    }

    private static bool Hits(Ray ray, Vector3 min, Vector3 max) => Raylib.GetRayCollisionBox(ray, new BoundingBox(min, max)).Hit;

    // A finger for whichever button the mouse is on. The TV has no knobs.
    public bool HandTarget(out Vector3 point, out Vector3 facing, out bool isKnob, out bool holding, out float twist)
    {
        Part part = held != Part.None ? held : hovered;
        facing = Forward;
        isKnob = false;
        twist = 0f;
        holding = held == part && held != Part.None;
        point = Vector3.Zero;
        if (part == Part.None || part == Part.Body || part == Part.Screen) return false;

        float x = part == Part.Power ? PowerX : SmallButtonX[part - Part.VolumeDown];
        point = ToScene(x, ControlY, BezelFront + ButtonDepth - push[(int)part] * ButtonTravel);
        return true;
    }

    // ---------------- DRAW (no changes) ----------------

    // Paints the screen's picture into its texture: dark glass when off; when on, the snow opening from a line,
    // with scanlines, darker edges and the green readout. Called before the frame's 3D passes.
    public void PrepareDraw()
    {
        if (ShowingVideo) player.TakeFrame(UploadFrame);
        else if (On && Input.GetTime() - snowMadeAt >= SnowFrameGap) MakeSnow();

        Raylib.BeginTextureMode(screen);
            Raylib.ClearBackground(GlassOff);
            if (Warmth > 0f) DrawPicture();
            for (int y = 0; y < ScreenPixelsHigh; y += 2)
            {
                Raylib.DrawRectangle(0, y, ScreenPixelsWide, 1, new Color(0, 0, 0, 50));
            }
            DrawEdgeShade();
            if (Warmth > 0.95f) DrawReadout();
        Raylib.EndTextureMode();
    }

    // A fresh frame of snow: random grain, with a slow band of brighter rows rolling up the screen.
    private void MakeSnow()
    {
        random.NextBytes(snowPixels);
        float total = 0f;
        for (int row = 0; row < SnowHigh; row++)
        {
            float band = 0.82f + 0.18f * MathF.Cos((row / (float)SnowHigh - roll) * MathF.Tau);
            for (int col = 0; col < SnowWide; col++)
            {
                int i = row * SnowWide + col;
                byte b = (byte)(snowPixels[i] * band);
                snowPixels[i] = b;
                total += b;
            }
        }
        Raylib.UpdateTexture(snow, snowPixels);
        flicker = total / (SnowWide * SnowHigh * 128f);    // about 1, give or take
        snowMadeAt = Input.GetTime();
    }

    // Puts the player's newest frame into the video texture (made again when the video's size changes),
    // and keeps its average color for the room light.
    private void UploadFrame(byte[] pixels, int width, int height)
    {
        if (video.Id == 0 || video.Width != width || video.Height != height)
        {
            if (video.Id != 0) Raylib.UnloadTexture(video);
            Image image = Raylib.GenImageColor(width, height, Color.Black);
            video = Raylib.LoadTextureFromImage(image);
            Raylib.UnloadImage(image);
            Raylib.SetTextureFilter(video, TextureFilter.Bilinear);
        }
        Raylib.UpdateTexture(video, pixels);

        Vector3 sum = Vector3.Zero;
        int count = 0;
        for (int i = 0; i < pixels.Length; i += 4 * 61)    // every 61st pixel is plenty for an average
        {
            sum += new Vector3(pixels[i], pixels[i + 1], pixels[i + 2]);
            count++;
        }
        if (count > 0) pictureLight = sum / (count * 255f) * 1.6f;
    }

    // The picture inside the part of the screen the tube has opened: a bright line first, then all of it.
    // A video is fitted in with black bars; otherwise it's snow.
    private void DrawPicture()
    {
        float across = Ease(Math.Clamp(Warmth / 0.3f, 0f, 1f));
        float tall = Ease(Math.Clamp((Warmth - 0.3f) / 0.7f, 0f, 1f));
        float w = ScreenPixelsWide * across, h = MathF.Max(2f, ScreenPixelsHigh * tall);
        Rectangle dest = new Rectangle((ScreenPixelsWide - w) / 2f, (ScreenPixelsHigh - h) / 2f, w, h);
        if (ShowingVideo && video.Id != 0)
        {
            Raylib.DrawRectangleRec(dest, Color.Black);
            float fit = MathF.Min(dest.Width / video.Width, dest.Height / video.Height);
            float vw = video.Width * fit, vh = video.Height * fit;
            Rectangle inside = new Rectangle(dest.X + (dest.Width - vw) / 2f, dest.Y + (dest.Height - vh) / 2f, vw, vh);
            Raylib.DrawTexturePro(video, new Rectangle(0, 0, video.Width, video.Height), inside, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            Rectangle source = new Rectangle(0, 0, SnowWide, SnowHigh);
            Raylib.DrawTexturePro(snow, source, dest, Vector2.Zero, 0f, new Color(205, 215, 235, 255));
        }

        // While the picture is still a line it glows white-hot
        if (tall < 1f) Raylib.DrawRectangleRec(dest, Raylib.Fade(Color.White, 1f - tall));
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    // The tube's edges and corners are darker than its middle.
    private static void DrawEdgeShade()
    {
        Color dark = new Color(0, 0, 0, 120), clear = new Color(0, 0, 0, 0);
        const int Band = 40;
        Raylib.DrawRectangleGradientV(0, 0, ScreenPixelsWide, Band, dark, clear);
        Raylib.DrawRectangleGradientV(0, ScreenPixelsHigh - Band, ScreenPixelsWide, Band, clear, dark);
        Raylib.DrawRectangleGradientH(0, 0, Band, ScreenPixelsHigh, dark, clear);
        Raylib.DrawRectangleGradientH(ScreenPixelsWide - Band, 0, Band, ScreenPixelsHigh, clear, dark);
    }

    // The green on-screen readout: the channel in the top right, or a volume bar along the bottom.
    private void DrawReadout()
    {
        if (channelReadout > 0f)
        {
            ReadoutText($"CH {Channel:00}", ScreenPixelsWide - 104, 22, 28);
            string name = channels.Get(Channel)?.Name.ToUpperInvariant() ?? "";
            if (name.Length > 0) ReadoutText(name, ScreenPixelsWide - 24 - Raylib.MeasureText(name, 14), 56, 14);
        }
        if (volumeReadout > 0f)
        {
            int x = 40, y = ScreenPixelsHigh - 52;
            ReadoutText("VOLUME", x, y - 24, 18);
            int bars = (int)MathF.Round(Volume / VolumeStep);
            for (int i = 0; i < bars; i++)
            {
                Raylib.DrawRectangle(x + i * 12 + 2, y + 2, 8, 18, Color.Black);
                Raylib.DrawRectangle(x + i * 12, y, 8, 18, Readout);
            }
        }
    }

    // Readout text with a dark drop shadow, so it reads over the snow.
    private static void ReadoutText(string text, int x, int y, int size)
    {
        Raylib.DrawText(text, x + 2, y + 2, size, Color.Black);
        Raylib.DrawText(text, x, y, size, Readout);
    }

    // The snow's flickering light on the table and wall in front of the set; nothing while it's off.
    public void LightRoom(Backdrop backdrop)
    {
        float open = Ease(Math.Clamp(Warmth / 0.3f, 0f, 1f)) * Ease(Math.Clamp((Warmth - 0.3f) / 0.7f, 0f, 1f));
        Vector3 color = (ShowingVideo ? pictureLight : SnowLight * flicker) * RoomLightStrength * open;
        backdrop.SetScreenLight(ToScene(0f, ScreenY, BezelFront + 0.4f), Forward, color);
    }

    // The solid parts, lit by the room. Leaves Paint set when done.
    public void Draw(Backdrop backdrop)
    {
        UnitShapes shapes = backdrop.Shapes;
        backdrop.SetMaterial(RoomMaterial.Paint);
            DrawTubeBack(shapes);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            DrawFront(shapes);
            DrawButtons(shapes);
        backdrop.SetMaterial(RoomMaterial.Paint);
        DrawGlass();
        DrawMarks();
    }

    // A faint halo on the glass while the snow is up. Called from Backdrop's see-through, additive pass.
    public void DrawGlow()
    {
        if (Warmth <= 0f) return;
        Color glow = Raylib.Fade(new Color(150, 170, 210, 255), 0.06f * Warmth * flicker);
        FaceQuad(0f, ScreenY, FrameZ + 0.08f, ScreenHalfWidth + 0.2f, ScreenHalfHeight + 0.2f, glow);
    }

    // The tube's back, stepping in toward the rear like a real set's, with feet and top vents.
    private void DrawTubeBack(UnitShapes shapes)
    {
        Box(shapes, new Vector3(0f, (FeetHeight + Height) / 2f, (ShellBack + Front) / 2f), new Vector3(Width, Height - FeetHeight, Front - ShellBack), Plastic);
        float[] backZ = { ShellBack, -1.6f, -2.3f, -2.9f };
        float[] backWidth = { 3.9f, 3.2f, 2.4f };
        float[] backHeight = { 3.5f, 3.0f, 2.4f };
        for (int i = 0; i < 3; i++)
        {
            float depth = backZ[i] - backZ[i + 1];
            Box(shapes, new Vector3(0f, FeetHeight + backHeight[i] / 2f, backZ[i] - depth / 2f), new Vector3(backWidth[i], backHeight[i], depth), Plastic);
        }
        for (int i = 0; i < 6; i++)
        {
            Box(shapes, new Vector3(-1.25f + i * 0.5f, Height + 0.005f, -0.35f), new Vector3(0.36f, 0.02f, 0.07f), PlasticDark);
        }
        foreach (float x in new[] { -1.7f, 1.7f })
        {
            foreach (float z in new[] { -0.5f, 0.5f })
            {
                Box(shapes, new Vector3(x, FeetHeight / 2f, z), new Vector3(0.4f, FeetHeight, 0.3f), PlasticDark);
            }
        }
    }

    // The rounded front bezel, the dark frame around the glass, and the button strip under it.
    private void DrawFront(UnitShapes shapes)
    {
        RoundedSlab(shapes, 0f, (FeetHeight + Height) / 2f, Width, Height - FeetHeight, Front, BezelFront - Front, CornerRadius, Plastic);

        // The frame overlaps the glass's edge, so the glass seems set into it
        float inner = 0.04f, bar = 0.2f;
        float frameDepth = FrameZ - BezelFront;
        float frameMidZ = BezelFront + frameDepth / 2f;
        float topY = ScreenY + ScreenHalfHeight - inner + bar / 2f, bottomY = ScreenY - ScreenHalfHeight + inner - bar / 2f;
        float sideX = ScreenHalfWidth - inner + bar / 2f;
        Vector3 across = new Vector3((ScreenHalfWidth - inner + bar) * 2f, bar, frameDepth);
        Vector3 upright = new Vector3(bar, (ScreenHalfHeight - inner + bar) * 2f, frameDepth);
        Box(shapes, new Vector3(0f, topY, frameMidZ), across, PlasticDark);
        Box(shapes, new Vector3(0f, bottomY, frameMidZ), across, PlasticDark);
        Box(shapes, new Vector3(-sideX, ScreenY, frameMidZ), upright, PlasticDark);
        Box(shapes, new Vector3(sideX, ScreenY, frameMidZ), upright, PlasticDark);

        // The button strip, a little sunk into the bezel
        Box(shapes, new Vector3(0f, ControlY, BezelFront + 0.005f), new Vector3(1.75f, 0.36f, 0.01f), PlasticDark);
        Box(shapes, new Vector3(SensorX, ControlY, BezelFront + 0.01f), new Vector3(0.34f, 0.18f, 0.02f), new Color(60, 14, 16, 255));
    }

    // The power button and the four round ones, each sinking as it's pressed; lighter while the mouse is on it.
    private void DrawButtons(UnitShapes shapes)
    {
        float sink = push[(int)Part.Power] * ButtonTravel;
        Color color = hovered == Part.Power ? Palette.Lighten(ButtonGray, 0.35f) : ButtonGray;
        Box(shapes, new Vector3(PowerX, ControlY, BezelFront + (ButtonDepth - sink) / 2f), new Vector3(PowerHalfWidth * 2f, PowerHalfHeight * 2f, ButtonDepth - sink), color);

        for (int i = 0; i < SmallButtonX.Length; i++)
        {
            Part part = Part.VolumeDown + i;
            float depth = ButtonDepth - push[(int)part] * ButtonTravel;
            Color c = hovered == part ? Palette.Lighten(ButtonGray, 0.35f) : ButtonGray;
            shapes.CylinderAlong(ToScene(SmallButtonX[i], ControlY, BezelFront), Forward, SmallButtonRadius, depth, c);
        }
    }

    // The curved glass, a grid bulging out at the middle, showing the screen texture. Unlit, like the radio's dial.
    private void DrawGlass()
    {
        const int Columns = 12, Rows = 9;
        Rlgl.SetTexture(screen.Texture.Id);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(255, 255, 255, 255);
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    GlassVertex(col, row + 1, Columns, Rows);
                    GlassVertex(col + 1, row + 1, Columns, Rows);
                    GlassVertex(col + 1, row, Columns, Rows);
                    GlassVertex(col, row, Columns, Rows);
                }
            }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    // One corner of the glass grid. Row 0 is the top; render textures are stored upside down, so the top is v = 1.
    private static void GlassVertex(int col, int row, int columns, int rows)
    {
        float u = col / (float)columns, v = row / (float)rows;
        float across = u * 2f - 1f, down = v * 2f - 1f;
        float bulge = GlassBulge * (1f - across * across) * (1f - down * down);
        Vector3 p = ToScene(across * ScreenHalfWidth, ScreenY - down * ScreenHalfHeight, GlassEdgeZ + bulge);
        Rlgl.TexCoord2f(u, 1f - v);
        Rlgl.Vertex3f(p.X, p.Y, p.Z);
    }

    // Small gray marks over the buttons (minus, plus, down, up), the standby light, and dark corners rounding the glass.
    private void DrawMarks()
    {
        float y = ControlY + 0.24f, z = BezelFront + 0.002f;
        Color mark = MarkGray;
        FaceQuad(SmallButtonX[0], y, z, 0.05f, 0.01f, mark);
        FaceQuad(SmallButtonX[1], y, z, 0.05f, 0.01f, mark);
        FaceQuad(SmallButtonX[1], y, z, 0.01f, 0.05f, mark);
        FaceQuad(SmallButtonX[2] - 0.02f, y, z, 0.035f, 0.01f, mark, -45f);
        FaceQuad(SmallButtonX[2] + 0.02f, y, z, 0.035f, 0.01f, mark, 45f);
        FaceQuad(SmallButtonX[3] - 0.02f, y, z, 0.035f, 0.01f, mark, 45f);
        FaceQuad(SmallButtonX[3] + 0.02f, y, z, 0.035f, 0.01f, mark, -45f);
        FaceQuad(PowerX, y, z, 0.01f, 0.05f, mark);

        FaceQuad(LampX, ControlY, BezelFront + 0.003f, 0.035f, 0.035f, On ? LampOn : LampOff);

        float cx = ScreenHalfWidth - 0.04f, cy = ScreenHalfHeight - 0.04f;
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sy in new[] { -1f, 1f })
            {
                FaceQuad(sx * cx, ScreenY + sy * cy, FrameZ + 0.002f, 0.11f, 0.11f, PlasticDark, 45f);
            }
        }
    }

    // ---------------- HOVER TAG (2D, drawn over everything) ----------------

    public void DrawLabel(Camera3D camera, Color accent)
    {
        if (labelTimer <= 0f) return;

        const int Size = 12, Pad = 8, LineHeight = 16;
        TvChannel? channel = channels.Get(Channel);
        string[] lines = On
            ? new[] { ControlLine(), channel == null ? $"Channel {Channel:00}" : $"Channel {Channel:00}  {channel.Name}", Shorten(Status(channel)) }
            : new[] { ControlLine(), "Off" };
        int width = lines.Max(line => UiText.Measure(line, Size)) + Pad * 2;
        int height = lines.Length * LineHeight + Pad * 2 - 4;

        Vector2 top = Raylib.GetWorldToScreen(ToScene(0f, Height + 0.4f, 0f), camera);
        float x = Math.Clamp(top.X - width / 2f, 4f, Raylib.GetScreenWidth() - width - 4f);
        float y = Math.Clamp(top.Y - height, 4f, Raylib.GetScreenHeight() - height - 4f);
        UiDraw.Panel(new Rectangle(x, y, width, height), accent);

        for (int i = 0; i < lines.Length; i++)
        {
            UiText.Draw(lines[i], (int)x + Pad, (int)y + Pad + i * LineHeight, Size, i == 0 ? accent : Palette.Text);
        }
    }

    // What the channel is doing: the show's title, tuning in, or why there's only snow.
    private string Status(TvChannel? channel)
    {
        if (channel == null) return "Snow. Nothing on this channel.";
        if (player.Starting) return "Warming up the video player...";
        if (!player.Ready) return "Snow. The TV's video player didn't start.";
        if (ShowingVideo && playing != null) return playing.Title;
        if (channel.Source == TvSource.Folder && channel.Files.Count == 0) return $"Snow. Put videos in TV/{channel.Key}.";
        if (channel.Offline) return "No signal (no internet?)";
        return "Tuning in...";
    }

    // Long titles are cut short so the tag stays small.
    private static string Shorten(string text)
    {
        const int MaxChars = 44;
        return text.Length > MaxChars ? text[..(MaxChars - 3)] + "..." : text;
    }

    private string ControlLine()
    {
        Part part = held != Part.None ? held : hovered;
        return part switch
        {
            Part.Power => On ? "POWER  on" : "POWER  off",
            Part.VolumeDown => $"VOLUME -  {(int)MathF.Round(Volume * 100)}%",
            Part.VolumeUp => $"VOLUME +  {(int)MathF.Round(Volume * 100)}%",
            Part.ChannelDown => "CHANNEL DOWN",
            Part.ChannelUp => "CHANNEL UP",
            Part.Screen => On ? "TV  (scroll for volume)" : "TV",
            _ => "TV",
        };
    }

    // ---------------- SHAPE HELPERS ----------------

    private static Vector3 ToScene(float x, float y, float z) => Spot + Vector3.Transform(new Vector3(x, y, z), TurnMatrix);

    private static void Box(UnitShapes shapes, Vector3 localCenter, Vector3 size, Color color)
    {
        shapes.Box(ToScene(localCenter.X, localCenter.Y, localCenter.Z), size, color, Vector3.UnitY, YawDegrees);
    }

    // A flat slab facing forward with rounded corners: two crossed boxes and a disc in each corner.
    private static void RoundedSlab(UnitShapes shapes, float x, float y, float width, float height, float backZ, float thickness, float radius, Color color)
    {
        float midZ = backZ + thickness / 2f;
        Box(shapes, new Vector3(x, y, midZ), new Vector3(width - radius * 2f, height, thickness), color);
        Box(shapes, new Vector3(x, y, midZ), new Vector3(width, height - radius * 2f, thickness), color);
        float cx = width / 2f - radius, cy = height / 2f - radius;
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sy in new[] { -1f, 1f })
            {
                shapes.CylinderAlong(ToScene(x + sx * cx, y + sy * cy, backZ), Forward, radius, thickness, color);
            }
        }
    }

    // An unlit flat rectangle facing out of the front at depth z, turned in its own plane by angleDegrees.
    private static void FaceQuad(float x, float y, float z, float halfWidth, float halfHeight, Color color, float angleDegrees = 0f)
    {
        Vector3 center = ToScene(x, y, z);
        float a = angleDegrees * Raylib.DEG2RAD;
        Vector3 across = (Right * MathF.Cos(a) + Vector3.UnitY * MathF.Sin(a)) * halfWidth;
        Vector3 up = (-Right * MathF.Sin(a) + Vector3.UnitY * MathF.Cos(a)) * halfHeight;

        Vector3 topLeft = center - across + up, bottomLeft = center - across - up;
        Vector3 bottomRight = center + across - up, topRight = center + across + up;
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(color.R, color.G, color.B, color.A);
            Rlgl.Vertex3f(topLeft.X, topLeft.Y, topLeft.Z);
            Rlgl.Vertex3f(bottomLeft.X, bottomLeft.Y, bottomLeft.Z);
            Rlgl.Vertex3f(bottomRight.X, bottomRight.Y, bottomRight.Z);
            Rlgl.Vertex3f(topRight.X, topRight.Y, topRight.Z);
        Rlgl.End();
    }
}
