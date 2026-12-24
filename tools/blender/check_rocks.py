# Checks the garden rocks' models and height maps in resources/rocks and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_rocks.py            also rebuilds them with Blender in a temp folder and compares
#      py tools/blender/check_rocks.py --quick    only looks at the files
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: what makes a rock.
import glob, json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, read_glb

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "rocks"))
MOST = 11000    # triangles in one rock
check = ModelCheck(FOLDER)
names = sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(os.path.join(FOLDER, "*.glb")))
with open(os.path.join(FOLDER, "rocks.json")) as f: maps = json.load(f)
if sorted(maps["heights"]) != names: check.bad("rocks.json and the models don't name the same rocks")
for name in names:
    before = len(check.problems); count = check.model(name, needs=("COLOR_0",))
    if len(check.problems) > before or name not in maps["heights"]: continue
    P = read_glb(os.path.join(FOLDER, name + ".glb"))[0]["POSITION"]; heights = maps["heights"][name]; n = maps["cells"]
    wide = max(math.hypot(p[0], p[2]) for p in P if p[1] > 0); top = max(p[1] for p in P); low = min(p[1] for p in P)
    print(f"{name}: {count} triangles, {top:.2f} high, map {max(heights) / 1000:.2f}")
    check.budget(name, count, MOST)
    if not .98 < wide < 1.02: check.bad(f"{name}: its footprint is {wide:.2f}, not 1")
    if low > -.1: check.bad(f"{name}: does not reach into the ground")
    if len(heights) != n * n: check.bad(f"{name}: its height map has {len(heights)} corners, not {n * n}")
    if not -.002 < top - max(heights) / 1000 < .04: check.bad(f"{name}: its height map misses the top")
if "--quick" not in sys.argv: check.matches(os.path.join(HERE, "make_rocks.py"), "ROCKS_OUT")
check.finish()
