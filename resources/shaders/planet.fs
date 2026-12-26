#version 330

// A planet or moon in the cabin window: wraps its painted map (planet-paint.fs) round a ball that turns, lights it
// softly, and adds the ring and a glow of thin air. The night side is deep plum, never black, so it reads as a whole ball.
// Colors come out already multiplied by their alpha, so the glow can add light without covering the stars.

in vec2 fragTexCoord;    // the spot on the window, in room units
in vec4 fragColor;

uniform sampler2D texture0;
uniform vec2 center;
uniform float radius, tilt, turn, ring, glow;
uniform vec3 light;      // toward the sun: right, up, toward us
uniform vec3 colorA, colorB, colorC, colorD;

out vec4 finalColor;

const float Pi = 3.14159265;
const float Flat = 0.26, Tip = 0.2630;           // PlanetLook.RingFlat, and the pole's tip toward us that goes with it
const vec3 Night = vec3(0.115, 0.090, 0.190);
const float NightTint = 0.13;                    // how much of its own color the night side keeps
const float RingShade = 0.34;                    // the ring's brightness inside the planet's shadow
const float RingBright = 0.62;                   // dimmer than the birds
const float Relief = 0.55;
const float Bright = 0.74;                       // all of it a little down, to stay behind the birds

mat2 turned(float a) { float c = cos(a), s = sin(a); return mat2(c, -s, s, c); }

uniform float slide;       // how far winds carry the bands past each other, in turns; 0 for solid ground
uniform float slideTime;   // where in the cycle they are, 0 to 1

// The map, with its bands sliding: two copies half a cycle apart, each faded out while it jumps back to its start
vec4 map(vec2 at, float lod)
{
    if (slide == 0.0) return textureLod(texture0, at, lod);
    float wind = sin(at.y * 31.0) * slide, one = fract(slideTime), two = fract(slideTime + 0.5);
    return mix(textureLod(texture0, at + vec2(wind * (one - 0.5), 0.0), lod), textureLod(texture0, at + vec2(wind * (two - 0.5), 0.0), lod), abs(one * 2.0 - 1.0));
}

// The ring's color and cover at this many radii out: three clean bands with gaps
vec4 ringAt(float r, float px)
{
    float e = max(px * 2.0, 0.015);
    float inner = smoothstep(1.28, 1.40, r) * smoothstep(1.50 + e, 1.50, r);
    float mid   = smoothstep(1.50, 1.50 + e, r) * smoothstep(1.95 + e, 1.95, r);
    float outer = smoothstep(2.03, 2.03 + e, r) * smoothstep(2.27, 2.27 - e, r);
    vec3 c = colorA * inner + mix(colorB, colorC, 0.5) * mid + colorB * outer;
    float a = inner * 0.35 + mid * 0.85 + outer * 0.55;
    return vec4(c / max(inner + mid + outer, 0.001) * RingBright, a * ring);
}

void main()
{
    vec2 d = turned(tilt) * ((fragTexCoord - center) / radius);
    vec3 sun = vec3(turned(tilt) * light.xy, light.z);
    float r = length(d), px = length(fwidth(fragTexCoord)) / radius;
    float edge = glow > 0.5 ? 0.02 : 0.0;    // mist has no hard edge
    float inside = smoothstep(1.0 + px * 0.5 + edge, 1.0 - px * 0.5 - edge, r);
    vec4 col = vec4(0.0);

    // Thin air: a soft light just outside the lit side
    float lee = smoothstep(-0.5, 0.8, dot(normalize(vec3(d, 0.001)), sun));
    col.rgb += mix(colorB, colorC, 0.5) * glow * lee * pow(max(0.0, 1.0 - (r - 1.0) / 0.25), 3.0) * step(1.0 - px, r);

    // A misty world's thin upper layer, floating just clear of it (Titan)
    if (glow > 0.5) col.rgb += mix(Night * 3.0, vec3(0.62, 0.50, 0.86), 0.6) * 0.55 * exp(-pow((r - 1.065) / max(0.016, px), 2.0)) * (0.25 + 0.75 * lee);

    vec4 band = ringAt(length(vec2(d.x, d.y / Flat)), px / Flat * 0.5);
    vec3 there = vec3(d, -d.y / Flat * sqrt(1.0 - Flat * Flat));
    float along = dot(there, sun);
    float shaded = along < 0.0 ? smoothstep(1.10, 0.90, length(there - sun * along)) : 0.0;
    vec4 ringColor = vec4(mix(band.rgb, mix(Night * 1.6, band.rgb, 0.35) * RingShade * 2.0, shaded), 1.0);
    if (d.y > 0.0) col = mix(col, ringColor, band.a);

    if (inside > 0.0)
    {
        vec3 n = vec3(d, sqrt(max(0.0, 1.0 - r * r)));
        vec3 m = n, s = sun;
        m.yz = turned(-Tip) * m.yz;
        s.yz = turned(-Tip) * s.yz;
        float around = atan(m.x, m.z), up = asin(clamp(m.y, -1.0, 1.0));
        vec2 at = vec2(around / (2.0 * Pi) + 0.5 - turn, up / Pi + 0.5);
        float lod = max(0.0, log2(px * float(textureSize(texture0, 0).y) / Pi / max(n.z, 0.15)));
        vec4 here = map(at, lod);

        // The ground's slope, read from the height beside it, leans the light
        float step_ = 0.008;
        float east = map(at + vec2(step_ * 0.5, 0), lod).a - map(at - vec2(step_ * 0.5, 0), lod).a;
        float north = map(at + vec2(0, step_), lod).a - map(at - vec2(0, step_), lod).a;
        vec3 e = vec3(cos(around), 0.0, -sin(around));
        vec3 leaned = normalize(m - Relief * (e * east / max(cos(up), 0.25) + cross(m, e) * north) / (2.0 * step_ * Pi));

        float lit = mix(dot(m, s), dot(leaned, s), 0.8);
        float day = smoothstep(-0.28, 0.72, lit) * smoothstep(-0.35, 0.10, dot(m, s));

        // The ring's own shadow across the ball
        float t = -m.y / (abs(s.y) < 0.001 ? 0.001 : s.y);
        if (ring > 0.0 && t > 0.0) day *= 1.0 - 0.45 * smoothstep(1.34, 1.46, length(m + s * t)) * smoothstep(2.32, 2.20, length(m + s * t));

        vec3 dark = Night + here.rgb * NightTint;
        vec3 dusk = here.rgb * mix(vec3(0.78, 0.55, 0.72), vec3(1.0), smoothstep(0.25, 0.85, day));    // a rosy edge between day and night
        vec3 c = mix(dark, dusk, day);
        float rim = pow(1.0 - n.z, 2.5);
        c += mix(colorB, colorC, 0.5) * rim * (0.10 + glow) * smoothstep(-0.2, 0.6, dot(m, s));
        c += Night * rim * 0.7;                                                                       // keeps the dark edge readable
        col = mix(col, vec4(c, 1.0), inside);
    }
    if (d.y <= 0.0) col = mix(col, ringColor, band.a);
    finalColor = vec4(col.rgb * Bright, col.a);
}
