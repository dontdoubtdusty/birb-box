# Makes the hawk whose shadow crosses the garden, into resources/hawk/hawk.glb. Only its shadow is ever seen (HawkSilhouette.cs),
# so it is a plain shape: outline first, just enough thickness for the outline to change as it banks.
# Run: blender -b --factory-startup --python tools/blender/make_hawk.py       (Blender 5.3, a few seconds)
# The same script always gives the same bytes. The .glb writer is shared: ../claude/kit/models beside this repo.
# Shape from photos of soaring red-tailed hawks (../birb-references/hawk-shadow): broad wings with a bulging back edge, the
# wrist pushed forward, five spread finger feathers at each tip, a short wide tail fan.
# Sizes are shares of the wingspan: the wings reach from x -0.5 to 0.5, the hawk flies toward +z, up is +y.
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from glb_writer import write_glb
OUT = os.path.join(HERE, "..", "..", "resources", "hawk")
THICK = .008
points, faces = [], []

# How high a wing is this far out: raised a little toward the tips, as a soaring hawk holds them.
def lift(x): return .10 * abs(x) ** 1.3

# A flat closed plate from pairs of front and back points along it.
def plate(rows):
    first = len(points)
    for (fx, fz), (bx, bz) in rows:
        for x, z in ((fx, fz), (bx, bz)):
            points.extend([(x, lift(x) + THICK, z), (x, lift(x) - THICK, z)])
    for i in range(len(rows) - 1):
        a, b = first + i * 4, first + i * 4 + 4
        faces.extend([(a, b, b + 2, a + 2), (a + 1, a + 3, b + 3, b + 1), (a, a + 1, b + 1, b), (a + 2, b + 2, b + 3, a + 3)])
    a, b = first, first + (len(rows) - 1) * 4
    faces.extend([(a, a + 2, a + 3, a + 1), (b, b + 1, b + 3, b + 2)])

# One feather: from its root, this long, pointing this many degrees out from straight ahead, wide in the middle, narrow at the tip.
def feather(side, root, angle, length, width):
    a = math.radians(angle); dx, dz = math.sin(a), math.cos(a)
    rows = []
    for along, wide in ((0, 1), (.45, 1), (.8, .8), (.95, .45), (1, .12)):
        x, z = root[0] + dx * length * along, root[1] + dz * length * along
        rows.append(((side * (x - dz * width * wide / 2), z + dx * width * wide / 2), (side * (x + dz * width * wide / 2), z - dx * width * wide / 2)))
    plate(rows)

# The arm and hand of a wing: how far out, its front edge, its back edge
WING = [(.0, .085, -.085), (.05, .088, -.095), (.10, .100, -.108), (.16, .118, -.112), (.22, .130, -.104), (.27, .130, -.088), (.32, .118, -.066), (.36, .098, -.040), (.385, .076, -.016)]
# The spread finger feathers: root out and forward, direction, length
FINGERS = [((.335, .092), 72, .140), ((.340, .070), 84, .160), ((.340, .046), 95, .160), ((.335, .022), 106, .148), ((.325, -.002), 117, .128)]
for side in (-1, 1):
    plate([((side * x, front), (side * x, back)) for x, front, back in WING])
    for root, angle, length in FINGERS: feather(side, root, angle, length, .027)

# The tail: a short fan
plate([((x, -.10), (x * 2.35, -.262 + 1.6 * x * x)) for x in (-.034, -.024, -.012, 0, .012, .024, .034)])

# The body: rings from beak to tail root (how far along, half as wide)
BODY = [(.205, .004), (.196, .016), (.182, .025), (.162, .030), (.140, .031), (.115, .034), (.070, .041), (.010, .045), (-.050, .041), (-.105, .032), (-.150, .020)]
AROUND = 12; first = len(points)
for z, r in BODY:
    for k in range(AROUND):
        a = k / AROUND * math.tau; points.append((math.cos(a) * r, math.sin(a) * r * .9, z))
for i in range(len(BODY) - 1):
    for k in range(AROUND):
        a, b = first + i * AROUND + k, first + i * AROUND + (k + 1) % AROUND
        faces.append((a, b, b + AROUND, a + AROUND))
faces.append(tuple(first + k for k in range(AROUND))); faces.append(tuple(first + (len(BODY) - 1) * AROUND + k for k in reversed(range(AROUND))))

os.makedirs(OUT, exist_ok=True)
low, high = write_glb(os.path.join(OUT, "hawk.glb"), "hawk", points, faces, generator="make_hawk.py")
print("HAWK", len(points), "corners, wingspan", round(high[0] - low[0], 3), "length", round(high[2] - low[2], 3))
