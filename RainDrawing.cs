using System.Numerics;
using Raylib_cs;

// The rain, the fourth part of WorldDrawer (4.96, Step 10b). Two things:
//  - the floor shader's weather: how hard it's raining (rain rings on the pool and puddles), how wet the ground is
//    (darker dirt), and the puddles themselves (see Puddles.cs and hologram.fs);
//  - the falling drops: tapered streaks that fall through the cube and throw up a small crown where they land, some
//    with a droplet or two bouncing off it (none on the water, where the floor's rain rings show the hit).
//    They live in box space, so rain looks the same at every zoom and while panning; the fog swallows them at the walls
//    and the ceiling. Where each drop is comes from the weather's rain clock and the drop's number, so nothing is stored
//    and the drops freeze while the game is paused.
//    The streak and crown shapes are Blender meshes in resources/rain/ (tools/blender/make_rain_parts.py), each drawn
//    as one instanced batch through the grain shader; the bounce droplets go into the round grain batch.
//    5.46.0: the rain slants with the wind (Weather.Wind), harder in a storm and in gusts, and a storm's rain comes in
//    moving sheets, denser and thinner bands sweeping downwind.
//    Near the eye (standing in the garden in the Hologram View) drops shrink, so none is ever bigger on screen than one
//    NearSizeCap away, and they fade out entirely as they come within NearVanish (5.07, bug B2: they were tall columns).
public partial class WorldDrawer
{
    // THE DROPS (box units and seconds)
    private const int RainDrops = 420;                 // drops in the cube in steady rain (drizzle: a share)
    private const float StormDrops = 0.6f;             // a full thunderstorm has this many more again
    private const float RainFallSpeed = 9f;            // box units a second, give or take 15%
    private const float StreakLength = 0.3f, StreakWidth = 0.022f;    // the streak is widest at its head, a point at its tail
    private static readonly Vector3 RainColor = new Vector3(0.62f, 0.72f, 0.82f);
    private static readonly Vector3 SplatColor = new Vector3(0.70f, 0.80f, 0.88f);

    // THE WIND (sideways speed as a share of the fall speed)
    private const float SlantCalm = 0.1f;              // plain rain leans a little
    private const float SlantStorm = 0.45f;            // a full storm leans hard
    private const float GustExtra = 0.6f;              // a gust leans it this much more again
    private const float GustRate = 0.5f;               // how quickly gusts come and go (higher is quicker)

    // STORM SHEETS (only as a storm builds; plain rain falls evenly)
    private const float SheetSpacing = 3f;             // box units between one dense band and the next
    private const float SheetSpeed = 1.6f;             // box units a second the bands sweep downwind
    private const float SheetThinning = 0.7f;          // in a full storm, the thinnest part of a band loses this share of drops

    // THE LANDING
    private const float SplatTime = 0.16f;             // how long a drop's crown and droplets last on the ground
    private const float CrownWidth = 0.08f, CrownHeight = 0.055f;    // the crown at its tallest
    private const float CrownSpread = 0.7f;            // the crown widens by this share while it rises and falls
    private const float BounceShare = 0.4f;            // share of landings that throw droplets
    private const int BounceDroplets = 2;
    private const float BounceUp = 0.75f, BounceOut = 0.45f, BounceFall = 14f;    // box units a second, and per second squared
    private const float BounceSize = 0.014f;

    // NEAR THE EYE (box units from the camera)
    private const float NearSizeCap = 3f;       // closer than this, a drop shrinks so it looks no bigger than one this far away
    private const float NearVanish = 0.5f;      // closer than this, it's gone (it shrinks away between this and twice this)

    private const string RainFolder = "rain";

    private int locRain, locGroundWet, locPuddleCount, locPuddles;
    private readonly Vector4[] puddleData = new Vector4[Puddles.MaxPuddles];

    // The streak and crown meshes, and their batches (filled by AddGrain, drawn by DrawRainBatches)
    private Model streakModel, splashModel;
    private Mesh streakMesh, splashMesh;
    private bool streakLoaded, splashLoaded;    // false: a plain stand-in mesh, because the .glb file is missing
    private Matrix4x4[] streakBatch = new Matrix4x4[512];
    private Matrix4x4[] splashBatch = new Matrix4x4[256];
    private int streakCount, splashCount;

    private void FindWeatherUniforms()
    {
        locRain = Raylib.GetShaderLocation(holoShader, "rain");
        locGroundWet = Raylib.GetShaderLocation(holoShader, "groundWet");
        locPuddleCount = Raylib.GetShaderLocation(holoShader, "puddleCount");
        locPuddles = Raylib.GetShaderLocation(holoShader, "puddles");
    }

    // Loads the Blender streak and crown; a missing file gets a plain stand-in (a thin block, a flat disc) and a log line.
    private void LoadRainMeshes()
    {
        streakLoaded = LoadRainMesh("rain_streak", out streakModel, out streakMesh);
        if (!streakLoaded) streakMesh = Raylib.GenMeshCube(1f, 1f, 1f);
        splashLoaded = LoadRainMesh("rain_splash", out splashModel, out splashMesh);
        if (!splashLoaded) splashMesh = Raylib.GenMeshCylinder(0.5f, 1f, 8);
    }

    private static bool LoadRainMesh(string name, out Model model, out Mesh mesh)
    {
        string file = Assets.PathTo(Path.Combine(RainFolder, name + ".glb"));
        model = default;
        mesh = default;
        if (!File.Exists(file))
        {
            EventLog.Add($"Rain mesh {name}.glb is missing from resources/{RainFolder}; using a plain shape instead.");
            return false;
        }
        model = Raylib.LoadModel(file);
        if (model.MeshCount == 0) return false;
        mesh = model.MeshesAsSpan()[0];
        return true;
    }

    private void UnloadRainMeshes()
    {
        if (streakLoaded) Raylib.UnloadModel(streakModel); else Raylib.UnloadMesh(streakMesh);
        if (splashLoaded) Raylib.UnloadModel(splashModel); else Raylib.UnloadMesh(splashMesh);
    }

    // Draws this frame's streaks and crowns, one instanced draw each.
    private void DrawRainBatches()
    {
        if (streakCount > 0)
        {
            Raylib.DrawMeshInstanced(streakMesh, grainMaterial, streakBatch, streakCount);
            DrawStats.CountModel();
        }
        if (splashCount > 0)
        {
            Raylib.DrawMeshInstanced(splashMesh, grainMaterial, splashBatch, splashCount);
            DrawStats.CountModel();
        }
    }

    // Hands the floor shader the rain, the ground's wetness and each puddle (spot, full size, how full).
    private void SetWeatherUniforms()
    {
        Weather weather = Weather.Instance;
        IReadOnlyList<Puddle> puddles = weather.Puddles.All;
        int count = Math.Min(puddles.Count, Puddles.MaxPuddles);
        for (int i = 0; i < count; i++)
        {
            Puddle p = puddles[i];
            puddleData[i] = new Vector4(p.Spot.X, p.Spot.Y, p.Size, p.Fill);
        }

        Raylib.SetShaderValue(holoShader, locRain, weather.Rain, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(holoShader, locGroundWet, weather.GroundWet, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(holoShader, locPuddleCount, count, ShaderUniformDataType.Int);
        if (count > 0) Raylib.SetShaderValueV(holoShader, locPuddles, puddleData, ShaderUniformDataType.Vec4, count);
    }

    // Each drop falls from the ceiling to its landing spot at its own speed, blown sideways by the wind, throws up a crown,
    // then starts again somewhere new. More drops fall the harder it rains (the first ones in the list always fall,
    // so they don't jump about). In a storm, drops in the thin part of a passing sheet sit that fall out.
    private void AddRain(ViewWindow view, Vector3 eye)
    {
        Weather weather = Weather.Instance;
        // In the Hologram View rain also falls on the misty margin past the walls, with more drops so it's just as dense
        float spread = view.ShownReach;
        int count = (int)(RainDrops * weather.Rain * (1f + StormDrops * weather.Storm) * spread * spread);
        if (count == 0) return;

        float top = view.Height;
        float reach = view.HalfWidth * 0.98f * spread;
        float clock = weather.RainClock;
        float storm = weather.Storm;

        // The wind's lean right now (box space has the world's directions), and the streak turned to match it
        Vector2 wind = weather.Wind;
        float slant = (SlantCalm + (SlantStorm - SlantCalm) * storm) * (1f + GustExtra * Gust(clock));
        Vector3 tail = Vector3.Normalize(new Vector3(-wind.X * slant, 1f, -wind.Y * slant));
        Quaternion lean = TurnUpTo(tail);
        Vector3 streak = new Vector3(StreakWidth, StreakLength, StreakWidth);

        for (int i = 0; i < count; i++)
        {
            float speed = RainFallSpeed * (0.85f + 0.3f * Rng.Fixed(i, 0, 0, 91));
            float fallTime = top / speed;
            float round = clock / (fallTime + SplatTime) + Rng.Fixed(i, 0, 0, 92);    // which fall this is, and how far along
            int k = (int)MathF.Floor(round);
            float since = (round - k) * (fallTime + SplatTime);                       // seconds into this fall
            float x = (Rng.Fixed(i, k, 1, 93) * 2f - 1f) * reach;                     // where it lands
            float z = (Rng.Fixed(i, k, 2, 93) * 2f - 1f) * reach;

            if (storm > 0f && Rng.Fixed(i, k, 3, 93) > SheetKeep(x, z, wind, clock, storm)) continue;

            if (since < fallTime)
            {
                // Still falling: upwind of its landing spot by however far the wind has yet to carry it
                float drift = slant * speed * (fallTime - since);
                Vector3 head = new Vector3(x - wind.X * drift, top - since * speed, z - wind.Y * drift);
                float near = NearShrink(Vector3.Distance(head, eye));
                if (near <= 0f) continue;
                AddGrain(GrainMesh.Streak, head, lean, streak * near, RainColor, view);
                continue;
            }

            // Landed (on the water the rain rings show it instead)
            Vector3 world = view.ToWorld(new Vector3(x, 0f, z));
            if (Pool.IsWater(world)) continue;
            Vector3 ground = new Vector3(x, Terrain.HeightAt(world) * view.Zoom + 0.01f, z);
            float shrink = NearShrink(Vector3.Distance(ground, eye));
            if (shrink <= 0f) continue;
            float after = since - fallTime;
            AddCrown(ground, after / SplatTime, shrink, view);
            if (Rng.Fixed(i, k, 4, 93) < BounceShare) AddBounce(ground, after, i, k, shrink, view);
        }
    }

    // The crown: rises and falls once while it widens.
    private void AddCrown(Vector3 ground, float t, float shrink, ViewWindow view)
    {
        float height = CrownHeight * MathF.Sin(MathF.PI * t) * shrink;
        if (height < 0.002f) return;
        float width = CrownWidth * (1f - CrownSpread * 0.5f + CrownSpread * t) * shrink;
        AddGrain(GrainMesh.Splash, ground, Quaternion.Identity, new Vector3(width, height, width), SplatColor, view);
    }

    // A droplet or two thrown up and out from the crown, falling back before the crown is gone.
    private void AddBounce(Vector3 ground, float after, int drop, int fall, float shrink, ViewWindow view)
    {
        for (int j = 0; j < BounceDroplets; j++)
        {
            float angle = Rng.Fixed(drop, fall, 5 + j, 94) * MathF.Tau;
            float up = BounceUp * (0.6f + 0.4f * Rng.Fixed(drop, fall, 7 + j, 94));
            float rise = up * after - 0.5f * BounceFall * after * after;
            if (rise < 0f) continue;
            float away = BounceOut * after;
            Vector3 at = ground + new Vector3(MathF.Cos(angle) * away, rise, MathF.Sin(angle) * away);
            AddGrain(GrainMesh.Round, at, Quaternion.Identity, new Vector3(BounceSize * shrink), SplatColor, view);
        }
    }

    // How gusty it is right now, 0 to 1: two slow waves out of step, so gusts never settle into a beat.
    private static float Gust(float clock)
    {
        float wave = 0.5f + 0.3f * MathF.Sin(clock * 0.53f * GustRate * 2f) + 0.2f * MathF.Sin(clock * 1.37f * GustRate * 2f + 1.1f);
        return MathEx.Smooth(Math.Clamp(wave, 0f, 1f));
    }

    // The share of drops kept at this spot: 1 everywhere in plain rain; in a storm, bands across the wind that sweep
    // downwind, full in the middle of a band and thinned between bands.
    private static float SheetKeep(float x, float z, Vector2 wind, float clock, float storm)
    {
        float along = x * wind.X + z * wind.Y - clock * SheetSpeed;
        float band = 0.5f + 0.5f * MathF.Cos(along / SheetSpacing * MathF.Tau);
        return 1f - SheetThinning * storm * (1f - band);
    }

    // The turn that points a mesh's +Y along this direction.
    private static Quaternion TurnUpTo(Vector3 direction)
    {
        Vector3 axis = Vector3.Cross(Vector3.UnitY, direction);
        float sin = axis.Length();
        if (sin < 1e-5f) return Quaternion.Identity;
        return Quaternion.CreateFromAxisAngle(axis / sin, MathF.Atan2(sin, Vector3.Dot(Vector3.UnitY, direction)));
    }

    // How big a drop this far from the eye is drawn (1 full size): shrinks with distance inside NearSizeCap, so its size
    // on screen stays put, and eases to nothing between twice NearVanish and NearVanish. Always 1 in the room view.
    private static float NearShrink(float distance)
    {
        if (distance >= NearSizeCap) return 1f;
        float t = Math.Clamp((distance - NearVanish) / NearVanish, 0f, 1f);
        return distance / NearSizeCap * MathEx.Smooth(t);
    }
}
