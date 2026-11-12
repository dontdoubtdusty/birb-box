using System.Numerics;
using Raylib_cs;

// Builds a solid by pushing a flat side profile straight across, like a strip of moulding cut to length:
// the profile's outline becomes the long faces, and the outline itself caps both ends.
// Gentle bends in the outline are shaded smooth (a curved paddle); sharp corners stay crisp (ribs, edges).
// Built once at load. Used for the control deck's ribbed body and the rocker's paddle.
public static class ExtrudeMesh
{
    private const float SmoothBelow = 35f;    // corners bending less than this many degrees are shaded smooth

    // profile: the outline as (u, v) points, in order, either way round, without crossing itself.
    // origin: where the profile's (0, 0) sits. uAxis, vAxis: the room directions u and v run along (at right angles).
    // The solid reaches halfLength to each side of the profile, along the third direction.
    public static Model Build(Vector2[] profile, Vector3 origin, Vector3 uAxis, Vector3 vAxis, float halfLength, Shader shader)
    {
        Vector2[] p = Polygon.CounterClockwise(profile);
        int n = p.Length;
        Vector3 across = Vector3.Normalize(Vector3.Cross(uAxis, vAxis));
        Vector3 At(Vector2 q, float t) => origin + uAxis * q.X + vAxis * q.Y + across * t;
        Vector3 ToRoom(Vector2 d) => Vector3.Normalize(uAxis * d.X + vAxis * d.Y);

        List<Vector3> verts = new(), norms = new();

        // One triangle, wound so it faces along its intended normal
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f)
            {
                (b, c) = (c, b);
                (nb, nc) = (nc, nb);
            }
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(na); norms.Add(nb); norms.Add(nc);
        }

        // Each edge's outward direction in the profile (for a counter-clockwise outline, the edge turned a quarter right)
        Vector2[] edgeOut = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 edge = p[(i + 1) % n] - p[i];
            edgeOut[i] = Vector2.Normalize(new Vector2(edge.Y, -edge.X));
        }

        // The long faces: one strip per edge, its ends blended with the neighbor's direction where the bend is gentle
        float smoothDot = MathF.Cos(SmoothBelow * MathF.PI / 180f);
        for (int i = 0; i < n; i++)
        {
            Vector2 mine = edgeOut[i], before = edgeOut[(i + n - 1) % n], after = edgeOut[(i + 1) % n];
            Vector3 startNormal = ToRoom(Vector2.Dot(mine, before) > smoothDot ? mine + before : mine);
            Vector3 endNormal = ToRoom(Vector2.Dot(mine, after) > smoothDot ? mine + after : mine);
            Vector3 flat = ToRoom(mine);
            Vector2 q0 = p[i], q1 = p[(i + 1) % n];
            Triangle(At(q0, -halfLength), At(q1, -halfLength), At(q1, halfLength), startNormal, endNormal, endNormal, flat);
            Triangle(At(q0, -halfLength), At(q1, halfLength), At(q0, halfLength), startNormal, endNormal, startNormal, flat);
        }

        // The two end caps
        foreach ((int a, int b, int c) in Polygon.Triangulate(p))
        {
            Triangle(At(p[a], halfLength), At(p[b], halfLength), At(p[c], halfLength), across, across, across, across);
            Triangle(At(p[a], -halfLength), At(p[b], -halfLength), At(p[c], -halfLength), -across, -across, -across, -across);
        }

        Mesh mesh = new Mesh { VertexCount = verts.Count, TriangleCount = verts.Count / 3 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> normals = mesh.NormalsAs<Vector3>();
        mesh.TexCoordsAs<Vector2>().Clear();
        for (int i = 0; i < verts.Count; i++)
        {
            vertices[i] = verts[i];
            normals[i] = norms[i];
        }
        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref model, 0, ref shader);
        return model;
    }
}
