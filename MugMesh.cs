using System.Numerics;
using Raylib_cs;

// Builds the coffee mug on the table (TableProps draws it): a diner mug with a pinched waist and a fat rounded lip,
// a strap handle that widens where it joins, coffee a little below the lip, and the print bent round its front.
// Everything stands on the origin, the print facing +Z and the handle toward +X. Shapes from the photos in
// ../birb-references/mugs; mockups in ../birb-references/mockups/2026-12-25-mug.
// LatheMesh isn't used because it shades its bands flat, and glaze needs a smooth shine.
public static class MugMesh
{
    public const float CoffeeAt = 1.0f;             // height of the coffee
    private const float Wall = 0.11f;               // thickness of the wall, and of the lip
    private const float PrintMiddle = 0.64f, PrintHeight = 0.68f;
    private const float PrintLift = 0.005f;         // how far the print sits outside the glaze
    private const int Around = 72;

    // The outside, as (radius, height) from the foot up to the lip
    private static readonly Vector2[] Side = Curve(new Vector2[]
    {
        new(0.44f, 0f), new(0.50f, 0.02f), new(0.555f, 0.09f), new(0.57f, 0.2f), new(0.545f, 0.42f),
        new(0.52f, 0.68f), new(0.53f, 0.94f), new(0.575f, 1.14f), new(0.592f, 1.2f), new(0.585f, 1.245f),
    }, 8);

    // The middle line of the handle, as (distance out from the mug's middle, height), top to bottom
    private static readonly Vector2[] HandleLine = Curve(new Vector2[]
    {
        new(0.505f, 1.0f), new(0.63f, 1.02f), new(0.82f, 0.99f), new(0.94f, 0.85f),
        new(0.94f, 0.66f), new(0.83f, 0.47f), new(0.68f, 0.36f), new(0.5f, 0.3f),
    }, 10);
    private const float StrapWidth = 0.125f, StrapThickness = 0.075f;    // half sizes, in the middle of the handle
    private const float StrapFlare = 1.45f;                              // how much bigger it is where it joins

    // The glazed outside, over the lip and just down its inner edge.
    public static Model Outside(Shader shader)
    {
        Vector2 lip = Side[^1] - new Vector2(Wall / 2f, 0f);
        List<Vector2> outline = new(Side);
        for (int i = 1; i <= 12; i++)
        {
            float a = i * MathF.PI / 12f;
            outline.Add(lip + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (Wall / 2f));
        }
        return Turned(outline.ToArray(), shader);
    }

    // The inner wall, from the lip down to just under the coffee.
    public static Model Inside(Shader shader)
    {
        return Turned(Side.Reverse().Where(p => p.Y > CoffeeAt - 0.08f).Select(p => p - new Vector2(Wall, 0f)).ToArray(), shader);
    }

    // The coffee's flat, dark, shiny surface.
    public static Model Coffee(Shader shader)
    {
        return Turned(new Vector2[] { new(CoffeeRadius + 0.002f, CoffeeAt), new(0.001f, CoffeeAt) }, shader);
    }

    // What makes it look like coffee, unlit and see-through over that surface: amber where it thins out against the wall
    // (and creeps up it a little), a faint arc of the mug's own wall mirrored in it, and a soft patch of light.
    public static Model CoffeeSheen()
    {
        const int Rings = 30;
        const float Lift = 0.002f, Creep = 0.012f;
        Vector4 amber = new(0.50f, 0.25f, 0.09f, 0.85f), wall = new(0.80f, 0.70f, 0.56f, 0.30f), glow = new(0.62f, 0.60f, 0.62f, 0.15f);
        List<Vector3> points = new();
        List<Color> colors = new();

        // One layer of paint over another; w is how solid it is
        static Vector4 Over(Vector4 below, Vector4 paint, float amount)
        {
            float top = paint.W * amount, solid = top + below.W * (1f - top);
            if (solid < 0.001f) return Vector4.Zero;
            Vector4 mixed = (paint * top + below * (below.W * (1f - top))) / solid;
            mixed.W = solid;
            return mixed;
        }

        void Add(int ring, int step)
        {
            float t = MathF.Sqrt((float)ring / Rings), a = step * MathF.Tau / Around;    // rings crowd together near the wall
            float x = MathF.Cos(a) * t, z = MathF.Sin(a) * t;
            float edge = MathEx.Smooth(Math.Clamp((t - 0.88f) / 0.12f, 0f, 1f));
            float arc = MathF.Exp(-MathF.Pow((t - 0.84f) / 0.028f, 2f)) * MathF.Pow(MathF.Max(0f, MathF.Cos(a - 2.2f)), 1.5f);
            float patch = MathF.Exp(-(MathF.Pow(x - 0.2f, 2f) + MathF.Pow(z + 0.3f, 2f)) / 0.12f);
            Vector4 c = Over(Over(Over(Vector4.Zero, glow, patch), wall, arc), amber, edge);
            points.Add(new Vector3(x * CoffeeRadius, CoffeeAt + Lift + Creep * edge, z * CoffeeRadius));
            colors.Add(new Color((byte)(c.X * 255), (byte)(c.Y * 255), (byte)(c.Z * 255), (byte)(c.W * 255)));
        }
        for (int r = 0; r < Rings; r++)
        {
            for (int s = 0; s < Around; s++)
            {
                Add(r, s); Add(r + 1, s + 1); Add(r + 1, s);
                Add(r, s); Add(r, s + 1); Add(r + 1, s + 1);
            }
        }
        return Raylib.LoadModelFromMesh(Upload(points, null, null, colors));
    }

    private static float CoffeeRadius => RadiusAt(CoffeeAt) - Wall;

    // The lip's shadow on the inner wall: clear at the lip, darker down at the coffee. Unlit, drawn over the wall.
    public static Model InsideShade()
    {
        const byte Darkest = 120;
        const int Bands = 6;
        List<Vector3> points = new();
        List<Color> colors = new();
        float top = Side[^1].Y;
        void Add(int band, int step)
        {
            float t = (float)band / Bands, y = float.Lerp(top, CoffeeAt, t), a = step * MathF.Tau / Around;
            float r = RadiusAt(y) - Wall - 0.002f;
            points.Add(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r));
            colors.Add(new Color((byte)0, (byte)0, (byte)0, (byte)(Darkest * t)));
        }
        for (int b = 0; b < Bands; b++)
        {
            for (int s = 0; s < Around; s++)
            {
                Add(b, s); Add(b + 1, s + 1); Add(b, s + 1);
                Add(b, s); Add(b + 1, s); Add(b + 1, s + 1);
            }
        }
        return Raylib.LoadModelFromMesh(Upload(points, null, null, colors));
    }

    // A flattened strap swept along the handle's line, widening at both ends to flow into the body.
    public static Model Handle(Shader shader)
    {
        const int AroundStrap = 24;
        Vector3[,] grid = new Vector3[HandleLine.Length, AroundStrap + 1];
        for (int u = 0; u < HandleLine.Length; u++)
        {
            Vector2 along = Vector2.Normalize(HandleLine[Math.Min(u + 1, HandleLine.Length - 1)] - HandleLine[Math.Max(u - 1, 0)]);
            Vector2 across = new(-along.Y, along.X);
            float t = (float)u / (HandleLine.Length - 1);
            float fromEnd = MathF.Min(t, 1f - t) * 2f;    // 0 where it joins, 1 in the middle
            float size = 1f + (StrapFlare - 1f) * MathF.Pow(1f - fromEnd, 4f);
            for (int v = 0; v <= AroundStrap; v++)
            {
                float a = v * MathF.Tau / AroundStrap;
                Vector2 point = HandleLine[u] + across * (Squarish(MathF.Sin(a)) * StrapThickness * size);
                grid[u, v] = new Vector3(point.X, point.Y, Squarish(MathF.Cos(a)) * StrapWidth * size);
            }
        }
        return Smooth(grid, shader);
    }

    // The print: the picture bent round the front, following the waist. Unlit, so its colors stay clean;
    // it's darkened a little toward its sides and bottom to sit in the room's light.
    public static Model Print(Texture2D picture)
    {
        const int Across = 24, Down = 12;
        float wrap = PrintHeight * picture.Width / picture.Height / RadiusAt(PrintMiddle);    // how far round it reaches, in radians
        List<Vector3> points = new();
        List<Vector2> texCoords = new();
        List<Color> colors = new();
        void Add(float u, float v)
        {
            float y = PrintMiddle + (0.5f - v) * PrintHeight, a = (u - 0.5f) * wrap, r = RadiusAt(y) + PrintLift;
            points.Add(new Vector3(MathF.Sin(a) * r, y, MathF.Cos(a) * r));
            texCoords.Add(new Vector2(u, v));
            float light = 0.9f - 0.16f * MathF.Pow(MathF.Abs(a), 1.5f) - 0.1f * v;
            colors.Add(new Color((byte)(255 * light), (byte)(251 * light), (byte)(247 * light), (byte)255));
        }
        for (int i = 0; i < Across; i++)
        {
            for (int j = 0; j < Down; j++)
            {
                float u0 = (float)i / Across, u1 = (i + 1f) / Across, v0 = (float)j / Down, v1 = (j + 1f) / Down;
                Add(u0, v0); Add(u0, v1); Add(u1, v1);
                Add(u0, v0); Add(u1, v1); Add(u1, v0);
            }
        }
        Model model = Raylib.LoadModelFromMesh(Upload(points, null, texCoords, colors));
        Raylib.SetMaterialTexture(ref model, 0, MaterialMapIndex.Albedo, ref picture);
        return model;
    }

    // ---------------- SHAPE HELPERS ----------------

    // A smooth curve through all the points.
    private static Vector2[] Curve(Vector2[] p, int steps)
    {
        List<Vector2> curve = new();
        for (int i = 0; i < p.Length - 1; i++)
        {
            for (int s = 0; s < steps; s++)
                curve.Add(Raylib.GetSplinePointCatmullRom(p[Math.Max(i - 1, 0)], p[i], p[i + 1], p[Math.Min(i + 2, p.Length - 1)], (float)s / steps));
        }
        curve.Add(p[^1]);
        return curve.ToArray();
    }

    // The outside's radius at a height.
    private static float RadiusAt(float y)
    {
        for (int i = 1; i < Side.Length; i++)
        {
            Vector2 low = Side[i - 1], high = Side[i];
            if (y >= low.Y && y <= high.Y && high.Y > low.Y) return float.Lerp(low.X, high.X, (y - low.Y) / (high.Y - low.Y));
        }
        return Side[^1].X;
    }

    // Pushes a round section a little toward a rounded rectangle.
    private static float Squarish(float x) => MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 0.8f);

    // An outline spun round the up axis.
    private static Model Turned(Vector2[] outline, Shader shader)
    {
        Vector3[,] grid = new Vector3[outline.Length, Around + 1];
        for (int u = 0; u < outline.Length; u++)
        {
            for (int v = 0; v <= Around; v++)
            {
                float a = v * MathF.Tau / Around;
                grid[u, v] = new Vector3(MathF.Cos(a) * outline[u].X, outline[u].Y, MathF.Sin(a) * outline[u].X);
            }
        }
        return Smooth(grid, shader);
    }

    // A grid of points (its second direction closes on itself) as a smoothly shaded surface.
    private static Model Smooth(Vector3[,] p, Shader shader)
    {
        int rows = p.GetLength(0), loop = p.GetLength(1) - 1;
        Vector3[,] n = new Vector3[rows, loop + 1];
        for (int u = 0; u < rows; u++)
        {
            for (int v = 0; v <= loop; v++)
            {
                Vector3 along = p[Math.Min(u + 1, rows - 1), v] - p[Math.Max(u - 1, 0), v];
                Vector3 around = p[u, (v + 1) % loop] - p[u, (v + loop - 1) % loop];
                n[u, v] = Vector3.Normalize(Vector3.Cross(along, around));
            }
        }
        List<Vector3> points = new(), normals = new();
        void Add(int u, int v) { points.Add(p[u, v]); normals.Add(n[u, v]); }
        for (int u = 0; u < rows - 1; u++)
        {
            for (int v = 0; v < loop; v++)
            {
                Add(u, v); Add(u + 1, v + 1); Add(u, v + 1);
                Add(u, v); Add(u + 1, v); Add(u + 1, v + 1);
            }
        }
        Model model = Raylib.LoadModelFromMesh(Upload(points, normals, null, null));
        Raylib.SetMaterialShader(ref model, 0, ref shader);
        return model;
    }

    // Sends triangles to the graphics card. Texture spots are filled with zeros when there are none.
    private static Mesh Upload(List<Vector3> points, List<Vector3>? normals, List<Vector2>? texCoords, List<Color>? colors)
    {
        Mesh mesh = new Mesh { VertexCount = points.Count, TriangleCount = points.Count / 3 };
        mesh.AllocVertices();
        points.ToArray().CopyTo(mesh.VerticesAs<Vector3>());
        mesh.AllocTexCoords();
        if (texCoords != null) texCoords.ToArray().CopyTo(mesh.TexCoordsAs<Vector2>());
        else mesh.TexCoordsAs<Vector2>().Clear();
        if (normals != null)
        {
            mesh.AllocNormals();
            normals.ToArray().CopyTo(mesh.NormalsAs<Vector3>());
        }
        if (colors != null)
        {
            mesh.AllocColors();
            colors.ToArray().CopyTo(mesh.ColorsAs<Color>());
        }
        Raylib.UploadMesh(ref mesh, false);
        return mesh;
    }
}
