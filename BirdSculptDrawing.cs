using System.Numerics;
using System.Text.Json;
using Raylib_cs;

// Loads the storybook birds' models (resources/birds) and draws a BirdSculpt posed by a BirbMotion.
// The movements are the part birds' own: BirbAnimator.PartMotion turns a few stand-in parts that only mark joints.
// Draws with its own shader pair, bird.vs (bends the neck) and hologram.fs (built with STORYBOOK: flat light and colors).
public static class BirdSculptDrawing
{
    public static bool Enabled = true;    // Tab panel, Hologram, "Storybook birds": off shows the old part birds, to compare

    private const string Folder = "birds";
    private const float OpenAt = 14f;          // degrees of wing spread where the folded wing is swapped for the open one
    private const float FullSpread = 80f;      // the spread an open wing is modeled at
    private const float WingTilt = 13f;        // degrees an open wing's front edge is tipped down
    private const int LeaveOutFronts = 0, LeaveOutBacks = 1;    // rlgl's numbers for SetCullFace (Raylib-cs has no names for them)

    private static readonly Color EyeBlack = new Color(20, 16, 20, 255);
    private static readonly Color RingBlue = new Color(120, 140, 150, 255);
    private static readonly Vector3 GlintAt = Vector3.Normalize(new Vector3(0.66f, 0.42f, 0.46f));    // out, up and forward

    // Where one model's loose parts go, in birb units; read from its .json (written with the models)
    private class Spots
    {
        public float[] Eye { get; set; } = new float[3];
        public float EyeSize { get; set; }
        public float[] EyeOut { get; set; } = new float[3];     // which way the skin around the eye faces
        public bool EyeRing { get; set; }                       // a thin blue ring of bare skin (doves)
        public float[] Neck { get; set; } = new float[3];       // what the head turns around
        public float[] Shoulder { get; set; } = new float[3];   // what an open wing turns around
    }

    // One bird's models, and the joints its parts turn around
    private class Sculpted
    {
        public Model Torso, Beak, WingFolded, Tail;
        public Model? WingOpen;    // its own, or null to share wing_open
        public Vector3 Eye, EyeOut, Shoulder;
        public float EyeSize;
        public bool EyeRing;
        public BirbPart Head = null!;
    }

    // Joints every model shares (they are only data for PartMotion; nothing draws them)
    private static readonly BirbPart body = Joint(PartRole.Body, new Vector3(0f, -0.72f, 0f));
    private static readonly BirbPart tail = Joint(PartRole.Tail, new Vector3(0f, 0.02f, -0.82f));
    private static readonly BirbPart leftLeg = Joint(PartRole.Leg, new Vector3(0.23f, -0.45f, -0.05f));
    private static readonly BirbPart rightLeg = Joint(PartRole.Leg, new Vector3(-0.23f, -0.45f, -0.05f));

    private static readonly Dictionary<string, Sculpted> birds = new();
    private static Model ball, eyeball, wingOpen, leg;    // eyeball: the ball again with finer sides, round even up close
    private static float feet;    // how far below the origin the feet reach
    private static bool loaded;

    private static Shader shader;
    private static int locMain, locMark, locPale, locCap, locVent, locNeck, locAxis, locAngle, locMove, locEye, locEyeShine;

    // A bird with a file missing is left out, and Shows then says no, so its part bird is drawn instead.
    public static void Load(Shader birdShader)
    {
        if (!HasParts("the storybook birds", "ball", "wing_open", "leg")) return;

        shader = birdShader;
        locMain = Raylib.GetShaderLocation(shader, "birdMain");
        locMark = Raylib.GetShaderLocation(shader, "birdMark");
        locPale = Raylib.GetShaderLocation(shader, "birdPale");
        locCap = Raylib.GetShaderLocation(shader, "birdCap");
        locVent = Raylib.GetShaderLocation(shader, "birdVent");
        locNeck = Raylib.GetShaderLocation(shader, "neck");
        locAxis = Raylib.GetShaderLocation(shader, "headAxis");
        locAngle = Raylib.GetShaderLocation(shader, "headAngle");
        locMove = Raylib.GetShaderLocation(shader, "headMove");
        locEye = Raylib.GetShaderLocation(shader, "eye");
        locEyeShine = Raylib.GetShaderLocation(shader, "eyeShine");

        ball = LoadPart("ball");
        eyeball = Raylib.LoadModelFromMesh(Raylib.GenMeshSphere(1f, 20, 28));
        Raylib.SetMaterialShader(ref eyeball, 0, ref shader);
        wingOpen = LoadPart("wing_open");
        leg = LoadPart("leg");
        feet = Raylib.GetModelBoundingBox(leg).Min.Y;

        foreach (string file in Directory.GetFiles(Assets.PathTo(Folder), "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!HasParts($"the storybook {name}", name + "_torso", name + "_beak", name + "_wing_folded", name + "_tail")) continue;
            Spots spots = JsonSerializer.Deserialize<Spots>(File.ReadAllText(file)) ?? new Spots();
            birds[name] = new Sculpted
            {
                Torso = LoadPart(name + "_torso"), Beak = LoadPart(name + "_beak"),
                WingFolded = LoadPart(name + "_wing_folded"), Tail = LoadPart(name + "_tail"),
                WingOpen = HasPart(name + "_wing_open") ? LoadPart(name + "_wing_open") : null,
                Eye = At(spots.Eye), EyeOut = At(spots.EyeOut), Shoulder = At(spots.Shoulder), EyeSize = spots.EyeSize, EyeRing = spots.EyeRing,
                Head = Joint(PartRole.Head, At(spots.Neck)),
            };
        }
        loaded = true;
    }

    public static void Unload()
    {
        if (!loaded) return;
        foreach (Sculpted b in birds.Values)
        {
            foreach (Model part in new[] { b.Torso, b.Beak, b.WingFolded, b.Tail }) Raylib.UnloadModel(part);
            if (b.WingOpen is Model open) Raylib.UnloadModel(open);
        }
        birds.Clear();
        foreach (Model part in new[] { ball, eyeball, wingOpen, leg }) Raylib.UnloadModel(part);
        loaded = false;
    }

    // Whether this shape is drawn as its storybook bird right now.
    public static bool Shows(BirbShape shape) => Enabled && shape.Sculpt != null && birds.ContainsKey(shape.Sculpt.Model);

    // placeBird: birb units into the scene, as BirbBuilder places the part birds. bottom: how low the part bird's feet
    // reach, so both stand on the same ground. tint is multiplied onto every color (plumage and the selection highlight).
    public static void Draw(BirdSculpt look, Matrix4x4 placeBird, float bottom, Color tint, BirbMotion motion)
    {
        Sculpted b = birds[look.Model];
        Matrix4x4 place = Then(Raymath.MatrixTranslate(0f, bottom - feet, 0f), placeBird);
        Matrix4x4 onBody = Then(BirbAnimator.PartMotion(body, motion), place);
        Matrix4x4 onHead = Then(BirbAnimator.PartMotion(b.Head, motion), onBody);

        BendNeck(b.Head.Offset, motion);
        SetColors(look.Main, look.Mark, look.Pale, look.Cap, look.Vent);
        DrawPart(b.Torso, onBody, tint);
        BendNeck(b.Head.Offset, default);    // every other part is moved whole

        SetColors(look.Beak);
        DrawPart(b.Beak, onHead, tint);
        DrawEye(look, b, 1f, onHead, tint, motion.EyeClose);
        DrawEye(look, b, -1f, onHead, tint, motion.EyeClose);

        SetColors(look.Wing, look.WingDark, look.Wing, look.WingTint, look.WingEdge);
        DrawPart(b.Tail, Then(BirbAnimator.PartMotion(tail, motion), onBody), tint);
        DrawWing(b, 1f, onBody, tint, motion.WingSpread + motion.WingStretch, motion.WingFlap);    // a stretch reaches out the left one only
        DrawWing(b, -1f, onBody, tint, motion.WingSpread, motion.WingFlap);

        SetColors(look.Leg);
        DrawPart(leg, Then(BirbAnimator.PartMotion(leftLeg, motion), place), tint);
        DrawPart(leg, Then(Then(Mirror(-1f), BirbAnimator.PartMotion(rightLeg, motion)), place), tint);
    }

    // side: 1 for the left, -1 for the right
    private static void DrawWing(Sculpted b, float side, Matrix4x4 onBody, Color tint, float spread, float flap)
    {
        if (spread < OpenAt)
        {
            DrawPart(b.WingFolded, Then(Mirror(side), onBody), tint);
            return;
        }

        // The open wing grows out from the shoulder as it unfolds, swinging from along the body to straight out
        float open = MathF.Min(1f, spread / FullSpread);
        Matrix4x4 m = Raymath.MatrixScale(0.45f + 0.55f * open, 1f, 0.75f + 0.25f * open);
        m = Then(m, Raymath.MatrixRotateX(WingTilt * Raylib.DEG2RAD));
        m = Then(m, Raymath.MatrixRotateZ(flap * Raylib.DEG2RAD));
        m = Then(m, Raymath.MatrixRotateY((1f - open) * 90f * Raylib.DEG2RAD));
        m = Then(m, Raymath.MatrixTranslate(b.Shoulder.X, b.Shoulder.Y, b.Shoulder.Z));
        Rlgl.DisableBackfaceCulling();    // it is thin and seen from both sides
        DrawPart(b.WingOpen ?? wingOpen, Then(Then(m, Mirror(side)), onBody), tint);
        Rlgl.EnableBackfaceCulling();
    }

    // An eye is one ball. hologram.fs paints the lids over it as far as they are shut, and the shine on what shows of it.
    private static void DrawEye(BirdSculpt look, Sculpted b, float side, Matrix4x4 onHead, Color tint, float close)
    {
        Color lid = look.Lid ?? look.Main;
        if (b.EyeRing) DrawEyeRing(b, side, onHead, tint, Raylib.ColorLerp(RingBlue, lid, close));    // the ring goes with the open eye

        // The glint's spot on the ball, turned the way the head is
        Matrix4x4 turn = Then(Mirror(side), onHead);
        Vector3 shine = Raymath.Vector3Transform(b.Eye + GlintAt, turn) - Raymath.Vector3Transform(b.Eye, turn);
        Raylib.SetShaderValue(shader, locEyeShine, Vector3.Normalize(shine), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locEye, new Vector2(1f, Math.Clamp(close, 0f, 1f)), ShaderUniformDataType.Vec2);
        SetColors(EyeBlack, lid, EyeBlack);
        DrawPart(eyeball, Then(Then(Raymath.MatrixScale(b.EyeSize, b.EyeSize, b.EyeSize), Raymath.MatrixTranslate(b.Eye.X * side, b.Eye.Y, b.Eye.Z)), onHead), tint);
        Raylib.SetShaderValue(shader, locEye, Vector2.Zero, ShaderUniformDataType.Vec2);
    }

    // A thin disc lying on the skin, just wider than the part of the eye that shows.
    private static void DrawEyeRing(Sculpted b, float side, Matrix4x4 onHead, Color tint, Color color)
    {
        const float Wide = 0.94f, Thick = 0.20f, Out = 0.62f;    // in eye sizes; Out is from the eye's middle to the skin
        SetColors(color);
        DrawPart(ball, Then(Then(LieOn(b, b.EyeOut, Out, Wide, Thick), Mirror(side)), onHead), tint);
    }

    // Flattens the ball into a disc on the eye, facing outward; the measurements are in eye sizes.
    private static Matrix4x4 LieOn(Sculpted b, Vector3 outward, float away, float wide, float thick)
    {
        Vector3 along = Vector3.Normalize(Vector3.Cross(outward, Vector3.UnitY));
        Vector3 up = Vector3.Cross(along, outward);
        Vector3 at = b.Eye + outward * b.EyeSize * away;
        Vector3 x = outward * b.EyeSize * thick, y = up * b.EyeSize * wide, z = along * b.EyeSize * wide;

        // Raylib's matrices keep each axis in a column
        return new Matrix4x4(x.X, y.X, z.X, at.X, x.Y, y.Y, z.Y, at.Y, x.Z, y.Z, z.Z, at.Z, 0f, 0f, 0f, 1f);
    }

    // Tells bird.vs how the head is turned and moved: the same turn BirbAnimator.PartMotion gives a head part
    // (pitch, then tilt, then yaw), as one angle around one line.
    private static void BendNeck(Vector3 neck, BirbMotion m)
    {
        Quaternion turn = Quaternion.Concatenate(
            Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, m.HeadPitch * Raylib.DEG2RAD),
                                   Quaternion.CreateFromAxisAngle(Vector3.UnitZ, m.HeadTilt * Raylib.DEG2RAD)),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, m.HeadYaw * Raylib.DEG2RAD));
        if (turn.W < 0f) turn = -turn;    // the short way around
        Vector3 axis = new Vector3(turn.X, turn.Y, turn.Z);
        float length = axis.Length();

        Raylib.SetShaderValue(shader, locNeck, neck, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locAxis, length > 0.0001f ? axis / length : Vector3.UnitY, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locAngle, 2f * MathF.Atan2(length, turn.W), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(shader, locMove, new Vector3(0f, 0f, m.HeadForward), ShaderUniformDataType.Vec3);
    }

    // The colors the next part's masks pick from. A zone without a color of its own disappears into the one around it.
    private static void SetColors(Color main, Color mark, Color pale, Color? cap = null, Color? vent = null)
    {
        Raylib.SetShaderValue(shader, locCap, ToVector(cap ?? main), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locVent, ToVector(vent ?? pale), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locMain, ToVector(main), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locMark, ToVector(mark), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locPale, ToVector(pale), ShaderUniformDataType.Vec3);
    }

    private static void SetColors(Color only) => SetColors(only, only, only);

    // Only a part's outside is drawn: the inside of a closed part never shows. A mirrored part has its faces turned the
    // other way, so there the other side is left out.
    private static void DrawPart(Model model, Matrix4x4 transform, Color tint)
    {
        bool mirrored = transform.GetDeterminant() < 0f;
        model.Transform = transform;
        if (mirrored) Rlgl.SetCullFace(LeaveOutFronts);
        Raylib.DrawModel(model, Vector3.Zero, 1f, tint);
        if (mirrored) Rlgl.SetCullFace(LeaveOutBacks);
        DrawStats.CountModel();
    }

    private static bool HasPart(string name) => File.Exists(Assets.PathTo($"{Folder}/{name}.glb"));

    // False, with a line in the log, when any of these models is missing.
    private static bool HasParts(string what, params string[] names)
    {
        string? missing = names.FirstOrDefault(name => !HasPart(name));
        if (missing != null) EventLog.Add($"{missing}.glb is missing from resources/{Folder}; {what} can't be drawn, so the old part birds are used.");
        return missing == null;
    }

    private static Model LoadPart(string name)
    {
        Model model = Raylib.LoadModel(Assets.PathTo($"{Folder}/{name}.glb"));
        for (int i = 0; i < model.MaterialCount; i++) Raylib.SetMaterialShader(ref model, i, ref shader);
        return model;
    }

    private static BirbPart Joint(PartRole role, Vector3 at) => new BirbPart(role.ToString(), "", at, Vector3.One, Vector3.Zero, Color.White) { Role = role };
    private static Matrix4x4 Mirror(float side) => Raymath.MatrixScale(side, 1f, 1f);
    private static Matrix4x4 Then(Matrix4x4 first, Matrix4x4 second) => Raymath.MatrixMultiply(first, second);
    private static Vector3 At(float[] p) => new Vector3(p[0], p[1], p[2]);
    private static Vector3 ToVector(Color c) => new Vector3(c.R, c.G, c.B) / 255f;
}
