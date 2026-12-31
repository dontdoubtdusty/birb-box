using System.Numerics;
using Raylib_cs;

// Builds the parts of the DDD radio (Radio draws them): a walnut ball cut flat at the front, a brass rim round an ivory
// face, speaker cloth over the upper half, the tuning strip across the middle, pegs for the knobs and buttons, and the maker's emblem.
// Everything is in the radio's own space: X across the front, Y up from the table, Z out toward the viewer.
// Concepts and photos: ../birb-references/mockups/2026-12-26-radio and ../birb-references/radios.
public static class RadioMesh
{
    public const float BallRadius = 1.75f;
    public const float MiddleY = 1.9f;            // the ball's middle above the table
    public const float Front = 1.0f;              // where the ball is cut flat
    public const float FaceRadius = 1.36f;        // the ivory, inside the rim
    public const float StripLow = 0.02f, StripHigh = 0.36f;    // the tuning strip's edges, from the ball's middle
    private const int Around = 96;

    // Lays a turned part down: its spin axis points out of the radio's front, through the ball's middle.
    private static readonly Matrix4x4 Lay = Matrix4x4.CreateRotationX(MathF.PI / 2f) * Matrix4x4.CreateTranslation(0f, MiddleY, 0f);

    // The walnut ball, from its back round to the softly rounded edge of the cut.
    public static Model Ball(Shader shader)
    {
        List<Vector2> side = new();
        float cut = MathF.Asin((Front - 0.03f) / BallRadius);
        for (int i = 0; i <= 40; i++)
        {
            float a = float.Lerp(-MathF.PI / 2f, cut, i / 40f);
            side.Add(new Vector2(MathF.Max(0.0005f, MathF.Cos(a) * BallRadius), MathF.Sin(a) * BallRadius));
        }
        Vector2 edge = side[^1];
        side.Add(edge + new Vector2(-0.015f, 0.02f));
        side.Add(edge + new Vector2(-0.045f, 0.03f));
        side.Add(new Vector2(FaceRadius - 0.02f, Front));
        return LatheMesh.Build(side.ToArray(), Around, shader, Lay, smooth: true);
    }

    // A thin smooth half-round band between the walnut and the face.
    public static Model Rim(Shader shader)
    {
        const float Middle = FaceRadius + 0.02f, Half = 0.045f;
        Vector2[] band = Enumerable.Range(0, 13).Select(i =>
        {
            float a = i * MathF.PI / 12f;
            return new Vector2(Middle + MathF.Cos(a) * Half, Front - 0.005f + MathF.Sin(a) * 0.06f);
        }).ToArray();
        return LatheMesh.Build(band, Around, shader, Lay, smooth: true);
    }

    // The ivory disc.
    public static Model Face(Shader shader) => LatheMesh.Build(new Vector2[] { new(FaceRadius, Front + 0.004f), new(0.0005f, Front + 0.004f) }, Around, shader, Lay);

    // How far the face reaches to each side at a height above or below its middle.
    public static float HalfWidthAt(float y)
    {
        const float Inside = FaceRadius - 0.012f;    // just inside the rim
        return MathF.Sqrt(MathF.Max(0f, Inside * Inside - y * y));
    }

    // The part of the face's circle between two heights, flat, lift in front of the ivory: the cloth, and the tuning strip.
    public static Model Slice(Shader? shader, float low, float high, float lift)
    {
        const int Rows = 24;
        List<Vector3> points = new(), normals = new();
        high = MathF.Min(high, FaceRadius - 0.0125f);
        void Add(float x, float y)
        {
            points.Add(new Vector3(x, MiddleY + y, Front + lift));
            normals.Add(Vector3.UnitZ);
        }
        for (int i = 0; i < Rows; i++)
        {
            // Rows crowd toward the top, where the circle turns fastest
            float y0 = float.Lerp(low, high, MathF.Sin(i * MathF.PI / 2f / Rows)), y1 = float.Lerp(low, high, MathF.Sin((i + 1) * MathF.PI / 2f / Rows));
            float x0 = HalfWidthAt(y0), x1 = HalfWidthAt(y1);
            Add(-x0, y0); Add(x0, y0); Add(x1, y1);
            Add(-x0, y0); Add(x1, y1); Add(-x1, y1);
        }
        return Upload(points, normals, shader);
    }

    // The walnut ring the ball rests in.
    public static Model Base(Shader shader) => LatheMesh.Build(Curve(new Vector2[]
    {
        new(1.0f, 0f), new(1.08f, 0.03f), new(1.12f, 0.12f), new(1.07f, 0.22f), new(0.95f, 0.29f), new(0.8f, 0.31f), new(0.6f, 0.28f),
    }), Around, shader, null, smooth: true);

    // A plain round knob or button standing on the face: straight side, softly rounded edge, and a front that is flat or
    // swells out by crown (a flat brass front would mirror only the dark table).
    public static Model Peg(Shader shader, float radius, float length, float round, float crown = 0f)
    {
        List<Vector2> side = new() { new(radius, 0f) };
        for (int i = 0; i <= 6; i++)
        {
            float a = i * MathF.PI / 12f;
            side.Add(new Vector2(radius - round + MathF.Cos(a) * round, length - round + MathF.Sin(a) * round));
        }
        for (int i = 1; i <= 8; i++)
        {
            float t = 1f - i / 8f;
            side.Add(new Vector2(MathF.Max(0.0005f, (radius - round) * t), length + crown * (1f - t * t)));
        }
        return LatheMesh.Build(side.ToArray(), 40, shader, Matrix4x4.CreateRotationX(MathF.PI / 2f), smooth: true);
    }

    // The maker's mark: the DDD pixel face as brass bars standing on the ivory, one box for every straight run of the
    // final logo (resources/birbbox_logo_white.png, the bars in its pixels, left and right alike). Centered on the origin, size tall, facing +Z.
    public static Model Emblem(Shader shader, float size, float depth)
    {
        (int Left, int Top, int Right, int Bottom)[] bars =
        {
            (151, 17, 527, 76), (83, 76, 151, 144), (527, 76, 595, 144),               // the top and its corners
            (15, 144, 83, 606), (595, 144, 663, 606), (83, 337, 595, 412),             // the sides and the line across
            (162, 412, 203, 528), (475, 412, 516, 528), (203, 528, 244, 569), (434, 528, 475, 569), (244, 569, 434, 610),    // the mouth
            (83, 606, 151, 674), (527, 606, 595, 674), (151, 674, 527, 733),           // the bottom and its corners
        };
        const float MiddleX = 339f, MiddleY = 375f, Tall = 716f;
        // Leaning the fronts' shading up a little lets the brass mirror the lit walls; straight on it would mirror the dark table
        Vector3 front = Vector3.Normalize(new Vector3(0f, 0.32f, 1f));
        List<Vector3> points = new(), normals = new();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            points.AddRange(new[] { a, b, c, a, c, d });
            for (int i = 0; i < 6; i++) normals.Add(normal);
        }
        foreach (var bar in bars)
        {
            float x0 = (bar.Left - MiddleX) / Tall * size, x1 = (bar.Right - MiddleX) / Tall * size;
            float y0 = (MiddleY - bar.Bottom) / Tall * size, y1 = (MiddleY - bar.Top) / Tall * size;
            Quad(new(x0, y0, depth), new(x1, y0, depth), new(x1, y1, depth), new(x0, y1, depth), front);
            Quad(new(x0, y1, depth), new(x1, y1, depth), new(x1, y1, 0f), new(x0, y1, 0f), Vector3.UnitY);
            Quad(new(x0, y0, 0f), new(x1, y0, 0f), new(x1, y0, depth), new(x0, y0, depth), -Vector3.UnitY);
            Quad(new(x0, y0, 0f), new(x0, y0, depth), new(x0, y1, depth), new(x0, y1, 0f), -Vector3.UnitX);
            Quad(new(x1, y0, depth), new(x1, y0, 0f), new(x1, y1, 0f), new(x1, y1, depth), Vector3.UnitX);
        }
        return Upload(points, normals, shader);
    }

    // Sends triangles to the graphics card. Without a shader the part is drawn unlit, in its plain color.
    private static Model Upload(List<Vector3> points, List<Vector3> normals, Shader? shader)
    {
        Mesh mesh = new Mesh { VertexCount = points.Count, TriangleCount = points.Count / 3 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();
        points.ToArray().CopyTo(mesh.VerticesAs<Vector3>());
        normals.ToArray().CopyTo(mesh.NormalsAs<Vector3>());
        mesh.TexCoordsAs<Vector2>().Clear();
        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        if (shader is Shader lit) Raylib.SetMaterialShader(ref model, 0, ref lit);
        return model;
    }

    // A smooth curve through all the points.
    private static Vector2[] Curve(Vector2[] p)
    {
        const int Steps = 6;
        List<Vector2> curve = new();
        for (int i = 0; i < p.Length - 1; i++)
        {
            for (int s = 0; s < Steps; s++)
                curve.Add(Raylib.GetSplinePointCatmullRom(p[Math.Max(i - 1, 0)], p[i], p[i + 1], p[Math.Min(i + 2, p.Length - 1)], (float)s / Steps));
        }
        curve.Add(p[^1]);
        return curve.ToArray();
    }
}
