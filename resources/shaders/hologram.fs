#version 330

// Used for everything INSIDE the hologram: the grass-and-dirt floor, food, birbs and the Gilded Granary.
// It adds simple lighting (following the time of day, see WorldClock), the hologram tint, rim glow, scan bands, and the edge fog.

in vec3 fragPosition;
in vec2 fragTexCoord;
in vec4 fragColor;
in vec3 fragNormal;

uniform sampler2D texture0;
uniform sampler2D texture1;  // the floor's wear map (GroundWear): r 0 grass, 1 worn bare; a lush grass around rocks
uniform vec4 colDiffuse;

#if !defined(STORYBOOK) && !defined(ROCKS) && !defined(FEEDERS)
uniform sampler2D texture2;  // the floor's soft shadows (GroundShadows): r contact patches, g sun shadows
uniform float shadowSpan;    // world units from the middle of that map to its side; 0 for no shadows
uniform float shadowContact; // how dark each kind gets
uniform float shadowSun;
#endif

uniform vec3 holoOrigin;     // middle of this hologram's floor, normally (0,0,0)
uniform float boxYaw;        // how far the hologram is turned (radians)
uniform float holoHalfWidth; // half the width of the hologram cube
uniform float fogStart;      // share of the way to the sides that stays clear before the fog begins
uniform float swallow;       // 0 normally; rises to 1 while switching scenes, rolling the fog in until nothing shows
uniform float reveal;        // 1 normally; while the projector starts it rises from 0 and the picture grows up from the floor
uniform float cubeHeight;
uniform vec2 viewCenter;     // world X,Z at the hologram's center (so the ground pattern pans)
uniform float viewZoom;      // box units per world unit (so the ground pattern zooms)
uniform float worldHalfSize; // the world spans -worldHalfSize..worldHalfSize (to find a spot on the wear map)
uniform vec3 viewPos;        // camera position, for rim glow
uniform float rimGlow;       // how bright the hologram-colored rim on models' edges is (tools panel, Hologram, Rim glow; 0.45 as built)
uniform vec3 holoColor;
uniform float time;
// The bird shader is this file with STORYBOOK defined, the rock shader with ROCKS and the feeders' with FEEDERS (HologramRenderer.Load). Fixed values instead of uniforms let the
// graphics card drop everything a bird never uses (the ground, the water), so it is small and quick to get ready.
#ifdef STORYBOOK
const int isFloor = 0;
const int storybook = 1;     // soft illustrated light, and colors picked by the masks in fragColor
in vec3 restPos;             // the spot on the model before it is posed (bird.vs)
#elif defined(ROCKS)
const int isFloor = 0;
const int storybook = 0;
uniform vec3 stoneB;         // the second tone in this rock's stone (colDiffuse is the first)
uniform float moss;          // how much moss grows on it, 0 to 1
uniform float lichen;        // how much lichen grows on it, 0 to 1
uniform vec3 lichenColor;    // its main lichen; pale gray-green grows among it
#elif defined(FEEDERS)
const int isFloor = 0;
const int storybook = 0;
uniform int part;            // 0 the frame, 1 the tray's seed, 2 the tube's seed, 3 the clear tube
uniform vec3 paint;          // the ports, dish and cap
uniform int seedCount;       // the seeds inside: their colors, and where each one's share ends (bottom to top, 0 to 1)
uniform vec3 seedColors[6];
uniform float seedTops[6];
uniform vec3 seedSize;       // how big the seed is drawn, in feeder units, so single seeds keep their size
uniform float paler;         // how far toward white (the mouse is over it)
#else
uniform int isFloor;
const int storybook = 0;
#endif
uniform int plainFloor;      // 1 in the Birb Designer: the floor is a bare dark grid (see the end of the floor block)
uniform int flatShade;       // 1 while drawing birbs: each triangle gets one flat shade (the faceted look)
uniform int useVertexColor;  // 1 only in the grain shader (grain.vs), which hands each grain's color over in fragColor
uniform vec3 birdMain;        // a storybook bird part's colors: main, marking (mask, wing tips) and pale belly
uniform vec3 birdMark;
uniform vec3 birdPale;
uniform vec3 birdCap;         // two more zones, from fragTexCoord: cap, crest tip or shoulder (x)
uniform vec3 birdVent;        // and vent, lower belly or pale feather edges (y)
#ifdef STORYBOOK
uniform vec2 eye;             // x 1 while drawing an eyeball, y how far its lids are shut (birdMain is the eye's color, birdMark the lid's)
uniform vec3 eyeShine;        // which way the eye's glint sits on the ball, in scene space: it goes along as the head turns
#endif
uniform vec3 lightDir;       // toward the sun (or the moon at night), in scene space
uniform vec3 ambientLight;   // light from all around: 0.45 at midday, dim blue at night
uniform vec3 directLight;    // light from the sun or moon: 0.65 at midday, golden when low, faint at night
uniform vec3 hazeColor;      // what fading things shift toward near the fog: hologram-tinted by day, deep blue at night
uniform int poolLobeCount;   // the pool (Pool.cs): how many circles make up its shape, 0 for none
uniform vec3 poolLobes[3];   // each circle's world X, world Z and radius
uniform int streamCount;     // the stream (Pool.cs): how many points it has, 0 for none
uniform vec3 streamPts[25]; // each point's world X, world Z and half-width, in order downstream (Pool.MaxStreamPoints)
uniform float streamSwell;   // how much wider the stream is right now, each side (Pool.Swell)
uniform int rippleCount;     // ripple rings on the water right now
uniform vec4 ripples[8];     // each ring's world X, world Z, age in seconds, strength 0 to 1
uniform float rippleLife;    // seconds a ring lasts (Pool.RippleLife)
uniform float rain;          // how hard it's raining (Weather.Rain): 0 none, 1 steady rain; drops ring the pool and puddles
uniform float groundWet;     // how soaked the ground is (Weather.GroundWet): wet dirt and grass are darker
uniform int puddleCount;     // rain puddles on bare dirt (Puddles.cs)
uniform vec4 puddles[6];     // each one's world X, world Z, full radius, how full 0 to 1
uniform float edgeWidth;     // how far in from the cube's walls (box units) things start turning to pure hologram
uniform float edgeStrength;  // how strong that edge look is: 0 off, 1 the normal look, up to 2 (0 while drawing the store)
uniform float observer;      // 0 in the room view, 1 standing in the garden (the Hologram View): the fog moves out past the walls
uniform float worldHalf;     // half the width of the world plus its apron (World.HalfSize + WorldDrawer.ApronWidth): the ground ends here, so nothing past it ever shows
uniform vec3 lampPos;        // the store's lamp (StoreRenderer), in scene space
uniform vec3 lampColor;      // its light; 0 when it's off, and always 0 in the bird world
uniform float lampReach;     // how far (scene units) until its light has dropped to half
uniform float selfLit;       // 0 normally; 1 while drawing something that gives off its own light (the lit bulb): it isn't darkened by the night
uniform vec3 shadeColor;     // faces turned away from the sun or moon tint their fill light by this: (1,1,1) at midday, blue-purple at golden hour
uniform float golden;        // 0 to 1, how near golden hour: the low sun's color reaches the ground, the teal tint eases off
uniform float nightLevel;    // 0 by day, 1 at full night (DayLight.Darkness): colors grow quieter, birds' rims brighter
uniform float cloudCover;    // how much of the sky the drifting clouds cover (Weather.Cover): 0 clear, 1 solid
uniform vec2 cloudDrift;     // how far the clouds have drifted, in world units (Weather.CloudDrift)
uniform float cloudShadow;   // how dark their shadows are right now: 0 in the store, the Designer, at night and under full overcast
uniform vec3 skyZenith;       // the sky's colors right now, as horizon.fs draws them (HorizonSky.cs), mirrored in the water
uniform vec3 skyHorizon;
uniform vec3 sunGlow;
uniform vec3 highGlow;
uniform vec3 skySunDir;       // toward the sun, in box space
uniform vec4 hawkShadow;     // the Hawk's Shadow (HawkShadow.cs): world X, world Z, wingspan in world units, strength 0 to 1 (0: no hawk)
uniform vec2 hawkDir;        // which way the hawk flies, world X and Z (unit length)
uniform sampler2D hawkMap;   // the hawk's outline from above, white on black

out vec4 finalColor;

// EDGE LOOK: shares and sizes the edge look reaches at the wall, at edgeStrength 1
const float EdgeTint = 0.7;          // how far the color goes to plain hologram blue
const float EdgeGaps = 0.45;         // share of each stripe that's see-through
const float EdgeSeeThrough = 0.45;   // how much fainter the solid stripes get
const float EdgeRim = 0.6;           // extra rim glow
const float EdgeCutGlow = 0.9;       // the bright line where the fog cuts through
const float ObserverMargin = 1.0;    // the Hologram View's misty margin past the walls, as a share of holoHalfWidth (ViewWindow.ObserverMargin)
const float StripesPerUnit = 24.0;   // horizontal stripes per box unit of height
const float StripeDrift = 0.5;       // how fast the stripes drift upward (stripes per second)
const float LampIndoor = 0.55;       // how much of the time of day's light the store's lamp replaces while it's on (0.4 before 5.04's brighter nights)

// TIME OF DAY LOOK (5.04)
const float GroundSunShare = 0.45;   // at golden hour the ground catches at least this share of the low sun (light scattered by the haze)
const float GoldenTintEase = 0.5;    // at golden hour the hologram tint drops by this share (25% to about 12%), so warm colors show
const float NightMute = 0.3;         // at full night colors move this far toward gray: moonlight shows shapes more than colors
const float NightRim = 0.8;          // at full night the rim glow is this much brighter, so birds keep a clear outline

// STORYBOOK BIRDS (BirdSculptDrawing.cs): light falls in one soft band, the underside is shaded, and the shade leans purple
const float ShadeEdge = 0.43;        // where the lit side ends: 0 facing away from the sun, 1 facing it
const float HeadLighter = 0.2;       // the head keeps its light this much further around, so the face stays clear
const float ShadeSoft = 0.26;        // how softly the shade begins, everywhere on the bird
const float GoldenShade = 0.42;      // near golden hour the shaded side keeps this much of the low sun's light, so a bird isn't split into bright and black
const vec3 UnderLight = vec3(0.62, 0.60, 0.68);   // light from all around is scaled by this on the belly, which faces the ground...
const vec3 SkyLight = vec3(1.12, 1.14, 1.16);     // ...and by this on the back, which faces the open sky: birds look round even at noon
const float SkinSlack = 0.08;        // see the storybook light in main
const float StoryNightLight = 0.55;  // at night birds get this much more light from all around, so they can be told apart by color
const float StoryPaleMoon = 0.6;     // and it is this much paler than the ground's: deep blue light made blue birds glow
const vec3 PaleMoon = vec3(1.05, 1.1, 1.3);
const float StoryNightMute = 0.2;    // NightMute for them, so they keep more of their color
const float StoryTintDay = 0.9;      // share of the hologram tint they get by day...
const float StoryTintLow = 0.4;      // ...and at golden hour and night
const float FeatherLines = 0.15;     // how dark the faint rows of feather tips on back and wings are
const float FeatherDabs = 0.14;      // and how much the color varies between them
const float StoryRimDay = 0.3;       // share of the rim glow they get by day, when their flat colors carry the shape
const float StoryRimNight = 0.74;    // and at night, a faint outline

// ROCKS (RockDrawing.cs)
const float RockShade = 0.52;        // where a rock's lit side ends, and how softly
const float RockSoft = 0.17;
const vec3 MossDark = vec3(0.14, 0.22, 0.08);
const vec3 MossLight = vec3(0.32, 0.38, 0.13);
const vec3 PaleLichen = vec3(0.50, 0.52, 0.42);
const float RockTint = 0.35;         // share of the hologram tint a rock gets, so stone stays stone-colored

// CLOUD SHADOWS (5.05)
const float ShadowSkyShare = 0.25;   // a cloud's shadow also takes this share of the light from all around (the sky above is dimmer)

// THE SKY IN THE WATER
const float MirrorLeast = 0.18;      // how much of the sky still water shows when you look straight down...
const float MirrorMost = 0.85;       // ...and when you look along it
const float CloudMirror = 0.45;      // how strongly the drifting clouds show in it

// THE HAWK'S SHADOW (5.22)
const float HawkDarkness = 0.4;      // how much of the sun the hawk's shadow takes away at its darkest
const float HawkSkyShare = 0.23;     // and this share of the light from all around
const float HawkCovers = 1.2;        // the outline's texture is this many wingspans across (HawkSilhouette.Covers)
const float HawkSoft = 0.008;        // how far apart the soft edge's spots are, as a share of that texture

float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x),
               mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}

// ---------------- CLOUDS ----------------
// The drifting clouds, by world position: 0 open sky, 1 inside a cloud. The SAME function is in horizon.fs,
// so the shadows on the ground match the clouds overhead in the Hologram View. Keep the two in step.
float cloudField(vec2 world, float cover)
{
    if (cover <= 0.001) return 0.0;
    vec2 p = (world - cloudDrift) * 0.14;                // clouds about 5 to 8 world units across
    float f = noise(p) * 0.5 + noise(p * 2.03 + 7.1) * 0.27 + noise(p * 4.1 + 3.7) * 0.15 + noise(p * 8.3 + 1.3) * 0.08;
    f = (f - 0.5) * 1.8 + 0.5;                           // stretched, so cloud and open sky are clearly apart
    float threshold = mix(0.85, 0.0, cover);             // more cover lets more of the noise through
    return smoothstep(threshold, threshold + 0.12, f);
}

// ---------------- THE HAWK'S SHADOW ----------------
// How much of the hawk is over this world position, 0 to 1: its outline from above (HawkSilhouette.cs), read at nine spots
// close together so the edge is soft, like a shadow cast from high up.
float hawkShape(vec2 world)
{
    vec2 d = (world - hawkShadow.xy) / hawkShadow.z;
    vec2 at = vec2(dot(d, vec2(-hawkDir.y, hawkDir.x)), dot(d, hawkDir)) / HawkCovers + 0.5;
    if (min(at.x, at.y) < 0.0 || max(at.x, at.y) > 1.0) return 0.0;
    float sum = 0.0;
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
        sum += textureLod(hawkMap, at + vec2(x, y) * HawkSoft, 0.0).r * float((2 - abs(x)) * (2 - abs(y)));
    return sum / 16.0;
}

// Bare dirt, with a few light seed specks scattered on it.
vec3 dirtColor(vec2 world)
{
    float n = noise(world * 1.3) * 0.65 + noise(world * 5.0) * 0.35;
    vec3 dirt = mix(vec3(0.27, 0.19, 0.12), vec3(0.42, 0.30, 0.19), n);

    vec2 cell = floor(world * 3.0);
    vec2 inCell = fract(world * 3.0);
    vec2 seedPos = vec2(hash(cell + 1.3), hash(cell + 7.7)) * 0.6 + 0.2;
    float hasSeed = step(0.8, hash(cell));
    float seed = hasSeed * (1.0 - smoothstep(0.03, 0.06, length(inCell - seedPos)));
    return mix(dirt, vec3(0.86, 0.74, 0.48), seed);
}

// Grass: soft light and dark clumps, plus fine speckle so it reads as many small blades.
vec3 grassColor(vec2 world)
{
    float clumps = noise(world * 0.9) * 0.6 + noise(world * 3.0) * 0.4;
    vec3 grass = mix(vec3(0.20, 0.33, 0.12), vec3(0.33, 0.47, 0.18), clumps);
    float blades = noise(world * 14.0);
    return grass * (0.85 + 0.3 * blades);
}

// The ground at a world position: patches of grass and dirt fixed in the world, with worn spots (texture1) turning bare.
vec3 groundColor(vec2 world)
{
    // Big soft patches; above the threshold is grass. A little fine noise keeps the patch edges ragged.
    float patches = noise(world * 0.16) * 0.6 + noise(world * 0.45) * 0.3 + noise(world * 2.2) * 0.1;
    float grass = smoothstep(0.36, 0.46, patches);

    // Wear: 0 untouched, 1 bare. The ragged noise makes worn spots fray at the edges instead of being round.
    vec2 wearUV = (world + worldHalfSize) / (2.0 * worldHalfSize);
    vec4 wearMap = texture(texture1, wearUV);
    // Past the world's edge (the apron, Hologram View only) nothing has been worn or made lush, and the map doesn't reach there
    float onMap = step(max(abs(wearUV.x - 0.5), abs(wearUV.y - 0.5)), 0.5);
    float wear = wearMap.r * onMap;
    float lush = wearMap.a * onMap;
    float frayed = wear + (noise(world * 4.0) - 0.5) * 0.3;

    // Around rocks the grass fills in even where the patches would leave dirt
    grass = max(grass, lush * smoothstep(0.1, 0.5, lush + (noise(world * 3.0) - 0.5) * 0.4));
    grass *= 1.0 - smoothstep(0.25, 0.65, frayed);

    // ...and grows deeper green, with thicker blades
    vec3 grassLook = grassColor(world);
    grassLook = mix(grassLook, grassLook * vec3(0.85, 1.12, 0.8) * (0.9 + 0.25 * noise(world * 22.0)), lush * 0.8);

    vec3 ground = mix(dirtColor(world), grassLook, grass);

    // Faint world grid, so panning is easy to see
    vec2 g = abs(fract(world * 0.5) - 0.5);
    float line = smoothstep(0.485, 0.5, max(g.x, g.y));
    ground += holoColor * line * 0.06;

    return ground;
}

// ---------------- THE POOL ----------------
// The same shape math as Pool.DistanceAt: how far a world spot is from the shore, below 0 in the water.

float smoothMin(float a, float b, float k)
{
    float h = max(k - abs(a - b), 0.0) / k;
    return min(a, b) - h * h * k * 0.25;
}

// How far a world spot is from the creek (Pool.StreamDistance), and which way the nearest piece of it flows (downstream).
float streamDistance(vec2 world, out vec2 flow)
{
    float best = 100000.0;
    flow = vec2(0.0);
    for (int i = 0; i < 24; i++)
    {
        if (i + 1 >= streamCount) break;
        vec2 a = streamPts[i].xy;
        vec2 ab = streamPts[i + 1].xy - a;
        float t = clamp(dot(world - a, ab) / max(dot(ab, ab), 0.000001), 0.0, 1.0);
        float radius = mix(streamPts[i].z, streamPts[i + 1].z, t) + streamSwell;
        float here = length(world - (a + ab * t)) - radius;
        if (here < best)
        {
            best = here;
            flow = normalize(ab);
        }
    }
    return best;
}

float waterDistance(vec2 world)
{
    float d = 100000.0;
    for (int i = 0; i < 3; i++)
    {
        if (i >= poolLobeCount) break;
        float here = length(world - poolLobes[i].xy) - poolLobes[i].z;
        d = (i == 0) ? here : smoothMin(d, here, 0.9);
    }
    if (streamCount >= 2)
    {
        vec2 flow;
        d = smoothMin(d, streamDistance(world, flow), 0.8);
    }
    return d;
}

// Which way the stream flows at the spot being shaded, and how much of the water here is stream (0 in the pool, 1 in the stream).
// Set in main before the water's height is looked up.
vec2 gFlow = vec2(0.0);
float gFlowAmount = 0.0;

// How high the water surface stands at a world spot: two slow drifting swells, plus the ripple rings.
// In the stream the swells run downstream, faster and stronger, so the glints visibly flow. They're carried for
// FlowSpan seconds, then start over while a second set, half a span behind, covers for them: carried on forever, the
// bends would shear the pattern into thin swirls.
// Only its slope is used (for the glints); the surface itself is drawn flat.
const float FlowSpan = 3.0;

float swells(vec2 world, vec2 moved1, vec2 moved2)
{
    return noise(world * 1.7 + moved1) * 0.012 + noise(world * 4.1 + moved2) * 0.005;
}

float waterHeight(vec2 world)
{
    float h = gFlowAmount < 1.0 ? swells(world, time * vec2(0.11, 0.07), time * vec2(-0.09, -0.14)) : 0.0;
    if (gFlowAmount > 0.0)
    {
        float turn = time / FlowSpan;
        float a = fract(turn), b = fract(turn + 0.5);
        vec2 startA = vec2(7.3, 3.1) * mod(floor(turn), 50.0), startB = vec2(5.7, 9.4) * mod(floor(turn + 0.5), 50.0) + 31.0;    // a new pattern each time
        vec2 carry = -gFlow * FlowSpan;
        float flowing = mix(swells(world, startB + carry * 0.9 * (b - 0.5), startB + carry * 1.8 * (b - 0.5)),
                            swells(world, startA + carry * 0.9 * (a - 0.5), startA + carry * 1.8 * (a - 0.5)), 1.0 - abs(a * 2.0 - 1.0));
        h = mix(h, flowing * 2.5, gFlowAmount);
    }
    for (int i = 0; i < 8; i++)
    {
        if (i >= rippleCount) break;
        float age = ripples[i].z;
        float r = length(world - ripples[i].xy);
        float front = 0.15 + age * 0.6;                              // the ring spreads outward
        float fadeOut = 1.0 - age / rippleLife;
        float ring = exp(-pow((r - front) / 0.12, 2.0)) * sin((r - front) * 40.0);
        h += ring * ripples[i].w * fadeOut * fadeOut * 0.015;
    }
    return h;
}

// ---------------- RAIN ----------------

// How far a world spot is from the nearest puddle's edge (below 0 inside one). The edge is ragged, and the water
// spreads where the dirt is most worn and pulls back where grass grows, so puddles follow the bare patch they sit in.
float puddleDistance(vec2 world, float wear)
{
    float d = 100000.0;
    for (int i = 0; i < 6; i++)
    {
        if (i >= puddleCount) break;
        float radius = puddles[i].z * puddles[i].w;
        if (radius <= 0.01) continue;
        d = min(d, length(world - puddles[i].xy) - radius);
    }
    return d + (noise(world * 3.0) - 0.5) * 0.16 + (0.55 - wear) * 0.35;
}

// Rain rings: one drop at a time lands in each small cell of standing water, at its own spot and rhythm;
// the harder it rains, the more cells have drops. Returns how bright the rings are here (0 to 1).
float rainRings(vec2 world)
{
    if (rain <= 0.0) return 0.0;
    vec2 cellPos = world * 2.5;                      // cells 0.4 units across
    vec2 cell = floor(cellPos);
    float period = 0.9 + hash(cell + 4.2) * 0.8;     // seconds between this cell's drops
    float t = time / period + hash(cell + 1.9);
    float k = floor(t);
    float grow = fract(t);                           // 0 as the drop hits, 1 as the ring is gone
    if (hash(cell + k * 0.71 + 8.8) > rain * 0.55) return 0.0;
    vec2 spot = vec2(hash(cell + k * 0.37 + 2.1), hash(cell + k * 0.53 + 5.3)) * 0.5 + 0.25;
    float r = length(fract(cellPos) - spot) / 2.5;   // world units from the drop
    float front = 0.02 + grow * 0.11;
    float strength = 0.5 + 0.5 * hash(cell + k * 0.29 + 3.7);    // some drops are bigger than others
    return exp(-pow((r - front) / 0.01, 2.0)) * (1.0 - grow) * (1.0 - grow) * strength;
}

// The water's color at a world spot before lighting: lighter and showing a little ground in the shallows, deep teal in the middle.
vec3 waterColor(float d, vec3 ground)
{
    float depth = smoothstep(0.0, 1.4, -d);
    vec3 water = mix(vec3(0.15, 0.25, 0.25), vec3(0.025, 0.07, 0.10), depth);
    return mix(water, ground * 0.5, (1.0 - smoothstep(0.0, 0.3, -d)) * 0.45);
}

// The sky's color in this direction (box space), for the water to mirror: the same gradient and glows as horizon.fs,
// without the discs, stars and wisps. The drifting clouds show as soft paler patches.
vec3 skyInWater(vec3 dir, vec2 world)
{
    float el = asin(clamp(dir.y, 0.0, 1.0));
    vec3 sky = mix(skyHorizon, skyZenith, pow(smoothstep(0.0, 0.9, el), 0.6));
    float flatSun = length(skySunDir.xz) * length(dir.xz);
    float sunSide = flatSun > 0.0001 ? max(dot(dir.xz, skySunDir.xz) / flatSun, 0.0) : 0.0;
    float halo = pow(max(dot(dir, skySunDir), 0.0), 12.0);
    vec3 glow = sunGlow * (exp(-pow(el / 0.25, 2.0)) * pow(sunSide, 3.0) * 0.6 + halo * 0.35)
              + highGlow * exp(-pow((el - 0.22) / 0.3, 2.0)) * (0.35 + 0.65 * sunSide);
    float cloud = cloudField(world + dir.xz / max(dir.y, 0.12) * 8.0, cloudCover);
    return mix(sky + glow, skyHorizon + glow * 1.2, cloud * CloudMirror);
}

// How much brighter or darker a storybook bird's color is here: faint rows of rounded feather tips on its back and wings.
// None on the face and breast, nor on beak, legs and eyes, which are the parts drawn in one plain color.
float feathers()
{
#ifdef STORYBOOK
    float around = atan(restPos.x, restPos.y + 0.1);    // around the body, 0 along the back
    float row = restPos.z * 6.0;
    vec2 tip = vec2(fract(around * 4.2 + 0.5 * mod(floor(row), 2.0)) - 0.5, fract(row));    // every other row is shifted by half a feather
    float edge = abs(length(vec2(tip.x, tip.y - 0.55)) - 0.42);
    float line = (1.0 - smoothstep(0.03, 0.16, edge)) * step(tip.y, 0.55);
    float some = smoothstep(0.30, 0.65, noise(vec2(restPos.z * 2.3 + 5.0, around * 2.1 + 17.0)));    // only here and there
    float dabs = noise(vec2(restPos.z * 4.0 + 9.0, around * 6.0 + 40.0)) - 0.5;

    float plumage = step(0.02, distance(birdMain, birdMark) + distance(birdMain, birdPale));
    float back = smoothstep(0.30, 0.62, length(restPos.xy + vec2(0.0, 0.1))) * smoothstep(-0.45, 0.0, restPos.y);
    return 1.0 + plumage * back * (1.0 - fragColor.a) * (FeatherDabs * dabs - FeatherLines * line * some);
#else
    return 1.0;
#endif
}

#ifdef STORYBOOK
// EYES. Two lids close over the ball, the upper one coming most of the way, and meet in a line that curves up at its ends.
const float LidsMeet = -0.28;        // where, from the ball's middle (0) to its bottom (-1)
const float LidCurve = 0.38;         // how much the line curves...
const float LidMiddle = 0.45;        // ...around here on the ball, which looks out and forward from the head
const vec3 EyeWarmth = vec3(0.62, 0.30, 0.10);    // light that went in at the top and glows low in the eye
const float EyeSky = 0.55;           // how strongly the sky is mirrored in it

// The eyeball's color here, before any light: the eye, a lid, or the dark edge of a lid. open: 1 where the eye shows.
vec3 eyeSurface(out float open)
{
    float line = LidsMeet + LidCurve * (restPos.z - LidMiddle) * (restPos.z - LidMiddle);
    float upper = mix(1.15, line, eye.y), lower = mix(-1.15, line, smoothstep(0.35, 1.0, eye.y));
    float aa = max(fwidth(restPos.y), 0.004);
    float gap = min(upper - restPos.y, restPos.y - lower);    // above 0 between the lids
    open = smoothstep(-aa, aa, gap);
    float lash = smoothstep(-0.055 - aa, -0.055 + aa, gap) * step(0.01, eye.y);
    return mix(mix(birdMark, birdMark * 0.22, lash), birdMain, open);
}

// What makes an eye look wet and awake, added to its lit color: the sky mirrored on its upper half, a warm glow low in
// it, one soft glint and a tiny second one across from it. All of it follows the light, so eyes dim at night but keep a spark.
vec3 eyeGloss(vec3 normal, vec3 toCamera, vec3 sky, vec3 horizon, float light)
{
    vec3 mirrored = reflect(-toCamera, normal);
    float side = 1.0 - max(dot(normal, toCamera), 0.0);
    vec3 up = normalize(vec3(0.0, 1.0, 0.0) - toCamera * toCamera.y);
    float high = dot(normal, up);    // -1 at the bottom of the ball as you see it, 1 at the top

    float window = smoothstep(0.10, 0.85, mirrored.y) * smoothstep(0.05, 0.6, high);
    vec3 gloss = mix(horizon, sky, smoothstep(0.2, 1.0, mirrored.y)) * window * (0.35 + 0.65 * side) * EyeSky;
    gloss += horizon * pow(side, 4.0) * 0.22;
    gloss += EyeWarmth * light * smoothstep(0.05, -0.75, high) * smoothstep(0.12, 0.55, side) * (1.0 - smoothstep(0.62, 0.95, side));

    // The glint leans toward you a little, so it slides over the eye when the head or you move, and fades as the eye turns away
    vec3 at = normalize(eyeShine + toCamera * 0.45 + up * 0.15);
    float shows = smoothstep(0.10, 0.45, dot(eyeShine, toCamera));
    float spark = mix(0.6, 1.0, light);
    gloss += vec3(1.0, 0.99, 0.95) * smoothstep(0.945, 0.970, dot(normal, at)) * shows * spark;
    vec3 across = normalize(toCamera * 1.75 * dot(at, toCamera) - at);
    gloss += vec3(0.80, 0.90, 1.0) * smoothstep(0.980, 0.998, dot(normal, across)) * shows * spark * 0.45;
    return gloss;
}
#endif

#ifdef ROCKS
// Noise all over a solid thing: the flat noise read from three sides, so it never smears down a steep face.
float solidNoise(vec3 p)
{
    return (noise(p.xy + 7.3) + noise(p.yz + 31.7) + noise(p.xz + 13.1)) / 3.0;
}

// Round, ragged lichen spots, growing in patches: a chance of one in every cell of a grid through the stone. x how much, y rim to middle, z which kind.
vec3 lichenSpots(vec3 p, float size, float amount)
{
    vec3 q = p / size + (solidNoise(p * 9.0) - 0.5) * 0.9;
    float ragged = (solidNoise(p * 34.0) - 0.5) * 0.9;
    vec3 home = floor(q), found = vec3(0.0);
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
    {
        vec3 cell = home + vec3(x, y, z);
        float roll = hash(cell.xy + cell.z * 17.17);
        if (roll > amount) continue;
        if (roll > amount * smoothstep(0.35, 0.60, noise(cell.xz * 0.37 + cell.y * 0.61))) continue;    // whole spots only, never cut off
        vec3 spot = cell + 0.25 + 0.5 * vec3(hash(cell.yz + 3.7), hash(cell.xz + 9.2), hash(cell.xy + 5.5));
        float reach = 0.25 + 0.40 * hash(cell.zx + cell.y * 5.3);
        float d = length(q - spot) / reach + ragged;
        float here = 1.0 - smoothstep(0.80, 1.0, d);
        if (here > found.x) found = vec3(here, d, hash(cell.xy * 1.7 + cell.z));
    }
    return found;
}

// A rock's own color at a spot in the world: stone in two tones with pale worn edges, then lichen, then moss.
// fragColor holds the model's masks: r baked shade, g where moss likes to grow, b worn edges, a which stone of a cluster.
vec3 rockSurface(vec3 p)
{
    float broad = solidNoise(p * 2.6), fine = solidNoise(p * 15.0);
    vec3 stone = mix(colDiffuse.rgb, stoneB, clamp(smoothstep(0.35, 0.65, broad) * 0.7 + (fragColor.a - 0.35) * 0.9, 0.0, 1.0));
    stone *= 0.90 + 0.20 * fine;
    stone *= 1.0 - 0.10 * smoothstep(0.56, 0.68, solidNoise(p * 52.0));         // dark flecks
    stone = mix(stone, stone * 1.16 + 0.025, fragColor.b * 0.8);                 // edges worn pale

    vec3 spots = lichenSpots(p, 0.19, lichen * 0.34);
    vec3 crust = spots.z < 0.55 ? lichenColor : PaleLichen;
    crust *= 0.82 + 0.25 * smoothstep(0.3, 0.9, spots.y) + 0.12 * (fine - 0.5);  // brighter toward the rim
    stone = mix(stone, crust, spots.x * 0.88);

    float grows = fragColor.g + (broad - 0.5) * 0.55 + (fine - 0.5) * 0.30;
    float line = 1.0 - moss * 0.72;
    float cover = smoothstep(line - 0.015, line + 0.015, grows);
    float thick = smoothstep(line, line + 0.22, grows);
    vec3 green = mix(MossDark, MossLight, thick * 0.65 + 0.7 * (solidNoise(p * 21.0) - 0.4));
    stone *= 1.0 - 0.30 * smoothstep(line - 0.07, line, grows) * step(0.01, moss);    // the cushion's shadow on the stone
    return mix(stone, green, cover * step(0.01, moss)) * fragColor.r;
}
#endif

#ifdef FEEDERS
const float SeedNightTube = 1.6;     // seed gets this much more light from all around at night: in the tube...
const float SeedNightTray = 0.6;     // ...and in the tray, which is seen from above

// Seeds lying every which way on a surface: in every cell of a grid one oval seed, the topmost one shows.
// across: seeds before the pattern meets itself again going round the tube (0 for the flat tray). Gives which kind (0 to 1) and how lit.
vec2 seedsAt(vec2 q, float across)
{
    vec2 home = floor(q);
    float best = -1.0, kind = 0.0, light = 0.32;
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
    {
        vec2 cell = home + vec2(x, y), id = cell;
        if (across > 0.0) id.x = mod(id.x, across);
        float over = hash(id + 2.7);
        if (over <= best) continue;
        float turn = hash(id + 9.1) * 3.1416;
        vec2 d = q - cell - 0.5 - 0.62 * (vec2(hash(id + 4.4), hash(id + 6.2)) - 0.5);
        d = vec2(cos(turn) * d.x + sin(turn) * d.y, cos(turn) * d.y - sin(turn) * d.x) / vec2(0.78, 0.50);
        float r = dot(d, d);
        if (r > 1.0) continue;
        best = over;
        kind = hash(id + 1.3);
        light = (0.62 + 0.42 * sqrt(1.0 - r)) * (0.80 + 0.30 * hash(id + 7.9)) - 0.10 * smoothstep(0.02, 0.0, abs(d.y)) * step(abs(d.x), 0.7);
    }
    return vec2(kind, light);
}

vec4 feederSurface()
{
    if (part == 3)    // the clear tube: a faint film with a soft streak of light, clearer face on
    {
        vec3 toCamera = normalize(viewPos - fragPosition);
        vec3 n = normalize(fragNormal);
        float face = abs(dot(n, toCamera));
        float streak = smoothstep(0.93, 0.99, dot(n, normalize(toCamera + vec3(0.45, 0.0, 0.0))));
        return vec4(vec3(0.80, 0.90, 0.92), colDiffuse.a * (0.25 + 1.6 * pow(1.0 - face, 2.0) + 1.3 * streak));
    }
    if (part != 0)
    {
        float cell = part == 1 ? 0.019 : 0.0185;
        vec2 q = part == 1 ? fragTexCoord * seedSize.xz / cell : vec2(0.0);
        float height = 0.0, round = 0.0;
        if (part == 2)
        {
            // How far round and how high, from the model's own normal and uv
            vec3 n = normalize(fragNormal);
            round = 28.0;
            height = fragTexCoord.x;
            float c = cos(boxYaw), s = sin(boxYaw);
            q = vec2(atan(s * n.x + c * n.z, c * n.x - s * n.z) / 6.28318 * round + round, height * seedSize.y / cell);
            if (n.y > 0.5)    // the top of the heap
            {
                vec3 p = fragPosition - holoOrigin;
                q = (vec2(c * p.x - s * p.z, s * p.x + c * p.z) / viewZoom + viewCenter) / (3.0 * cell);
                round = 0.0;
            }
        }
        vec2 seed = seedsAt(q, round);
        // The tray's seed lies mixed; the tube's in layers, a little ragged where they meet
        float pick = part == 1 ? seed.x : clamp(height + (seed.x - 0.5) * 0.02 / max(seedSize.y, 0.02), 0.0, 0.999);
        vec3 color = seedColors[max(seedCount - 1, 0)];
        for (int i = 5; i >= 0; i--) if (i < seedCount && pick <= seedTops[i]) color = seedColors[i];
        color = mix(color, color * vec3(1.12, 0.98, 0.80), 0.5 * hash(vec2(seed.x * 91.0, 3.0)));
        return vec4(pow(color, vec3(1.25)) * seed.y * 0.66, 1.0);
    }
    float shade = fragColor.r;
    if (fragColor.a > 0.75)
    {
        // Weathered wood: gray-brown, long grain, dark cracks, a few knots, paler where it is worn
        vec2 g = vec2(fragTexCoord.x * 7.0, fragTexCoord.y * 95.0);
        float bend = noise(vec2(g.x * 0.6, g.y * 0.08)) * 5.0;
        float grain = noise(vec2(g.x, g.y + bend)) * 0.6 + noise(vec2(g.x * 2.3, g.y * 2.4 + bend * 2.0)) * 0.4;
        float broad = noise(vec2(g.x * 0.9 + 4.0, g.y * 0.10));
        vec3 wood = mix(vec3(0.25, 0.195, 0.15), vec3(0.50, 0.435, 0.355), clamp(grain * 0.75 + broad * 0.4 - 0.05, 0.0, 1.0));
        wood = mix(wood, wood * vec3(1.16, 0.96, 0.76), broad * 0.6);
        wood *= 1.0 - 0.55 * smoothstep(0.80, 0.92, noise(vec2(g.x * 0.55 + 9.0, g.y * 0.75 + bend)));
        return vec4(wood * shade, 1.0);
    }
    if (fragColor.a > 0.25)    // paint, a little chalky
        return vec4(paint * shade * (0.92 + 0.16 * noise(fragPosition.xy * 9.0)), 1.0);
    return vec4(vec3(0.17, 0.16, 0.155) * shade, 1.0);    // iron
}
#endif

void main()
{
    // fragPosition is in scene space, already turned with the hologram.
    // boxPos moves it back to this hologram's origin and undoes the turn, so the fog, ground and bands line up with it.
    vec3 p = fragPosition - holoOrigin;
    float c = cos(boxYaw);
    float s = sin(boxYaw);
    vec3 boxPos = vec3(c * p.x - s * p.z, p.y,
                       s * p.x + c * p.z);

    // Color comes from the texture and the material color (colDiffuse).
    // fragColor is ignored: the meshes have no vertex colors, and some
    // drivers fill the missing value with zero, which made birds invisible.
    // The exception is seed grains: grain.vs fills fragColor with each grain's own color.
    vec4 base = useVertexColor == 1 ? vec4(fragColor.rgb, 1.0) : texture(texture0, fragTexCoord) * colDiffuse;

    // A storybook bird: fragColor holds masks (r marking with 0.5 as its border, g pale belly, b baked shadow),
    // so one model takes any bird's colors. colDiffuse is the bird's plumage tint.
    if (storybook == 1)
    {
        float aa = max(fwidth(fragColor.r), 0.002);
        vec3 soft = mix(mix(mix(birdMain, birdPale, fragColor.g * 0.7), birdVent, fragTexCoord.y), birdCap, fragTexCoord.x);
        vec3 zones = mix(soft, birdMark, smoothstep(0.5 - aa, 0.5 + aa, fragColor.r));
        base = vec4(zones * fragColor.b * colDiffuse.rgb * feathers(), colDiffuse.a);
    }

#ifdef STORYBOOK
    float eyeOpen = 0.0;
    if (eye.x > 0.5) base = vec4(eyeSurface(eyeOpen) * colDiffuse.rgb, colDiffuse.a);
#endif

    // Guard against a zero-length normal, which would turn into NaN
    vec3 normal = length(fragNormal) > 0.0001 ? normalize(fragNormal) : vec3(0.0, 1.0, 0.0);

    // How fragPosition changes across neighboring pixels gives two lines lying flat on this triangle;
    // their cross product points straight out of it. Flipped if needed so it faces the camera.
    if (flatShade == 1)
    {
        normal = normalize(cross(dFdx(fragPosition), dFdy(fragPosition)));
        if (dot(normal, viewPos - fragPosition) < 0.0) normal = -normal;
    }

#ifdef ROCKS
    base = vec4(rockSurface(vec3(boxPos.x / viewZoom + viewCenter.x, boxPos.y / viewZoom, boxPos.z / viewZoom + viewCenter.y)), 1.0);
#endif

#ifdef FEEDERS
    base = feederSurface();
    base.rgb = mix(base.rgb * colDiffuse.rgb, vec3(1.0), paler);
    if (part != 3) base.a = colDiffuse.a;
    if (part == 3 && dot(normal, viewPos - fragPosition) < 0.0) discard;
#endif

    // The pool is part of the floor: water where waterDistance is below 0, damp dark ground along the shore.
    // Rain puddles are too (puddleDistance), and rain soaks the rest of the ground darker.
    float wet = 0.0;                     // 1 on the water (pool or puddle), 0 on land (soft across the waterline)
    float waterline = 0.0;               // 1 right at the waterline, for its faint glow
    float rippleShine = 0.0;
    if (isFloor == 1)
    {
        vec2 world = boxPos.xz / viewZoom + viewCenter;
        vec3 ground = groundColor(world);
        // (the floor keeps its mesh normal, so the swells catch the sun; the water below tips it from straight up)

        // Rain-soaked ground: darker and a little cooler
        ground *= mix(vec3(1.0), vec3(0.68, 0.70, 0.74), groundWet);

        // Rain puddles: thin still water over the dirt, glassy with the gray sky in it, the dirt showing through at the rim
        float puddle = 0.0;
        if (puddleCount > 0)
        {
            float wear = texture(texture1, (world + worldHalfSize) / (2.0 * worldHalfSize)).r;
            float pd = puddleDistance(world, wear);
            if (pd < 0.3)
            {
                float aa = max(fwidth(pd), 0.002);
                puddle = 1.0 - smoothstep(-aa, aa, pd);
                vec3 still = mix(ground * 0.65, vec3(0.16, 0.20, 0.23), smoothstep(0.0, 0.25, -pd) * 0.6);
                ground = mix(ground, still, puddle);
            }
        }

        float d = poolLobeCount > 0 ? waterDistance(world) : 100000.0;
        if (d < 0.5)
        {
            // A little ragged noise so the shore isn't a perfect curve; aa softens the waterline over about a pixel
            d += (noise(world * 5.0) - 0.5) * 0.06;

            // In the stream, which way it flows (fades out where the stream opens into the pool)
            if (streamCount >= 2)
            {
                float streamD = streamDistance(world, gFlow);
                gFlowAmount = 1.0 - smoothstep(0.0, 0.8, streamD - d);
            }
            float aa = max(fwidth(d), 0.002);
            wet = 1.0 - smoothstep(-aa, aa, d);
            waterline = exp(-pow(d / max(0.025, aa * 1.2), 2.0));

            // Damp ground along the shore: darker and a touch cooler toward the water
            float damp = 1.0 - smoothstep(0.0, 0.4, d);
            ground = mix(ground, ground * vec3(0.55, 0.6, 0.62), damp * 0.8);

            ground = mix(ground, waterColor(d, ground), wet);
        }

        // On the pool and the puddles alike: the surface's slope (from the swells and ripples) tips the normal,
        // in world axes, then turned into scene space
        wet = max(wet, puddle);
        if (wet > 0.0)
        {
            const float e = 0.03;
            float h0 = waterHeight(world);
            vec2 slope = vec2(waterHeight(world + vec2(e, 0.0)) - h0, waterHeight(world + vec2(0.0, e)) - h0) / e;
            vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
            vec3 sceneNormal = normalize(vec3(c * n.x + s * n.z, n.y, -s * n.x + c * n.z));
            normal = normalize(mix(normal, sceneNormal, wet));
            rippleShine = clamp(length(slope) * 4.0, 0.0, 1.0) * wet;
        }
        base = vec4(ground, 1.0);

        // The Designer's floor: no grass, water or puddles, just a dark level grid, so the birb stands out
        if (plainFloor == 1)
        {
            wet = 0.0;
            waterline = 0.0;
            rippleShine = 0.0;
            normal = vec3(0.0, 1.0, 0.0);
            vec2 gridPos = boxPos.xz / 0.5;
            vec2 gridDist = abs(fract(gridPos - 0.5) - 0.5) / max(fwidth(gridPos), vec2(0.0001));
            float gridLine = 1.0 - min(min(gridDist.x, gridDist.y), 1.0);
            base = vec4(mix(vec3(0.07, 0.10, 0.12), holoColor * 0.55, gridLine * 0.7), 1.0);
        }
    }

    // Light from all around, plus the sun (or moon) from its side. Faces turned away from it get their fill light
    // tinted by shadeColor (cool shade against a warm sun at golden hour). The ground counts as facing the light,
    // and at golden hour it catches a share of the low sun even though the sun is nearly level with it.
    float facingLight = dot(normal, normalize(lightDir));
    float diffuse = max(facingLight, 0.0);
    float lit = (isFloor == 1) ? 1.0 : smoothstep(-0.2, 0.4, facingLight);
    if (isFloor == 1) diffuse = max(diffuse, GroundSunShare * golden);
    vec3 ambient = ambientLight * mix(shadeColor, vec3(1.0), lit);

    // Storybook birds: the sun's light in one soft band with a gentle lift toward it, and a shaded underside
    if (storybook == 1)
    {
        // On a bent neck the smooth normal can point at the ground though the skin faces up, which would put a dark smudge
        // there. So the drawn surface counts too, whichever is lighter (SkinSlack keeps its facets from showing).
        vec3 skin = normalize(cross(dFdx(fragPosition), dFdy(fragPosition)));
        if (dot(skin, viewPos - fragPosition) < 0.0) skin = -skin;
        float toLight = max(facingLight, dot(skin, normalize(lightDir)) - SkinSlack);
        float up = max(normal.y, skin.y - SkinSlack);
        float around = 0.5 + 0.5 * toLight;
        float edge = ShadeEdge - HeadLighter * fragColor.a;
        float band = smoothstep(edge - ShadeSoft, edge + ShadeSoft, around) * 0.74 + 0.26 * smoothstep(0.5, 1.0, around);
        band = max(band, GoldenShade * golden);
        diffuse = band * 0.95;
        ambient *= mix(UnderLight, SkyLight, smoothstep(-0.85, 0.65, up)) * (1.0 + StoryNightLight * nightLevel);
        ambient = mix(ambient, dot(ambient, vec3(0.299, 0.587, 0.114)) * PaleMoon, StoryPaleMoon * nightLevel);
        base.rgb *= mix(vec3(0.86, 0.68, 1.12), vec3(1.06, 1.03, 0.98), min(band * 1.7, 1.0));
    }

#if defined(ROCKS) || defined(FEEDERS)
    // Rocks and feeders take the birds' soft light: a lit side, a cool shaded side, and a top that faces the open sky
    {
        float around = 0.5 + 0.5 * facingLight;
        float band = smoothstep(RockShade - RockSoft, RockShade + RockSoft, around) * 0.72 + 0.28 * smoothstep(0.5, 1.0, around);
        band = max(band, GoldenShade * golden);
        diffuse = band * 0.95;
        ambient *= mix(UnderLight, SkyLight, smoothstep(-0.5, 0.8, normal.y));
        base.rgb *= mix(vec3(0.88, 0.82, 1.05), vec3(1.04, 1.02, 0.98), min(band * 1.7, 1.0));
    }
#endif
#ifdef FEEDERS
    if (part == 1 || part == 2) ambient *= 1.0 + (part == 2 ? SeedNightTube : SeedNightTray) * nightLevel;    // so the level can still be read
#endif

    // A drifting cloud's shadow takes away most of the sun and a little of the sky's light
    if (cloudShadow > 0.0)
    {
        float shadow = cloudField(boxPos.xz / viewZoom + viewCenter, cloudCover) * cloudShadow;
        diffuse *= 1.0 - shadow;
        ambient *= 1.0 - shadow * ShadowSkyShare;
    }

    // The hawk's shadow, on the ground and on whatever stands under it
    if (hawkShadow.w > 0.0)
    {
        float hawk = hawkShape(boxPos.xz / viewZoom + viewCenter) * hawkShadow.w;
        diffuse *= 1.0 - hawk * HawkDarkness;
        ambient *= 1.0 - hawk * HawkSkyShare;
    }
#if !defined(STORYBOOK) && !defined(ROCKS) && !defined(FEEDERS)
    // Soft shadows on the ground: a patch under everything standing on it, and the sun's shadow. Fainter on water.
    if (isFloor == 1 && shadowSpan > 0.0)
    {
        vec2 off = boxPos.xz / viewZoom / (2.0 * shadowSpan);
        vec2 shade = texture(texture2, vec2(0.5 + off.x, 0.5 - off.y)).rg * step(max(abs(off.x), abs(off.y)), 0.5) * (1.0 - 0.7 * wet);
        float contact = shade.r * shadowContact;
        diffuse *= (1.0 - contact) * (1.0 - shade.g * shadowSun);
        ambient *= (1.0 - contact * 0.85) * (1.0 - shade.g * shadowSun * 0.3);
    }
#endif
    vec3 color = base.rgb * (ambient + directLight * diffuse);

    // At night, colors grow quieter (the lit bulb keeps its own)
    color = mix(color, vec3(dot(color, vec3(0.299, 0.587, 0.114))), nightLevel * (storybook == 1 ? StoryNightMute : NightMute) * (1.0 - selfLit));

    // The store's lamp: a warm light from one spot, fading with distance. Faces turned away still catch half
    // (light bouncing around a small wooden room), so the room reads as softly lit rather than spotlit.
    if (lampColor.r + lampColor.g + lampColor.b > 0.0)
    {
        vec3 toLamp = lampPos - fragPosition;
        float d = length(toLamp);
        float falloff = 1.0 / (1.0 + (d * d) / (lampReach * lampReach));
        float facing = max(dot(normal, toLamp / max(d, 0.001)), 0.0) * 0.5 + 0.5;
        float on = min(max(lampColor.r, max(lampColor.g, lampColor.b)), 1.0);
        color *= 1.0 - LampIndoor * on;    // indoors, the night's blue light gives way to the lamp
        color += base.rgb * lampColor * falloff * facing;
    }

    // Something that gives off its own light shows its own color, bright, whatever the time of day
    color = mix(color, base.rgb * 1.3, selfLit);

    // On the water: the sun's (or moon's) glint off the moving surface, the sky mirrored in it,
    // a few slow sparkles, and the waterline's soft hologram glow
    if (wet > 0.0 || waterline > 0.0)
    {
        vec3 toCamera = normalize(viewPos - fragPosition);
        vec3 halfway = normalize(normalize(lightDir) + toCamera);
        float glint = pow(max(dot(normal, halfway), 0.0), 160.0);
        float sheen = pow(1.0 - max(dot(normal, toCamera), 0.0), 4.0);
        vec2 world = boxPos.xz / viewZoom + viewCenter;
        vec2 cell = floor(world * 5.0);
        float sparkle = step(0.9, hash(cell)) * pow(max(sin(time * (1.0 + hash(cell + 3.1) * 1.5) + hash(cell + 9.7) * 6.28), 0.0), 24.0)
                      * (1.0 - smoothstep(0.08, 0.14, length(fract(world * 5.0) - 0.5)));
        color += directLight * (glint * 0.45 + sparkle * 0.3 + rippleShine * 0.06) * wet;
        // The sky mirrored in it: more the flatter you look along the water
        vec3 mirrored = reflect(-toCamera, normal);
        vec3 mirroredBox = normalize(vec3(c * mirrored.x - s * mirrored.z, abs(mirrored.y), s * mirrored.x + c * mirrored.z));
        color = mix(color, skyInWater(mirroredBox, world), mix(MirrorLeast, MirrorMost, sheen) * wet);
        color += (ambientLight * 0.35 + directLight * 0.1) * rainRings(world) * wet;
        color += holoColor * waterline * 0.1;
    }

    // Hologram tint: blend part of the color toward the hologram hue
    float lum = dot(color, vec3(0.299, 0.587, 0.114));
    // (the floor gets less tint so the grass still reads as green and the dirt as brown)
    float tintAmount = ((isFloor == 1) ? 0.08 : 0.25) * (1.0 - GoldenTintEase * golden);
    if (storybook == 1) tintAmount *= mix(StoryTintDay, StoryTintLow, max(golden, nightLevel));
#if defined(ROCKS) || defined(FEEDERS)
    tintAmount *= RockTint;
#endif
    color = mix(color, holoColor * lum * 1.6, tintAmount);

    // Rim glow on the edges of models
    if (isFloor == 0)
    {
        vec3 toCamera = normalize(viewPos - fragPosition);
        float rim = pow(1.0 - max(dot(normal, toCamera), 0.0), 3.0);
        if (storybook == 1)
        {
            // The far side of a thin part, seen through its edge, gets none
            rim *= mix(StoryRimDay, StoryRimNight, nightLevel);
            if (!gl_FrontFacing && dot(normal, toCamera) < 0.0) rim = 0.0;
            // On a bent neck or over the crest the smooth normal can point away though the skin faces us; a glow there is a bright blotch
            vec3 skin = normalize(cross(dFdx(fragPosition), dFdy(fragPosition)));
            float faces = abs(dot(skin, toCamera));
            float neck = smoothstep(0.0, 0.1, fragColor.a);
            rim *= mix(1.0, 1.0 - smoothstep(0.25, 0.6, faces), neck);
        }
#ifdef STORYBOOK
        rim *= 1.0 - eyeOpen;    // an eye has its own shine
#endif
        color += holoColor * rim * rimGlow * (1.0 + NightRim * nightLevel);
    }

#ifdef STORYBOOK
    if (eyeOpen > 0.0)
    {
        vec3 light = ambient + directLight * diffuse;
        color += eyeGloss(normal, normalize(viewPos - fragPosition), skyZenith, skyHorizon, clamp(dot(light, vec3(0.33)) * 1.1, 0.0, 1.0)) * eyeOpen;
    }
#endif

    // Edge look: things nearing a wall turn into plain hologram, like a projected figure (not the floor).
    // 'holo' is 0 more than edgeWidth from every wall and edgeStrength right at a wall.
    float holo = 0.0;
    vec2 q = abs(boxPos.xz) / holoHalfWidth;
    float edge = max(q.x, q.y);
    if (isFloor == 0 && edgeStrength > 0.0)
    {
        float toWall = holoHalfWidth * (1.0 - edge);
        holo = (1.0 - smoothstep(0.0, max(edgeWidth, 0.01), toWall)) * edgeStrength;
        vec3 toCamera = normalize(viewPos - fragPosition);
        float rim = pow(1.0 - max(dot(normal, toCamera), 0.0), 2.0);
        color = mix(color, holoColor * (0.35 + lum * 1.4), min(holo * EdgeTint, 1.0));
        color += holoColor * rim * EdgeRim * holo;
    }

    // Fine horizontal scan bands drifting upward
    float bands = 0.5 + 0.5 * sin(boxPos.y * 55.0 - time * 4.0);
    color += holoColor * bands * 0.04;

    // A slow bright sweep that rises through the cube every few seconds
    float sweepY = mod(time * 0.9, cubeHeight + 3.0) - 1.5;
    float sweep = exp(-pow((boxPos.y - sweepY) * 3.5, 2.0));
    color += holoColor * sweep * 0.2;

    // Fog: a thin fade at the cube's sides, and a softer one toward the ceiling.
    // 'edge' is 0 in the middle and 1 at a side or corner (same math as ViewWindow.EdgeAmount), so the ground
    // fills the square. Past 1 fade is 0, so the floor beyond the walls gets discarded.
    // Swallow moves both ends of the fade inward, past the middle, so the fog closes in from the sides.
    float clearUntil = mix(fogStart, -0.4, swallow);
    float goneBy = mix(1.0, 0.0, swallow);
    float fade = 1.0 - smoothstep(clearUntil, goneBy, edge);
    // Standing in the garden (5.09): the whole cube is clear, so you see the same patch as in the room view, and the garden
    // carries on past the walls, fading over ObserverMargin. Measured as distance outside the square (round corners),
    // and the same past the world's edge, so the world never shows beyond it. Same math as ViewWindow.FogFade.
    vec2 pastWall = max(abs(boxPos.xz) - holoHalfWidth, 0.0);
    vec2 pastWorld = max(abs(boxPos.xz / viewZoom + viewCenter) - worldHalf, 0.0) * viewZoom;
    float outside = max(length(pastWall), length(pastWorld)) / (holoHalfWidth * ObserverMargin);
    fade = mix(fade, 1.0 - smoothstep(0.0, 1.0, outside), observer);
    fade *= 1.0 - smoothstep(cubeHeight * 0.7, cubeHeight, boxPos.y);

    // Starting up: only what's below the rising edge shows, softly, and the whole picture brightens as it rises
    float revealY = reveal * (cubeHeight + 1.0) - 0.5;
    fade *= 1.0 - smoothstep(revealY - 0.6, revealY, boxPos.y);
    fade *= smoothstep(0.0, 0.4, reveal);

    // As things fade, they also shift toward a dim haze (hologram-colored by day, deep blue at night)
    color = mix(color, hazeColor, (1.0 - fade) * 0.6);

    // Edge look, part two: horizontal see-through stripes that open up toward the wall,
    // and a bright line where the fog is cutting the thing off (brightest halfway through the fade)
    float solid = 1.0;
    if (holo > 0.0)
    {
        float stripe = boxPos.y * StripesPerUnit - time * StripeDrift;
        float across = abs(fract(stripe) - 0.5) * 2.0;    // 0 in a stripe's middle, 1 at its ends
        // Stripes fade out on faces pointing up or down (a rock's top), where they'd spread into wide blotches
        float side = 1.0 - smoothstep(0.55, 0.9, abs(normal.y));
        float gap = min(holo * EdgeGaps, 0.85) * side;
        float aa = fwidth(stripe) * 2.0;                   // soft over about a pixel, so the stripes don't shimmer
        solid = 1.0 - smoothstep(1.0 - gap - aa, 1.0 - gap + aa, across) * smoothstep(0.0, 0.05, gap);
        solid *= 1.0 - min(holo * EdgeSeeThrough, 0.6);
        color += holoColor * fade * (1.0 - fade) * 4.0 * EdgeCutGlow * min(holo, 1.0);
    }

    float alpha = base.a * fade * solid;
    if (alpha < 0.01) discard;

    finalColor = vec4(color, alpha);
}
