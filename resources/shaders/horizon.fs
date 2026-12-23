#version 330

// The Hologram View's sky (HorizonSky.cs): drawn over the whole screen behind the hologram while you stand in the garden.
// A sky that follows the time of day, the sun or moon, stars at night, and three faint rows of hills and trees on the
// horizon that rise out of the mist. In a storm, lightning glows in the clouds and a far strike can show a faint bolt
// over the treeline; high, wispy clouds catch the low sun's color, and a rosy band rises opposite it; after rain, a rainbow can stand opposite the sun. Everything is worked out from the direction each pixel looks in, turned back into
// box space so the sky and the treeline turn with the garden. The garden's own fog fades into the horizon color.

in vec2 fragTexCoord;
in vec4 fragColor;

uniform vec2 resolution;      // the screen in pixels
uniform vec3 camForward;      // the hologram camera, in scene space
uniform vec3 camRight;
uniform vec3 camUp;
uniform float tanHalfFov;     // tan of half the camera's vertical view angle
uniform float boxYaw;         // how far the garden is turned (radians)
uniform vec3 sunDir;          // toward the sun, in box space (below the horizon at night)
uniform vec3 moonDir;         // toward the moon, in box space
uniform vec3 skyZenith;       // straight up
uniform vec3 skyHorizon;      // at the horizon (the fog's haze matches it)
uniform vec3 sunGlow;         // the warm glow around the sun and along the horizon on its side; strongest at dawn and dusk
uniform vec3 highGlow;        // a second glow above that one, reaching higher; only at dawn and dusk
uniform vec3 belt;            // the rosy band on the side of the sky away from the sun, while it's at the horizon
uniform float shadowTop;      // the top of the dark band under it (radians above the horizon): the ground's own shadow, rising
uniform vec3 sunColor;        // the sun's disc: pale high up, golden orange at its rim when low
uniform float sunSize;        // ...and its radius (radians), a little bigger when low
uniform float wisps;          // how many high, wispy clouds there are (SkyMood.Wisps): 0 none
uniform vec3 wispColor;       // their own color; the sun's glow is added to it
uniform vec3 treeNear;        // the nearest row of trees, and the farthest row of hills
uniform vec3 treeFar;
uniform float stars;          // how much the stars and moon show: 0 by day, 1 at night (less under cloud)
uniform float sunShows;       // how much the sun's disc shows (0 under cloud or below the horizon)
uniform float moonShows;      // how much the moon shows: from sunset on, less under cloud
uniform vec3 holoColor;
uniform float time;
uniform float alpha;          // how far the camera has stepped into the garden
uniform float cloudCover;     // how much of the sky the drifting clouds cover (Weather.Cover): 0 clear, 1 solid
uniform vec2 cloudDrift;      // how far they've drifted, in world units (Weather.CloudDrift)
uniform vec2 viewCenter;      // the garden's middle in the world: the clouds overhead are found from here
uniform vec3 cloudLit;        // the clouds' sunny (or moonlit) side
uniform vec3 cloudShade;      // their thick middles and shaded sides
uniform float flash;          // the lightning's glow right now (Weather.Flash, softened by the Settings switch): 0 none
uniform vec2 flashDir;        // which way the strike was, in box space (x, z)
uniform float flashFar;       // how far off: 0 overhead (the whole sky glows) to 1 far (only its own side)
uniform float bolt;           // how bright the strike's bolt shows over the treeline (0 for none)
uniform float boltSeed;       // shapes the bolt
uniform float rainbow;        // how strongly the rainbow shows (Weather.Rainbow): 0 none
uniform vec2 rainFront;       // which way the rain moved off, in box space (x, z): the bow stands on that side

out vec4 finalColor;

// SHAPES (radians above the horizon)
const float MoonSize = 0.016;
const float StarCells = 140.0;    // star cells per unit of direction; more is finer
const float StarShare = 0.02;     // share of cells with a star
const float RidgeGlow = 0.05;     // the faint hologram line along the nearest ridge
const float CloudHeight = 8.0;    // how high the cloud layer is, in world units (sets how big clouds look overhead)
const float CloudOpacity = 0.92;  // how much a cloud's thick middle hides what's behind it
const float Earthshine = 0.12;    // the moon's dark side, faintly lit, at night

const float SoftFrom = 0.8;       // the sky's brightness is squeezed gently above this...
const float SoftShare = 0.45;     // ...by this much (0 clips, 1 keeps every color but loses the glare around the sun)

// HIGH, WISPY CLOUDS
const float WispHeight = 14.0;    // how high they are, in world units: well above the others, so they drift past more slowly
const vec2 WispWay = vec2(0.94, 0.34);    // the high wind that draws them out (always the same, so they never swing round)
const float WispOpacity = 0.7;

// LIGHTNING
const vec3 FlashColor = vec3(0.62, 0.68, 0.88);    // a cool blue-white
const float FlashSky = 0.4;       // how much a full glow lifts the sky and clouds
const float FarSide = 6.0;        // how tightly a far strike's glow keeps to its own side (higher is tighter)
const float BoltTop = 0.17;       // where a bolt leaves the cloud base (radians above the horizon), give or take
const float BoltReach = 0.05;     // how far either side of its line a bolt may wander, in radians

// RAINBOW (angles from the point opposite the sun, in radians)
const float BowOuter = 0.733;     // 42 degrees: the primary bow's red outer edge
const float BowWidth = 0.031;     // about 1.8 degrees across, red to violet
const float SecondInner = 0.890;  // 51 degrees: the second bow's red inner edge, colors the other way round
const float SecondWidth = 0.055;
const float BowBright = 0.42;     // how bright the primary bow is at full strength
const float SecondBright = 0.15;  // ...and the second
const float InsideGlow = 0.05;    // the sky inside the bow is a little brighter
const float DarkBand = 0.05;      // and between the two bows a little darker

float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float hash3(vec3 p)
{
    return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453);
}

float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x),
               mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}

// The drifting clouds, by world position: 0 open sky, 1 inside a cloud.
// The SAME function as in hologram.fs (the clouds' shadows on the ground). Keep the two in step.
float cloudField(vec2 world, float cover)
{
    if (cover <= 0.001) return 0.0;
    vec2 p = (world - cloudDrift) * 0.14;
    float f = noise(p) * 0.5 + noise(p * 2.03 + 7.1) * 0.27 + noise(p * 4.1 + 3.7) * 0.15 + noise(p * 8.3 + 1.3) * 0.08;
    f = (f - 0.5) * 1.8 + 0.5;
    float threshold = mix(0.85, 0.0, cover);
    return smoothstep(threshold, threshold + 0.12, f);
}

// The high clouds, by world position: long thin streaks in loose patches. 0 open sky, 1 the middle of a streak.
float wispField(vec2 world)
{
    vec2 p = world - cloudDrift * 0.5;
    vec2 q = vec2(dot(p, WispWay) * 0.035, dot(p, vec2(-WispWay.y, WispWay.x)) * 0.13);
    q += (vec2(noise(q * 1.3 + 4.7), noise(q * 1.3 + 9.2)) - 0.5) * vec2(0.5, 0.7);    // bends the streaks a little
    float f = noise(q) * 0.45 + noise(q * vec2(2.1, 3.1) + 5.3) * 0.33 + noise(q * vec2(4.0, 8.3) + 2.9) * 0.22;
    float patches = smoothstep(0.25, 0.65, noise(p * 0.028 + 13.1));
    return smoothstep(0.42, 0.82, f) * patches;
}

// A soft spectrum, 0 violet to 1 red, eased a little toward white so it sits in the hologram's palette.
vec3 spectrum(float t)
{
    float hue = (1.0 - clamp(t, 0.0, 1.0)) * 0.75;    // red 0, through yellow, green and blue, to violet 0.75
    vec3 c = clamp(abs(mod(hue * 6.0 + vec3(0.0, 4.0, 2.0), 6.0) - 3.0) - 1.0, 0.0, 1.0);
    return mix(c, vec3(1.0), 0.2);
}

// How much a band from 'inner' to 'inner + width' covers this angle, with soft edges; t is set to how far across it is.
float bowBand(float angle, float inner, float width, out float t)
{
    t = (angle - inner) / width;
    return smoothstep(0.0, 0.2, t) * (1.0 - smoothstep(0.8, 1.0, t));
}

// Noise around the horizon: sampled on a circle so it joins up seamlessly all the way round.
float around(vec2 compass, float scale, float seed)
{
    return noise(compass * scale + vec2(seed, seed * 1.7));
}

// Tree tops along the horizon: rounded domes of varied width and height, two staggered rows of them overlapping, like
// the canopy of a wood seen from afar. around: 0 to 1 once round the horizon; count: how many crowns fit round it.
// Returns 0 to 1 (1 the tallest crown's top).
float canopy(float around01, float count, float seed)
{
    float top = 0.0;
    for (int k = 0; k < 2; k++)
    {
        float x = around01 * count + float(k) * 0.5;
        float cell = floor(x);
        float f = fract(x);
        for (int j = -1; j <= 1; j++)
        {
            float id = mod(cell + float(j), count);    // wraps, so the crowns join up all the way round
            vec2 h = vec2(hash(vec2(id, seed + float(k))), hash(vec2(id + 0.37, seed - float(k))));
            float center = float(j) + 0.5 + (h.x - 0.5) * 0.5;
            float radius = 0.5 + 0.4 * h.y;
            float u = (f - center) / radius;
            if (abs(u) < 1.0) top = max(top, (0.4 + 0.6 * h.y * h.y) * sqrt(1.0 - u * u));    // mostly low, a few tall
        }
    }
    return top;
}

// How high a row of hills and trees stands at this compass direction (radians above the horizon).
// base: where its lowest land sits; hills: the slow rise and fall of the land; crowns: how many tree tops fit around
// the horizon (more makes them smaller); height: how tall the trees on top are.
float ridge(vec2 compass, float around01, float seed, float base, float hills, float crowns, float height)
{
    float land = (around(compass, 2.0, seed) * 0.65 + around(compass, 5.0, seed + 3.1) * 0.35) * hills;
    float clearing = smoothstep(0.3, 0.5, around(compass, 3.0, seed + 11.0));   // gaps where the trees thin out
    float leaves = around(compass, crowns * 3.0, seed + 5.0) * 0.07;    // a little raggedness on each crown's edge
    return base + land + (canopy(around01, crowns, seed) + leaves) * height * mix(0.25, 1.0, clearing);
}

// Lays one row over the color: solid below its ridge, its foot melting into the mist between 'foot' and 'clear'
// (both heights above the horizon, the same all the way round, so the mist lies level).
vec3 row(vec3 color, float el, float top, float foot, float clear, vec3 rowColor, float aa)
{
    float mist = 1.0 - smoothstep(foot, clear, el);
    vec3 here = mix(rowColor, skyHorizon, mist);
    return mix(color, here, 1.0 - smoothstep(top - aa, top + aa, el));
}

void main()
{
    // The direction this pixel looks in, in scene space, then turned back into box space
    vec2 uv = gl_FragCoord.xy / resolution * 2.0 - 1.0;
    float aspect = resolution.x / resolution.y;
    vec3 ray = normalize(camForward + camRight * uv.x * tanHalfFov * aspect + camUp * uv.y * tanHalfFov);
    float c = cos(boxYaw);
    float s = sin(boxYaw);
    vec3 d = vec3(c * ray.x - s * ray.z, ray.y, s * ray.x + c * ray.z);

    float el = asin(clamp(d.y, -1.0, 1.0));
    vec2 compass = length(d.xz) > 0.0001 ? normalize(d.xz) : vec2(1.0, 0.0);    // which way along the horizon

    // The sky: the horizon color low down, the zenith color overhead
    float up = smoothstep(0.0, 0.9, max(el, 0.0));
    vec3 color = mix(skyHorizon, skyZenith, pow(up, 0.6));

    // The warm glow: a wide band along the horizon on the sun's side, and a softer halo around the sun itself
    vec2 sunCompass = length(sunDir.xz) > 0.0001 ? normalize(sunDir.xz) : vec2(1.0, 0.0);
    float facingSun = dot(compass, sunCompass);
    float sunSide = max(facingSun, 0.0);
    float band = exp(-pow(max(el, 0.0) / 0.18, 2.0)) * pow(sunSide, 3.0);
    float halo = pow(max(dot(d, sunDir), 0.0), 24.0);
    float highBand = exp(-pow((max(el, 0.0) - 0.22) / 0.2, 2.0)) * (0.35 + 0.65 * sunSide);
    color += sunGlow * (band * 0.7 + halo * 0.5) + highGlow * highBand;

    // The far side at dawn and dusk: a rosy band, over the ground's own shadow standing on the horizon as a cool dark one
    float away = smoothstep(0.0, 0.8, -facingSun);
    float beltShows = clamp(belt.r * 5.0, 0.0, 1.0) * away;
    color *= mix(vec3(1.0), vec3(0.74, 0.82, 0.98), beltShows * (1.0 - smoothstep(shadowTop - 0.04, shadowTop + 0.04, el)));
    color += belt * away * exp(-pow((el - shadowTop - 0.08) / 0.08, 2.0));

    // Stars: one in a few cells, each its own brightness, twinkling gently; thinning out toward the horizon
    if (stars > 0.0 && el > 0.0)
    {
        vec3 cellPos = d * StarCells;
        vec3 cell = floor(cellPos);
        float h = hash3(cell);
        if (h < StarShare)
        {
            vec3 spot = vec3(hash3(cell + 3.1), hash3(cell + 5.7), hash3(cell + 9.2)) * 0.6 + 0.2;
            float r = length(fract(cellPos) - spot);
            float twinkle = 0.75 + 0.25 * sin(time * (1.0 + hash3(cell + 2.2) * 2.0) + h * 600.0);
            float bright = (0.35 + 0.65 * hash3(cell + 7.7)) * twinkle;
            float star = (1.0 - smoothstep(0.06, 0.2, r)) * bright;
            color += vec3(0.85, 0.9, 1.0) * star * 1.3 * stars * smoothstep(0.02, 0.25, el);
        }
    }

    // The moon: a pale disc lit on the side facing the sun (so its phase shows), the dark side faintly there at night,
    // and a faint halo that grows with the lit share
    float toMoon = acos(clamp(dot(d, moonDir), -1.0, 1.0));
    float moon = 1.0 - smoothstep(MoonSize * 0.85, MoonSize, toMoon);
    float litSide = 0.0;
    if (moon > 0.0)
    {
        // This spot on the disc as a point on a ball facing us, then whether the sun reaches it
        vec3 across = (d - moonDir * dot(d, moonDir)) / sin(MoonSize);
        float r2 = min(dot(across, across), 1.0);
        vec3 surface = across - moonDir * sqrt(1.0 - r2);
        litSide = smoothstep(-0.06, 0.06, dot(surface, sunDir));
    }
    float moonGlow = dot(-moonDir, sunDir) * 0.5 + 0.5;    // how full it is, from where it stands against the sun
    color += vec3(0.08, 0.1, 0.16) * exp(-toMoon * 14.0) * moonShows * stars * moonGlow;
    color = mix(color, vec3(0.78, 0.82, 0.9), moon * moonShows * (litSide + Earthshine * stars * (1.0 - litSide)));

    // The sun: a soft bright disc
    float toSun = acos(clamp(dot(d, sunDir), -1.0, 1.0));
    float sun = 1.0 - smoothstep(sunSize * 0.85, sunSize, toSun);
    vec3 disc = mix(sunColor, vec3(1.0, 0.98, 0.88), 0.9 * (1.0 - smoothstep(0.0, sunSize, toSun)));    // brightest in its middle
    color = mix(color, disc, sun * sunShows);

    // The high, wispy clouds, in front of the sun and behind the low clouds: brightest and most colorful toward the sun.
    // The far ones are drawn closer than they are, so they don't shrink to nothing at the horizon.
    if (wisps > 0.001 && el > 0.0)
    {
        float wisp = wispField(viewCenter + d.xz / (d.y + 0.1) * WispHeight) * wisps * smoothstep(0.02, 0.12, el);
        vec3 lit = wispColor + (sunGlow * 0.6 + highGlow) * (0.2 + 0.8 * sunSide * sunSide);
        color = mix(color, lit, wisp * WispOpacity);
    }

    float aa = 1.5 * tanHalfFov * 2.0 / resolution.y;    // about a pixel and a half, as an angle
    float cloudHere = 0.0;    // how much drifting cloud is in front of this pixel (for the rainbow)

    // The drifting clouds: where this pixel's line of sight meets the cloud layer. Far off they shrink too small to
    // draw, so toward the horizon they blend into an even band of their average cover. Each cloud is lit on its sunny
    // side (the moon's at night) and darker where more cloud lies between it and the light; thin edges near the sun glow.
    if (cloudCover > 0.001 && el > 0.0)
    {
        vec2 hit = viewCenter + d.xz / max(d.y, 0.02) * CloudHeight;
        float here = cloudField(hit, cloudCover);
        float average = smoothstep(0.0, 1.0, cloudCover) * 0.85;
        float density = mix(average, here, smoothstep(0.03, 0.3, el)) * smoothstep(0.0, 0.025, el);

        vec3 toLight = sunDir.y > -0.05 ? sunDir : moonDir;
        vec2 lightWay = length(toLight.xz) > 0.0001 ? normalize(toLight.xz) : vec2(1.0, 0.0);
        float between = cloudField(hit + lightWay * 4.0, cloudCover);
        float sunny = (1.0 - 0.75 * between) * (1.0 - 0.3 * here);
        vec3 cloud = mix(cloudShade, cloudLit, sunny);
        cloud += sunGlow * pow(max(dot(d, sunDir), 0.0), 6.0) * (1.0 - here) * 1.5;
        cloud += sunGlow * pow(sunSide, 2.0) * (1.0 - 0.5 * here) * 0.9;    // at dawn and dusk the sun's side of the sky lights them rose and gold
        color = mix(color, cloud, density * CloudOpacity);
        cloudHere = density;
    }

    // The brightest parts ease off instead of only clipping, so a glowing sky keeps more of its color
    float brightest = max(color.r, max(color.g, color.b));
    if (brightest > SoftFrom)
    {
        float eased = SoftFrom + (1.0 - SoftFrom) * (1.0 - exp(-(brightest - SoftFrom) / (1.0 - SoftFrom)));
        color = mix(min(color, vec3(1.0)), color * eased / brightest, SoftShare * (1.0 - sun * sunShows * (1.0 - cloudHere)));    // the sun keeps its full light
    }

    // The rainbow: a band at 42 degrees around the point opposite the sun, red outside, and a fainter second bow at
    // 51 degrees with its colors reversed; brighter inside the bow, a little darker between the two. Only on the side
    // the rain moved off to, fading where it's thin, and partly hidden behind the drifting clouds.
    if (rainbow > 0.0 && el > -0.02)
    {
        float angle = acos(clamp(dot(d, -sunDir), -1.0, 1.0));
        float t1, t2;
        float band1 = bowBand(angle, BowOuter - BowWidth, BowWidth, t1);
        float band2 = bowBand(angle, SecondInner, SecondWidth, t2);
        float inside = (1.0 - smoothstep(BowOuter - BowWidth - 0.12, BowOuter - BowWidth, angle)) * InsideGlow;
        float between = smoothstep(BowOuter, BowOuter + 0.02, angle) * (1.0 - smoothstep(SecondInner - 0.02, SecondInner, angle));
        float where = smoothstep(-0.1, 0.5, dot(compass, rainFront)) * smoothstep(-0.02, 0.03, el) * (1.0 - 0.6 * cloudHere);
        vec3 bow = spectrum(t1) * band1 * BowBright + spectrum(1.0 - t2) * band2 * SecondBright + vec3(inside);
        color = color * (1.0 - DarkBand * between * rainbow * where) + bow * rainbow * where;
    }

    // A far strike's bolt: a thin jagged line from the cloud base down to the treeline, with a soft halo, its top
    // fading into the cloud. Drawn before the trees, so they stand in front of it.
    if (bolt > 0.0 && el > -0.03)
    {
        float across = atan(compass.x * flashDir.y - compass.y * flashDir.x, dot(compass, flashDir));    // radians from its line
        float top = BoltTop + 0.05 * hash(vec2(boltSeed, 1.3));
        if (el < top && abs(across) < BoltReach * 2.0)
        {
            float wander = (noise(vec2(el * 70.0, boltSeed)) - 0.5) * 0.022 + (noise(vec2(el * 16.0, boltSeed + 3.1)) - 0.5) * 0.05;
            float off = across - wander * smoothstep(top, top - 0.06, el);    // straight where it leaves the cloud, wandering lower
            float core = exp(-(off / aa) * (off / aa));
            float glowAround = exp(-(off / 0.01) * (off / 0.01)) * 0.3;
            float ends = smoothstep(top, top - 0.03, el);
            color += FlashColor * (core + glowAround) * bolt * ends;
        }
    }

    // The lightning's glow: inside the clouds and the mist, all over for a close strike, on its own side for a far one,
    // strongest low down where the storm is
    if (flash > 0.0)
    {
        float side = pow(max(dot(compass, flashDir) * 0.5 + 0.5, 0.0), FarSide);
        float spread = mix(1.0, side, flashFar);
        float low = mix(1.0, exp(-pow(max(el, 0.0) / 0.35, 2.0)), flashFar);
        color += FlashColor * FlashSky * flash * spread * low * (0.4 + 0.6 * cloudHere);
    }

    // Three rows on the horizon, farthest first: low hills, then woods, then the nearest trees just past the fog.
    // Each rises out of the mist: its foot fades into the horizon color, so the garden's fog runs straight into it.
    // The nearest row reaches down below the horizon, filling the gap down to where the garden fades out.
    float around01 = atan(compass.y, compass.x) / 6.2831853 + 0.5;
    float far = ridge(compass, around01, 0.0, 0.002, 0.07, 380.0, 0.008);
    float mid = ridge(compass, around01, 21.0, -0.008, 0.05, 200.0, 0.026);
    float near = ridge(compass, around01, 47.0, -0.024, 0.05, 110.0, 0.05);
    color = row(color, el, far, -0.03, 0.02, treeFar, aa);
    color = row(color, el, mid, -0.08, 0.0, mix(treeFar, treeNear, 0.5), aa);
    color = row(color, el, near, -0.16, -0.01, treeNear, aa);
    color += holoColor * RidgeGlow * exp(-pow((el - near) / (aa * 1.5), 2.0));

    // A grain too fine to see, so the wide soft gradients don't show steps
    color += (hash(gl_FragCoord.xy) - 0.5) / 255.0;

    finalColor = vec4(color, alpha);    // normal alpha blending over the fading room
}
