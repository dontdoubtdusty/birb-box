using System.Numerics;
using Raylib_cs;

public enum HandSide { Left, Right }
public enum HandColoring { Rainbow, Yellow, Skin }

// The player's two hands. They stay tucked below the bottom of the screen until something asks for them:
//  - Press: a finger hovers in front of a button, and pushes in while the mouse is down (the logo, radio buttons)
//  - GripKnob: the fingers close around a knob and the wrist turns with it (the radio's knobs)
//  - HoldRing: a hand rests its fingertips on the bezel ring and slides along with it while you drag
//    (the right hand for a drag that starts to the right, the left for one to the left; see GameEngine.RingHand)
//  - on the Esc menu's Hands page both are held up beside the menu, right palm out, left back out, to show their color
//  - Spread: both hands rise in front of the view and part as the cube grows into the Hologram View,
//    and turn palms-in to press it back together as it shrinks
// GameEngine asks during Update, every frame a hand is needed. A hand fades in near what it reaches for,
// lingers a moment after the last ask, then fades away where it is. Just hands: each ends in a closed brass cuff.
// The fade is a dither (see 'dissolve' in room.fs), so the hand never shows through itself.
//
// The hands are a sculpted model that bends at the finger joints (see HandModel), lit by room.fs. Drawn last, over the hologram (see HologramRenderer).
// Hand-local space: the wrist is at the origin, +Z runs out along the fingers, +Y is the back of the hand
// (the palm faces -Y), and +X is the hand's left side when palm-down, which is the right hand's thumb side.
// Sizes are in hand units; HandScale turns them into room units (1 room unit is about 7.5 cm).
public class Hands
{
    // SIZE AND FEEL
    private const float HandScale = 1.3f;        // a little bigger than life, so they read at this camera distance
    private const float HoverGap = 0.35f;        // how far in front of a button the fingertip waits
    private const float ReachSpeed = 14f;        // how quickly a hand moves to what it's reaching for
    private const float FadeInSpeed = 7f;        // share of full visibility gained per second
    private const float FadeOutSpeed = 4f;       // and lost per second once it's done
    private const float ArriveFrom = 0.6f;       // how far back toward the player a hand appears before easing in
    private const float Linger = 0.5f;           // seconds a hand stays after it's no longer needed
    private const float TapTime = 0.18f;         // how long a quick click keeps the finger pushed in
    private const float MaxKnobTwist = 1.3f;     // the wrist turns this far with a knob, then the fingers slip
    private const float DeckSlope = 0.32f;       // a button that faces up: how steeply the hand slopes down to it...
    private const float DeckLean = 0.35f;        // ...and how much it comes in from its own side
    private const float RingGripAngle = 0.3f;    // how far left of the front the left hand holds the ring
    private const float RingSlideMax = 0.5f;     // how far the hand slides along with the ring before it slips
    private const float SpreadDistance = 8f;     // Spread: how far in front of the camera the hands are held
    private const float SpreadDrop = 3.0f;       // how far below the middle of the view the wrists sit
    private const float SpreadNear = 1.5f;       // each wrist's distance from the middle with the cube on the pedestal
    private const float SpreadFar = 4.2f;        // and with the cube fully grown

    private const float ShowDistance = 10f;      // the menu's Hands page: how far in front of the camera the hands are held,
    private const float ShowAside = 3.3f;        // how far to each side at least,
    private const float ShowGap = 1.35f;         // and how far past the menu's edge when it is wide

    // COLOR (Esc menu > Settings > Hands; saved in the settings file). room.fs lights skin with plain white light, so the
    // hands come out the color picked: a rainbow color, Groening yellow or a natural skin tone, with or without vitiligo.
    public const float StartHue = 0.6f;          // blue
    public HandColoring Coloring = HandColoring.Rainbow;
    public float Hue = StartHue;                 // along the rainbow: 0 red, a third green, two thirds blue, 1 red again
    public float SkinDepth = 0.5f, SkinUndertone = 0.2f;    // the place on the skin tone wheel (SkinTones)
    public float Vitiligo = 0f;                  // 0 none, 1 most of the hand without pigment
    private const float PatchFirst = -0.36f, PatchMost = 0.40f;    // how far the patches (HandModel's pattern) grow at each end of the slider
    public static readonly Color GroeningYellow = new Color(255, 217, 15, 255);
    private const float Richness = 0.75f, Brightness = 0.95f;    // how strong and how light every color on the slider is
    private const float NailPale = 0.20f;        // how far the nails go from the hand's own color toward white...
    private static readonly Color NailPink = new Color(238, 190, 180, 255);    // ...or, on natural skin, toward this
    private static readonly Color PalmTone = new Color(226, 172, 146, 255);    // natural palms are lighter: toward this...
    private const float PalmMost = 0.5f;         // ...this far on the deepest skin, hardly on light skin
    private static readonly Color Unpigmented = new Color(243, 212, 197, 255);    // natural skin where vitiligo took the pigment
    private const float PatchPale = 0.62f;       // on other colors, how far the patches go toward white
    public Color SkinColor => Coloring switch
    {
        HandColoring.Yellow => GroeningYellow,
        HandColoring.Skin => SkinTones.At(SkinDepth, SkinUndertone),
        _ => HueColor(Hue),
    };

    // The color at a place on the slider.
    public static Color HueColor(float hue) => Raylib.ColorFromHSV(Math.Clamp(hue, 0f, 1f) * 360f, Richness, Brightness);

    // FINGER CURLS for each kind of reach: index, middle, ring, pinky, thumb. 0 straight, 1 a fist.
    private static readonly float[] RestCurls = { 0.35f, 0.4f, 0.45f, 0.5f, 0.3f };
    private static readonly float[] PressCurls = { 0.08f, 0.85f, 0.9f, 0.9f, 0.35f };
    private static readonly float[] KnobCurls = { 0.5f, 0.9f, 1.0f, 1.0f, 0.55f };
    private static readonly float[] RingCurls = { 0.4f, 0.42f, 0.45f, 0.5f, 0.3f };
    private static readonly float[] ShowCurls = { 0.05f, 0.05f, 0.08f, 0.1f, 0.15f };
    private static readonly float[] SpreadCurls = { 0.1f, 0.08f, 0.1f, 0.14f, 0.2f };

    private enum Reach { None, Press, Knob, Ring, Show, Spread }

    private class Hand
    {
        public readonly float Side;              // +1 right hand, -1 left hand
        public Hand(float side) { Side = side; }

        // What it was asked to do this frame (cleared after each Update)
        public Reach Asked;
        public Vector3 AskedPoint, AskedFacing;
        public float AskedAmount;                // Press: 1 pushed in. Knob: 1 gripping, plus the twist.
        public float AskedTwist;

        // What it's doing, kept for a moment after the last ask
        public Reach Doing;
        public Vector3 Point, Facing;
        public float Amount, Twist;
        public float LingerTimer, TapTimer;
        public float RingSlide;                  // how far it has slid along with the ring this grip

        // The pose it's easing toward, and where it is now
        public Vector3 Wrist;
        public Vector3 From;                     // below the screen on its own side: the poses aim the hand as if it came from here
        public Quaternion Turn = Quaternion.Identity;
        public readonly float[] Curls = (float[])RestCurls.Clone();
        public float Fade;                       // 0 gone, 1 fully there
        public bool Visible => Fade > 0.01f;
    }

    private readonly Hand left = new Hand(-1f);
    private readonly Hand right = new Hand(1f);
    private bool spreadClosing;     // Spread: the cube is shrinking, so the palms face in instead of out

    private Hand Get(HandSide side) => side == HandSide.Right ? right : left;

    // Both hands in a few words, for a bug report (BugKey).
    public string Describe() => string.Join(", ", new[] { left, right }.Select(h =>
        $"{(h.Side > 0f ? "right" : "left")} {h.Doing} shown {h.Fade:0.00} at {h.Wrist:0.0}"));

    // ---------------- ASKING (called during Update) ----------------

    // A fingertip at a button's face. facing: the way the face points, out toward the player.
    public void Press(HandSide side, Vector3 face, Vector3 facing, bool pushed)
    {
        Ask(Get(side), Reach.Press, face, facing, pushed ? 1f : 0f, 0f);
    }

    // The finger stays pushed in for a moment, so even a quick click shows.
    public void Tap(HandSide side) => Get(side).TapTimer = TapTime;

    // Fingers around a knob. center: the middle of the knob; twist: how far it has turned since it was grabbed.
    public void GripKnob(HandSide side, Vector3 center, Vector3 facing, bool gripping, float twist)
    {
        Ask(Get(side), Reach.Knob, center, facing, gripping ? 1f : 0f, twist);
    }

    // Fingertips on the bezel ring. turned: how far the ring turned this frame, so the hand slides with it.
    public void HoldRing(HandSide side, ViewWindow view, float turned)
    {
        Hand hand = Get(side);
        if (hand.Doing != Reach.Ring) hand.RingSlide = 0f;    // a new grip starts where the hand lands

        // A spot on the ring moves backward in angle as the ring turns (see Pedestal.DrawBezelMarkings)
        hand.RingSlide = Math.Clamp(hand.RingSlide - turned, -RingSlideMax, RingSlideMax);
        float angle = MathF.PI / 2f - hand.Side * RingGripAngle + hand.RingSlide;
        Vector3 spot = Pedestal.RingTopSpot(view, angle, out Vector3 outward);
        Ask(hand, Reach.Ring, spot, outward, 0f, 0f);
    }

    // Both hands held up in front of the view. Growing: palms out, parting. Shrinking (closing): palms in, closing.
    // amount: 0 close together (cube on the pedestal), 1 wide apart (fully grown).
    // A hand already asked for something else this frame keeps that job.
    public void Spread(float amount, bool closing)
    {
        spreadClosing = closing;
        if (left.Asked == Reach.None) Ask(left, Reach.Spread, Vector3.Zero, Vector3.UnitZ, amount, 0f);
        if (right.Asked == Reach.None) Ask(right, Reach.Spread, Vector3.Zero, Vector3.UnitZ, amount, 0f);
    }

    private static void Ask(Hand hand, Reach reach, Vector3 point, Vector3 facing, float amount, float twist)
    {
        hand.Asked = reach;
        hand.AskedPoint = point;
        hand.AskedFacing = Vector3.Normalize(facing);
        hand.AskedAmount = amount;
        hand.AskedTwist = twist;
    }

    // ---------------- UPDATE (no drawing) ----------------

    // Moves each hand toward what it was asked for this frame. besideMenu: half the width in pixels of the menu's Hands
    // page while it is open (else 0), so both hands are held up on either side of it.
    public void Update(float dt, Camera3D camera, float besideMenu)
    {
        if (besideMenu > 0f)
        {
            float pixelsPerUnit = Raylib.GetScreenHeight() / (2f * ShowDistance * MathF.Tan(camera.FovY * 0.5f * Raylib.DEG2RAD));
            float aside = MathF.Max(ShowAside, besideMenu / pixelsPerUnit + ShowGap);
            Ask(right, Reach.Show, Vector3.Zero, Vector3.UnitZ, aside, 0f);
            Ask(left, Reach.Show, Vector3.Zero, Vector3.UnitZ, aside, 0f);
        }
        UpdateHand(left, dt, camera);
        UpdateHand(right, dt, camera);
    }

    private void UpdateHand(Hand hand, float dt, Camera3D camera)
    {
        // Take this frame's ask, or keep doing the last one for a moment
        if (hand.Asked != Reach.None)
        {
            hand.Doing = hand.Asked;
            hand.Point = hand.AskedPoint;
            hand.Facing = hand.AskedFacing;
            hand.Amount = hand.AskedAmount;
            hand.Twist = hand.AskedTwist;
            hand.LingerTimer = Linger;
        }
        else
        {
            hand.LingerTimer -= dt;
            if (hand.LingerTimer <= 0f) hand.Doing = Reach.None;
        }
        hand.Asked = Reach.None;
        hand.TapTimer = MathF.Max(0f, hand.TapTimer - dt);

        // Work out the pose it should be in
        CameraFrame(camera, out Vector3 forward, out Vector3 across, out Vector3 up, out _, out _);
        Vector3 goalWrist;
        Quaternion goalTurn;
        float[] goalCurls;
        switch (hand.Doing)
        {
            case Reach.Press:
            {
                hand.From = ApproachFrom(camera, hand.Point, hand.Side);
                bool pushed = hand.Amount > 0f || hand.TapTimer > 0f;
                Vector3 touch = hand.Point + hand.Facing * (pushed ? -0.02f : HoverGap);
                PosePress(hand, touch, out goalWrist, out goalTurn);
                goalCurls = PressCurls;
                break;
            }
            case Reach.Knob:
            {
                hand.From = ApproachFrom(camera, hand.Point, hand.Side);
                bool gripping = hand.Amount > 0f;
                Vector3 grip = hand.Point + hand.Facing * (gripping ? 0f : HoverGap);
                float twist = gripping ? Math.Clamp(hand.Twist, -MaxKnobTwist, MaxKnobTwist) : 0f;
                PoseKnob(hand, grip, twist, out goalWrist, out goalTurn);
                goalCurls = KnobCurls;
                break;
            }
            case Reach.Ring:
                hand.From = ApproachFrom(camera, hand.Point, hand.Side);
                PoseRing(hand, out goalWrist, out goalTurn);
                goalCurls = RingCurls;
                break;
            case Reach.Show:
                // Low on its own side of the menu panel: the right palm toward the camera, the left its back
                goalWrist = camera.Position + forward * ShowDistance + across * (hand.Side * hand.Amount) - up * 2.6f;
                goalTurn = FacingTurn(up - across * (hand.Side * 0.15f), hand.Side > 0f ? forward : -forward);
                hand.From = ApproachFrom(camera, goalWrist, hand.Side);
                goalCurls = ShowCurls;
                break;
            case Reach.Spread:
            {
                // Rising from the bottom of the view on its own side, fingers up, palm turned toward the cube
                // and outward while it grows, or inward (wrists turned the other way) while it shrinks
                float apart = SpreadNear + (SpreadFar - SpreadNear) * hand.Amount;
                goalWrist = camera.Position + forward * SpreadDistance + across * (hand.Side * apart) - up * SpreadDrop;
                Vector3 fingers = up + forward * 0.35f + across * (hand.Side * 0.2f);
                float palmSide = spreadClosing ? -1f : 1f;
                goalTurn = FacingTurn(fingers, -(forward + across * (hand.Side * palmSide * 0.8f)));
                hand.From = ApproachFrom(camera, goalWrist, hand.Side);
                goalCurls = SpreadCurls;
                break;
            }
            default:
                // Done: it stays where it is, relaxes its fingers and fades away
                goalWrist = hand.Wrist;
                goalTurn = hand.Turn;
                goalCurls = RestCurls;
                break;
        }

        // A hand that isn't showing yet appears just short of its pose, so it eases the last bit in as it fades up
        if (hand.Doing != Reach.None && !hand.Visible)
        {
            hand.Wrist = goalWrist + Vector3.Normalize(hand.From - goalWrist) * ArriveFrom;
            hand.Turn = goalTurn;
            Array.Copy(goalCurls, hand.Curls, hand.Curls.Length);
        }

        float k = 1f - MathF.Exp(-ReachSpeed * dt);
        hand.Wrist = Vector3.Lerp(hand.Wrist, goalWrist, k);
        hand.Turn = Quaternion.Normalize(Quaternion.Slerp(hand.Turn, goalTurn, k));
        for (int i = 0; i < hand.Curls.Length; i++) hand.Curls[i] += (goalCurls[i] - hand.Curls[i]) * k;

        float fadeGoal = hand.Doing != Reach.None ? 1f : 0f;
        float fadeStep = (fadeGoal > hand.Fade ? FadeInSpeed : FadeOutSpeed) * dt;
        hand.Fade = Math.Clamp(hand.Fade + Math.Clamp(fadeGoal - hand.Fade, -fadeStep, fadeStep), 0f, 1f);
    }

    // ---------------- POSES ----------------

    // Index finger pointing in and a little down at the button, coming from the hand's own side, thumb tilted up a little.
    // Coming from above keeps the curled fingers out of the table when the button sits low (the radio's).
    // A button that faces up (the deck's) is reached from the player's side: the hand slopes down and away from you, its back up.
    // The wrist is placed so the index fingertip lands on 'touch'.
    private static void PosePress(Hand hand, Vector3 touch, out Vector3 wrist, out Quaternion turn)
    {
        Vector3 arm = Vector3.Normalize(touch - hand.From);
        Vector3 forward = Vector3.Normalize(-hand.Facing + arm * 0.6f - Vector3.UnitY * 0.5f);
        if (hand.Facing.Y > 0.6f) forward = Vector3.Normalize(new Vector3(-hand.Side * DeckLean, -DeckSlope, -1f));
        turn = FacingTurn(forward, Roll(Vector3.UnitY, forward, hand.Side * 0.35f));

        wrist = touch - ToRoom(HandModel.Touch(hand.Side, 0, PressCurls[0]), turn);
    }

    // Coming from above, thumb and index pinching the knob from either side, the other fingers tucked in
    // (the knobs sit low, so a hand on its side would reach into the table). The whole hand turns with the knob.
    // The wrist is placed so the point between the index tip and thumb tip sits on the knob.
    private static void PoseKnob(Hand hand, Vector3 grip, float twist, out Vector3 wrist, out Quaternion turn)
    {
        Vector3 arm = Vector3.Normalize(grip - hand.From);
        Vector3 forward = Vector3.Normalize(-hand.Facing + arm * 0.5f + Vector3.UnitY * 0.3f);
        Quaternion upright = FacingTurn(forward, Roll(Vector3.UnitY, forward, -hand.Side * 0.6f));
        // A knob's angle grows clockwise as seen from the front, which is backward around the facing direction
        turn = Quaternion.Concatenate(upright, Quaternion.CreateFromAxisAngle(hand.Facing, -twist));

        Vector3 between = (HandModel.Touch(hand.Side, 0, KnobCurls[0]) + HandModel.Touch(hand.Side, 4, KnobCurls[4])) / 2f;
        wrist = grip - ToRoom(between, turn);
    }

    // Palm-down over the ring's front, fingertips resting on its top, pointing in toward the middle.
    // The wrist is placed so the middle fingertip lands on the spot.
    private static void PoseRing(Hand hand, out Vector3 wrist, out Quaternion turn)
    {
        Vector3 touch = hand.Point + Vector3.UnitY * 0.06f;
        Vector3 arm = Vector3.Normalize(touch - hand.From);
        Vector3 forward = Vector3.Normalize(-hand.Facing * 0.7f + arm * 0.5f - Vector3.UnitY * 0.25f);
        turn = FacingTurn(forward, Roll(Vector3.UnitY, forward, hand.Side * 0.15f));

        wrist = touch - ToRoom(HandModel.Touch(hand.Side, 1, RingCurls[1]), turn);
    }

    // ---------------- MATH HELPERS ----------------

    // A hand-local point (in hand units) moved into the room, relative to the wrist.
    private static Vector3 ToRoom(Vector3 local, Quaternion turn) => Vector3.Transform(local * HandScale, turn);

    // The turn that points the fingers along 'forward' with the back of the hand toward 'upHint'.
    private static Quaternion FacingTurn(Vector3 forward, Vector3 upHint)
    {
        Vector3 f = Vector3.Normalize(forward);
        Vector3 x = Vector3.Cross(upHint, f);
        if (x.LengthSquared() < 1e-6f) x = Vector3.Cross(Vector3.UnitZ, f);
        x = Vector3.Normalize(x);
        Vector3 y = Vector3.Cross(f, x);

        // Each row is where one of the hand's own axes ends up in the room
        Matrix4x4 axes = new Matrix4x4(
            x.X, x.Y, x.Z, 0f,
            y.X, y.Y, y.Z, 0f,
            f.X, f.Y, f.Z, 0f,
            0f, 0f, 0f, 1f);
        return Quaternion.CreateFromRotationMatrix(axes);
    }

    // 'v' turned around 'axis' by 'angle' radians.
    private static Vector3 Roll(Vector3 v, Vector3 axis, float angle)
    {
        return Vector3.Transform(v, Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), angle));
    }

    // The camera's directions. below: along the bottom edge of the view. inward: across that edge, into the view.
    private static void CameraFrame(Camera3D camera, out Vector3 forward, out Vector3 across, out Vector3 up,
                                    out Vector3 below, out Vector3 inward)
    {
        forward = Vector3.Normalize(camera.Target - camera.Position);
        across = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        up = Vector3.Cross(across, forward);
        float half = camera.FovY * 0.5f * Raylib.DEG2RAD;
        below = Vector3.Normalize(forward * MathF.Cos(half) - up * MathF.Sin(half));
        inward = Vector3.Normalize(forward * MathF.Sin(half) + up * MathF.Cos(half));
    }

    // Where the hand is imagined to come from: just below the bottom of the screen, partway out toward what it
    // reaches for, off to its own side. The poses aim the hand along this, so it looks like it reached in naturally.
    private static Vector3 ApproachFrom(Camera3D camera, Vector3 target, float side)
    {
        CameraFrame(camera, out _, out Vector3 across, out _, out Vector3 below, out Vector3 inward);
        float distance = Vector3.Distance(camera.Position, target);
        return camera.Position + below * (distance * 0.45f) - inward * 1.5f + across * side * (2.5f + 0.06f * distance);
    }

    // ---------------- DRAW (no changes) ----------------

    private HandModel? leftModel, rightModel;

    public void Load(Backdrop backdrop)
    {
        leftModel = new HandModel(-1f, backdrop.RoomShader);
        rightModel = new HandModel(1f, backdrop.RoomShader);
    }

    public void Unload()
    {
        leftModel?.Unload();
        rightModel?.Unload();
    }

    // Called in the room's 3D pass, after the hologram has been laid over the room.
    public void Draw(Backdrop backdrop)
    {
        if (left.Visible) DrawHand(backdrop, left, leftModel!);
        if (right.Visible) DrawHand(backdrop, right, rightModel!);
        backdrop.SetMaterial(RoomMaterial.Paint);
        backdrop.SetDissolve(0f);
    }

    // The brass cuff (closed at the back), then the hand coming out of it.
    private void DrawHand(Backdrop backdrop, Hand hand, HandModel model)
    {
        UnitShapes shapes = backdrop.Shapes;
        Vector3 arm = Vector3.Transform(Vector3.UnitZ, hand.Turn);    // along the hand, from the wrist toward the fingers
        float s = HandScale;

        backdrop.SetDissolve(1f - hand.Fade);
        backdrop.SetMaterial(RoomMaterial.Brass);
            Vector3 cuffBack = hand.Wrist - arm * 1.25f * s;
            shapes.CylinderAlong(cuffBack, arm, 0.4f * s, 0.85f * s, Palette.MetalBrass);
            shapes.Ball(cuffBack, new Vector3(0.4f * s), Palette.MetalBrass);
        bool natural = Coloring == HandColoring.Skin;
        Color patch = natural ? Unpigmented : Palette.Mix(SkinColor, Color.White, PatchPale);
        backdrop.SetSkin(PalmTone, natural ? PalmMost * SkinDepth : 0f, patch, Vitiligo > 0f ? 1f : 0f, float.Lerp(PatchFirst, PatchMost, Vitiligo) + hand.Side * 0.05f);
        backdrop.SetMaterial(RoomMaterial.Skin);
            model.DrawSkin(hand.Curls, hand.Wrist, hand.Turn, s, SkinColor);
        backdrop.SetMaterial(RoomMaterial.Nail);
            model.DrawNails(hand.Wrist, hand.Turn, s, Palette.Mix(SkinColor, natural ? NailPink : Color.White, NailPale));
    }
}
