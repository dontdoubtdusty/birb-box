using System.Numerics;
using System.Text.Json;
using Raylib_cs;

// The hand's sculpted model (resources/hands, made by tools/blender/make_hands.py) and how it bends: a skin and five nails,
// one right hand open and flat, bent here at the finger joints and mirrored for the left. Hands decides the poses.
// Hand space is the one described at the top of Hands.cs, in hand units.
//
// Every corner of the skin knows its finger and how much of each joint's bend it takes, so the skin curves over a joint
// instead of folding. The corners are bent on the CPU, only when the curls changed, and sent to the graphics card.
public class HandModel
{
    // HOW FAR THE JOINTS BEND at curl 1 (a fist), in radians: knuckle, middle joint, end joint
    private static readonly Vector3 FingerBend = new Vector3(1.35f, 1.65f, 0.85f);
    private static readonly Vector3 ThumbBend = new Vector3(0.30f, 0.60f, 0.80f);
    private const int Thumb = 4;
    private const int NoFinger = 5;

    // hand.json: each finger's knuckle, middle joint, end joint and tip; the axis it bends around; how far it leans out; its tip's radius
    private class FingerRow
    {
        public float[][] joints { get; set; } = Array.Empty<float[]>();
        public float[] axis { get; set; } = Array.Empty<float>();
        public float spread { get; set; }
        public float tip { get; set; }
    }
    private class HandFile { public FingerRow[] fingers { get; set; } = Array.Empty<FingerRow>(); }
    private record Finger(Vector3 Knuckle, Vector3 Middle, Vector3 End, Vector3 Tip, Vector3 Axis, float Spread, float TipRadius);
    private static readonly Finger[] fingers = LoadFingers();

    private static Finger[] LoadFingers()
    {
        HandFile file = JsonSerializer.Deserialize<HandFile>(File.ReadAllText(Assets.PathTo("hands/hand.json")))!;
        Vector3 V(float[] p) => new Vector3(p[0], p[1], p[2]);
        return file.fingers.Select(f => new Finger(V(f.joints[0]), V(f.joints[1]), V(f.joints[2]), V(f.joints[3]), V(f.axis), f.spread, f.tip)).ToArray();
    }

    // ---------------- BENDING ----------------

    // Where a point of the open right hand goes when its finger curls. share: how much of each joint's bend it takes.
    private static Vector3 Bend(Vector3 p, int finger, float curl, Vector3 share)
    {
        if (finger >= NoFinger || share.X <= 0f) return p;
        Finger f = fingers[finger];
        Vector3 bend = (finger == Thumb ? ThumbBend : FingerBend) * share * curl;
        if (bend.Z != 0f) p = f.End + Turn(p - f.End, f.Axis, bend.Z);
        if (bend.Y != 0f) p = f.Middle + Turn(p - f.Middle, f.Axis, bend.Y);
        p = f.Knuckle + Turn(p - f.Knuckle, f.Axis, bend.X);
        return f.Knuckle + Turn(p - f.Knuckle, Vector3.UnitY, -f.Spread * share.X * curl);    // curled fingers close up
    }

    // v turned around a unit axis (Rodrigues' formula).
    private static Vector3 Turn(Vector3 v, Vector3 axis, float angle)
    {
        (float sin, float cos) = MathF.SinCos(angle);
        return v * cos + Vector3.Cross(axis, v) * sin + axis * (Vector3.Dot(axis, v) * (1f - cos));
    }

    // The point of a curled fingertip that touches things: half on the pad, half on the end. side: +1 right hand, -1 left.
    public static Vector3 Touch(float side, int finger, float curl)
    {
        Finger f = fingers[finger];
        Vector3 along = Vector3.Normalize(f.Tip - f.End);
        Vector3 pad = finger == Thumb ? Vector3.Cross(f.Axis, along) : Vector3.Normalize(along + Vector3.Cross(f.Axis, along));
        Vector3 p = Bend(f.Tip + pad * f.TipRadius, finger, curl, Vector3.One);
        return new Vector3(p.X * side, p.Y, p.Z);
    }

    // ---------------- THE MODELS ----------------

    // One model with its corners as they are on the open hand, and what each corner needs to bend.
    private class Part
    {
        public Model Model;
        public Vector3[] Rest = Array.Empty<Vector3>();
        public (int A, int B, float PullB, Vector3 Share)[] Pull = Array.Empty<(int, int, float, Vector3)>();
        public ushort[] Triangles = Array.Empty<ushort>();
        public Vector3[] Corners = Array.Empty<Vector3>(), Normals = Array.Empty<Vector3>();
    }

    private readonly float side;
    private readonly Part skin, nails;
    private readonly float[] bentTo = { -1f, -1f, -1f, -1f, -1f };

    public HandModel(float side, Shader shader)
    {
        this.side = side;
        skin = Load("hand.glb", shader);
        nails = Load("nails.glb", shader);
        BendTo(new float[] { 0.35f, 0.4f, 0.45f, 0.5f, 0.3f });    // the first bend is slow: take it here, not when a hand first appears
    }

    public void Unload()
    {
        Raylib.UnloadModel(skin.Model);
        Raylib.UnloadModel(nails.Model);
    }

    private Part Load(string file, Shader shader)
    {
        Part part = new Part { Model = Raylib.LoadModel(Assets.PathTo(Path.Combine("hands", file))) };
        for (int i = 0; i < part.Model.MaterialCount; i++) Raylib.SetMaterialShader(ref part.Model, i, ref shader);
        Mesh mesh = part.Model.MeshesAsSpan()[0];
        int count = mesh.VertexCount;
        part.Rest = mesh.VerticesAs<Vector3>().ToArray();
        part.Corners = new Vector3[count];
        part.Normals = new Vector3[count];
        part.Pull = new (int, int, float, Vector3)[count];
        Span<Color> colors = mesh.ColorsAs<Color>();
        Span<Vector2> spots = mesh.TexCoordsAs<Vector2>();
        for (int i = 0; i < count; i++)
        {
            Color c = colors[i];
            part.Pull[i] = (c.R / 8, c.R % 8, spots[i].X, new Vector3(c.G, c.B, c.A) / 255f);
        }
        // The shader wants how much each corner is on the palm side, where the file had what was just read
        Span<Vector3> facing = mesh.NormalsAs<Vector3>();
        for (int i = 0; i < count; i++)
        {
            float palm = Math.Clamp((0.15f - facing[i].Y) / 0.7f, 0f, 1f) * Math.Clamp((part.Rest[i].Z + 0.6f) / 0.8f, 0f, 1f);
            spots[i].X = palm * palm * (3f - 2f * palm);
        }
        Raylib.UpdateMeshBuffer<Vector2>(mesh, 1, spots, 0);    // 1: raylib's place for texture spots
        // The left hand is a mirror image, so its triangles go the other way round
        Span<ushort> triangles = mesh.IndicesAs<ushort>();
        if (side < 0f)
        {
            for (int t = 0; t < triangles.Length; t += 3) (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
            Raylib.UpdateMeshBuffer<ushort>(mesh, 6, triangles, 0);    // 6: raylib's place for the triangle list
        }
        part.Triangles = triangles.ToArray();
        return part;
    }

    // Bends both parts to these curls (index, middle, ring, pinky, thumb), if they changed since last time.
    private void BendTo(float[] curls)
    {
        bool same = true;
        for (int i = 0; i < curls.Length; i++) same &= MathF.Abs(curls[i] - bentTo[i]) < 0.0005f;
        if (same) return;
        Array.Copy(curls, bentTo, curls.Length);
        BendPart(skin, curls);
        BendPart(nails, curls);
    }

    private void BendPart(Part part, float[] curls)
    {
        for (int i = 0; i < part.Rest.Length; i++)
        {
            (int a, int b, float pullB, Vector3 share) = part.Pull[i];
            Vector3 p = Bend(part.Rest[i], a, a < NoFinger ? curls[a] : 0f, share);
            if (b < NoFinger) p = Vector3.Lerp(p, Bend(part.Rest[i], b, curls[b], share), pullB);    // the web between two fingers goes with both
            part.Corners[i] = new Vector3(p.X * side, p.Y, p.Z);
        }

        // Smooth directions from the bent triangles themselves, so the light is right on the bends
        Array.Clear(part.Normals);
        for (int t = 0; t < part.Triangles.Length; t += 3)
        {
            int a = part.Triangles[t], b = part.Triangles[t + 1], c = part.Triangles[t + 2];
            Vector3 n = Vector3.Cross(part.Corners[b] - part.Corners[a], part.Corners[c] - part.Corners[a]);
            part.Normals[a] += n; part.Normals[b] += n; part.Normals[c] += n;
        }
        for (int i = 0; i < part.Normals.Length; i++) part.Normals[i] = Vector3.Normalize(part.Normals[i]);

        Mesh mesh = part.Model.MeshesAsSpan()[0];
        Raylib.UpdateMeshBuffer<Vector3>(mesh, 0, part.Corners, 0);    // 0: raylib's place for corners
        Raylib.UpdateMeshBuffer<Vector3>(mesh, 2, part.Normals, 0);    // 2: and for directions
    }

    // ---------------- DRAW ----------------

    // The hand with its wrist at a spot in the room. The caller sets the material and the fade.
    public void DrawSkin(float[] curls, Vector3 wrist, Quaternion turn, float scale, Color color)
    {
        BendTo(curls);
        UnitShapes.ModelTurned(skin.Model, wrist, turn, color, scale);
    }

    // Its nails, after DrawSkin has bent them.
    public void DrawNails(Vector3 wrist, Quaternion turn, float scale, Color color) =>
        UnitShapes.ModelTurned(nails.Model, wrist, turn, color, scale);
}
