#version 330

// The room's materials. One lighting model for everything in the cabin and on the table, so walnut, brass,
// cloth, glaze and paint all sit in the same light instead of each looking pasted in.
//  - light: a soft fill (cool from above, a dim warm bounce from below), a dim cool light from above, and the
//    two warm wall lamps fading with distance. Soft materials (skin, wax, cloth) let light wrap past their edge.
//  - every surface mirrors the same made-up room (dark table below, lit ceiling above, a bright band of lamp-lit
//    walls): brass a lot, everything else only at glancing angles. Rougher materials see it blurred and dimmer.
//  - surface detail is made here from each part's own coordinates (wood grain, lathe-turned brass, weave, mottling),
//    so it stays put when a part moves or turns, and fades out before it gets too fine to draw without shimmering
//  - parts standing on the table or the floor get darker where they meet it, so they sit on it
//  - a shared finish: the brightest spots roll off softly (brass never burns to flat yellow), everything shares
//    a touch of the same warm air, and a fine dither hides color banding in the dark
//  - everything gets darker the farther it is from the table, so the room fades into the night
//  - dissolve (above 0) drops a dithered share of the pixels, to fade something out without see-through overlaps
//  - the Birb Cube's own light while it's on: one light just above the cube's floor (lighting the well,
//    the rim and the table nearby) and one at the projector lens, which only reaches inside the well
//  - a TV screen's light when the TV is on the table and on: only in front of the screen

in vec3 fragPosition;
in vec3 fragNormal;
in vec2 skinMask;            // the hands: x how much this is the palm side, y the vitiligo pattern, a patch above 0.5
in vec3 objPosition;          // the spot in the part's own (unturned) space, in room units: where its surface detail is read

uniform vec4 colDiffuse;      // the color passed when drawing
uniform vec3 lampA;
uniform vec3 lampB;
uniform vec3 roomCenter;      // middle of the table
uniform vec3 viewPos;         // camera position, for reflections
uniform int material;         // what the part is made of: the numbers match RoomMaterial in Backdrop.cs
uniform vec3 palmColor;       // the hands: the palm side's color...
uniform float palmShare;      // ...and how far it goes toward it
uniform vec3 patchColor;      // skin without pigment (vitiligo)...
uniform float patchShare;     // ...0 none, 1 shown...
uniform float patchSpread;    // ...and a little more or less of it, so two hands differ
uniform float dissolve;       // 0 = solid; up to 1 = every pixel dropped (the hands fading in and out)
uniform float tableY;         // the tabletop's height, for the contact darkening
uniform float floorY;         // the floor's height, likewise

uniform vec3 holoLight;       // just above the hologram's floor
uniform vec3 holoLightColor;  // the hologram color times how far the cube is up (black when off)
uniform vec3 lensLight;       // the projector lens on the puck
uniform vec3 lensLightColor;  // the hologram color times how lit the lens is
uniform float wellRadius;     // the lens's light stays inside this distance from the puck's middle
uniform vec3 screenLight;     // just in front of the TV's glass
uniform vec3 screenFacing;    // the way the screen faces; nothing behind it is lit
uniform vec3 screenLightColor;    // the picture's light (black when the TV is off or the radio is out)

uniform vec3 lampSpot;        // the rocker: where its lamp sits, in the part's own space
uniform vec3 lampLight;       // and its light (black when off)

out vec4 finalColor;

// MATERIALS (keep in step with RoomMaterial in Backdrop.cs)
const int Paint = 0;
const int Walnut = 1;
const int Brass = 2;
const int Bakelite = 3;
const int Cloth = 4;
const int Glaze = 5;
const int Wax = 6;
const int Skin = 7;
const int Pearl = 8;
const int Nail = 9;
const int Satin = 10;
const int Lamp = 11;
const int Veneer = 12;

// LIGHT
const vec3 SkyFill = vec3(0.38, 0.40, 0.50);         // the fill on faces pointing up: cool night light
const vec3 GroundFill = vec3(0.26, 0.25, 0.27);      // and on faces pointing down: a dim, slightly warm bounce
const vec3 TopLight = vec3(0.45, 0.48, 0.58);
const vec3 TopLightDir = vec3(-0.24, 0.92, 0.32);    // points toward the light: above, a little left and front
const vec3 LampColor = vec3(1.0, 0.72, 0.42);
const float LampReach = 11.0;
const float HoloReach = 11.0;
const float LensReach = 10.0;
const float ScreenReach = 9.0;

// SKIN: plain white light from the viewer's side and above, so the hands keep the color picked for them
const float SkinShade = 0.42;                        // the parts turned away from it
const float SkinLit = 1.04;                          // and the parts facing it (just over 1: the slider's color)
const float NailShine = 0.16;                        // the soft gloss that sets the nails apart
const float SkinBoxGlow = 0.35;                      // how much brighter the Birb Cube's light makes them

// THE ROOM EVERYTHING MIRRORS
const vec3 ReflectBelow = vec3(0.18, 0.17, 0.18);    // facing down: the dark table
const vec3 ReflectAbove = vec3(1.15, 1.09, 0.98);    // facing up: the lit ceiling
const vec3 ReflectBand = vec3(1.8, 1.6, 1.25);       // a bright band just above the horizon: the lamp-lit walls
const float HighlightStrength = 1.4;

// FINISH
const float Knee = 0.78;                             // brightness where the soft roll-off starts
const vec3 AirTint = vec3(1.05, 1.0, 0.92);          // the shared warm air
const float AirShare = 0.07;                         // how much of every color is pulled toward it
const float ContactDark = 0.5;                       // how dark a part gets right where it meets the table or floor
const float ContactReach = 0.35;                     // and how far up that reaches

// One surface's make-up, filled in by the material.
struct Surface
{
    vec3 albedo;      // its own color after surface detail
    float wrap;       // 0 = light stops at the edge; higher lets it wrap round (soft, a bit see-through things)
    float rough;      // 0 = mirror-sharp; 1 = fully blurred reflections and broad, dim highlights
    float metal;      // 0 = colored by its own color, reflects only at glancing angles; 1 = brass: mostly reflection, tinted
    float spec;       // how strong reflections and highlights are, for non-metals
    float sheen;      // a soft glow at grazing angles, like velvet or skin
    float iridescence;// rainbow shimmer that shifts with the viewing angle (mother-of-pearl)
};

// ---------------- NOISE ----------------

// A repeatable random number from 0 to 1 for each whole-number spot in space.
float hash(vec3 p)
{
    p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3));
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

// Smooth random hills from 0 to 1, about one per unit.
float noise(vec3 x)
{
    vec3 i = floor(x);
    vec3 f = fract(x);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash(i + vec3(0, 0, 0)), hash(i + vec3(1, 0, 0)), f.x),
                   mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
               mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x),
                   mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

// Three layers of noise, each finer and fainter: a natural-looking unevenness from 0 to 1.
float layered(vec3 p)
{
    return noise(p) * 0.55 + noise(p * 2.03 + 7.1) * 0.3 + noise(p * 4.07 + 3.7) * 0.15;
}

// How much of a pattern with this many stripes per unit can be shown here: 1 when each stripe covers several
// pixels, falling to 0 as stripes shrink toward a pixel (where they would shimmer).
float detailShown(float stripesPerUnit)
{
    float pixelsPerStripe = 1.0 / max(length(fwidth(objPosition)) * stripesPerUnit, 1e-4);
    return smoothstep(1.5, 4.0, pixelsPerStripe);
}

// ---------------- MATERIALS ----------------

// Fills in the surface for the part's material, with its surface detail.
Surface makeSurface(vec3 base, vec3 p)
{
    Surface s = Surface(base, 0.1, 0.8, 0.0, 0.08, 0.0, 0.0);

    if (material == Walnut)
    {
        // Oiled walnut: grain lines running along X, bent by slow wobbles; darker late-growth bands,
        // fine dark pores along the grain, and a slow color drift from board to board
        const float GrainPerUnit = 5.0;
        float wobble = layered(p * vec3(0.35, 1.6, 1.6)) * 1.8;
        float t = fract(length(p.yz + vec2(3.1, -2.3)) * GrainPerUnit + wobble);
        float late = smoothstep(0.5, 0.9, t) * (1.0 - smoothstep(0.92, 1.0, t));
        float pores = smoothstep(0.62, 0.85, noise(p * vec3(3.0, 60.0, 60.0)));
        float drift = layered(p * vec3(0.4, 1.2, 1.2));
        s.albedo *= 1.0 - 0.26 * late * detailShown(GrainPerUnit * 2.0) - 0.12 * pores * detailShown(60.0);
        s.albedo *= 0.9 + 0.2 * drift;
        s.wrap = 0.15;
        s.rough = 0.5;
        s.spec = 0.35;
    }
    else if (material == Brass)
    {
        // Satin brass: fine rings from being turned on a lathe (round the part's own up axis), with
        // darker, browner tarnish patches where hands and air have aged it
        float turned = noise(vec3(length(p.xz) * 90.0, p.y * 4.0, 0.0));
        float tarnish = smoothstep(0.6, 0.95, layered(p * 5.0));
        s.albedo *= mix(vec3(1.0), vec3(0.93, 0.9, 0.82), tarnish);
        s.albedo *= 1.0 + 0.08 * (turned - 0.5) * detailShown(90.0);
        s.wrap = 0.0;
        s.rough = 0.45 + 0.1 * tarnish;
        s.metal = 1.0;
    }
    else if (material == Bakelite)
    {
        // Phenolic plastic: a deep, glossy finish with faint marbling in its color
        float swirl = layered(p * vec3(7.0, 2.5, 7.0));
        s.albedo *= 0.92 + 0.16 * swirl * detailShown(7.0);
        s.wrap = 0.05;
        s.rough = 0.22;
        s.spec = 0.5;
    }
    else if (material == Cloth)
    {
        // Woven cloth or felt: a fine weave, no shine, and a soft velvet glow at grazing angles
        const float ThreadsPerUnit = 14.0;
        vec3 w = sin(p * 6.2832 * ThreadsPerUnit);
        float weave = (w.x + w.y + w.z) / 3.0;
        s.albedo *= 1.0 + 0.1 * weave * detailShown(ThreadsPerUnit * 2.0);
        s.albedo *= 0.94 + 0.12 * layered(p * 0.8);
        s.wrap = 0.4;
        s.rough = 1.0;
        s.spec = 0.0;
        s.sheen = 0.35;
    }
    else if (material == Glaze)
    {
        // Glazed pottery (and liquids): smooth and glassy, sharp reflections at the edges
        s.wrap = 0.1;
        s.rough = 0.08;
        s.spec = 0.9;
    }
    else if (material == Wax)
    {
        // Candle wax: light soaks in and glows through, soft highlights
        s.wrap = 0.6;
        s.rough = 0.6;
        s.spec = 0.12;
        s.sheen = 0.1;
    }
    else if (material == Skin)
    {
        // Skin: soft light that wraps round the fingers, a faint sheen
        s.wrap = 0.5;
        s.rough = 0.65;
        s.spec = 0.12;
        s.sheen = 0.12;
    }
    else if (material == Pearl)
    {
        // Mother-of-pearl: cloudy layers, a polished face, and rainbow colors that shift as you look across it
        float layers = layered(p * 14.0);
        s.albedo *= 0.88 + 0.18 * layers * detailShown(14.0);
        s.wrap = 0.2;
        s.rough = 0.25;
        s.spec = 0.5;
        s.iridescence = 0.3 * (0.6 + 0.4 * layers);
    }
    else if (material == Satin)
    {
        // Molded plastic: a fine leathery grain and a soft, broad shine
        float grain = noise(p * 120.0);
        s.albedo *= 1.0 + 0.3 * (grain - 0.5) * detailShown(120.0);
        s.wrap = 0.1;
        s.rough = 0.5;
        s.spec = 0.42;
    }
    else if (material == Veneer)
    {
        // Straight-grained veneer: long streaks running along X, light and dark bands of uneven width, fine pores
        float up = p.y - p.z * 0.5 + 0.05 * (layered(vec3(p.x * 0.45, 2.0, 5.0)) - 0.5);
        float bands = layered(vec3(p.x * 0.25, up * 16.0, 1.0));
        float lines = noise(vec3(p.x * 0.5, up * 46.0, 9.0));
        float pores = smoothstep(0.6, 0.85, noise(vec3(p.x * 4.0, up * 130.0, 4.0)));
        s.albedo *= mix(0.62, 1.3, smoothstep(0.28, 0.72, bands));
        s.albedo *= 1.0 - 0.38 * smoothstep(0.62, 0.8, lines) * detailShown(46.0) - 0.15 * pores * detailShown(130.0);
        s.wrap = 0.15;
        s.rough = 0.45;
        s.spec = 0.4;
    }
    else if (material == Lamp)
    {
        s.wrap = 0.5;
        s.rough = 0.1;
        s.spec = 0.8;
    }
    else
    {
        // Paint (walls, frames, table, paper): matte, with a faint mottling so big surfaces aren't dead flat
        s.albedo *= 0.94 + 0.12 * layered(p * 0.5);
    }
    return s;
}

// ---------------- LIGHT ----------------

// How much light from a direction a surface takes: more when it faces it. wrap lets light reach past the edge.
float facing(vec3 normal, vec3 toLight, float wrap)
{
    return clamp((dot(normal, toLight) + wrap) / (1.0 + wrap), 0.0, 1.0);
}

// How much a light at lightPos reaches this spot: more when the surface faces it, less with distance.
float pointLight(vec3 lightPos, vec3 normal, float reach, float wrap)
{
    vec3 toLight = lightPos - fragPosition;
    float distance = length(toLight);
    float falloff = clamp(1.0 - distance / reach, 0.0, 1.0);
    return facing(normal, toLight / distance, wrap) * falloff * falloff;
}

// A highlight from a light, seen in a shiny surface: brightest where the light mirrors straight at the camera.
// Rough surfaces get broad, dim highlights; smooth ones small, bright ones.
float highlight(vec3 toLight, vec3 normal, vec3 toCamera, float rough)
{
    float power = exp2(mix(9.0, 2.5, rough));
    vec3 halfway = normalize(normalize(toLight) + toCamera);
    return pow(max(dot(normal, halfway), 0.0), power) * mix(1.0, 0.25, rough);
}

// What a surface mirrors in a direction: the made-up room. Rough surfaces see it blurred, so the bright
// band of lamp-lit walls gets wider and dimmer.
vec3 roomSeen(vec3 direction, float rough)
{
    float soft = mix(0.05, 0.6, rough);
    vec3 seen = mix(ReflectBelow, ReflectAbove, smoothstep(-0.3 - soft, 0.7 + soft, direction.y));
    float band = (direction.y - 0.18) / mix(0.1, 0.4, rough);
    return mix(seen, ReflectBand, exp(-band * band) * mix(1.0, 0.4, rough));
}

// A 4x4 ordered dither: a different threshold for each pixel in a small repeating tile.
float ditherThreshold()
{
    int x = int(mod(gl_FragCoord.x, 4.0));
    int y = int(mod(gl_FragCoord.y, 4.0));
    int index = x + y * 4;
    int bayer[16] = int[16](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
    return (float(bayer[index]) + 0.5) / 16.0;
}

// Bright colors past the knee are squeezed softly toward 1 instead of being cut off flat.
vec3 softTop(vec3 c)
{
    vec3 over = max(c - Knee, 0.0);
    return min(c, vec3(Knee)) + (1.0 - Knee) * (1.0 - exp(-over / (1.0 - Knee)));
}

void main()
{
    if (dissolve > 0.0 && dissolve >= ditherThreshold()) discard;

    vec3 normal = normalize(fragNormal);
    vec3 toCamera = normalize(viewPos - fragPosition);
    float towardCamera = clamp(dot(normal, toCamera), 0.0, 1.0);
    Surface s = makeSurface(colDiffuse.rgb, objPosition);

    // Light falling on the surface: fill, the light above and the two lamps
    vec3 light = mix(GroundFill, SkyFill, normal.y * 0.5 + 0.5);
    light += TopLight * facing(normal, normalize(TopLightDir), s.wrap);
    light += LampColor * (pointLight(lampA, normal, LampReach, s.wrap) + pointLight(lampB, normal, LampReach, s.wrap)) * 1.3;

    // What it mirrors: metal shows the room tinted by its own color; everything else only at glancing angles
    vec3 seen = roomSeen(reflect(-toCamera, normal), s.rough);
    float glancing = pow(1.0 - towardCamera, 5.0);
    vec3 color;
    if (s.metal > 0.5)
    {
        color = s.albedo * light * 0.25 + s.albedo * seen * 0.75;
    }
    else
    {
        color = s.albedo * light;
        color += seen * (0.04 + 0.96 * glancing) * s.spec * (1.0 - 0.6 * s.rough);
    }

    // Velvet and skin glow faintly at their edges, in their own color
    color += s.albedo * light * s.sheen * pow(1.0 - towardCamera, 3.0);

    // Mother-of-pearl's rainbow: the hue turns as the angle to the camera changes and across the cloudy layers
    if (s.iridescence > 0.0)
    {
        float hue = 6.2832 * (towardCamera * 1.3 + layered(objPosition * 14.0) * 0.9 * detailShown(14.0));
        vec3 rainbow = 0.5 + 0.5 * cos(hue + vec3(0.0, 2.094, 4.189));
        color += rainbow * s.iridescence * (light * 0.6 + seen * 0.25);
    }

    // Highlights from the lamps and the light above. Brass highlights take its warm color; others are the light's.
    float specStrength = s.metal > 0.5 ? 1.0 : s.spec;
    if (specStrength > 0.0)
    {
        float reachA = clamp(1.0 - length(lampA - fragPosition) / (LampReach * 1.6), 0.0, 1.0);
        float reachB = clamp(1.0 - length(lampB - fragPosition) / (LampReach * 1.6), 0.0, 1.0);
        vec3 shineLight = LampColor * (highlight(lampA - fragPosition, normal, toCamera, s.rough) * reachA
                                     + highlight(lampB - fragPosition, normal, toCamera, s.rough) * reachB)
                        + TopLight * highlight(TopLightDir, normal, toCamera, s.rough);
        vec3 tint = mix(vec3(1.0), s.albedo, 0.6 * s.metal);
        color += tint * shineLight * HighlightStrength * specStrength;
    }

    // The rocker's plastic: a lamp under the pressed end shines through, over rows of small molded dots
    if (material == Lamp)
    {
        vec3 away = objPosition - lampSpot;
        float d2 = dot(away, away);
        float near = exp(-d2 / 0.07), wide = exp(-d2 / 0.16), hot = exp(-d2 / 0.010);
        const float DotsPerUnit = 24.0;
        float dotted = 1.0 - smoothstep(0.18, 0.36, length(fract(objPosition.xy * DotsPerUnit) - 0.5));
        dotted = mix(0.35, dotted, detailShown(DotsPerUnit));
        color += lampLight * (0.035 + 0.55 * wide + 0.35 * near) * (0.9 + 0.22 * dotted);
        color += (lampLight * 0.5 + 0.25 * dot(lampLight, vec3(0.333))) * hot;
        color += s.albedo * dotted * 0.05;
    }

    // The Birb Cube's light, added after the shine so brass still picks it up.
    // A little is added on its own too, so even dark surfaces take on the hologram's color.
    float insideWell = 1.0 - smoothstep(wellRadius - 0.05, wellRadius + 0.05, length(fragPosition.xz));
    vec3 boxLight = holoLightColor * pointLight(holoLight, normal, HoloReach, 0.0)
                  + lensLightColor * pointLight(lensLight, normal, LensReach, 0.0) * insideWell;
    color += (s.albedo + 0.15) * boxLight * 1.6;

    // The TV screen's light, only on what's in front of the glass
    if (dot(screenLightColor, screenLightColor) > 0.0)
    {
        float ahead = smoothstep(-0.2, 0.6, dot(normalize(fragPosition - screenLight), screenFacing));
        color += (s.albedo + 0.1) * screenLightColor * pointLight(screenLight, normal, ScreenReach, 0.2) * ahead * 1.6;
    }

    // Skin leaves the room's colored light out altogether: its own color times a plain brightness, and a soft white shine
    if (material == Skin || material == Nail)
    {
        vec3 key = normalize(toCamera + vec3(-0.35, 0.9, 0.0));
        float brightness = mix(SkinShade, SkinLit, smoothstep(-0.35, 0.85, dot(normal, key)));
        brightness += dot(boxLight, vec3(0.333)) * SkinBoxGlow;
        brightness *= mix(0.72, 1.0, smoothstep(0.0, 0.5, towardCamera));
        // Natural skin is lighter and pinker on the palm; vitiligo leaves patches without pigment, with a crisp uneven edge
        vec3 tone = mix(colDiffuse.rgb, palmColor, palmShare * skinMask.x);
        float edge = max(fwidth(skinMask.y), 0.02);
        tone = mix(tone, patchColor, patchShare * smoothstep(0.5 - edge, 0.5 + edge, skinMask.y + patchSpread));
        float shine = material == Nail ? highlight(key, normal, toCamera, 0.25) * NailShine : highlight(key, normal, toCamera, 0.55) * 0.10;
        finalColor = vec4(min(tone * brightness + shine, 1.0) + (hash(vec3(gl_FragCoord.xy, 0.5)) - 0.5) / 255.0, colDiffuse.a);
        return;
    }

    // Parts standing on the table or floor darken where they meet it (only their sides, not the table itself)
    if (normal.y < 0.6)
    {
        float aboveTable = fragPosition.y - tableY;
        float aboveFloor = fragPosition.y - floorY;
        float above = aboveTable > 0.002 ? aboveTable : aboveFloor;
        if (above > 0.002) color *= mix(ContactDark, 1.0, smoothstep(0.0, ContactReach, above));
    }

    // The shared finish: soft bright spots, the same warm air on everything
    color = softTop(color);
    float brightness = dot(color, vec3(0.299, 0.587, 0.114));
    color = mix(color, brightness * AirTint, AirShare);

    // Darker farther from the table, then a fine dither so dark gradients don't band
    float distance = length(fragPosition.xz - roomCenter.xz);
    float fade = clamp(1.0 - (distance - 18.0) / 22.0, 0.3, 1.0);
    color *= fade;
    color += (hash(vec3(gl_FragCoord.xy, 0.5)) - 0.5) / 255.0;

    finalColor = vec4(color, colDiffuse.a);
}
