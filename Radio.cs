using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The DDD radio on the table just right of the pedestal, level with its middle (so it stays in view when leaning in):
// a walnut ball on a wooden ring, its front cut flat into an ivory face with speaker cloth above, a glowing tuning strip
// across the middle like a horizon, and two rows of controls under it (the emblem is the maker's, the DDD face in brass):
//   [volume knob]       [emblem]       [tuning knob]
//        [station back]  [power]  [station forward]
// The buttons are dark with light signs, to be read from the chair. A small green light at the right end of the strip
// shows it's on, brighter the clearer the station comes in.
// The parts' shapes are in RadioMesh.
// Knobs turn with a drag (sideways or up/down) or the mouse wheel; buttons press on click.
// Clicking the tuning strip (the dial) opens the station finder (see StationFinder).
// Hovering shows a small tag with what's playing. The sound itself is in RadioPlayer.
//
// It's part of the room (drawn in Backdrop's pass, lit by room.fs), so it never picks up the hologram's glow.
// Positions inside the radio are "local": X across the front, Y up from the tabletop, Z out toward the viewer.
// Scale: 1 unit is about 7.5 cm, so the radio is about 26 cm wide and 27 cm tall.
public class Radio
{
    public RadioPlayer Player { get; } = new RadioPlayer();
    public StationFinder Finder { get; }

    public Radio()
    {
        Finder = new StationFinder(Player);
    }

    // WHERE IT SITS: right of the pedestal, turned to face the camera
    public static readonly Vector3 Spot = new Vector3(10.4f, Backdrop.TableY, -0.3f);
    internal const float YawDegrees = -22f;

    // SHAPE (local units)
    private const float Middle = RadioMesh.MiddleY, Front = RadioMesh.Front;
    private const float DialY = Middle + (RadioMesh.StripLow + RadioMesh.StripHigh) / 2f, DialHalfHeight = (RadioMesh.StripHigh - RadioMesh.StripLow) / 2f;
    private const float ScaleHalfWidth = 1.1f;              // from the middle of the strip to the first and last mark
    private const float DialFront = Front + 0.012f;
    private const float LightX = 1.21f, LightY = DialY, LightRadius = 0.045f;
    private const float KnobY = Middle - 0.33f, ButtonY = Middle - 0.92f;    // two rows
    private const float KnobX = 0.96f, KnobRadius = 0.21f, KnobLength = 0.2f, KnobCrown = 0.05f;
    private const float ButtonX = 0.52f, ButtonRadius = 0.22f, ButtonDepth = 0.07f;
    private const float ButtonTravel = 0.045f;              // how far a button sinks when pressed
    private const float EmblemY = Middle - 0.33f, EmblemSize = 0.42f;
    private const float TopY = Middle + RadioMesh.BallRadius;

    // FEEL
    private const float VolumeDragRate = 0.004f;    // volume per pixel dragged
    private const float VolumeWheelStep = 0.05f;
    private const float VolumeNotch = 0.05f;        // a click every 5%
    private const float TuneDragRate = 0.0012f;     // band per pixel dragged; fine, so you can hunt for a station
    private const float TuneWheelStep = 0.01f;
    private const float TuneSettleRate = 4f;        // let go near a station and the needle eases onto it
    private const float NeedleRate = 12f;           // how quickly the needle swings over to a new station
    private const float LabelLinger = 1.5f;         // seconds the tag stays after the mouse leaves or a setting changes

    // COLORS
    private static readonly Color Walnut = new Color(110, 66, 40, 255);
    private static readonly Color Ivory = new Color(250, 218, 164, 255);
    private static readonly Color ButtonDark = new Color(44, 30, 24, 255);
    private static readonly Color SignCream = new Color(255, 236, 200, 255);
    private static readonly Color SignLit = new Color(255, 206, 128, 255);
    private static readonly Color ButtonGap = new Color(120, 100, 76, 255);     // the thin dark line round a button
    private static readonly Color Cloth = new Color(186, 142, 92, 255);
    private static readonly Color Brass = Palette.MetalBrass;
    private static readonly Color DialOff = new Color(74, 58, 40, 255);
    private static readonly Color DialLit = new Color(255, 196, 120, 255);
    private static readonly Color InkOff = new Color(48, 38, 28, 255);          // the dial's marks while it's dark
    private static readonly Color Ink = new Color(62, 40, 26, 255);
    private static readonly Color Needle = new Color(160, 30, 24, 255);
    private static readonly Color LightOff = new Color(34, 58, 42, 255);
    private static readonly Color LightOn = new Color(96, 236, 128, 255);

    // TURNING local positions into the room
    private static readonly Matrix4x4 TurnMatrix = Matrix4x4.CreateRotationY(YawDegrees * Raylib.DEG2RAD);
    private static readonly Matrix4x4 UnturnMatrix = Matrix4x4.CreateRotationY(-YawDegrees * Raylib.DEG2RAD);
    private static readonly Vector3 Right = Vector3.Transform(Vector3.UnitX, TurnMatrix);
    private static readonly Vector3 Forward = Vector3.Transform(Vector3.UnitZ, TurnMatrix);

    private enum Part { None, Body, Volume, Back, Power, Forward, Tuning, Dial }
    private Part hovered = Part.None;
    private Part held = Part.None;          // a knob being dragged, or a button held down
    private float backPush, powerPush, forwardPush;    // 0 = up, 1 = pushed all the way in
    private float needle = 0.5f;            // where the needle is drawn along the dial; swings after Player.Tuning
    private bool tuningSettles;             // the needle is easing onto the nearest station
    private float labelTimer;
    private float grabAngle;                // a held knob's angle when it was grabbed, so the hand turns with it

    // True while the mouse is over the radio or holding one of its controls, so it doesn't reach the hologram.
    public bool UsingMouse => hovered != Part.None || held != Part.None;
    public float Heard => Player.On ? Player.Volume * Player.Volume * Player.Warmth : 0f;
    public Vector3 ShadowCenter => Spot + new Vector3(0, 0.02f, 0);
    public float ShadowRadius => 1.1f;

    private Model ball, stand, face, cloth, strip, rim, knob, button, buttonGap, collar, emblem;    // see RadioMesh

    // shader: the room's (room.fs).
    public void Load(Shader shader)
    {
        Player.Load();
        needle = Player.Tuning;
        LoadModels(shader);
    }

    // Whether the radio is already playing when the game opens (Esc menu Settings), on the station it was last left on.
    public bool OnAtStart = false;

    // Called once as the game opens, after the settings are read.
    public void Start()
    {
        if (OnAtStart) Player.SetOn(true);
    }

    // The parts alone, without the player and its web stations: enough to draw the radio (tools/BirbCheck).
    internal void LoadModels(Shader shader)
    {
        ball = RadioMesh.Ball(shader);
        stand = RadioMesh.Base(shader);
        face = RadioMesh.Face(shader);
        cloth = RadioMesh.Slice(shader, RadioMesh.StripHigh, RadioMesh.FaceRadius, 0.008f);
        strip = RadioMesh.Slice(null, RadioMesh.StripLow, RadioMesh.StripHigh, DialFront - Front);
        rim = RadioMesh.Rim(shader);
        knob = RadioMesh.Peg(shader, KnobRadius, KnobLength, 0.035f, KnobCrown);
        button = RadioMesh.Peg(shader, ButtonRadius, ButtonDepth, 0.025f);
        buttonGap = RadioMesh.Peg(shader, ButtonRadius + 0.018f, 0.008f, 0.003f);
        collar = RadioMesh.Peg(shader, LightRadius + 0.02f, 0.014f, 0.008f);
        emblem = RadioMesh.Emblem(shader, EmblemSize, 0.03f);
    }

    public void Unload()
    {
        foreach (Model part in new[] { ball, stand, face, cloth, strip, rim, knob, button, buttonGap, collar, emblem }) Raylib.UnloadModel(part);
        Player.Unload();
    }

    // Every solid part and where it sits in the radio's own space, for tools/BirbCheck.
    internal (string Name, Model Part, Vector3 At)[] PartsForPreview() => new[]
    {
        ("ball", ball, Vector3.Zero), ("stand", stand, Vector3.Zero), ("face", face, Vector3.Zero), ("cloth", cloth, Vector3.Zero),
        ("strip", strip, Vector3.Zero), ("rim", rim, Vector3.Zero),
        ("volume knob", knob, new Vector3(-KnobX, KnobY, Front)), ("tuning knob", knob, new Vector3(KnobX, KnobY, Front)),
        ("back button", button, new Vector3(-ButtonX, ButtonY, Front)), ("power button", button, new Vector3(0f, ButtonY, Front)),
        ("forward button", button, new Vector3(ButtonX, ButtonY, Front)),
        ("light collar", collar, new Vector3(LightX, LightY, DialFront + 0.004f)), ("emblem", emblem, new Vector3(0f, EmblemY, Front + 0.004f)),
    };

    // ---------------- UPDATE (no drawing) ----------------

    // Every frame, even while the Esc menu is open. ducked: the menu is open, so play quieter and let go of the mouse.
    // observer: how far into the Hologram View the player is (0 to 1); the radio steps back a little for the birds.
    public void Update(float dt, bool ducked, float observer)
    {
        if (ducked)
        {
            hovered = Part.None;
            held = Part.None;
        }

        // Buttons stay down while held, and spring back up once let go
        backPush = Spring(backPush, Part.Back);
        powerPush = Spring(powerPush, Part.Power);
        forwardPush = Spring(forwardPush, Part.Forward);
        float Spring(float push, Part part) => held == part ? 1f : MathF.Max(0f, push - dt * 8f);

        // The needle sits on the knob's setting while it's turned, and swings over when a button moves it
        if (held == Part.Tuning) needle = Player.Tuning;
        else needle += (Player.Tuning - needle) * MathF.Min(1f, NeedleRate * dt);

        if (tuningSettles && held != Part.Tuning) SettleTuning(dt);

        if (UsingMouse) labelTimer = LabelLinger;
        else labelTimer = MathF.Max(0f, labelTimer - dt);

        Player.Update(dt, ducked, observer);
    }

    // Mouse input. ray: from the camera through the mouse, in room space. blocked: a panel or ImGui has the mouse.
    public void HandleInput(Ray ray, bool blocked)
    {
        if (held != Part.None && !Input.IsMouseButtonDown(MouseButton.Left))
        {
            if (held == Part.Tuning) tuningSettles = true;
            held = Part.None;
        }

        hovered = blocked && held == Part.None ? Part.None : PartUnderMouse(ray);
        if (hovered == Part.None && held == Part.None) return;

        if (held == Part.None && Input.IsMouseButtonPressed(MouseButton.Left)) Press(hovered);

        // Dragging a knob: right or up turns it up
        if (held == Part.Volume || held == Part.Tuning)
        {
            Vector2 delta = Input.GetMouseDelta();
            float turn = delta.X - delta.Y;
            if (held == Part.Volume) SetVolume(Player.Volume + turn * VolumeDragRate);
            else Player.Tuning = Math.Clamp(Player.Tuning + turn * TuneDragRate, 0f, 1f);
        }

        // The wheel turns whichever knob it's over
        float wheel = Input.GetMouseWheelMove();
        if (wheel != 0f && held == Part.None)
        {
            if (hovered == Part.Volume) SetVolume(Player.Volume + wheel * VolumeWheelStep);
            if (hovered == Part.Tuning)
            {
                Player.Tuning = Math.Clamp(Player.Tuning + wheel * TuneWheelStep, 0f, 1f);
                tuningSettles = true;
            }
        }
    }

    private void Press(Part part)
    {
        held = part;
        tuningSettles = false;
        if (part == Part.Volume || part == Part.Tuning) grabAngle = KnobAngle(part);
        switch (part)
        {
            case Part.Power:
                Sounds.PlayRadioButton();
                Player.SetOn(!Player.On);
                break;
            case Part.Back:
            case Part.Forward:
                Sounds.PlayRadioButton();
                Player.StepStation(part == Part.Forward ? 1 : -1);
                break;
            case Part.Tuning:
                Player.StopPreview();    // reaching for the tuning knob means back to the dial
                break;
            case Part.Dial:
                Sounds.PlayRadioButton();
                Finder.Toggle();
                break;
            case Part.Body:
                held = Part.None;    // the cabinet itself does nothing; it just keeps the click off the hologram
                break;
        }
    }

    // Clicks once for every notch the knob passes.
    private void SetVolume(float value)
    {
        float before = Player.Volume;
        Player.Volume = Math.Clamp(value, 0f, 1f);
        int notchBefore = (int)MathF.Floor(before / VolumeNotch + 0.001f);
        int notchAfter = (int)MathF.Floor(Player.Volume / VolumeNotch + 0.001f);
        if (notchBefore != notchAfter) Sounds.PlayDialClick();
    }

    // Eases the needle onto the station it's within reach of. Stops once it's there or there's none.
    private void SettleTuning(float dt)
    {
        RadioStation? station = Player.NearestStation(out _);
        if (station == null)
        {
            tuningSettles = false;
            return;
        }
        float target = station.Position;
        Player.Tuning += (target - Player.Tuning) * MathF.Min(1f, TuneSettleRate * dt);
        if (MathF.Abs(target - Player.Tuning) < 0.0005f)
        {
            Player.Tuning = target;
            tuningSettles = false;
        }
    }

    // Which part the mouse ray hits, tested in the radio's own unturned space.
    private Part PartUnderMouse(Ray ray)
    {
        Ray local = new Ray(Vector3.Transform(ray.Position - Spot, UnturnMatrix), Vector3.Transform(ray.Direction, UnturnMatrix));

        if (!Raylib.GetRayCollisionSphere(local, new Vector3(0f, Middle, 0f), RadioMesh.BallRadius).Hit) return Part.None;

        if (HitsControl(local, -KnobX, KnobY, KnobRadius + 0.04f)) return Part.Volume;
        if (HitsControl(local, KnobX, KnobY, KnobRadius + 0.04f)) return Part.Tuning;
        if (HitsControl(local, -ButtonX, ButtonY, ButtonRadius + 0.02f)) return Part.Back;
        if (HitsControl(local, 0f, ButtonY, ButtonRadius + 0.02f)) return Part.Power;
        if (HitsControl(local, ButtonX, ButtonY, ButtonRadius + 0.02f)) return Part.Forward;
        if (HitsDial(local)) return Part.Dial;
        return Part.Body;
    }

    // A control's box: centered on x and y, from the face out a little past the control.
    private static bool HitsControl(Ray local, float x, float y, float half)
    {
        return Hits(local, new Vector3(x - half, y - half, Front - 0.05f), new Vector3(x + half, y + half, Front + 0.25f));
    }

    // The tuning strip with its brass edges.
    private static bool HitsDial(Ray local)
    {
        float halfWidth = RadioMesh.HalfWidthAt(RadioMesh.StripHigh);
        Vector3 min = new Vector3(-halfWidth, DialY - DialHalfHeight - 0.05f, Front - 0.05f);
        Vector3 max = new Vector3(halfWidth, DialY + DialHalfHeight + 0.05f, DialFront + 0.05f);
        return Hits(local, min, max);
    }

    private static bool Hits(Ray ray, Vector3 min, Vector3 max) => Raylib.GetRayCollisionBox(ray, new BoundingBox(min, max)).Hit;

    // Where a hand should go for the control the mouse is on or holding, in room space (see Hands).
    // The volume knob's middle and the radio's front, for the hands' check picture.
    internal (Vector3 Middle, Vector3 Facing) KnobForShot() => (ToScene(-KnobX, KnobY, Front + KnobLength * 0.5f), Forward);

    // The tuning knob's middle, for the radio's check.
    internal Vector3 TuningForShot() => ToScene(KnobX, KnobY, Front + KnobLength * 0.5f);

    // The radio's middle, and the back, power and forward buttons' faces, for the radio's check pictures.
    internal (Vector3 Middle, Vector3 Back, Vector3 Power, Vector3 Forward) PlacesForShot() => (ToScene(0f, Middle, 0f),
        ToScene(-ButtonX, ButtonY, Front + ButtonDepth), ToScene(0f, ButtonY, Front + ButtonDepth), ToScene(ButtonX, ButtonY, Front + ButtonDepth));

    // point: a button's face, or a knob's middle. facing: out of the radio's front. holding: pressed or gripped.
    // twist: how far a held knob has turned since it was grabbed. False when it's no control (or just the cabinet).
    public bool HandTarget(out Vector3 point, out Vector3 facing, out bool isKnob, out bool holding, out float twist)
    {
        Part part = held != Part.None ? held : hovered;
        facing = Forward;
        holding = held == part && held != Part.None;
        isKnob = part == Part.Volume || part == Part.Tuning;
        twist = isKnob && holding ? KnobAngle(part) - grabAngle : 0f;

        switch (part)
        {
            case Part.Volume: point = ToScene(-KnobX, KnobY, Front + KnobLength * 0.5f); return true;
            case Part.Tuning: point = ToScene(KnobX, KnobY, Front + KnobLength * 0.5f); return true;
            case Part.Back: point = ToScene(-ButtonX, ButtonY, Front + ButtonDepth - backPush * ButtonTravel); return true;
            case Part.Power: point = ToScene(0f, ButtonY, Front + ButtonDepth - powerPush * ButtonTravel); return true;
            case Part.Forward: point = ToScene(ButtonX, ButtonY, Front + ButtonDepth - forwardPush * ButtonTravel); return true;
            case Part.Dial: point = ToScene(0f, DialY, DialFront); return true;    // a fingertip on the glass
            default: point = Vector3.Zero; return false;
        }
    }

    // How far a knob is turned, in radians, the same way its pointer dot is drawn.
    private float KnobAngle(Part part) => part == Part.Volume ? VolumeAngle() : Player.Tuning * MathF.PI * 6f;

    // ---------------- DRAW (no changes) ----------------

    // The solid parts, lit by the room, then the strip and the marks, which are unlit so they read clearly whatever the
    // room's light. Called from Backdrop.Draw; leaves Paint set when done.
    public void Draw(Backdrop backdrop)
    {
        backdrop.SetMaterial(RoomMaterial.Walnut);
            DrawPart(ball, Walnut);
            DrawPart(stand, Walnut);
        backdrop.SetMaterial(RoomMaterial.Satin);
            DrawPart(face, Ivory);
        backdrop.SetMaterial(RoomMaterial.Cloth);
            DrawPart(cloth, Cloth);
        backdrop.SetMaterial(RoomMaterial.Brass);
            DrawBrass(backdrop.Shapes);
        backdrop.SetMaterial(RoomMaterial.Paint);
            for (int i = -1; i <= 1; i++) DrawPart(buttonGap, ButtonGap, i * ButtonX, ButtonY, Front + 0.004f);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            DrawButton(-ButtonX, backPush, hovered == Part.Back);
            DrawButton(0f, powerPush, hovered == Part.Power);
            DrawButton(ButtonX, forwardPush, hovered == Part.Forward);
        backdrop.SetMaterial(RoomMaterial.Paint);

        DrawDial();
        DrawSkipSign(-ButtonX, -1f, backPush);
        DrawPowerSign(powerPush);
        DrawSkipSign(ButtonX, 1f, forwardPush);
        Color light = Palette.Mix(LightOff, LightOn, Player.Warmth * (0.35f + 0.65f * Player.Signal));
        Raylib.DrawSphereEx(ToScene(LightX, LightY, DialFront + 0.012f), LightRadius, 12, 16, light);
    }

    // The dial's light spilling onto the cloth above and the ivory below while it's on, and the green light's halo.
    // Called from Backdrop's see-through, additive pass.
    public void DrawGlow()
    {
        const int Rows = 10;
        const float Reach = 0.62f, Strength = 0.34f, Lift = 0.02f;
        if (Player.Warmth <= 0f) return;

        Rlgl.Begin(DrawMode.Quads);
        foreach (int way in new[] { -1, 1 })
        {
            float edge = way > 0 ? RadioMesh.StripHigh : RadioMesh.StripLow;
            for (int i = 0; i < Rows; i++)
            {
                float t0 = (float)i / Rows, t1 = (i + 1f) / Rows;
                float y0 = edge + way * Reach * t0, y1 = edge + way * Reach * t1;
                float x0 = RadioMesh.HalfWidthAt(y0), x1 = RadioMesh.HalfWidthAt(y1);
                GlowCorner(-x0, y0, t0); GlowCorner(x0, y0, t0); GlowCorner(x1, y1, t1); GlowCorner(-x1, y1, t1);
            }
        }
        Rlgl.End();
        FaceQuad(0f, DialY, DialFront + 0.008f, RadioMesh.HalfWidthAt(RadioMesh.StripHigh), DialHalfHeight, Raylib.Fade(DialLit, 0.1f * Player.Warmth));

        const int Halo = 4;
        for (int i = 1; i <= Halo; i++)
            Raylib.DrawSphereEx(ToScene(LightX, LightY, DialFront + 0.014f), LightRadius + i * 0.022f, 10, 14, Raylib.Fade(LightOn, 0.06f * Player.Warmth * Player.Signal));

        void GlowCorner(float x, float y, float t)
        {
            Color c = Raylib.Fade(DialLit, Strength * Player.Warmth * (1f - t) * (1f - t));
            Vector3 p = ToScene(x, Middle + y, Front + Lift);
            Rlgl.Color4ub(c.R, c.G, c.B, c.A);
            Rlgl.Vertex3f(p.X, p.Y, p.Z);
        }
    }

    // The rim, the strip's two edges, the knobs, the green light's collar and the maker's emblem.
    private void DrawBrass(UnitShapes shapes)
    {
        DrawPart(rim, Brass);
        foreach (float y in new[] { RadioMesh.StripLow, RadioMesh.StripHigh })
        {
            Vector3 size = new Vector3(RadioMesh.HalfWidthAt(y) * 2f, 0.035f, 0.05f);
            shapes.Box(ToScene(0f, Middle + y, DialFront), size, Brass, Vector3.UnitY, YawDegrees);
        }
        DrawKnob(shapes, -KnobX, VolumeAngle(), hovered == Part.Volume || held == Part.Volume);
        DrawKnob(shapes, KnobX, KnobAngle(Part.Tuning), hovered == Part.Tuning || held == Part.Tuning);
        DrawPart(collar, ButtonDark, LightX, LightY, DialFront + 0.004f);
        DrawPart(emblem, Brass, 0f, EmblemY, Front + 0.004f);
    }

    // The tuning strip: glowing amber when on, a scale, a mark for every station, and the red needle.
    private void DrawDial()
    {
        float warmth = Player.Warmth;
        DrawPart(strip, Palette.Mix(DialOff, DialLit, warmth));

        // Scale along the top, one mark per MHz from 88 to 108, longer at 90, 95, 100 and 105.
        // Under it, a tall mark for each of your folder stations and a short one for each web station.
        Color ink = Palette.Mix(InkOff, Ink, warmth);
        for (int i = 0; i <= 20; i++)
        {
            bool major = (88 + i) % 5 == 0;
            FaceQuad(BandToX(i / 20f), DialY + (major ? 0.06f : 0.078f), DialFront + 0.002f, major ? 0.012f : 0.009f, major ? 0.048f : 0.028f, ink);
        }
        foreach (RadioStation station in Player.Stations)
        {
            float halfHeight = station.IsWeb ? 0.035f : 0.05f;
            FaceQuad(BandToX(station.Position), DialY - 0.12f + halfHeight, DialFront + 0.002f, 0.028f, halfHeight, ink);
        }

        FaceQuad(BandToX(needle), DialY, DialFront + 0.003f, 0.013f, DialHalfHeight - 0.025f, Needle);
    }

    // A plain brass knob, with a dark dot showing which way it's turned (0 = pointing up).
    private void DrawKnob(UnitShapes shapes, float x, float angle, bool lit)
    {
        DrawPart(knob, lit ? Palette.Lighten(Brass, 0.25f) : Brass, x, KnobY, Front);
        const float Out = KnobRadius * 0.62f;
        Vector3 dot = ToScene(x + MathF.Sin(angle) * Out, KnobY + MathF.Cos(angle) * Out, Front + KnobLength + KnobCrown * 0.45f);
        shapes.Ball(dot, new Vector3(0.028f, 0.028f, 0.028f), Ink);
    }

    // A round dark push button. push: 0 up, 1 in.
    private void DrawButton(float x, float push, bool lit)
    {
        DrawPart(button, lit ? Palette.Lighten(ButtonDark, 0.2f) : ButtonDark, x, ButtonY, Front - push * ButtonTravel);
    }

    // The sign on a skip button: a triangle against a bar. way: -1 points left (back), 1 right (forward).
    private void DrawSkipSign(float x, float way, float push)
    {
        float z = SignFront(push);
        Color sign = SignColor;
        Vector2 top = new(x - way * 0.0951f, ButtonY + 0.1106f), bottom = new(x - way * 0.0951f, ButtonY - 0.1106f), tip = new(x + way * 0.0618f, ButtonY);
        if (way > 0f) FaceTriangle(bottom, tip, top, z, sign);
        else FaceTriangle(bottom, top, tip, z, sign);
        FaceQuad(x + way * 0.0892f, ButtonY, z, 0.0238f, 0.1070f, sign);
    }

    // The sign on the power button: a ring open at the top with a short bar standing in the gap.
    private void DrawPowerSign(float push)
    {
        const int Steps = 28;
        const float Inner = 0.0785f, Outer = 0.1189f, Gap = 60f;    // Gap in degrees
        float z = SignFront(push);
        for (int i = 0; i < Steps; i++)
        {
            float a0 = (90f + Gap / 2f + i * (360f - Gap) / Steps) * Raylib.DEG2RAD, a1 = (90f + Gap / 2f + (i + 1) * (360f - Gap) / Steps) * Raylib.DEG2RAD;
            Vector2 in0 = Ring(a0, Inner), out0 = Ring(a0, Outer), in1 = Ring(a1, Inner), out1 = Ring(a1, Outer);
            FaceTriangle(in0, out0, out1, z, SignColor);
            FaceTriangle(in0, out1, in1, z, SignColor);
        }
        FaceQuad(0f, ButtonY + 0.0785f, z, 0.0214f, 0.0618f, SignColor);

        static Vector2 Ring(float angle, float radius) => new(MathF.Cos(angle) * radius, ButtonY - 0.004f + MathF.Sin(angle) * radius);
    }

    // The signs are cream, and glow amber like the dial while the radio is on.
    private Color SignColor => Palette.Mix(SignCream, SignLit, Player.Warmth);

    private static float SignFront(float push) => Front + ButtonDepth - push * ButtonTravel + 0.0015f;

    // The volume knob's pointer runs from down-left (silent) to down-right (full), like most volume knobs.
    private float VolumeAngle() => (-135f + 270f * Player.Volume) * Raylib.DEG2RAD;

    // Where a point on the band (0..1) sits across the dial window.
    private static float BandToX(float band) => (band - 0.5f) * 2f * ScaleHalfWidth;

    // ---------------- HOVER TAG (2D, drawn over everything) ----------------

    // A small panel above the radio: which control the mouse is on, and what's playing.
    public void DrawLabel(Camera3D camera, Color accent)
    {
        if (labelTimer <= 0f) return;

        const int Size = 12, Pad = 8, LineHeight = 16;
        (string station, string detail) = Player.Describe();
        string[] lines = new[] { ControlLine(), station, Shorten(detail) }.Where(line => line.Length > 0).ToArray();
        int width = lines.Max(line => UiText.Measure(line, Size)) + Pad * 2;
        int height = lines.Length * LineHeight + Pad * 2 - 4;

        Vector2 top = Raylib.GetWorldToScreen(ToScene(0f, TopY + 0.3f, 0f), camera);
        float x = Math.Clamp(top.X - width / 2f, 4f, Raylib.GetScreenWidth() - width - 4f);
        float y = Math.Clamp(top.Y - height, 4f, Raylib.GetScreenHeight() - height - 4f);
        UiDraw.Panel(new Rectangle(x, y, width, height), accent);

        for (int i = 0; i < lines.Length; i++)
        {
            UiText.Draw(lines[i], (int)x + Pad, (int)y + Pad + i * LineHeight, Size, i == 0 ? accent : Palette.Text);
        }
    }

    private string ControlLine()
    {
        Part part = held != Part.None ? held : hovered;
        return part switch
        {
            Part.Volume => $"VOLUME  {(int)MathF.Round(Player.Volume * 100)}%",
            Part.Tuning => $"TUNING  {Player.TunedFrequency:0.0} FM",
            Part.Power => Player.On ? "POWER  on" : "POWER  off",
            Part.Back => "STATION BACK",
            Part.Forward => "STATION FORWARD",
            Part.Dial => Finder.IsOpen ? "STATIONS  (click to close)" : "STATIONS  (click to find more)",
            _ => "RADIO",
        };
    }

    // Long song names are cut short so the tag stays small.
    private static string Shorten(string text)
    {
        const int MaxChars = 44;
        return text.Length > MaxChars ? text[..(MaxChars - 3)] + "..." : text;
    }

    // ---------------- SHAPE HELPERS ----------------

    private static Vector3 ToScene(float x, float y, float z) => Spot + Vector3.Transform(new Vector3(x, y, z), TurnMatrix);

    // One of the built parts, moved to a spot in the radio's own space and turned with it.
    private static void DrawPart(Model part, Color color, float x = 0f, float y = 0f, float z = 0f)
    {
        Raylib.DrawModelEx(part, ToScene(x, y, z), Vector3.UnitY, YawDegrees, Vector3.One, color);
        DrawStats.CountModel();
    }

    // An unlit flat triangle on the front at depth z, its corners counterclockwise.
    private static void FaceTriangle(Vector2 a, Vector2 b, Vector2 c, float z, Color color)
    {
        Vector3 p0 = ToScene(a.X, a.Y, z), p1 = ToScene(b.X, b.Y, z), p2 = ToScene(c.X, c.Y, z);
        Rlgl.Begin(DrawMode.Triangles);
            Rlgl.Color4ub(color.R, color.G, color.B, color.A);
            Rlgl.Vertex3f(p0.X, p0.Y, p0.Z);
            Rlgl.Vertex3f(p1.X, p1.Y, p1.Z);
            Rlgl.Vertex3f(p2.X, p2.Y, p2.Z);
        Rlgl.End();
    }

    // An unlit flat rectangle facing out of the front at depth z, turned in its own plane by angleDegrees.
    // Unlit so the dial and its marks read clearly whatever the room light.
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
