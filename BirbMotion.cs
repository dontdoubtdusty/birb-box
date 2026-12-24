using System.Numerics;
using Raylib_cs;

// How far each kind of part is moved from its rest pose, for one bird on one frame.
// Angles are degrees, turned around the part's joint.
public struct BirbMotion
{
    public float Bounce;        // world units the whole bird is lifted (the hop)
    public float BodyPitch;     // + tips the body forward
    public float BodyLift;      // birb units, for breathing
    public float HeadPitch;     // + looks down
    public float HeadYaw;       // + turns to its left
    public float HeadTilt;      // + tilts toward its right shoulder
    public float HeadForward;   // birb units, the pigeon-style neck bob
    public float BeakDip;       // + dips the beak down
    public float WingSpread;    // 0 = folded, about 80 = spread out
    public float WingFlap;      // + raises the wings
    public float TailPitch;     // + lifts the tail
    public float TailYaw;       // + swings the tail to its left (a wag)
    public float LegTuck;       // + swings both legs back
    public float LegSwing;      // + swings the left leg forward and the right leg back (walking)
    public float Squash;        // + stretches the body taller and thinner, - squashes it flatter and wider
    public float Fluff;         // 0 = sleek, about 0.12 = feathers puffed up
    public float WingStretch;   // degrees the left wing reaches out on its own (an idle stretch)
    public float LegLift;       // degrees the left leg swings forward and up on its own (a scratch)
    public float EyeClose;      // 0 = open, 1 = shut (a blink)

    public static BirbMotion Lerp(BirbMotion a, BirbMotion b, float t)
    {
        return new BirbMotion
        {
            Bounce = float.Lerp(a.Bounce, b.Bounce, t),
            BodyPitch = float.Lerp(a.BodyPitch, b.BodyPitch, t),
            BodyLift = float.Lerp(a.BodyLift, b.BodyLift, t),
            HeadPitch = float.Lerp(a.HeadPitch, b.HeadPitch, t),
            HeadYaw = float.Lerp(a.HeadYaw, b.HeadYaw, t),
            HeadTilt = float.Lerp(a.HeadTilt, b.HeadTilt, t),
            HeadForward = float.Lerp(a.HeadForward, b.HeadForward, t),
            BeakDip = float.Lerp(a.BeakDip, b.BeakDip, t),
            WingSpread = float.Lerp(a.WingSpread, b.WingSpread, t),
            WingFlap = float.Lerp(a.WingFlap, b.WingFlap, t),
            TailPitch = float.Lerp(a.TailPitch, b.TailPitch, t),
            TailYaw = float.Lerp(a.TailYaw, b.TailYaw, t),
            LegTuck = float.Lerp(a.LegTuck, b.LegTuck, t),
            LegSwing = float.Lerp(a.LegSwing, b.LegSwing, t),
            Squash = float.Lerp(a.Squash, b.Squash, t),
            Fluff = float.Lerp(a.Fluff, b.Fluff, t),
            WingStretch = float.Lerp(a.WingStretch, b.WingStretch, t),
            LegLift = float.Lerp(a.LegLift, b.LegLift, t),
            EyeClose = float.Lerp(a.EyeClose, b.EyeClose, t),
        };
    }
}

// How a motion moves one part. Apart from the rest of BirbAnimator so tools/BirbCheck can use it without the game.
public partial class BirbAnimator
{
    // ---------------- PARTS ----------------

    // How one part is moved by the motion, turning around its own joint. Its parents are added by BirbBuilder.
    public static Matrix4x4 PartMotion(BirbPart part, BirbMotion m)
    {
        Matrix4x4 turn;
        Vector3 move = Vector3.Zero;

        switch (part.Role)
        {
            case PartRole.Body:
                // Squash, stretch and fluff scale the body (and everything hanging from it) around its bottom
                float tall = (1f + m.Squash) * (1f + m.Fluff);
                float wide = (1f - m.Squash * 0.5f) * (1f + m.Fluff);
                turn = Then(Raymath.MatrixScale(wide, tall, wide), TurnX(m.BodyPitch));
                move = new Vector3(0f, m.BodyLift, 0f);
                break;
            case PartRole.Head:
                turn = Then(Then(TurnX(m.HeadPitch), TurnZ(m.HeadTilt)), TurnY(m.HeadYaw));
                move = new Vector3(0f, 0f, m.HeadForward);
                break;
            case PartRole.Beak:
                turn = TurnX(m.BeakDip);
                break;
            case PartRole.Wing:
                // swing out to the side, then flap up and down; the right wing does the mirror image.
                // An idle stretch reaches only the left wing out.
                float spread = m.WingSpread + (part.Side > 0f ? m.WingStretch : 0f);
                turn = Then(TurnY(-spread * part.Side), TurnZ(m.WingFlap * part.Side));
                break;
            case PartRole.Eye:
                // A blink flattens the eye toward its middle (the eye's joint is at its bottom)
                float open = 1f - 0.9f * m.EyeClose;
                turn = Raymath.MatrixScale(1f, open, 1f);
                move = new Vector3(0f, part.Scale.Y * (1f - open), 0f);
                break;
            case PartRole.Tail:
                turn = Then(TurnX(m.TailPitch), TurnY(-m.TailYaw));    // the tail points back, so its left is a negative turn
                break;
            case PartRole.Leg:
                // forward is a negative turn; a scratch lifts only the left leg
                turn = TurnX(m.LegTuck - m.LegSwing * part.Side - (part.Side > 0f ? m.LegLift : 0f));
                break;
            default:
                return Matrix4x4.Identity;
        }

        // To turn around the joint: move the joint to the origin, turn, then move it back (plus any extra move).
        Vector3 j = part.Offset;
        return Then(Then(Raymath.MatrixTranslate(-j.X, -j.Y, -j.Z), turn),
                    Raymath.MatrixTranslate(j.X + move.X, j.Y + move.Y, j.Z + move.Z));
    }

    private static Matrix4x4 TurnX(float degrees) => Raymath.MatrixRotateX(degrees * Raylib.DEG2RAD);
    private static Matrix4x4 TurnY(float degrees) => Raymath.MatrixRotateY(degrees * Raylib.DEG2RAD);
    private static Matrix4x4 TurnZ(float degrees) => Raymath.MatrixRotateZ(degrees * Raylib.DEG2RAD);
    private static Matrix4x4 Then(Matrix4x4 first, Matrix4x4 second) => Raymath.MatrixMultiply(first, second);
}
