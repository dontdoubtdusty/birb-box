#version 330

// The sky in the cabin window: the painted band (sky-paint.fs) and, over it, soft stars of three sizes, few of them
// bright, some twinkling very gently. The stars are worked out here, not in a picture, so they glide without shimmering.

in vec2 fragTexCoord;    // the spot on the window, in room units
in vec4 fragColor;

uniform sampler2D texture0;
uniform float time;
uniform vec2 slid;       // how far the sky has slid by, in room units

out vec4 finalColor;

const float SkyPeriod = 76.8;    // SpaceView.SkyPeriod; every cell size below divides it evenly
const float SkyLow = -14.0, SkyTall = 36.0;
const float TwinkleDepth = 0.22;

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }

// At most one star in each cell; most are faint, a few are bright with a soft halo
// The stars gather in the painted band: "few" is the share of cells with a star on empty glass, "many" what the band adds.
vec3 stars(vec2 p, float up, float cell, float few, float many, float wide, float bright, float seed)
{
    p.y += up;
    vec2 id = floor(p / cell), f = fract(p / cell);
    vec2 corner = id;
    id.x = mod(id.x, SkyPeriod / cell);
    vec2 in_ = 0.25 + 0.5 * vec2(hash(id + seed + 7.1), hash(id + seed + 3.7)), spot = (corner + in_) * cell - vec2(0.0, up);
    float far = textureLod(texture0, vec2(spot.x / SkyPeriod, clamp((spot.y - SkyLow) / SkyTall, 0.002, 0.998)), 0.0).a;    // read at the star's middle, so no star is cut in half
    if (hash(id + seed) > few + many * smoothstep(0.15, 0.80, far)) return vec3(0.0);
    float d = length(f - in_) * cell;
    float strong = pow(hash(id + seed + 9.3), 2.5), tone = hash(id + seed + 5.5);
    float px = length(fwidth(fragTexCoord)) * 0.7, size = wide * (0.65 + 0.7 * strong), drawn = max(size, px);
    float body = smoothstep(drawn * 1.6, drawn * 0.2, d) * min(1.0, size * size / (drawn * drawn));
    float halo = strong * 0.22 * exp(-d / (size * 2.6)) * smoothstep(cell * 0.24, 0.0, d);
    vec3 c = mix(vec3(1.0, 0.84, 0.66), vec3(0.80, 0.86, 1.0), smoothstep(0.25, 0.6, tone));
    float wave = 1.0 - TwinkleDepth * strong * (0.5 + 0.5 * sin(time * (0.4 + 0.6 * tone) + tone * 40.0));
    return c * (body + halo) * (0.30 + 0.70 * strong) * bright * wave;
}

void main()
{
    vec2 p = fragTexCoord + slid;
    vec4 far = texture(texture0, vec2(p.x / SkyPeriod, clamp((p.y - SkyLow) / SkyTall, 0.002, 0.998)));
    vec3 c = far.rgb;
    c += stars(p, 0.0, 0.4, 0.02, 0.55, 0.028, 0.80, 1.0);
    c += stars(p, 3.3, 1.2, 0.10, 0.55, 0.050, 0.95, 21.0);
    c += stars(p, 7.7, 3.2, 0.16, 0.45, 0.085, 1.00, 51.0);
    c += (hash(gl_FragCoord.xy) - 0.5) / 255.0;    // hides steps in the dark washes
    finalColor = vec4(c, 1.0);
}
