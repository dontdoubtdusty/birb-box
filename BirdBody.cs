using System.Numerics;
using Raylib_cs;

// The room a bird's body takes up on the ground: a line from its rump to its breast with a thickness, seen from above
// (a pill shape). Measured from the bird's own parts, so it fits any species and any Designer bird.
// The tail and the beak stick out of it: feathers may brush, bodies may not.
public readonly record struct BirdBody(float Back, float Front, float Radius)
{
    // From the parts, in birb units. A design with no Body part uses the middle of the box around it.
    public static BirdBody Of(BirbShape shape, BoundingBox bounds)
    {
        float left = float.MaxValue, right = float.MinValue, back = float.MaxValue, front = float.MinValue;
        foreach (BirbPart part in shape.Parts)
        {
            if (part.Role is not (PartRole.Body or PartRole.Head)) continue;
            BoundingBox box = PartLibrary.GetBounds(part.Mesh);
            Matrix4x4 m = part.LocalMatrix();
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 p = Raymath.Vector3Transform(new Vector3(
                    (corner & 1) == 0 ? box.Min.X : box.Max.X,
                    (corner & 2) == 0 ? box.Min.Y : box.Max.Y,
                    (corner & 4) == 0 ? box.Min.Z : box.Max.Z), m);
                left = MathF.Min(left, p.X);
                right = MathF.Max(right, p.X);
                back = MathF.Min(back, p.Z);
                front = MathF.Max(front, p.Z);
            }
        }
        if (left > right)
        {
            Vector3 middle = (bounds.Min + bounds.Max) / 2f, half = (bounds.Max - bounds.Min) / 4f;
            (left, right, back, front) = (middle.X - half.X, middle.X + half.X, middle.Z - half.Z, middle.Z + half.Z);
        }
        float radius = MathF.Min((right - left) / 2f, (front - back) / 2f);
        return new BirdBody(back + radius, front - radius, radius);
    }

    // The same body at a bird's size.
    public BirdBody Scaled(float size) => new(Back * size, Front * size, Radius * size);

    // How far two bodies are into each other (0 or less: clear of each other), and the way the first has to move to get out.
    public static float Overlap(BirdBody a, Vector2 atA, float headingA, BirdBody b, Vector2 atB, float headingB, out Vector2 wayOut)
    {
        wayOut = Vector2.Zero;
        float reach = a.Reach + b.Reach;
        if (Vector2.DistanceSquared(atA, atB) >= reach * reach) return 0f;

        Vector2 dirA = new(MathF.Sin(headingA), MathF.Cos(headingA)), dirB = new(MathF.Sin(headingB), MathF.Cos(headingB));
        Vector2 a0 = atA + dirA * a.Back, a1 = atA + dirA * a.Front, b0 = atB + dirB * b.Back, b1 = atB + dirB * b.Front;

        // The shortest way between two lines that don't cross always starts at one of the four ends
        Vector2 gap = a0 - Nearest(a0, b0, b1);
        Shorter(ref gap, a1 - Nearest(a1, b0, b1));
        Shorter(ref gap, Nearest(b0, a0, a1) - b0);
        Shorter(ref gap, Nearest(b1, a0, a1) - b1);

        float distance = Crossed(a0, a1, b0, b1) ? 0f : gap.Length();
        Vector2 between = distance > 0.001f ? gap : atA - atB;    // right inside each other: apart from middle to middle
        wayOut = between.LengthSquared() > 0.000001f ? Vector2.Normalize(between) : new Vector2(dirA.Y, -dirA.X);
        return a.Radius + b.Radius - distance;
    }

    // The farthest any of it gets from the bird's middle.
    public float Reach => MathF.Max(MathF.Abs(Back), MathF.Abs(Front)) + Radius;

    private static void Shorter(ref Vector2 best, Vector2 other)
    {
        if (other.LengthSquared() < best.LengthSquared()) best = other;
    }

    // The point of a line nearest to p.
    private static Vector2 Nearest(Vector2 p, Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        float length = line.LengthSquared();
        return length < 0.000001f ? from : from + line * Math.Clamp(Vector2.Dot(p - from, line) / length, 0f, 1f);
    }

    private static bool Crossed(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1)
    {
        static float Side(Vector2 from, Vector2 to, Vector2 p) => (to.X - from.X) * (p.Y - from.Y) - (to.Y - from.Y) * (p.X - from.X);
        return Side(a0, a1, b0) * Side(a0, a1, b1) < 0f && Side(b0, b1, a0) * Side(b0, b1, a1) < 0f;
    }
}
