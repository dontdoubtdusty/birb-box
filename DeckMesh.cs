using System.Numerics;
using Raylib_cs;

// Builds the control deck's parts with soft edges that catch the light: rims (frames and round buttons),
// slabs (a side outline given a width, its ends beveled) and the rocker's one-piece paddle.
public static class DeckMesh
{
    private const float SmoothBelow = 40f;    // bends gentler than this many degrees are shaded smooth
    private const int CornerSteps = 10;

    private sealed class Builder
    {
        private readonly List<Vector3> verts = new(), norms = new();

        // One triangle, wound so it faces along its normals.
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (cross.LengthSquared() < 1e-14f) return;
            if (Vector3.Dot(cross, na + nb + nc) < 0f) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
            verts.AddRange(new[] { a, b, c });
            norms.AddRange(new[] { na, nb, nc });
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
        {
            Tri(a, b, c, na, nb, nc);
            Tri(a, c, d, na, nc, nd);
        }

        public Model Finish(Shader shader)
        {
            Mesh mesh = new Mesh { VertexCount = verts.Count, TriangleCount = verts.Count / 3 };
            mesh.AllocVertices(); mesh.AllocNormals(); mesh.AllocTexCoords();
            verts.ToArray().CopyTo(mesh.VerticesAs<Vector3>());
            norms.ToArray().CopyTo(mesh.NormalsAs<Vector3>());
            mesh.TexCoordsAs<Vector2>().Clear();
            Raylib.UploadMesh(ref mesh, false);
            Model model = Raylib.LoadModelFromMesh(mesh);
            Raylib.SetMaterialShader(ref model, 0, ref shader);
            return model;
        }
    }

    // The direction each end of each step of an outline faces, blended with the next step where the bend is gentle.
    private static (Vector2 Start, Vector2 End)[] Facings(Vector2[] outs, bool closed)
    {
        float smooth = MathF.Cos(SmoothBelow * MathF.PI / 180f);
        int n = outs.Length;
        var result = new (Vector2, Vector2)[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 before = i > 0 || closed ? outs[(i + n - 1) % n] : outs[i];
            Vector2 after = i < n - 1 || closed ? outs[(i + 1) % n] : outs[i];
            result[i] = (Vector2.Dot(outs[i], before) > smooth ? Vector2.Normalize(outs[i] + before) : outs[i],
                         Vector2.Dot(outs[i], after) > smooth ? Vector2.Normalize(outs[i] + after) : outs[i]);
        }
        return result;
    }

    // A frame: a small profile swept round a rectangle with rounded corners. profile: (how far in from the outside, height).
    // With radius = half the size it is round; a last point at inset = radius closes the middle (a button's cap).
    public static Model Rim(float halfW, float halfH, float radius, Vector2[] profile, Shader shader)
    {
        List<(int Sx, int Sy, float Angle)> path = new();
        (int, int)[] corners = { (1, 1), (-1, 1), (-1, -1), (1, -1) };
        for (int c = 0; c < 4; c++)
            for (int k = 0; k <= CornerSteps; k++)
                path.Add((corners[c].Item1, corners[c].Item2, (c + (float)k / CornerSteps) * MathF.PI / 2f));

        Vector3 At((int Sx, int Sy, float Angle) s, Vector2 q)
        {
            float r = MathF.Max(radius - q.X, 0f);
            return new Vector3(s.Sx * (halfW - q.X - r) + r * MathF.Cos(s.Angle), s.Sy * (halfH - q.X - r) + r * MathF.Sin(s.Angle), q.Y);
        }
        Vector3 Facing((int Sx, int Sy, float Angle) s, Vector2 n) => new Vector3(MathF.Cos(s.Angle) * n.X, MathF.Sin(s.Angle) * n.X, n.Y);

        Vector2[] outs = new Vector2[profile.Length - 1];
        for (int i = 0; i < outs.Length; i++)
        {
            Vector2 d = profile[i + 1] - profile[i];
            outs[i] = Vector2.Normalize(new Vector2(d.Y, d.X));
        }
        var facings = Facings(outs, closed: false);
        Builder b = new();
        for (int i = 0; i < outs.Length; i++)
            for (int s = 0; s < path.Count; s++)
            {
                var from = path[s]; var to = path[(s + 1) % path.Count];
                b.Quad(At(from, profile[i]), At(to, profile[i]), At(to, profile[i + 1]), At(from, profile[i + 1]),
                       Facing(from, facings[i].Start), Facing(to, facings[i].Start), Facing(to, facings[i].End), Facing(from, facings[i].End));
            }
        return b.Finish(shader);
    }

    // A side outline, (z, y) points, given a width along x, its two ends beveled.
    // tidy: for a finely curved outline, whose beveled edge would cross itself in tight corners (see TidyInset).
    public static Model Slab(Vector2[] outline, Vector3 middle, float halfWidth, float bevel, Shader shader, bool tidy = false)
    {
        Vector2[] p = Polygon.CounterClockwise(outline);
        int n = p.Length;
        Vector2[] outs = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 e = p[(i + 1) % n] - p[i];
            outs[i] = Vector2.Normalize(new Vector2(e.Y, -e.X));
        }
        Vector2[] inner = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outs[(i + n - 1) % n], c = outs[i];
            inner[i] = p[i] - (a + c) * (bevel / MathF.Max(1f + Vector2.Dot(a, c), 0.4f));
        }
        if (tidy) TidyInset(p, inner, bevel);
        var facings = Facings(outs, closed: true);
        Vector3 At(Vector2 q, float x) => middle + new Vector3(x, q.Y, q.X);
        Vector3 Out(Vector2 f) => new Vector3(0f, f.Y, f.X);
        Builder b = new();
        float flat = halfWidth - bevel;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 s = Out(facings[i].Start), e = Out(facings[i].End);
            b.Quad(At(p[i], -flat), At(p[j], -flat), At(p[j], flat), At(p[i], flat), s, e, e, s);
            if (bevel <= 0f) continue;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 bs = Vector3.Normalize(s + Vector3.UnitX * side), be = Vector3.Normalize(e + Vector3.UnitX * side);
                b.Quad(At(p[i], side * flat), At(p[j], side * flat), At(inner[j], side * halfWidth), At(inner[i], side * halfWidth), bs, be, be, bs);
            }
        }
        Vector2[] cap = bevel > 0f ? inner : p;
        if (tidy) cap = cap.Where((q, i) => q != cap[(i + 1) % cap.Length]).ToArray();
        foreach ((int x, int y, int z) in Polygon.Triangulate(cap))
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 f = Vector3.UnitX * side;
                b.Tri(At(cap[x], side * halfWidth), At(cap[y], side * halfWidth), At(cap[z], side * halfWidth), f, f, f);
            }
        return b.Finish(shader);
    }

    // Mends an inset edge: a point that ended up closer to the outline than the bevel is past where two bevels meet, so it
    // moves onto the nearest point along the edge that did not. The bevels then meet there and the edge no longer crosses.
    private static void TidyInset(Vector2[] outline, Vector2[] inner, float bevel)
    {
        int n = outline.Length;
        float Away(Vector2 q)
        {
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i], along = outline[(i + 1) % n] - a;
                float t = Math.Clamp(Vector2.Dot(q - a, along) / MathF.Max(along.LengthSquared(), 1e-12f), 0f, 1f);
                best = MathF.Min(best, Vector2.Distance(q, a + along * t));
            }
            return best;
        }
        bool[] good = inner.Select(q => Away(q) > bevel * 0.97f).ToArray();
        if (!good.Any(g => g)) return;
        Vector2[] before = (Vector2[])inner.Clone();
        for (int i = 0; i < n; i++)
        {
            int step = 0;
            while (!good[(i + step) % n] && !good[(i - step % n + n) % n]) step++;
            inner[i] = good[(i + step) % n] ? before[(i + step) % n] : before[(i - step % n + n) % n];
        }
    }

    // The rocker's paddle: one block whose top follows a curve across x, its top edges rounded off, with straight sides below.
    public static Model Paddle(Func<float, float> top, float halfW, float halfH, float bottom, float bevel, Shader shader)
    {
        static float[] Lines(float half, float bevel, int inside)
        {
            List<float> at = new();
            for (int i = 0; i <= 5; i++) at.Add(-half + bevel * i / 5f);
            for (int i = 1; i < inside; i++) at.Add(-half + bevel + (half - bevel) * 2f * i / inside);
            for (int i = 5; i >= 0; i--) at.Add(half - bevel * i / 5f);
            return at.ToArray();
        }
        float Drop(float e) => e >= bevel ? 0f : bevel - MathF.Sqrt(MathF.Max(0f, bevel * bevel - (bevel - e) * (bevel - e)));
        float Height(float x, float y) => top(Math.Clamp(x, -halfW, halfW)) - Drop(halfW - MathF.Abs(x)) - Drop(halfH - MathF.Abs(y));
        Vector3 Normal(float x, float y)
        {
            const float D = 0.002f;
            float cx = Math.Clamp(x, -halfW + D * 2f, halfW - D * 2f), cy = Math.Clamp(y, -halfH + D * 2f, halfH - D * 2f);
            return Vector3.Normalize(new Vector3(Height(cx - D, cy) - Height(cx + D, cy), Height(cx, cy - D) - Height(cx, cy + D), 2f * D));
        }
        float[] xs = Lines(halfW, bevel, 32), ys = Lines(halfH, bevel, 4);
        Builder b = new();
        Vector3 P(float x, float y) => new Vector3(x, y, Height(x, y));
        for (int i = 0; i < xs.Length - 1; i++)
            for (int j = 0; j < ys.Length - 1; j++)
                b.Quad(P(xs[i], ys[j]), P(xs[i + 1], ys[j]), P(xs[i + 1], ys[j + 1]), P(xs[i], ys[j + 1]),
                       Normal(xs[i], ys[j]), Normal(xs[i + 1], ys[j]), Normal(xs[i + 1], ys[j + 1]), Normal(xs[i], ys[j + 1]));
        void Wall(Vector3 a, Vector3 c, Vector3 f) => b.Quad(a, c, c with { Z = bottom }, a with { Z = bottom }, f, f, f, f);
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < xs.Length - 1; i++) Wall(P(xs[i], side * halfH), P(xs[i + 1], side * halfH), Vector3.UnitY * side);
            for (int j = 0; j < ys.Length - 1; j++) Wall(P(side * halfW, ys[j]), P(side * halfW, ys[j + 1]), Vector3.UnitX * side);
        }
        return b.Finish(shader);
    }

    // An outline with its corners rounded: each point carries how far from it the rounding starts (0 keeps it sharp).
    public static Vector2[] Rounded(params (float Z, float Y, float Round)[] points)
    {
        List<Vector2> result = new();
        int n = points.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p = new(points[i].Z, points[i].Y);
            if (points[i].Round <= 0f) { result.Add(p); continue; }
            Vector2 before = new(points[(i + n - 1) % n].Z, points[(i + n - 1) % n].Y), after = new(points[(i + 1) % n].Z, points[(i + 1) % n].Y);
            Vector2 a = p + Vector2.Normalize(before - p) * points[i].Round, c = p + Vector2.Normalize(after - p) * points[i].Round;
            for (int k = 0; k <= 6; k++)
            {
                float t = k / 6f;
                result.Add(Vector2.Lerp(Vector2.Lerp(a, p, t), Vector2.Lerp(p, c, t), t));
            }
        }
        return result.ToArray();
    }
}
