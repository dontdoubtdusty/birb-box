using System.Numerics;
using Raylib_cs;
using BirbEngine;

// The room the Birb Cube sits in: a cabin on a space station during the night cycle.
// A dark dining table with a woven runner, a chair at each end, and a panelled back wall
// with a wide window, two warm lamps and the Royal Guild of Fowlers' crest.
// The things sitting on the table (mug, books, candle holder...) are in TableProps; the radio or TV beside the pedestal is in Radio and Tv (see ITableSet).
//
// It's drawn straight to the screen first; the hologram scene is laid over it afterward,
// so nothing in here can appear in front of the pedestals. It never turns with the hologram.
//
// The Birb Cube's pedestal is drawn right after this, in the same pass, by HologramRenderer.
//
// Scale: 1 unit is about 7.5 cm. The table is 30 x 19 units (about 2.25 m x 1.4 m).
public class Backdrop
{
    public const float TableY = -2.7f;              // the tabletop, where the pedestal stands

    // TABLE (scene units). Centered a little right of the Birb Cube, and deep enough for the pedestal's plinth.
    public static readonly Vector3 TableCenter = new Vector3(2.5f, TableY, -0.5f);
    public const float TableLength = 30f;           // along X
    public const float TableDepth = 19f;            // along Z
    private const float TableThickness = 0.6f;
    private const float TableHeight = 10f;          // tabletop to floor
    public const float FloorY = TableY - TableHeight;

    // ROOM
    public const float BackWallZ = -12f;
    private const float WindowLeft = -14f, WindowRight = 14f, WindowBottom = -1.5f, WindowTop = 13f;

    public const float CrestX = 21f, CrestY = 2.6f;  // the brass crest on the wall: its middle...
    private const float CrestSize = 4.6f, CrestDepth = 0.36f, CrestBevel = 0.09f;    // ...and its shape
    private const float WindowDepth = 0.5f;         // how far away the stars look when the camera moves: 0 painted on the glass, 1 truly far
    public static readonly Vector3 LampLeft = new Vector3(-16f, 6f, BackWallZ + 0.6f);
    public static readonly Vector3 LampRight = new Vector3(16f, 6f, BackWallZ + 0.6f);

    // COLORS
    private static readonly Color Floor = new Color(21, 26, 35, 255);
    private static readonly Color Wall = new Color(30, 36, 50, 255);
    private static readonly Color WallSeam = new Color(22, 27, 38, 255);
    private static readonly Color WindowFrame = new Color(52, 60, 76, 255);
    private static readonly Color TableTop = new Color(46, 50, 60, 255);
    private static readonly Color TableLeg = new Color(30, 33, 40, 255);
    private static readonly Color Runner = new Color(110, 38, 34, 255);
    private static readonly Color RunnerGold = new Color(201, 160, 74, 255);
    private static readonly Color ChairColor = new Color(48, 54, 68, 255);
    private static readonly Color LampGlow = new Color(255, 200, 130, 255);

    // Everything in the room is lit by room.fs: a dim fixed light from above plus the two warm wall lamps.
    private Shader roomShader;
    public Shader RoomShader => roomShader;
    private int locLampSpot, locLampLight;
    private int locViewPos, locMaterial, locDissolve;
    private int locHoloLight, locHoloLightColor, locLensLight, locLensLightColor, locWellRadius;
    private int locScreenLight, locScreenFacing, locScreenLightColor;
    public UnitShapes Shapes { get; } = new UnitShapes();
    public TableProps Props { get; } = new TableProps();
    private Model[] crest = null!;    // the ring and the bird
    public SpaceView Space { get; } = new SpaceView();    // what is outside the window

    public void Load()
    {
        roomShader = Raylib.LoadShader(Assets.PathTo("shaders/room.vs"), Assets.PathTo("shaders/room.fs"));
        SetRoomUniform("lampA", LampLeft);
        SetRoomUniform("lampB", LampRight);
        SetRoomUniform("roomCenter", TableCenter);
        locViewPos = Raylib.GetShaderLocation(roomShader, "viewPos");
        locMaterial = Raylib.GetShaderLocation(roomShader, "material");
        locLampSpot = Raylib.GetShaderLocation(roomShader, "lampSpot");
        locLampLight = Raylib.GetShaderLocation(roomShader, "lampLight");
        locDissolve = Raylib.GetShaderLocation(roomShader, "dissolve");
        locHoloLight = Raylib.GetShaderLocation(roomShader, "holoLight");
        locHoloLightColor = Raylib.GetShaderLocation(roomShader, "holoLightColor");
        locLensLight = Raylib.GetShaderLocation(roomShader, "lensLight");
        locLensLightColor = Raylib.GetShaderLocation(roomShader, "lensLightColor");
        locWellRadius = Raylib.GetShaderLocation(roomShader, "wellRadius");
        locScreenLight = Raylib.GetShaderLocation(roomShader, "screenLight");
        locScreenFacing = Raylib.GetShaderLocation(roomShader, "screenFacing");
        locScreenLightColor = Raylib.GetShaderLocation(roomShader, "screenLightColor");
        SetScreenLight(Vector3.Zero, Vector3.UnitZ, Vector3.Zero);
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, "tableY"), TableY, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, "floorY"), FloorY, ShaderUniformDataType.Float);
        SetMaterial(RoomMaterial.Paint);
        SetDissolve(0f);

        Shapes.Load(roomShader);
        Props.Load();
        crest = CrestShape.MakeRelief(CrestSize, CrestDepth, CrestBevel, roomShader);
        Space.Load(PlanetLook.ForTools());    // the player's own is picked once the settings are read (GameEngine.Run)
    }

    public void Unload()
    {
        Shapes.Unload();
        Props.Unload();
        foreach (Model piece in crest) Raylib.UnloadModel(piece);
        Space.Unload();
        Raylib.UnloadShader(roomShader);
    }

    private void SetRoomUniform(string name, Vector3 value)
    {
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, name), value, ShaderUniformDataType.Vec3);
    }

    // The lamp inside the next Lamp part: where it sits in the part's own space, and its light (black when off).
    public void SetLamp(Vector3 spot, Vector3 light) 
    {
        Raylib.SetShaderValue(roomShader, locLampSpot, spot, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locLampLight, light, ShaderUniformDataType.Vec3);
    }

    // What the next things drawn with the room shader are made of. Paint is the default for the room;
    // whoever sets another material sets Paint back when done.
    public void SetMaterial(RoomMaterial material)
    {
        Raylib.SetShaderValue(roomShader, locMaterial, (int)material, ShaderUniformDataType.Int);
    }

    // How the hands' skin varies: the palm side's color and how far it goes toward it, and vitiligo's patches
    // (share 0 none, spread a little more or less of them). Only Skin and Nail read these.
    public void SetSkin(Color palm, float palmShare, Color patch, float patchShare, float patchSpread)
    {
        SetRoomUniform("palmColor", new Vector3(palm.R, palm.G, palm.B) / 255f);
        SetRoomUniform("patchColor", new Vector3(patch.R, patch.G, patch.B) / 255f);
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, "palmShare"), palmShare, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, "patchShare"), patchShare, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(roomShader, Raylib.GetShaderLocation(roomShader, "patchSpread"), patchSpread, ShaderUniformDataType.Float);
    }

    // How much of the next things drawn are dithered away: 0 solid (the default), 1 gone. Used to fade the hands.
    // Whoever turns it up turns it back to 0 when done.
    public void SetDissolve(float dissolve)
    {
        Raylib.SetShaderValue(roomShader, locDissolve, dissolve, ShaderUniformDataType.Float);
    }

    // The Birb Cube's own light on the room: where it comes from and how bright (color times power; black when off).
    // Set once a frame, before the room and the pedestal are drawn (see room.fs).
    // A TV screen's light on the room: where it comes from, which way the screen faces (no light behind it),
    // and how bright (black for none). Set once a frame by the set on the table, before the room is drawn.
    public void SetScreenLight(Vector3 light, Vector3 facing, Vector3 color)
    {
        Raylib.SetShaderValue(roomShader, locScreenLight, light, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locScreenFacing, facing, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locScreenLightColor, color, ShaderUniformDataType.Vec3);
    }

    public void SetProjectorLights(Vector3 holoLight, Vector3 holoColor, Vector3 lensLight, Vector3 lensColor, float wellRadius)
    {
        Raylib.SetShaderValue(roomShader, locHoloLight, holoLight, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locHoloLightColor, holoColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locLensLight, lensLight, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locLensLightColor, lensColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(roomShader, locWellRadius, wellRadius, ShaderUniformDataType.Float);
    }

    public void Draw(Camera3D camera, float pedestalRadius, ITableSet tableSet)
    {
        Raylib.ClearBackground(new Color(8, 10, 16, 255));    // also clears depth, so the room sorts itself correctly
        Raylib.SetShaderValue(roomShader, locViewPos, camera.Position, ShaderUniformDataType.Vec3);

        Raylib.BeginMode3D(camera);
            DrawFloorAndWall();
            DrawWindow(camera);
            DrawCrest();
            DrawTable();
            DrawRunner();
            DrawChairs();
            Props.Draw(this);
            tableSet.Draw(this);

            // Soft shadows on the table under the pedestal and the radio or TV
            Rlgl.DrawRenderBatchActive();
            Rlgl.DisableDepthMask();
            Rlgl.DisableBackfaceCulling();
            Color shadow = new Color(0, 0, 0, 255);
            DrawSoftDisc(new Vector3(0, TableY + 0.02f, 0), pedestalRadius * 1.1f, pedestalRadius * 1.6f, shadow, 0.55f);
            DrawSoftDisc(tableSet.ShadowCenter, tableSet.ShadowRadius, tableSet.ShadowRadius * 1.73f, shadow, 0.4f);

            // Warm glow on the wall around each lamp, and around the radio's dial or the TV's glass
            Raylib.BeginBlendMode(BlendMode.Additive);
                DrawWallGlow(LampLeft, 5f, LampGlow);
                DrawWallGlow(LampRight, 5f, LampGlow);
                tableSet.DrawGlow();
            Raylib.EndBlendMode();
            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableBackfaceCulling();
            Rlgl.EnableDepthMask();
        Raylib.EndMode3D();
    }

    // ---------------- ROOM ----------------

    private void DrawFloorAndWall()
    {
        Shapes.Box(new Vector3(0, FloorY - 0.5f, 0), new Vector3(120f, 1f, 80f), Floor);
        float wallHeight = 40f;
        Shapes.Box(new Vector3(0, FloorY + wallHeight / 2f, BackWallZ - 0.5f), new Vector3(120f, wallHeight, 1f), Wall);

        // Panel seams: vertical every 6 units, and a band along the bottom
        for (float x = -42f; x <= 42f; x += 6f)
        {
            if (x > WindowLeft - 1f && x < WindowRight + 1f) continue;    // none behind the window
            Shapes.Box(new Vector3(x, FloorY + wallHeight / 2f, BackWallZ + 0.02f), new Vector3(0.15f, wallHeight, 0.05f), WallSeam);
        }
        Shapes.Box(new Vector3(0, -4f, BackWallZ + 0.02f), new Vector3(120f, 0.2f, 0.05f), WallSeam);
    }

    // The view out of the window: the drifting, twinkling stars (through sky.fs), the planet in front of them,
    // then a thick frame.
    private void DrawWindow(Camera3D camera)
    {
        float z = BackWallZ + 0.05f;
        Space.Draw(new Vector4(WindowLeft, WindowBottom, WindowRight, WindowTop), z, SkySlid(camera), Input.GetTime());

        // Frame: top, bottom, sides, and two upright bars dividing the glass into three panes
        float frame = 0.8f, depth = 0.8f, frameZ = BackWallZ + depth / 2f;
        float midX = (WindowLeft + WindowRight) / 2f, midY = (WindowBottom + WindowTop) / 2f;
        float width = WindowRight - WindowLeft, height = WindowTop - WindowBottom;
        Shapes.Box(new Vector3(midX, WindowTop + frame / 2f, frameZ), new Vector3(width + frame * 2f, frame, depth), WindowFrame);
        Shapes.Box(new Vector3(midX, WindowBottom - frame / 2f, frameZ), new Vector3(width + frame * 2f, frame, depth), WindowFrame);
        Shapes.Box(new Vector3(WindowLeft - frame / 2f, midY, frameZ), new Vector3(frame, height, depth), WindowFrame);
        Shapes.Box(new Vector3(WindowRight + frame / 2f, midY, frameZ), new Vector3(frame, height, depth), WindowFrame);
        Shapes.Box(new Vector3(midX - width / 6f, midY, frameZ), new Vector3(0.35f, height, depth * 0.6f), WindowFrame);
        Shapes.Box(new Vector3(midX + width / 6f, midY, frameZ), new Vector3(0.35f, height, depth * 0.6f), WindowFrame);

        // The two lamps: small bright shades, unlit so they always read as glowing
        foreach (Vector3 lamp in new[] { LampLeft, LampRight })
        {
            Raylib.DrawCube(lamp, 0.9f, 1.3f, 0.5f, LampGlow);
            Shapes.Box(lamp + new Vector3(0, -0.8f, -0.2f), new Vector3(0.4f, 0.4f, 0.4f), WindowFrame);
        }
    }

    // The Royal Guild of Fowlers' crest: the bird in its ring (CrestShape), cast in brass and hung on the bare wall.
    private void DrawCrest()
    {
        SetMaterial(RoomMaterial.Brass);
            foreach (Model piece in crest) UnitShapes.ModelTurned(piece, new Vector3(CrestX, CrestY, BackWallZ + CrestDepth / 2f), CrestShape.Standing, RunnerGold);
        SetMaterial(RoomMaterial.Paint);
    }

    // ---------------- TABLE AND CHAIRS ----------------

    private void DrawTable()
    {
        Vector3 c = TableCenter;
        Shapes.Box(c + new Vector3(0, -TableThickness / 2f, 0), new Vector3(TableLength, TableThickness, TableDepth), TableTop);

        float legHeight = TableHeight - TableThickness;
        float legX = TableLength / 2f - 1.5f, legZ = TableDepth / 2f - 1.5f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 leg = new Vector3(c.X + sx * legX, FloorY + legHeight / 2f, c.Z + sz * legZ);
                Shapes.Box(leg, new Vector3(0.9f, legHeight, 0.9f), TableLeg);
            }
        }
    }

    // A red woven runner from the back of the table, under the Birb Cube, and down over the front edge,
    // with gold bands, gold diamonds on the hanging end, and a fringe.
    private void DrawRunner()
    {
        const float Width = 7f, Hang = 3f;
        float back = TableCenter.Z - TableDepth / 2f, front = TableCenter.Z + TableDepth / 2f;
        float y = TableY + 0.02f;
        SetMaterial(RoomMaterial.Cloth);

        Shapes.Box(new Vector3(0, y, (back + front) / 2f), new Vector3(Width, 0.04f, front - back), Runner);
        Shapes.Box(new Vector3(0, TableY - Hang / 2f, front + 0.04f), new Vector3(Width, Hang, 0.06f), Runner);

        // Gold bands across the top, near the front edge
        Shapes.Box(new Vector3(0, y + 0.01f, front - 0.8f), new Vector3(Width - 0.4f, 0.04f, 0.15f), RunnerGold);
        Shapes.Box(new Vector3(0, y + 0.01f, back + 0.8f), new Vector3(Width - 0.4f, 0.04f, 0.15f), RunnerGold);

        // On the hanging end: two bands with a row of diamonds between them
        float faceZ = front + 0.09f;
        Shapes.Box(new Vector3(0, TableY - 0.5f, faceZ), new Vector3(Width - 0.4f, 0.12f, 0.03f), RunnerGold);
        Shapes.Box(new Vector3(0, TableY - Hang + 0.5f, faceZ), new Vector3(Width - 0.4f, 0.12f, 0.03f), RunnerGold);
        for (int i = -2; i <= 2; i++)
        {
            Shapes.Box(new Vector3(i * 1.3f, TableY - Hang / 2f, faceZ), new Vector3(0.6f, 0.6f, 0.03f), RunnerGold, Vector3.UnitZ, 45f);
        }
        for (float x = -Width / 2f + 0.15f; x < Width / 2f; x += 0.3f)
        {
            Shapes.Box(new Vector3(x, TableY - Hang - 0.2f, front + 0.04f), new Vector3(0.06f, 0.4f, 0.06f), RunnerGold);
        }
        SetMaterial(RoomMaterial.Paint);
    }

    // One chair at each end of the table, facing in.
    private void DrawChairs()
    {
        float seatY = FloorY + 6f;
        float leftX = TableCenter.X - TableLength / 2f - 2.5f;
        float rightX = TableCenter.X + TableLength / 2f + 2.5f;
        DrawChair(new Vector3(leftX, seatY, TableCenter.Z), -1);
        DrawChair(new Vector3(rightX, seatY, TableCenter.Z), 1);
    }

    // seat: the middle of the seat's top. backSide: -1 puts the back on the left (-X), 1 on the right.
    private void DrawChair(Vector3 seat, int backSide)
    {
        Shapes.Box(seat + new Vector3(0, -0.25f, 0), new Vector3(4f, 0.5f, 4f), ChairColor);
        Shapes.Box(seat + new Vector3(backSide * 1.8f, 4f, 0), new Vector3(0.4f, 8f, 4f), ChairColor);

        float legHeight = seat.Y - 0.5f - FloorY;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 leg = new Vector3(seat.X + sx * 1.7f, FloorY + legHeight / 2f, seat.Z + sz * 1.7f);
                Shapes.Box(leg, new Vector3(0.35f, legHeight, 0.35f), TableLeg);
            }
        }
    }

    // ---------------- WINDOW VIEW ----------------

    // How far the camera has slid the stars behind the glass, in room units: the direction from the camera to the window,
    // so moving the camera moves the sky the way something far away would.
    private static Vector2 SkySlid(Camera3D camera)
    {
        Vector3 middle = new Vector3((WindowLeft + WindowRight) / 2f, (WindowBottom + WindowTop) / 2f, BackWallZ);
        Vector3 toWindow = middle - camera.Position;
        float across = MathF.Atan2(toWindow.X, -toWindow.Z);
        float up = MathF.Atan2(toWindow.Y, MathF.Sqrt(toWindow.X * toWindow.X + toWindow.Z * toWindow.Z));
        return new Vector2(across, up) * toWindow.Length() * WindowDepth;
    }

    // ---------------- FLAT GLOWS AND SHADOWS ----------------

    private const int RingSegments = 48;

    // A flat ring lying on the table: full strength out to innerRadius, fading to nothing at outerRadius.
    private static void DrawSoftDisc(Vector3 center, float innerRadius, float outerRadius, Color color, float strength)
    {
        Color solid = Raylib.Fade(color, strength), clear = Raylib.Fade(color, 0f);
        Rlgl.Begin(DrawMode.Triangles);
        for (int i = 0; i < RingSegments; i++)
        {
            float a0 = i * MathF.PI * 2f / RingSegments, a1 = (i + 1) * MathF.PI * 2f / RingSegments;
            Vector3 d0 = new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0)), d1 = new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1));

            // Solid middle, then the fading ring
            Vertex(center, solid); Vertex(center + d1 * innerRadius, solid); Vertex(center + d0 * innerRadius, solid);
            Vertex(center + d0 * innerRadius, solid); Vertex(center + d1 * outerRadius, clear); Vertex(center + d0 * outerRadius, clear);
            Vertex(center + d0 * innerRadius, solid); Vertex(center + d1 * innerRadius, solid); Vertex(center + d1 * outerRadius, clear);
        }
        Rlgl.End();
    }

    // A round glow standing up against the back wall, bright in the middle and fading out.
    private static void DrawWallGlow(Vector3 center, float radius, Color color)
    {
        Vector3 c = new Vector3(center.X, center.Y, BackWallZ + 0.08f);
        Color middle = Raylib.Fade(color, 0.35f), edge = Raylib.Fade(color, 0f);
        Rlgl.Begin(DrawMode.Triangles);
        for (int i = 0; i < RingSegments; i++)
        {
            float a0 = i * MathF.PI * 2f / RingSegments, a1 = (i + 1) * MathF.PI * 2f / RingSegments;
            Vertex(c, middle);
            Vertex(c + new Vector3(MathF.Cos(a0), MathF.Sin(a0), 0) * radius, edge);
            Vertex(c + new Vector3(MathF.Cos(a1), MathF.Sin(a1), 0) * radius, edge);
        }
        Rlgl.End();
    }

    private static void Vertex(Vector3 p, Color c)
    {
        Rlgl.Color4ub(c.R, c.G, c.B, c.A);
        Rlgl.Vertex3f(p.X, p.Y, p.Z);
    }
}

// What a part drawn with the room shader is made of (Backdrop.SetMaterial). The numbers match the material
// constants at the top of room.fs; change both together.
public enum RoomMaterial
{
    Paint = 0,       // matte painted metal, plaster, paper: the default
    Walnut = 1,      // oiled walnut with grain
    Brass = 2,       // satin, lathe-turned, slightly tarnished brass (all brass in the room)
    Bakelite = 3,    // glossy phenolic plastic: switch housings, caps, the tablet
    Cloth = 4,       // woven cloth and felt: the runner, the radio's speaker cloth, book covers, the cord
    Glaze = 5,       // glazed pottery, enamel and liquids: the mug, the coffee
    Wax = 6,         // candle wax
    Skin = 7,        // the hands
    Nail = 9,        // the hands' fingernails: skin with a soft gloss
    Satin = 10,      // finely textured black plastic with a soft shine: the control deck
    Veneer = 12,     // a long straight-grained wood front: the control deck
    Lamp = 11,       // clear colored plastic with a lamp inside: the rocker
    Pearl = 8,       // mother-of-pearl and abalone: the inlay on the puck
}
