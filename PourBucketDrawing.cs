using System.Numerics;
using Raylib_cs;

// Draws the seed bucket that hangs over the garden while you pour (Pouring), as part of WorldDrawer: a see-through
// hologram pail (owner's pick, look A, 2026-12-23) with its seed inside. The parts are Blender models in resources/bucket
// (tools/blender/make_bucket.py) in the same shape as the bucket on the seed panel (BucketShape), modeled around the lip, the point the bucket tips about and the seed falls from.
//  - the seed: a plain filling, a band per layer of seed (SeedBucket), with loose grains on top and against the wall. The
//    grains join the seed piles' batches (AddBucketSeed, called by DrawFood) and look like the seed they are;
//  - the pail, its handle and grip: see-through, so drawn last and without hiding each other.
// The drop line and the ring where the seed lands are in WorldDrawer.DrawPourBucket. Nothing in here changes the bucket.
public partial class WorldDrawer
{
    private const string BucketFolder = "bucket";
    private const float FullTip = 105f * Raylib.DEG2RAD;       // how far it leans at full tip

    // THE GLASS: a pale teal, and how solid each part is (0 to 1)
    private static readonly Color BucketGlass = new Color(200, 245, 240, 255);
    private const float ShellAlpha = 0.22f, HandleAlpha = 0.67f, GripAlpha = 0.75f, RimAlpha = 0.6f;
    private const float HandleRest = 0.86f;                    // how far out the handle hangs, resting in front of the wall (radians)
    private const float HandleMost = 1.75f;                    // and the furthest it swings out as the bucket tips

    // WHERE THINGS ARE, from the lip (box units; the same numbers as resources/bucket/bucket.json)
    private static readonly Vector3 BucketHinge = new Vector3(Pouring.BucketRadius, -0.1417f, 0f);
    private const float LugTurn = 0.6109f;                                    // the handle's hinge line, turned from the screen's left to right
    private const float BucketFloor = -0.70f, BucketBrim = -0.03f;            // the seed's height when empty and when full
    private const float InsideBottom = 0.2826f, InsideTop = 0.3544f;           // the inside's radius at its floor and at its mouth

    // THE SEED INSIDE
    private const int TopGrains = 130, WallGrains = 210;       // on the surface, and against the wall of a full bucket
    private const float FillingShare = 0.9f;                   // the filling's width, so the grains by the wall stand in front of it
    private const int FillingTapers = 5;                       // its models, each 1/20 narrower at the foot than the one before
    private const float FillingShade = 0.82f;                  // and it's a little darker than they are
    private const float MoundHeight = 0.28f;                   // how much the surface bulges
    private const int BucketGrains = -5670;                    // stands in for a layer's number, so each grain always gets the same spot

    private Model bucketShell, bucketRim, bucketHandle, bucketGrip, bucketSurface;
    private readonly Model[] bucketFillings = new Model[FillingTapers];

    private void LoadBucket()
    {
        bucketShell = LoadBucketPart("shell");
        bucketRim = LoadBucketPart("rim");
        bucketHandle = LoadBucketPart("handle");
        bucketGrip = LoadBucketPart("grip");
        for (int i = 0; i < FillingTapers; i++) bucketFillings[i] = LoadBucketPart($"seed_body_{i}");
        bucketSurface = LoadBucketPart("seed_top");
    }

    // One part with the hologram shader. A missing file leaves that part out and says so in the log.
    private Model LoadBucketPart(string name)
    {
        string file = Assets.PathTo(Path.Combine(BucketFolder, name + ".glb"));
        if (!File.Exists(file))
        {
            EventLog.Add($"Bucket part {name}.glb is missing from resources/{BucketFolder}.");
            return default;
        }
        Model model = Raylib.LoadModel(file);
        for (int i = 0; i < model.MaterialCount; i++) Raylib.SetMaterialShader(ref model, i, ref holoShader);
        return model;
    }

    private void UnloadBucket()
    {
        foreach (Model part in bucketFillings.Concat(new[] { bucketShell, bucketRim, bucketHandle, bucketGrip, bucketSurface }))
        {
            if (part.MeshCount > 0) Raylib.UnloadModel(part);
        }
    }

    // The inside's radius at a height below the lip.
    private static float InsideRadius(float y) => float.Lerp(InsideBottom, InsideTop, (y - BucketFloor) / -BucketFloor);

    // The height, from the lip, that this much seed comes up to.
    private static float SeedLevel(float amount) => float.Lerp(BucketFloor, BucketBrim, Math.Clamp(amount / SeedBucket.Capacity, 0f, 1f));

    // Where the lip is in the scene. It stays put while the bucket swings around it, toward screen left.
    private static Vector3 BucketLip(Pouring pour, ViewWindow view) => view.BoxToScene(new Vector3(pour.Spot.X, pour.Lip, pour.Spot.Z));

    // Adds the loose grains to the seed batches: some on the surface, some against the wall. A grain by the wall has its
    // own fixed height and is there only while the seed reaches it, so the rest hold still as the level sinks.
    private void AddBucketSeed(ViewWindow view)
    {
        Pouring pour = GameEngine.Instance.Pour;
        SeedBucket bucket = GameEngine.Instance.Bucket.Bucket;
        float total = bucket.Total;
        if (pour.Shown < 0.02f || total < 0.01f * SeedBucket.Capacity) return;

        Vector3 lip = BucketLip(pour, view);
        Quaternion lean = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, pour.Tip * FullTip);
        float level = SeedLevel(total);
        float across = InsideRadius(level);

        for (int g = 0; g < TopGrains; g++)
        {
            SeedInfo info = Seeds.Get(bucket.SeedAt(total, Roll(g, 1)));
            float out01 = MathF.Sqrt(Roll(g, 2)) * 0.86f, angle = Roll(g, 3) * MathF.Tau;
            float mound = MoundHeight * 0.185f * (1f - out01 * out01);
            Vector3 spot = new Vector3(Pouring.BucketRadius + MathF.Cos(angle) * out01 * across, level + mound + info.Grain.Size.Y * 0.3f, MathF.Sin(angle) * out01 * across);
            Vector3 tiltAxis = new Vector3(MathF.Cos(Roll(g, 5) * MathF.Tau), 0f, MathF.Sin(Roll(g, 5) * MathF.Tau));
            Quaternion turn = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, Roll(g, 4) * MathF.Tau),
                                                     Quaternion.CreateFromAxisAngle(tiltAxis, Roll(g, 6) * HeapTilt));
            Add(info, spot, turn, g);
        }

        for (int g = TopGrains; g < TopGrains + WallGrains; g++)
        {
            float amount = Roll(g, 1) * SeedBucket.Capacity;
            if (amount > total) continue;
            SeedInfo info = Seeds.Get(bucket.SeedAt(amount, Roll(g, 2)));
            float y = MathF.Max(SeedLevel(amount), BucketFloor + 0.02f), angle = Roll(g, 3) * MathF.Tau;
            float reach = InsideRadius(y) - info.Grain.Size.Y * 0.5f - 0.005f;
            // Lying flat against the wall, any way round
            Quaternion turn = Quaternion.Concatenate(Quaternion.Concatenate(
                Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, Roll(g, 4) * MathF.Tau)),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, -angle));
            Add(info, new Vector3(Pouring.BucketRadius + MathF.Cos(angle) * reach, y, MathF.Sin(angle) * reach), turn, g);
        }

        static float Roll(int g, int purpose) => Rng.Fixed(BucketGrains, g, purpose);

        // One grain at a spot from the lip, leaning with the bucket. Grains can't be see-through, so they grow in instead.
        void Add(SeedInfo info, Vector3 spot, Quaternion turn, int g) =>
            AddSceneGrain(info.Grain.Shape(Roll(g, 8)), lip + Vector3.Transform(spot, lean), Quaternion.Concatenate(turn, lean),
                          info.Grain.Size * pour.Shown, Shade(ToFloats(info.Color), Roll(g, 7)));
    }

    // The filling, then the pail over it. shown: 0 to 1, how far it has faded in.
    private void DrawBucket(Pouring pour, SeedBucket bucket, ViewWindow view, float shown)
    {
        Vector3 lip = BucketLip(pour, view);
        float angle = pour.Tip * FullTip;
        Quaternion lean = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        Vector3 At(Vector3 fromLip) => lip + Vector3.Transform(fromLip, lean);

        float total = bucket.Total;
        if (total >= 0.01f * SeedBucket.Capacity)
        {
            foreach ((float from, float to, Color color) in bucket.Bands())
            {
                float bottom = SeedLevel(from), top = SeedLevel(to);
                float radius = InsideRadius(top) * FillingShare;
                int taper = Math.Clamp((int)MathF.Round((1f - InsideRadius(bottom) / InsideRadius(top)) * 20f), 0, FillingTapers - 1);
                Part(bucketFillings[taper], At(new Vector3(Pouring.BucketRadius, bottom, 0f)), lean, new Vector3(radius, top - bottom, radius), Filling(color));
            }
            float level = SeedLevel(total), across = InsideRadius(level) - 0.006f;
            Part(bucketSurface, At(new Vector3(Pouring.BucketRadius, level, 0f)), lean, new Vector3(across, MoundHeight, across), Filling(bucket.NextColor()));
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();    // see-through parts don't hide each other
        // The handle hangs straight down as far as the wall lets it, so it swings out as the bucket tips
        float hang = Math.Clamp(MathF.Atan2(MathF.Sin(LugTurn) * MathF.Sin(angle), MathF.Cos(angle)), HandleRest, HandleMost);
        Quaternion swing = Quaternion.Concatenate(Quaternion.Concatenate(
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, -hang),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, -LugTurn)), lean);
        Part(bucketHandle, At(BucketHinge), swing, Vector3.One, Glass(HandleAlpha));
        Part(bucketGrip, At(BucketHinge), swing, Vector3.One, Glass(GripAlpha));
        Part(bucketShell, lip, lean, Vector3.One, Glass(ShellAlpha));
        Part(bucketRim, lip, lean, Vector3.One, Glass(RimAlpha));
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();

        Color Glass(float alpha) => new Color(BucketGlass.R, BucketGlass.G, BucketGlass.B, (byte)(255 * alpha * shown));
        Color Filling(Color c) => new Color((byte)(c.R * FillingShade), (byte)(c.G * FillingShade), (byte)(c.B * FillingShade), (byte)(255 * shown));
        static void Part(Model model, Vector3 position, Quaternion turn, Vector3 scale, Color color)
        {
            if (model.MeshCount == 0) return;
            // Raylib wants the turn as an axis and an angle
            Vector3 axis = new Vector3(turn.X, turn.Y, turn.Z);
            float sin = axis.Length();
            axis = sin > 0.0001f ? axis / sin : Vector3.UnitY;
            Raylib.DrawModelEx(model, position, axis, 2f * MathF.Atan2(sin, turn.W) * Raylib.RAD2DEG, scale, color);
            DrawStats.CountModel();
        }
    }
}
