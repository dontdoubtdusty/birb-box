using System.Numerics;
using Raylib_cs;

// Procedural part meshes for the part kit: a body and a head shaped like a bird's instead of a plain ball, and flat
// feathered blades for wings and tails.
// The body and head are short low-poly solids spun round their length (LatheMesh); the blades are strips with a diamond
// cross-section (see BLADES below). Either way the facets stay visible under the flat shading.
// They follow the usual part rules (PartLibrary.cs): 2 wide, 2 tall and 2 long before scaling, with the bottom on the
// joint, so PartKit can swap them in for the sphere without moving anything.
// Length runs along +Z: the front is +Z (breast, face), the back is -Z (rump).
// The surface helpers let PartKit stick markings, speckles and eyes onto the shape instead of an imagined ball.
// Draw-free apart from building the model, so BirbCheck compiles this file too.
public static class ShapeMesh
{
    public const string BodyName = "body_egg";
    public const string HeadName = "head_egg";

    private const int Slices = 8;

    // Where along the length (-1 back to 1 front) the shape is widest, and how fast it narrows behind and ahead of that.
    // A body is fullest a little ahead of its middle (the breast) and tapers long to the rump.
    private const float BodyWidest = 0.25f, BodyRear = 1.25f, BodyFront = 0.75f;
    // A head is fullest at the back of the skull and narrows toward the beak.
    private const float HeadWidest = -0.2f, HeadRear = 0.8f, HeadFront = 1.25f;

    // The rings the solid is cut at, along its length. Few rings keep it chunky.
    private static readonly float[] BodyRings = { -1f, -0.8f, -0.5f, -0.1f, 0.25f, 0.6f, 0.88f, 1f };
    private static readonly float[] HeadRings = { -1f, -0.75f, -0.4f, -0.2f, 0.2f, 0.6f, 1f };

    // Half two ovals joined at the widest point: u is the place along the length (-1 to 1), the answer is the radius (0 to 1).
    private static float Egg(float u, float widest, float rear, float front)
    {
        float x = (u - widest) / (u < widest ? rear : front);
        return MathF.Sqrt(MathF.Max(0f, 1f - x * x));
    }

    public static float BodyRadius(float u) => Egg(u, BodyWidest, BodyRear, BodyFront);
    public static float HeadRadius(float u) => Egg(u, HeadWidest, HeadRear, HeadFront);

    // The point where a line from the shape's middle, going the given way, leaves its surface (in the -1 to 1 box).
    public static Vector3 BodySurface(Vector3 direction) => Surface(direction, BodyRadius);
    public static Vector3 HeadSurface(Vector3 direction) => Surface(direction, HeadRadius);

    // Walks out along the line by halving steps until it just reaches the edge.
    private static Vector3 Surface(Vector3 direction, Func<float, float> radius)
    {
        Vector3 d = Vector3.Normalize(direction);
        float across = MathF.Sqrt(d.X * d.X + d.Y * d.Y);
        float inside = 0f, outside = 1.5f;
        for (int i = 0; i < 24; i++)
        {
            float t = (inside + outside) / 2f;
            if (t * across < radius(t * d.Z)) inside = t; else outside = t;
        }
        return d * inside;
    }

    // ---------------- BLADES: WINGS AND TAILS ----------------

    // The flat feathered parts. Each is a strip along +Y (0 at the joint, 2 at the tip) with a diamond cross-section,
    // so it reads as a thin faceted blade. Wings are wide up Z and thin across X; tails are wide across X and thin up Z.
    public const string WingRound = "wing_round";
    public const string WingPoint = "wing_point";
    public const string TailSquare = "tail_square";
    public const string TailFan = "tail_fan";
    public const string TailPoint = "tail_point";

    // Beaks are blades too, turned to point forward: wide across X, a ridge on top and a keel underneath.
    public const string BeakCone = "beak_cone";
    public const string BeakHook = "beak_hook";
    public const string BeakFlat = "beak_flat";

    // One place along a blade: s is the share of its length (0 joint, 1 tip); Top and Bottom are how far its two edges
    // reach from the middle line (Top is up for a wing, to the left for a tail); Thick is half its thickness.
    private readonly record struct Station(float S, float Top, float Bottom, float Thick);

    private sealed record Blade(bool WidthAlongX, Station[] Stations);

    // The outlines. The stepped lower edges on the wings are the feather ends; a pointed wing keeps a long straight top.
    private static readonly Dictionary<string, Blade> Blades = new()
    {
        [WingRound] = new Blade(false, new Station[]
        {
            new(0f, 0.45f, -0.45f, 0.30f), new(0.10f, 0.70f, -0.70f, 0.55f), new(0.28f, 0.88f, -0.92f, 0.80f),
            new(0.46f, 0.92f, -1.00f, 0.90f), new(0.60f, 0.85f, -0.80f, 0.80f), new(0.70f, 0.75f, -0.88f, 0.65f),
            new(0.80f, 0.55f, -0.60f, 0.45f), new(0.90f, 0.30f, -0.30f, 0.25f), new(1f, 0f, 0f, 0f),
        }),
        [WingPoint] = new Blade(false, new Station[]
        {
            new(0f, 0.40f, -0.40f, 0.30f), new(0.10f, 0.60f, -0.60f, 0.50f), new(0.30f, 0.75f, -0.85f, 0.70f),
            new(0.50f, 0.70f, -0.80f, 0.60f), new(0.62f, 0.60f, -0.55f, 0.50f), new(0.75f, 0.45f, -0.40f, 0.38f),
            new(0.88f, 0.22f, -0.18f, 0.20f), new(1f, 0f, 0f, 0f),
        }),
        [TailSquare] = new Blade(true, new Station[]
        {
            new(0f, 0.55f, -0.55f, 1f), new(0.20f, 0.70f, -0.70f, 1f), new(0.50f, 0.85f, -0.85f, 1f),
            new(0.80f, 0.95f, -0.95f, 1f), new(0.96f, 1.00f, -1.00f, 1f), new(1f, 0.85f, -0.85f, 0.8f),
        }),
        [TailFan] = new Blade(true, new Station[]
        {
            new(0f, 0.30f, -0.30f, 1f), new(0.20f, 0.55f, -0.55f, 1f), new(0.45f, 0.85f, -0.85f, 1f),
            new(0.70f, 1.00f, -1.00f, 1f), new(0.88f, 0.92f, -0.92f, 1f), new(0.97f, 0.60f, -0.60f, 0.9f), new(1f, 0f, 0f, 0f),
        }),
        [TailPoint] = new Blade(true, new Station[]
        {
            new(0f, 1.00f, -1.00f, 1f), new(0.30f, 0.85f, -0.85f, 1f), new(0.60f, 0.60f, -0.60f, 1f),
            new(0.85f, 0.30f, -0.30f, 1f), new(1f, 0f, 0f, 0f),
        }),
        // A beak tapering to a point, its upper half a little deeper than the lower
        [BeakCone] = new Blade(false, new Station[]
        {
            new(0f, 1.00f, -0.90f, 1.00f), new(0.35f, 0.78f, -0.62f, 0.75f), new(0.70f, 0.42f, -0.30f, 0.40f), new(1f, 0f, 0f, 0f),
        }),
        // A hooked bill: the tip drops below the line of the mouth
        [BeakHook] = new Blade(false, new Station[]
        {
            new(0f, 1.00f, -0.90f, 1.00f), new(0.40f, 0.80f, -0.60f, 0.80f), new(0.65f, 0.50f, -0.30f, 0.55f),
            new(0.85f, 0.10f, -0.55f, 0.30f), new(1f, -0.45f, -0.60f, 0f),
        }),
        // A flat bill, widening toward a rounded tip
        [BeakFlat] = new Blade(false, new Station[]
        {
            new(0f, 0.80f, -0.80f, 0.55f), new(0.30f, 0.85f, -0.85f, 0.80f), new(0.70f, 0.90f, -0.90f, 0.95f),
            new(0.90f, 0.85f, -0.85f, 1.00f), new(0.97f, 0.60f, -0.60f, 0.60f), new(1f, 0f, 0f, 0f),
        }),
    };

    // A piece cut out of a blade, for the markings: a wing bar, a wing tip or a tail band. It has the blade's own outline
    // between From and To (shares of its length), so it fits the blade exactly where it is placed.
    public readonly record struct Slice(string Mesh, string Blade, float From, float To);

    private static readonly (string blade, string kind, float from, float to)[] SliceTable =
    {
        (WingRound, "bar", 0.50f, 0.66f), (WingRound, "tip", 0.64f, 1f),
        (WingPoint, "bar", 0.50f, 0.66f), (WingPoint, "tip", 0.50f, 1f),
        (TailSquare, "band", 0.80f, 1f), (TailFan, "band", 0.78f, 0.95f), (TailPoint, "band", 0.60f, 0.85f),
    };

    // The slice of a blade for a marking: kind is "bar", "tip" or "band".
    public static Slice SliceOf(string blade, string kind)
    {
        foreach ((string b, string k, float from, float to) in SliceTable)
        {
            if (b == blade && k == kind) return new Slice($"{b}_{k}", b, from, to);
        }
        throw new ArgumentException($"No {kind} slice for {blade}");
    }

    // Every blade and slice mesh with its name, for PartLibrary (and BirbCheck) to register.
    public static IEnumerable<(string name, Model model)> BladeModels(Shader shader)
    {
        foreach ((string name, Blade blade) in Blades) yield return (name, BuildBlade(blade, 0f, 1f, shader));
        foreach ((string b, string k, float from, float to) in SliceTable) yield return ($"{b}_{k}", BuildBlade(Blades[b], from, to, shader));
    }

    // The blade's cross-section at share s of its length, worked out between the two stations either side.
    private static Station StationAt(Blade blade, float s)
    {
        Station[] st = blade.Stations;
        for (int i = 0; i < st.Length - 1; i++)
        {
            if (s > st[i + 1].S) continue;
            float t = (s - st[i].S) / (st[i + 1].S - st[i].S);
            return new Station(s, Lerp(st[i].Top, st[i + 1].Top, t), Lerp(st[i].Bottom, st[i + 1].Bottom, t), Lerp(st[i].Thick, st[i + 1].Thick, t));
        }
        return st[^1] with { S = s };
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    // Builds the part of a blade from share `from` to share `to`, stretched to run 0 to 2 up Y. Widths are scaled by the
    // whole blade's widest point, so a slice keeps the same size as the same stretch of the full blade.
    private static Model BuildBlade(Blade blade, float from, float to, Shader shader)
    {
        List<Vector3> verts = new(), norms = new();
        AppendBlade(verts, norms, blade, from, to, Matrix4x4.Identity);
        return Upload(verts, norms, shader);
    }

    // Adds the triangles of a blade (or a slice of it) to the lists, moved into place by `place` (which must not flip it).
    private static void AppendBlade(List<Vector3> verts, List<Vector3> norms, Blade blade, float from, float to, Matrix4x4 place)
    {
        float maxWidth = blade.Stations.Max(s => MathF.Max(MathF.Abs(s.Top), MathF.Abs(s.Bottom)));
        float maxThick = blade.Stations.Max(s => s.Thick);

        List<Station> sections = new() { StationAt(blade, from) };
        sections.AddRange(blade.Stations.Where(s => s.S > from + 1e-4f && s.S < to - 1e-4f));
        sections.Add(StationAt(blade, to));

        // Each section is four corners: the top edge, one face, the bottom edge, the other face
        Vector3[][] rings = sections.Select(st =>
        {
            float y = (st.S - from) / (to - from) * 2f;
            float middle = (st.Top + st.Bottom) / 2f;
            Vector3 P(float width, float thick) => blade.WidthAlongX
                ? new Vector3(width / maxWidth, y, thick / maxThick)
                : new Vector3(thick / maxThick, y, width / maxWidth);
            return new[] { P(st.Top, 0f), P(middle, st.Thick), P(st.Bottom, 0f), P(middle, -st.Thick) };
        }).ToArray();

        // One triangle, turned to face the way given; skipped when it has no area (the pointed tips).
        // Its corners are moved by `place`, and its normal is worked out again from where they ended up.
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.LengthSquared() < 1e-10f) return;
            if (Vector3.Dot(n, facing) < 0f) (b, c) = (c, b);
            a = Vector3.Transform(a, place);
            b = Vector3.Transform(b, place);
            c = Vector3.Transform(c, place);
            n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
        }

        Vector3 Middle(Vector3[] ring) => (ring[0] + ring[1] + ring[2] + ring[3]) / 4f;

        // The long faces between neighboring sections
        for (int r = 0; r < rings.Length - 1; r++)
        {
            Vector3 center = (Middle(rings[r]) + Middle(rings[r + 1])) / 2f;
            for (int c = 0; c < 4; c++)
            {
                Vector3 a = rings[r][c], b = rings[r][(c + 1) % 4], d = rings[r + 1][c], e = rings[r + 1][(c + 1) % 4];
                Vector3 facing = (a + b + d + e) / 4f - center;
                facing.Y = 0f;
                Triangle(a, b, e, facing);
                Triangle(a, e, d, facing);
            }
        }

        // The two ends: a cut slice (or a blunt tail end) needs a flat cap; a pointed tip has no area, so none is added
        void Cap(Vector3[] ring, Vector3 facing)
        {
            Triangle(ring[0], ring[1], ring[2], facing);
            Triangle(ring[0], ring[2], ring[3], facing);
        }
        Cap(rings[0], -Vector3.UnitY);
        Cap(rings[^1], Vector3.UnitY);
    }

    // Uploads finished triangles as a model.
    private static Model Upload(List<Vector3> verts, List<Vector3> norms, Shader shader)
    {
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

    // ---------------- FEET ----------------

    public const string FootName = "foot";

    // One toe: a flat tapered blade. Part of the foot below, never a mesh of its own.
    private static readonly Blade Toe = new(true, new Station[]
    {
        new(0f, 1.00f, -1.00f, 1.00f), new(0.50f, 0.80f, -0.80f, 0.90f), new(0.85f, 0.50f, -0.50f, 0.60f), new(1f, 0f, 0f, 0f),
    });

    // A foot with all its toes in one mesh: three forward in a fan and a short one behind, lying flat on the ground.
    // Its origin is the ankle, where the leg ends, with the center toe pointing +Z. Sizes are in foot units; the part's
    // Scale is the size of one unit (the center toe is 2 units long).
    private static readonly (float yaw, float length, float halfWidth, float halfThick)[] Toes =
    {
        (0f, 2.0f, 0.26f, 0.17f),      // center
        (28f, 1.7f, 0.24f, 0.16f),     // outer left
        (-28f, 1.7f, 0.24f, 0.16f),    // outer right
        (180f, 0.8f, 0.22f, 0.15f),    // the short one behind
    };

    public static Model Foot(Shader shader)
    {
        List<Vector3> verts = new(), norms = new();
        foreach ((float yaw, float length, float halfWidth, float halfThick) in Toes)
        {
            // Size the blade, lay it down so it points +Z and its thickness is up and down, then fan it out around Y
            Matrix4x4 place = Matrix4x4.CreateScale(halfWidth, length / 2f, halfThick)
                * Matrix4x4.CreateRotationX(MathF.PI / 2f)
                * Matrix4x4.CreateRotationY(yaw * MathF.PI / 180f);
            AppendBlade(verts, norms, Toe, 0f, 1f, place);
        }
        return Upload(verts, norms, shader);
    }

    public static Model Body(Shader shader) => Build(BodyRings, BodyRadius, shader);
    public static Model Head(Shader shader) => Build(HeadRings, HeadRadius, shader);

    // Spins the ring radii into a solid, lays its axis along Z and lifts it so its bottom sits on the joint.
    private static Model Build(float[] rings, Func<float, float> radius, Shader shader)
    {
        List<Vector2> profile = new();
        foreach (float u in rings) profile.Add(new Vector2(radius(u), u));
        if (profile[^1].X > 0f) profile.Add(new Vector2(0f, 1f));    // close a blunt front with a flat cap (a beak hides it)

        Matrix4x4 layDown = Matrix4x4.CreateRotationX(MathF.PI / 2f) * Matrix4x4.CreateTranslation(0f, 1f, 0f);
        return LatheMesh.Build(profile.ToArray(), Slices, shader, layDown);
    }
}
