using System.Numerics;

// Flat outlines (lists of 2D points going round a shape) and cutting them into triangles.
// Shared by InlayMesh (the bird inlay) and ExtrudeMesh (the control deck's body, the rocker's paddle).
public static class Polygon
{
    // Twice the outline's area: positive when its points go counter-clockwise.
    public static float SignedArea(Vector2[] points)
    {
        float sum = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Length];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return sum;
    }

    // The same outline, going counter-clockwise (reversed if it went the other way).
    public static Vector2[] CounterClockwise(Vector2[] points)
    {
        Vector2[] copy = (Vector2[])points.Clone();
        if (SignedArea(copy) < 0f) Array.Reverse(copy);
        return copy;
    }

    // Cuts a counter-clockwise outline into triangles by ear clipping: repeatedly find a corner that bulges outward
    // with no other point inside its triangle, cut that triangle off, and carry on with the smaller outline.
    // Returns each triangle as three indexes into points, counter-clockwise.
    public static List<(int, int, int)> Triangulate(Vector2[] points)
    {
        List<int> left = Enumerable.Range(0, points.Length).ToList();
        List<(int, int, int)> triangles = new();

        while (left.Count > 3)
        {
            bool cut = false;
            for (int i = 0; i < left.Count && !cut; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                if (Cross(points[b] - points[a], points[c] - points[b]) <= 0f) continue;    // bends inward: not an ear
                bool blocked = left.Any(j => j != a && j != b && j != c && Inside(points[j], points[a], points[b], points[c]));
                if (blocked) continue;

                triangles.Add((a, b, c));
                left.RemoveAt(i);
                cut = true;
            }
            if (!cut) break;    // the outline crosses itself; keep what was cut
        }
        if (left.Count == 3) triangles.Add((left[0], left[1], left[2]));
        return triangles;
    }

    private static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;

    // Is p strictly inside the counter-clockwise triangle abc? A point lying on an edge (a straight run of the outline,
    // like the top of a rib) does not count, so it never blocks a cut.
    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        const float Edge = 1e-7f;
        return Cross(b - a, p - a) > Edge && Cross(c - b, p - b) > Edge && Cross(a - c, p - c) > Edge;
    }
}
