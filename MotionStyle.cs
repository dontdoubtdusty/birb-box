// How a birb's movements look: the numbers BirbAnimator uses for one birb.
// Saved with the birb's shape, so each design can move in its own way.
// Angles are degrees. HopHeight is in world units; HeadBob is in birb units.
// The three presets at the bottom are the built-in families' movements; StarterBirbs and recipes (PartKit) copy them.
public class MotionStyle
{
    public float HopHeight = 0.12f;    // how high each hop goes
    public float HeadBob = 0.12f;      // how far the head thrusts forward and back
    public float StepSwing = 20f;      // walkers: how far each leg swings per step
    public float WingSpread = 80f;     // how far the wings open when flying
    public float FlapAngle = 45f;      // how far the wings beat up and down
    public float FlapSpeed = 20f;      // wing beats (radians per second)
    public float LookAngle = 55f;      // how far the head turns when looking around
    public float LookStep = 0.7f;      // seconds between head turns (smaller = more jittery)
    public float TailFlick = 35f;      // tail flick after landing

    public MotionStyle Copy() => (MotionStyle)MemberwiseClone();

    // PRESETS: copy before changing (Perky.Copy()), since these are shared.
    public static readonly MotionStyle Perky = new MotionStyle();    // the Emberwing's: the defaults above
    public static readonly MotionStyle Steady = new MotionStyle      // the Dusk Dove's: slow wings, a strong head bob
    {
        HeadBob = 0.18f, StepSwing = 22f, FlapSpeed = 14f, FlapAngle = 50f, LookAngle = 35f, LookStep = 1.1f,
    };
    public static readonly MotionStyle Flighty = new MotionStyle     // the Gildfinch's: small hops, fast wings, jittery looks
    {
        HopHeight = 0.1f, FlapSpeed = 28f, FlapAngle = 40f, LookStep = 0.45f, TailFlick = 45f,
    };
}
