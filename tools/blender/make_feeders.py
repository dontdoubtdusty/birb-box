# Makes the feeders' models into resources/feeders/. Run: blender -b --factory-startup --python tools/blender/make_feeders.py
# The same script always gives the same bytes. The .glb writer is shared: ../claude/kit/models beside this repo.
#
# Sizes are the feeders' model units (Feeders.cs grows them): the foot is at the origin, y is up. The sizes birds and seed go by
# are fixed there and in FeederModel.cs: tray floor 0.21, rim top 0.244, inside 0.6 wide; rod top 0.608, ends at 0.3; tube 0.085 round, 0.56 to 0.94.
# Vertex colors: rgb a shade baked in, a the material (hologram.fs, FEEDERS): 1 wood, 0.5 paint, 0 iron. uv: along and across a board, for the grain.
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.environ.get("KIT_MODELS") or os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb
OUT = os.environ.get("FEEDERS_OUT") or os.path.join(HERE, "..", "..", "resources", "feeders")
WOOD, PAINT, IRON = 1, .5, 0
R = random.Random(12)

def sub(a, b): return tuple(p - q for p, q in zip(a, b))
def add(a, b, k=1): return tuple(p + q * k for p, q in zip(a, b))
def dot(a, b): return sum(p * q for p, q in zip(a, b))
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def unit(a): n = math.sqrt(dot(a, a)) or 1; return tuple(p / n for p in a)

class Mesh:
    def __init__(s): s.V, s.F, s.C, s.U = [], [], [], []
    # Adds one closed part, turned so its faces look outward
    def part(s, V, F, C, U):
        T = [(f[0], f[i], f[i + 1]) for f in F for i in range(1, len(f) - 1)]
        mid = tuple(sum(v[k] for v in V) / len(V) for k in range(3)); W = [sub(v, mid) for v in V]
        if sum(dot(W[a], cross(W[b], W[c])) for a, b, c in T) < 0: T = [(a, c, b) for a, b, c in T]
        n = len(s.V); s.V += V; s.C += C; s.U += U; s.F += [tuple(n + k for k in t) for t in T]
    def save(s, name): write_glb(os.path.join(OUT, name + ".glb"), name, s.V, s.F, colors=s.C, uvs=s.U, generator="make_feeders.py")

    # A worn board from a to b: wide along side, thick across it, its edges knocked off, a little uneven. dark: ends darker by this much.
    def board(s, a, b, wide, thick, side, worn=.006, shade=1., wobble=.0025, dark=.18, kind=WOOD):
        along = unit(sub(b, a)); side = unit(add(side, along, -dot(side, along))); up = cross(along, side)
        long = math.sqrt(dot(sub(b, a), sub(b, a))); steps = max(3, int(long / .07)); w, t = wide / 2, thick / 2; c = min(worn, t * .8)
        ring = [(w - c, t), (w, t - c), (w, -t + c), (w - c, -t), (-w + c, -t), (-w, -t + c), (-w, t - c), (-w + c, t)]
        lane = R.random() * .7; tone = shade * R.uniform(.86, 1.08); V, F, C, U = [], [], [], []
        rows = [(0, .72)] + [(max(c / long, min(1 - c / long, i / steps)), 1) for i in range(steps + 1)] + [(1, .72)]
        jit = [[(R.uniform(-1, 1) * wobble, R.uniform(-1, 1) * wobble) for _ in ring] for _ in rows]
        for k in range(8):    # each side of the board has its own corners, so its edges stay crisp
            n = len(V); k2 = (k + 1) % 8; edge = k % 2 == 0
            for i, (at, big) in enumerate(rows):
                for j in (k, k2):
                    x, y = ring[j]; x, y = x * (1 - (1 - big) * c * 2 / w), y * (1 - (1 - big) * c * 2 / t); x += jit[i][j][0]; y += jit[i][j][1]
                    V.append(add(add(add(a, along, at * long), side, x), up, y)); end = 1 - dark * max(0, 1 - min(at, 1 - at) * long / .05)
                    C.append((min(1, tone * end * (1.12 if edge else 1)),) * 3 + (kind,)); U.append((min(1, at * long), min(1, lane + (x + y * .8 + .1) * .8)))
            F += [(n + i * 2, n + i * 2 + 1, n + i * 2 + 3, n + i * 2 + 2) for i in range(len(rows) - 1)]
        for i in (0, len(rows) - 1):    # the sawn ends
            n = len(V); at, big = rows[i]
            for j, (x, y) in enumerate(ring):
                x, y = x * (1 - (1 - big) * c * 2 / w) + jit[i][j][0], y * (1 - (1 - big) * c * 2 / t) + jit[i][j][1]
                V.append(add(add(add(a, along, at * long), side, x), up, y)); C.append((tone * .72,) * 3 + (kind,)); U.append((min(1, lane + y), min(1, lane + x)))
            F.append(tuple(range(n, n + 8)) if i else tuple(range(n + 7, n - 1, -1)))
        s.part(V, F, C, U)

    # A turned shape round the line from base along axis: rows of (distance, radius), rounded unless sharp.
    def turned(s, base, axis, rows, kind, shade=1., n=20, oval=(1, 1), wobble=0.):
        axis = unit(axis); x = unit(cross(axis, (0, 0, 1) if abs(axis[2]) < .9 else (0, 1, 0))); z = cross(axis, x); V, F, C, U = [], [], [], []
        lane = R.random() * .6
        for i, row in enumerate(rows):
            d, r = row[:2]; tone = shade * (row[2] if len(row) > 2 else 1)
            for k in range(n):
                a = k * math.tau / n; q = r * (1 + wobble * math.sin(a * 3 + i * 1.7 + lane * 9) + wobble * .6 * math.sin(a * 5 + i))
                V.append(add(add(add(base, axis, d), x, math.cos(a) * q * oval[0]), z, math.sin(a) * q * oval[1]))
                C.append((min(1, tone),) * 3 + (kind,)); U.append((min(1, abs(d)), lane + abs(k / n - .5) * .5))
        for i in range(len(rows) - 1): F += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        F += [tuple(range(n - 1, -1, -1)), tuple((len(rows) - 1) * n + k for k in range(n))]
        s.part(V, F, C, U)

    # A bent rod through these points.
    def wire(s, points, r, kind, shade=1., n=8):
        V, F, C, U = [], [], [], []
        for i, p in enumerate(points):
            way = unit(sub(points[min(i + 1, len(points) - 1)], points[max(i - 1, 0)])); x = unit(cross(way, (0, 0, 1) if abs(way[2]) < .9 else (0, 1, 0))); z = cross(way, x)
            for k in range(n):
                a = k * math.tau / n; V.append(add(add(p, x, math.cos(a) * r), z, math.sin(a) * r)); C.append((shade,) * 3 + (kind,)); U.append((0, 0))
        for i in range(len(points) - 1): F += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        F += [tuple(range(n - 1, -1, -1)), tuple((len(points) - 1) * n + k for k in range(n))]
        s.part(V, F, C, U)

    # A ring lying round an axis.
    def ring(s, at, axis, big, small, kind, shade=1., n=22, m=8, oval=(1, 1)):
        axis = unit(axis); x = unit(cross(axis, (0, 1, 0) if abs(axis[1]) < .9 else (0, 0, 1))); y = cross(x, axis); V, F, C, U = [], [], [], []
        for i in range(n):
            a = i * math.tau / n; out = add(tuple(p * math.cos(a) * oval[0] for p in x), y, math.sin(a) * oval[1])
            for k in range(m):
                b = k * math.tau / m; V.append(add(add(at, out, big + small * math.cos(b)), axis, small * math.sin(b))); C.append((shade,) * 3 + (kind,)); U.append((0, 0))
        F = [(i * m + k, i * m + (k + 1) % m, ((i + 1) % n) * m + (k + 1) % m, ((i + 1) % n) * m + k) for i in range(n) for k in range(m)]
        s.part(V, F, C, U)

# THE TRAY (photos 1 and 2): old planks with gaps, a low rim whose boards run past each other at the corners, stout legs with braces.
def tray():
    m = Mesh(); y = .195
    for i in range(5):    # the floor
        x = -.264 + i * .132; m.board((x, y + R.uniform(-.002, .001), -.318 - R.uniform(0, .008)), (x, y + R.uniform(-.002, .001), .318 + R.uniform(0, .008)), .126, .028, (1, 0, 0), .005, .92)
    for z in (-.316, .316): m.board((-.352, .219, z), (.352, .219, z + R.uniform(-.004, .004)), .056, .030, (0, 1, 0), .007, 1.08)
    for x in (-.316, .316): m.board((x, .217, -.299), (x + R.uniform(-.004, .004), .217, .299), .052, .030, (0, 1, 0), .007, 1.0)
    for x in (-1, 1):
        for z in (-1, 1):    # legs, splayed a touch, going into the ground
            m.board((x * .292, -.03, z * .292), (x * .272, .185, z * .272), .052, .052, (1, 0, 0), .009, .82, .003, .3)
            m.turned((x * .29, .222, z * .330), (0, 0, z), [(-.004, .0065), (.0015, .006), (.003, .003)], IRON, .8, 8)
            m.turned((x * .318, .222, z * .330), (0, 0, z), [(-.004, .0065), (.0015, .006), (.003, .003)], IRON, .8, 8)
    for z in (-1, 1): m.board((-.275, .095, z * .279), (.275, .095, z * .279), .034, .022, (0, 1, 0), .006, .78)    # rails between the legs
    m.save("tray")

# THE TRAY'S SEED: a lumpy layer, 1 across and 1 high; the game sizes it. Higher in the middle, thin and ragged at the edge.
def bed():
    n = 26; V, C, U, F = [], [], [], []; r = random.Random(5); ph = [r.uniform(0, 6.28) for _ in range(8)]
    lump = lambda x, z: math.sin(x * 9 + ph[0]) * math.sin(z * 8 + ph[1]) + .6 * math.sin(x * 17 + z * 6 + ph[2]) + .5 * math.sin(z * 19 - x * 5 + ph[3])
    for i in range(n + 1):
        for j in range(n + 1):
            x, z = i / n - .5, j / n - .5; e = max(abs(x), abs(z)) * 2; corner = math.hypot(x, z) * 2
            pull = 1 - .07 * max(0, corner - 1) - .012 * (1 + math.sin(math.atan2(z, x) * 7 + ph[4])) * (e > .97)
            h = 0 if e > .999 else min(1, (1 - e) / .10) ** .5 * (.90 + .10 * lump(x, z)) + .06 * (1 - corner)
            V.append((x * pull, max(0, h), z * pull)); C.append((1, 1, 1, 0)); U.append((i / n, j / n))
    F = [(i * (n + 1) + j, i * (n + 1) + j + 1, (i + 1) * (n + 1) + j + 1, (i + 1) * (n + 1) + j) for i in range(n) for j in range(n)]
    k = len(V); V.append((0, -.01, 0)); C.append((1, 1, 1, 0)); U.append((.5, .5))
    rim = [i * (n + 1) for i in range(n + 1)] + [n * (n + 1) + j for j in range(1, n + 1)] + [i * (n + 1) + n for i in range(n - 1, -1, -1)] + [j for j in range(n - 1, 0, -1)]
    F += [(rim[i], rim[(i + 1) % len(rim)], k) for i in range(len(rim))]
    m = Mesh(); m.part(V, F, C, U); m.save("tray_seed")

# The three port shapes, as (across, up) at an angle round the mouth: a tear, a little arched door, a flower.
def drop(a): z, y = math.cos(a) * .034, math.sin(a) * .036; y *= 1.55 if y < 0 else 1.05; return z * (1 - .45 * max(0, -y / .056)), y
def arch(a):
    c, u = math.cos(a), math.sin(a)
    return (c * .031, .008 + u * .036) if u >= 0 else (math.copysign(abs(c) ** .3, c) * .031, .008 - abs(u) ** .3 * .050)
def petal(a): q = .037 * (1 + .13 * math.cos(a * 8)); return math.cos(a) * q, math.sin(a) * q

# THE TUBE (photos 8, 9 and 10): a clear tube on a wooden post; dish, ports, rod sleeves and cap are painted in the feeder's color.
# brow: what is over each port's mouth: a rolled hood, a slanting awning or nothing.
def tube(name, outline, brow):
    m = Mesh()
    m.turned((0, -.04, 0), (0, 1, 0), [(0, .034, .6), (.06, .033, .75)] + [(.06 + .06 * i, .030 + .002 * math.sin(i * 2.1)) for i in range(1, 8)] + [(.535, .029, .7)], WOOD, .9, 14, wobble=.05)
    m.turned((0, .475, 0), (0, 1, 0), [(0, .031, .7), (.004, .036), (.028, .036), (.034, .042), (.040, .100), (.046, .122), (.072, .130), (.075, .127), (.072, .121), (.058, .114, .7), (.056, .02, .6)], PAINT, 1, 32)    # collar and seed dish
    m.turned((0, .553, 0), (0, 1, 0), [(0, .089, .85), (.004, .092), (.026, .092), (.030, .089)], PAINT, .92, 32)    # the band at the tube's foot
    m.turned((-.3, .6, 0), (1, 0, 0), [(0, .005), (.004, .008), (.596, .008), (.6, .005)], IRON, 1.1, 10)    # the rod
    for s in (-1, 1):
        m.turned((s * .088, .6, 0), (s, 0, 0), [(-.004, .017, .8), (.004, .017), (.020, .012), (.024, .009, .8)], PAINT, 1, 14)    # where it goes in
        m.turned((s * .296, .6, 0), (s, 0, 0), [(-.012, .0095, .8), (-.009, .012), (.002, .012), (.004, .009)], PAINT, 1, 12)    # its end
        # The port: a tear-shaped plate bent to the tube, a round mouth with a rolled lip, and a little hood over it
        V, F, C, U = [], [], [], []; n = 48
        for back in (0, 1):
            for r in (0., .55, 1.):
                for k in range(n):
                    z, y = (q * r for q in outline(k * math.tau / n))
                    q = .0955 if not back else .080; q -= .004 * (r == 1.) * (not back); V.append((s * math.sqrt(max(0, q * q - z * z)), .690 + y, z)); C.append((1 if r == 1 else .9,) * 3 + (PAINT,)); U.append((0, 0))
        for b in (0, 1):
            for r in range(2): F += [((b * 3 + r) * n + k, (b * 3 + r) * n + (k + 1) % n, (b * 3 + r + 1) * n + (k + 1) % n, (b * 3 + r + 1) * n + k)[::1 if b else -1] for k in range(n)]
        F += [(2 * n + k, 2 * n + (k + 1) % n, 5 * n + (k + 1) % n, 5 * n + k)[::-1] for k in range(n)]
        m.part(V, F, C, U)
        m.ring((s * .0965, .693, 0), (s, 0, 0), .0205, .0048, PAINT, 1.0)
        m.turned((s * .0935, .693, 0), (s, 0, 0), [(0, .0205, .1), (.0035, .0200, .1)], IRON, .25, 18)    # the dark mouth
        if brow == "awning": m.board((s * .104, .742, -.040), (s * .104, .742, .040), .034, .006, (s, -.62, 0), .002, 1.05, .0004, .1, PAINT)
        if brow != "hood": continue
        hood = [add((s * .094, .693, 0), (s * .020 * math.sin(math.pi * i / 8), .0275 * math.sin(math.pi * i / 8), -.0275 * math.cos(math.pi * i / 8))) for i in range(9)]
        m.wire(hood, .0042, PAINT, 1.05)
    # The cap: a rim, a low dome, a knob and a hanging loop
    m.turned((0, .930, 0), (0, 1, 0), [(0, .088, .7), (.001, .100, .85), (.004, .106), (.022, .108), (.028, .104), (.044, .088), (.060, .062), (.070, .032), (.074, .014), (.080, .013), (.084, .020), (.094, .023), (.103, .018), (.108, .006)], PAINT, 1, 32)
    m.wire([(.107 * math.cos(math.pi * i / 16), .945 + .155 * math.sin(math.pi * i / 16) ** .8, 0) for i in range(17)], .0035, IRON, 1.2, 6)
    m.save(name)

# Plain round shapes, 1 high and 1 in radius: the seed in the tube (heaped a little at the top) and its clear wall.
def rounds():
    m = Mesh(); n = 36; m.turned((0, 0, 0), (0, 1, 0), [(0, 1), (.5, 1), (1, 1), (1.0, .96), (1.02, .5), (1.03, .05)], 0, 1, n); m.save("tube_seed")
    m = Mesh(); m.turned((0, 0, 0), (0, 1, 0), [(0, 1), (.5, 1), (1, 1)], 0, 1, n); m.save("tube_glass")

os.makedirs(OUT, exist_ok=True); tray(); bed(); rounds()
tube("tube_drop", drop, "hood"); tube("tube_arch", arch, "awning"); tube("tube_petal", petal, "")
