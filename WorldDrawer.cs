using Raykit;
using System.Numerics;
using Raylib_cs;

// Draws the bird world's contents inside the hologram: floor (with the pool's water), feeders, seed heaps, sprouts, splash droplets, feathers and birds.
// Used by both the main scene pass and the zoo camera. Nothing in here changes the simulation.
// A partial class: the seed is drawn in SeedDrawing.cs (which also owns the grain batches), the sprouts in SproutDrawing.cs,
// the rain (falling drops, and the floor's wet ground, rain rings and puddles) in RainDrawing.cs.
public partial class WorldDrawer
{
    private Shader holoShader;
    private int locIsFloor, locPlainFloor;
    private int locWorldHalfSize;
    private int locFlatShade;
    private int locMoss;
    private int locPoolLobeCount, locPoolLobes, locRippleCount, locRipples, locRippleLife;    // the pool, drawn by the floor (see DrawFloor)
    private readonly Vector3[] poolLobes = new Vector3[Pool.MaxLobes];
    private readonly Vector3[] streamPoints = new Vector3[Pool.MaxStreamPoints];
    private int locStreamCount, locStreamPoints, locStreamSwell;    // the stream, drawn by the floor like the pool
    private readonly Vector4[] ripples = new Vector4[Pool.MaxRipples];

    // The ground wear map (GroundWear) as a two-channel texture, handed to the floor as its second texture (texture1):
    // the first channel is the wear, the second (read as alpha in the shader) the lush grass around rocks
    private Texture2D wearTexture;
    private byte[] wearPixels = Array.Empty<byte>();
    private int wearVersion = -1;
    private double wearUploadedAt = -1.0;
    private const double WearUploadInterval = 0.2;    // seconds of real time between uploads

    private Model floorModel;
    private Model apronModel;    // flat ground in a frame around the world, so the Hologram View's misty margin has ground to fade over
    private float apronWidth;
    private bool floorBuilt = false;

    // How far the apron reaches past the world's edge: as far as the Hologram View's margin can reach out at the widest zoom
    // (the margin is ObserverMargin times the cube's half-width, and zooming out shows the most world per box unit), plus a little.
    // Shared with HologramRenderer, which hands it to the shader as the edge where the ground finally gives out.
    public static float ApronWidth(ViewWindow view) => view.HalfWidth / ViewWindow.ZoomLevels[0] * ViewWindow.ObserverMargin + 2f;
    private int floorVersion = -1;    // Terrain.Version the floor mesh was built from
    private Model featherModel;    // a unit sphere, squashed flat into a vane or thinned into a quill
    public Feather? HoveredFeather;    // the feather under the mouse (set each frame by GameEngine); drawn lifted, bigger and brighter
    public Feeder? HoveredFeeder;      // the feeder a click would select (set each frame by GameEngine); drawn lighter
    private const float FeederHoverLighten = 0.3f;    // how far the hovered feeder moves toward white (the store uses 0.4 on its shelves)
    private Model rockModel;     // a low, faceted sphere; each rock is a few of these squashed together
    private readonly BirbAnimator animator = new BirbAnimator();
    private readonly UnitShapes shapes = new UnitShapes();    // for feeders

    // grain: the shader for seed grains (grain.vs with hologram.fs), see DrawFood
    public void Load(Shader holo, Shader grain, ViewWindow view)
    {
        holoShader = holo;
        locIsFloor = Raylib.GetShaderLocation(holoShader, "isFloor");
        locPlainFloor = Raylib.GetShaderLocation(holoShader, "plainFloor");
        locWorldHalfSize = Raylib.GetShaderLocation(holoShader, "worldHalfSize");
        locFlatShade = Raylib.GetShaderLocation(holoShader, "flatShade");
        locMoss = Raylib.GetShaderLocation(holoShader, "moss");
        locPoolLobeCount = Raylib.GetShaderLocation(holoShader, "poolLobeCount");
        locPoolLobes = Raylib.GetShaderLocation(holoShader, "poolLobes");
        locStreamCount = Raylib.GetShaderLocation(holoShader, "streamCount");
        locStreamPoints = Raylib.GetShaderLocation(holoShader, "streamPts");
        locStreamSwell = Raylib.GetShaderLocation(holoShader, "streamSwell");
        locRippleCount = Raylib.GetShaderLocation(holoShader, "rippleCount");
        locRipples = Raylib.GetShaderLocation(holoShader, "ripples");
        locRippleLife = Raylib.GetShaderLocation(holoShader, "rippleLife");
        FindWeatherUniforms();

        // The floor covers the whole world; the apron carries the ground on past it (see BuildFloor).
        apronWidth = ApronWidth(view);
        BuildFloor();
        grainRoundMesh = Raylib.GenMeshSphere(0.5f, 6, 8);
        grainBlockMesh = Raylib.GenMeshCube(1f, 1f, 1f);
        grainMaterial = Raylib.LoadMaterialDefault();
        grainMaterial.Shader = grain;
        LoadRainMeshes();
        featherModel = Raylib.LoadModelFromMesh(Raylib.GenMeshSphere(0.5f, 8, 12));
        rockModel = Raylib.LoadModelFromMesh(Raylib.GenMeshSphere(0.5f, 6, 9));
        shapes.Load(holoShader);

        Raylib.SetMaterialShader(ref featherModel, 0, ref holo);
        Raylib.SetMaterialShader(ref rockModel, 0, ref holo);
    }

    public void Unload()
    {
        Raylib.UnloadModel(floorModel);
        Raylib.UnloadModel(apronModel);
        if (wearTexture.Id != 0) Raylib.UnloadTexture(wearTexture);
        // The grain material isn't unloaded: that would unload its shader too, which HologramRenderer owns.
        Raylib.UnloadMesh(grainRoundMesh);
        Raylib.UnloadMesh(grainBlockMesh);
        UnloadRainMeshes();
        Raylib.UnloadModel(featherModel);
        Raylib.UnloadModel(rockModel);
        shapes.Unload();
    }

    // Builds the floor from the ground's heights: one flat square on level ground, otherwise a grid of triangles with a normal at
    // every corner so the slopes catch the light. It is drawn in world units and shrunk and moved into the cube by DrawFloor,
    // so one mesh serves every zoom and pan. Rebuilt only when the ground changes (a new world, a load, or the pool levelling it).
    private void BuildFloor()
    {
        if (floorBuilt)
        {
            Raylib.UnloadModel(floorModel);
            Raylib.UnloadModel(apronModel);
        }
        apronModel = BuildApron(World.Instance.HalfSize, apronWidth);

        float half = World.Instance.HalfSize;
        int cells = Terrain.IsFlat ? 1 : (int)MathF.Round(half * 2f / Terrain.Spacing);
        float step = half * 2f / cells;

        Mesh mesh = new Mesh { VertexCount = cells * cells * 6, TriangleCount = cells * cells * 2 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();    // unused by the floor shader, but every vertex gets the full set
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> normals = mesh.NormalsAs<Vector3>();
        Span<Vector2> texCoords = mesh.TexCoordsAs<Vector2>();
        texCoords.Clear();

        // The six corners of one square (two triangles) as (step in X, step in Z), counter-clockwise seen from above
        ReadOnlySpan<int> cornerX = stackalloc int[] { 0, 0, 1, 1, 0, 1 };
        ReadOnlySpan<int> cornerZ = stackalloc int[] { 0, 1, 0, 0, 1, 1 };

        int v = 0;
        for (int ix = 0; ix < cells; ix++)
        {
            for (int iz = 0; iz < cells; iz++)
            {
                for (int k = 0; k < 6; k++)
                {
                    float x = -half + (ix + cornerX[k]) * step;
                    float z = -half + (iz + cornerZ[k]) * step;
                    vertices[v] = new Vector3(x, Terrain.SurfaceAt(x, z), z);    // the water is drawn as a flat surface; the bed under it is never seen
                    normals[v] = Terrain.NormalAt(x, z);
                    v++;
                }
            }
        }

        Raylib.UploadMesh(ref mesh, false);
        floorModel = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref floorModel, 0, ref holoShader);
        if (wearTexture.Id != 0) Raylib.SetMaterialTexture(ref floorModel, 0, MaterialMapIndex.Metalness, ref wearTexture);
        floorBuilt = true;
        floorVersion = Terrain.Version;
    }

    // The apron: four flat rectangles around the world, level with its edge (the terrain is flattened to 0 there). Level ground,
    // no normals to vary, so it is a handful of big triangles. It gets the floor's shader, which leaves wear and the pool out of it.
    private Model BuildApron(float half, float width)
    {
        float outer = half + width;
        // Each rectangle as (minX, minZ, maxX, maxZ): the north and south strips run the full width, the east and west ones fill between
        float[,] strips =
        {
            { -outer, -outer, outer, -half },
            { -outer, half, outer, outer },
            { -outer, -half, -half, half },
            { half, -half, outer, half },
        };

        Mesh mesh = new Mesh { VertexCount = 4 * 6, TriangleCount = 4 * 2 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocTexCoords();
        Span<Vector3> vertices = mesh.VerticesAs<Vector3>();
        Span<Vector3> normals = mesh.NormalsAs<Vector3>();
        Span<Vector2> texCoords = mesh.TexCoordsAs<Vector2>();
        texCoords.Clear();

        // Same corner order as the floor: counter-clockwise seen from above
        ReadOnlySpan<int> cornerX = stackalloc int[] { 0, 0, 1, 1, 0, 1 };
        ReadOnlySpan<int> cornerZ = stackalloc int[] { 0, 1, 0, 0, 1, 1 };
        int v = 0;
        for (int s = 0; s < 4; s++)
        {
            for (int k = 0; k < 6; k++)
            {
                float x = cornerX[k] == 0 ? strips[s, 0] : strips[s, 2];
                float z = cornerZ[k] == 0 ? strips[s, 1] : strips[s, 3];
                vertices[v] = new Vector3(x, 0f, z);
                normals[v] = Vector3.UnitY;
                v++;
            }
        }

        Raylib.UploadMesh(ref mesh, false);
        Model model = Raylib.LoadModelFromMesh(mesh);
        Raylib.SetMaterialShader(ref model, 0, ref holoShader);
        return model;
    }

    // plain: the Birb Designer's floor, level and bare (a dark grid) so the birb being made stands out from grass and water.
    public void DrawFloor(ViewWindow view, bool plain = false)
    {
        if (floorVersion != Terrain.Version) BuildFloor();
        RefreshWearTexture(GameEngine.Instance.Wear);
        SetPoolUniforms();
        SetWeatherUniforms();
        Raylib.SetShaderValue(holoShader, locWorldHalfSize, World.Instance.HalfSize, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(holoShader, locIsFloor, 1, ShaderUniformDataType.Int);
        Raylib.SetShaderValue(holoShader, locPlainFloor, plain ? 1 : 0, ShaderUniformDataType.Int);
        // The mesh is in world units: shrunk by the zoom, then moved and turned the same way everything else is (ToLocal, BoxToScene).
        Vector3 floorAt = view.BoxToScene(view.ToLocal(Vector3.Zero));
        Raylib.DrawModelEx(floorModel, floorAt, Vector3.UnitY, view.YawDegrees, new Vector3(view.Zoom, plain ? 0.001f : view.Zoom, view.Zoom), Color.White);    // plain: squashed flat
        DrawStats.CountModel();

        // The ground past the world's edge, only while standing in the garden (the room view's walls cut it off anyway)
        if (view.Immersion > 0.001f)
        {
            Raylib.DrawModelEx(apronModel, floorAt, Vector3.UnitY, view.YawDegrees, new Vector3(view.Zoom), Color.White);
            DrawStats.CountModel();
        }
        Raylib.SetShaderValue(holoShader, locIsFloor, 0, ShaderUniformDataType.Int);
    }

    // Hands the floor shader the pool's shape and its ripple rings (hologram.fs draws the water as part of the floor).
    private void SetPoolUniforms()
    {
        Pool? pool = Pool.Current;
        int lobeCount = pool?.Lobes.Count ?? 0;
        int rippleCount = pool != null ? Math.Min(pool.Ripples.Count, Pool.MaxRipples) : 0;
        for (int i = 0; i < lobeCount; i++)
        {
            Pool.Lobe lobe = pool!.Lobes[i];
            poolLobes[i] = new Vector3(lobe.Center.X, lobe.Center.Y, lobe.Radius);
        }
        for (int i = 0; i < rippleCount; i++)
        {
            Pool.Ripple ripple = pool!.Ripples[i];
            ripples[i] = new Vector4(ripple.Spot.X, ripple.Spot.Y, ripple.Age, ripple.Strength);
        }

        int streamCount = pool?.Stream.Count ?? 0;
        for (int i = 0; i < streamCount; i++)
        {
            Pool.StreamPoint point = pool!.Stream[i];
            streamPoints[i] = new Vector3(point.Spot.X, point.Spot.Y, point.Radius);
        }
        Raylib.SetShaderValue(holoShader, locStreamCount, streamCount, ShaderUniformDataType.Int);
        if (streamCount > 0) Raylib.SetShaderValueV(holoShader, locStreamPoints, streamPoints, ShaderUniformDataType.Vec3, streamCount);
        Raylib.SetShaderValue(holoShader, locStreamSwell, Pool.Swell, ShaderUniformDataType.Float);

        Raylib.SetShaderValue(holoShader, locPoolLobeCount, lobeCount, ShaderUniformDataType.Int);
        if (lobeCount > 0) Raylib.SetShaderValueV(holoShader, locPoolLobes, poolLobes, ShaderUniformDataType.Vec3, lobeCount);
        Raylib.SetShaderValue(holoShader, locRippleCount, rippleCount, ShaderUniformDataType.Int);
        if (rippleCount > 0) Raylib.SetShaderValueV(holoShader, locRipples, ripples, ShaderUniformDataType.Vec4, rippleCount);
        Raylib.SetShaderValue(holoShader, locRippleLife, Pool.RippleLife, ShaderUniformDataType.Float);
    }

    // Copies the wear map into its texture when it has changed (a few times a second at most).
    // Made, or made again, when the grid's size doesn't match the texture.
    private void RefreshWearTexture(GroundWear wear)
    {
        if (wear.Size == 0) return;

        if (wearTexture.Id == 0 || wearTexture.Width != wear.Size)
        {
            if (wearTexture.Id != 0) Raylib.UnloadTexture(wearTexture);
            Image image = Raylib.GenImageColor(wear.Size, wear.Size, Color.Black);
            Raylib.ImageFormat(ref image, PixelFormat.UncompressedGrayAlpha);
            wearTexture = Raylib.LoadTextureFromImage(image);
            Raylib.UnloadImage(image);
            Raylib.SetTextureFilter(wearTexture, TextureFilter.Bilinear);
            Raylib.SetTextureWrap(wearTexture, TextureWrap.Clamp);
            Raylib.SetMaterialTexture(ref floorModel, 0, MaterialMapIndex.Metalness, ref wearTexture);
            wearPixels = new byte[wear.Size * wear.Size * 2];
            wearVersion = -1;
        }

        double now = Input.GetTime();
        if (wear.Version == wearVersion || now - wearUploadedAt < WearUploadInterval) return;

        float[] cells = wear.Cells;
        float[] lush = wear.Lush;
        for (int i = 0; i < cells.Length; i++)
        {
            wearPixels[i * 2] = (byte)(cells[i] * 255f);
            wearPixels[i * 2 + 1] = (byte)(lush[i] * 255f);
        }
        Raylib.UpdateTexture(wearTexture, wearPixels);
        wearVersion = wear.Version;
        wearUploadedAt = now;
    }

    // Everything standing on the floor. ringColor is the ring under the selected bird or feeder.
    // eye is the camera's position in box space (the rain thins out near it, see RainDrawing.cs).
    public void DrawContents(ViewWindow view, Vector3 eye, Bird? selected, Bird? hovered, Color ringColor)
    {
        DrawRocks(view);
        DrawSpringStones(view);
        DrawFeeders(view, ringColor);
        DrawFood(view, eye);
        DrawFeathers(view);
        DrawBirds(view, selected, hovered, ringColor);
        DrawPourBucket(view, ringColor);
    }

    private const float NearlyFull = 0.85f;        // the landing ring starts turning amber at this share of a feeder's capacity
    private static readonly Color WarnAmber = new Color(255, 170, 60, 255);

    // The seed bucket hanging over the garden (Pouring): see-through so its seed shows, tipping about its lip as it
    // pours, with a dotted drop line and a ring where the seed will land (around the feeder if it'll land in one).
    private void DrawPourBucket(ViewWindow view, Color ringColor)
    {
        GameEngine engine = GameEngine.Instance;
        Pouring pour = engine.Pour;
        if (pour.Shown < 0.02f) return;
        SeedBucket bucket = engine.Bucket.Bucket;
        float shown = pour.Shown;

        // The lip over the landing spot stays put; the bucket swings around it as it tips toward screen left
        float angle = pour.Tip * 105f * Raylib.DEG2RAD;
        Vector3 up = new Vector3(-MathF.Sin(angle), MathF.Cos(angle), 0f);
        Vector3 side = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f);
        Vector3 lip = view.BoxToScene(new Vector3(pour.Spot.X, pour.Lip(view), pour.Spot.Z));
        Vector3 mouth = lip + side * Pouring.BucketRadius;
        Vector3 bottom = mouth - up * Pouring.BucketHeight;

        float fill = bucket.Total / SeedBucket.Capacity;
        if (fill > 0.01f)
        {
            Color seed = bucket.NextColor();
            shapes.CylinderAlong(bottom + up * 0.02f, up, Pouring.BucketRadius * 0.9f, Pouring.BucketHeight * 0.95f * fill,
                                 new Color(seed.R, seed.G, seed.B, (byte)(200 * shown)));
        }
        Color shell = new Color((byte)200, (byte)245, (byte)240, (byte)(90 * shown));
        shapes.CylinderAlong(bottom, up, Pouring.BucketRadius, Pouring.BucketHeight, shell);
        shapes.CylinderAlong(mouth - up * 0.06f, up, Pouring.BucketRadius * 1.08f, 0.06f, new Color((byte)220, (byte)255, (byte)250, (byte)(170 * shown)));

        // The wire handle, an arc over the mouth from one side to the other
        Vector3 across = new Vector3(0f, 0f, Pouring.BucketRadius);
        for (int i = 0; i <= 10; i++)
        {
            float t = i / 10f * MathF.PI;
            Vector3 p = mouth + across * MathF.Cos(t) + up * (Pouring.BucketRadius * 0.85f * MathF.Sin(t));
            shapes.Ball(p, new Vector3(0.028f), new Color((byte)220, (byte)255, (byte)250, (byte)(160 * shown)));
        }

        // Where it lands: a dotted line down from the lip, and a ring on the ground or around the feeder
        Color ring = new Color(ringColor.R, ringColor.G, ringColor.B, (byte)(220 * shown));
        Vector3 ground;
        float ringRadius;
        if (pour.Target is Feeder feeder)
        {
            ground = view.BoxToScene(view.ToLocal(feeder.Position + new Vector3(0f, feeder.Info.CatchHeight, 0f)));
            ringRadius = feeder.Info.CatchRadius * view.Zoom;

            // A feeder that's nearly full turns the ring amber; a full one pulses it
            float full = feeder.Held / feeder.Info.Capacity;
            if (full >= NearlyFull)
            {
                float warn = MathEx.Smooth(NearlyFull, 1f, full);
                if (full >= 0.99f) warn *= 0.65f + 0.35f * MathF.Sin((float)Input.GetTime() * 8f);
                ring = Palette.Mix(ring, new Color(WarnAmber.R, WarnAmber.G, WarnAmber.B, ring.A), warn);
            }
        }
        else
        {
            ground = view.BoxToScene(pour.Spot);
            ringRadius = 0.3f * view.Zoom;
        }
        ground.Y += 0.03f;
        Raylib.DrawCircle3D(ground, ringRadius, Vector3.UnitX, 90f, ring);
        Raylib.DrawCircle3D(ground, ringRadius * 0.55f, Vector3.UnitX, 90f, new Color(ring.R, ring.G, ring.B, (byte)(ring.A / 2)));
        Vector3 dropTop = view.BoxToScene(new Vector3(pour.Spot.X, pour.Lip(view), pour.Spot.Z));
        float drop = dropTop.Y - ground.Y;
        for (float d = 0.1f; d < drop - 0.1f; d += 0.3f)
        {
            Raylib.DrawLine3D(new Vector3(dropTop.X, dropTop.Y - d, dropTop.Z), new Vector3(dropTop.X, dropTop.Y - d - 0.14f, dropTop.Z),
                              new Color(ring.R, ring.G, ring.B, (byte)(ring.A / 2)));
        }
    }

    // A rock is one squashed dome (its true shape, see Rock.HeightAt) with a few lower lumps around its sides,
    // all faceted like the birbs. Lumps, turn, shade and how mossy its top is come from the rock's Look,
    // so each rock always looks the same. The moss itself is drawn by hologram.fs.
    private static readonly Color StoneColor = new Color(120, 114, 104, 255);
    private const float MossMin = 0.4f, MossMax = 1f;

    private void DrawRocks(ViewWindow view)
    {
        Raylib.SetShaderValue(holoShader, locFlatShade, 1, ShaderUniformDataType.Int);
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            if (!view.IsShown(rock.Position, rock.Radius + 0.5f)) continue;

            Vector3 local = view.ToLocal(rock.Position);
            int look = rock.Look;
            float shade = Rng.Fixed(look, 0, 0, 1) * 0.3f - 0.15f;
            Color stone = Raylib.ColorBrightness(Palette.Mix(StoneColor, new Color(150, 128, 104, 255), Rng.Fixed(look, 0, 0, 2) * 0.6f), shade);
            float turn = Rng.Fixed(look, 0, 0, 3) * 360f;
            float moss = float.Lerp(MossMin, MossMax, Rng.Fixed(look, 2, 0, 0));
            Raylib.SetShaderValue(holoShader, locMoss, moss, ShaderUniformDataType.Float);

            Vector3 dome = new Vector3(rock.Radius * 2f, rock.Height * 2f, rock.Radius * 2f);
            Raylib.DrawModelEx(rockModel, view.BoxToScene(local), Vector3.UnitY, turn + view.YawDegrees, dome * view.Zoom, stone);
            DrawStats.CountModel();

            int lumps = 2 + (int)(Rng.Fixed(look, 1, 0, 0) * 2f);
            for (int i = 0; i < lumps; i++)
            {
                float angle = (Rng.Fixed(look, 1, i, 1) + i / (float)lumps) * MathF.PI * 2f;
                float distance = rock.Radius * (0.45f + 0.15f * Rng.Fixed(look, 1, i, 2));
                float lumpRadius = rock.Radius * (0.4f + 0.15f * Rng.Fixed(look, 1, i, 3));
                float lumpHeight = rock.Height * (0.55f + 0.2f * Rng.Fixed(look, 1, i, 4));
                float lumpShade = Rng.Fixed(look, 1, i, 5) * 0.16f - 0.08f;

                Vector3 offset = new Vector3(MathF.Cos(angle) * distance, 0f, MathF.Sin(angle) * distance);
                Vector3 size = new Vector3(lumpRadius * 2f, lumpHeight * 2f, lumpRadius * 2f);
                Raylib.DrawModelEx(rockModel, view.BoxToScene(local + offset * view.Zoom), Vector3.UnitY,
                                   turn + i * 47f + view.YawDegrees, size * view.Zoom, Raylib.ColorBrightness(stone, lumpShade));
                DrawStats.CountModel();
            }
        }
        Raylib.SetShaderValue(holoShader, locFlatShade, 0, ShaderUniformDataType.Int);
        Raylib.SetShaderValue(holoShader, locMoss, 0f, ShaderUniformDataType.Float);
    }

    // An old save's spring: a loose ring of small stones round the stream's head, open on the downstream side where the water leaves.
    // Pure decoration (birds walk through them); where they lie comes from the spring's position, so they never move.
    private const int SpringStones = 6;
    private const float SpringStoneRing = 0.95f;    // how far from the spring's middle the stones lie
    private void DrawSpringStones(ViewWindow view)
    {
        // Only an old save's stream has a spring; a 5.32 creek flows in from the fog
        if (Pool.Current is not Pool pool || pool.Spring is not Vector2 spring) return;

        if (!view.IsShown(new Vector3(spring.X, 0f, spring.Y), SpringStoneRing + 1f)) return;
        Vector2 downstream = Vector2.Normalize(pool.Stream[1].Spot - spring);
        float open = MathF.Atan2(downstream.Y, downstream.X);    // the gap in the ring points this way
        int look = (int)(spring.X * 73f + spring.Y * 31f);

        Raylib.SetShaderValue(holoShader, locFlatShade, 1, ShaderUniformDataType.Int);
        for (int i = 0; i < SpringStones; i++)
        {
            const float Gap = 0.8f;    // half-angle left open, in radians
            float angle = open + Gap + (MathF.Tau - 2f * Gap) * (i + 0.5f) / SpringStones + (Rng.Fixed(look, 3, i, 0) - 0.5f) * 0.3f;
            float ring = SpringStoneRing * (0.9f + 0.25f * Rng.Fixed(look, 3, i, 1));
            float x = spring.X + MathF.Cos(angle) * ring, z = spring.Y + MathF.Sin(angle) * ring;
            float radius = 0.14f + 0.1f * Rng.Fixed(look, 3, i, 2);

            Vector3 world = new Vector3(x, Terrain.SurfaceAt(x, z), z);
            Color stone = Raylib.ColorBrightness(StoneColor, Rng.Fixed(look, 3, i, 3) * 0.3f - 0.15f);
            Vector3 size = new Vector3(radius * 2f, radius * 1.1f, radius * 2f);
            Raylib.DrawModelEx(rockModel, view.BoxToScene(view.ToLocal(world)), Vector3.UnitY,
                               Rng.Fixed(look, 3, i, 4) * 360f + view.YawDegrees, size * view.Zoom, stone);
            DrawStats.CountModel();
        }
        Raylib.SetShaderValue(holoShader, locFlatShade, 0, ShaderUniformDataType.Int);
    }

    // Feeders standing in view (a ring under the selected one, the hovered one lighter), plus the see-through one following the mouse while placing.
    // The tube's stripes, one per run of the same seed, bottom first (layers are bottom first). Reused, never reallocated.
    private readonly List<(Color Color, float Share)> tubeBands = new();

    private void FillTubeBands(Feeder feeder)
    {
        tubeBands.Clear();
        float held = feeder.Held;
        if (feeder.Seed == null || held <= 0.001f) return;
        SeedType? last = null;
        foreach (SeedLayer layer in feeder.Seed.Layers)
        {
            float share = layer.Amount / held;
            if (layer.Seed == last) tubeBands[^1] = (tubeBands[^1].Color, tubeBands[^1].Share + share);
            else tubeBands.Add((Seeds.Get(layer.Seed).Color, share));
            last = layer.Seed;
        }
    }

    private void DrawFeeders(ViewWindow view, Color ringColor)
    {
        GameEngine engine = GameEngine.Instance;
        foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>())
        {
            if (!view.IsShown(feeder.Position, feeder.Info.FootRadius + 0.5f)) continue;

            float fill = Math.Clamp(feeder.ShownHeld / feeder.Info.Capacity - feeder.Slump, 0f, 1f);
            Color seedColor = feeder.Seed != null ? Seeds.Get(feeder.Seed.MainSeed).Color : Color.Blank;
            Vector3 scenePos = view.BoxToScene(view.ToLocal(feeder.Position));
            if (feeder.Style == FeederStyle.Tube) FillTubeBands(feeder);
            FeederModel.Draw(shapes, scenePos, view.Zoom * Feeders.WorldScale, view.YawDegrees,
                             feeder.Style, fill, seedColor, Color.White, lighten: feeder == HoveredFeeder ? FeederHoverLighten : 0f,
                             bands: feeder.Style == FeederStyle.Tube ? tubeBands : null);

            if (feeder == engine.SelectedFeeder)
            {
                float ringRadius = (feeder.Info.FootRadius + 0.25f) * view.Zoom;
                Raylib.DrawCircle3D(scenePos + new Vector3(0f, 0.02f, 0f), ringRadius, Vector3.UnitX, 90f, ringColor);
            }
        }

        // The engine works out where the mouse points on the floor; null when it isn't over the clear floor.
        Feeder? carried = engine.Placer.Carried;
        if (carried != null && engine.PlacingSpot != null)
        {
            Color ghost = new Color(160, 255, 240, 130);
            FeederModel.Draw(shapes, view.BoxToScene(engine.PlacingSpot.Value), view.Zoom * Feeders.WorldScale, view.YawDegrees,
                             carried.Style, carried.Held / carried.Info.Capacity, Color.White, ghost);
        }
    }

    private const float HoverGrow = 1.25f, HoverLift = 0.12f, HoverBrighten = 0.45f;    // the hovered feather: size, height in box units, paleness

    // Feathers: a flat oval vane in the species' color with a paler quill down the middle. They rock as they fall
    // and lie flat once landed, each pointing its own way (turned with the view so they stay put on the ground).
    private void DrawFeathers(ViewWindow view)
    {
        foreach (Feather feather in World.Instance.GetAllEntities<Feather>())
        {
            if (!view.IsShown(feather.Position, 0.5f)) continue;

            Vector3 at = view.BoxToScene(view.ToLocal(feather.Position));
            Matrix4x4 turn = Raymath.MatrixMultiply(Raymath.MatrixRotateX(feather.Tilt), Raymath.MatrixRotateY(feather.Heading + view.Yaw));
            int alpha = (int)(255 * feather.Alpha);

            // Under the mouse: a little bigger, floating above the dirt and paler, so it reads as clickable
            bool hover = feather == HoveredFeather;
            float grow = hover ? HoverGrow : 1f;
            if (hover) at.Y += HoverLift * view.Zoom;

            Color species = hover ? Palette.Mix(feather.Species.Color, Color.White, HoverBrighten) : feather.Species.Color;
            featherModel.Transform = Raymath.MatrixMultiply(Raymath.MatrixScale(Feather.Length * grow, Feather.Thickness * grow, Feather.Width * grow), turn);
            Raylib.DrawModel(featherModel, at, view.Zoom, new Color(species.R, species.G, species.B, alpha));

            featherModel.Transform = Raymath.MatrixMultiply(Raymath.MatrixScale(Feather.Length * 1.05f * grow, Feather.Thickness * 1.6f * grow, Feather.Thickness * 1.6f * grow), turn);
            Raylib.DrawModel(featherModel, at, view.Zoom, new Color(235, 235, 225, alpha));
            DrawStats.CountModel();
            DrawStats.CountModel();
        }
    }

    private void DrawBirds(ViewWindow view, Bird? selected, Bird? hovered, Color ringColor)
    {
        // Animation follows simulation time, so it freezes when paused and speeds up with the sim.
        GameEngine engine = GameEngine.Instance;
        float animDt = engine.Paused ? 0f : Input.GetFrameTime() * engine.SimSpeed;

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (!view.IsShown(bird.Position, 0.5f)) continue;

            BirbMotion motion = animator.Animate(bird, animDt);
            Vector3 scenePos = view.BoxToScene(view.ToLocal(bird.Position)) + new Vector3(0f, motion.Bounce * view.Zoom, 0f);
            Color tint = bird.Plumage;
            if (bird == selected) tint = Palette.Multiply(tint, new Color(150, 200, 255, 255));
            else if (bird == hovered) tint = Palette.Multiply(tint, new Color(200, 230, 255, 255));

            BirbBuilder.Draw(bird.Shape, scenePos, bird.Heading + view.Yaw, bird.Size * view.Zoom, tint, motion);

            if (bird == selected)
            {
                float feet = (bird.Mover.IsPerched ? bird.Position.Y - bird.GroundY : Terrain.HeightAt(bird.Position)) * view.Zoom;    // on the ground, or on top of the rock
                Vector3 ringPos = new Vector3(scenePos.X, 0.02f + feet, scenePos.Z);
                Raylib.DrawCircle3D(ringPos, bird.FootprintRadius * 1.1f * view.Zoom, Vector3.UnitX, 90f, ringColor);
            }
        }
        animator.ForgetUnseen();
    }
}
