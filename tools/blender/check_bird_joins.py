# Checks how a storybook bird's parts fit together: beak and tail joined to the body, folded wing not swallowed, eyeball
# showing, eyelid near the color of the skin around it, no stray slivers of a marking. check_birds.py runs it.
# Needs Blender (ray tests): blender -b --factory-startup --python tools/blender/check_bird_joins.py -- [folder] [--broken]
#   folder    where the models are (resources/birds if left out)
#   --broken  breaks a good bird on purpose, once per check, and says whether that check notices; run it after changing a check
# Prints "BAD ..." for every problem and ends in JOINS OK or JOINS BAD (n). Only the standing pose is checked.
import glob, json, math, os, re, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import read_glb

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FOLDER = next((a for a in ARGS if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "birds"))
COLORS = os.path.join(HERE, "..", "..", "BirdSculpt.cs")

# The limits, between what good birds and broken ones measured on 2026-12-24 (good / broken)
JOINED = .90            # share of the beak's and tail's first ring inside the body (1.00 / 0.53 to 0.59)
WING_SHOWS = .48        # share of the folded wing not covered by the body, over 24 views (0.57 to 0.58 / 0.37)
EYE_SHOWS = (.10, .40)  # share of the eyeball outside the skin (0.19 to 0.22 / 0)
LID_OFF = 90            # distance between the eyelid's color and the skin's around the eye, 0 to 441 (1 to 66 / 123)
SLIVER = .0018          # area of the smallest marking of its own on a body or tail (0.0026, the dove's dash, and up / 0.0009)
BEAK_RING, TAIL_RING = 32, 40    # corners in the first ring of a beak and a tail (make_storybook_birds.py)

def load(name): return read_glb(os.path.join(FOLDER, name + ".glb"))

def inside(skin, point):    # an odd number of crossings on the way out
    way = Vector((.123, .456, .881)).normalized(); at = Vector(point); crossed = 0
    while crossed < 50:
        hit = skin.ray_cast(at, way)[0]
        if hit is None: break
        crossed += 1; at = hit + way * 1e-5
    return crossed % 2 == 1

# The areas of a marking's separate pieces, smallest first. Only whole triangles inside the marking count.
def pieces(found, triangles):
    P = [Vector(p) for p in found["POSITION"]]; marked = [c[0] > 127 for c in found["COLOR_0"]]; home = list(range(len(P)))
    def root(k):
        while home[k] != k: home[k] = home[home[k]]; k = home[k]
        return k
    on = [t for t in triangles if all(marked[k] for k in t)]; area = {}
    for a, b, c in on: home[root(b)] = root(a); home[root(c)] = root(a)
    for a, b, c in on: area[root(a)] = area.get(root(a), 0) + (P[b] - P[a]).cross(P[c] - P[a]).length / 2
    return sorted(area.values())

# Every storybook look's name, model and colors, read from BirdSculpt.cs
def looks():
    with open(COLORS, encoding="utf-8") as f: code = f.read()
    for name, model, rest in re.findall(r'BirdSculpt (\w+) = new\("(\w+)",(.*?);', code, re.S):
        yield name, model, {k.lower(): tuple(map(int, v.split(","))) for k, v in re.findall(r"(\w+)\s*[:=]\s*Rgb\(([^)]*)\)", rest)}

# How far a look's eyelid is from the average color of the skin just around the eye
def lid_off(found, spots, colors):
    def mix(a, b, t): return tuple(p + (q - p) * t for p, q in zip(a, b))
    around = []
    for p, mask, zone in zip(found["POSITION"], found["COLOR_0"], found["TEXCOORD_0"]):
        if p[0] <= 0 or not 1 < math.dist(p, spots["Eye"]) / spots["EyeSize"] < 1.7: continue
        c = mix(colors["main"], colors["pale"], mask[1] / 255); c = mix(c, colors.get("cap", colors["main"]), zone[0]); c = mix(c, colors.get("vent", colors["pale"]), zone[1])
        around.append(colors["mark"] if mask[0] > 127 else c)
    return math.dist(colors.get("lid", colors["main"]), [sum(c[k] for c in around) / len(around) for k in range(3)])

# The problems of one model. moved: how to break a part on purpose, by its name (a function on a point)
def problems(bird, moved={}):
    found = []; parts = {}; marks = {}
    for part in ("torso", "beak", "tail", "wing_folded"):
        a, triangles = load(f"{bird}_{part}"); P = [Vector(moved[part](p) if part in moved else p) for p in a["POSITION"]]
        parts[part] = P, BVHTree.FromPolygons(P, triangles); marks[part] = a, triangles
    torso = parts["torso"][1]

    for part, ring in (("beak", BEAK_RING), ("tail", TAIL_RING)):
        joined = sum(inside(torso, p) for p in parts[part][0][:ring]) / ring
        if joined < JOINED: found.append(f"{bird}: the {part} sticks out of the body where it starts (only {joined:.0%} of its first ring is inside)")

    shows = reaches = 0; wing = parts["wing_folded"][1]
    for up in (0, .5):
        for turn in range(12):
            a = turn * math.pi / 6; view = Vector((math.sin(a) * math.cos(up), math.sin(up), math.cos(a) * math.cos(up)))
            right = view.cross(Vector((0, 1, 0))).normalized(); above = right.cross(view)
            for i in range(60):
                for k in range(60):
                    eye = view * 6 + right * ((i + .5) / 60 - .5) * 4.4 + above * ((k + .5) / 60 - .5) * 3.4 + Vector((0, .2, -.6))
                    far = wing.ray_cast(eye, -view)[3]
                    if far is None: continue
                    reaches += 1; body = torso.ray_cast(eye, -view)[3]; shows += body is None or far < body
    if shows < WING_SHOWS * reaches: found.append(f"{bird}: the body swallows the folded wing (only {shows / reaches:.0%} of it shows)")

    with open(os.path.join(FOLDER, bird + ".json")) as f: spots = json.load(f)
    at = Vector(moved["eye"](spots["Eye"]) if "eye" in moved else spots["Eye"]); ball = load("ball")[0]["POSITION"]
    out = sum(not inside(torso, at + Vector(p) * spots["EyeSize"]) for p in ball) / len(ball)
    if not EYE_SHOWS[0] <= out <= EYE_SHOWS[1]: found.append(f"{bird}: {out:.0%} of the eyeball shows, it should be {EYE_SHOWS[0]:.0%} to {EYE_SHOWS[1]:.0%}")

    # Not on wings: their bars and feather edges are many small pieces on purpose
    for part in ("torso", "tail"):
        area = pieces(*marks[part]); stray = [a for a in area if a < SLIVER]
        if stray: found.append(f"{bird}_{part}: {len(stray)} stray slivers of its marking (the smallest {stray[0]:.4f})")
    numbers = f"wing shows {shows / reaches:.2f}, eye shows {out:.2f}, smallest markings " + ", ".join(f"{p} {a[0]:.4f}" for p in ("torso", "tail") if (a := pieces(*marks[p])))
    return found, numbers

def lid_problems(colors_of=lambda name, colors: colors):
    found = []
    for name, model, colors in looks():
        with open(os.path.join(FOLDER, model + ".json")) as f: spots = json.load(f)
        off = lid_off(load(model + "_torso")[0], spots, colors_of(name, colors))
        if off > LID_OFF: found.append(f"{name}: its eyelid is far from the color around the eye ({off:.0f}, over {LID_OFF}); set Lid in BirdSculpt.cs")
    return found

if "--broken" in ARGS:
    def shift(x, y, z): return lambda p: (p[0] + x, p[1] + y, p[2] + z)
    missed = 0
    for what, moved, word in (("beak 0.12 forward", {"beak": shift(0, 0, .12)}, "the beak"), ("tail 0.25 back", {"tail": shift(0, 0, -.25)}, "the tail"),
                              ("wing 14% closer in", {"wing_folded": lambda p: (p[0] * .86, p[1] * .86, p[2])}, "swallows"), ("eye 0.06 inward", {"eye": shift(-.06, 0, 0)}, "eyeball")):
        noticed = any(word in p for p in problems("cardinal", moved)[0]); missed += not noticed; print("noticed" if noticed else "MISSED", what)
    # a pale face with the lid left blue, and one marking triangle on its own
    noticed = any("Gildfinch" in p for p in lid_problems(lambda name, c: {**c, "lid": (54, 84, 196)} if name == "Gildfinch" else c)); missed += not noticed; print("noticed" if noticed else "MISSED", "blue eyelid on a yellow face")
    a, triangles = load("greenjay_tail"); a["COLOR_0"] = [(0, 0, 0, 0)] * len(a["COLOR_0"])
    for k in triangles[len(triangles) // 2]: a["COLOR_0"][k] = (255, 0, 0, 0)
    noticed = 0 < pieces(a, triangles)[0] < SLIVER; missed += not noticed; print("noticed" if noticed else "MISSED", "one stray triangle of a marking")
    print("CHECKS WORK" if not missed else f"CHECKS MISS ({missed})"); sys.exit(1 if missed else 0)

bad = []
for file in sorted(glob.glob(os.path.join(FOLDER, "*.json"))):
    bird = os.path.splitext(os.path.basename(file))[0]; found, numbers = problems(bird); bad += found; print(f"{bird}: {numbers}")
bad += lid_problems()
for problem in bad: print("BAD", problem)
print("JOINS OK" if not bad else f"JOINS BAD ({len(bad)})")
sys.exit(1 if bad else 0)
