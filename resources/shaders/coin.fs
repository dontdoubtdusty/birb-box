#version 330

// The loading screen (CoinPicture.cs), whole: the background, a spinning coin of dark purple enamel with a raised brass
// crest and rim, and the game's name under it. The coin is traced per pixel: where the line of sight meets a short
// cylinder, which way that spot faces (the crest's soft copy bends it), and what of an imagined studio it mirrors.

uniform sampler2D crestSharp;    // the crest in the alpha: where there is brass
uniform sampler2D crestSoft;     // the same, blurred: how high it stands
uniform sampler2D nameText;      // the game's name in the alpha
uniform vec2 screen;             // the window, in pixels
uniform vec2 nameSize;           // the name on screen, in pixels
uniform vec3 back;
uniform vec3 textColor;
uniform float angle;             // the coin's turn, in radians
uniform float cover;             // how solid the whole screen is, 1 until it fades

out vec4 finalColor;

// LOOK
const float CoinShare = 0.245;       // the coin's radius, as a share of the window's shorter side
const float CoinUp = 0.05;           // how far it sits above the middle, same measure
const float NameDown = 0.30;         // and the name below it
const float HalfThick = 0.085;       // all from here on in coin radiuses
const float CrestWide = 1.42;        // the crest picture's width
const float Tilt = 0.16;             // leaning toward the viewer, in radians
const float Beads = 72.0;
const float Ridges = 110.0;
const int Samples = 3;               // along each side of a pixel, for soft edges

const float Tau = 6.2831853;

float crest(sampler2D picture, vec2 p)
{
    vec2 at = p / CrestWide + 0.5;
    if (at.x < 0.0 || at.x > 1.0 || at.y < 0.0 || at.y > 1.0) return 0.0;
    return textureLod(picture, at, 0.0).a;
}

// How high the coin's face stands at a spot: the crest, the ring of beads and the rim.
float relief(vec2 p)
{
    float r = length(p);
    float rim = smoothstep(0.80, 0.85, r) * (1.0 - smoothstep(0.95, 1.0, r));
    float a = (floor(atan(p.y, p.x) / Tau * Beads) + 0.5) * Tau / Beads;
    float bead = 0.5 * (1.0 - smoothstep(0.010, 0.024, length(p - 0.775 * vec2(cos(a), sin(a)))));
    return crest(crestSoft, p) * 0.8 + rim + bead;
}

// The studio around the coin that the metal mirrors: a dim room, one big soft lamp and a few strips.
vec3 studio(vec3 d)
{
    vec3 c = mix(vec3(0.10, 0.07, 0.09), vec3(0.42, 0.34, 0.36), smoothstep(-0.9, 0.8, d.y));
    c += vec3(1.5, 1.42, 1.3) * smoothstep(0.25, 0.5, d.y) * (1.0 - smoothstep(0.7, 0.95, d.y)) * smoothstep(-0.75, -0.25, d.x) * (1.0 - smoothstep(0.2, 0.6, d.x));
    c += vec3(0.9, 0.95, 1.05) * (1.0 - smoothstep(0.0, 0.12, abs(d.x - 0.62))) * smoothstep(-0.6, 0.1, d.y);
    c += vec3(0.75, 0.5, 0.35) * (1.0 - smoothstep(0.0, 0.16, abs(d.x + 0.8)));
    c += vec3(0.5) * (1.0 - smoothstep(0.0, 0.1, abs(d.y + 0.32)));
    return c;
}

// The coin at a spot on the screen, in coin radiuses from its middle. Clear beside it.
vec4 coin(vec2 q)
{
    float ca = cos(angle), sa = sin(angle), ct = cos(Tilt), st = sin(Tilt);
    mat3 turn = mat3(1.0, 0.0, 0.0, 0.0, ct, st, 0.0, -st, ct) * mat3(ca, 0.0, -sa, 0.0, 1.0, 0.0, sa, 0.0, ca);
    vec3 ray = normalize(vec3(q, -5.2));
    vec3 o = transpose(turn) * vec3(0.0, 0.0, 6.0), d = transpose(turn) * ray;    // the eye and the ray as the coin sees them

    float z1 = (-HalfThick - o.z) / d.z, z2 = (HalfThick - o.z) / d.z;
    float a = dot(d.xy, d.xy), b = dot(o.xy, d.xy), inside = b * b - a * (dot(o.xy, o.xy) - 1.0);
    if (inside < 0.0) return vec4(0.0);
    float enterFace = min(z1, z2), enterEdge = (-b - sqrt(inside)) / a, enter = max(enterFace, enterEdge);
    if (enter > min(max(z1, z2), (-b + sqrt(inside)) / a)) return vec4(0.0);

    vec3 p = o + d * enter, normal;
    float side = sign(p.z), metal = 1.0;
    vec2 face = vec2(p.x * side, p.y);    // the crest reads the right way round on both faces
    if (enterFace > enterEdge)
    {
        const vec2 e = vec2(0.006, 0.0);
        vec2 slope = vec2(relief(face + e.xy) - relief(face - e.xy), relief(face + e.yx) - relief(face - e.yx)) / 0.012;
        slope.x *= side;
        normal = normalize(vec3(p.xy * 0.16 - slope * 0.042, side));
        metal = max(smoothstep(0.25, 0.6, crest(crestSharp, face)), smoothstep(0.74, 0.76, length(face)));
    }
    else
    {
        float ridge = 0.55 * sin(atan(p.y, p.x) * Ridges);
        normal = normalize(vec3(p.xy + vec2(-p.y, p.x) * ridge, 0.8 * side * smoothstep(0.6, 1.0, abs(p.z) / HalfThick)));
    }

    const vec3 Lamp = vec3(-0.3817, 0.7156, 0.5725);
    vec3 world = turn * normal, mirrored = reflect(ray, world);
    float lit = max(0.0, dot(world, Lamp)), shine = pow(max(0.0, dot(mirrored, Lamp)), 60.0);
    vec3 brass = vec3(1.0, 0.72, 0.36) * (studio(mirrored) * 0.85 + 0.14 + 0.3 * lit) + shine * vec3(1.5, 1.3, 0.9);
    float sunray = (0.5 + 0.5 * sin(atan(face.y, face.x) * 48.0)) * smoothstep(0.1, 0.8, length(face));
    vec3 glaze = studio(reflect(ray, turn * vec3(p.xy * 0.10, side)));
    vec3 enamel = mix(vec3(0.16, 0.07, 0.25), vec3(0.27, 0.12, 0.38), sunray) * (0.65 + 0.6 * lit) + glaze * 0.20;
    return vec4(min(mix(enamel, brass, metal), 1.0), 1.0);
}

// A four-pointed glint at the upper left, for a moment each time a face comes round.
float glint(vec2 q)
{
    float now = pow(max(0.0, cos(angle * 2.0 - 0.5)), 40.0);
    vec2 g = abs(q - vec2(-0.52, 0.67));
    float across = max(0.0, 1.0 - g.x * 3.0) * (1.0 - smoothstep(0.0, 0.025, g.y * (1.0 + g.x * 9.0)));
    float up = max(0.0, 1.0 - g.y * 3.0) * (1.0 - smoothstep(0.0, 0.025, g.x * (1.0 + g.y * 9.0)));
    return clamp(now * (across + up + 0.55 * (1.0 - smoothstep(0.0, 0.14, length(g)))), 0.0, 1.0);
}

void main()
{
    float shorter = min(screen.x, screen.y), radius = shorter * CoinShare;
    vec2 at = gl_FragCoord.xy - screen * 0.5;    // from the middle, y up
    vec3 color = back;

    vec2 q = (at - vec2(0.0, shorter * CoinUp)) / radius;
    if (dot(q, q) < 1.7)
    {
        vec4 sum = vec4(0.0);
        for (int x = 0; x < Samples; x++)
            for (int y = 0; y < Samples; y++)
            {
                vec4 one = coin(q + ((vec2(x, y) + 0.5) / float(Samples) - 0.5) / radius);
                sum += vec4(one.rgb * one.a, one.a);
            }
        sum /= float(Samples * Samples);
        color = mix(color * (1.0 - sum.a) + sum.rgb, vec3(1.0, 0.98, 0.92), glint(q));
    }

    vec2 name = (at + vec2(0.0, shorter * NameDown)) / nameSize + 0.5;
    if (name.x > 0.0 && name.x < 1.0 && name.y > 0.0 && name.y < 1.0) color = mix(color, textColor, texture(nameText, name).a);
    finalColor = vec4(color, cover);
}
