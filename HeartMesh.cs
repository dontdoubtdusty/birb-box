using System.Numerics;
using Raylib_cs;

// A puffy 3D heart, built once at load, drawn with the hologram shader so it is lit, rim-glowed and fogged like
// everything else in the cube (the heart mark over a bird eating its favorite seed, see ChatMessages.DrawHearts).
// The classic heart curve is the outline; rings of it, shrinking toward the front and the back, round it
// into a pillow, so from the side it bulges like a balloon. About 1 wide, 0.9 tall and 0.45 deep, facing +Z, lobes up.
public static class HeartMesh
{
    private const int Around = 64;          // points around the outline
    private const int Through = 16;         // slices from back to front
    private const float HalfDepth = 0.22f;
    private const float Fullness = 0.6f;    // under 1 keeps the outline wide until near the front and back (puffier)

    public static Model Build(Shader shader)
    {
        Vector2[] outline = Outline(Around);

        // Points: the back pole, the rings from back to front, the front pole
        List<Vector3> points = new() { new Vector3(0f, 0f, -HalfDepth) };
        for (int k = 1; k < Through; k++)
        {
            float angle = -MathF.PI / 2f + k * MathF.PI / Through;
            float scale = MathF.Pow(MathF.Cos(angle), Fullness);
            float z = MathF.Sin(angle) * HalfDepth;
            foreach (Vector2 p in outline) points.Add(new Vector3(p.X * scale, p.Y * scale, z));
        }
        int front = points.Count;
        points.Add(new Vector3(0f, 0f, HalfDepth));

        int Ring(int k, int i) => 1 + (k - 1) * Around + (i % Around);
        List<(int, int, int)> triangles = new();
        for (int i = 0; i < Around; i++)
        {
            triangles.Add((0, Ring(1, i + 1), Ring(1, i)));
            triangles.Add((front, Ring(Through - 1, i), Ring(Through - 1, i + 1)));
            for (int k = 1; k < Through - 1; k++)
            {
                triangles.Add((Ring(k, i), Ring(k, i + 1), Ring(k + 1, i + 1)));
                triangles.Add((Ring(k, i), Ring(k + 1, i + 1), Ring(k + 1, i)));
            }
        }

        // Wind every triangle to face outward: if the enclosed volume comes out negative, they all face in
        float volume = 0f;
        foreach ((int a, int b, int c) in triangles) volume += Vector3.Dot(points[a], Vector3.Cross(points[b], points[c]));
        if (volume < 0f) triangles = triangles.Select(t => (t.Item1, t.Item3, t.Item2)).ToList();

        // Smooth shading: each point's normal is the average of the faces around it (weighted by their size)
        Vector3[] normals = new Vector3[points.Count];
        foreach ((int a, int b, int c) in triangles)
        {
            Vector3 face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            normals[a] += face;
            normals[b] += face;
            normals[c] += face;
        }
        for (int i = 0; i < normals.Length; i++) normals[i] = normals[i].LengthSquared() > 0f ? Vector3.Normalize(normals[i]) : Vector3.UnitZ;

        Mesh mesh = new Mesh { VertexCount = triangles.Count * 3, TriangleCount = triangles.Count };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> meshNormals = mesh.NormalsAs<Vector3>();
        mesh.TexCoordsAs<Vector2>().Clear();
        int v = 0;
        foreach ((int a, int b, int c) in triangles)
        {
            foreach (int index in new[] { a, b, c })
            {
                vertices[v] = points[index];
                meshNormals[v] = normals[index];
                v++;
            }
        }
        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref model, 0, ref shader);
        return model;
    }

    // The classic heart curve (x = 16 sin^3 t, y = 13 cos t - 5 cos 2t - 2 cos 3t - cos 4t), lobes up,
    // scaled to 1 wide and moved so (0, 0) sits in its middle (the whole outline can be seen from there).
    private static Vector2[] Outline(int steps)
    {
        const float Scale = 1f / 32f, MidY = -2.75f;    // the curve runs -16..16 across and about -17..12 up
        Vector2[] points = new Vector2[steps];
        for (int i = 0; i < steps; i++)
        {
            float t = i * MathF.Tau / steps;
            float x = 16f * MathF.Pow(MathF.Sin(t), 3f);
            float y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
            points[i] = new Vector2(x * Scale, (y - MidY) * Scale);
        }
        return points;
    }
}
