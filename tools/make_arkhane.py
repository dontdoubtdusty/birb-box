# Makes Arkhane, the game's own font, which lives in Birb Engine: ../birb-engine/fonts/arkhane.png (every character,
# capitals 96 px tall, white with alpha) and arkhane.txt (where each one sits, then the spacing of each letter pair).
# The engine's Arkhane.cs draws with them; rebuild the game after running this. Run:
#   py tools/make_arkhane.py            (needs Pillow and numpy; add a folder to write there instead)
# The shapes come from the specimen's outlines (claude/arkhane.svg, traced from claude/arkhane.jpg by tools/Vectorize).
# On top of those, from the font pass (5.69.0, claude/decisions.md):
#   - every small letter is one height (XH); the specimen has two
#   - l, n, r, t and y are drawn here as real small letters; the specimen repeats the capitals
#   - numbers get the capitals' height and thickness, and ! ? # % & / ' " the capitals' height
#   - Q's tail stays clear of its diamond
#   - each letter pair gets its own spacing, measured from the shapes
# Sizes here are atlas pixels: a capital is 96 tall, heights count up from the baseline.
import re, sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, '..', 'birb-engine', 'fonts')
CAP = 96
XH = 78                 # height of the small letters
GAP = 12                # the gap Arkhane.cs puts between letters before the pair spacing (its LetterGap)
EVEN = 27               # the average gap every pair is moved toward
Z = 6                   # shapes are worked on this many times bigger
LEFT, BASE, WIDE, HIGH = 30, 140, 170, 190      # the work canvas: a letter's left edge, the baseline, the canvas size

# The specimen's rows, left to right (row 0 is the title; row 6 starts with a stray bracket).
ROWS = [None, "ABCDEFGHIJKLM", "NOPQRSTUVWXYZ", "abcdefghijklm", "nopqrstuvwxyz", "0123456789",
        "(!\"#$%&'()*+,-./:;", "<=>?@[\\]^_`{|}~"]


# ---------------- READING THE SPECIMEN ----------------

# The outlines as closed loops of points (curves cut into 8 straight pieces).
def read_loops():
    path = re.search(r'<path[^>]* d="([^"]+)"', open(os.path.join(ROOT, 'claude', 'arkhane.svg')).read()).group(1)
    loops, cur = [], None
    for cmd, nums in re.findall(r'([MLCZ])([^MLCZ]*)', path):
        n = [float(v) for v in re.split(r'[ ,]+', nums.strip()) if v]
        if cmd == 'M': cur = [(n[0], n[1])]
        elif cmd == 'L': cur.append((n[0], n[1]))
        elif cmd == 'C':
            p = [cur[-1], (n[0], n[1]), (n[2], n[3]), (n[4], n[5])]
            for i in range(1, 9):
                t = i / 8; u = 1 - t
                cur.append(tuple(u**3 * p[0][k] + 3*u*u*t * p[1][k] + 3*u*t*t * p[2][k] + t**3 * p[3][k] for k in (0, 1)))
        else: loops.append(cur)
    return loops

def lo(loops, axis): return min(p[axis] for l in loops for p in l)
def hi(loops, axis): return max(p[axis] for l in loops for p in l)

# Each character's loops and the baseline of its row.
def read_specimen():
    rows, bottom = [], -1e9
    for l in sorted(read_loops(), key=lambda l: lo([l], 1)):
        if lo([l], 1) > bottom: rows.append([])
        rows[-1].append(l); bottom = max(bottom, hi([l], 1))
    shapes, baseline = {}, {}
    for r in range(1, len(ROWS)):
        cells = []
        for l in sorted(rows[r], key=lambda l: lo([l], 0)):
            if cells and lo([l], 0) <= hi(cells[-1], 0) + 1: cells[-1].append(l)
            else: cells.append([l])
        if r == 6: cells[2] += cells.pop(3)        # the double quote is two ticks
        assert len(cells) == len(ROWS[r]), f"row {r}: {len(cells)} shapes, expected {len(ROWS[r])}"
        row = list(zip(ROWS[r], cells))[1 if r == 6 else 0:]
        feet = {3: "abcdefhiklm", 4: "nortuvwxz", 6: ".", 7: "?"}.get(r, ROWS[r])
        bottoms = sorted(hi(c, 1) for ch, c in row if ch in feet)
        for ch, c in row: shapes[ch] = c; baseline[ch] = bottoms[len(bottoms) // 2]
    return shapes, baseline


# ---------------- WORKING ON SHAPES ----------------

def crisp(m): return m.point(lambda v: 255 if v > 127 else 0)

def union(a, b): return ImageChops.lighter(a, b)

# One character as a picture on the work canvas (overlapping loops cut holes).
def picture(loops, baseline, scale):
    x0, m = lo(loops, 0), Image.new('1', (WIDE * Z, HIGH * Z), 0)
    for l in loops:
        one = Image.new('1', m.size, 0)
        ImageDraw.Draw(one).polygon([((LEFT + (x - x0) * scale) * Z, (BASE + (y - baseline) * scale) * Z) for x, y in l], fill=1)
        m = ImageChops.logical_xor(m, one)
    return m.convert('L')

# Makes strokes thicker (or thinner, below 0) by this much.
def fatten(m, px):
    for _ in range(int(round(abs(px) * Z / 2))):
        m = m.filter(ImageFilter.MaxFilter(3) if px > 0 else ImageFilter.MinFilter(3))
    return m

# Rounds corners a little, as in the specimen.
def soften(m, r): return crisp(m.filter(ImageFilter.GaussianBlur(r * Z)))

# Bigger or smaller, keeping the left edge and the baseline.
def resize(m, f):
    return crisp(m.transform(m.size, Image.AFFINE, (1/f, 0, LEFT*Z*(1 - 1/f), 0, 1/f, BASE*Z*(1 - 1/f)), Image.BICUBIC))

def move(m, dx): return m.transform(m.size, Image.AFFINE, (1, 0, -dx * Z, 0, 1, 0))

def to_left(m): return move(m, LEFT - m.getbbox()[0] / Z)

# Straight strokes through the given points, with square ends and corners eased.
def strokes(lines, width=12.4):
    m = Image.new('L', (WIDE * Z, HIGH * Z), 0); d = ImageDraw.Draw(m)
    for points in lines:
        p = np.array(points, float); one, other = [], []
        for i in range(len(p)):
            a = p[i] - p[i-1] if i else p[1] - p[0]
            b = p[i+1] - p[i] if i < len(p) - 1 else a
            a = a / np.hypot(*a); b = b / np.hypot(*b)
            na, nb = np.array([-a[1], a[0]]), np.array([-b[1], b[0]])
            side = na + nb; side = side / np.dot(side, na) * width / 2      # both sides meet in the corner's middle
            one.append(p[i] + side); other.append(p[i] - side)
        d.polygon([((LEFT + x) * Z, (BASE - y) * Z) for x, y in one + other[::-1]], fill=255)
    return to_left(soften(m, 1.8))


# ---------------- THE FONT ----------------

def make_font():
    shapes, baseline = read_specimen()
    tall = sorted(hi(shapes[c], 1) - lo(shapes[c], 1) for c in "BCDEHKLMN")
    font = {c: picture(shapes[c], baseline[c], CAP / tall[4]) for c in shapes}

    # One height for the small letters: n to z are taller than a to m, so they shrink and get their thickness back
    f = XH / 85
    for c in "nopqrstuvwxyz": font[c] = fatten(resize(font[c], f), 12.2 * (1 - f) + 0.2)
    for c in "0123456789": font[c] = fatten(resize(font[c], 0.97), -1)
    for c in "!?#%&/'\"": font[c] = resize(font[c], 1.08)
    font['Q'] = soften(union(font['O'], move(strokes([[(37, 27), (62, 2)]], 13), 34)), 1.2)

    # The small letters the specimen lacks
    font['n'] = strokes([[(6, 0), (6, XH)], [(6, 60), (25, XH - 6.5), (43, XH - 23), (43, 0)]])
    font['r'] = strokes([[(6, 0), (6, XH)], [(6, 46), (25, XH - 6.2), (41, XH - 6.2)]])
    font['t'] = strokes([[(17, 98), (17, 15), (26, 6.2), (39, 6.2)], [(0, XH - 6.2), (38, XH - 6.2)]])
    font['l'] = strokes([[(6, 106), (6, 15), (15, 6.2), (25, 6.2)]])
    font['y'] = strokes([[(6, XH), (6, 31), (43, 9)], [(43, XH), (43, -8), (29, -20.5), (13, -20.5)]])
    return font


# ---------------- WRITING IT ----------------

# How much closer (below 0) or further apart each pair sits than GAP, so every pair looks evenly spaced.
def pair_spacing(cells):
    ABOVE = 118
    def edge(c, right):        # the empty space beside the shape, at each height from ABOVE down
        ink, top = cells[c]; space = np.full(150, 99.0)
        for i in range(150):
            r = int(round(i - ABOVE - top))
            if 0 <= r < ink.shape[0]:
                x = np.nonzero(ink[r])[0]
                if len(x): space[i] = (ink.shape[1] - 1 - x[-1] if right else x[0]) - 1
        return space
    after, before = {c: edge(c, True) for c in cells}, {c: edge(c, False) for c in cells}
    near = {c: np.min([np.roll(after[c], s) for s in range(-7, 8)], axis=0) for c in cells}
    band = slice(ABOVE - 76, ABOVE - 8)
    kerned = [c for c in cells if c.isalnum() or c in "'\".,"]
    for a in kerned:
        for b in kerned:
            if a.isdigit() and b.isdigit(): continue       # numbers keep their places when they change
            average = (np.minimum(after[a][band], 30) + np.minimum(before[b][band], 30)).mean() + GAP
            k = np.clip((EVEN - average) * 0.55, -17, 5)
            if k < 0: k = max(k, min(0, 9.5 - GAP - (near[a] + before[b]).min()))      # never closer than 9.5 anywhere
            if abs(k) >= 1: yield a, b, k

def write(font):
    sheet = Image.new('L', (1024, 1024), 0); x = y = 3; shelf = 0; lines = [f'cap {CAP}']; cells = {}
    for c, m in font.items():
        m = to_left(m); box = m.getbbox()
        x0, y0 = box[0] // Z * Z - Z, box[1] // Z * Z - Z       # a 1 px empty border
        w, h = -(-(box[2] - x0) // Z) + 1, -(-(box[3] - y0) // Z) + 1
        cell = m.crop((x0, y0, x0 + w * Z, y0 + h * Z)).resize((w, h), Image.BOX)
        if x + w + 3 > 1024: x = 3; y += shelf + 3; shelf = 0
        sheet.paste(cell, (x, y)); top = y0 / Z - BASE
        lines.append(f'{ord(c)} {x} {y} {w} {h} {top:.2f}'); cells[c] = (np.array(cell) > 127, top)
        x += w + 3; shelf = max(shelf, h)
    pairs = [f'kern {ord(a)} {ord(b)} {k:.1f}' for a, b, k in pair_spacing(cells)]
    sheet = sheet.crop((0, 0, 1024, y + shelf + 3))
    image = Image.new('RGBA', sheet.size, (255, 255, 255, 0)); image.putalpha(sheet)
    os.makedirs(OUT, exist_ok=True)
    image.save(os.path.join(OUT, 'arkhane.png'))
    with open(os.path.join(OUT, 'arkhane.txt'), 'w', newline='\n') as f: f.write('\n'.join(lines + pairs) + '\n')
    print(f'{len(font)} characters, {len(pairs)} pairs, {sheet.size[0]}x{sheet.size[1]}')

write(make_font())
