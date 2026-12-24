# Makes the garden rocks' models into resources/rocks/, and rocks.json with their heights, which birds and seed go by (RockShape.cs).
# Run: blender -b --factory-startup --python tools/blender/make_rocks.py       (Blender 5.3, a few seconds)
# The same script always gives the same bytes. Afterward run: py tools/blender/check_rocks.py
# The .glb writer is shared: ../claude/kit/models beside this repo.
#
# A rock is the space inside a handful of flat cuts, with the edges worn soft. Sizes are in rock radii: the footprint is
# about 1 from the middle to the edge, the ground is y = 0, and a little of the stone goes on below it.
# Vertex colors are masks for hologram.fs (ROCKS): r baked shade, g where moss likes to grow, b worn edges, a which stone of a cluster.
import json, math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb
OUT = os.environ.get("ROCKS_OUT") or os.path.join(HERE, "..", "..", "resources", "rocks")
BURIED = -.22    # the stone goes on this far under the ground
CELLS = 33       # the height map is this many corners each way, over a square from -REACH to REACH
REACH = 1.04

def dot(a, b): return sum(p * q for p, q in zip(a, b))
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def unit(a): n = math.sqrt(dot(a, a)) or 1; return tuple(p / n for p in a)
def soft(low, high, x): t = max(0., min(1., (x - low) / (high - low))); return t * t * (3 - 2 * t)

# An even ball of triangles: corners as directions, and faces.
def ball(times):
    g = (1 + 5 ** .5) / 2
    V = [unit(v) for v in [(-1,g,0),(1,g,0),(-1,-g,0),(1,-g,0),(0,-1,g),(0,1,g),(0,-1,-g),(0,1,-g),(g,0,-1),(g,0,1),(-g,0,-1),(-g,0,1)]]
    F = [(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    for _ in range(times):
        mid, new = {}, []
        def between(a, b):
            k = (min(a, b), max(a, b))
            if k not in mid: mid[k] = len(V); V.append(unit([p + q for p, q in zip(V[a], V[b])]))
            return mid[k]
        for a, b, c in F: x, y, z = between(a, b), between(b, c), between(c, a); new += [(a,x,z),(b,y,x),(c,z,y),(x,y,z)]
        F = new
    return V, F

# Gentle lumps: a few waves crossing at odd angles, about -1 to 1.
def waves(p, seed, size):
    r = random.Random(seed); s = 0
    for k in range(5):
        d = unit([r.uniform(-1, 1) for _ in range(3)]); s += math.sin(dot(d, p) * size * (1 + .45 * k) + r.uniform(0, 6.28)) / (1 + .5 * k)
    return s / 2.2

# Cuts at even angles all round, each a little nearer or farther: a worn lump with flat places.
def around(n, seed, uneven):
    r = random.Random(seed); cuts = []
    for i in range(n):
        y = 1 - 2 * (i + .5) / n; a = i * 2.39996 + r.uniform(-.25, .25); w = math.sqrt(1 - y * y)
        cuts.append((unit((math.cos(a) * w, y + r.uniform(-.15, .15), math.sin(a) * w)), 1 + r.uniform(-uneven, uneven)))
    return cuts

# Knocks off the corners: more cuts at odd angles, each just deep enough to take a flake.
def chipped(cuts, times, seed, deep):
    r = random.Random(seed); cuts = [(unit(n), d) for n, d in cuts]; dirs = ball(3)[0]
    for _ in range(times):
        a, y = r.uniform(0, 6.28), r.uniform(.0, .8); w = math.sqrt(1 - y * y); n = (math.cos(a) * w, y, math.sin(a) * w)
        far = max(dot(n, d) * min(k / max(1e-6, dot(m, d)) for m, k in cuts if dot(m, d) > 1e-6) for d in dirs)
        cuts.append((n, far * (1 - r.uniform(.4, 1) * deep)))
    return cuts

# One stone. worn: the higher, the sharper its edges. size and place stretch and move it; groove: (direction, offset, width, depth).
def stone(cuts, worn, size=(1, 1, 1), place=(0, 0, 0), rough=.02, seed=1, detail=4, groove=None, lean=(0, 0), tone=0):
    D, F = ball(detail); cuts = [(unit(n), d) for n, d in cuts]; V, edge, cleft = [], [], []
    for d in D:
        shares = [(max(0., dot(n, d)) / far) ** worn for n, far in cuts]; total = sum(shares)
        r = total ** (-1 / worn) * (1 + rough * waves(d, seed, 5) + rough * .45 * waves(d, seed + 9, 13))
        p = [q * r for q in d]; c = 0
        if groove:
            n, off, wide, deep = groove; away = dot(unit(n), p) - off + .05 * waves(d, seed + 3, 4)
            c = math.exp(-(away / wide) ** 2); p = [q * (1 - deep * c) for q in p]
        p = [q * s for q, s in zip(p, size)]
        p = [p[0] + lean[0] * p[1], p[1], p[2] + lean[1] * p[1]]
        V.append(tuple(q + o for q, o in zip(p, place))); edge.append(1 - max(shares) / total); cleft.append(c)
    return V, F, edge, cleft, tone

# Puts stones together, scales them to a footprint of 1, works out the masks and writes the file. Gives its height map.
def write(name, *stones, fit=True):
    V, F, C = [], [], []; wide = max(math.hypot(v[0], v[2]) for s in stones for v in s[0] if v[1] > 0) if fit else 1
    for v, f, edge, cleft, tone in stones:
        v = [tuple(q / wide for q in p) for p in v]; N = [[0, 0, 0] for _ in v]
        for a, b, c in f:
            n = cross([p - q for p, q in zip(v[b], v[a])], [p - q for p, q in zip(v[c], v[a])])
            for k in (a, b, c): N[k] = [p + q for p, q in zip(N[k], n)]
        start = len(V)
        for p, n, e, c in zip(v, map(unit, N), edge, cleft):
            shade = (.58 + .42 * soft(-.02, .30, p[1])) * (1 - .38 * c) * (.93 + .07 * soft(-.4, .4, n[1]))
            moss = .60 * soft(.25, .95, n[1]) + .45 * c + .16 * (1 - soft(0, .22, p[1])) + .16 * waves(p, 77, 3.1) + .08 * -n[2]
            V.append((p[0], max(p[1], BURIED), p[2])); C.append((shade, max(0, min(1, moss)), min(1, e * 1.5) * soft(0, .2, p[1]), tone))
        F += [tuple(start + k for k in t) for t in f]
    write_glb(os.path.join(OUT, name + ".glb"), name, V, F, colors=C, generator="make_rocks.py")
    return heights(V, F)

# The top of the stone over each corner of the height map, in thousandths of a radius; 0 where there is only ground.
def heights(V, F):
    rows = [0.] * (CELLS * CELLS); step = 2 * REACH / (CELLS - 1); spot = lambda q: (q + REACH) / step
    for a, b, c in ((V[i], V[j], V[k]) for i, j, k in F):
        flat = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
        if abs(flat) < 1e-9: continue
        xs, zs = [spot(p[0]) for p in (a, b, c)], [spot(p[2]) for p in (a, b, c)]
        for iz in range(max(0, math.ceil(min(zs))), min(CELLS - 1, math.floor(max(zs))) + 1):
            for ix in range(max(0, math.ceil(min(xs))), min(CELLS - 1, math.floor(max(xs))) + 1):
                x, z = ix * step - REACH, iz * step - REACH
                p = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / flat; q = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / flat
                if min(p, q, 1 - p - q) >= -1e-6: rows[iz * CELLS + ix] = max(rows[iz * CELLS + ix], p * a[1] + q * b[1] + (1 - p - q) * c[1])
    return [round(h * 1000) for h in rows]

def make():
    shapes = {}
    # Round boulders: rough granite (photo 1), and a long river stone with a shallow saddle (2, 3)
    shapes["round_a"] = write("round_a", stone(around(17, 4, .10), 9, (1, .74, .90), (0, .12, 0), .022, 5))
    shapes["round_b"] = write("round_b", stone(around(13, 21, .08), 6, (1.12, .56, .80), (0, .08, 0), .014, 8, groove=((1, .1, .35), .16, .20, .13)))
    # Blocky boulders: flat faces with a slanting top (4), and a broad low one with room for two (5)
    shapes["blocky_a"] = write("blocky_a", stone(chipped([((.12, 1, .18), .72), ((-.55, .95, -.1), .86), ((1, .20, .25), .88), ((.75, .1, -.8), .94), ((-1, .28, .28), .86), ((-.35, .16, 1), .76), ((.55, .3, .95), .88), ((-.45, .12, -1), .82), ((0, -1, 0), .7)], 9, 13, .10), 17, (1, .98, 1), (0, .10, 0), .022, 13))
    shapes["blocky_b"] = write("blocky_b", stone(chipped([((.05, 1, -.10), .50), ((.45, 1, .25), .60), ((1, .30, .1), .98), ((-1, .28, -.2), .96), ((.1, .32, 1), .72), ((-.75, .3, .7), .90), ((.75, .25, .75), .92), ((.2, .3, -1), .74), ((.8, .2, -.8), .95), ((-.7, .2, -.8), .95), ((0, -1, 0), .6)], 9, 31, .09), 16, (1, .95, 1), (0, .06, 0), .022, 31, groove=((.9, .15, -.5), -.38, .05, .10)))
    # Tall ones: an upright rock with a shoulder (7, 8), and a leaning standing stone (9)
    shapes["tall_a"] = write("tall_a",
        stone(chipped([((.35, 1, .10), .92), ((-.75, .80, .2), .90), ((1, .22, .2), .62), ((-1, .20, -.1), .66), ((.15, .26, 1), .60), ((-.2, .20, -1), .60), ((.8, .15, -.8), .68), ((-.8, .2, .8), .70), ((.8, .3, .8), .70), ((0, -1, 0), .7)], 10, 17, .10), 16, (1, .98, 1), (-.12, .135, 0), .024, 17, lean=(-.06, 0)),
        stone(chipped([((.5, 1, .2), .62), ((1, .3, 0), .62), ((.1, .3, 1), .60), ((-.1, .25, -1), .58), ((-1, .3, 0), .6), ((.7, .2, -.7), .62), ((0, -1, 0), .5)], 8, 19, .10), 15, (.80, .66, .84), (.42, .02, .16), .024, 19, tone=.35))
    shapes["tall_b"] = write("tall_b", stone(chipped([((.40, 1, .1), .98), ((-.8, .9, -.15), 1.02), ((1, .06, .15), .62), ((-1, .10, .2), .62), ((.1, .12, 1), .52), ((-.1, .06, -1), .50), ((.8, .08, .8), .70), ((-.8, .12, -.8), .70), ((-.8, .1, .8), .72), ((0, -1, 0), .7)], 10, 23, .09), 16, (1, 1.09, 1), (0, .15, 0), .024, 23, lean=(.13, -.05)))
    # Clusters of cobbles (12): a bigger one with others leaning in, all sizes
    def pile(name, seed, spots):
        r = random.Random(seed); stones = []
        for i, (x, z, s, h) in enumerate(spots):
            turn = r.uniform(0, 6.28); cuts = [((n[0] * math.cos(turn) - n[2] * math.sin(turn), n[1], n[0] * math.sin(turn) + n[2] * math.cos(turn)), d) for n, d in around(11, seed + i, .10)]
            stones.append(stone(cuts, 8, (s * r.uniform(1, 1.2), s * h, s * r.uniform(.82, 1)), (x, s * h * .45, z), .018, seed + i, 3, tone=r.random()))
        return write(name, *stones)
    shapes["cluster_a"] = pile("cluster_a", 3, [(-.18, -.05, .50, .78), (.50, .22, .32, .70), (.12, .58, .22, .72), (.62, -.32, .17, .8), (-.62, .50, .15, .75)])
    shapes["cluster_b"] = pile("cluster_b", 40, [(-.36, .10, .40, .66), (.34, -.12, .43, .86), (.10, .48, .24, .70), (-.18, -.52, .20, .80), (.74, .44, .13, .8), (-.80, -.26, .12, .8)])
    with open(os.path.join(OUT, "rocks.json"), "w", newline="\n") as f: json.dump(dict(cells=CELLS, reach=REACH, heights=shapes), f, separators=(",", ":"))
os.makedirs(OUT, exist_ok=True); make()
