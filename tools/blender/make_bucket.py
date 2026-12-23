# Makes the pour bucket's models (a chubby pail with ribs, a rolled rim, a wire handle and a grip) into resources/bucket/.
# Run: blender -b --factory-startup --python tools/blender/make_bucket.py        (Blender 5.3, about a second)
# Safe to run again: it only replaces the files it makes, and the same script always gives the same bytes.
# Afterward run: py tools/blender/check_bucket.py
# The .glb writer is shared: ../claude/kit/models beside this repo (README there).
# NOT IN THE GAME YET (2026-12-23): models to judge; WorldDrawer.DrawPourBucket still draws plain cylinders.
#
# Sizes are box units, the same as Pouring.cs (radius 0.42, height 0.55), so nothing needs scaling. +Y up; the bucket
# tips about Z, toward -X. Parts:
#   shell         the whole pail. Origin at the LIP (the top of the rim on the -X side), the spot it tips about and
#                 pours from, so the game only has to turn it there. The middle of the mouth is at x = 0.42.
#   shell_window  the same pail with a window through the wall in front (+Z) and behind (-Z)
#   window_pane   the clear pieces that fill those windows. Same origin as the shells.
#   handle, grip  the wire and the roller on it. Origin on the line between the two lugs, standing up along +Y, so
#                 turning them about Z swings them. bucket.json says where that is from the lip.
#   seed_top      the seed's surface, a low bumpy mound of radius 1; stretch X and Z by the inside radius at the fill's height
#   seed_body     the seed under it, for a see-through pail: radius 1 at the top, narrowing like the pail, 1 high, origin at its foot
# No vertex colors: hologram.fs doesn't use them on models. One color per part, given when drawing.
import json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb

OUT = os.environ.get("BUCKET_OUT") or os.path.join(HERE, "..", "..", "resources", "bucket")

RADIUS, HEIGHT = .42, .55                   # Pouring.BucketRadius and BucketHeight: the rim's crest and the foot
SIDES = 20
FLOOR, IN_BOTTOM, IN_TOP = -.52, .345, .392    # the inside: the floor's height, and the radius down there and at the mouth
OUT_BOTTOM, OUT_TOP = .366, .412            # the wall's outside radius at the foot and at the mouth
RIBS = (-.175, -.085); RIB = .030           # heights of the raised ribs, and how far they stick out
PIVOT = -.13                                # the lugs' height, between the ribs
WINDOW = (-.475, -.43, -.27, -.225)         # the window's rows: foot, end of the lower corner, start of the upper corner, top
WINDOW_WIDE = 2                             # sides it reaches either way from the middle

# The wall's radius at a height below the mouth.
def outer(y): return OUT_BOTTOM + (OUT_TOP - OUT_BOTTOM) * (y + HEIGHT) / HEIGHT
def inner(y): return IN_BOTTOM + (IN_TOP - IN_BOTTOM) * (y - FLOOR) / -FLOOR

def write(name, V, F, move=(0, 0, 0)):
    write_glb(os.path.join(OUT, name + ".glb"), name, [tuple(p + m for p, m in zip(v, move)) for v in V], F, generator="make_bucket.py")

# Turns an outline of (radius, height) round the Y axis; a radius of 0 closes the end. Gives corners, faces and each row's corners.
def turn(line, sides=SIDES):
    V, rows = [], []
    for r, y in line:
        rows.append([len(V)] * sides if r == 0 else [len(V) + k for k in range(sides)])
        V += [(0., y, 0.)] if r == 0 else [(r * math.cos(2 * math.pi * k / sides), y, r * math.sin(2 * math.pi * k / sides)) for k in range(sides)]
    F = []
    for a, b in zip(rows, rows[1:]):
        for k in range(sides):
            j = (k + 1) % sides; f = [a[k], a[j], b[j], b[k]]
            F.append(tuple(dict.fromkeys(f))[::-1])    # reversed, so they look outward
    return V, F, rows

# The pail's outline: up the outside from the middle of the foot, over the rim, down the inside. windows adds the window's rows.
def outline(windows):
    line = [(0, -HEIGHT), (.338, -HEIGHT), (.364, -.532)]
    if windows: line += [(outer(y), y) for y in WINDOW]
    for y in RIBS: line += [(outer(y), y - .021), (outer(y) + RIB, y), (outer(y), y + .021)]
    line += [(outer(-.05), -.05), (RADIUS + .030, -.034), (RADIUS + .024, -.009), (RADIUS, 0), (IN_TOP + .004, -.013)]
    if windows: line += [(inner(y), y) for y in reversed(WINDOW)]
    return line + [(IN_BOTTOM, FLOOR + .03), (IN_BOTTOM - .03, FLOOR), (0, FLOOR)]

# One lug: a round boss on the wall where the wire goes in. way is +1 (front) or -1 (behind).
def lug(V, F, way):
    v, f, _ = turn([(0, .388), (.052, .388), (.052, .452), (.038, .470), (0, .470)], 10); o = len(V)
    V += [(x, PIVOT + z, way * y) for x, y, z in v]
    F += [tuple(o + k for k in (q[::-1] if way > 0 else q)) for q in f]

# The pieces of wall the windows take out, as triangles of (row, side) with row 0 to 3 up the window; corners cut off.
def window_cells():
    cells = []
    for middle in (SIDES // 4, SIDES * 3 // 4):
        lo, hi = middle - WINDOW_WIDE, middle + WINDOW_WIDE
        for row in range(3):
            for k in range(lo, hi):
                a, b, c, d = (row, k), (row, k + 1), (row + 1, k + 1), (row + 1, k)
                if (row, k) == (0, lo): cells.append((b, c, d))
                elif (row, k) == (0, hi - 1): cells.append((a, c, d))
                elif (row, k) == (2, lo): cells.append((a, b, c))
                elif (row, k) == (2, hi - 1): cells.append((a, b, d))
                else: cells += [(a, b, c), (a, c, d)]
    return cells

# The outer edge of a set of triangles, as steps from corner to corner.
def edges(cells):
    steps = {(t[i], t[(i + 1) % 3]) for t in cells for i in range(3)}
    return sorted(s for s in steps if s[::-1] not in steps)

def shells():
    V, F, _ = turn(outline(False)); lug(V, F, 1); lug(V, F, -1)
    write("shell", V, F, (RADIUS, 0, 0))

    # the pail with windows: take their pieces out of both faces of the wall, then line the holes
    line = outline(True); V, F, rows = turn(line); cells = window_cells()
    first = 3; last = len(line) - 4                          # rows of the window's foot, outside and inside
    out = lambda p: rows[first + p[0]][p[1] % SIDES]; into = lambda p: rows[last - p[0]][p[1] % SIDES]
    gone_quads, corner_bits = set(), []
    for face in (out, into):
        for middle in (SIDES // 4, SIDES * 3 // 4):
            lo, hi = middle - WINDOW_WIDE, middle + WINDOW_WIDE
            for row in range(3):
                for k in range(lo, hi):
                    a, b, c, d = (row, k), (row, k + 1), (row + 1, k + 1), (row + 1, k)
                    gone_quads.add(frozenset(map(face, (a, b, c, d))))
                    keep = {(0, lo): (a, b, d), (0, hi - 1): (a, b, c), (2, lo): (a, c, d), (2, hi - 1): (b, c, d)}.get((row, k))
                    if keep: corner_bits.append(tuple(map(face, keep if face is out else keep[::-1])))
    F = [f for f in F if frozenset(f) not in gone_quads]
    F += [f[::-1] for f in corner_bits]                      # the cells are wound the other way round from turn()'s faces
    for p, q in edges(cells): F.append((out(q), out(p), into(p), into(q)))
    lug(V, F, 1); lug(V, F, -1)
    write("shell_window", V, F, (RADIUS, 0, 0))

    # the clear panes: the same pieces, a thin sheet in the middle of the wall
    V, F, at = [], [], {}
    def spot(p, face):
        if (p, face) not in at:
            y = WINDOW[p[0]]; r = (outer(y) + inner(y)) / 2 + (.004 if face else -.004); a = 2 * math.pi * p[1] / SIDES
            at[p, face] = len(V); V.append((r * math.cos(a), y, r * math.sin(a)))
        return at[p, face]
    for a, b, c in cells: F += [(spot(c, 1), spot(b, 1), spot(a, 1)), (spot(a, 0), spot(b, 0), spot(c, 0))]
    for p, q in edges(cells): F.append((spot(p, 1), spot(q, 1), spot(q, 0), spot(p, 0)))
    write("window_pane", V, F, (RADIUS, 0, 0))

# The wire: straight up from each lug to clear the rim, then an arch over the mouth. And the roller around its top.
RISE, ARCH, REACH, WIRE = .13, .33, .474, .015
def handle():
    path = [(-REACH, 0)] + [(-REACH * math.cos(t), RISE + ARCH * math.sin(t)) for t in (math.pi * k / 12 for k in range(13))] + [(REACH, 0)]
    V, F, n = [], [], 6
    for i, (z, y) in enumerate(path):
        (z0, y0), (z1, y1) = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        long = math.hypot(z1 - z0, y1 - y0); dz, dy = (z1 - z0) / long, (y1 - y0) / long
        for k in range(n):
            a = 2 * math.pi * k / n; s, c = math.sin(a) * WIRE, math.cos(a) * WIRE
            V.append((s, y + c * dz, z - c * dy))
    F = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(path) - 1) for k in range(n)]
    F += [tuple(range(n))[::-1], tuple((len(path) - 1) * n + k for k in range(n))]
    write("handle", V, F)
    v, f, _ = turn([(0, -.135), (.028, -.135), (.038, -.120), (.038, .120), (.028, .135), (0, .135)], 8)
    write("grip", [(x, RISE + ARCH - .006 + z, y) for x, y, z in v], [q[::-1] for q in f])

# The seed: its bumpy surface, and the body under it.
def seed():
    bump = lambda k, r: .030 * math.sin(k * 2.4 + r * 9) + .022 * math.sin(k * 4.1 + r * 5)
    V, F, rows = turn([(0, -.05), (.97, -.05), (1, 0), (.88, .055), (.58, .125), (.27, .165), (0, .185)], 16)
    for row, r in zip(rows[3:6], (.88, .58, .27)):
        for k, i in enumerate(row): x, y, z = V[i]; V[i] = (x, y + bump(k, r) * (1.2 - r * .5), z)
    write("seed_top", V, F)
    V, F, _ = turn([(0, 0), (IN_BOTTOM / IN_TOP, 0), (1, 1), (0, 1)], 16)
    write("seed_body", V, F)

os.makedirs(OUT, exist_ok=True)
shells(); handle(); seed()
# The spots the game needs, from the lip: the handle's hinge, the middle of the mouth, the inside's floor and radii.
with open(os.path.join(OUT, "bucket.json"), "w", newline="\n") as f:
    json.dump(dict(Hinge=[RADIUS, PIVOT, 0], Mouth=[RADIUS, 0, 0], FloorY=FLOOR, InsideBottom=IN_BOTTOM, InsideTop=IN_TOP), f, indent=1)
