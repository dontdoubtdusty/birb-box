# Makes the storybook birds' models (chubby, smooth, one skin from beak to tail) into resources/birds/.
# Run: blender -b --factory-startup --python tools/blender/make_storybook_birds.py
# Safe to run again: it only replaces the files it makes. BirdSculptDrawing.cs loads and draws them.
# The .glb writer is shared: ../claude/kit/models beside this repo (README there).
# Afterward run: py tools/blender/check_birds.py   (and look at them: tools/BirbCheck, dotnet run -- sculpt)
# To add a bird: a dict of measurements under THE BIRDS, its marking functions under MARKINGS, and a make() line at the end.
#
# Directions and units are the game's (BirdSculptDrawing.cs): +Z forward, +Y up, +X the bird's left. Nothing is mirrored here;
# the game flips the left wing, leg and eye for the right side.
# Colors are not baked in. Each corner carries four numbers in its vertex color instead, read by hologram.fs and bird.vs:
#   r  the marking (face mask, wing tips, spots): 0.5 is its border, so the shader can draw a crisp edge at any size
#   g  how much of the pale belly color shows
#   b  soft baked shadow (1 is none)
#   a  how much the corner follows the head (0 body, 1 head, in between on the neck)
# and two more in its texture coordinates, blended softly under the marking (what they color: BirdSculpt.cs):
#   u  body: cap or crest tip; wing: shoulder or lower edge      v  body: vent and lower belly; wing and tail: pale feather edges
import json, math, os, sys
import numpy as np, openvdb as vdb    # both come with Blender
from types import SimpleNamespace
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb

OUT = os.environ.get("BIRDS_OUT") or os.path.join(HERE, "..", "..", "resources", "birds")
CHUB = 0.5     # how chubby: 0 slim, 1 round
MELT = .34     # how wide the head and chest melt together under the chin (0: a sharp fold, as before 5.96.1)

# ---------------- MATH ----------------
def clamp(t): return max(0., min(1., t))
def ease(a, b, x):
    t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t)
def border(d): return clamp(.5 + d / .3)      # distance inside a marking to 0..1, with 0.5 on its border

# ---------------- MARKINGS ----------------
# Where each bird's colors go. Every function gives (marking, pale belly, u, v); the marking is a distance inside it
# (negative outside), the rest are 0 to 1.
# Body: h holds the head's places (beak, eye: z and y; eye_size; size). Wing: t along it (0 shoulder, 1 tip), a across it
# (-1 lower edge, 1 upper), g the same as t but following the feathers, gap how near the line between two feathers (0 on it),
# tall its half height there. Tail: e from the middle (0) to the edge (1), t from root to tip.
NONE = -1

def cardinal_body(x, y, z, h):
    # the face mask: an oval around the beak and chin, cut off above, that stops short of the eye
    up = y - h.beak[1]
    mask = min(.290 * h.size - math.sqrt((x * 1.12) ** 2 + ((up + .10) * .92) ** 2 + ((z - h.beak[0] + .02) * (.85 if z > h.beak[0] else .82)) ** 2),
               .150 - up - .10 * max(0, abs(x) - .08))
    belly = ease(0, 1, clamp((.02 - (y - .28 * z)) / .42)) * ease(0, 1, clamp((z + 1.0) / .4))
    return mask, belly, ease(1.08, 1.50, y + .10 * (.9 - z)), 0      # u: the crest's tip

def dove_body(x, y, z, h):
    up, front = y - h.eye[1], z - h.eye[0]
    # a small dark dash low behind the eye
    dy, dz = up + .150, front + .135; along_it, across = dz * .94 - dy * .34, dz * .34 + dy * .94
    dash = .046 - math.hypot(along_it * .60, across * 1.75) if abs(x) > .12 else NONE
    breast = ease(.62, .05, y - .55 * z) * ease(-.9, -.2, z)
    crown = ease(.10, .20, up - .06 * front) * ease(.22, .06, front); nape = ease(-.14, -.33, front) * ease(-.62, -.15, up)
    return dash, breast, h.follow * max(crown, nape), ease(-.18, -.50, y - .10 * z)

def finch_body(x, y, z, h):
    # the black cap: forehead and crown, its edge just over the eye and dropping to the beak in front
    up, front = y - h.eye[1], z - h.eye[0]
    edge = h.eye_size * .98 - .19 * ease(.06, .19, front) * ease(.30, .12, abs(x))
    cap = min((up - edge) * .9, (front + .17 + .20 * up) * .8)      # it stops just behind the eye
    return cap, ease(.30, -.35, y - .2 * z) * ease(-1.0, -.4, z), 0, ease(-.26, -.56, z + .35 * (y + .2)) * ease(.10, -.12, y)

# The black bars across the jay's feathers: how far inside one, half width wide, "every" apart.
def bars(at, every, wide): q = (at / every) % 1; return wide - min(q, 1 - q) * every

def jay_body(x, y, z, h):
    # a white face inside a black necklace that runs from the nape, behind the cheek and around under the throat
    size = h.size; up, front = y - h.eye[1], z - h.eye[0]
    far = math.sqrt((x * .98) ** 2 + ((y - h.beak[1] + .02) * .96) ** 2 + ((z - h.beak[0] + .20) * 1.0) ** 2) / size
    face, crown = .475, .125 * size - .30 * max(0, front - .02) + .10 * ease(-.05, -.32, front)    # crown: where the blue cap starts, over the eye
    low = max(0, -up - .15)
    inside = min(face - far, (front + .33 + .22 * max(0, -up - .1)) * .95)      # how far inside the white face; it also ends behind the cheek
    necklace = min(.036 + .034 * ease(.15, .55, low) - abs(inside), crown + .05 - up, (abs(x) - .16) * .5 if up > .1 else 1)      # up on the nape it stops short of the crest
    # a thin line from the beak to the eye
    q = clamp((front + .02) / max(.01, h.beak[0] - h.eye[0] + .02)); line = .017 - abs(up + .01 - (h.beak[1] + .075 - h.eye[1]) * q) if -.02 < front and abs(x) > .19 else NONE
    white = ease(-.02, .02, inside) * ease(crown + .035, crown - .035, up)
    belly = ease(.42, -.05, y - .34 * z) * ease(-1.0, -.5, z)
    vent = ease(-.05, -.45, z + .30 * (y + .2)) * ease(.0, -.22, y)
    return max(necklace, line), belly, 0, max(white, vent)

def jay_wing(t, a, g, gap, tall):
    # lavender shoulder, a white bar, barred blue feathers, a second white bar and white tips low on the wing
    first, second = .034 - abs(g - .36), .030 - abs(g - .60)
    white = max(ease(-.008, .010, first), ease(-.008, .010, second) * ease(.75, .45, a), ease(.045, .02, abs(g - .83)) * ease(-.05, -.30, a))
    black = min(bars(g - .42, .072, .0125), g - .405, .97 - g)
    return black if white < .3 else NONE, 0, ease(.31, .28, g), white

def jay_tail(e, t):
    white = ease(.885, .905, t + .10 * (e - .5))
    return min(bars(t, .088, .0125), t - .22, .836 - t), 0, 0, white

def greenjay_body(x, y, z, h):
    # a blue crown and nape, a black face that runs down into a bib, and a blue cheek patch under the eye
    size = h.size; up, front = y - h.eye[1], z - h.eye[0]
    crown = .185 * size - .10 * ease(.02, .20, front) - .06 * ease(-.10, -.40, front)      # where the blue starts, over the eye
    bib = (1 - math.sqrt((x / .56) ** 2 + ((up + .27) / .54) ** 2 + ((front + .02) / (.38 if front < 0 else .60)) ** 2)) * .45
    cheek = min(.150 - abs(front - .02 + .25 * (up + .15)), up + .300 + .55 * abs(front - .03), .02 - up) if abs(x) > .14 else NONE
    brow = .062 - math.hypot(front + .050, (up - .095) * 1.2)
    black = min(bib, crown - up, -cheek, -brow)
    blue = max(ease(crown - .05, crown - .03, up) * ease(-.47, -.40, front + .25 * up), ease(-.05, -.03, max(cheek, brow)))
    belly = ease(.40, -.10, y - .30 * z) * ease(-1.0, -.4, z)
    vent = ease(.12, -.42, z + .30 * (y + .2)) * ease(-.02, -.30, y)
    return black, belly, blue, vent

def greenjay_wing(t, a, g, gap, tall): return min((g - .74) * .5, (.30 - a) * .3), 0, 0, math.exp(-(gap / .10) ** 2) * ease(.40, .50, g) * .45

def greenjay_tail(e, t):
    outer = ease(.62, .70, e) * ease(.10, .2, t)      # blue-green, with yellow outer feathers
    return NONE, 0, 1 - outer, outer
def greenjay_tail_under(e, t): return (t - .93) * .6, 0, 0, 1                         # yellow with a dark tip

# pale feather edges on the long feathers
def cardinal_wing(t, a, g, gap, tall): return (g - .52) * .6, 0, 0, math.exp(-(gap / .10) ** 2) * ease(.30, .38, g) * .8

def dove_wing(t, a, g, gap, tall):
    # dark spots toward the back: share of the way back, up or down, radius
    spots = [(.44, .32, .046), (.51, -.14, .054), (.59, .20, .058), (.66, .62, .046)]
    spot = max(size - math.hypot((t - back) * 1.75, (a - up) * tall) for back, up, size in spots)
    lower = ease(-.30, -.72, a) * ease(.02, .16, t) * ease(.80, .68, g)
    return max((g - .70) * .6, spot), 0, lower, math.exp(-(gap / .13) ** 2) * ease(.70, .75, g) * .9

def finch_wing(t, a, g, gap, tall):
    # yellow shoulder, one broad white bar, white edges on the long feathers
    edges = (.15 - gap) * .16 - .3 * (ease(.60, .52, g) + ease(-.05, -.25, a) + ease(.60, .8, a))
    return max(.040 - abs(g - .37), edges), 0, ease(.15, .10, g), 0

def cardinal_tail(e, t): return (e - .55) * .25 * t, 0, 0, 0
def dove_tail(e, t):
    # brown middle feathers; the outer ones end in a black band and a white tip, with white along the edge
    outer = ease(.38, .46, e)
    return min(.045 - abs(t - .70), (e - .42) * .3), 0, 0, max(ease(.75, .78, t) * outer, ease(.82, .92, e) * ease(.30, .45, t) * ease(.66, .63, t))
def finch_tail(e, t): return min((t - .50) * .5, (.20 - abs(e - .52)) * .3), 0, 0, 0    # white windows near the tips

# The open wing: u from shoulder to tip, v from front edge to back, deep how far behind the front edge
def plain_open(u, v, deep): return (v - .46 + .18 * u) * .5, 0, 0, 0
def finch_open(u, v, deep): return min(.050 - abs(deep - .34 + .08 * u), (u - .05) * .5, (.86 - u) * .5), 0, 0, 0

def jay_open(u, v, deep):
    # barred blue feathers, a white bar behind the shoulder and a white trailing edge near the body, dark wing tips
    bar = .030 - abs(deep - .27 + .05 * u)
    white = max(ease(-.01, .01, bar) * ease(.70, .62, u), ease(.88, .92, v) * ease(.58, .50, u))
    black = max(min(bars(deep - .33, .105, .016), deep - .34, .74 - u), min((u - .70) * .5, (v - .30) * .4))
    return black if white < .3 else NONE, 0, ease(.24, .21, deep + .05 * u) * ease(.75, .6, u), white

# ---------------- THE BIRDS ----------------
# body: one ring at each of these places, from tail to beak, each (z, y, half width, how far up, how far down)
TAIL_TIP, TAIL_ROOT, RUMP, HIPS, CHEST, SHOULDERS, NECK, HEAD, FACE, BROW, NOSE = range(11)
# beak: the same kind of rings. beak_at: where its base sits on the face; beak_from: the point in the rings that lands there.
CARDINAL = dict(
    body=[(-1.16, .03, .03, .03, .03), (-1.0, .01, .17, .13, .14), (-.72, -.05, .38, .29, .32), (-.28, -.10, .59, .48, .52),
          (.17, .0, .645, .56, .61), (.52, .30, .54, .45, .53), (.71, .65, .44, .38, .42), (.85, .88, .42, .38, .38),
          (1.07, .92, .315, .29, .29), (1.20, .905, .18, .17, .175), (1.25, .90, .02, .02, .02)],
    # the crest's outline as (z, y): forehead, top edge, tip, underside, nape
    crest=[(1.17, 1.08), (1.06, 1.25), (.88, 1.42), (.66, 1.55), (.42, 1.63), (.20, 1.655), (.36, 1.50), (.51, 1.34),
           (.60, 1.19), (.60, 1.06), (.55, .96)],
    beak=[(1.04, .865, .250, .215, .215), (1.17, .862, .212, .185, .192), (1.31, .845, .148, .140, .134),
          (1.45, .810, .074, .074, .068), (1.54, .775, .010, .010, .010)],
    beak_at=(1.13, .86), beak_from=(1.06, .86), beak_sunk=.10, beak_under=.86,
    eye=(1.045, .99), eye_size=.092, wing_end=-1.34, tail="round", tail_long=1.78, tail_rows=44, ring=False,
    marks=(cardinal_body, cardinal_wing, cardinal_tail))

DOVE = dict(
    body=[(-1.25, .02, .03, .03, .03), (-1.08, .0, .16, .12, .13), (-.78, -.06, .38, .28, .31), (-.30, -.10, .62, .50, .54),
          (.18, .02, .665, .57, .62), (.52, .30, .51, .43, .53), (.69, .61, .345, .31, .36), (.81, .85, .305, .285, .285),
          (.99, .91, .24, .22, .22), (1.11, .90, .13, .12, .12), (1.15, .895, .02, .02, .02)],
    crest=None,
    beak=[(1.0, .885, .080, .066, .060), (1.11, .884, .060, .052, .046), (1.21, .874, .042, .037, .036),
          (1.31, .848, .034, .032, .032), (1.385, .800, .010, .010, .010)],
    beak_at=(1.09, .88), beak_from=(1.02, .88), beak_sunk=.07, beak_under=1,
    eye=(.965, .955), eye_size=.084, wing_end=-1.50, tail="point", tail_long=1.98, tail_rows=44, ring=True,
    marks=(dove_body, dove_wing, dove_tail))

FINCH = dict(
    body=[(-1.04, .03, .03, .03, .03), (-.90, .01, .17, .13, .14), (-.64, -.05, .38, .30, .33), (-.25, -.08, .58, .49, .53),
          (.15, .0, .63, .56, .60), (.47, .27, .555, .47, .54), (.64, .59, .48, .41, .45), (.77, .82, .44, .395, .39),
          (.99, .865, .345, .315, .30), (1.13, .855, .19, .18, .18), (1.18, .85, .02, .02, .02)],
    crest=None,
    beak=[(1.0, .83, .165, .14, .135), (1.10, .828, .135, .112, .108), (1.21, .82, .090, .076, .074),
          (1.31, .81, .044, .038, .036), (1.38, .802, .008, .008, .008)],
    beak_at=(1.08, .825), beak_from=(1.0, .83), beak_sunk=.07, beak_under=1,
    eye=(.985, .935), eye_size=.096, wing_end=-1.22, tail="fan", tail_long=1.02, ring=False,
    marks=(finch_body, finch_wing, finch_tail), open_wing=finch_open)

JAY = dict(
    body=[(-1.14, .03, .03, .03, .03), (-.98, .01, .17, .13, .14), (-.71, -.05, .38, .29, .32), (-.28, -.10, .58, .48, .52),
          (.17, .0, .635, .555, .60), (.51, .29, .535, .45, .53), (.70, .63, .44, .385, .42), (.84, .86, .415, .38, .38),
          (1.06, .90, .315, .29, .29), (1.19, .888, .18, .17, .175), (1.24, .885, .02, .02, .02)],
    crest=[(1.16, 1.06), (1.05, 1.20), (.89, 1.33), (.69, 1.43), (.46, 1.49), (.22, 1.50), (.36, 1.38), (.49, 1.27),
           (.58, 1.16), (.59, 1.05), (.55, .95)],
    beak=[(1.04, .865, .135, .120, .115), (1.17, .864, .110, .100, .092), (1.31, .855, .082, .076, .068),
          (1.45, .838, .043, .042, .038), (1.56, .815, .010, .010, .010)],
    beak_at=(1.14, .855), beak_from=(1.06, .865), beak_sunk=.08, beak_under=.95,
    eye=(1.03, .965), eye_size=.092, wing_end=-1.32, tail="round", tail_long=1.80, tail_rows=56, ring=False,
    marks=(jay_body, jay_wing, jay_tail), open_wing=jay_open)

GREENJAY = dict(JAY, crest=None, tail_long=1.92,
    beak=[(1.04, .865, .150, .135, .125), (1.17, .864, .122, .112, .100), (1.31, .855, .088, .082, .072),
          (1.45, .835, .045, .044, .040), (1.54, .808, .010, .010, .010)],
    marks=(greenjay_body, greenjay_wing, greenjay_tail), tail_under=greenjay_tail_under, open_wing=None)

# ---------------- SHAPES ----------------
# A smooth curve through a list of points; x counts along the list.
def along(points, x):
    k = min(int(x), len(points) - 2); t = x - k
    a, b, c, d = (points[max(0, min(len(points) - 1, j))] for j in (k - 1, k, k + 1, k + 2))
    return tuple(.5 * (2 * q + (-p + r) * t + (2 * p - 5 * q + 4 * r - s) * t * t + (-p + 3 * q - 3 * r + s) * t ** 3)
                 for p, q, r, s in zip(a, b, c, d))

# The faces of a sheet of points; around: the last column joins the first (a tube).
def sheet(rows, cols, around):
    faces = []
    for i in range(rows - 1):
        for k in range(cols if around else cols - 1):
            n = (k + 1) % cols
            faces.append((i * cols + k, i * cols + n, (i + 1) * cols + n, (i + 1) * cols + k))
    return faces

def caps(rows, cols): return [tuple(range(cols)), tuple((rows - 1) * cols + k for k in range(cols))]
def two_sided(n, faces): return faces + [tuple(n + i for i in reversed(f)) for f in faces]

# ---------------- WRITING ----------------
# One part into <name>.glb with the six numbers at the top of this file.
# colors: (r, g, b, a) for each corner; zones: (u, v), none if left out
def write(name, points, faces, colors, zones=None):
    write_glb(os.path.join(OUT, name + ".glb"), name, points, faces, colors, zones or [(0, 0)] * len(points), generator="make_storybook_birds.py")

# ---------------- THE CHIN ----------------
# Melts the fold under the chin away. The skin is cut in two at the fold, both halves become distance fields (openvdb: a grid that
# knows how far every spot is from the surface), and those are joined softly, only on the throat. The skin's own corners then slide
# onto the melted surface, so the markings, the neck's bending and the triangle count stay as they are.
def melt_chin(P, rows, sides, cell=.0125):
    at = np.array([tuple(p) for p in P]); grid = at.reshape(rows, sides, 3)
    def rise(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
    def evened(p):    # every corner at the middle of its four neighbors
        g = p.reshape(rows, sides, 3); m = g.copy()
        m[1:-1] = (g[:-2] + g[2:] + np.roll(g, 1, 1)[1:-1] + np.roll(g, -1, 1)[1:-1]) / 4; return m.reshape(-1, 3)
    crease = min(range(rows // 2, rows * 3 // 4), key=lambda i: grid[i, sides * 3 // 4, 2])    # the ring lying deepest under the chin
    # the two halves as distance fields, each closed at its ends
    band = int(np.ceil(MELT / cell)) + 3
    low = np.floor(at.min(0) / cell - band).astype(int); size = np.ceil(at.max(0) / cell + band).astype(int) - low + 1
    def field(first, last):
        n = last - first; tris = [(f[0], f[i], f[i + 1]) for f in sheet(n, sides, True) for i in (1, 2)]
        points = [tuple(p) for p in grid[first:last].reshape(-1, 3)]
        for ring, turn in ((0, 1), (n - 1, -1)):
            points.append(tuple(np.mean(grid[first + ring], axis=0))); m = len(points) - 1
            tris += [(m, ring * sides + (j + 1) % sides, ring * sides + j)[::turn] for j in range(sides)]
        g = vdb.FloatGrid.createLevelSetFromPolygons(np.array(points, np.float32), triangles=np.array(tris, np.uint32),
                                                     transform=vdb.createLinearTransform(cell), halfWidth=band)
        a = np.zeros(size, np.float32); g.copyToArray(a, ijk=tuple(int(q) for q in low)); return a
    head, chest = field(crease, rows), field(0, crease + 1)
    # joined softly on the throat; fill is how much that adds, 0 away from the fold
    _, Y, W = np.meshgrid(*((low[c] + np.arange(size[c])) * cell for c in range(3)), indexing="ij")
    wide = np.maximum(MELT * rise(.40, .85, W) * rise(1.02, .52, Y), 1e-6)
    q = np.maximum(wide - abs(head - chest), 0) / wide; fill = q * q * wide / 4
    soft = np.minimum(head, chest) - fill; slope = np.stack(np.gradient(soft, cell), -1)
    def look(volume, p):    # the field's value at any spot
        f = p / cell - low; i = np.floor(f).astype(int); f = f - i; total = 0
        for c in range(8):
            o = np.array([(c >> d) & 1 for d in range(3)]); w = np.prod(np.where(o, f, 1 - f), axis=1); j = i + o
            v = volume[j[:, 0], j[:, 1], j[:, 2]]; total = total + (w[:, None] * v if v.ndim > 1 else w * v)
        return total
    # slide the corners onto it, evening them out as they go
    p = at.copy(); share = np.clip(look(fill, p) / (MELT * .01), 0, 1)
    for _ in range(60):
        p = p + (evened(p) - p) * (share * .5)[:, None]
        for _ in range(2):
            n = look(slope, p); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-6)[:, None]
            p = p - n * (look(soft, p) * share)[:, None]
        share = np.maximum(share, np.clip(look(fill, p) / (MELT * .01), 0, 1))
    # the melt lifts the cheeks a little too: even that out, fading before the eyes, the beak and the chest
    near = share.reshape(rows, sides)
    for _ in range(5): near = np.maximum(near, .8 * np.max([np.roll(near, 1, 0), np.roll(near, -1, 0), np.roll(near, 1, 1), np.roll(near, -1, 1)], axis=0))
    ring = np.arange(rows)[:, None]
    near = near * rise(crease - 24, crease - 12, ring) * rise(crease + 30, crease + 12, ring) * rise(.86, .74, grid[:, :, 1])
    for _ in range(35): p = p + (evened(p) - p) * (near.reshape(-1) * .6)[:, None]
    return [Vector(q) for q in p]

# ---------------- ONE BIRD ----------------
def make(name, bird):
    if len(bird["body"]) != NOSE + 1: raise ValueError(f"{name}: body needs one ring at each named place ({NOSE + 1})")
    on_body, on_wing, on_tail = bird["marks"]
    head_size = 1 + .10 * CHUB; lower = -.13 * CHUB; back = -.05 * CHUB
    def on_head(z, y): return (.95 + back + (z - .95) * head_size, .90 + lower + (y - .90) * head_size)
    # chubbier: wider and deeper in the middle, shorter behind, the head lower and a touch bigger
    def plump(ring, i):
        z, y, w, up, down = ring
        if i >= HEAD:
            z, y = on_head(z, y); return (z, y, w * head_size, up * head_size, down * head_size)
        m = {TAIL_TIP: 0, TAIL_ROOT: .15, RUMP: .6, HIPS: 1, CHEST: 1, SHOULDERS: .95, NECK: .75}[i]
        if i == NECK: z += back * .6; y += lower * .7
        return (z * (1 - .12 * CHUB) if z < 0 else z, y - .02 * CHUB * m, w * (1 + .30 * CHUB * m),
                up * (1 + .13 * CHUB * m), down * (1 + .20 * CHUB * m))
    rings = [plump(r, i) for i, r in enumerate(bird["body"])]
    beak_at = on_head(*bird["beak_at"]); eye = on_head(*bird["eye"]); eye_size = bird["eye_size"] * head_size
    crest = [on_head(*p) for p in bird["crest"]] if bird["crest"] else None

    # ---- body, neck, head and crest in one skin
    rows, sides, last = 104, 60, len(rings) - 1
    V = []; where = []
    for i in range(rows):
        q = i / (rows - 1)
        low, high = SHOULDERS + .5, BROW + .4
        x = q / .34 * low if q < .34 else low + (q - .34) / .54 * (high - low) if q < .88 else high + (q - .88) / .12 * (NOSE - high)    # most rows go to the head
        z, y, w, up, down = along(rings, x); a = along(rings, max(0, x - .05)); b = along(rings, min(last, x + .05))
        dz, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dz, dy); dz /= l; dy /= l
        for k in range(sides):
            t = 2 * math.pi * k / sides
            q = (t - math.pi / 2 + math.pi) % (2 * math.pi) - math.pi; t = q * (.45 + .55 * abs(q) / math.pi) + math.pi / 2    # and to the crown
            s, c = math.sin(t), math.cos(t); h = max(up if s > 0 else down, .01) * s
            px, py, pz = max(w, .01) * c, y + dz * h, z - dy * h
            if crest and s > 0 and NECK - .4 < x < BROW + .3:
                # the crown's middle line is pulled up onto the crest's outline
                f = (BROW + .3 - x) / (BROW - NECK + .7); to = along(crest, f * (len(crest) - 1))
                wide = .150 - .085 * ease(.12, .52, f) + .075 * ease(.60, .95, f)
                pull = math.exp(-(abs(px) / wide) ** 2.2) * ease(0, .45, s) * ease(0, .10, f) * (1 - ease(.88, 1, f))
                py += (to[1] - y - dz * up) * pull; pz += (to[0] - z + dy * up) * pull
            V.append((px, py, pz)); where.append((x, s))
    # smooth the throat, so the chin runs into the chest, and the upper back
    P = [Vector(v) for v in V]
    loose = [max(ease(SHOULDERS - .4, SHOULDERS + .8, x) * (1 - ease(HEAD + .3, FACE + .5, x)) * ease(.35, -.25, s),
                 ease(RUMP, HIPS + .2, x) * (1 - ease(SHOULDERS, SHOULDERS + .7, x)) * ease(-.3, .3, s)) for x, s in where]
    for _ in range(70):
        N = P[:]
        for i in range(1, rows - 1):
            for k in range(sides):
                n = i * sides + k
                if loose[n] > .01:
                    N[n] = P[n].lerp((P[n - sides] + P[n + sides] + P[i * sides + (k + 1) % sides] + P[i * sides + (k - 1) % sides]) / 4, loose[n] * .8)
        P = N
    if MELT > 0: P = melt_chin(P, rows, sides)
    V = [tuple(p) for p in P]; C = []; Z = []; places = SimpleNamespace(beak=beak_at, eye=eye, eye_size=eye_size, size=head_size)
    for (px, py, pz), (x, s) in zip(V, where):
        places.follow = ease(SHOULDERS + .2, NECK + .6, x)
        mark, belly, u, v = on_body(px, py, pz, places); Z.append((u, v))
        C.append((border(mark), belly, 1 - .38 * ease(0, 1, clamp((-.25 - py) / .45)), ease(NECK - 1.3, NECK + .7, x)))
    F = sheet(rows, sides, True) + caps(rows, sides)
    write(name + "_torso", V, F, C, Z)
    skin = BVHTree.FromPolygons([Vector(v) for v in V], F)
    def side(y, z):    # how far out the body's left side is here
        hit = skin.ray_cast(Vector((4, y, z)), Vector((-1, 0, 0))); return hit[0].x if hit[0] else None

    # ---- beak, with a mouth line
    tube = [(beak_at[0] - bird["beak_sunk"] * head_size + (z - bird["beak_from"][0]) * .93 * head_size,
             beak_at[1] + (y - bird["beak_from"][1]) * .93 * head_size,
             w * head_size, up * head_size, down * head_size * bird["beak_under"]) for z, y, w, up, down in bird["beak"]]
    V = []; C = []
    for i in range(17):
        z, y, w, up, down = along(tube, i / 16 * 4)
        for k in range(32):
            t = 2 * math.pi * k / 32; s, c = math.sin(t), math.cos(t)
            V.append((w * c * (1 - .09 * math.exp(-((s + .12) / .13) ** 2)), y + (up if s > 0 else down) * s, z))
            C.append((0, 0, 1 - .45 * math.exp(-((s + .12) / .12) ** 2), 0))
    write(name + "_beak", V, sheet(17, 32, True) + caps(17, 32), C)

    # ---- folded wing, wrapped around the body's side
    front, end, nu, nv = .47, bird["wing_end"] * (1 - .10 * CHUB), 104, 34
    top = []; under = []; C = []; Z = []; middle = 0
    for i in range(nu + 1):
        t = i / nu; z = front + (end - front) * t
        h = .35 * (math.sqrt(max(0, 1 - (1 - t / .3) ** 2)) if t < .3 else (1 - ((t - .3) / .7) ** 1.9) ** .9) + .003
        cy = .10 - .05 * t - .13 * math.sin(math.pi * t ** .9)
        out = side(cy, z); out = max(out if out is not None else 0, .13 + .05 * (1 - t))
        up = skin.ray_cast(Vector((.003, 0, z)), Vector((0, 1, 0)))[0]; down = skin.ray_cast(Vector((.003, -3, z)), Vector((0, 1, 0)))[0]
        if up and down: middle = (up.y + down.y) / 2
        for k in range(nv + 1):
            # each point has an angle around the bird's long axis, and the upper edge swings up onto the back
            a = k / nv * 2 - 1; y = cy + a * h * (1 if a > 0 else 1.05)
            close = ease(.16, .90, t) * ease(-.2, 1, a); tip = ease(.72, 1, t)
            turn = math.atan2(y - middle, out); turn += (math.pi / 2 * .985 - turn) * close; turn += (.95 - turn) * tip * .96
            c, q = math.cos(turn), math.sin(turn); zz = z - .16 * (1 - a) * t * (1 - t)
            hit = skin.ray_cast(Vector((0, middle, zz)), Vector((c, q, 0)))
            r = max(hit[3] if hit[0] else 0, .12); r += (.105 - r) * tip
            swell = math.sqrt(1 - (1 - min(1, t / .42)) ** 2) * math.sqrt(max(0, 1 - max(0, (t - .72) / .28) ** 2))    # round in front, thinning out to the tip
            thick = .115 * max(0, 1 - a * a) ** .5 * swell * (1 - .55 * t) * (1 - .55 * close)
            g = t - .275 * a; n = (g * 9) % 1    # position across the feathers, and the line between two of them
            line = math.exp(-(min(n, 1 - n) / .10) ** 2) * ease(0, 1, clamp((g - .50) / .08))
            r1 = r + thick + (.012 - .045 * a ** 8 - .005 * line) * (1 - tip); r0 = max(.01, r - .102 * (1 - tip))
            top.append((r1 * c, middle + r1 * q, zz)); under.append((r0 * c, middle + r0 * q, zz))
            mark, belly, u, v = on_wing(t, a, g, min(n, 1 - n), h); Z.append((u, v))
            C.append((border(mark), belly, (1 - .30 * line) * (1 - .20 * ease(0, 1, clamp((-a - .3) / .7))), 0))
    # the inner side lies against the body and only shows at the tip, so every fourth corner of it is enough
    rows = list(range(0, nu + 1, 4)); cols = [*range(0, nv + 1, 4)]; cols += [nv] if cols[-1] != nv else []
    inner = [i * (nv + 1) + k for i in rows for k in cols]
    inner_faces = [tuple(len(top) + i for i in reversed(f)) for f in sheet(len(rows), len(cols), False)]
    write(name + "_wing_folded", top + [under[i] for i in inner], sheet(nu + 1, nv + 1, False) + inner_faces, C + [C[i] for i in inner], Z + [Z[i] for i in inner])

    # ---- tail, starting inside the rump
    V = []; C = []; Z = []; rows, sides = bird.get("tail_rows", 26), 40; fan = bird["tail"] != "point"; rounded = bird["tail"] == "round"
    for i in range(rows):
        t = i / (rows - 1); thick = (.085 * (1 - t) ** 1.2 + .022) * math.sqrt(1 - max(0, (t - .94) / .062) ** 2)    # rounded off at the end
        w = .13 + .15 * t ** .9 if fan else (.13 + .13 * math.sin(math.pi * min(1, t * .92) ** .9) * (1 - .35 * t)) * (1 - .30 * t)
        for k in range(sides):
            a = 2 * math.pi * k / sides; c, s = math.cos(a), math.sin(a); x = w * math.copysign(abs(c) ** .8, c); e = abs(x / w)
            z = -.78 * (1 - .12 * CHUB) - bird["tail_long"] * (1 - .10 * CHUB) * t + (.24 * t ** 3 * e ** 2.4 if rounded else .17 * t ** 3 * (1 - e) if fan else .42 * t * t * e ** 1.3)
            V.append((x, .02 - .20 * t + thick * math.copysign(abs(s) ** .9, s) - .05 * e ** 2 * t, z))
            q = (abs(x) / .075) % 1; line = math.exp(-(min(q, 1 - q) / .12) ** 2) * ease(0, 1, clamp((t - .25) / .2)) if abs(x) < w * .93 else 0
            mark, belly, u, v = (bird.get("tail_under") or on_tail)(e, t) if s < -.05 else on_tail(e, t); Z.append((u, v)); C.append((border(mark), belly, 1 - .32 * line - .25 * (1 - t) * (s < 0), 0))
    write(name + "_tail", V, sheet(rows, sides, True) + caps(rows, sides), C, Z)
    if bird.get("open_wing"): make_open_wing(name + "_wing_open", bird["open_wing"], 32)    # finer, for its bar

    # ---- where the game puts the eyes, the neck's turning point and the open wing's shoulder
    out = skin.ray_cast(Vector((4, eye[1], eye[0])), Vector((-1, 0, 0)))[1]; out = -out if out.x < 0 else out    # which way the skin faces
    spots = dict(EyeOut=list(out), Eye=[side(eye[1], eye[0]) - eye_size * .67, eye[1], eye[0]], EyeSize=eye_size, EyeRing=bird["ring"],
                 Neck=[0, .48 + lower * .6, .60 + back], Shoulder=[.42 + .12 * CHUB, .20, .18])
    with open(os.path.join(OUT, name + ".json"), "w") as f:
        json.dump({k: [round(q, 4) for q in v] if isinstance(v, list) else round(v, 4) if isinstance(v, float) else v for k, v in spots.items()}, f, indent=2)

# ---------------- SHARED PARTS ----------------
# An open wing: flat, root at the origin, reaching out along +X. Birds without their own share "wing_open".
def make_open_wing(name, marks, across=18):
    top = []; under = []; C = []; Z = []; nu, nv = 72, across
    for i in range(nu + 1):
        u = i / nu; lead = .16 + .12 * math.sin(math.pi * min(1, u * 1.25)) - .42 * u ** 3
        deep = .86 * (1 - u ** 3.4) ** .55 * (1 - .10 * u) + .004
        deep *= 1 - (.07 + .20 * u ** 2) * (1 - abs(math.sin(math.pi * u * 9)) ** .6) * (1 if u < .99 else 0)    # nine feather tips
        for k in range(nv + 1):
            v = k / nv; z = lead - deep * v - .14 * u * v; y = .10 * math.sin(math.pi * u * .9) + .055 * math.sin(math.pi * v ** .7)
            thick = .080 * (1 - u * .7) * math.sin(math.pi * min(1, v ** .55 + .02)) + .004
            w = (u * 9) % 1; line = math.exp(-(min(w, 1 - w) / .09) ** 2) * ease(0, 1, clamp((v - .42) / .12))
            mark, belly, *zone = marks(u, v, deep * v); Z.append(zone)
            top.append((1.55 * u, y + thick, z)); under.append((1.55 * u, y - thick * .5, z)); C.append((border(mark), belly, 1 - .35 * line, 0))
    write(name, top + under, two_sided(len(top), sheet(nu + 1, nv + 1, False)), C + C, Z + Z)

def make_shared():
    # a ball, for the eyes
    V = [(math.sin(p) * math.cos(t), math.cos(p), math.sin(p) * math.sin(t))
         for p in (math.pi * i / 12 for i in range(13)) for t in (2 * math.pi * k / 20 for k in range(20))]
    write("ball", V, sheet(13, 20, True), [(0, 0, 1, 0)] * len(V))

    # the left leg: a shin and four toes, as tubes
    V = []; F = []
    def tube(path, sides=12):
        o = len(V)
        for i, (p, r) in enumerate(path):
            d = (Vector(path[min(i + 1, len(path) - 1)][0]) - Vector(path[max(i - 1, 0)][0])).normalized()
            a = d.cross(Vector((1, 0, .001))).normalized(); b = d.cross(a)
            for k in range(sides):
                t = 2 * math.pi * k / sides; V.append(tuple(Vector(p) + a * r * math.cos(t) + b * r * math.sin(t)))
        F.extend(tuple(o + j for j in f) for f in sheet(len(path), sides, True) + caps(len(path), sides))
    x = .23
    tube([((x, -.40, -.05), .075), ((x, -.60, -.03), .062), ((x, -.72, -.01), .046), ((x, -.95, .03), .042), ((x, -1.05, .05), .05)])
    for angle, long in ((-30, .25), (0, .30), (30, .25), (180, .20)):
        dx, dz = math.sin(math.radians(angle)), math.cos(math.radians(angle))
        tube([((x + dx * long * q, -1.05 - .035 * min(1, q * 3), .05 + dz * long * q), r)
              for q, r in ((0, .045), (.35, .042), (.75, .036), (.93, .028), (1, .008))], 10)
    write("leg", V, F, [(0, 0, 1, 0)] * len(V))

os.makedirs(OUT, exist_ok=True)
make_shared()
make_open_wing("wing_open", plain_open)
make("cardinal", CARDINAL)
make("dove", DOVE)
make("finch", FINCH)
make("jay", JAY)
make("greenjay", GREENJAY)
