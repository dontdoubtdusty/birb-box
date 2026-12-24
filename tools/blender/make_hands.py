# Makes the player's hand into resources/hands/: hand.glb (the skin), nails.glb, and hand.json with where the joints are (Hands.cs).
# Run: blender -b --factory-startup --python tools/blender/make_hands.py       (Blender 5.3, a few seconds)
# One right hand, open and flat; the game bends it at the joints and mirrors it for the left.
# Hand space, as in Hands.cs: the wrist is at the origin, +Z runs out along the fingers, +Y is the back of the hand, +X the thumb's side.
#
# The skin is one shape: rounded parts melted into each other, turned into even triangles.
# What each corner carries, for bending: color r = its finger * 8 + a second finger (5 = none), g, b, a = how much of the
# knuckle's, middle and end joint's bend it takes; uv.x = how much the second finger pulls it (only the skin between two fingers);
# uv.y = the vitiligo pattern: above a half is inside a patch (room.fs draws the edge there).
import json, math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.environ.get("MODEL_KIT") or os.path.join(HERE, "..", "..", "..", "claude", "kit", "models")
sys.path.insert(0, KIT)
from glb_writer import write_glb
OUT = os.environ.get("HANDS_OUT") or os.path.join(HERE, "..", "..", "resources", "hands")
CELL = .028           # the size of its triangles
NONE = 5

A = lambda *p: np.array(p, float)
unit = lambda v: v / np.linalg.norm(v)
soft = lambda lo, hi, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))

# FINGERS: knuckle, spread (radians toward the thumb), length from the knuckle to the middle of the tip, radius at the knuckle and at the tip.
# Each is one straight taper, so its outline is a clean line; soft and round rather than true to life.
FINGERS = [
    (A(.318, .000, .95),  .150, .83, (.108, .086)),
    (A(.108, .020, 1.00),  .045, .91, (.110, .088)),
    (A(-.104, .010, .96), -.065, .84, (.106, .085)),
    (A(-.302, -.020, .87), -.205, .64, (.094, .076)),
]
BONES = (.47, .30, .23)      # how a finger's length is shared between its three bones
THUMB_FROM, THUMB_TO, THUMB_R = A(.20, -.075, .22), A(.735, -.135, .93), (.142, .091)
THUMB_BONES = (.46, .30, .24)
THUMB_CLOSED = unit(A(-.55, -.42, .72))      # the way a closed thumb points

def chain():
    out = []; row = [(k, k + A(math.sin(s), 0, math.cos(s)) * n, r, BONES) for k, s, n, r in FINGERS] + [(THUMB_FROM, THUMB_TO, THUMB_R, THUMB_BONES)]
    for i, (a, b, r, bones) in enumerate(row):
        at = [0, bones[0], bones[0] + bones[1], 1]; d = unit(b - a)
        axis = unit(np.cross(A(0, 1, 0), d)) if i < 4 else unit(np.cross(d, THUMB_CLOSED))
        out.append(([a + (b - a) * t for t in at], [r[0] + (r[1] - r[0]) * t for t in at], axis))
    return out
CHAIN = chain()

# ---------------- THE SHAPE: distance to the skin, below 0 inside ----------------
def melt(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * h * k / 6
def carve(a, b, k): return -melt(-a, b, k)      # a without b
def bone(p, a, b, ra, rb, flat=1.):              # a rounded stick from a to b; flat squashes it in Y
    q = p.copy(); a, b = a.copy(), b.copy(); q[..., 1] /= flat; a[1] /= flat; b[1] /= flat
    v = b - a; t = np.clip(((q - a) @ v) / (v @ v), 0, 1)
    return (np.linalg.norm(q - a - t[..., None] * v, axis=-1) - (ra + (rb - ra) * t)) * min(1, flat)
def egg(p, c, r, turn=0.):                       # turn: around Y
    q = p - c; s, k = math.sin(turn), math.cos(turn)
    q = np.stack([q[..., 0] * k - q[..., 2] * s, q[..., 1], q[..., 0] * s + q[..., 2] * k], -1) / r
    n = np.linalg.norm(q, axis=-1); return (n - 1) * np.min(r)

def finger(p, i):
    j, r, _ = CHAIN[i]; return bone(p, j[0], j[3], r[0], r[3])

def palm(p):
    d = egg(p, A(-.01, -.03, .52), A(.375, .152, .53))                           # one plump cushion
    for i, (j, r, _) in enumerate(CHAIN[:4]):                                    # reaching out to each finger
        d = melt(d, bone(p, A(j[0][0] * .6, -.02, .35), j[0] + A(0, -.01, 0), .135, r[0] * 1.02), .15)
    d = melt(d, egg(p, A(.21, -.10, .38), A(.150, .125, .29), .5), .16)          # the thumb's pad
    d = melt(d, bone(p, A(0, -.025, -.80), A(0, -.025, .10), .215, .215, .80), .24)    # the wrist, a little wider than thick
    return carve(d, egg(p, A(.0, -.36, .60), A(.18, .20, .30)), .18)             # a shallow hollow

def skin(p):
    fingers = np.full(p.shape[:-1], 9.)
    for i in range(4): fingers = melt(fingers, finger(p, i), .035)
    return melt(melt(palm(p), fingers, .06), finger(p, 4), .15)

# ---------------- VITILIGO: distance to the nearest patch, below 0 inside ----------------
# Where it often shows on real hands: the fingertips, over the knuckles, the wrist and the thumb's side, with small islands beside.
TIPS = {0: .60, 1: .72, 3: .52, 4: .66}      # which fingers have a pale tip, and how far down it starts
SPOTS = [((.06, .14, .60), (.19, .16, .23)), ((-.14, .13, .42), (.10, .14, .12)), ((.30, .09, .97), (.105, .10, .13)), ((.10, .10, 1.06), (.07, .10, .09)),
         ((-.29, .06, .84), (.10, .10, .12)), ((-.10, .10, 1.30), (.09, .09, .10)), ((.10, .10, .03), (.13, .12, .10)), ((.42, .02, .50), (.10, .11, .13)),
         ((-.20, -.17, .52), (.11, .10, .16)), ((.20, -.16, .80), (.12, .10, .08)), ((-.12, .12, .16), (.05, .1, .04)), ((.24, .12, .33), (.045, .1, .05)),
         ((-.02, .14, .88), (.04, .1, .035)), ((-.26, .10, .60), (.04, .1, .05)), ((.02, -.2, .30), (.045, .1, .04)), ((.05, -.17, .98), (.05, .1, .05))]
def waves(p, seed, size):
    r = np.random.RandomState(seed); s = 0
    for k in range(5):
        d = unit(r.uniform(-1, 1, 3)); s = s + np.sin(p @ d * size * (1 + .45 * k) + r.uniform(0, 6.28)) / (1 + .5 * k)
    return s / 2.2
def patches(p):
    d = np.full(p.shape[:-1], 9.)
    for i, start in TIPS.items():
        j, r, _ = CHAIN[i]; d = np.minimum(d, bone(p, j[0] + (j[3] - j[0]) * start, j[3], r[3] * .9, r[3] * 1.3))
    for c, r in SPOTS: d = np.minimum(d, egg(p, A(*c), A(*r)))
    return d + .052 * waves(p, 5, 11) + .030 * waves(p, 8, 24) + .012 * waves(p, 3, 45) - .006     # uneven, scalloped edges
def pattern(p): return np.clip(.5 - patches(p) / .30, 0, 1)

def nail_spots(V, C):
    # each nail is all pale or not at all: the pattern in its middle
    V = np.asarray(V, float); f = np.array([round(c[0] * 255) // 8 for c in C]); own = {i: float(pattern(V[f == i].mean(0))) for i in set(f)}
    return [(0, own[i]) for i in f]

def slope(p, h=.004):
    g = np.stack([skin(p + h * e) - skin(p - h * e) for e in np.eye(3)], -1); return g / np.linalg.norm(g, axis=-1, keepdims=True)

# ---------------- TRIANGLES (surface nets: one corner in every grid cell the skin passes through) ----------------
def mesh():
    lo, hi = A(-.75, -.42, -.70), A(1.0, .26, 2.22); n = np.ceil((hi - lo) / CELL).astype(int)
    grid = np.stack(np.meshgrid(*(lo[k] + np.arange(n[k]) * CELL for k in range(3)), indexing="ij"), -1)
    # a coarse look first, then the exact distance only near the skin
    STEP = 5; rough = skin(grid[::STEP, ::STEP, ::STEP]); near = np.abs(rough) < CELL * STEP * 1.8
    pick = np.ix_(*(np.minimum((np.arange(k) + STEP // 2) // STEP, near.shape[i] - 1) for i, k in enumerate(n)))
    D = rough[pick].copy(); near = near[pick]; D[near] = skin(grid[near]); D[:, :, 0] = 1    # closed at the wrist's end, inside the cuff
    IN = D < 0; total = np.zeros(tuple(n - 1) + (3,)); count = np.zeros(tuple(n - 1))
    corner = lambda M, c: M[c[0]:n[0] - 1 + c[0], c[1]:n[1] - 1 + c[1], c[2]:n[2] - 1 + c[2]]
    for a in range(3):
        for b in range(4):
            c0 = [0, 0, 0]; c0[(a + 1) % 3] = b & 1; c0[(a + 2) % 3] = b >> 1; c1 = list(c0); c1[a] = 1
            d0, d1 = corner(D, c0), corner(D, c1); cross = (d0 < 0) != (d1 < 0); t = np.where(cross, d0 / np.where(cross, d0 - d1, 1), 0)
            at = np.zeros_like(total) + A(*c0); at[..., a] += t; total += at * cross[..., None]; count += cross
    cells = np.argwhere(count > 0); ids = np.full(count.shape, -1); ids[tuple(cells.T)] = np.arange(len(cells))
    V = lo + CELL * (cells + total[tuple(cells.T)] / count[tuple(cells.T)][:, None]); F = []
    for a in range(3):
        u, w = np.eye(3, dtype=int)[(a + 1) % 3], np.eye(3, dtype=int)[(a + 2) % 3]
        first = [slice(None)] * 3; second = list(first); first[a] = slice(0, -1); second[a] = slice(1, None)
        e = np.argwhere(IN[tuple(first)] != IN[tuple(second)]); e = e[(e[:, (a + 1) % 3] > 0) & (e[:, (a + 2) % 3] > 0)]
        e = e[(e < np.array(count.shape)).all(1)]
        q = np.stack([ids[tuple((e - o).T)] for o in (u + w, w, 0 * u, u)], 1); turn = IN[tuple(e.T)]; q[~turn] = q[~turn][:, ::-1]; F.append(q)
    F = np.concatenate(F); F = F[(F >= 0).all(1)]
    # evened out along the skin, then put back onto it; the same size of triangle everywhere, so any part can bend smoothly
    T = [t for a, b, c, d in F.tolist() for t in ((a, b, c), (a, c, d))]; E = np.concatenate([F[:, [k, (k + 1) % 4]] for k in range(4)])
    E = np.concatenate([E, E[:, ::-1]]); many = np.bincount(E[:, 0], minlength=len(V))[:, None]; inner = V[:, 2] > -.64
    for _ in range(4):
        middle = np.stack([np.bincount(E[:, 0], V[E[:, 1], k], len(V)) for k in range(3)], -1) / many
        V[inner] += .5 * (middle - V)[inner]; V[inner] -= skin(V[inner])[:, None] * slope(V[inner])
    return V, T

# ---------------- HOW EACH CORNER BENDS ----------------
def bends(p, i):
    j, r, _ = CHAIN[i]; w = []
    for k in range(3):
        d = unit(j[k + 1] - j[k]); s = (p - j[k]) @ d; reach = r[k] * 1.3; w.append(soft(-reach, reach, s))
    if i == 4: w[0] = soft(-.10, .34, (p - THUMB_FROM) @ unit(THUMB_TO - THUMB_FROM)) * soft(.24, .0, finger(p, 4))
    return np.stack(w, -1)

def corners(V):
    D = np.stack([finger(V, i) for i in range(5)], -1); C, U = [], []
    W = [bends(V, i) for i in range(5)]; P = pattern(V)
    for v in range(len(V)):
        order = np.argsort(D[v, :4]); a, b = int(order[0]), int(order[1]); share = 0.
        gap = D[v, b] - D[v, a]; share = .5 * float(1 - soft(0, .075, gap)) * float(1 - W[a][v][1])
        if abs(a - b) != 1: share = 0.
        w = W[a][v]
        # the thumb pulls its own skin and the palm behind the knuckles, fading out toward the fingers; whoever pulls more has the corner
        thumb = W[4][v] * max(float(soft(.12, .02, D[v, 4])), float(soft(.80, .50, V[v][2])))
        if thumb[0] >= w[0]: a, b, share, w = 4, NONE, 0., thumb
        C.append(((a * 8 + (b if share > .002 else NONE)) / 255, *w)); U.append((share, float(P[v])))
    return C, U

# A nail lies on the back of each fingertip: a rounded patch, a hair above the skin, tucked in at its edge.
def nails():
    V, F, C, B, UP = [], [], [], [], []
    for i, (j, r, axis) in enumerate(CHAIN):
        along = unit(j[3] - j[2]); back = -np.cross(axis, along); size = r[3]; start = len(V); rings, around = 5, 24
        middle = j[3] - along * size * .28
        for k in range(rings + 1):
            for s in range(around if k else 1):
                t = 2 * math.pi * s / around; q = k / rings; x, z = math.cos(t), math.sin(t)
                x, z = (math.copysign(abs(v) ** .78, v) for v in (x, z))     # a rounded rectangle
                p = middle + axis * x * q * size * .66 + along * z * q * size * .84 + back * size * 2.2
                V.append(p); B.append(back); UP.append(.011 * (1 - q ** 4) - .004 * q ** 4); C.append(((i * 8 + NONE) / 255, 1, 1, 1))
        ring = lambda k, s: start + (0 if k == 0 else 1 + (k - 1) * around + s % around)
        for s in range(around):
            F.append((start, ring(1, s), ring(1, s + 1)))
            for k in range(1, rings): F.append((ring(k, s), ring(k + 1, s), ring(k + 1, s + 1), ring(k, s + 1)))
    V, B = np.array(V), np.array(B)
    for _ in range(30): V = V - B * skin(V)[:, None] * .8     # down onto the skin
    V = list(V + B * np.array(UP)[:, None])
    # the writer turns whole meshes outward by their volume, which an open patch hasn't got: turn each one here
    P = [A(*v) for v in V]; out = []
    for f in F:
        i = round(C[f[0]][0] * 255) // 8; j, _, axis = CHAIN[i]; back = -np.cross(axis, unit(j[3] - j[2]))
        out.append(f if np.cross(P[f[1]] - P[f[0]], P[f[2]] - P[f[0]]) @ back > 0 else f[::-1])
    return V, out, C

os.makedirs(OUT, exist_ok=True)
V, T = mesh(); C, U = corners(V)
write_glb(os.path.join(OUT, "hand.glb"), "hand", V.tolist(), T, colors=C, uvs=U, generator="make_hands.py")
V, T, C = nails(); write_glb(os.path.join(OUT, "nails.glb"), "nails", [v.tolist() for v in V], T, colors=C, uvs=nail_spots(V, C), generator="make_hands.py")
row = lambda v: [round(float(q), 4) for q in v]
with open(os.path.join(OUT, "hand.json"), "w", newline="\n") as f:
    json.dump(dict(fingers=[dict(joints=[row(q) for q in j], axis=row(a), spread=(FINGERS[i][1] if i < 4 else 0), tip=r[3]) for i, (j, r, a) in enumerate(CHAIN)]), f, indent=1)
