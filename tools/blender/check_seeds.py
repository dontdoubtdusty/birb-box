# Checks the seed grains' models in resources/seeds and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_seeds.py            also rebuilds them with Blender in a temp folder and compares
#      py tools/blender/check_seeds.py --quick    only looks at the files
# Another folder can be given as well, to check a copy. Blender is the newest one installed, or the BLENDER variable.
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: what makes a grain.
import collections, glob, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, read_glb

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "seeds"))
LEAST, MOST = 40, 150    # triangles in one grain
KINDS = ["corn", "millet", "thistle", "bluebarley", "wild", "sunflower_black", "sunflower_striped"]

# Notes a problem if a model has a hole or a flipped triangle, is off its middle, doesn't fit its box, or has black paint.
# Gives the share of the box it takes up.
def shape(check, name):
    found, triangles = read_glb(os.path.join(FOLDER, name + ".glb")); P = found["POSITION"]
    edges = collections.Counter(e for a, b, c in triangles for e in ((a, b), (b, c), (c, a)))
    if any(n != 1 or edges[b, a] != 1 for (a, b), n in edges.items()): check.bad(f"{name}: not watertight")
    volume = sum(a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])
                 for a, b, c in ([P[k] for k in t] for t in triangles)) / 6
    if volume <= 0: check.bad(f"{name}: inside out")
    low, high = ([f(p[k] for p in P) for k in range(3)] for f in (min, max))
    if any(abs(a + b) > .001 for a, b in zip(low, high)): check.bad(f"{name}: not centered")
    if max(high) > .5001 or max(high) < .4999 or min(high) < .25: check.bad(f"{name}: does not fill its box")
    if any(min(c[:3]) < 1 for c in found["COLOR_0"]): check.bad(f"{name}: black vertex colors (grain.vs reads those as none)")
    return volume

check = ModelCheck(FOLDER)
names = sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(os.path.join(FOLDER, "*.glb")))
for kind in KINDS:
    if not any(n.startswith(kind) for n in names): check.bad(f"no model for {kind}")
for name in names:
    before = len(check.problems); count = check.model(name, needs=("COLOR_0",))
    if len(check.problems) > before: continue
    print(f"{name}: {count} triangles, fills {shape(check, name):.0%} of its box")
    check.budget(name, count, MOST)
    if count < LEAST: check.bad(f"{name}: only {count} triangles")
if "--quick" not in sys.argv: check.matches(os.path.join(HERE, "make_seeds.py"), "SEEDS_OUT")
check.finish()
