using System.Numerics;
using Raylib_cs;

// Builds a flat inlay piece from a 2D outline and bends it onto a round, upright surface, like mother-of-pearl
// set flush into a turned wooden body. The outline is cut into triangles (ear clipping), the triangles are split
// until they are small enough to follow the curve, then every point is wrapped around the up axis.
// Built once at load; drawn like any other model with the room shader.
public static class InlayMesh
{
    private const float MaxEdge = 0.08f;    // triangles are split until no edge is longer than this (room units)
    private const int SmoothPasses = 2;     // rounds of corner cutting that turn the outline's straight runs into curves
    private const float SharpCorner = 0.35f; // corners turning more sharply than this (cosine of the angle) stay pointed

    // outline: the piece's edge as (across, up) points, in order, either way round, without crossing itself.
    // scale: room units per outline unit. angle: where the outline's (0, 0) sits around the up axis, in radians
    // (PI/2 is the front, +Z). height: its room height. radius: the surface's radius plus how far the piece stands proud.
    // smooth: round the corners between the points; off for an outline that is already fine enough.
    public static Model Build(Vector2[] outline, float scale, float angle, float height, float radius, Shader shader, bool smooth = true)
    {
        Vector2[] points = outline.Select(p => p * scale).ToArray();
        for (int pass = 0; smooth && pass < SmoothPasses; pass++) points = Smooth(points);
        points = Polygon.CounterClockwise(points);    // so the faces point outward

        // Every triangle is split the same number of times, so a shared edge gets the same points on both sides
        // (no pinholes along it). Enough times that the longest edge ends up shorter than MaxEdge.
        List<(int, int, int)> triangles = Polygon.Triangulate(points);
        float longest = triangles.Max(t => MathF.Max(Vector2.Distance(points[t.Item1], points[t.Item2]),
                                         MathF.Max(Vector2.Distance(points[t.Item2], points[t.Item3]), Vector2.Distance(points[t.Item3], points[t.Item1]))));
        int depth = Math.Max(0, (int)MathF.Ceiling(MathF.Log2(longest / MaxEdge)));
        List<Vector2> flat = new();
        foreach ((int a, int b, int c) in triangles)
        {
            Split(points[a], points[b], points[c], depth, flat);
        }

        Mesh mesh = new Mesh { VertexCount = flat.Count, TriangleCount = flat.Count / 3 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> normals = mesh.NormalsAs<Vector3>();
        mesh.TexCoordsAs<Vector2>().Clear();
        for (int i = 0; i < flat.Count; i++)
        {
            // Across the outline is around the surface: rightward (as seen from outside) is a smaller angle
            float around = angle - flat[i].X / radius;
            Vector3 outward = new Vector3(MathF.Cos(around), 0f, MathF.Sin(around));
            vertices[i] = outward * radius + new Vector3(0f, height + flat[i].Y, 0f);
            normals[i] = outward;
        }

        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref model, 0, ref shader);
        return model;
    }

    // A circle as an outline, for round pieces like an eye.
    public static Vector2[] Circle(Vector2 center, float radius, int points = 12)
    {
        return Enumerable.Range(0, points)
            .Select(i => center + new Vector2(MathF.Cos(i * MathF.Tau / points), MathF.Sin(i * MathF.Tau / points)) * radius)
            .ToArray();
    }

    // One round of corner cutting (Chaikin's method): each edge is replaced by its middle half, which rounds every
    // corner off. Sharp corners (a beak, a tail tip) are kept as points.
    private static Vector2[] Smooth(Vector2[] points)
    {
        int n = points.Length;
        List<Vector2> result = new();
        for (int i = 0; i < n; i++)
        {
            Vector2 previous = points[(i + n - 1) % n], corner = points[i], next = points[(i + 1) % n];
            float turn = Vector2.Dot(Vector2.Normalize(previous - corner), Vector2.Normalize(next - corner));
            if (turn > SharpCorner) result.Add(corner);    // the two edges fold back on each other: a point
            result.Add(corner * 0.75f + next * 0.25f);
            result.Add(corner * 0.25f + next * 0.75f);
        }
        return result.ToArray();
    }

    // Splits a triangle into four by its edge midpoints, depth times over, so the bent piece hugs the curve.
    private static void Split(Vector2 a, Vector2 b, Vector2 c, int depth, List<Vector2> into)
    {
        if (depth == 0)
        {
            into.Add(a);
            into.Add(b);
            into.Add(c);
            return;
        }
        Vector2 ab = (a + b) / 2f, bc = (b + c) / 2f, ca = (c + a) / 2f;
        Split(a, ab, ca, depth - 1, into);
        Split(ab, b, bc, depth - 1, into);
        Split(ca, bc, c, depth - 1, into);
        Split(ab, bc, ca, depth - 1, into);
    }
}
