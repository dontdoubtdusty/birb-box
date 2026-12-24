# Checks the hand's models in resources/hands and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_hands.py            also rebuilds them with Blender in a temp folder and compares
#      py tools/blender/check_hands.py --quick    only looks at the files
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: what HandModel.cs reads.
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, read_glb

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "hands"))
check = ModelCheck(FOLDER)
for name, most in (("hand", 20000), ("nails", 1500)):
    before = len(check.problems); count = check.model(name, needs=("COLOR_0", "TEXCOORD_0"))
    if len(check.problems) > before: continue
    print(f"{name}: {count} triangles"); check.budget(name, count, most)
    marks = read_glb(os.path.join(FOLDER, name + ".glb"))[0]
    if len(marks["POSITION"]) > 65535: check.bad(f"{name}: more corners than the game can bend")
    spots = [t[1] for t in marks["TEXCOORD_0"]]
    if not (min(spots) < .3 and max(spots) > .6): check.bad(f"{name}: the vitiligo pattern is missing ({min(spots):.2f} to {max(spots):.2f})")
fingers = json.load(open(os.path.join(FOLDER, "hand.json")))["fingers"]
if len(fingers) != 5 or any(len(f["joints"]) != 4 for f in fingers): check.bad("hand.json: not five fingers of four joints")
if "--quick" not in sys.argv: check.matches(os.path.join(HERE, "make_hands.py"), "HANDS_OUT")
check.finish()
