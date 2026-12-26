using System.Numerics;
using Raylib_cs;
using BirbEngine;

// Draws the seed piles inside the hologram, as part of WorldDrawer. Also owns the two grain batches
// (round and block) that the sprouts (SproutDrawing.cs), the pool's splash droplets and the rain (RainDrawing.cs) add to as well.
// The rain's streaks and crowns have two batches of their own (RainDrawing.cs), and each seed shape has one (SeedMeshes.cs).
public partial class WorldDrawer
{
    // Each pile is drawn as a heap of small grains, shaped by its seed type (GrainLook in Seeds.cs) and laid out by SeedHeap:
    // each grain sits where the heap's surface was when it arrived, so newer layers cover older ones.
    // Stragglers lie around the heap's foot. A big heap gets a dark core, so no ground shows between its grains.
    // A grain's spot and turn come from its layer and number, so the rest stay put while others are eaten.
    // Poured seed comes out of the bucket's lip in one unbroken stream (SeedStream, AddStreams): each grain slides over the
    // lip at full size, speeds up and stretches as it falls, and lands in its turn, then hops to its resting spot (stragglers
    // hop farther). A little low dust rises where it lands (THE POUR'S LOOK).
    // Other falling seed (a windfall, a feeder's overflow) is a loose clump that grows in where it starts (AddClump).
    // As seed goes bad its grains darken and slump.
    // Seed in a tray stays inside its rim; seed in a tube is shown by the tube itself (FeederModel).
    // Grains go into a batch per shape (SeedMeshes.cs), each drawn in one go with the grain shader (grain.vs). The dust and
    // a heap's core go into the plain round batch. Sprouts (SproutDrawing.cs) add their blades, stalks and heads as well.
    private const float TraySpread = 0.24f * Feeders.WorldScale;
    private static readonly Color RotColor = new Color(78, 74, 40, 255);    // the dark brown spoiling seed turns

    // THE FALL AND LANDING
    private const float StreamPerSpeed = 0.1f;    // a falling stream's length per unit of fall speed...
    private const float MaxStream = 1.2f;         // ...up to this long
    private const float MinStream = 0.12f;        // seed that landed without falling still trickles in from this high
    private const float SlowDrop = 1.5f;          // the speed it trickles in at
    private const float StreamRadius = 0.07f;     // how wide the stream is
    private const float LandingTime = 0.8f;       // a layer older than this has finished landing
    private const float SpinRate = 12f;           // radians a second a grain tumbles while in the air

    // THE POUR'S LOOK
    private static readonly Vector3 GlowColor = new Vector3(0.86f, 1f, 0.98f);    // the bucket's rim color
    private const float AppearDepth = 0.5f;       // a clump's grains grow in and lose their glow over this far below where they start
    private const int StreamFill = 3;             // the stream shows this many grains for each one that stays on the heap
    private const float LipWidth = 0.16f;         // how wide the stream leaves the lip
    private const float LipInside = 0.14f;        // a grain starts this far inside the bucket's mouth
    private const float StreamStretch = 1f / 45f; // a falling grain is longer by its speed times this (seconds)
    private const float LeastShown = 0.0045f;     // a falling grain is never narrower than this share of the window's height
    private const float SeedBounceShare = 0.3f, SeedBounceTime = 0.24f;    // some of the extra grains bounce off and are gone
    private const float SeedBounceHeight = 0.09f, SeedBounceReach = 0.22f;
    private const float PuffTime = 0.8f;          // seconds a landing puff lasts
    private const int PuffGrains = 22;
    private const float PuffReach = 0.3f, PuffRise = 0.12f;    // how far out and up the puff drifts
    private const float PuffSize = 0.045f;
    private const float PuffBright = 0.8f;        // dimmer than the seed, so it reads as dust and the grains stay the thing you see
    private const float PuffSeedTint = 0.6f;     // share of the seed's own color in the puff

    // THE HEAP
    private const float HeapTilt = 0.5f, StragglerTilt = 0.25f;    // how far grains lean over (radians)
    private const int CoreFrom = 20, CoreFull = 40;                 // heap grains before the core starts to show, and is full size
    private const float CoreShrink = 0.75f;       // the core's size as a share of the heap, so it stays under the grains
    private const float CoreDarken = 0.4f, CoreDarkenRotted = 0.65f;    // its shade, fresh and rotted through
    private const float CoreSink = 0.65f, CoreNarrow = 0.15f;           // how much of its height and width it loses as it rots, so it stays under the sinking grains

    private Mesh grainRoundMesh;    // unit-sized, stretched to fit
    private Mesh grainBlockMesh;
    private Material grainMaterial;
    private Matrix4x4[] roundBatch = new Matrix4x4[512];
    private Matrix4x4[] blockBatch = new Matrix4x4[512];
    private int roundCount, blockCount;

    private void DrawFood(ViewWindow view, Vector3 eye)
    {
        roundCount = 0;
        blockCount = 0;
        streakCount = 0;
        splashCount = 0;
        ClearSeedBatches();

        foreach (Food food in World.Instance.GetAllEntities<Food>())
        {
            if (food.Layers.Count == 0 || food.Plant != null) continue;    // seedheads are drawn with their sprout
            if (!view.IsShown(food.Position, 0.5f + food.HeapRadius)) continue;
            if (food.Feeder?.Style == FeederStyle.Tube) continue;

            Vector3 local = view.ToLocal(food.Position);
            if (food.IsLanded) AddHeap(food, local, view);
            else AddClump(food, local, view);
        }
        AddStreams(view);
        AddSprouts(view);
        AddDroplets(view);
        AddRain(view, eye);
        AddBucketSeed(view);

        if (roundCount > 0)
        {
            Raylib.DrawMeshInstanced(grainRoundMesh, grainMaterial, roundBatch, roundCount);
            DrawStats.CountModel();
        }
        if (blockCount > 0)
        {
            Raylib.DrawMeshInstanced(grainBlockMesh, grainMaterial, blockBatch, blockCount);
            DrawStats.CountModel();
        }
        DrawSeedBatches();
        DrawRainBatches();
    }

    // The seed coming out of the bucket. Every grain is placed by its own time since it left the lip; once it has landed the
    // heap draws it (AddHeap, or AddClump while the pile rolls). The extra ones that only fill the stream bounce or are gone.
    private void AddStreams(ViewWindow view)
    {
        Camera3D camera = GameEngine.Instance.Camera.HologramCamera;
        float perDistance = LeastShown * 2f * MathF.Tan(camera.FovY * Raylib.DEG2RAD / 2f);
        foreach (SeedStream stream in GameEngine.Instance.FoodSpawner.Streams)
        {
            Vector3 target = view.BoxToScene(view.ToLocal(stream.Target));
            bool onWater = Pool.IsWater(stream.Target);
            for (int l = 0; l < stream.Layers.Count; l++)
            {
                SeedLayer layer = stream.Layers[l];
                SeedInfo info = Seeds.Get(layer.Seed);
                Vector3 color = ToFloats(info.Color);
                int shown = stream.Grains[l] * StreamFill;
                for (int i = 0; i < shown; i++)
                {
                    bool stays = i % StreamFill == 0;
                    int g = stays ? i / StreamFill : 1000 + i;    // the ones that stay look the same on the heap
                    float place = StreamPlace(layer, i, shown);
                    float leaves = stream.LeavesAt(place), since = stream.Now - leaves;
                    if (since < -SeedStream.LipSlide) continue;

                    (Vector3 lipWorld, float tip) = stream.LipAt(leaves);
                    float fall = stream.FallTime(lipWorld.Y);
                    Vector3 lip = view.BoxToScene(view.ToLocal(lipWorld)) + new Vector3(0f, 0f, (Pick(layer, g, 18) - 0.5f) * LipWidth);
                    Vector2 spot = StreamSpot(layer, g, place) * view.Zoom;
                    Vector3 spread = view.BoxToScene(new Vector3(spot.X, 0f, spot.Y));
                    Vector3 hit = new Vector3(lip.X + target.X, 0f, lip.Z + target.Z) * 0.5f + new Vector3(spread.X, target.Y, spread.Z);
                    Vector3 size = info.Grain.Size * view.Zoom, at;
                    float speed = 0f;
                    if (since < 0f)
                    {
                        // Still in the bucket's mouth, sliding up to the lip and over it
                        float lean = tip * FullTip;
                        Vector3 inside = new Vector3(MathF.Cos(lean), MathF.Sin(lean), 0f) * LipInside;
                        at = lip + inside * (-since / SeedStream.LipSlide);
                    }
                    else if (since < fall)
                    {
                        float share = since / fall;
                        at = new Vector3(float.Lerp(lip.X, hit.X, share), lip.Y - SeedStream.Fallen(since) * view.Zoom, float.Lerp(lip.Z, hit.Z, share));
                        speed = SeedStream.StartSpeed + World.Gravity * since;
                    }
                    else
                    {
                        float p = (since - fall) / SeedBounceTime;
                        if (stays || onWater || p >= 1f || Pick(layer, g, 19) > SeedBounceShare) continue;
                        float way = Pick(layer, g, 24) * MathF.Tau;
                        Vector3 hop = new Vector3(MathF.Cos(way) * SeedBounceReach * p, 4f * SeedBounceHeight * p * (1f - p), MathF.Sin(way) * SeedBounceReach * p);
                        at = hit + new Vector3(0f, stream.HeapTop * view.Zoom, 0f) + hop * ((0.5f + 0.5f * Pick(layer, g, 25)) * view.Zoom);
                        size *= 1f - p * p;
                    }

                    float least = perDistance * Vector3.Distance(at, camera.Position);
                    float narrow = (size.X + size.Y + size.Z) / 3f;
                    if (since < fall && narrow < least) size *= least / narrow;
                    Quaternion turn = Quaternion.Concatenate(RestTurn(layer, g, HeapTilt), Spin(layer, g, stream.Now * SpinRate + Pick(layer, g, 16) * MathF.Tau));
                    Vector3 long1 = new(1f, 1f + speed * StreamStretch * view.Zoom / MathF.Max(0.01f, size.Y), 1f);
                    AddToBatches(info.Grain.Shape(Pick(layer, g, 17)), Matrix4x4.CreateScale(size) * Matrix4x4.CreateFromQuaternion(turn)
                                 * Matrix4x4.CreateScale(long1) * Matrix4x4.CreateTranslation(at), Shade(color, Pick(layer, g, 7)));
                }
            }
        }
    }

    // When a grain leaves the lip, as a share of the pile's time: evenly spread, a little uneven.
    private static float StreamPlace(SeedLayer layer, int i, int count) => (i + 0.8f * Pick(layer, i, 10)) / count;

    // The same for grain g of a pile's own grains.
    private static float StreamPlace(SeedLayer layer, int g) => StreamPlace(layer, g * StreamFill, SeedHeap.GrainCount(layer.Amount) * StreamFill);

    // Other seed still in the air (or any rolling off a rock): a loose clump trailing above the pile's position.
    private void AddClump(Food food, Vector3 local, ViewWindow view)
    {
        float trail = MathF.Min(MaxStream, food.FallSpeed * StreamPerSpeed);
        float tumble = (float)Input.GetTime() * SpinRate;

        foreach (SeedLayer layer in food.Layers)
        {
            SeedInfo info = Seeds.Get(layer.Seed);
            Vector3 size = info.Grain.Size;
            Vector3 color = ToFloats(info.Color);
            int grains = SeedHeap.GrainCount(layer.Amount);

            for (int g = 0; g < grains; g++)
            {
                if (layer.Stream is { Done: false } stream && stream.Now < stream.LandsAt(StreamPlace(layer, g))) continue;    // still coming down
                float place = Pick(layer, g, 10);    // 0 at the front of the clump, 1 at the back
                Vector2 spot = StreamSpot(layer, g, place);
                Vector3 offset = new Vector3(spot.X, place * trail + size.Y * 0.5f, spot.Y);
                Quaternion turn = Quaternion.Concatenate(RestTurn(layer, g, HeapTilt), Spin(layer, g, tumble + Pick(layer, g, 16) * MathF.Tau));
                Vector3 grainSize = size, grainColor = Shade(color, Pick(layer, g, 7));
                if (layer.Stream == null && food.DropFrom is float from && !Appear(from - (food.Position.Y + offset.Y), ref grainSize, ref grainColor)) continue;
                AddGrain(info.Grain.Shape(Pick(layer, g, 17)), local + offset * view.Zoom, turn, grainSize * view.Zoom, grainColor, view);
            }
        }
    }

    // A landed pile: every grain on the heap (or around its foot), plus the dark core under a big heap.
    private void AddHeap(Food food, Vector3 local, ViewWindow view)
    {
        bool inTray = food.Feeder != null;
        float traySide = 0f;
        if (food.Feeder is Feeder tray)    // scattered over the tray's seed bed (FeederModel), spreading as it widens
        {
            float full = tray.ShownHeld / tray.Info.Capacity;
            local.Y += FeederModel.TrayBedHeight(full) * Feeders.WorldScale * view.Zoom;
            traySide = FeederModel.TrayBedSide(full) * Feeders.WorldScale * 0.92f;
        }
        float maxRadius = inTray ? TraySpread : float.MaxValue;

        // The whole heap's size first: the landing grains and the core need it. Grains still landing don't count for the core yet.
        float volume = 0f, coreVolume = 0f;
        int heapGrains = 0;
        foreach (SeedLayer layer in food.Layers)
        {
            float share = inTray ? 0f : SeedHeap.StragglerShare(layer.Seed);
            float grainVolume = SeedHeap.GrainVolume(layer.Seed);
            float landed = Math.Clamp(layer.Age / LandingTime, 0f, 1f);
            int grains = SeedHeap.GrainCount(layer.Amount);
            for (int g = 0; g < grains; g++)
            {
                if (Pick(layer, g, 1) < share) continue;
                volume += grainVolume;
                coreVolume += grainVolume * landed;
                heapGrains++;
            }
        }
        float radius = SeedHeap.Radius(volume, maxRadius);
        float height = SeedHeap.Height(volume, radius);

        // Each grain rests on the heap as it was when that grain arrived (running is the heap's volume up to it)
        float running = 0f;
        foreach (SeedLayer layer in food.Layers)
        {
            SeedInfo info = Seeds.Get(layer.Seed);
            GrainLook look = info.Grain;
            float share = inTray ? 0f : SeedHeap.StragglerShare(layer.Seed);
            float grainVolume = SeedHeap.GrainVolume(layer.Seed);
            float gone = Math.Clamp((food.Rot(layer) - 0.5f) / (Food.FadeAfter - 0.5f), 0f, 1f);    // 0 fresh, 1 rotted through
            Vector3 size = look.Size * new Vector3(1f, 1f - 0.5f * gone, 1f);
            Vector3 color = ToFloats(Palette.Mix(info.Color, RotColor, gone));
            int grains = SeedHeap.GrainCount(layer.Amount);

            for (int g = 0; g < grains; g++)
            {
                bool straggler = Pick(layer, g, 1) < share;
                float angle = Pick(layer, g, 3) * MathF.Tau;
                float distance;
                float y = size.Y * 0.5f;

                if (!straggler)
                {
                    running += grainVolume;
                    float radiusThen = SeedHeap.Radius(running, maxRadius);
                    float heightThen = SeedHeap.Height(running, radiusThen);
                    distance = radiusThen * MathF.Sqrt(Pick(layer, g, 2));    // the square root spreads grains evenly instead of bunching at the middle
                    y += SeedHeap.SurfaceAt(distance, radiusThen, heightThen) * (1f - 0.4f * gone);
                }
                else
                {
                    float footThen = SeedHeap.Radius(running, maxRadius);
                    distance = footThen * 0.9f + look.Spread * (0.3f + 0.9f * MathF.Sqrt(Pick(layer, g, 2))) * (1f - 0.3f * gone);
                }

                Vector3 rest = new Vector3(MathF.Cos(angle) * distance, y, MathF.Sin(angle) * distance);
                if (inTray) rest = new Vector3((Pick(layer, g, 2) - 0.5f) * traySide, size.Y * 0.4f, (Pick(layer, g, 3) - 0.5f) * traySide);
                Quaternion turn = RestTurn(layer, g, straggler || inTray ? StragglerTilt : HeapTilt);

                if (layer.Stream is { Done: false } stream && stream.Now < stream.LandsAt(StreamPlace(layer, g))) continue;    // AddStreams draws it
                if ((layer.Age < LandingTime || layer.Stream is { Done: false }) && Landing(layer, g, straggler, rest, size.Y, radius, height, inTray, out Vector3 now, out float spin))
                {
                    rest = now;
                    turn = Quaternion.Concatenate(turn, Spin(layer, g, spin));
                }
                AddGrain(look.Shape(Pick(layer, g, 17)), local + rest * view.Zoom, turn, size * view.Zoom, Shade(color, Pick(layer, g, 7)), view);
            }
        }

        // The core: a dark squashed ball half under the ground, just inside the heap, growing in as the heap does
        // and sinking with the grains as they rot
        if (!inTray && heapGrains >= CoreFrom)
        {
            float grow = Math.Clamp((heapGrains - CoreFrom) / (float)(CoreFull - CoreFrom), 0f, 1f);
            float coreRadius = SeedHeap.Radius(coreVolume);
            float coreHeight = SeedHeap.Height(coreVolume, coreRadius);
            SeedLayer top = food.Layers[^1];
            float topGone = Math.Clamp((food.Rot(top) - 0.5f) / (Food.FadeAfter - 0.5f), 0f, 1f);
            Vector3 coreColor = ToFloats(Palette.Mix(Seeds.Get(top.Seed).Color, RotColor, topGone)) * float.Lerp(CoreDarken, CoreDarkenRotted, topGone);
            float coreWide = coreRadius * (1f - CoreNarrow * topGone), coreTall = coreHeight * (1f - CoreSink * topGone);
            Vector3 coreSize = new Vector3(coreWide, coreTall, coreWide) * (2f * CoreShrink * grow);
            AddGrain(GrainMesh.Round, local, Quaternion.Identity, coreSize * view.Zoom, coreColor, view);
        }

        // A puff for each poured layer that has just landed (not on water, which ripples instead)
        if (Pool.IsWater(food.Position)) return;
        foreach (SeedLayer layer in food.Layers)
        {
            if (layer.Poured && layer.Age < PuffTime) AddPuff(layer, local, radius, height, inTray, view);
        }
    }

    // A falling grain this far below where it started: false while it is still above it (not there yet); just below, it is
    // smaller and glowing, growing to its full size and own color by AppearDepth.
    private static bool Appear(float below, ref Vector3 size, ref Vector3 color)
    {
        if (below <= 0f) return false;
        float t = Math.Clamp(below / AppearDepth, 0f, 1f);
        float grow = t * t * (3f - 2f * t);
        size *= grow;
        color = Vector3.Lerp(GlowColor, color, grow);
        return true;
    }

    // A glowing puff of dust where a layer landed: specks drift out and up from the spot it hit, shrinking away.
    private void AddPuff(SeedLayer layer, Vector3 local, float heapRadius, float heapHeight, bool inTray, ViewWindow view)
    {
        float p = layer.Age / PuffTime;
        float spread = 1f - (1f - p) * (1f - p) * (1f - p);
        Vector2 at = layer.ImpactOffset;
        float baseY = inTray ? 0.02f : SeedHeap.SurfaceAt(at.Length(), heapRadius, heapHeight);
        float reach = PuffReach * (0.6f + 0.4f * MathF.Min(1f, layer.Amount));
        Vector3 color = Vector3.Lerp(GlowColor, ToFloats(Seeds.Get(layer.Seed).Color), PuffSeedTint) * PuffBright;

        for (int i = 0; i < PuffGrains; i++)
        {
            float angle = Pick(layer, i, 20) * MathF.Tau;
            float distance = reach * (0.35f + 0.65f * Pick(layer, i, 21)) * spread;
            float rise = PuffRise * (0.3f + 0.7f * Pick(layer, i, 22)) * spread;
            float size = PuffSize * (0.6f + 0.8f * Pick(layer, i, 23)) * (1f - p * p);
            Vector3 spot = new Vector3(at.X + MathF.Cos(angle) * distance, baseY + rise, at.Y + MathF.Sin(angle) * distance);
            AddGrain(GrainMesh.Round, local + spot * view.Zoom, Quaternion.Identity, new Vector3(size) * view.Zoom, color, view);
        }
    }

    // Where a grain of a layer that's still landing is right now: falling the rest of the way to where its
    // part of the stream hit, then hopping from there to its resting spot. False once it has come to rest.
    // spin is how far it's still turned from its resting turn (it tumbles less and less until it lies still).
    private static bool Landing(SeedLayer layer, int g, bool straggler, Vector3 rest, float grainHeight,
                                float heapRadius, float heapHeight, bool inTray, out Vector3 now, out float spin)
    {
        float place = layer.Stream != null ? StreamPlace(layer, g) : Pick(layer, g, 10);
        float speed = MathF.Max(layer.ImpactSpeed, SlowDrop);
        float trail = MathF.Max(MinStream, MathF.Min(MaxStream, layer.ImpactSpeed * StreamPerSpeed));
        float arrives = place * trail / speed;
        float hopTime = straggler ? 0.25f + 0.15f * Pick(layer, g, 13) : 0.1f + 0.08f * Pick(layer, g, 13);
        float hopHeight = straggler ? 0.05f + 0.07f * Pick(layer, g, 14) : 0.01f + 0.025f * Pick(layer, g, 14);
        float restsAt = arrives + hopTime;

        float t = layer.Age;
        if (layer.Stream is SeedStream stream)
        {
            t = stream.Now;
            arrives = stream.LandsAt(StreamPlace(layer, g));
            restsAt = arrives + hopTime;
        }
        now = rest;
        spin = 0f;
        if (t >= restsAt) return false;

        // Where it hit: its spot in the stream, on the heap's surface there
        Vector2 spot = layer.ImpactOffset + StreamSpot(layer, g, place);
        float surface = inTray ? rest.Y - grainHeight * 0.5f : SeedHeap.SurfaceAt(spot.Length(), heapRadius, heapHeight);
        Vector3 hit = new Vector3(spot.X, surface + grainHeight * 0.5f, spot.Y);

        spin = (restsAt - t) * SpinRate;
        if (t < arrives)
        {
            now = hit + new Vector3(0f, (arrives - t) * speed, 0f);
        }
        else
        {
            float p = (t - arrives) / hopTime;
            now = Vector3.Lerp(hit, rest, p) + new Vector3(0f, 4f * hopHeight * p * (1f - p), 0f);
        }
        return true;
    }

    // A grain's own spot across the falling stream, from the pile's middle; the back of the stream fans out wider
    private static Vector2 StreamSpot(SeedLayer layer, int g, float place)
    {
        float angle = Pick(layer, g, 11) * MathF.Tau;
        float distance = StreamRadius * (0.4f + place) * MathF.Sqrt(Pick(layer, g, 12));
        return new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
    }

    // How a grain lies once it has come to rest: any way round, leaning over up to maxTilt
    private static Quaternion RestTurn(SeedLayer layer, int g, float maxTilt)
    {
        float yaw = Pick(layer, g, 4) * MathF.Tau;
        float tiltAround = Pick(layer, g, 6) * MathF.Tau;
        Vector3 tiltAxis = new Vector3(MathF.Cos(tiltAround), 0f, MathF.Sin(tiltAround));
        return Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw),
                                      Quaternion.CreateFromAxisAngle(tiltAxis, Pick(layer, g, 5) * maxTilt));
    }

    // A tumble of this many radians around the grain's own spin axis
    private static Quaternion Spin(SeedLayer layer, int g, float radians)
    {
        float around = Pick(layer, g, 15) * MathF.Tau;
        Vector3 axis = Vector3.Normalize(new Vector3(MathF.Cos(around), 0.6f, MathF.Sin(around)));
        return Quaternion.CreateFromAxisAngle(axis, radians);
    }

    // The pool's splash droplets (thrown up by bathing birds) as tiny pale grains, in the round batch.
    private static readonly Vector3 DropletColor = new Vector3(0.62f, 0.82f, 0.9f);

    private void AddDroplets(ViewWindow view)
    {
        Pool? pool = Pool.Current;
        if (pool == null) return;
        foreach (Pool.Droplet droplet in pool.Droplets)
        {
            if (!view.IsShown(droplet.Position, 0.2f)) continue;
            Vector3 stretch = new Vector3(1f, 1.4f, 1f) * droplet.Size * view.Zoom;    // a little long, like a falling drop
            AddGrain(GrainMesh.Round, view.ToLocal(droplet.Position), Quaternion.Identity, stretch, DropletColor, view);
        }
    }

    // A fixed random number for one grain; the same layer, grain and purpose always give the same number
    private static float Pick(SeedLayer layer, int g, int purpose) => Rng.Fixed(layer.Id, g, purpose);

    // Adds one grain to its batch. boxPos is in box space; the grain is turned with the hologram.
    // Its color rides along in the transform (GrainTransform).
    private void AddGrain(GrainMesh mesh, Vector3 boxPos, Quaternion turn, Vector3 scale, Vector3 color, ViewWindow view) =>
        AddToBatches(mesh, Matrix4x4.CreateScale(scale)
                         * Matrix4x4.CreateFromQuaternion(turn)
                         * Matrix4x4.CreateRotationY(view.Yaw)
                         * Matrix4x4.CreateTranslation(view.BoxToScene(boxPos)), color);

    // The same for a grain placed in scene space, which doesn't turn with the hologram (the bucket's seed).
    private void AddSceneGrain(GrainMesh mesh, Vector3 scenePos, Quaternion turn, Vector3 scale, Vector3 color) =>
        AddToBatches(mesh, Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(scenePos), color);

    private void AddToBatches(GrainMesh mesh, Matrix4x4 transform, Vector3 color)
    {
        transform = GrainTransform(transform, color);

        switch (mesh)
        {
            case GrainMesh.Block: AddToBatch(ref blockBatch, ref blockCount, transform); break;
            case GrainMesh.Streak: AddToBatch(ref streakBatch, ref streakCount, transform); break;
            case GrainMesh.Splash: AddToBatch(ref splashBatch, ref splashCount, transform); break;
            case GrainMesh.Round: AddToBatch(ref roundBatch, ref roundCount, transform); break;
            default: AddToSeedBatch(mesh, transform); break;
        }
    }

    // Packs a color into a transform's unused bottom row, the way grain.vs reads it. The store's seed uses it too (StoreSeed).
    public static Matrix4x4 GrainTransform(Matrix4x4 transform, Vector3 color)
    {
        transform.M14 = color.X;
        transform.M24 = color.Y;
        transform.M34 = color.Z;
        return Matrix4x4.Transpose(transform);
    }

    private static void AddToBatch(ref Matrix4x4[] batch, ref int count, Matrix4x4 transform)
    {
        if (count == batch.Length) Array.Resize(ref batch, batch.Length * 2);
        batch[count++] = transform;
    }

    private static Vector3 ToFloats(Color c) => new Vector3(c.R, c.G, c.B) / 255f;

    // A little lighter or darker per grain (shade from 0 to 1, about 15% either way), the way ColorBrightness does it
    private static Vector3 Shade(Vector3 color, float shade)
    {
        float amount = shade * 0.3f - 0.15f;
        return amount < 0f ? color * (1f + amount) : color + (Vector3.One - color) * amount;
    }
}
