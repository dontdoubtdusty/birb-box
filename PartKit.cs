using System.Numerics;
using Raylib_cs;

// The part kit: tested groups of parts that a recipe (BirbRecipe.cs) puts together into a whole birb.
// A recipe picks one option per slot (body, head, neck, beak, crest, wings, tail, legs), any markings, and colors;
// PartKit.Build turns that plan into an ordinary BirbShape, so everything after (drawing, animation, saves) is unchanged.
//
// Everything is placed from a FRAME worked out from the body and head: the body's half-sizes (W wide, H tall, L long,
// centered on the birb's middle) and the head's middle and radii. Beaks, eyes, crests and head markings are placed on
// the head's surface (HeadPoint), wings and tails at shares of the body, so every option fits every other.
// The numbers started from the built-in birbs (StarterBirbs.cs): a Round body and Round head with a Thick beak,
// Pointed crest and Mask is the Emberwing's build.
//
// Units, joints and directions are explained at the top of BirbShape.cs. Raylib turns a part around Y first, then X,
// then Z, so a Z turn swings a part that points back (a tail fork, a tuft) out to the side: positive Z toward -X.
// Draw-free: this only makes data, so it can be checked without the game.

public enum BodyKind { Round, Plump, Slim, Long, Tall }
public enum HeadKind { Round, Small, Big, Flat }
public enum NeckKind { Short, Long }
public enum BeakKind { Tiny, Short, Thick, Long, Probing, Hooked, Flat }
public enum CrestKind { None, Pointed, Tuft, Plume, Topknot }
public enum WingKind { Rounded, Short, Long, Pointed }
public enum TailKind { Short, Long, Fan, Forked, Cocked }
public enum LegKind { Short, Medium, Long }
public enum MarkingKind { Cap, Mask, Bib, Breast, Belly, EyeRing, EyeStripe, Cheeks, Collar, Speckles, WingBars, WingTips, TailBand }
public enum MotionKind { Perky, Steady, Flighty }

// The colors of each part of the birb, already worked out (the recipe fills in any it leaves out).
public class KitColors
{
    public Color Body, Head, Wing, Tail, Crest, Beak, Legs, Eye;
}

// One marking and its color.
public readonly record struct KitMarking(MarkingKind Kind, Color Color);

// Everything PartKit needs to build one birb: an option per slot, the markings, colors and movement.
public class KitPlan
{
    public BodyKind Body;
    public HeadKind Head;
    public NeckKind Neck;
    public BeakKind Beak;
    public CrestKind Crest;
    public WingKind Wings;
    public TailKind Tail;
    public LegKind Legs;
    public List<KitMarking> Markings = new();
    public KitColors Colors = new();
    public Gait Gait = Gait.Hop;
    public MotionKind Motion = MotionKind.Perky;
}

public static class PartKit
{
    private const string Sphere = PartLibrary.Sphere;
    private const string Cone = PartLibrary.Cone;
    private const string Cube = PartLibrary.Cube;

    // Builds the birb a plan describes.
    public static BirbShape Build(KitPlan plan, string name) => new Builder(plan, name).Shape;

    // The movement preset a recipe names, as a fresh copy.
    public static MotionStyle StyleFor(MotionKind motion) => motion switch
    {
        MotionKind.Steady => MotionStyle.Steady.Copy(),
        MotionKind.Flighty => MotionStyle.Flighty.Copy(),
        _ => MotionStyle.Perky.Copy(),
    };

    // ---------------- SLOT TABLES ----------------

    // Body half-sizes: wide, tall, long. Round is the Emberwing's.
    private static Vector3 BodySize(BodyKind body) => body switch
    {
        BodyKind.Plump => new(0.86f, 0.8f, 1.0f),
        BodyKind.Slim => new(0.58f, 0.66f, 0.98f),
        BodyKind.Long => new(0.64f, 0.6f, 1.4f),
        BodyKind.Tall => new(0.7f, 0.86f, 0.9f),
        _ => new(0.75f, 0.72f, 1.0f),
    };

    // Head radii, and where its middle sits as shares of the body's height and length.
    private static (Vector3 radii, float up, float forward) HeadSize(HeadKind head) => head switch
    {
        HeadKind.Small => (new(0.4f, 0.4f, 0.42f), 0.92f, 0.8f),
        HeadKind.Big => (new(0.6f, 0.58f, 0.6f), 0.98f, 0.6f),
        HeadKind.Flat => (new(0.5f, 0.46f, 0.6f), 1.0f, 0.74f),
        _ => (new(0.5f, 0.5f, 0.5f), 1.0f, 0.7f),
    };

    // A beak: its mesh, half-width, half-length, half-height (sized for the Emberwing's head) and how far it droops.
    private static (string mesh, float wide, float half, float tall, float droop) BeakSize(BeakKind beak) => beak switch
    {
        BeakKind.Tiny => (Cone, 0.085f, 0.16f, 0.085f, 0f),
        BeakKind.Short => (Cone, 0.12f, 0.17f, 0.12f, 0f),
        BeakKind.Long => (Cone, 0.085f, 0.36f, 0.085f, 4f),
        BeakKind.Probing => (Cone, 0.07f, 0.42f, 0.07f, 22f),
        BeakKind.Hooked => (Cone, 0.14f, 0.2f, 0.14f, 10f),
        BeakKind.Flat => (Sphere, 0.16f, 0.3f, 0.06f, 3f),
        _ => (Cone, 0.17f, 0.21f, 0.17f, 0f),
    };

    // A wing: its mesh, length (share of the body's length), height (share of the Emberwing's) and turn back.
    private static (string mesh, float length, float height, float back) WingSize(WingKind wing) => wing switch
    {
        WingKind.Short => (Sphere, 0.66f, 0.5f, -104f),
        WingKind.Long => (Sphere, 1.0f, 0.42f, -99f),
        WingKind.Pointed => (Sphere, 0.62f, 0.46f, -100f),     // an egg with a long cone point added behind it (AddWingPoint)
        _ => (Sphere, 0.8f, 0.48f, -102f),
    };

    // Leg length; long legs are a little thinner, with longer toes.
    private static float LegLength(LegKind legs) => legs switch
    {
        LegKind.Medium => 0.52f,
        LegKind.Long => 0.95f,
        _ => 0.4f,
    };

    // ---------------- THE BUILDER ----------------

    // Builds one birb: works out the frame, then adds each slot's parts and the markings.
    private class Builder
    {
        public readonly BirbShape Shape;
        private readonly KitPlan plan;
        private readonly KitColors colors;

        // THE FRAME
        private readonly float W, H, L;           // body half-sizes
        private readonly Vector3 headMiddle;
        private readonly Vector3 headRadii;
        private readonly float k;                 // head size against the Emberwing's (radius 0.5)
        private readonly Vector3 eyeMiddle;
        private readonly float eyeRadius;
        private Vector3 neckBase;                 // where a long neck leaves the body (unused for a short neck)

        // THE LEFT WING AND THE TAILS, kept for the markings that hang from them
        private Vector3 wingJoint, wingTurn;
        private string wingMesh = Sphere;
        private float wingHalf, wingThick, wingHeight;
        private Vector3 pointStart;                   // a pointed wing's cone: where it starts and its sizes
        private float pointHalf, pointThick, pointHeight;
        private readonly List<(string name, BirbPart part, bool pair)> tails = new();

        public Builder(KitPlan plan, string name)
        {
            this.plan = plan;
            colors = plan.Colors;
            Shape = new BirbShape(name) { Gait = plan.Gait, Style = StyleFor(plan.Motion) };

            Vector3 body = BodySize(plan.Body);
            (W, H, L) = (body.X, body.Y, body.Z);
            (Vector3 radii, float up, float forward) = HeadSize(plan.Head);
            headRadii = radii;
            headMiddle = new Vector3(0f, up * H, forward * L);
            if (plan.Neck == NeckKind.Long)
            {
                neckBase = new Vector3(0f, 0.25f * H, 0.6f * L);
                headMiddle += new Vector3(0f, 0.6f * H, 0.12f * L);
            }
            k = headRadii.X / 0.5f;
            eyeMiddle = HeadPoint(0.6f, 0.2f, 0.7f);
            eyeRadius = 0.14f * headRadii.X;

            AddBody();
            AddHead();
            AddBeak();
            AddCrest();
            AddWings();
            AddTail();
            AddLegs();
            foreach (KitMarking marking in plan.Markings) AddMarking(marking);
        }

        // A point on (or near) the head, given in head radii from its middle: (0, 1, 0) is the crown.
        private Vector3 HeadPoint(float x, float y, float z) => headMiddle + headRadii * new Vector3(x, y, z);

        private void AddBody()
        {
            Add(new BirbPart("Body", Sphere, new(0f, -H, 0f), new(W, H, L), Vector3.Zero, colors.Body) { Role = PartRole.Body });
            if (plan.Neck != NeckKind.Long) return;

            // A long neck: a narrow egg from the shoulders up into the head's middle, leaning the way the head sits
            Vector3 reach = headMiddle - neckBase;
            float lean = MathF.Atan2(reach.Z, reach.Y) * Raylib.RAD2DEG;
            Vector3 size = new(0.6f * headRadii.X, reach.Length() / 2f, 0.6f * headRadii.Z);
            Add(new BirbPart("Neck", Sphere, neckBase, size, new(lean, 0f, 0f), colors.Body) { Parent = "Body" });
        }

        // The head grows up from its bottom, so its joint is under its middle. Eyes sit on its front sides.
        private void AddHead()
        {
            Add(new BirbPart("Head", Sphere, headMiddle - new Vector3(0f, headRadii.Y, 0f), headRadii, Vector3.Zero, colors.Head)
                { Role = PartRole.Head, Parent = "Body" });
            BirbPart eye = AtMiddle("Left Eye", Sphere, eyeMiddle, new(eyeRadius), Vector3.Zero, colors.Eye, "Head", pair: true);
            eye.Role = PartRole.Eye;
            Shape.AddPair(eye, "Right Eye");
        }

        // The beak's base is buried in the front of the head, a little below its middle.
        private void AddBeak()
        {
            (string mesh, float wide, float half, float tall, float droop) = BeakSize(plan.Beak);
            Vector3 turn = new(90f + droop, 0f, 0f);
            // A flat bill is buried deeper and sits lower, so its widest part clears the face instead of showing a block
            Vector3 joint = plan.Beak == BeakKind.Flat ? HeadPoint(0f, -0.2f, 0.6f) : HeadPoint(0f, -0.12f, 0.76f);
            Add(new BirbPart("Beak", mesh, joint, new Vector3(wide, half, tall) * k, turn, colors.Beak) { Role = PartRole.Beak, Parent = "Head" });

            if (plan.Beak != BeakKind.Hooked) return;
            // A hook: a short cone near the tip, curling down
            Vector3 tip = joint + Along(turn) * (2f * half * k * 0.8f);
            Add(new BirbPart("Beak Hook", Cone, tip, new Vector3(wide * 0.3f, half * 0.32f, wide * 0.3f) * k,
                new(turn.X + 80f, 0f, 0f), colors.Beak) { Parent = "Beak" });
        }

        private void AddCrest()
        {
            Vector3 r = headRadii;
            switch (plan.Crest)
            {
                case CrestKind.Pointed:
                    // The Emberwing's: one cone leaning back off the crown
                    Add(new BirbPart("Crest", Cone, HeadPoint(0f, 0.54f, -0.16f), new(0.4f * r.X, 0.64f * r.Y, 0.4f * r.X),
                        new(-25f, 0f, 0f), colors.Crest) { Parent = "Head" });
                    break;
                case CrestKind.Tuft:
                    // Three thin spikes, the outer two fanned out to the sides
                    Add(new BirbPart("Crest", Cone, HeadPoint(0f, 0.62f, 0f), new(0.13f * r.X, 0.5f * r.Y, 0.13f * r.X),
                        new(-35f, 0f, 0f), colors.Crest) { Parent = "Head" });
                    Shape.AddPair(new BirbPart("Left Crest", Cone, HeadPoint(0.18f, 0.58f, -0.04f), new(0.12f * r.X, 0.42f * r.Y, 0.12f * r.X),
                        new(-42f, 0f, -16f), colors.Crest) { Parent = "Head" }, "Right Crest");
                    break;
                case CrestKind.Plume:
                    // One long thin spike swept far back
                    Add(new BirbPart("Crest", Cone, HeadPoint(0f, 0.7f, -0.25f), new(0.12f * r.X, 0.9f * r.Y, 0.12f * r.X),
                        new(-65f, 0f, 0f), colors.Crest) { Parent = "Head" });
                    break;
                case CrestKind.Topknot:
                    // A short comma of a plume curling forward over the forehead (a quail's): a plump egg standing
                    // on the crown with a smaller one on its end, leaning further forward
                    Vector3 size = new(0.2f * r.X, 0.3f * r.Y, 0.2f * r.X);
                    Vector3 turn = new(8f, 0f, 0f);
                    Vector3 middle = HeadPoint(0f, 1.0f, 0.12f);
                    AtMiddle("Crest", Sphere, middle, size, turn, colors.Crest, "Head");
                    Vector3 curlSize = new(0.14f * r.X, 0.24f * r.Y, 0.14f * r.X);
                    Vector3 curlTurn = new(58f, 0f, 0f);
                    Vector3 curlMiddle = middle + Along(turn) * (0.8f * size.Y) + Along(curlTurn) * (0.9f * curlSize.Y);
                    AtMiddle("Crest Curl", Sphere, curlMiddle, curlSize, curlTurn, colors.Crest, "Head");
                    break;
            }
        }

        // Wings lie along the body's sides from the shoulder back, like the built-in birbs'.
        private void AddWings()
        {
            (string mesh, float length, float height, float back) = WingSize(plan.Wings);
            wingMesh = mesh;
            wingJoint = new Vector3(0.83f * W, 0.35f * H, 0.62f * L);
            wingTurn = new Vector3(back, 0f, 8f);
            wingHalf = length * L;
            wingThick = 0.16f * W / 0.75f;
            wingHeight = height * H / 0.72f;
            Shape.AddPair(new BirbPart("Left Wing", mesh, wingJoint, new(wingThick, wingHalf, wingHeight), wingTurn, colors.Wing)
                { Role = PartRole.Wing, Parent = "Body" }, "Right Wing");
            if (plan.Wings == WingKind.Pointed) AddWingPoint();
        }

        // A pointed wing is the egg plus a long cone starting at its middle and narrowing to a point past its end,
        // so the outline is a leaf drawn out into a tip (a falcon's or swift's) instead of a flat-faced blade.
        private void AddWingPoint()
        {
            pointHalf = 0.95f * wingHalf;
            pointThick = 0.95f * wingThick;
            pointHeight = 0.9f * wingHeight;
            pointStart = wingJoint + Along(wingTurn) * wingHalf;
            Shape.AddPair(new BirbPart("Left Wing Point", Cone, pointStart, new(pointThick, pointHalf, pointHeight), wingTurn, colors.Wing)
                { Parent = "Left Wing" }, "Right Wing Point", rightParent: "Right Wing");
        }

        // The tail leaves the back of the body a little above its middle.
        private void AddTail()
        {
            float wide = W / 0.75f;
            Vector3 joint = new(0f, 0.38f * H, -0.72f * L);
            switch (plan.Tail)
            {
                case TailKind.Long:
                    AddTailPart(Cube, joint, new(0.2f * wide, 0.7f * L, 0.045f), new(-100f, 0f, 0f));
                    break;
                case TailKind.Fan:
                    AddTailPart(Sphere, joint, new(0.42f * wide, 0.6f * L, 0.05f), new(-106f, 0f, 0f));
                    break;
                case TailKind.Forked:
                    // Two long thin blades, splayed apart
                    BirbPart left = new("Left Tail", Cube, joint + new Vector3(0.06f * wide, 0f, 0f), new(0.075f * wide, 0.72f * L, 0.04f),
                        new(-100f, 0f, -7f), colors.Tail) { Role = PartRole.Tail, Parent = "Body" };
                    Shape.AddPair(left, "Right Tail");
                    tails.Add(("Left Tail", left, true));
                    break;
                case TailKind.Cocked:
                    // Held up high, a wren's
                    AddTailPart(Cube, new(0f, 0.5f * H, -0.7f * L), new(0.17f * wide, 0.48f * L, 0.05f), new(-38f, 0f, 0f));
                    break;
                default:
                    AddTailPart(Cube, joint, new(0.22f * wide, 0.4f * L, 0.05f), new(-112f, 0f, 0f));
                    break;
            }
        }

        private void AddTailPart(string mesh, Vector3 joint, Vector3 size, Vector3 turn)
        {
            BirbPart tail = new("Tail", mesh, joint, size, turn, colors.Tail) { Role = PartRole.Tail, Parent = "Body" };
            Add(tail);
            tails.Add(("Tail", tail, false));
        }

        // Two thin legs from the hips, each with a flat foot pointing forward (as StarterBirbs.AddLegs).
        private void AddLegs()
        {
            float length = LegLength(plan.Legs);
            bool tall = plan.Legs == LegKind.Long;
            float x = 0.33f * W, hip = -0.89f * H, ankle = hip - length;
            float thick = tall ? 0.035f : 0.04f;
            Shape.AddPair(new BirbPart("Left Leg", Cube, new(x, hip, 0.1f), new(thick, length / 2f, thick), new(180f, 0f, 0f), colors.Legs)
                { Role = PartRole.Leg }, "Right Leg");
            Shape.AddPair(new BirbPart("Left Foot", Cube, new(x, ankle, 0.08f), new(0.05f, tall ? 0.11f : 0.08f, 0.02f), new(90f, 0f, 0f), colors.Legs)
                { Parent = "Left Leg" }, "Right Foot", rightParent: "Right Leg");
        }

        // ---------------- MARKINGS ----------------

        // Most markings are a second egg overlapping the head or body, moved a little so only the patch that should
        // show pokes out (a cap pokes out on top, a breast at the front). They follow the head or body's curve for free.
        private void AddMarking(KitMarking marking)
        {
            Color c = marking.Color;
            Vector3 r = headRadii;
            switch (marking.Kind)
            {
                case MarkingKind.Cap:
                    AtMiddle("Cap", Sphere, HeadPoint(0f, 0.6f, 0.1f), r * new Vector3(0.88f, 0.45f, 0.86f), Vector3.Zero, c, "Head");
                    break;
                case MarkingKind.Mask:
                    AtMiddle("Mask", Sphere, HeadPoint(0f, 0.02f, 0.5f), r * new Vector3(0.8f, 0.38f, 0.55f), Vector3.Zero, c, "Head");
                    break;
                case MarkingKind.Bib:
                    // Chin and throat: the head's egg, shrunk and lowered, pokes out under the beak
                    AtMiddle("Bib", Sphere, HeadPoint(0f, -0.3f, 0.12f), r * new Vector3(0.88f, 0.78f, 0.9f), Vector3.Zero, c, "Head");
                    break;
                case MarkingKind.Breast:
                    AtMiddle("Breast", Sphere, new(0f, 0.04f * H, 0.13f * L), new(0.93f * W, 0.9f * H, 0.92f * L), Vector3.Zero, c, "Body");
                    break;
                case MarkingKind.Belly:
                    AtMiddle("Belly", Sphere, new(0f, -0.24f * H, 0.14f * L), new(0.9f * W, 0.8f * H, 0.88f * L), Vector3.Zero, c, "Body");
                    break;
                case MarkingKind.EyeRing:
                    // A pale ball sunk behind each eye, so it shows as a ring around it
                    Vector3 outward = Vector3.Normalize((eyeMiddle - headMiddle) / (r * r));
                    BirbPart ring = AtMiddle("Left Eye Ring", Sphere, eyeMiddle - outward * (0.9f * eyeRadius), new(1.75f * eyeRadius), Vector3.Zero, c, "Head", pair: true);
                    Shape.AddPair(ring, "Right Eye Ring");
                    break;
                case MarkingKind.EyeStripe:
                    Shape.AddPair(SidePatch("Left Eye Stripe", new(0.86f, 0.2f, 0.36f), r * new Vector3(0.07f, 0.13f, 0.48f), c), "Right Eye Stripe");
                    break;
                case MarkingKind.Cheeks:
                    Shape.AddPair(SidePatch("Left Cheek", new(0.78f, -0.32f, 0.45f), r * new Vector3(0.07f, 0.24f, 0.3f), c), "Right Cheek");
                    break;
                case MarkingKind.Collar:
                    AddCollar(c);
                    break;
                case MarkingKind.Speckles:
                    AddSpeckles(c);
                    break;
                case MarkingKind.WingBars:
                    AddWingBars(c);
                    break;
                case MarkingKind.WingTips:
                    AddWingTips(c);
                    break;
                case MarkingKind.TailBand:
                    AddTailBand(c);
                    break;
            }
        }

        // A thin flat patch lying on the side of the head, turned to face the way the head's surface does there.
        // where: a direction from the head's middle, in head radii (it is pushed out to the surface).
        private BirbPart SidePatch(string name, Vector3 where, Vector3 size, Color color)
        {
            Vector3 onSurface = headMiddle + headRadii * Vector3.Normalize(where) * 0.95f;     // sunk a little so its ends do not stick out
            Vector3 facing = Vector3.Normalize(where / headRadii);
            float yaw = -MathF.Atan2(facing.Z, facing.X) * Raylib.RAD2DEG;
            return AtMiddle(name, Sphere, onSurface, size, new(0f, yaw, 0f), color, "Head", pair: true);
        }

        // A thin ring around the neck where it leaves the body (or halfway up a long neck).
        private void AddCollar(Color color)
        {
            if (plan.Neck == NeckKind.Long)
            {
                Vector3 reach = headMiddle - neckBase;
                float lean = MathF.Atan2(reach.Z, reach.Y) * Raylib.RAD2DEG;
                AtMiddle("Collar", Sphere, neckBase + reach * 0.55f, new(0.72f * headRadii.X, 0.1f * headRadii.Y, 0.72f * headRadii.Z), new(lean, 0f, 0f), color, "Body");
                return;
            }
            // Where the body's top passes under the head's middle, and how wide the head is at that height
            float z = headMiddle.Z;
            float y = H * MathF.Sqrt(MathF.Max(0f, 1f - z * z / (L * L))) + 0.03f;
            float across = MathF.Sqrt(MathF.Max(0.1f, 1f - MathF.Pow((y - headMiddle.Y) / headRadii.Y, 2f)));
            Vector3 size = new(1.06f * across * headRadii.X, 0.22f * headRadii.Y, 1.06f * across * headRadii.Z);
            AtMiddle("Collar", Sphere, new(0f, y, z - 0.04f), size, Vector3.Zero, color, "Body");
        }

        // Small dots scattered over the breast, half sunk into the body.
        private static readonly Vector3[] SpeckleSpots =
        {
            new(0.3f, -0.05f, 0.95f), new(-0.3f, -0.05f, 0.95f), new(0f, -0.25f, 0.97f), new(0f, 0.15f, 0.99f),
            new(0.22f, -0.45f, 0.87f), new(-0.22f, -0.45f, 0.87f), new(0.5f, -0.25f, 0.83f), new(-0.5f, -0.25f, 0.83f),
        };

        private void AddSpeckles(Color color)
        {
            float dot = 0.045f * W / 0.75f;
            for (int i = 0; i < SpeckleSpots.Length; i++)
            {
                Vector3 u = Vector3.Normalize(SpeckleSpots[i]);
                AtMiddle($"Speckle {i + 1}", Sphere, new Vector3(W, H, L) * u * 0.97f, new(dot), Vector3.Zero, color, "Body");
            }
        }

        // A pale bar across each wing (the Gildfinch's): a thin slice of egg a touch fatter than the wing, so it shows
        // as a stripe wrapped round the wing's surface and never sticks out as a tab.
        private void AddWingBars(Color color)
        {
            Vector3 middle = wingJoint + Along(wingTurn) * (wingHalf * 1.2f);
            BirbPart bar = AtMiddle("Left Wing Bar", Sphere, middle, new(1.05f * wingThick, 0.17f * wingHalf, 1.05f * wingHeight), wingTurn, color, "Left Wing", pair: true);
            Shape.AddPair(bar, "Right Wing Bar", rightParent: "Right Wing");
        }

        // Each wing's last third in another color.
        private void AddWingTips(Color color)
        {
            Vector3 along = Along(wingTurn);
            BirbPart tip;
            if (plan.Wings == WingKind.Pointed)
            {
                // The point narrows evenly, so a slightly fatter cone over its last 55 percent fits it
                tip = new BirbPart("Left Wing Tip", Cone, pointStart + along * (2f * pointHalf * 0.45f),
                    new(0.58f * pointThick, 0.56f * pointHalf, 0.58f * pointHeight), wingTurn, color) { Parent = "Left Wing" };
            }
            else
            {
                tip = AtMiddle("Left Wing Tip", Sphere, wingJoint + along * (2f * wingHalf * 0.82f),
                    new(0.82f * wingThick, 0.36f * wingHalf, 0.6f * wingHeight), wingTurn, color, "Left Wing", pair: true);
            }
            Shape.AddPair(tip, "Right Wing Tip", rightParent: "Right Wing");
        }

        // A band across the end of the tail (each blade of a forked tail).
        private void AddTailBand(Color color)
        {
            foreach ((string name, BirbPart tail, bool pair) in tails)
            {
                Vector3 along = Along(tail.Rotation);
                bool round = tail.Mesh == Sphere;
                Vector3 middle = tail.Offset + along * (2f * tail.Scale.Y * (round ? 0.86f : 0.88f));
                Vector3 size = round
                    ? new(tail.Scale.X * 0.72f, tail.Scale.Y * 0.18f, tail.Scale.Z * 1.4f)
                    : new(tail.Scale.X * 1.06f, tail.Scale.Y * 0.12f, tail.Scale.Z * 1.5f);
                string bandName = pair ? "Left Tail Band" : "Tail Band";
                BirbPart band = AtMiddle(bandName, tail.Mesh, middle, size, tail.Rotation, color, name, pair: pair);
                if (pair) Shape.AddPair(band, "Right Tail Band", rightParent: "Right Tail");
            }
        }

        // ---------------- HELPERS ----------------

        private void Add(BirbPart part) => Shape.Parts.Add(part);

        // A sphere or cube placed by its middle instead of its joint. Added to the shape unless it's the left half
        // of a pair (the caller adds both with AddPair).
        private BirbPart AtMiddle(string name, string mesh, Vector3 middle, Vector3 size, Vector3 turn, Color color, string parent, bool pair = false)
        {
            Vector3 joint = middle - Turned(turn, new Vector3(0f, size.Y, 0f));
            BirbPart part = new(name, mesh, joint, size, turn, color) { Parent = parent };
            if (!pair) Add(part);
            return part;
        }

        // The way a part turned by these degrees points (its mesh's +Y), length 1.
        private static Vector3 Along(Vector3 turn) => Turned(turn, Vector3.UnitY);

        private static Vector3 Turned(Vector3 turn, Vector3 v) =>
            Raymath.Vector3Transform(v, Raymath.MatrixRotateXYZ(turn * Raylib.DEG2RAD));
    }
}
