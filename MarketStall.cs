using System.Numerics;
using Raylib_cs;

// The still half of the Gilded Granary: a small market square you can walk all the way around. Four stalls with striped
// awnings stand around a lantern pole, with the counter in the front gap and the deliveries waiting in the back one.
// StoreRenderer owns it and draws what changes (goods, the keeper, the ledger, the signpost); SeedStore holds the layout.
//
// Everything that never moves is built once into a few meshes (StoreMesh). An awning takes the color of the seed it sells
// and is gray over an empty stall, so its colored stripes are a mesh of their own; so are the parts that light up.
//
// The square is open, so you can look at it from behind. Blocks tells the mouse what stands in the way of a click.
public class MarketStall
{
    // COLORS
    private static readonly Color WoodLight = new Color(138, 94, 58, 255);
    private static readonly Color WoodDark = new Color(104, 68, 40, 255);
    private static readonly Color WoodTrim = new Color(78, 50, 30, 255);
    private static readonly Color Steel = new Color(84, 90, 98, 255);
    private static readonly Color SteelLight = new Color(150, 156, 166, 255);
    private static readonly Color Slot = new Color(8, 12, 28, 255);
    private static readonly Color Burlap = new Color(176, 150, 108, 255);
    private static readonly Color Cuff = new Color(196, 172, 130, 255);         // the paler inside of a sack, rolled out
    private static readonly Color Joint = new Color(46, 41, 35, 255);           // between the paving stones
    private static readonly Color Stone = new Color(86, 78, 68, 255), StoneWarm = new Color(112, 97, 76, 255);
    private static readonly Color Cream = new Color(148, 134, 106, 255);        // the awnings' pale stripes: dark on paper, as the sun side glows
    private static readonly Color EmptyStripe = new Color(80, 71, 57, 255);     // the other stripes over a stall with nothing to sell
    private static readonly Color Flag = new Color(168, 52, 40, 255), FlagPale = new Color(164, 150, 120, 255);
    private static readonly Color Card = new Color(214, 198, 160, 255);
    private static readonly Color CardInk = new Color(44, 28, 18, 255);
    private static readonly Color BulbOff = new Color(150, 140, 116, 255), BulbOn = new Color(255, 186, 92, 255);
    private static readonly Color LampOff = new Color(196, 198, 194, 255), LampOn = new Color(255, 200, 120, 255);
    private const float BrightestStripe = 88f;    // a seed's color is brought down to this brightness (0 to 255) on its awning

    // STALLS (store units; the steps the goods stand on are SeedStore.Steps)
    private const float StallWidth = 0.86f, PostSide = 0.45f, BackPost = 0.86f, FrontPost = 1.56f;
    private const float RidgeRadius = 0.8f, Ridge = 1.88f, EaveRadius = 1.64f, Eave = 1.54f;    // the awning's high and low edges
    private const int Stripes = 9;
    private const float StripeWidth = 0.108f;
    private const float PoleTop = 2.08f;
    private const float PavingReach = 3.1f;       // past the cube's corners, into the fog

    // The lantern on the pole; its light is the store's lamp (StoreRenderer)
    public static readonly Vector3 LampSpot = new Vector3(0f, 1.57f, 0.09f);

    // COUNTER
    private const float CounterWidth = 0.98f, CounterDepth = 0.34f;
    private const float PlateWidth = 0.78f, PlateHeight = 0.3f;
    private static readonly Vector3 PlateSpot = SeedStore.CounterSpot + new Vector3(0f, (SeedStore.CounterTop - 0.04f) / 2f + 0.06f, CounterDepth / 2f + 0.016f);

    // The name boards over the front and back gaps
    private const float SignRadius = 0.96f, SignHeight = 1.47f;

    // THE SACKS: a full sack from the side as (radius, height), then its rolled cuff, over the top and down the inside
    private static readonly Vector2[] SackSide =
    {
        new(0f, 0f), new(0.09f, 0f), new(0.112f, 0.012f), new(0.122f, 0.05f), new(0.126f, 0.11f), new(0.122f, 0.17f), new(0.118f, 0.198f),
    };
    private static readonly Vector2[] SackCuff =
    {
        new(0.118f, 0.196f), new(0.133f, 0.194f), new(0.138f, 0.212f), new(0.136f, 0.234f), new(0.127f, 0.25f), new(0.114f, 0.248f), new(0.108f, 0.232f), new(0.106f, 0.2f),
    };

    // THE BARREL: its staves from the side, then the lip around the open top
    private static readonly Vector2[] BarrelSide = { new(0.172f, 0f), new(0.2f, 0.14f), new(0.207f, 0.25f), new(0.2f, 0.36f), new(0.182f, 0.5f), new(0.166f, 0.5f), new(0.166f, 0.46f) };

    private readonly List<StoreBatch> still = new();    // drawn once each, exactly as built
    private StoreBatch stripes = null!, bulbs = null!, lamp = null!, card = null!, cardFeather = null!, sack = null!;

    public void Load()
    {
        still.Add(BuildPaving());
        still.Add(BuildFrame());
        still.Add(BuildCounterAndGoods());

        StoreMesh colored = new(), glass = new(), lantern = new();
        AddAwning(colored, 0f, i => i % 2 == 0 ? Color.White : null);
        stripes = colored.Finish();
        foreach ((Vector3 from, Vector3 to, float sag, int count) in LightStrings()) AddBulbs(glass, from, to, sag, count);
        bulbs = glass.Finish();
        lantern.Ball(LampSpot, new Vector3(0.06f, 0.075f, 0.06f), Color.White);
        lamp = lantern.Finish();

        // A price card: a cream board with a dark band the feather lies across, so a pale feather shows and never reads as a zero.
        // The feather takes its tier's color; its shaft is dark, and sticks out as a quill.
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f);
        StoreMesh board = new(), feather = new();
        board.Box(Vector3.Zero, new Vector3(0.185f, 0.26f, 0.01f), Card);
        board.Box(new Vector3(0f, 0.07f, 0.004f), new Vector3(0.185f, 0.12f, 0.006f), CardInk);
        board.Box(new Vector3(0f, 0.07f, 0.0125f), new Vector3(0.09f, 0.008f, 0.005f), CardInk, tilt);
        card = board.Finish();
        for (int i = 0; i < 7; i++)    // the vane, in strips that narrow toward both ends
        {
            float along = (i - 3f) * 0.018f;
            feather.Box(new Vector3(0f, 0.07f, 0.007f) + Vector3.Transform(new Vector3(along, 0f, 0f), tilt), new Vector3(0.019f, 0.05f - MathF.Abs(i - 3.4f) * 0.009f, 0.008f), Color.White, tilt);
        }
        feather.Box(new Vector3(0f, 0.07f, 0.007f) + Vector3.Transform(new Vector3(-0.077f, 0f, 0f), tilt), new Vector3(0.03f, 0.008f, 0.006f), Color.White, tilt);
        cardFeather = feather.Finish();

        StoreMesh full = new();
        full.Lathe(Vector3.Zero, SackSide, 32, Burlap, warp: SquareOff);
        full.Lathe(Vector3.Zero, SackCuff, 32, Cuff, warp: SquareOff);
        sack = full.Finish();
    }

    public void Unload()
    {
        foreach (StoreBatch batch in still.Concat([stripes, bulbs, lamp, card, cardFeather, sack])) batch.Unload();
        still.Clear();
    }

    // Letters the boards and price cards. Must be called outside any other BeginTextureMode.
    public static void PrepareLettering(StoreLettering lettering)
    {
        lettering.Prepare("sign", 600, 220, ("The Gilded", 0.27f, 96), ("Granary", 0.73f, 96));
        foreach (SeedType seed in Seeds.Bags)
        {
            foreach (int price in new[] { JarPrice(seed), SackPrice(seed) }) lettering.Prepare($"{price}", 160, 130, ($"{price}", 0.5f, 120));
        }
    }

    private static int JarPrice(SeedType seed) => Seeds.Get(seed).JarPrice;
    private static int SackPrice(SeedType seed) => JarPrice(seed) * ShelfItem.SackPriceInJars;

    // An open sack standing here this frame. shade is multiplied onto its colors: over 1 is lighter.
    public void AddSack(SeedStore store, Vector3 position, float shade, float turn) => sack.Add(store, position, new Vector3(shade), turn);

    // Draws the square and the sacks added. material is the grain shader's; glow sets how much of what's drawn next gives off its own light.
    public void Draw(SeedStore store, Material material, Action<float> glow)
    {
        foreach (StoreBatch batch in still)
        {
            batch.Add(store, Vector3.Zero, Color.White);
            batch.Draw(material);
        }

        for (int slot = 0; slot < SeedStore.SlotAngles.Length; slot++)
        {
            float angle = SeedStore.SlotAngles[slot];
            bool open = slot < store.PageSeeds.Count;
            stripes.Add(store, Vector3.Zero, open ? StripeColor(store.PageSeeds[slot]) : EmptyStripe, angle);
            if (!open) continue;
            Color feather = SeedStore.TierOf(store.PageSeeds[slot])!.Color;
            foreach (Vector3 spot in new[] { SackCard(angle), JarCard(angle) })
            {
                card.Add(store, spot, Color.White, CardTurn(angle));
                cardFeather.Add(store, spot, feather, CardTurn(angle));
            }
        }
        stripes.Draw(material);
        card.Draw(material);
        cardFeather.Draw(material);
        sack.Draw(material);

        glow(store.LampLevel);
        bulbs.Add(store, Vector3.Zero, Palette.Mix(BulbOff, BulbOn, store.LampLevel));
        bulbs.Draw(material);
        lamp.Add(store, Vector3.Zero, Palette.Mix(LampOff, LampOn, store.LampLevel));
        lamp.Draw(material);
        glow(0f);
    }

    // The words on the boards, the counter's plate and the price cards, after the things they're written on.
    public static void DrawLettering(SeedStore store, StoreLettering lettering)
    {
        foreach (float angle in new[] { 0f, MathF.PI }) lettering.Draw(store, "sign", SeedStore.At(angle, SignRadius + 0.019f, SignHeight), angle, 0.52f, 0.19f);
        lettering.Draw(store, StoreLettering.KeeperName, PlateSpot + new Vector3(0f, 0f, 0.016f), 0f, PlateWidth, PlateHeight);
        for (int slot = 0; slot < store.PageSeeds.Count; slot++)
        {
            float angle = SeedStore.SlotAngles[slot];
            float turn = CardTurn(angle);
            Vector3 lift = SeedStore.At(turn, 0.008f, -0.062f);
            lettering.Draw(store, $"{SackPrice(store.PageSeeds[slot])}", SackCard(angle) + lift, turn, 0.18f, 0.146f);
            lettering.Draw(store, $"{JarPrice(store.PageSeeds[slot])}", JarCard(angle) + lift, turn, 0.18f, 0.146f);
        }
    }

    // The sacks' card stands between them at the front; the jars' card hangs on the stall's front post.
    private static Vector3 SackCard(float angle) => SeedStore.At(angle, 1.54f, 0.43f);
    private static Vector3 JarCard(float angle) => SeedStore.At(angle, 1.59f, 1.02f, -PostSide);

    // Cards are turned halfway from the stall toward the front, or the back for the two back stalls, so they read from there too.
    private static float CardTurn(float angle) => MathF.Cos(angle) > 0f ? angle - MathF.Sin(angle) * CardLean : angle + MathF.Sin(angle) * CardLean;
    private const float CardLean = 0.55f;    // radians, times the sine of the stall's angle

    // A seed's color for its awning: stronger than the seed itself, so pale ones stand out from the cream, and never brighter than
    // BrightestStripe, so no awning glares in the sun.
    private static Color StripeColor(SeedType seed)
    {
        const float Stronger = 1.6f;
        Color c = Seeds.Get(seed).Color;
        float bright = c.R * 0.3f + c.G * 0.59f + c.B * 0.11f, k = MathF.Min(1f, BrightestStripe / bright);
        byte Channel(byte from) => (byte)Math.Clamp((bright + (from - bright) * Stronger) * k, 0f, 255f);
        return new Color(Channel(c.R), Channel(c.G), Channel(c.B), (byte)255);
    }

    // ---------------- WHAT HIDES THINGS FROM THE MOUSE ----------------

    private readonly record struct Block(Vector3 Center, Vector3 Size, Quaternion Turn);
    private static readonly Block[] Solid = SolidThings().ToArray();

    // Everything big enough to hide goods: the awnings, the stalls, the counter, the name boards, the barrel and the crate
    private static IEnumerable<Block> SolidThings()
    {
        static Quaternion Facing(float angle) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
        foreach (float a in SeedStore.SlotAngles)
        {
            (Vector3 middle, float length, Quaternion tilt) = Roof(a);
            yield return new Block(middle, new Vector3(Stripes * StripeWidth, 0.02f, length), tilt);
            foreach ((float r, float y, float deep) in SeedStore.Steps) yield return new Block(SeedStore.At(a, r, y / 2f), new Vector3(StallWidth, y, deep), Facing(a));
            float top = SeedStore.Steps[^1].Top + 0.03f;
            yield return new Block(SeedStore.At(a, BackBoards, top / 2f), new Vector3(StallWidth, top, 0.05f), Facing(a));
        }
        yield return new Block(SeedStore.CounterSpot + new Vector3(0f, SeedStore.CounterTop / 2f, 0f), new Vector3(CounterWidth, SeedStore.CounterTop, CounterDepth), Quaternion.Identity);
        foreach (float a in new[] { 0f, MathF.PI }) yield return new Block(SeedStore.At(a, SignRadius, SignHeight), new Vector3(0.62f, 0.22f, 0.03f), Facing(a));
        yield return new Block(SeedStore.BarrelSpot + new Vector3(0f, 0.27f, 0f), new Vector3(0.36f, 0.54f, 0.36f), Quaternion.Identity);
        yield return new Block(SeedStore.CrateSpot + new Vector3(0f, SeedStore.CrateTop / 2f, 0f), new Vector3(0.36f, SeedStore.CrateTop, 0.36f), Facing(SeedStore.CrateAngle));
    }

    // Whether something solid stands on this ray nearer than distance. Both in store space.
    public static bool Blocks(Vector3 from, Vector3 direction, float distance)
    {
        foreach (Block block in Solid)
        {
            Quaternion back = Quaternion.Conjugate(block.Turn);
            Vector3 start = Vector3.Transform(from - block.Center, back), way = Vector3.Transform(direction, back);
            RayCollision hit = Raylib.GetRayCollisionBox(new Ray(start, way), new BoundingBox(-block.Size / 2f, block.Size / 2f));
            if (hit.Hit && hit.Distance < distance) return true;
        }
        return false;
    }

    // ---------------- BUILDING (once, at load) ----------------

    private const float BackBoards = 0.85f;    // how far from the middle a stall's back stands

    // Worn stones in a few warm grays, each a little higher or lower than the next
    private static StoreBatch BuildPaving()
    {
        const float Tile = 0.36f;
        StoreMesh mesh = new();
        mesh.Box(Vector3.Zero, new Vector3(PavingReach * 2f, 0.04f, PavingReach * 2f), Joint);
        int reach = (int)(PavingReach / Tile);
        for (int x = -reach; x <= reach; x++)
        {
            for (int z = -reach; z <= reach; z++)
            {
                float roll = Rng.Fixed(911, x, z), offset = z % 2 == 0 ? 0f : Tile / 2f;
                mesh.Box(new Vector3(x * Tile + offset, 0.022f, z * Tile), new Vector3(Tile - 0.03f, 0.02f + 0.012f * roll, Tile - 0.03f), Palette.Mix(Stone, StoneWarm, roll));
            }
        }
        return mesh.Finish();
    }

    // The four stalls, the pole, the name boards, the flags and the wires the lights hang on
    private static StoreBatch BuildFrame()
    {
        StoreMesh mesh = new();
        foreach (float a in SeedStore.SlotAngles)
        {
            AddSteps(mesh, a);
            AddAwning(mesh, a, i => i % 2 == 0 ? null : Cream);
            foreach (float side in new[] { -PostSide, PostSide })
            {
                mesh.Beam(SeedStore.At(a, BackPost, 0f, side), SeedStore.At(a, BackPost, Ridge - 0.04f, side), 0.025f, WoodTrim);
                mesh.Beam(SeedStore.At(a, FrontPost, 0f, side), SeedStore.At(a, FrontPost, Eave + 0.01f, side), 0.022f, WoodTrim);
            }
        }

        mesh.Cylinder(Vector3.Zero, 0.035f, PoleTop, WoodTrim);
        mesh.Ball(new Vector3(0f, PoleTop + 0.03f, 0f), new Vector3(0.05f), Palette.Brass);
        mesh.Cylinder(LampSpot + new Vector3(0f, 0.05f, 0f), 0.07f, 0.04f, Palette.BrassDark);
        mesh.Cylinder(LampSpot - new Vector3(0f, 0.1f, 0f), 0.05f, 0.03f, Palette.BrassDark);

        foreach (float a in new[] { 0f, MathF.PI })
        {
            foreach (float side in new[] { -0.24f, 0.24f }) mesh.Beam(SeedStore.At(a, SignRadius, 1.55f, side), SeedStore.At(a, SignRadius, 1.72f, side), 0.006f, WoodTrim);
            mesh.Beam(SeedStore.At(a, SignRadius, 1.72f, -0.36f), SeedStore.At(a, SignRadius, 1.72f, 0.36f), 0.018f, WoodDark);
            mesh.Box(SeedStore.At(a, SignRadius, SignHeight), new Vector3(0.62f, 0.22f, 0.02f), WoodTrim, a);
            mesh.Box(SeedStore.At(a, SignRadius + 0.006f, SignHeight), new Vector3(0.58f, 0.185f, 0.02f), Palette.BrassLight, a);
        }

        foreach ((Vector3 from, Vector3 to, float sag, int count) in LightStrings()) AddString(mesh, from, to, sag, count, 0.004f);
        AddFlags(mesh, 315f, 225f);    // over the two sides, never across the counter
        AddFlags(mesh, 45f, 135f);
        return mesh.Finish();
    }

    // The counter with its register and honor box, the barrel, the lure crate, and the deliveries at the back
    private static StoreBatch BuildCounterAndGoods()
    {
        StoreMesh mesh = new();
        AddCounter(mesh);

        Color[] staves = { WoodLight, Palette.Mix(WoodLight, WoodDark, 0.45f), Palette.Mix(WoodLight, WoodDark, 0.2f), Palette.Mix(WoodLight, WoodDark, 0.65f) };
        mesh.Staves(SeedStore.BarrelSpot, BarrelSide, 16, staves);
        foreach ((float y, float r) in new[] { (0.05f, 0.186f), (0.15f, 0.206f), (0.33f, 0.208f), (0.44f, 0.194f) }) mesh.Cylinder(SeedStore.BarrelSpot + new Vector3(0f, y, 0f), r, 0.035f, Steel);

        AddCrate(mesh, SeedStore.CrateSpot, new Vector3(0.36f, SeedStore.CrateTop, 0.36f), SeedStore.CrateAngle);

        // Deliveries: tied shut, so nothing back here looks for sale
        float at = 172f * MathF.PI / 180f;
        Vector3 crate = SeedStore.At(at, 1.16f, 0f);
        AddCrate(mesh, crate, new Vector3(0.38f, 0.28f, 0.32f), at);
        AddTiedSack(mesh, crate + new Vector3(0.02f, 0.27f, 0f), 0.3f, 0.95f);
        AddTiedSack(mesh, SeedStore.At(194f * MathF.PI / 180f, 1.2f, 0f), 0.8f, 1.1f);
        AddTiedSack(mesh, SeedStore.At(190f * MathF.PI / 180f, 1.48f, 0f), 2f, 1f);
        return mesh.Finish();
    }

    // The steps the goods stand on, with plank fronts facing out, and a boarded back for whoever looks from the middle
    private static void AddSteps(StoreMesh mesh, float a)
    {
        for (int row = 0; row < SeedStore.Steps.Length; row++)
        {
            (float r, float y, float deep) = SeedStore.Steps[row];
            mesh.Box(SeedStore.At(a, r, y - 0.02f), new Vector3(StallWidth, 0.04f, deep), WoodLight, a);
            mesh.Box(SeedStore.At(a, r - 0.02f, (y - 0.04f) / 2f), new Vector3(StallWidth - 0.06f, y - 0.04f, deep - 0.06f), row % 2 == 0 ? WoodDark : WoodTrim, a);
        }
        const int Boards = 6;
        float top = SeedStore.Steps[^1].Top;
        for (int i = 0; i < Boards; i++)
        {
            mesh.Box(SeedStore.At(a, BackBoards, top / 2f, (i - (Boards - 1) / 2f) * StallWidth / Boards), new Vector3(StallWidth / Boards - 0.015f, top, 0.03f), i % 2 == 0 ? WoodLight : WoodDark, a);
        }
        mesh.Box(SeedStore.At(a, BackBoards, top + 0.015f), new Vector3(StallWidth, 0.03f, 0.05f), WoodTrim, a);
    }

    // Where a stall's roof is: its middle, its length from ridge to eave, and its tilt
    private static (Vector3 Middle, float Length, Quaternion Tilt) Roof(float a)
    {
        Vector3 back = SeedStore.At(a, RidgeRadius, Ridge), front = SeedStore.At(a, EaveRadius, Eave);
        float slope = MathF.Atan2(Ridge - Eave, EaveRadius - RidgeRadius);
        return ((back + front) / 2f, Vector3.Distance(back, front),
                Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, slope), Quaternion.CreateFromAxisAngle(Vector3.UnitY, a)));
    }

    // The stripes of one awning that have a color (null leaves a stripe out), each with its rounded end hanging off the eave
    private static void AddAwning(StoreMesh mesh, float a, Func<int, Color?> stripe)
    {
        (Vector3 middle, float length, Quaternion tilt) = Roof(a);
        for (int i = 0; i < Stripes; i++)
        {
            if (stripe(i) is not Color color) continue;
            float side = (i - (Stripes - 1) / 2f) * StripeWidth;
            mesh.Box(middle + SeedStore.At(a, 0f, 0f, side), new Vector3(StripeWidth, 0.014f, length), color, tilt);
            mesh.Box(SeedStore.At(a, EaveRadius, Eave - 0.035f, side), new Vector3(StripeWidth, 0.07f, 0.012f), color, a);
            mesh.Beam(SeedStore.At(a, EaveRadius - 0.006f, Eave - 0.07f, side), SeedStore.At(a, EaveRadius + 0.006f, Eave - 0.07f, side), 0.052f, color, 14);
        }
    }

    // The strings of lights: from the pole to every awning's top corners, then down its two sides
    private static IEnumerable<(Vector3 From, Vector3 To, float Sag, int Bulbs)> LightStrings()
    {
        foreach (float a in SeedStore.SlotAngles)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                yield return (new Vector3(0f, PoleTop, 0f), SeedStore.At(a, RidgeRadius, Ridge + 0.02f, side * 0.47f), 0.05f, 8);
                yield return (SeedStore.At(a, RidgeRadius, Ridge + 0.02f, side * 0.49f), SeedStore.At(a, EaveRadius, Eave + 0.02f, side * 0.49f), 0f, 9);
            }
        }
    }

    // The point t (0 to 1) along a string whose middle hangs sag lower than its ends
    private static Vector3 Along(Vector3 from, Vector3 to, float sag, float t) => Vector3.Lerp(from, to, t) - new Vector3(0f, sag * 4f * t * (1f - t), 0f);

    private static void AddString(StoreMesh mesh, Vector3 from, Vector3 to, float sag, int pieces, float thick)
    {
        for (int i = 0; i < pieces; i++) mesh.Beam(Along(from, to, sag, i / (float)pieces), Along(from, to, sag, (i + 1f) / pieces), thick, WoodTrim, 4);
    }

    private static void AddBulbs(StoreMesh mesh, Vector3 from, Vector3 to, float sag, int count)
    {
        for (int i = 0; i < count; i++) mesh.Ball(Along(from, to, sag, (i + 0.5f) / count) - new Vector3(0f, 0.014f, 0f), new Vector3(0.013f, 0.016f, 0.013f), Color.White, 0f, 8, 5);
    }

    // Bunting between the near front posts of two stalls (their angles in degrees)
    private static void AddFlags(StoreMesh mesh, float front, float back)
    {
        const int Pieces = 9;
        const float Sag = 0.1f;
        float toBack = front > 180f ? -PostSide : PostSide;
        Vector3 from = SeedStore.At(front * MathF.PI / 180f, FrontPost, Eave - 0.02f, toBack), to = SeedStore.At(back * MathF.PI / 180f, FrontPost, Eave - 0.02f, -toBack);
        AddString(mesh, from, to, Sag, Pieces, 0.005f);
        for (int i = 1; i < Pieces; i++)
        {
            mesh.Box(Along(from, to, Sag, i / (float)Pieces) - new Vector3(0f, 0.045f, 0f), new Vector3(0.075f, 0.085f, 0.007f), i % 2 == 0 ? FlagPale : Flag, MathF.PI / 2f);
        }
    }

    // A slatted wooden crate standing on 'foot': dark inside, a post at each corner, slats with gaps between, and a planked lid
    private static void AddCrate(StoreMesh mesh, Vector3 foot, Vector3 size, float turn)
    {
        const float Thick = 0.022f, Lid = 0.025f;
        const int Slats = 4;
        Quaternion q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        void Part(Vector3 middle, Vector3 part, Color color) => mesh.Box(foot + Vector3.Transform(middle, q), part, color, turn);

        float tall = size.Y - Lid, each = tall / Slats;
        Part(new Vector3(0f, tall / 2f, 0f), new Vector3(size.X - Thick * 4f, tall, size.Z - Thick * 4f), WoodTrim);
        foreach (float x in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1f, 1f }) Part(new Vector3(x * (size.X / 2f - 0.035f), tall / 2f, z * (size.Z / 2f - 0.035f)), new Vector3(0.05f, tall, 0.05f), WoodDark);
        }
        for (int i = 0; i < Slats; i++)
        {
            float y = each * (i + 0.5f);
            Color color = i % 2 == 0 ? WoodLight : Palette.Mix(WoodLight, WoodDark, 0.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                Part(new Vector3(0f, y, s * (size.Z - Thick) / 2f), new Vector3(size.X, each - 0.018f, Thick), color);
                Part(new Vector3(s * (size.X - Thick) / 2f, y, 0f), new Vector3(Thick, each - 0.018f, size.Z - Thick * 2f), color);
            }
        }
        float plank = size.X / 3f;
        for (int i = 0; i < 3; i++) Part(new Vector3((i - 1) * plank, size.Y - Lid / 2f, 0f), new Vector3(plank - 0.008f, Lid, size.Z), i == 1 ? WoodLight : Palette.Mix(WoodLight, WoodDark, 0.35f));
    }

    private static void AddTiedSack(StoreMesh mesh, Vector3 foot, float turn, float size)
    {
        mesh.Ball(foot + new Vector3(0f, 0.13f, 0f) * size, new Vector3(0.125f, 0.14f, 0.11f) * size, Burlap, turn, 18, 12);
        mesh.Cylinder(foot + new Vector3(0f, 0.245f, 0f) * size, 0.035f * size, 0.03f * size, WoodTrim);
        mesh.Ball(foot + new Vector3(0f, 0.3f, 0f) * size, new Vector3(0.055f, 0.035f, 0.05f) * size, Cuff, turn);
    }

    // The counter faces the customer (+Z). On top: a brass register on one side, the honor box where you'd leave your coin on
    // the other, and room for the keeper in between. The kick plate along the bottom is bare ship steel.
    private static void AddCounter(StoreMesh mesh)
    {
        Vector3 c = SeedStore.CounterSpot;
        float height = SeedStore.CounterTop - 0.04f;
        void Part(Vector3 middle, Vector3 size, Color color) => mesh.Box(c + middle, size, color);

        Part(new Vector3(0f, height / 2f, 0f), new Vector3(CounterWidth, height, CounterDepth), WoodDark);
        Part(new Vector3(0f, height + 0.02f, 0f), new Vector3(CounterWidth + 0.08f, 0.04f, CounterDepth + 0.08f), WoodTrim);
        for (int i = 0; i < 3; i++) Part(new Vector3((i - 1) * CounterWidth / 3f, height / 2f + 0.04f, CounterDepth / 2f + 0.005f), new Vector3(CounterWidth / 3f - 0.08f, height - 0.24f, 0.01f), WoodLight);
        Part(new Vector3(0f, 0.07f, CounterDepth / 2f + 0.01f), new Vector3(CounterWidth, 0.12f, 0.02f), Steel);
        for (int i = 0; i < 5; i++) mesh.Ball(c + new Vector3((i / 4f - 0.5f) * (CounterWidth - 0.2f), 0.07f, CounterDepth / 2f + 0.025f), new Vector3(0.022f), SteelLight, 0f, 8, 6);

        mesh.Box(PlateSpot, new Vector3(PlateWidth + 0.04f, PlateHeight + 0.04f, 0.012f), Palette.BrassDark);
        mesh.Box(PlateSpot + new Vector3(0f, 0f, 0.006f), new Vector3(PlateWidth, PlateHeight, 0.012f), Palette.BrassLight);

        // Register: body, a raised price sign, a bank of keys, and a crank handle on the side
        float top = SeedStore.CounterTop;
        Part(new Vector3(-0.33f, top + 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.24f), Palette.Brass);
        Part(new Vector3(-0.33f, top + 0.25f, -0.06f), new Vector3(0.26f, 0.1f, 0.06f), Palette.BrassLight);
        Part(new Vector3(-0.33f, top + 0.21f, 0.06f), new Vector3(0.26f, 0.03f, 0.1f), Palette.BrassDark);
        Part(new Vector3(-0.16f, top + 0.12f, 0f), new Vector3(0.04f, 0.03f, 0.12f), SteelLight);

        // Honor box: wooden, with a coin slot on top and a brass plate on the front
        Part(new Vector3(0.33f, top + 0.08f, 0.02f), new Vector3(0.2f, 0.16f, 0.16f), WoodLight);
        Part(new Vector3(0.33f, top + 0.162f, 0.02f), new Vector3(0.1f, 0.005f, 0.02f), Slot);
        Part(new Vector3(0.33f, top + 0.08f, 0.105f), new Vector3(0.12f, 0.06f, 0.01f), Palette.BrassLight);
    }

    // Pushes a round sack toward a soft square with a few dents, like a full one standing among others
    private static Vector3 SquareOff(Vector3 v)
    {
        float a = MathF.Atan2(v.Z, v.X), k = 1f + 0.07f * MathF.Cos(4f * a + MathF.PI) + 0.015f * MathF.Sin(3f * a + v.Y * 20f);
        return new Vector3(v.X * k, v.Y, v.Z * k);
    }
}
