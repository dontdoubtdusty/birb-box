using System.Numerics;
using Raylib_cs;

// Draws the Gilded Granary inside the Birb Cube, when the box is showing the store (see BoxMode).
// Everything uses the hologram shader, so it gets the same tint, scan bands and edge fog as the birds.
// Nothing in here changes the store.
//
// Positions and sizes below are in store units; the helpers at the bottom scale them up by SeedStore.Scale.
// MarketStall builds and draws the market square itself. This class draws what changes on top of it: the goods for sale,
// the ledger, the signpost, the shopkeeper, and the lamp's light.
//
// The seed for sale is made of the seeds' own models (StoreSeed), in jars of the tube feeder's glass (FeederModel).
public class StoreRenderer
{
    // COLORS
    private static readonly Color WoodLight = new Color(138, 94, 58, 255);
    private static readonly Color WoodTrim = new Color(78, 50, 30, 255);
    private static readonly Color LedgerCover = new Color(104, 38, 34, 255);
    private static readonly Color Paper = new Color(226, 214, 182, 255);

    // THE LAMP: the lantern on the pole (it comes on at night, see SeedStore.LampLevel)
    private static readonly Vector3 LampLight = new Vector3(3.6f, 2.5f, 1.3f);      // its light at full, a warm incandescent (strong, as it falls off fast)
    private const float LampReach = 0.9f;                                           // store units until the light drops to half

    private readonly UnitShapes shapes = new UnitShapes();
    private Shader shader;
    private FeederModel feeders = null!;    // HologramRenderer's, shared with the bird world
    private readonly StoreSeed seed = new StoreSeed();
    private readonly MarketStall stall = new MarketStall();
    private readonly StoreLettering lettering = new StoreLettering();
    private StoreBatch jarLid = null!;
    private Material grainMaterial;         // draws the store's merged meshes and its seed, with grainShader
    private Shader grainShader;             // HologramRenderer's too; it draws the square and the seed and needs the store's turn and lamp
    private int locGrainYaw, locGrainLampPos, locGrainLampColor, locGrainLampReach, locGrainSelfLit;
    private Model jarGlass;
    private int locBoxYaw, locLampPos, locLampColor, locLampReach;

    // Set at the start of each Draw so the shape helpers below can use them
    private SeedStore store = null!;
    private float yawDegrees;

    public void Load(Shader holoShader, Shader grain, FeederModel feederModel, WorldDrawer seedModels)
    {
        grainShader = grain;
        locGrainYaw = Raylib.GetShaderLocation(grain, "boxYaw");
        locGrainLampPos = Raylib.GetShaderLocation(grain, "lampPos");
        locGrainLampColor = Raylib.GetShaderLocation(grain, "lampColor");
        locGrainLampReach = Raylib.GetShaderLocation(grain, "lampReach");
        locGrainSelfLit = Raylib.GetShaderLocation(grain, "selfLit");
        grainMaterial = Raylib.LoadMaterialDefault();
        grainMaterial.Shader = grain;    // never unloaded: that would take HologramRenderer's shader with it
        seed.Load(seedModels);
        stall.Load();
        StoreMesh lid = new();
        lid.Cylinder(new Vector3(0f, 0.2f, 0f), LidRadius, 0.04f, Color.White);
        jarLid = lid.Finish();
        jarGlass = feederModel.MakeGlass(JarGlass, 24);
        feeders = feederModel;
        shader = holoShader;
        locBoxYaw = Raylib.GetShaderLocation(shader, "boxYaw");
        locLampPos = Raylib.GetShaderLocation(shader, "lampPos");
        locLampColor = Raylib.GetShaderLocation(shader, "lampColor");
        locLampReach = Raylib.GetShaderLocation(shader, "lampReach");
        shapes.Load(shader);
    }

    public void Unload()
    {
        shapes.Unload();
        seed.Unload();
        Raylib.UnloadModel(jarGlass);
        stall.Unload();
        jarLid.Unload();
        lettering.Unload();
    }

    // Letters the signs, once each, and the name plate when a new shopkeeper has taken over.
    // Must be called outside any other BeginTextureMode, since Raylib can't nest them.
    public void PrepareLettering(string keeper)
    {
        lettering.PrepareKeeper(keeper);
        MarketStall.PrepareLettering(lettering);
        lettering.Prepare("more", 240, 100, ("More", 0.5f, 84));
        lettering.Prepare("back", 240, 100, ("Back", 0.5f, 84));
    }

    // The store has its own turn, so this changes the shader's boxYaw, and it switches on its lamp's light.
    // The caller puts the birds' uniforms back afterward (which turns the lamp's light off again).
    // letters: how much of the lettering shows, 0 to 1.
    public void Draw(SeedStore store, float letters)
    {
        lettering.Strength = letters;
        this.store = store;
        yawDegrees = store.Yaw * Raylib.RAD2DEG;
        Raylib.SetShaderValue(shader, locBoxYaw, store.Yaw, ShaderUniformDataType.Float);
        SetLampLight();

        DrawStock();
        stall.Draw(store, grainMaterial, glow => Raylib.SetShaderValue(grainShader, locGrainSelfLit, glow, ShaderUniformDataType.Float));
        jarLid.Draw(grainMaterial);
        seed.Draw(grainMaterial);
        DrawControls();
        DrawShopkeeper();
        MarketStall.DrawLettering(store, lettering);    // after the boards it's written on, and before the glass
        DrawJarGlass();
    }

    // ---------------- THE GOODS ----------------

    // THE JARS: the glass from the side, as (radius, height): straight sides, a round shoulder, and a neck under the lid
    private static readonly Vector2[] JarGlass =
    {
        new(0.075f, 0f), new(0.08f, 0.007f), new(0.08f, 0.165f), new(0.077f, 0.178f), new(0.068f, 0.19f), new(0.066f, 0.202f),
    };
    private const float LidRadius = 0.073f;
    private const float LitSack = 1.35f;    // how much lighter a hovered or selected sack is

    // Clear jars full of seed with brass lids (their glass comes last, see DrawJarGlass).
    // Sacks stand open with the cuff rolled down and the seed heaped to the rim. Lids, sacks and seed are only gathered here;
    // Draw sends them off together. Bought items leave a gap until they're restocked. The hovered or selected item is drawn lighter.
    private void DrawStock()
    {
        foreach (ShelfItem item in store.Stock)
        {
            if (!item.OnShelf) continue;

            bool lit = item == store.HoveredItem || item == store.SelectedItem;
            if (item.IsFeeder)
            {
                // Feeders are drawn big enough to read next to the jars (see SeedStore.FeederShopScale)
                feeders.Draw(store.ToScene(item.Position), SeedStore.FeederShopScale, yawDegrees, item.Feeder, GameEngine.Instance.Placer.NextLook(),
                             0f, Array.Empty<(Color, float)>(), Color.White, lighten: lit ? 0.2f : 0f);
                continue;
            }

            Color seedColor = Lighten(Seeds.Get(item.Seed).Color, lit);
            if (item.IsSack)
            {
                stall.AddSack(store, item.Position, lit ? LitSack : 1f, turn: item.Position.X * 3f);
                seed.Add(StoreSeed.Place.Sack, item.Seed, store, item.Position, seedColor);
            }
            else
            {
                // Each jar shows another side, by where it stands
                seed.Add(StoreSeed.Place.Jar, item.Seed, store, item.Position, seedColor, turn: item.Position.X * 7f + item.Position.Y * 5f);
                jarLid.Add(store, item.Position, Lighten(Palette.BrassLight, lit));
            }
        }
        seed.Add(StoreSeed.Place.Barrel, SeedType.Corn, store, SeedStore.BarrelSpot, Seeds.Get(SeedType.Corn).Color);
    }

    // The jars' glass, after everything else in the store, without hiding each other.
    private void DrawJarGlass()
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        foreach (ShelfItem item in store.Stock)
        {
            if (!item.OnShelf || item.Kind != ItemKind.Jar) continue;
            bool lit = item == store.HoveredItem || item == store.SelectedItem;
            feeders.DrawGlass(jarGlass, store.ToScene(item.Position), SeedStore.Scale, yawDegrees, lit ? 0.4f : 0f);
        }
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    // The ledger book on the counter and, when there are more seeds than stalls, the signpost with its two arrow boards.
    // The hovered one is drawn lighter; an arrow with nowhere to go is dark.
    private void DrawControls()
    {
        foreach (ShelfItem control in store.Controls)
        {
            bool lit = control == store.HoveredItem;
            Vector3 p = control.Position;
            if (control.Kind == ItemKind.Ledger)
            {
                Box(p + new Vector3(0, 0.015f, 0), new Vector3(0.26f, 0.03f, 0.18f), Lighten(LedgerCover, lit));
                Box(p + new Vector3(0, 0.04f, 0), new Vector3(0.23f, 0.03f, 0.155f), Lighten(Paper, lit));
                Box(p + new Vector3(-0.115f, 0.03f, 0), new Vector3(0.03f, 0.055f, 0.18f), Lighten(LedgerCover, lit));
                Box(p + new Vector3(0.1f, 0.036f, 0.09f), new Vector3(0.025f, 0.012f, 0.03f), Lighten(Palette.BrassLight, lit));
                continue;
            }

            // A board on the signpost with a stepped point: "More" to the right, "Back" to the left
            bool next = control.Kind == ItemKind.PageNext;
            float way = next ? 1f : -1f;
            Color board = store.IsEnabled(control) ? Lighten(Palette.BrassLight, lit) : Palette.BrassDark;
            if (next) Cylinder(SeedStore.SignpostSpot, 0.018f, p.Y + 0.1f, WoodTrim);
            Vector3 front = new Vector3(0f, 0f, 0.025f);
            Box(p + front, new Vector3(0.26f, 0.12f, 0.016f), board);
            for (int i = 0; i < 4; i++) Box(p + front + new Vector3(way * (0.137f + i * 0.014f), 0f, 0f), new Vector3(0.014f, 0.1f - i * 0.026f, 0.016f), board);
            lettering.Draw(store, next ? "more" : "back", p + front + new Vector3(0f, 0f, 0.0105f), 0f, 0.24f, 0.1f);
        }
    }

    // The hovered or selected item is drawn lighter.
    private static Color Lighten(Color color, bool lit) => lit ? Palette.Lighten(color, 0.4f) : color;

    // The shopkeeper birb on a three-legged wooden stool behind the counter.
    // The birb is drawn at its real size (not scaled with the shop), so the stool makes up the difference.
    private void DrawShopkeeper()
    {
        Shopkeeper keeper = store.Keeper;
        Vector3 spot = SeedStore.KeeperSpot;
        float stool = keeper.StoolHeight;

        Cylinder(spot + new Vector3(0, stool - 0.04f, 0), 0.14f, 0.04f, WoodLight);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * MathF.PI * 2f / 3f;
            Cylinder(spot + SeedStore.At(angle, 0.09f, 0f), 0.015f, stool - 0.04f, WoodTrim);
        }

        // BirbBuilder places the shape's origin, so lift it by how far the shape reaches below its origin
        float lift = -keeper.Bounds.Min.Y * keeper.Size + keeper.Motion.Bounce;
        Vector3 feet = store.ToScene(spot + new Vector3(0, stool, 0)) + new Vector3(0, lift, 0);
        BirbBuilder.Draw(keeper.Shape, feet, store.Yaw + keeper.Turn, keeper.Size, Color.White, keeper.Motion);
    }

    // Hands the shader the lamp's light: where the bulb hangs, and how bright it is right now.
    private void SetLampLight()
    {
        Vector3 bulb = store.ToScene(MarketStall.LampSpot);
        Vector3 color = LampLight * store.LampLevel;
        Raylib.SetShaderValue(shader, locLampPos, bulb, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampColor, color, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampReach, LampReach * SeedStore.Scale, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(grainShader, locGrainYaw, store.Yaw, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(grainShader, locGrainLampPos, bulb, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(grainShader, locGrainLampColor, color, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(grainShader, locGrainLampReach, LampReach * SeedStore.Scale, ShaderUniformDataType.Float);
        feeders.SetStoreLight(store.Yaw, bulb, color, LampReach * SeedStore.Scale);
    }

    // ---------------- SHAPE HELPERS ----------------

    // These take store-space positions and sizes, scale them up to fill the box, and turn everything with the store.

    // A box centered at 'center', turned with the store plus an extra 'turn' in radians.
    private void TurnedBox(Vector3 center, Vector3 size, Color color, float turn)
    {
        shapes.Box(store.ToScene(center), size * SeedStore.Scale, color, angleDegrees: yawDegrees + turn * Raylib.RAD2DEG);
    }

    private void Box(Vector3 center, Vector3 size, Color color) => TurnedBox(center, size, color, 0f);

    // An upright cylinder standing on 'bottom'.
    private void Cylinder(Vector3 bottom, float radius, float height, Color color)
    {
        shapes.Cylinder(store.ToScene(bottom), radius * SeedStore.Scale, height * SeedStore.Scale, color, yawDegrees);
    }
}
