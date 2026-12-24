# Checks the pour bucket's models in resources/bucket and ends in MODELS OK or MODELS BAD (n).
# Run: py tools/blender/check_bucket.py            also rebuilds them with Blender in a temp folder and compares
#      py tools/blender/check_bucket.py --quick    only looks at the files
# Another folder can be given as well, to check a copy. Blender is the newest one installed, or the BLENDER variable.
# The checks on any model are shared: ../claude/kit/models beside this repo (README there). Here: what makes the bucket.
import collections, json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "claude", "kit", "models"))
from model_check import ModelCheck, read_glb

FOLDER = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", "..", "resources", "bucket"))
LOOKS = dict(whole=["shell", "rim", "handle", "grip", "seed_top", "seed_body_0"],
             window=["shell_window", "window_pane", "handle", "grip", "seed_top", "seed_body_0"])
FILLINGS = [f"seed_body_{n}" for n in range(5)]    # one per taper; a layer of seed uses one of them
MOST = 1600    # triangles in one whole bucket

# Splits a model into its separate closed pieces and notes holes and pieces turned inside out. Gives its corners.
def solid(name):
    found, triangles = read_glb(os.path.join(FOLDER, name + ".glb")); P = found["POSITION"]
    edges = collections.Counter(e for a, b, c in triangles for e in ((a, b), (b, c), (c, a)))
    if any(n != 1 or edges[b, a] != 1 for (a, b), n in edges.items()): check.bad(f"{name}: not watertight")
    piece = list(range(len(P)))
    def root(k):
        while piece[k] != k: k = piece[k]
        return k
    for a, b, c in triangles: piece[root(b)] = root(a); piece[root(c)] = root(a)
    volume = collections.Counter()
    for t in triangles:
        a, b, c = (P[k] for k in t)
        volume[root(t[0])] += a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])
    if any(v <= 0 for v in volume.values()): check.bad(f"{name}: a piece is inside out")
    return P

check = ModelCheck(FOLDER)
parts = sorted({p for look in LOOKS.values() for p in look} | set(FILLINGS)); count = {}
for part in parts:
    before = len(check.problems); count[part] = check.model(part, needs=()); print(f"{part}: {count[part]} triangles")
    if len(check.problems) == before: solid(part)
for look, used in LOOKS.items():
    total = sum(count[p] for p in used); print(f"bucket ({look}): {total} triangles"); check.budget(f"bucket ({look})", total, MOST)

# The lip must sit on the origin at the game's radius and height, or the pour would land somewhere else
if not check.problems:
    with open(os.path.join(HERE, "..", "..", "Pouring.cs"), encoding="utf-8") as f:
        radius = float(re.search(r"BucketRadius = ([\d.]+)f", f.read()).group(1))
    with open(os.path.join(FOLDER, "bucket.json")) as f: spots = json.load(f)
    height = spots["Height"]
    for part in ("shell", "shell_window"):
        P = solid(part); top = max(p[1] for p in P); lip = min((p for p in P if p[1] > top - 1e-5), key=lambda p: p[0])
        if any(abs(q) > 1e-4 for q in lip): check.bad(f"{part}: the lip is at {lip}, not on the origin")
        if abs(min(p[1] for p in P) + height) > 1e-4: check.bad(f"{part}: not {height} high")
        if abs(max(p[0] for p in P if p[1] > top - 1e-5) - 2 * radius) > 1e-4: check.bad(f"{part}: the rim's radius isn't {radius}")
    if abs(spots["Mouth"][0] - radius) > 1e-6: check.bad("bucket.json: the mouth isn't over the middle")
if "--quick" not in sys.argv: check.matches(os.path.join(HERE, "make_bucket.py"), "BUCKET_OUT")
check.finish()
