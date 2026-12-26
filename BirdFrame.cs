using System.Numerics;
using Raylib_cs;

// The build of a storybook bird, in birb units (multiply by the bird's Size for world units): the box around it, the room
// its body takes up on the ground, how it gets around and how its movements look. Everything the simulation knows about a
// bird's shape comes from here; the models in resources/birds are only drawn.
// The numbers were measured from the birds built out of parts that these models replaced (shelved/bird-builder), so a new
// model of an old bird stands, lands and eats exactly as before. A new bird gets a frame of its own (claude/making-a-bird.md).
public class BirdFrame
{
    public readonly BoundingBox Box;        // Min.Y is how far the feet reach below the bird's middle
    public readonly BirdBody Body;
    public readonly Gait Gait;              // how it moves in the simulation (BirdMover)
    public readonly MotionStyle Style;      // how its movements look (BirbAnimator)

    public BirdFrame(Vector3 min, Vector3 max, BirdBody body, Gait gait, MotionStyle style)
    {
        Box = new BoundingBox(min, max);
        Body = body;
        Gait = gait;
        Style = style;
    }

    // The Emberwings and the Frostcrest
    public static readonly BirdFrame Cardinal = new(
        new(-0.77844286f, -1.16f, -1.7947032f), new(0.77844286f, 1.6545606f, 1.52f),
        new BirdBody(-0.25f, 0.45000005f, 0.75f), Gait.Hop, MotionStyle.Perky);

    public static readonly BirdFrame Dove = new(
        new(-0.85f, -1.08f, -2.1474133f), new(0.85f, 1.08f, 1.43f),
        new BirdBody(-0.25f, 0.39999998f, 0.85f), Gait.Walk, MotionStyle.Steady);

    public static readonly BirdFrame Finch = new(
        new(-0.80694896f, -1.1298f, -1.6983492f), new(0.80694896f, 1.16368f, 1.46f),
        new BirdBody(-0.19999999f, 0.48000002f, 0.75f), Gait.Hop, MotionStyle.Flighty);

    // The Bramble Jay
    public static readonly BirdFrame Jay = new(
        new(-0.6664046f, -1.074f, -2.9460373f), new(0.6664046f, 1.6754713f, 1.8f),
        new BirdBody(-0.76f, 0.76f, 0.64f), Gait.Hop, MotionStyle.Perky);

    // The Verdewing
    public static readonly BirdFrame GreenJay = new(
        new(-0.8884429f, -1.16f, -1.7947032f), new(0.8884429f, 1.22f, 1.52f),
        new BirdBody(-0.25f, 0.45000005f, 0.75f), Gait.Hop, MotionStyle.Perky);
}
