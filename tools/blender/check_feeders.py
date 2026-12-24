# Checks the feeders' models in resources/feeders and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_feeders.py            also rebuilds them with Blender in a temp folder and compares
#      py tools/blender/check_feeders.py --quick    only looks at the files
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: the sizes birds and seed go by (Feeders.cs, FeederModel.cs).
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, read_glb

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "feeders"))
MOST = 6000    # triangles in one model
check = ModelCheck(FOLDER)
def corners(name): return read_glb(os.path.join(FOLDER, name + ".glb"))[0]["POSITION"]
def near(name, what, is_, should, slack=.006):
    if abs(is_ - should) > slack: check.bad(f"{name}: {what} is {is_:.3f}, not {should:.3f}")
for name in ("tray", "tray_seed", "tube_drop", "tube_arch", "tube_petal", "tube_seed", "tube_glass"):
    before = len(check.problems); count = check.model(name, needs=("COLOR_0", "TEXCOORD_0"))
    if len(check.problems) > before: continue
    P = corners(name); print(f"{name}: {count} triangles, {min(p[1] for p in P):.2f} to {max(p[1] for p in P):.2f} high"); check.budget(name, count, MOST)
    if name == "tray":
        near(name, "the floor a bird stands on", max(p[1] for p in P if max(abs(p[0]), abs(p[2])) < .28), .21)
        near(name, "the rim", max(p[1] for p in P), .245)
    elif name in ("tube_drop", "tube_arch", "tube_petal"):
        near(name, "the rod's top", max(p[1] for p in P if .2 < abs(p[0]) < .285), .608)
        near(name, "the rod's end", max(p[0] for p in P), .3)
    elif name != "tray_seed": near(name, "its radius", max(abs(p[0]) for p in P), 1)
if "--quick" not in sys.argv: check.matches(os.path.join(HERE, "make_feeders.py"), "FEEDERS_OUT")
check.finish()
