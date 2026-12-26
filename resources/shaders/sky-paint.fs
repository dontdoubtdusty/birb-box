#version 330

// Paints the far sky once: deep night blue with one soft band of distant stars, laid on in a few washes like watercolor.
// It joins up with itself left to right, so it can slide by forever. Covers SkyPeriod x SkyTall room units.

uniform vec2 size;
out vec4 finalColor;

const float SkyPeriod = 76.8;    // SpaceView.SkyPeriod
const float SkyLow = -14.0, SkyTall = 36.0;    // the same as in sky.fs

float hash(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float noise(vec3 x)
{
    vec3 i = floor(x), f = fract(x);
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return mix(mix(mix(hash(i), hash(i + vec3(1,0,0)), f.x), mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x), mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y), f.z);
}
float cloud(vec3 p) { return noise(p) * 0.55 + noise(p * 2.1 + 5.0) * 0.28 + noise(p * 4.3 + 9.0) * 0.17; }

void main()
{
    vec2 at = gl_FragCoord.xy / size;
    float round_ = at.x * 6.2831853, wide = SkyPeriod / 6.2831853;
    float y = SkyLow + at.y * SkyTall;
    vec3 p = vec3(cos(round_) * wide, sin(round_) * wide, y);    // walking round a circle joins the ends

    float middle = 5.5 + 3.5 * sin(round_ + 0.4), away = y - middle + (cloud(p * 0.16) - 0.5) * 6.0;
    float band = exp(-away * away / 16.0), n = cloud(p * 0.30 + 20.0);
    vec3 c = vec3(0.020, 0.022, 0.052);
    c = mix(c, vec3(0.055, 0.046, 0.110), smoothstep(0.10, 0.45, band * (0.5 + n)));      // three washes, each smaller and lighter
    c = mix(c, vec3(0.120, 0.084, 0.165), smoothstep(0.30, 0.85, band * (0.45 + n)) * 0.85);
    c = mix(c, vec3(0.185, 0.130, 0.215), smoothstep(0.60, 1.05, band * (0.45 + n)) * 0.75);
    float lane = exp(-(away + 0.7) * (away + 0.7) / 2.0) * smoothstep(0.40, 0.68, cloud(p * 0.34 + 50.0));
    c = mix(c, vec3(0.030, 0.028, 0.066), lane * 0.75);                                    // a dark lane down the middle
    finalColor = vec4(c, band * (0.5 + n));    // how thick the far stars are here, for sky.fs
}
