# Turns a traced drawing of the crest into resources/crest.svg, the one shape file the game reads (CrestShape.cs).
# Curves become short straight runs, points that add nothing are dropped, and it is centered in a 100 x 100 box.
# Usage: py tools/make_crest.py <traced.svg from tools/Vectorize> resources/crest.svg
import re, sys

def flatten(d, steps=10):
    outlines, at, cmd, nums = [], None, None, []
    for token in re.findall(r'[A-Za-z]|-?\d+(?:\.\d+)?', d):
        if token.isalpha():
            cmd, nums = token, []
            continue
        nums.append(float(token))
        if cmd in 'ML' and len(nums) == 2:
            at = tuple(nums)
            if cmd == 'M': outlines.append([at]); cmd = 'L'
            else: outlines[-1].append(at)
            nums = []
        elif cmd == 'C' and len(nums) == 6:
            a, b, c = tuple(nums[:2]), tuple(nums[2:4]), tuple(nums[4:])
            for i in range(1, steps + 1):
                t = i / steps; u = 1 - t
                outlines[-1].append(tuple(u**3*at[k] + 3*u*u*t*a[k] + 3*u*t*t*b[k] + t**3*c[k] for k in (0, 1)))
            at, nums = c, []
        elif cmd not in 'MLC': raise SystemExit(f'path command {cmd} is not handled')
    return outlines

# Douglas-Peucker: keeps only the points further than tolerance from the straight line between their neighbors.
def simplify(p, tolerance):
    if len(p) < 3: return p
    (ax, ay), (bx, by) = p[0], p[-1]
    length = ((bx-ax)**2 + (by-ay)**2) ** .5
    def off(q): return abs((bx-ax)*(ay-q[1]) - (ax-q[0])*(by-ay)) / length if length > 1e-9 else ((q[0]-ax)**2 + (q[1]-ay)**2) ** .5
    i = max(range(1, len(p)-1), key=lambda k: off(p[k]))
    if off(p[i]) <= tolerance: return [p[0], p[-1]]
    return simplify(p[:i+1], tolerance)[:-1] + simplify(p[i:], tolerance)

source = open(sys.argv[1], encoding='utf-8').read()
outlines = flatten(' '.join(re.findall(r'<path[^>]*\sd="([^"]+)"', source)))
xs = [x for o in outlines for x, _ in o]; ys = [y for o in outlines for _, y in o]
size = max(max(xs)-min(xs), max(ys)-min(ys)); mx, my = (max(xs)+min(xs))/2, (max(ys)+min(ys))/2
paths = []
for o in outlines:
    o = [((x-mx)/size*100+50, (y-my)/size*100+50) for x, y in o]
    if o[0] != o[-1]: o.append(o[0])
    o = simplify(o, 0.06)[:-1]
    paths.append('M' + ' L'.join(f'{x:.2f} {y:.2f}' for x, y in o) + ' Z')
    print(len(o), 'points')
open(sys.argv[2], 'w', encoding='utf-8', newline='\n').write(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">\n<path fill-rule="evenodd" d="' + '\n'.join(paths) + '"/>\n</svg>\n')
