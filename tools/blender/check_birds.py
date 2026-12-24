# Checks the storybook birds' models in resources/birds and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_birds.py            also rebuilds them with Blender in a temp folder and compares (about 5 s)
#                                                 and checks how the parts fit together (check_bird_joins.py, about 3 s)
#      py tools/blender/check_birds.py --quick    only looks at the files
# Another folder can be given as well, to check a copy. Blender is the newest one installed, or the BLENDER variable.
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: what makes a whole bird.
import glob, json, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, find_blender

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "birds"))
BUDGET = 36000         # triangles in one standing bird
SHARED = ["ball", "leg", "wing_open"]; PARTS = ["torso", "beak", "wing_folded", "tail"]
SPOTS = dict(Eye=list, EyeOut=list, EyeSize=float, EyeRing=bool, Neck=list, Shoulder=list)

check = ModelCheck(FOLDER)
shared = {name: check.model(name) for name in SHARED}
birds = sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(os.path.join(FOLDER, "*.json")))
if not birds: check.bad("no birds found")
for bird in birds:
    with open(os.path.join(FOLDER, bird + ".json")) as f: spots = json.load(f)
    for key, kind in SPOTS.items():
        if not isinstance(spots.get(key), kind) or kind is list and len(spots[key]) != 3: check.bad(f"{bird}.json: {key} is missing or wrong")
    count = {part: check.model(f"{bird}_{part}") for part in PARTS}
    if os.path.exists(os.path.join(FOLDER, bird + "_wing_open.glb")): check.model(bird + "_wing_open")
    # two wings, two legs, and for each eye a ball, a glint and maybe a ring
    total = count["torso"] + count["beak"] + count["tail"] + 2 * (count["wing_folded"] + shared["leg"] + shared["ball"] * (3 if spots.get("EyeRing") else 2))
    print(f"{bird}: {total} triangles standing")
    check.budget(bird, total, BUDGET)

# Joins, folded wing, eyes, eyelids and stray slivers need Blender's ray tests, so they run inside it.
def check_joins():
    blender = find_blender()
    if not blender: check.bad("Blender not found, so how the parts fit together was not checked"); return
    run = subprocess.run([blender, "-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(HERE, "check_bird_joins.py"), "--", os.path.abspath(FOLDER)],
                         capture_output=True, text=True, errors="replace")
    if "JOINS " not in run.stdout: check.bad("check_bird_joins.py failed:\n" + (run.stdout + run.stderr)[-1500:]); return
    for line in run.stdout.splitlines():
        if line.startswith("BAD "): check.bad(line[4:])

if "--quick" not in sys.argv:
    check_joins()
    check.matches(os.path.join(HERE, "make_storybook_birds.py"), "BIRDS_OUT")
check.finish()
