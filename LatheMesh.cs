using System.Numerics;
using Raylib_cs;

// Builds a round mesh by spinning a side profile around the up axis, like turning a part on a lathe.
// Each profile point is (radius, height), and each pair of neighboring points becomes one band all the way around.
// List the points so the surface you want to see is on your right as you walk along the profile:
// up an outside wall, then inward across a top, then down an inner wall.
// Built once at load, so drawing it costs one draw call instead of many small shapes every frame.
public static class LatheMesh
{
    // bake: an optional move applied to every vertex and normal before upload (for example, laying the spin axis down).
    // smooth: shade gentle bends along the profile round (sharp ones stay sharp); without it every band is flat.
    public static Model Build(Vector2[] profile, int segments, Shader shader, Matrix4x4? bake = null, bool smooth = false)
    {
        int bands = profile.Length - 1;
        Mesh mesh = new Mesh
        {
            VertexCount = bands * segments * 6,
            TriangleCount = bands * segments * 2
        };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();    // unused by the shader, but filled so every vertex has the full set
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> normals = mesh.NormalsAs<Vector3>();
        Span<Vector2> texCoords = mesh.TexCoordsAs<Vector2>();
        texCoords.Clear();

        // The six corners of one piece (two triangles), as (which angle, which profile point),
        // in the order that makes them face outward.
        ReadOnlySpan<int> cornerAngle = stackalloc int[] { 1, 1, 0, 1, 0, 0 };
        ReadOnlySpan<int> cornerPoint = stackalloc int[] { 1, 0, 0, 1, 0, 1 };

        int v = 0;
        for (int b = 0; b < bands; b++)
        {
            Vector2 p0 = profile[b], p1 = profile[b + 1];
            Vector2 n = BandNormal(profile, b);
            Vector2 n0 = smooth ? Blend(n, profile, b - 1) : n, n1 = smooth ? Blend(n, profile, b + 1) : n;    // at the band's two ends

            for (int s = 0; s < segments; s++)
            {
                for (int k = 0; k < 6; k++)
                {
                    float angle = (s + cornerAngle[k]) * MathF.Tau / segments;
                    Vector2 p = cornerPoint[k] == 0 ? p0 : p1;
                    Vector2 bend = cornerPoint[k] == 0 ? n0 : n1;
                    float c = MathF.Cos(angle), sn = MathF.Sin(angle);
                    vertices[v] = new Vector3(c * p.X, p.Y, sn * p.X);
                    normals[v] = new Vector3(c * bend.X, bend.Y, sn * bend.X);    // always smooth around
                    if (bake is Matrix4x4 m)
                    {
                        vertices[v] = Vector3.Transform(vertices[v], m);
                        normals[v] = Vector3.TransformNormal(normals[v], m);
                    }
                    v++;
                }
            }
        }

        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref model, 0, ref shader);
        return model;
    }

    // A band's slope turned a quarter to the right: its normal as (outward, up).
    private static Vector2 BandNormal(Vector2[] profile, int band)
    {
        Vector2 along = profile[band + 1] - profile[band];
        return Vector2.Normalize(new Vector2(along.Y, -along.X));
    }

    // A band's normal where it meets a neighbor: halfway between the two if the bend is gentle, else its own.
    private static Vector2 Blend(Vector2 normal, Vector2[] profile, int neighbor)
    {
        const float SharpestSmooth = 0.75f;    // cosine of the sharpest bend still shaded round (about 40 degrees)
        if (neighbor < 0 || neighbor >= profile.Length - 1) return normal;
        Vector2 other = BandNormal(profile, neighbor);
        return Vector2.Dot(normal, other) < SharpestSmooth ? normal : Vector2.Normalize(normal + other);
    }
}
