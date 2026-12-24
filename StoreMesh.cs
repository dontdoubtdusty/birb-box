using System.Numerics;
using Raylib_cs;

// Builds one mesh out of many small shapes, so the store's still things cost one draw instead of hundreds.
// Every shape's color goes into the corners, for the grain shader (grain.vs) to read; the color a StoreBatch is drawn with
// is multiplied onto it. Sizes are store units (SeedStore.Scale). Used by MarketStall and StoreSeed.
public class StoreMesh
{
    private readonly List<Vector3> corners = new(), normals = new();
    private readonly List<Color> colors = new();
    private readonly List<ushort> triangles = new();

    // A box, turned by an angle around the up axis, or any way round
    public void Box(Vector3 center, Vector3 size, Color color, float turn = 0f) =>
        Box(center, size, color, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn));

    public void Box(Vector3 center, Vector3 size, Color color, Quaternion turn)
    {
        Vector3 x = Vector3.Transform(Vector3.UnitX, turn), y = Vector3.Transform(Vector3.UnitY, turn), z = Vector3.Transform(Vector3.UnitZ, turn);
        Face(x, y * size.Y, z * size.Z, size.X); Face(-x, y * size.Y, z * size.Z, size.X);
        Face(y, x * size.X, z * size.Z, size.Y); Face(-y, x * size.X, z * size.Z, size.Y);
        Face(z, x * size.X, y * size.Y, size.Z); Face(-z, x * size.X, y * size.Y, size.Z);

        void Face(Vector3 facing, Vector3 across, Vector3 up, float deep)
        {
            Vector3 middle = center + facing * (deep / 2f);
            int a = Corner(middle - across / 2f - up / 2f, facing, color), b = Corner(middle + across / 2f - up / 2f, facing, color);
            int c = Corner(middle + across / 2f + up / 2f, facing, color), d = Corner(middle - across / 2f + up / 2f, facing, color);
            Triangle(a, b, c); Triangle(a, c, d);
        }
    }

    // A round bar between two points, with flat ends
    public void Beam(Vector3 from, Vector3 to, float radius, Color color, int sides = 6)
    {
        Vector3 along = Vector3.Normalize(to - from);
        Vector3 x = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)), y = Vector3.Cross(along, x);
        int first = corners.Count;
        for (int i = 0; i < sides; i++)
        {
            Vector3 facing = x * MathF.Cos(i * MathF.Tau / sides) + y * MathF.Sin(i * MathF.Tau / sides);
            Corner(from + facing * radius, facing, color); Corner(to + facing * radius, facing, color);
            Corner(from + facing * radius, -along, color); Corner(to + facing * radius, along, color);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = first + i * 4, b = first + (i + 1) % sides * 4;
            Triangle(a, a + 1, b); Triangle(b, a + 1, b + 1);
            if (i == 0 || i == sides - 1) continue;
            Triangle(first + 2, a + 2, b + 2); Triangle(first + 3, a + 3, b + 3);
        }
    }

    public void Cylinder(Vector3 bottom, float radius, float height, Color color) => Beam(bottom, bottom + new Vector3(0f, height, 0f), radius, color, 20);

    // A sphere squashed to these radii, turned around the up axis
    public void Ball(Vector3 center, Vector3 radii, Color color, float turn = 0f, int around = 12, int rings = 8)
    {
        Quaternion q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        int first = corners.Count;
        for (int r = 0; r <= rings; r++)
        {
            float down = r * MathF.PI / rings;
            for (int i = 0; i < around; i++)
            {
                Vector3 p = new Vector3(MathF.Sin(down) * MathF.Cos(i * MathF.Tau / around), MathF.Cos(down), MathF.Sin(down) * MathF.Sin(i * MathF.Tau / around));
                Corner(center + Vector3.Transform(p * radii, q), Vector3.Normalize(Vector3.Transform(p / radii, q)), color);
            }
        }
        Rings(first, rings, around);
    }

    // A side profile of (radius, height) spun around the up axis. List it the way LatheMesh does: up the outside, in across
    // the top, down the inside. deep squashes it front to back; warp moves each corner afterward (a sack's soft square).
    public void Lathe(Vector3 at, Vector2[] profile, int around, Color color, float deep = 1f, Func<Vector3, Vector3>? warp = null)
    {
        int first = corners.Count;
        for (int p = 0; p < profile.Length; p++)
        {
            Vector2 along = profile[Math.Min(p + 1, profile.Length - 1)] - profile[Math.Max(p - 1, 0)];
            Vector2 facing = Vector2.Normalize(new Vector2(along.Y, -along.X));
            for (int i = 0; i < around; i++)
            {
                float c = MathF.Cos(i * MathF.Tau / around), s = MathF.Sin(i * MathF.Tau / around);
                Vector3 spot = new Vector3(c * profile[p].X, profile[p].Y, s * profile[p].X * deep);
                Corner(at + (warp == null ? spot : warp(spot)), Vector3.Normalize(new Vector3(c * facing.X, facing.Y, s * facing.X / deep)), color);
            }
        }
        Rings(first, profile.Length - 1, around);
    }

    // The same, cut into flat upright pieces in turning colors: a barrel's staves
    public void Staves(Vector3 at, Vector2[] profile, int around, Color[] shades)
    {
        for (int i = 0; i < around; i++)
        {
            Vector3 a = Side(i), b = Side(i + 1), facing = Vector3.Normalize(a + b);
            for (int p = 0; p + 1 < profile.Length; p++)
            {
                Vector2 low = profile[p], high = profile[p + 1], slope = Vector2.Normalize(new Vector2(high.Y - low.Y, low.X - high.X));
                Vector3 normal = facing * slope.X + Vector3.UnitY * slope.Y;
                Color color = shades[i % shades.Length];
                int c0 = Corner(at + a * low.X + Up(low), normal, color), c1 = Corner(at + b * low.X + Up(low), normal, color);
                int c2 = Corner(at + b * high.X + Up(high), normal, color), c3 = Corner(at + a * high.X + Up(high), normal, color);
                Triangle(c0, c1, c2); Triangle(c0, c2, c3);
            }
        }
        Vector3 Side(int i) => new Vector3(MathF.Cos(i * MathF.Tau / around), 0f, MathF.Sin(i * MathF.Tau / around));
        static Vector3 Up(Vector2 p) => new Vector3(0f, p.Y, 0f);
    }

    // One seed's model, stretched to size, turned and moved into place, keeping its own markings. Triangles with every
    // corner hidden are left out, and so is a seed whose model is missing.
    public void Grain(Mesh? model, Vector3 size, Quaternion turn, Vector3 spot, float shade, Func<Vector3, bool> hidden)
    {
        if (model is not Mesh grain) return;
        Span<Vector3> from = grain.VerticesAs<Vector3>(), facing = grain.NormalsAs<Vector3>();
        Span<Color> paint = grain.ColorsAs<Color>();
        int first = corners.Count;
        for (int i = 0; i < grain.VertexCount; i++)
        {
            Color c = paint[i];
            Corner(spot + Vector3.Transform(from[i] * size, turn), Vector3.Normalize(Vector3.Transform(facing[i] / size, turn)),
                   new Color((byte)(c.R * shade), (byte)(c.G * shade), (byte)(c.B * shade), c.A));
        }
        Span<ushort> order = grain.IndicesAs<ushort>();
        for (int t = 0; t < grain.TriangleCount * 3; t += 3)
        {
            int a = first + order[t], b = first + order[t + 1], c = first + order[t + 2];
            if (!(hidden(corners[a]) && hidden(corners[b]) && hidden(corners[c]))) Triangle(a, b, c);
        }
    }

    // Hands the mesh to the graphics card, ready to be drawn.
    public StoreBatch Finish()
    {
        if (corners.Count > ushort.MaxValue) throw new InvalidOperationException($"A store mesh has {corners.Count} corners; one mesh holds {ushort.MaxValue}. Split it.");
        Mesh mesh = new Mesh { VertexCount = corners.Count, TriangleCount = triangles.Count / 3 };
        mesh.AllocVertices(); mesh.AllocNormals(); mesh.AllocTexCoords(); mesh.AllocColors(); mesh.AllocIndices();
        corners.ToArray().CopyTo(mesh.VerticesAs<Vector3>());
        normals.ToArray().CopyTo(mesh.NormalsAs<Vector3>());
        mesh.TexCoordsAs<Vector2>().Clear();    // unused, but filled so every corner has the full set
        colors.ToArray().CopyTo(mesh.ColorsAs<Color>());
        triangles.ToArray().CopyTo(mesh.IndicesAs<ushort>());
        Raylib.UploadMesh(ref mesh, false);
        return new StoreBatch(mesh);
    }

    // Joins rings of corners into a skin
    private void Rings(int first, int rings, int around)
    {
        for (int r = 0; r < rings; r++)
        {
            for (int i = 0; i < around; i++)
            {
                int a = first + r * around + i, b = first + r * around + (i + 1) % around;
                Triangle(a, b, a + around); Triangle(b, b + around, a + around);
            }
        }
    }

    private int Corner(Vector3 spot, Vector3 facing, Color color)
    {
        corners.Add(spot); normals.Add(facing); colors.Add(color);
        return corners.Count - 1;
    }

    // Adds a triangle the way round its corners face, so shapes needn't care about their order
    private void Triangle(int a, int b, int c)
    {
        bool outward = Vector3.Dot(Vector3.Cross(corners[b] - corners[a], corners[c] - corners[a]), normals[a] + normals[b] + normals[c]) >= 0f;
        triangles.Add((ushort)a); triangles.Add((ushort)(outward ? b : c)); triangles.Add((ushort)(outward ? c : b));
    }
}

// One mesh and everywhere it stands this frame, drawn in one go (instancing: the graphics card repeats a mesh with a list of places).
public class StoreBatch
{
    private readonly Mesh mesh;
    private Matrix4x4[] places = new Matrix4x4[8];
    private int count;

    public StoreBatch(Mesh mesh) => this.mesh = mesh;

    // Puts one here for this frame. turn is in radians, on top of the store's own; the color is multiplied onto the mesh's.
    public void Add(SeedStore store, Vector3 position, Color color, float turn = 0f) =>
        Add(store, position, new Vector3(color.R, color.G, color.B) / 255f, turn);

    public void Add(SeedStore store, Vector3 position, Vector3 color, float turn = 0f)
    {
        if (count == places.Length) Array.Resize(ref places, places.Length * 2);
        places[count++] = WorldDrawer.GrainTransform(
            Matrix4x4.CreateScale(SeedStore.Scale) * Matrix4x4.CreateRotationY(store.Yaw + turn) * Matrix4x4.CreateTranslation(store.ToScene(position)), color);
    }

    // Draws everything added since the last time.
    public void Draw(Material material)
    {
        if (count == 0) return;
        Raylib.DrawMeshInstanced(mesh, material, places, count);
        DrawStats.CountModel();
        count = 0;
    }

    public void Unload() => Raylib.UnloadMesh(mesh);
}
