#version 330

// Paints a planet's whole surface once, as a flat map (all the way round across, pole to pole up): color, with the
// height of the ground in the alpha for planet.fs to light. Storybook look: a few big soft shapes, no fine grain.

uniform vec2 size;
uniform int kind;        // PlanetKind: 0 gas, 1 rock, 2 ice, 3 haze
uniform float seed;
uniform vec3 colorA, colorB, colorC, colorD;    // PlanetColors says what each is for

out vec4 finalColor;

const float Pi = 3.14159265;

float hash(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float pick(float n) { return fract(sin(n * 12.9898 + seed * 7.233) * 43758.5453); }

float noise(vec3 x)
{
    vec3 i = floor(x), f = fract(x);
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return mix(mix(mix(hash(i), hash(i + vec3(1,0,0)), f.x), mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x), mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y), f.z);
}
float soft(vec3 p) { return noise(p) * 0.65 + noise(p * 2.1 + 9.0) * 0.35; }

// A steady random direction, spread evenly over the ball
vec3 direction(float n)
{
    float up = pick(n) * 1.7 - 0.85, around = pick(n + 0.37) * 2.0 * Pi, out_ = sqrt(1.0 - up * up);
    return vec3(sin(around) * out_, up, cos(around) * out_);
}

// Gas (Jupiter, Saturn): bands of uneven width, straight on the whole, rippled where two winds meet, and gray poles.
// One big storm on some. A ringed planet is painted softer, the way Saturn is.
uniform float softer;
vec3 bandColor(float n) { float r = pick(n + 3.0); return mod(n, 2.0) < 0.5 ? mix(colorA, colorB, r * 0.6) : mix(colorB, colorC, 0.2 + 0.8 * r); }
vec4 gas(vec3 m)
{
    vec3 q = m + seed;
    float lat = m.y + 0.05 * sin(m.y * 7.0 + seed);
    float ripple = (noise(vec3(q.xz * 2.4, m.y * 4.0 + seed)) - 0.5) * 0.075 + (noise(vec3(q.xz * 7.0, m.y * 9.0 + seed)) - 0.5) * 0.030;
    vec3 eye = direction(5.0); eye.y = -0.30 + 0.12 * pick(6.0); eye = normalize(eye);
    vec3 side = normalize(cross(vec3(0,1,0), eye));
    vec2 at = vec2(dot(m, side), dot(m, cross(eye, side))) / vec2(0.27, 0.13);
    float r = dot(m, eye) > 0.0 && pick(8.0) > 0.3 && softer < 0.5 ? length(at) : 9.0;
    float bend = 0.045 * exp(-r * r * 0.5) * sign(at.y);                                  // the bands part around the storm
    float across = (lat + ripple * (1.0 + 1.2 * exp(-r * 0.6)) - bend) * 4.3 + 20.0 + pick(1.0);
    float n = floor(across), f = across - n;
    vec3 c = mix(bandColor(n), bandColor(n + 1.0), smoothstep(0.76, 1.0, f));
    float stroke = smoothstep(0.50, 0.78, noise(vec3(q.xz * 1.8, across * 3.4)));        // a lighter brush stroke along each band
    c = mix(c, colorC, stroke * 0.25);
    vec3 pole = mix(vec3(dot(colorA, vec3(0.33))), colorA, 0.55);
    c = mix(c, pole, smoothstep(0.62, 0.98, abs(m.y)) * 0.65);
    c = mix(c, mix(colorB, colorC, 0.35), softer * 0.45);
    c = mix(c, colorC, smoothstep(1.30, 1.0, r) * 0.9);
    c = mix(c, colorD, smoothstep(0.98, 0.70, r) * 0.8);
    c = mix(c, colorB, smoothstep(0.50, 0.20, r) * 0.6);
    return vec4(c, 0.5);
}

// Crater number i: where it is and how wide. The first few are big.
const int Craters = 18;
vec4 crater(int i)
{
    float n = float(i) * 1.7 + 11.0;
    return vec4(direction(n), i < 7 ? mix(0.17, 0.33, pick(n + 5.0)) : mix(0.05, 0.10, pick(n + 5.0)));
}

// Rock (the Moon, Mercury, Mars): two or three large patches of a second color, a few big shallow craters that never cut
// into each other, some small ones, and two bright young ones with splashes
vec4 rock(vec3 m)
{
    vec3 q = m * 1.05 + seed;
    float plain = soft(q) + (noise(m * 4.0 + seed) - 0.5) * 0.12;
    vec3 c = mix(colorA, colorC, smoothstep(0.35, 0.65, noise(m * 2.2 + seed + 40.0)));
    c = mix(c, colorB * vec3(0.84, 0.82, 0.88), smoothstep(0.51, 0.58, plain) * 0.95);
    float high = 0.6 - 0.04 * smoothstep(0.51, 0.58, plain);
    for (int i = 0; i < Craters; i++)
    {
        vec4 it = crater(i);
        float r = distance(m, it.xyz) / it.w * (1.0 + 0.16 * (noise(m * 4.0 + float(i) * 3.0) - 0.5));
        if (r > 1.5) continue;
        bool crowded = false;
        for (int j = 0; j < i; j++) { vec4 other = crater(j); if (distance(it.xyz, other.xyz) < (it.w + other.w) * 1.15) crowded = true; }
        if (crowded) continue;
        float bowl = smoothstep(1.0, 0.30, r), rim = smoothstep(0.62, 0.98, r) * smoothstep(1.5, 1.0, r);
        c = mix(c, colorB * 0.92, bowl * 0.50);
        c = mix(c, colorD, rim * 0.28);
        high += (rim * 0.20 - bowl * 0.42) * it.w;
    }
    for (int i = 0; i < 2; i++)
    {
        float n = float(i) * 3.1 + 71.0, wide = mix(0.050, 0.080, pick(n + 5.0));
        vec3 spot = direction(n), side = normalize(cross(vec3(0.3, 1.0, 0.1), spot)), over = cross(spot, side);
        float r = distance(m, spot) / wide, around = atan(dot(m, over), dot(m, side));
        float ray = smoothstep(0.42, 0.85, noise(vec3(cos(around) * 2.6, sin(around) * 2.6, n)));
        c = mix(c, colorD, (smoothstep(1.6, 0.5, r) + ray * smoothstep(7.5, 1.0, r) * 0.50) * 0.75);
    }
    return vec4(c, clamp(high, 0.0, 1.0));
}

// Ice (Europa, Enceladus): a pale ball with large stained patches, crossed by a few long broad cracks with a pale middle
// (Europa's double ridges) and some fine ones beside them. Painted flat: with relief it looked like wet marble.
vec4 ice(vec3 m)
{
    vec3 q = m * 1.0 + seed;
    vec3 c = mix(colorA, colorB, smoothstep(0.36, 0.60, soft(q)));
    float stain = smoothstep(0.48, 0.60, soft(m * 1.25 + seed + 30.0) + (noise(m * 6.0 + seed) - 0.5) * 0.07);
    c = mix(c, colorC, stain * 0.85);
    for (int i = 0; i < 18; i++)
    {
        bool broad = i < 6;
        float family = mod(float(i), 3.0), n = float(i) * 2.3 + 31.0;
        vec3 across = normalize(direction(family * 5.0 + 90.0) + (broad ? 0.9 : 0.35) * (vec3(pick(n), pick(n + 1.0), pick(n + 2.0)) - 0.5));
        float off = abs(dot(m, across) - (pick(n + 7.0) - 0.5) * 1.2 + (noise(m * 1.7 + family * 7.0) - 0.5) * 0.26 + (noise(m * 5.0 + n) - 0.5) * 0.020);
        float long_ = smoothstep(broad ? 0.24 : 0.38, broad ? 0.44 : 0.54, noise(m * 1.4 + n * 3.0));
        float wide = (broad ? mix(0.015, 0.027, pick(n + 9.0)) : mix(0.004, 0.008, pick(n + 9.0))) * (0.55 + 0.45 * long_);
        c = mix(c, colorC, smoothstep(wide * 2.6, wide, off) * long_ * 0.45);
        c = mix(c, colorD, smoothstep(wide * 1.15, wide * 0.65, off) * long_ * (broad ? 0.80 : 0.60));
        if (broad) c = mix(c, colorB, smoothstep(wide * 0.42, wide * 0.12, off) * long_ * 0.65);
    }
    return vec4(c * 0.95, 0.5);
}

// Haze (Titan, the cloud tops of Venus): one smooth ball of mist, a little deeper low down, with wide faint streaks swept back from the middle
vec4 haze(vec3 m)
{
    float back = 1.5 * abs(m.y) + seed;
    vec3 swept = vec3(m.x * cos(back) - m.z * sin(back), m.y, m.x * sin(back) + m.z * cos(back));
    vec3 q = swept * vec3(1.3, 5.0, 1.3) + seed;
    q += 0.5 * vec3(noise(swept * 2.0 + 4.0), noise(swept * 2.0 + 8.0), noise(swept * 2.0 + 12.0));
    float n = soft(q), up = m.y * 0.5 + 0.5;
    vec3 c = mix(colorA, colorB, smoothstep(0.0, 0.65, up));
    c = mix(c, colorC, smoothstep(0.42, 0.72, n) * 0.55);
    c = mix(c, colorA, smoothstep(0.44, 0.26, n) * 0.35);
    c = mix(c, colorD, smoothstep(0.64, 0.80, n) * 0.35);
    return vec4(c, 0.5);
}

void main()
{
    vec2 at = gl_FragCoord.xy / size;
    float around = (at.x - 0.5) * 2.0 * Pi, up = (at.y - 0.5) * Pi;
    vec3 m = vec3(sin(around) * cos(up), sin(up), cos(around) * cos(up));
    finalColor = kind == 0 ? gas(m) : kind == 1 ? rock(m) : kind == 2 ? ice(m) : haze(m);
}
