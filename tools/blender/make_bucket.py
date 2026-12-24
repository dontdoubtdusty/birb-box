# Makes the pour bucket's models (a smooth pail with a wide band round its rim, a hanging wire handle and a grip) into resources/bucket/.
# Run: blender -b --factory-startup --python tools/blender/make_bucket.py        (Blender 5.3, about a second)
# Safe to run again: it only replaces the files it makes, and the same script always gives the same bytes.
# Afterward run: py tools/blender/check_bucket.py
# The .glb writer is shared: ../claude/kit/models beside this repo (README there).
# Drawn by PourBucketDrawing.cs. The shape is the seed bucket panel's (BucketShape in BucketPanel.cs), so the two
# match: change one and change the other.
#
# Sizes are box units, the same as Pouring.cs (radius 0.4), so nothing needs scaling. +Y up; the bucket
# tips about Z, toward -X. Parts:
#   shell         the whole pail. Origin at the LIP (the top of the rim on the -X side), the spot it tips about and
#                 pours from, so the game only has to turn it there. The middle of the mouth is at x = 0.4.
#   shell_window  the same pail with a window through the wall in front (+Z) and behind (-Z)
#   window_pane   the clear pieces that fill those windows. Same origin as the shells.
#   handle, grip  the wire and the roller on it. Origin in the middle of the line between the two lugs, which runs along X
#                 here; they hang down along -Y, so turning them about X swings them. bucket.json has the hinge and the lugs' turn.
#   seed_top      the seed's surface, a low bumpy mound of radius 1; stretch X and Z by the inside radius at the fill's height
#   rim           three thin hoops that draw the pail's edges: the rim, the foot of its band, and the foot of the pail. Same origin as the shells
#   seed_body_N   the seed under it, for a see-through pail: radius 1 at the top, 1 high, origin at its foot. N is how much narrower
#                 it is down there, in twentieths; the game takes the nearest for each layer of seed
# No vertex colors: hologram.fs doesn't use them on models. One color per part, given when drawing.
import json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb

OUT = os.environ.get("BUCKET_OUT") or os.path.join(HERE, "..", "..", "resources", "bucket")

PX = 1 / 120                                # one pixel of the panel's bucket, in box units
RADIUS, HEIGHT = 48 * PX, 87 * PX           # RimHalf (also Pouring.BucketRadius), and the rim down to the foot
BAND = 9 * PX                               # BandHeight: the straight band round the rim
OUT_TOP, OUT_BOTTOM = 44 * PX, 36 * PX      # TopHalf and BottomHalf: the wall's outside just under the band, and at the foot
SIDES = 24
WALL = .02
PIVOT = -BAND - 8 * PX                      # the lugs' height, where the panel's handle starts
LUG_TURN = math.radians(35)                 # the lugs' line is turned this far from X, so the handle hangs in front and to the left
WINDOW = (-.63, -.585, -.33, -.285)         # the window's rows: foot, end of the lower corner, start of the upper corner, top
WINDOW_WIDE = 2                             # sides it reaches either way from the middle

# The wall's radius at a height below the mouth.
def outer(y): return OUT_BOTTOM + (OUT_TOP - OUT_BOTTOM) * (y + HEIGHT) / (HEIGHT - BAND)
def inner(y): return outer(y) - WALL
FLOOR = -HEIGHT + .025
IN_BOTTOM, IN_TOP = inner(FLOOR), inner(0)  # the inside's radius at its floor and at the mouth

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
    line = [(0, -HEIGHT), (OUT_BOTTOM - .02, -HEIGHT), (outer(-HEIGHT + .018), -HEIGHT + .018)]
    if windows: line += [(outer(y), y) for y in WINDOW]
    line += [(outer(-BAND), -BAND), (RADIUS - .006, -BAND), (RADIUS, -BAND + .006), (RADIUS, 0), (RADIUS - .016, 0), (IN_TOP, -.012)]
    if windows: line += [(inner(y), y) for y in reversed(WINDOW)]
    return line + [(IN_BOTTOM, FLOOR + .03), (IN_BOTTOM - .03, FLOOR), (0, FLOOR)]

# One lug: a small round boss on the wall where the wire goes in. way is +1 (front right) or -1 (behind left).
def lug(V, F, way):
    v, f, _ = turn([(0, .345), (.030, .345), (.030, .385), (.022, .398), (0, .398)], 10); o = len(V)
    c, s = math.cos(LUG_TURN), math.sin(LUG_TURN)
    V += [(x * s + way * y * c, PIVOT + z, way * y * s - x * c) for x, y, z in v]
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

# The wire: an arch hanging from the lugs, long enough to lie in front of the wall. And the roller around its lowest part.
REACH, DROP, WIRE = .392, .487, .012
def handle():
    path = [(-REACH * math.cos(t), -DROP * math.sin(t)) for t in (math.pi * k / 16 for k in range(17))]
    V, F, n = [], [], 6
    for i, (z, y) in enumerate(path):
        (z0, y0), (z1, y1) = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        long = math.hypot(z1 - z0, y1 - y0); dz, dy = (z1 - z0) / long, (y1 - y0) / long
        for k in range(n):
            a = 2 * math.pi * k / n; s, c = math.sin(a) * WIRE, math.cos(a) * WIRE
            V.append((z - c * dy, y + c * dz, -s))
    F = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(path) - 1) for k in range(n)]
    F += [tuple(range(n))[::-1], tuple((len(path) - 1) * n + k for k in range(n))]
    write("handle", V, F)
    v, f, _ = turn([(0, -.150), (.024, -.150), (.033, -.137), (.033, .137), (.024, .150), (0, .150)], 8)
    write("grip", [(y, -DROP + .006 + z, -x) for x, y, z in v], [q[::-1] for q in f])

# The seed: its bumpy surface, and the body under it.
def seed():
    bump = lambda k, r: .030 * math.sin(k * 2.4 + r * 9) + .022 * math.sin(k * 4.1 + r * 5)
    V, F, rows = turn([(0, -.05), (.97, -.05), (1, 0), (.88, .055), (.58, .125), (.27, .165), (0, .185)], 16)
    for row, r in zip(rows[3:6], (.88, .58, .27)):
        for k, i in enumerate(row): x, y, z = V[i]; V[i] = (x, y + bump(k, r) * (1.2 - r * .5), z)
    write("seed_top", V, F)
    for n in range(5):
        V, F, _ = turn([(0, 0), (1 - n / 20, 0), (1, 1), (0, 1)], 16)
        write(f"seed_body_{n}", V, F)

# The hoops that draw the pail's edges, like the lines of the panel's bucket.
def rim():
    V, F = [], []
    for r, y in ((RADIUS - .004, -.004), (RADIUS - .002, -BAND), (OUT_BOTTOM, -HEIGHT + .010)):
        o = len(V)
        for k in range(SIDES):
            a = 2 * math.pi * k / SIDES
            for dr, dy in ((.008, 0), (-.005, .008), (-.005, -.008)): V.append(((r + dr) * math.cos(a), y + dy, (r + dr) * math.sin(a)))
        F += [tuple(o + i for i in (k * 3 + j, k * 3 + (j + 1) % 3, (k + 1) % SIDES * 3 + (j + 1) % 3, (k + 1) % SIDES * 3 + j)) for k in range(SIDES) for j in range(3)]
    write("rim", V, F, (RADIUS, 0, 0))

os.makedirs(OUT, exist_ok=True)
shells(); rim(); handle(); seed()
# The spots the game needs, from the lip: the handle's hinge, how far the lugs are turned (radians), the pail's height, the middle of the mouth, the inside's floor and radii.
with open(os.path.join(OUT, "bucket.json"), "w", newline="\n") as f:
    json.dump(dict(Hinge=[RADIUS, round(PIVOT, 4), 0], LugTurn=round(LUG_TURN, 4), Height=HEIGHT, Mouth=[RADIUS, 0, 0], FloorY=round(FLOOR, 4), InsideBottom=round(IN_BOTTOM, 4), InsideTop=round(IN_TOP, 4)), f, indent=1)
