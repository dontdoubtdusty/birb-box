using System.Numerics;
using Raylib_cs;

// Draws the Gilded Granary inside the Birb Cube, when the box is showing the store (see BoxMode).
// Everything uses the hologram shader, so it gets the same tint, scan bands and edge fog as the birds.
// Nothing in here changes the store.
//
// Positions and sizes below are in store units; the helpers at the bottom scale them up by SeedStore.Scale.
// The room is round (see SeedStore for the layout): a horseshoe wall open at the front, curved shelves
// at the back, and the counter in the middle with the shopkeeper behind it.
//
// The shop is built from plain boxes, cylinders and spheres for now; models can replace them later.
// The builders printed wood onto everything, but the ship's steel and bolts still show through.
public class StoreRenderer
{
    // COLORS
    private static readonly Color WoodLight = new Color(138, 94, 58, 255);
    private static readonly Color WoodDark = new Color(104, 68, 40, 255);
    private static readonly Color WoodTrim = new Color(78, 50, 30, 255);
    private static readonly Color Steel = new Color(84, 90, 98, 255);
    private static readonly Color SteelLight = new Color(150, 156, 166, 255);
    private static readonly Color Burlap = new Color(176, 150, 108, 255);
    private static readonly Color LedgerCover = new Color(104, 38, 34, 255);
    private static readonly Color Paper = new Color(226, 214, 182, 255);
    private static readonly Color Quill = new Color(236, 228, 208, 255);
    private static readonly Color OpenSpace = new Color(8, 12, 28, 255);
    private static readonly Color Star = new Color(240, 240, 255, 255);
    private static readonly Color BulbOff = new Color(196, 198, 194, 255);    // frosted glass, unlit
    private static readonly Color BulbOn = new Color(255, 200, 120, 255);     // warm filament glow

    // THE LAMP: the frosted bulb under the air recycler (it comes on at night, see SeedStore.LampLevel)
    private static readonly Vector3 LampLight = new Vector3(3.6f, 2.5f, 1.3f);      // its light at full, a warm incandescent (strong, as it falls off fast)
    private const float LampReach = 0.9f;                                           // store units until the light drops to half

    // ROOM
    private const float WallHeight = 2.3f;
    private const float SeamY = 1.75f;
    private const float BoardWidth = 0.28f;                        // wall boards, along the curve
    private const float WindowAngle = 280f * MathF.PI / 180f;      // on the left side, past the end of the shelves

    // Where the stars sit in the window, as -1..1 across and up the glass
    private static readonly Vector2[] StarSpots =
    {
        new(-0.7f, 0.6f), new(-0.2f, 0.8f), new(0.5f, 0.5f), new(0.8f, -0.3f), new(0.1f, -0.6f),
        new(-0.6f, -0.2f), new(0.3f, 0.1f), new(-0.4f, 0.3f), new(0.7f, 0.85f), new(-0.85f, -0.75f),
    };

    private readonly UnitShapes shapes = new UnitShapes();
    private Shader shader;
    private FeederModel feeders = null!;    // HologramRenderer's, shared with the bird world
    private int locBoxYaw, locLampPos, locLampColor, locLampReach, locSelfLit;

    // Set at the start of each Draw so the shape helpers below can use them
    private SeedStore store = null!;
    private float yawDegrees;
    private float lettering;     // 0 to 1: how much of the name plate's lettering shows (it fades while the box switches scenes)
    private float roomRadius;    // middle to the cube's corners, in store units; the floor reaches this far, into the fog

    public void Load(Shader holoShader, FeederModel feederModel)
    {
        feeders = feederModel;
        shader = holoShader;
        locBoxYaw = Raylib.GetShaderLocation(shader, "boxYaw");
        locLampPos = Raylib.GetShaderLocation(shader, "lampPos");
        locLampColor = Raylib.GetShaderLocation(shader, "lampColor");
        locLampReach = Raylib.GetShaderLocation(shader, "lampReach");
        locSelfLit = Raylib.GetShaderLocation(shader, "selfLit");
        shapes.Load(shader);
    }

    public void Unload()
    {
        shapes.Unload();
        if (plateText.Id != 0) Raylib.UnloadRenderTexture(plateText);
        plateText = default;
        plateName = "";
    }

    // THE NAME PLATE on the counter's front: the shopkeeper's name in two lines, engraved like the pedestal's lettering
    private const float PlateWidth = 0.78f, PlateHeight = 0.3f;    // store units
    private const int PlatePixels = 780;                            // the lettering texture's width
    private static readonly Color PlateInk = new Color(34, 22, 12, 255);
    private RenderTexture2D plateText;
    private string plateName = "";                                  // the name the texture shows now

    // Letters the plate when a new shopkeeper has taken over: "Dame Maud" over "the Gildfinch".
    // Must be called outside any other BeginTextureMode, since Raylib can't nest them.
    public void PrepareNamePlate(string name)
    {
        if (name == plateName) return;
        int height = (int)(PlatePixels * PlateHeight / PlateWidth);
        if (plateText.Id == 0) plateText = Raylib.LoadRenderTexture(PlatePixels, height);
        plateName = name;

        int split = name.IndexOf(" the ");
        string first = split > 0 ? name[..split] : name, second = split > 0 ? name[(split + 1)..] : "";
        Raylib.BeginTextureMode(plateText);
            Raylib.ClearBackground(Color.Blank);
            Line(first, height * 0.32f, 120);
            Line(second, height * 0.72f, 90);
        Raylib.EndTextureMode();
        Texture2D texture = plateText.Texture;
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(plateText.Texture, TextureFilter.Trilinear);

        // One centered line around this height, shrunk until it fits
        static void Line(string text, float middle, int size)
        {
            while (size > 20 && UiText.Measure(text, size) > PlatePixels - 60) size -= 2;
            UiText.Draw(text, (PlatePixels - UiText.Measure(text, size)) / 2, (int)(middle - size * 0.54f), size, PlateInk);
        }
    }

    // The brass plate on the front of the counter, with the lettering lying just in front of it.
    private void DrawNamePlate(Vector3 middle)
    {
        Box(middle, new Vector3(PlateWidth + 0.04f, PlateHeight + 0.04f, 0.012f), Palette.BrassDark);
        Box(middle + new Vector3(0, 0, 0.006f), new Vector3(PlateWidth, PlateHeight, 0.012f), Palette.BrassLight);
        if (plateText.Id == 0 || lettering <= 0.01f) return;

        Vector3 Corner(float x, float y) => store.ToScene(middle + new Vector3(x * PlateWidth / 2f, y * PlateHeight / 2f, 0.016f));
        Vector3 topLeft = Corner(-1f, 1f), bottomLeft = Corner(-1f, -1f), bottomRight = Corner(1f, -1f), topRight = Corner(1f, 1f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        Rlgl.SetTexture(plateText.Texture.Id);
        Rlgl.Begin(DrawMode.Quads);    // a render texture is stored upside down, so the top is v = 1
            Rlgl.Color4ub(255, 255, 255, (byte)(255 * lettering));
            Rlgl.TexCoord2f(0, 1); Rlgl.Vertex3f(topLeft.X, topLeft.Y, topLeft.Z);
            Rlgl.TexCoord2f(0, 0); Rlgl.Vertex3f(bottomLeft.X, bottomLeft.Y, bottomLeft.Z);
            Rlgl.TexCoord2f(1, 0); Rlgl.Vertex3f(bottomRight.X, bottomRight.Y, bottomRight.Z);
            Rlgl.TexCoord2f(1, 1); Rlgl.Vertex3f(topRight.X, topRight.Y, topRight.Z);
        Rlgl.End();
        Rlgl.SetTexture(0);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    // The store has its own turn, so this changes the shader's boxYaw, and it switches on its lamp's light.
    // The caller puts the birds' uniforms back afterward (which turns the lamp's light off again).
    // lettering: how much of the name plate's lettering shows, 0 to 1.
    public void Draw(SeedStore store, ViewWindow view, float lettering)
    {
        this.lettering = lettering;
        this.store = store;
        yawDegrees = store.Yaw * Raylib.RAD2DEG;
        roomRadius = view.CornerReach / SeedStore.Scale;    // out to the cube's corners
        Raylib.SetShaderValue(shader, locBoxYaw, store.Yaw, ShaderUniformDataType.Float);
        SetLampLight();

        DrawFloor();
        DrawWall();
        DrawWindow();
        DrawShelves();
        DrawPlaques();
        DrawStock();
        DrawControls();
        DrawCounter();
        DrawShopkeeper();
        DrawOddsAndEnds();
        DrawAirRecycler();
    }

    // ---------------- THE ROOM ----------------

    // Steel deck plating with wooden planks printed over it. Steel shows in the seams,
    // and every other seam has a row of bolts.
    private void DrawFloor()
    {
        float span = roomRadius * 2f;
        Box(new Vector3(0, 0.02f, 0), new Vector3(span, 0.04f, span), Steel);

        const float PlankWidth = 0.3f;
        int plankCount = (int)(span / PlankWidth);
        for (int i = 0; i < plankCount; i++)
        {
            float z = -roomRadius + PlankWidth * (i + 0.5f);
            Box(new Vector3(0, 0.045f, z), new Vector3(span, 0.012f, PlankWidth - 0.025f), i % 2 == 0 ? WoodLight : WoodDark);

            if (i % 2 == 1)
            {
                for (float x = -roomRadius + 0.25f; x < roomRadius; x += 0.5f)
                {
                    Bolt(new Vector3(x, 0.05f, z + PlankWidth / 2f));
                }
            }
        }
    }

    // The horseshoe wall, built from short straight pieces around the curve: steel outside, a wood board
    // on the inside of each, and a bolted steel seam running all the way around above the shelves.
    // A wooden post finishes each end of the wall at the opening.
    private void DrawWall()
    {
        float start = SeedStore.WallOpening, end = MathF.PI * 2f - SeedStore.WallOpening;
        int pieces = (int)((end - start) * SeedStore.WallRadius / BoardWidth);
        float step = (end - start) / pieces;
        float pieceLength = step * SeedStore.WallRadius * 1.04f;    // a touch longer so there are no gaps

        for (int i = 0; i < pieces; i++)
        {
            float angle = start + step * (i + 0.5f);
            AlongWall(angle, SeedStore.WallRadius, WallHeight / 2f, new Vector3(pieceLength, WallHeight, 0.08f), Steel);
            AlongWall(angle, SeedStore.WallRadius - 0.045f, WallHeight / 2f, new Vector3(pieceLength * 0.92f, WallHeight, 0.01f),
                      i % 2 == 0 ? WoodDark : WoodLight);
            AlongWall(angle, SeedStore.WallRadius - 0.055f, SeamY, new Vector3(pieceLength, 0.06f, 0.01f), Steel);
            if (i % 2 == 0) Bolt(SeedStore.OnCircle(angle, SeedStore.WallRadius - 0.06f, SeamY));
        }

        foreach (float angle in new[] { start, end })
        {
            Cylinder(SeedStore.OnCircle(angle, SeedStore.WallRadius, 0f), 0.07f, WallHeight, WoodTrim);
        }
    }

    // A proper four-pane window with a sill, set into the curved wall. There's no street outside. Only stars.
    private void DrawWindow()
    {
        const float Width = 0.9f, Height = 0.8f, Frame = 0.06f;
        float r = SeedStore.WallRadius - 0.06f;
        Vector3 c = SeedStore.OnCircle(WindowAngle, r, 1.2f);    // middle of the glass

        // Directions for building on the wall: across the glass, and straight in toward the room
        Vector3 across = new Vector3(MathF.Cos(WindowAngle), 0f, -MathF.Sin(WindowAngle));
        Vector3 inward = -SeedStore.OnCircle(WindowAngle, 1f, 0f);
        Vector3 up = Vector3.UnitY;

        AlongWall(WindowAngle, r, 1.2f, new Vector3(Width, Height, 0.01f), OpenSpace);
        foreach (Vector2 spot in StarSpots)
        {
            Ball(c + inward * 0.008f + across * (spot.X * Width / 2f) + up * (spot.Y * Height / 2f), new Vector3(0.012f), Star);
        }

        Vector3 lift = inward * 0.02f;    // frame pieces stand a little out from the glass
        AtWall(c + lift + up * (Height / 2f), new Vector3(Width + Frame, Frame, 0.04f), WoodTrim);
        AtWall(c + lift - up * (Height / 2f), new Vector3(Width + Frame, Frame, 0.04f), WoodTrim);
        AtWall(c + lift + across * (Width / 2f), new Vector3(Frame, Height, 0.04f), WoodTrim);
        AtWall(c + lift - across * (Width / 2f), new Vector3(Frame, Height, 0.04f), WoodTrim);
        AtWall(c + lift, new Vector3(0.025f, Height, 0.03f), WoodTrim);     // cross bars
        AtWall(c + lift, new Vector3(Width, 0.025f, 0.03f), WoodTrim);
        AtWall(c + inward * 0.06f - up * (Height / 2f + 0.02f), new Vector3(Width + 0.12f, 0.03f, 0.12f), WoodLight);   // sill

        // Everything above sits flat against the wall at WindowAngle
        void AtWall(Vector3 center, Vector3 size, Color color) => TurnedBox(center, size, color, WindowAngle);
    }

    // Three rows of shelf boards curving along the back of the wall, with a bracket every few pieces.
    private void DrawShelves()
    {
        const float Depth = 0.3f;
        float start = SeedStore.ShelfStart, end = SeedStore.ShelfEnd;
        int pieces = (int)((end - start) * SeedStore.ShelfRadius / 0.2f);
        float step = (end - start) / pieces;
        float pieceLength = step * SeedStore.ShelfRadius * 1.05f;

        foreach (float y in SeedStore.ShelfHeights)
        {
            for (int i = 0; i < pieces; i++)
            {
                float angle = start + step * (i + 0.5f);
                AlongWall(angle, SeedStore.ShelfRadius, y - 0.02f, new Vector3(pieceLength, 0.04f, Depth), WoodLight);
                if (i % 4 == 0)
                {
                    AlongWall(angle, SeedStore.ShelfRadius + 0.06f, y - 0.1f, new Vector3(0.04f, 0.12f, 0.2f), WoodTrim);
                }
            }
        }
    }

    // Jars are filled with the seed's color and have brass lids.
    // Sacks are burlap with the seed showing at the open top.
    // Bought items leave a gap until they're restocked. The hovered or selected item is drawn lighter.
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
                Ball(item.Position + new Vector3(0, 0.17f, 0), new Vector3(0.15f, 0.17f, 0.12f), Lighten(Burlap, lit));
                Ball(item.Position + new Vector3(0, 0.32f, 0), new Vector3(0.09f, 0.035f, 0.07f), seedColor);
            }
            else
            {
                Cylinder(item.Position, 0.08f, 0.2f, seedColor);
                Cylinder(item.Position + new Vector3(0, 0.2f, 0), 0.085f, 0.04f, Lighten(Palette.BrassLight, lit));
            }
        }
    }

    // A feather hangs on the wall above each section of the shelf, in its tier's color, so you can tell which feathers pay for it.
    private void DrawPlaques()
    {
        for (int slot = 0; slot < store.PageSeeds.Count; slot++)
        {
            float angle = SeedStore.SlotAngle(slot);
            AlongWall(angle, SeedStore.WallRadius - 0.07f, PlaqueHeight, new Vector3(0.2f, 0.34f, 0.02f), WoodTrim);
            TurnedBall(SeedStore.OnCircle(angle, SeedStore.WallRadius - 0.088f, PlaqueHeight + 0.04f), new Vector3(0.05f, 0.11f, 0.012f), SeedStore.TierOf(store.PageSeeds[slot])!.Color, angle);
            AlongWall(angle, SeedStore.WallRadius - 0.092f, PlaqueHeight - 0.1f, new Vector3(0.012f, 0.1f, 0.012f), Quill);
        }
    }

    private const float PlaqueHeight = 1.98f;    // middle of the feather boards above the top shelf

    // The ledger book on the counter and, when there is more than one page of shelves, the arrows at the shelf's ends.
    // The hovered one is drawn lighter; an arrow with nowhere to go is dark.
    private void DrawControls()
    {
        foreach (ShelfItem control in store.Controls)
        {
            bool lit = control == store.HoveredItem;
            if (control.Kind == ItemKind.Ledger)
            {
                Vector3 p = control.Position;
                Box(p + new Vector3(0, 0.015f, 0), new Vector3(0.26f, 0.03f, 0.18f), Lighten(LedgerCover, lit));
                Box(p + new Vector3(0, 0.04f, 0), new Vector3(0.23f, 0.03f, 0.155f), Lighten(Paper, lit));
                Box(p + new Vector3(-0.115f, 0.03f, 0), new Vector3(0.03f, 0.055f, 0.18f), Lighten(LedgerCover, lit));
                Box(p + new Vector3(0.1f, 0.036f, 0.09f), new Vector3(0.025f, 0.012f, 0.03f), Lighten(Palette.BrassLight, lit));
                continue;
            }

            // A page arrow: a brass plate with a stepped arrowhead pointing the way the shelf will turn
            bool enabled = store.IsEnabled(control);
            Color plate = enabled ? Lighten(Palette.Brass, lit) : Palette.BrassDark;
            Color head = enabled ? Lighten(Palette.BrassLight, lit) : Palette.BrassPlinth;
            AlongWall(control.Angle, SeedStore.PageArrowRadius, control.Position.Y, new Vector3(0.16f, 0.16f, 0.03f), plate);
            float way = control.Kind == ItemKind.PageNext ? -1f : 1f;    // next points toward the right end, which is lower angles
            float step = 0.032f / SeedStore.PageArrowRadius;
            for (int i = 0; i < 3; i++)
            {
                float a = control.Angle + way * (i - 1) * step;
                AlongWall(a, SeedStore.PageArrowRadius - 0.02f, control.Position.Y, new Vector3(0.03f, 0.1f - i * 0.035f, 0.02f), head);
            }
        }
    }

    // The hovered or selected item is drawn lighter.
    private static Color Lighten(Color color, bool lit) => lit ? Palette.Lighten(color, 0.4f) : color;

    // The counter faces the customer at the opening (+Z). On top: a brass register on one side,
    // the honor box where you'd leave your coin on the other, and room for the keeper in between.
    // The kick plate along the bottom is bare ship steel.
    private void DrawCounter()
    {
        Vector3 c = SeedStore.CounterSpot;
        const float Width = 1.3f, Depth = 0.42f;
        float height = SeedStore.CounterTop - 0.04f;

        Box(c + new Vector3(0, height / 2f, 0), new Vector3(Width, height, Depth), WoodDark);
        Box(c + new Vector3(0, height + 0.02f, 0), new Vector3(Width + 0.08f, 0.04f, Depth + 0.08f), WoodTrim);
        for (int i = 0; i < 3; i++)
        {
            Vector3 panel = new Vector3(-Width / 3f + i * Width / 3f, height / 2f + 0.04f, Depth / 2f + 0.005f);
            Box(c + panel, new Vector3(Width / 3f - 0.08f, height - 0.24f, 0.01f), WoodLight);
        }
        Box(c + new Vector3(0, 0.07f, Depth / 2f + 0.01f), new Vector3(Width, 0.12f, 0.02f), Steel);
        for (int i = 0; i < 5; i++)
        {
            Bolt(c + new Vector3(-Width / 2f + 0.1f + i * (Width - 0.2f) / 4f, 0.07f, Depth / 2f + 0.025f));
        }

        DrawNamePlate(c + new Vector3(0, height / 2f + 0.06f, Depth / 2f + 0.016f));

        Vector3 top = c + new Vector3(0, SeedStore.CounterTop, 0);

        // Register: body, a raised price sign, a bank of keys, and a crank handle on the side
        Box(top + new Vector3(-0.4f, 0.1f, 0), new Vector3(0.3f, 0.2f, 0.24f), Palette.Brass);
        Box(top + new Vector3(-0.4f, 0.25f, -0.06f), new Vector3(0.26f, 0.1f, 0.06f), Palette.BrassLight);
        Box(top + new Vector3(-0.4f, 0.21f, 0.06f), new Vector3(0.26f, 0.03f, 0.1f), Palette.BrassDark);
        Box(top + new Vector3(-0.23f, 0.12f, 0), new Vector3(0.04f, 0.03f, 0.12f), SteelLight);

        // Honor box: wooden, with a coin slot on top and a brass plate on the front
        Vector3 honor = top + new Vector3(0.4f, 0, 0.02f);
        Box(honor + new Vector3(0, 0.08f, 0), new Vector3(0.2f, 0.16f, 0.16f), WoodLight);
        Box(honor + new Vector3(0, 0.162f, 0), new Vector3(0.1f, 0.005f, 0.02f), OpenSpace);
        Box(honor + new Vector3(0, 0.08f, 0.085f), new Vector3(0.12f, 0.06f, 0.01f), Palette.BrassLight);
    }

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
            Cylinder(spot + SeedStore.OnCircle(angle, 0.09f, 0f), 0.015f, stool - 0.04f, WoodTrim);
        }

        // BirbBuilder places the shape's origin, so lift it by how far the shape reaches below its origin
        float lift = -keeper.Bounds.Min.Y * keeper.Size + keeper.Motion.Bounce;
        Vector3 feet = store.ToScene(spot + new Vector3(0, stool, 0)) + new Vector3(0, lift, 0);
        BirbBuilder.Draw(keeper.Shape, feet, store.Yaw + keeper.Turn, keeper.Size, Color.White, keeper.Motion);
    }

    // A hooped barrel of corn by the opening on the right, and a crate with a sack of millet on the left.
    private void DrawOddsAndEnds()
    {
        Vector3 barrel = SeedStore.OnCircle(70f * MathF.PI / 180f, 1.3f, 0f);
        Cylinder(barrel, 0.2f, 0.5f, WoodLight);
        Cylinder(barrel + new Vector3(0, 0.08f, 0), 0.208f, 0.04f, Steel);
        Cylinder(barrel + new Vector3(0, 0.38f, 0), 0.208f, 0.04f, Steel);
        Cylinder(barrel + new Vector3(0, 0.5f, 0), 0.17f, 0.015f, Seeds.Get(SeedType.Corn).Color);

        float crateAngle = 305f * MathF.PI / 180f;
        Vector3 crate = SeedStore.OnCircle(crateAngle, 1.25f, 0.18f);
        TurnedBox(crate, new Vector3(0.36f, 0.36f, 0.36f), WoodDark, crateAngle);

        Vector3 sack = SeedStore.OnCircle(crateAngle + 0.3f, 1.05f, 0f);
        Ball(sack + new Vector3(0, 0.15f, 0), new Vector3(0.14f, 0.15f, 0.12f), Burlap);
        Ball(sack + new Vector3(0, 0.29f, 0), new Vector3(0.08f, 0.03f, 0.06f), Seeds.Get(SeedType.Millet).Color);
    }

    // What looks like a ceiling fan is the ship's air recycler: a steel motor housing and a guard ring,
    // with wooden-looking blades turning underneath. The rod rises up into the ceiling fog.
    // Under the hub hangs the shop's lamp: a frosted bulb that glows warm once it's switched on.
    private static readonly Vector3 RecyclerHub = new Vector3(0f, 2.0f, -0.15f);
    private static readonly Vector3 BulbSpot = RecyclerHub - new Vector3(0, 0.1f, 0);

    private void DrawAirRecycler()
    {
        Vector3 hub = RecyclerHub;
        Cylinder(hub + new Vector3(0, 0.08f, 0), 0.02f, 0.9f, Steel);
        Cylinder(hub, 0.12f, 0.1f, Steel);
        Cylinder(hub - new Vector3(0, 0.03f, 0), 0.06f, 0.03f, SteelLight);

        // The bulb: drawn bright whatever the time of day while it's lit
        float lit = store.LampLevel;
        Raylib.SetShaderValue(shader, locSelfLit, lit, ShaderUniformDataType.Float);
        Ball(BulbSpot, new Vector3(0.065f, 0.07f, 0.065f), Palette.Mix(BulbOff, BulbOn, lit));
        Raylib.SetShaderValue(shader, locSelfLit, 0f, ShaderUniformDataType.Float);

        for (int i = 0; i < 4; i++)
        {
            float angle = store.FanAngle + i * MathF.PI / 2f;
            TurnedBox(hub + Outward(angle, 0.3f), new Vector3(0.4f, 0.015f, 0.09f), WoodLight, angle);
        }

        const int Segments = 20;
        const float GuardRadius = 0.55f;
        float segmentLength = GuardRadius * 2f * MathF.PI / Segments * 1.05f;
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * MathF.PI * 2f / Segments;
            TurnedBox(hub + Outward(angle, GuardRadius) + new Vector3(0, 0.03f, 0), new Vector3(0.025f, 0.05f, segmentLength), Steel, angle);
        }
    }

    // Hands the shader the lamp's light: where the bulb hangs, and how bright it is right now.
    private void SetLampLight()
    {
        Vector3 bulb = store.ToScene(BulbSpot);
        Vector3 color = LampLight * store.LampLevel;
        Raylib.SetShaderValue(shader, locLampPos, bulb, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampColor, color, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, locLampReach, LampReach * SeedStore.Scale, ShaderUniformDataType.Float);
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

    // A squashed sphere turned with the store plus an extra 'turn' in radians (to lie against the wall like AlongWall).
    private void TurnedBall(Vector3 center, Vector3 radii, Color color, float turn)
    {
        shapes.Ball(store.ToScene(center), radii * SeedStore.Scale, color, yawDegrees + turn * Raylib.RAD2DEG);
    }

    // A box lying along the curve of the room at this angle and distance from the middle:
    // size X runs along the curve, Y is up, Z points in toward the middle.
    private void AlongWall(float angle, float radius, float y, Vector3 size, Color color)
    {
        TurnedBox(SeedStore.OnCircle(angle, radius, y), size, color, angle);
    }

    // An upright cylinder standing on 'bottom'.
    private void Cylinder(Vector3 bottom, float radius, float height, Color color)
    {
        shapes.Cylinder(store.ToScene(bottom), radius * SeedStore.Scale, height * SeedStore.Scale, color, yawDegrees);
    }

    // A sphere squashed or stretched to these radii.
    private void Ball(Vector3 center, Vector3 radii, Color color)
    {
        shapes.Ball(store.ToScene(center), radii * SeedStore.Scale, color, yawDegrees);
    }

    private void Bolt(Vector3 position) => Ball(position, new Vector3(0.022f), SteelLight);

    // The point this far out from the middle, in the direction a box's long side points after turning by 'angle'.
    private static Vector3 Outward(float angle, float distance)
    {
        return new Vector3(MathF.Cos(angle), 0, -MathF.Sin(angle)) * distance;
    }
}
