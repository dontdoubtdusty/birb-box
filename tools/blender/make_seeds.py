# Makes the seed grains' models (small, smooth, chubby) into resources/seeds/.
# Run: blender -b --factory-startup --python tools/blender/make_seeds.py        (Blender 5.3, about a second)
# Safe to run again: it only replaces the files it makes, and the same script always gives the same bytes.
# Afterward run: py tools/blender/check_seeds.py
# The .glb writer is shared: ../claude/kit/models beside this repo (README there).
# NOT IN THE GAME YET (2026-12-23): these are models to judge; Seeds.cs still draws balls and blocks.
#
# Every grain is centered on 0,0,0 and fits a box 1 unit wide, high and long, like the ball and block it would replace,
# so the game can stretch it with GrainLook.Size. Axes are the game's: +Y up (grains lie flat), length along Z.
# Corn is the exception: its Size is longest along X, so the kernels lie along X.
#
# Markings are in the vertex colors, meant to be combined with the grain's own color in grain.vs:
#   r, g, b  a shade the grain's color is multiplied by (1 leaves it alone); never 0
#   a        1 minus how much pale cream shows (a kernel's tip, a broken face); a plain multiply can only darken
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb

OUT = os.environ.get("SEEDS_OUT") or os.path.join(HERE, "..", "..", "resources", "seeds")

# ---------------- MATH ----------------
def dot(a, b): return sum(p * q for p, q in zip(a, b))
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def unit(a): n = math.sqrt(dot(a, a)); return tuple(p / n for p in a)

# 1 at an angle (degrees), falling to 0 this many degrees to either side
def near(a, middle, reach): return max(0., 1 - abs((a - middle + 180) % 360 - 180) / reach)

# Colors for one corner: a shade, and how much cream shows through.
def paint(shade=1., pale=0.): return (shade, shade, shade, 1 - pale)

# ---------------- BUILDING ----------------
# Moves and stretches a shape so it is centered and fills its box, then writes it.
def write(name, V, F, C, along="z", fill=(1, 1, 1)):
    if along == "x": V = [(z, y, x) for x, y, z in V]
    low = [min(v[k] for v in V) for k in range(3)]; high = [max(v[k] for v in V) for k in range(3)]
    V = [tuple((v[k] - (low[k] + high[k]) / 2) / (high[k] - low[k]) * fill[k] for k in range(3)) for v in V]
    write_glb(os.path.join(OUT, name + ".glb"), name, V, F, colors=C, generator="make_seeds.py")

# A closed skin around a line of rings, with a single corner at each end.
# rings: (place along the grain, half width, half height, shift sideways, shift up); the first and last are the end corners.
# angles: where the corners of a ring sit, in degrees (0 the side, 90 the top). outline(a, t) moves a corner off the
# plain oval, colors(a, t) gives its paint; t is 0 at the first end and 1 at the last, a is None at the ends.
def skin(name, rings, angles, outline, colors, **about):
    n, first, last = len(angles), rings[0][0], rings[-1][0]; V, C, F = [], [], []
    for i, (z, w, h, dx, dy) in enumerate(rings):
        t = (z - first) / (last - first)
        if i in (0, len(rings) - 1): V.append((dx, dy, z)); C.append(colors(None, t)); continue
        for a in angles:
            x, y = outline(a, t); V.append((x * w + dx, y * h + dy, z)); C.append(colors(a, t))
    at = lambda i, k: 1 + (i - 1) * n + k % n; rows = len(rings) - 2; end = len(V) - 1
    F += [(0, at(1, k + 1), at(1, k)) for k in range(n)]
    F += [(at(i, k), at(i, k + 1), at(i + 1, k + 1), at(i + 1, k)) for i in range(1, rows) for k in range(n)]
    F += [(end, at(rows, k), at(rows, k + 1)) for k in range(n)]
    write(name, V, F, C, **about)

def even(n, start=0): return [start + 360 * k / n for k in range(n)]
def oval(a, t): return math.cos(math.radians(a)), math.sin(math.radians(a))

# An oval pushed toward a rounded box (power over 2) or toward a pointed lens (under 2).
def squarish(power):
    def outline(a, t):
        x, y = oval(a, t); return tuple(math.copysign(abs(q) ** (2 / power), q) for q in (x, y))
    return outline

# A broken lump: the space inside a few flat cuts, with every edge and corner worn soft.
# cuts: (direction, distance from the middle, shade, pale). worn: how wide the soft edges are.
def lump(name, cuts, worn, **about):
    N = [unit(c[0]) for c in cuts]; D = [c[1] for c in cuts]; sides = [[] for _ in cuts]; V, C, F = [], [], []
    spots = []    # where three cuts meet, inside all the others
    for i in range(len(N)):
        for j in range(i):
            for k in range(j):
                det = dot(N[i], cross(N[j], N[k]))
                if abs(det) < 1e-6: continue
                p = [(D[i] * a + D[j] * b + D[k] * c) / det for a, b, c in zip(cross(N[j], N[k]), cross(N[k], N[i]), cross(N[i], N[j]))]
                if all(dot(n, p) < d + 1e-6 for n, d in zip(N, D)): spots.append((p, (i, j, k)))
    corner = {}
    for f, n in enumerate(N):    # each flat side, a little smaller than the cut
        mine = [(s, spots[s][0]) for s in range(len(spots)) if f in spots[s][1]]
        middle = [sum(p[k] for _, p in mine) / len(mine) for k in range(3)]
        u = unit([p - q for p, q in zip(mine[0][1], middle)]); v = cross(n, u)
        mine.sort(key=lambda m: math.atan2(dot([p - q for p, q in zip(m[1], middle)], v), dot([p - q for p, q in zip(m[1], middle)], u)))
        for s, p in mine:
            away = [q - r for q, r in zip(p, middle)]; long = math.sqrt(dot(away, away)); keep = max(.35, 1 - worn / long)
            corner[f, s] = len(V); sides[f].append(s); V.append(tuple(m + a * keep for m, a in zip(middle, away))); C.append(paint(*cuts[f][2:]))
        F.append(tuple(corner[f, s] for s in sides[f]))
    for f in range(len(N)):      # the strips along the edges
        ring = sides[f]
        for s, e in zip(ring, ring[1:] + ring[:1]):
            for g in range(f + 1, len(N)):
                if s in sides[g] and e in sides[g]: F.append((corner[f, e], corner[f, s], corner[g, s], corner[g, e]))
    for s, (p, who) in enumerate(spots):    # the little triangle at each corner, facing out
        a, b, c = (corner[f, s] for f in who); n = cross([q - r for q, r in zip(V[b], V[a])], [q - r for q, r in zip(V[c], V[a])])
        F.append((a, b, c) if dot(n, p) > 0 else (a, c, b))
    write(name, V, F, C, **about)

# ---------------- THE SEEDS IN THE GAME ----------------
# Corn: one whole kernel (narrow pale tip, broad crown with a dent, pale germ on top) and two broken pieces.
def corn():
    def colors(a, t):
        if a is None: return paint(.95, .75) if t < .5 else paint(.86)
        germ = near(a, 90, 50) * max(0, 1 - abs(t - .28) / .30)
        return paint(1 - .10 * (t > .8), max(.7 * max(0, 1 - t / .16), .75 * germ))
    skin("corn_whole", [(0, 0, 0, 0, 0), (.03, .15, .13, 0, 0), (.15, .26, .21, 0, 0), (.38, .41, .28, 0, 0), (.66, .50, .30, 0, 0),
                        (.88, .46, .27, 0, 0), (.99, .27, .15, 0, 0), (.95, 0, 0, 0, 0)],
         even(12), squarish(2.6), colors, along="x")
    lump("corn_cracked_a", [((0, 1, .10), .30, 1, 0), ((0, -1, 0), .30, .9, 0), ((-1, .15, .15), .40, 1, .8), ((1, .1, .45), .42, .95, .10),
                            ((.25, 0, -1), .38, 1, .65), ((-.35, .1, 1), .36, 1, 0), ((.7, .8, -.4), .42, 1, .35)], .085)
    lump("corn_cracked_b", [((.15, 1, 0), .27, 1, .75), ((0, -1, 0), .27, .9, 0), ((-1, 0, .55), .34, 1, 0), ((1, .25, .5), .36, 1, .7),
                            ((-.1, .1, -1), .40, .95, 0), ((.8, .1, -.8), .43, 1, .2)], .085)

# Millet: a little ball drawn to a soft point at one end, with a dark dimple at the other.
def millet():
    def colors(a, t):
        if a is None: return paint(.50) if t < .5 else paint(1, .25)
        return paint(.80 if t < .06 else 1)
    ball = [(-.40, 0, 0), (-.475, .19, .19), (-.35, .37, .37), (-.12, .485, .485), (.12, .48, .48), (.33, .34, .34), (.45, .15, .15), (.5, 0, 0)]
    skin("millet_a", [(z, w, h, 0, 0) for z, w, h in ball], even(10), oval, colors)
    skin("millet_b", [(z, w, h, .05 * z, 0) for z, w, h in ball], even(10, 18), oval, colors, fill=(.9, .92, 1))

# Thistle (nyjer): a thin, slightly bent sliver with soft ridges, blunt at one end with a pale cap, pointed at the other.
def thistle():
    def make(name, bend, thin):
        def outline(a, t): x, y = oval(a, t); r = 1 if round(a / 45) % 2 == 0 else .86; return x * r, y * r
        def colors(a, t):
            if t < .08: return paint(.95, .65)
            return paint(1 if a is not None and round(a / 45) % 2 == 0 else .74)
        rings = [(0, 0), (.02, .26), (.12, .42), (.34, .50), (.60, .45), (.81, .30), (.95, .12), (1, 0)]
        skin(name, [(z, w * thin, w, bend * (1 - (2 * z - 1) ** 2), 0) for z, w in rings], even(8), outline, colors)
    make("thistle_a", .28, .85); make("thistle_b", -.14, 1)

# Blue Barley: a plump spindle with one long crease along the top.
def barley():
    angles = [90, 111, 145, 180, 222, 270, 318, 0, 35, 69]
    def make(name, wide, bend):
        def outline(a, t):
            x, y = oval(a, t); return x, y * (1 - .34 * math.sin(math.pi * t) ** .5) if a == 90 else y
        def colors(a, t):
            if a is None: return paint(.80, .45 if t < .5 else .2)
            return paint(.50 if a == 90 else 1, .30 * max(0, 1 - t / .12))
        rings = [(0, 0), (.03, .17), (.13, .34), (.30, .46), (.50, .50), (.70, .45), (.87, .32), (.97, .15), (1, 0)]
        skin(name, [(z, w * wide, w, bend * (1 - (2 * z - 1) ** 2), 0) for z, w in rings], angles, outline, colors, fill=(wide + abs(bend) * .5, 1, 1))
    make("bluebarley_a", 1, 0); make("bluebarley_b", .84, .10)

# Wild: hedgerow gleanings, so three different finds in one tan: a buckwheat nutlet with three edges, a round milo
# berry with a dark eye, and an oat still in its husk.
def wild():
    corners = (90, 210, 330)
    def three(a, t): x, y = oval(a, t); r = 1 if a in corners else .66; return x * r, y * r
    skin("wild_buckwheat", [(0, 0, 0, 0, 0), (.03, .24, .24, 0, 0), (.15, .44, .44, 0, 0), (.36, .50, .50, 0, 0), (.60, .41, .41, 0, 0), (.80, .25, .25, 0, 0), (.95, .09, .09, 0, 0), (1, 0, 0, 0, 0)],
         [c + d for c in corners for d in (0, 40, 80)], three, lambda a, t: paint(.62) if a is None else paint(1 if a in corners else .66, .3 if a in corners else 0))
    skin("wild_milo", [(0, 0, 0, 0, 0), (.02, .20, .20, 0, 0), (.14, .37, .37, 0, 0), (.37, .49, .49, 0, 0), (.62, .485, .485, 0, 0), (.85, .35, .35, 0, 0), (.97, .16, .16, 0, 0), (1, 0, 0, 0, 0)],
         even(10), oval, lambda a, t: paint(.36) if a is None and t < .5 else paint(.50) if t < .05 else paint(.92), fill=(.96, 1, .84))
    def husk(a, t): x, y = oval(a, t); return x, y * (.72 if a == 90 else 1)
    skin("wild_oat", [(0, 0, 0, 0, 0), (.03, .20, .20, 0, 0), (.13, .40, .40, 0, 0), (.32, .50, .50, 0, 0), (.55, .44, .44, 0, 0), (.75, .27, .27, .02, 0), (.89, .10, .10, .05, 0), (1, 0, 0, .10, 0)],
         [90, 115, 160, 205, 270, 335, 20, 65], husk, lambda a, t: paint(1, .5) if a is None else paint(.55) if a == 90 else paint(1, .45 if a in (115, 65) else .12), fill=(.54, .66, 1))

# ---------------- EXTRAS: NOT IN THE GAME YET ----------------
# Sunflower: a flattened teardrop, broad and blunt at one end, pointed at the other, with fine lines along it.
def sunflower():
    lens = squarish(1.75)
    rings = [(0, 0), (.02, .20), (.11, .38), (.32, .50), (.56, .45), (.78, .30), (.94, .12), (1, 0)]
    def make(name, wide, bend, angles, line, tip):
        def colors(a, t): return paint(*tip) if a is None else line(a, t)
        skin(name, [(z, w * wide, w, bend * (1 - (2 * z - 1) ** 2), 0) for z, w in rings], angles, lens, colors, fill=(wide, 1, 1))
    # black: dark all over, with thin paler lines that fade toward the ends
    def ridges(a, t): return paint(1 if round(a / 30) % 2 == 0 else .62, .10 if round(a / 30) % 2 == 0 and .1 < t < .8 else 0)
    make("sunflower_black_a", 1, 0, even(12), ridges, (.8, .25)); make("sunflower_black_b", .82, .05, even(12), ridges, (.8, .25))
    # striped: cream with two dark bands on each face
    bands = [0, 22, 58, 90, 122, 158, 180, 202, 238, 270, 302, 338]
    def stripes(a, t): return paint(1 if a % 90 == 0 or t < .04 else .17)
    make("sunflower_striped_a", 1, 0, bands, stripes, (1, 0)); make("sunflower_striped_b", .82, .05, bands, stripes, (1, 0))

os.makedirs(OUT, exist_ok=True)
corn(); millet(); thistle(); barley(); wild(); sunflower()
