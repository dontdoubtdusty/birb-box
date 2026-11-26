# Builds the Gildfinch's part meshes for Birb Cube in Blender and exports each one as a .glb into resources/parts/.
# Run headless:  blender -b --python tools/blender/make_finch_parts.py -- "<birb-box folder>"
# Also saves tools/blender/finch_parts.blend with the parts laid out side by side, for looking at or hand edits
# (hand edits are lost the next time this script runs; change the numbers here instead).
#
# Every shape is written in GAME coordinates (+Y up, +Z the way the birb faces, +X its left) inside the part's unit
# box: 2 wide, 2 tall from the joint along +Y, 2 long, joint at the origin (PartLibrary.cs, BirbShape.cs).
# to_blender() turns that into Blender's Z-up space; the glTF exporter's "+Y up" turns it back.
# Faceted on purpose: few sides, flat faces, no smoothing (the hologram shader shades each face flat anyway).
import bmesh
import bpy
import math
import os
import sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
REPO = args[0] if args else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(REPO, "resources", "parts")
BLEND = os.path.join(REPO, "tools", "blender", "finch_parts.blend")


# Game (x, y, z) to Blender (x, -z, y): a plain turn, so faces keep their winding.
def to_blender(p):
    return Vector((p[0], -p[2], p[1]))


# Makes an object from game-space points and faces, with every face pointing outward.
# Closed shapes let Blender work the outside out; an open shell (the cap) is pointed away from `inside`.
def add_object(name, verts, faces, inside=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([to_blender(v) for v in verts], [], faces)
    mesh.validate()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.normal_update()
    if inside is None:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    else:
        c = to_blender(inside)
        for f in bm.faces:
            if f.normal.dot(f.calc_center_median() - c) < 0:
                f.normal_flip()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# A faceted tube through a list of rings. Each ring: (centre, right, up, half width, height above, depth below);
# a ring with no width is a single point that closes that end. `phase` turns where the first corner sits.
def tube(rings, sides, phase=0.0):
    verts, rows, faces = [], [], []
    for centre, right, up, width, above, below in rings:
        c, r, u = Vector(centre), Vector(right), Vector(up)
        if width == 0:
            rows.append([len(verts)])
            verts.append(tuple(c))
            continue
        row = []
        for k in range(sides):
            a = phase + 2 * math.pi * k / sides
            s = math.sin(a)
            row.append(len(verts))
            verts.append(tuple(c + r * (width * math.cos(a)) + u * ((above if s >= 0 else below) * s)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in range(sides):
            k2 = (k + 1) % sides
            if len(a) == 1:
                faces.append((a[0], b[k], b[k2]))
            elif len(b) == 1:
                faces.append((a[k], a[k2], b[0]))
            else:
                faces.append((a[k], a[k2], b[k2], b[k]))
    return verts, faces


# A flat feathered blade with a lens-shaped cross-section: sharp outline, thicker towards the middle.
# outline: 2D points around the edge; place(a, b, t) turns a 2D point plus thickness t into game space.
def blade(outline, place, middle, shrink, inner_thick, mid_thick):
    n = len(outline)
    verts = [place(a, b, 0.0) for a, b in outline]
    inner = [(middle[0] + (a - middle[0]) * shrink, middle[1] + (b - middle[1]) * shrink) for a, b in outline]
    faces = []
    for side in (1, -1):
        start = len(verts)
        verts += [place(a, b, side * inner_thick) for a, b in inner]
        centre = len(verts)
        verts.append(place(middle[0], middle[1], side * mid_thick))
        for i in range(n):
            j = (i + 1) % n
            faces.append((i, j, start + j, start + i))
            faces.append((start + i, start + j, centre))
    return verts, faces


# ---------------- BODY ----------------
# Plump finch body: fullest at the breast, the back flatter than the belly, the rump rising to the tail.
# Rings along the length: (z, half width, height above, depth below, middle height).
BODY_RINGS = [(-1.00, 0.00, 0.00, 0.00, 1.30), (-0.85, 0.35, 0.28, 0.22, 1.25), (-0.55, 0.72, 0.60, 0.62, 1.10),
              (-0.15, 0.95, 0.82, 0.90, 1.04), (0.25, 1.00, 0.88, 0.98, 1.00), (0.60, 0.90, 0.85, 0.92, 1.04),
              (0.85, 0.60, 0.62, 0.60, 1.12), (1.00, 0.00, 0.00, 0.00, 1.20)]

# ---------------- HEAD ----------------
# Round skull, fullest behind the eye, the face narrowing to where the beak sits.
HEAD_RINGS = [(-1.00, 0.00, 0.00, 0.00, 1.02), (-0.80, 0.55, 0.50, 0.45, 1.02), (-0.40, 0.92, 0.88, 0.82, 1.02),
              (0.10, 0.98, 0.92, 0.88, 1.00), (0.50, 0.82, 0.72, 0.80, 0.95), (0.80, 0.55, 0.45, 0.55, 0.90),
              (1.00, 0.00, 0.00, 0.00, 0.90)]


# Lengthwise rings, round the Z axis.
def along_z(rings):
    return [((0, y, z), (1, 0, 0), (0, 1, 0), w, up, down) for z, w, up, down, y in rings]


# The cap: the head's own top faces, lifted a little off the head, over the crown and forehead only.
def cap_shell():
    verts, faces = tube(along_z(HEAD_RINGS), 8)
    grown = [((x) * 1.05, 1 + (y - 1) * 1.05, z * 1.05) for x, y, z in verts]
    kept = []
    for f in faces:
        cx = sum(grown[i][0] for i in f) / len(f)
        cy = sum(grown[i][1] for i in f) / len(f)
        cz = sum(grown[i][2] for i in f) / len(f)
        crown = cy > 1.38 and cz > -0.55
        forehead = cz > 0.7 and cy > 1.05
        if crown or forehead:
            kept.append(f)
    used = sorted({i for f in kept for i in f})
    remap = {old: new for new, old in enumerate(used)}
    return [grown[i] for i in used], [tuple(remap[i] for i in f) for f in kept]


# ---------------- BEAK ----------------
# Short seed-cracking cone, a ridge along the top and the tip bending down a touch.
# The part is turned to point forward, which sends the mesh's +Z down, so "up" for the beak is -Z here.
BEAK_RINGS = [(0.00, 1.00, 1.10, 0.00), (0.70, 0.78, 0.85, 0.05), (1.35, 0.45, 0.50, 0.13), (2.00, 0.00, 0.00, 0.28)]


def beak():
    rings = [((0, -0.05, 0), (1, 0, 0), (0, 0, -1), 0, 0, 0)]
    rings += [((0, y, shift), (1, 0, 0), (0, 0, -1), w, h, h) for y, w, h, shift in BEAK_RINGS]
    return tube(rings, 6, phase=math.pi / 6)


# ---------------- WING ----------------
# A folded wing seen from the side, in (length back from the shoulder, height). Upper edge first, then the
# stepped primary tips at the back and the secondaries along the lower edge, back to the shoulder.
WING_OUTLINE = [(0.00, 0.35), (0.25, 0.80), (0.70, 0.85), (1.20, 0.62), (1.65, 0.38), (2.00, 0.12),
                (1.78, -0.02), (1.88, -0.20), (1.60, -0.28), (1.68, -0.48), (1.38, -0.52), (1.42, -0.72),
                (1.12, -0.70), (1.10, -0.90), (0.82, -0.80), (0.75, -0.95), (0.48, -0.82), (0.30, -0.85),
                (0.08, -0.60), (0.00, -0.20)]
WING_MIDDLE = (0.85, 0.0)


def wing_place(a, b, t):
    return (t, a, b)


def wing():
    return blade(WING_OUTLINE, wing_place, WING_MIDDLE, 0.55, 0.45, 0.6)


# The white bar across the wing coverts: a band that hugs both faces of the wing, so one mesh fits either side.
# Finds the wing's surface by casting rays at it, then sits the band a little proud of it.
def wing_bar(wing_verts, wing_faces):
    tree = BVHTree.FromPolygons([Vector(v) for v in wing_verts], wing_faces)
    proud = 0.08

    def surface(y, z):
        hit = tree.ray_cast(Vector((5, y, z)), Vector((-1, 0, 0)))
        return hit[0].x if hit[0] is not None else None

    def front(z):
        return 0.42 - 0.10 * z      # the band leans back toward its lower end

    width = 0.2
    zs = [z / 100 for z in range(-120, 121) if surface(front(z / 100) + width / 2, z / 100) is not None]
    lo, hi = min(zs) + 0.03, max(zs) - 0.03
    cols = 7
    grid_f, grid_k, verts = [], [], []
    for r in range(2):
        row_f, row_k = [], []
        for c in range(cols):
            z = lo + (hi - lo) * c / (cols - 1)
            y = front(z) + width * r
            x = (surface(y, z) or 0.0) + proud
            row_f.append(len(verts)); verts.append((x, y, z))
            row_k.append(len(verts)); verts.append((-x, y, z))
        grid_f.append(row_f); grid_k.append(row_k)
    faces = []
    for c in range(cols - 1):
        faces.append((grid_f[0][c], grid_f[0][c + 1], grid_f[1][c + 1], grid_f[1][c]))
        faces.append((grid_k[0][c], grid_k[1][c], grid_k[1][c + 1], grid_k[0][c + 1]))
        for r in range(2):
            faces.append((grid_f[r][c], grid_k[r][c], grid_k[r][c + 1], grid_f[r][c + 1]))
    for c in (0, cols - 1):
        faces.append((grid_f[0][c], grid_f[1][c], grid_k[1][c], grid_k[0][c]))
    return verts, faces


# ---------------- TAIL ----------------
# A notched finch tail seen from above, in (across, length back): squared feather tips and a notch in the middle.
TAIL_HALF = [(0.45, 0.00), (0.80, 0.55), (1.00, 1.50), (0.95, 2.00), (0.72, 1.82), (0.60, 1.98), (0.38, 1.80),
             (0.25, 1.95)]
TAIL_OUTLINE = TAIL_HALF + [(0.00, 1.70)] + [(-a, b) for a, b in reversed(TAIL_HALF)]


def tail_place(a, b, t):
    return (a, b, t)


def tail():
    return blade(TAIL_OUTLINE, tail_place, (0.0, 0.9), 0.55, 0.6, 0.8)


# ---------------- LEG AND FOOT ----------------
# A six-sided shank, narrowing toward the ankle.
def leg():
    rings = [((0, 0, 0), (1, 0, 0), (0, 0, 1), 0, 0, 0), ((0, 0.02, 0), (1, 0, 0), (0, 0, 1), 1, 1, 1),
             ((0, 1.0, 0), (1, 0, 0), (0, 0, 1), 0.85, 0.85, 0.85), ((0, 2.0, 0), (1, 0, 0), (0, 0, 1), 0.7, 0.7, 0.7),
             ((0, 2.02, 0), (1, 0, 0), (0, 0, 1), 0, 0, 0)]
    return tube(rings, 6)


# Three toes forward and one back, lying flat round the ankle; each ends in a small downturned claw.
# Same units as the kit's foot (ShapeMesh.Foot): the middle toe is 2 long, scaled by one number.
TOES = [(-28, 1.6), (0, 2.0), (28, 1.6), (180, 1.3)]


def foot():
    verts, faces = [], []
    for yaw, length in TOES:
        d = Vector((math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw))))
        side = Vector((d.z, 0, -d.x))
        up = Vector((0, 1, 0))
        rings = [(tuple(-d * 0.05), tuple(side), tuple(up), 0, 0, 0),
                 (tuple(d * 0.0), tuple(side), tuple(up), 0.30, 0.22, 0.12),
                 (tuple(d * length * 0.5), tuple(side), tuple(up), 0.22, 0.17, 0.10),
                 (tuple(d * length * 0.88), tuple(side), tuple(up), 0.12, 0.10, 0.08),
                 (tuple(d * length + Vector((0, -0.14, 0))), tuple(side), tuple(up), 0, 0, 0)]
        v, f = tube(rings, 4)
        base = len(verts)
        verts += v
        faces += [tuple(i + base for i in face) for face in f]
    return verts, faces


# Exports one object on its own as a glTF binary: no materials (the game tints each part), no UVs, +Y up.
def export(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, obj.name + ".glb"), export_format="GLB",
                              use_selection=True, export_yup=True, export_apply=True,
                              export_materials="NONE", export_texcoords=False, export_normals=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)

    wing_v, wing_f = wing()
    parts = [
        add_object("body_finch", *tube(along_z(BODY_RINGS), 8)),
        add_object("head_finch", *tube(along_z(HEAD_RINGS), 8)),
        add_object("cap_finch", *cap_shell(), inside=(0, 1, 0)),
        add_object("beak_cone", *beak()),
        add_object("wing_finch", wing_v, wing_f),
        add_object("wingbar_finch", *wing_bar(wing_v, wing_f)),
        add_object("tail_notched", *tail()),
        add_object("leg_thin", *leg()),
        add_object("foot_perch", *foot()),
    ]
    for obj in parts:
        export(obj)
        print("exported", obj.name, len(obj.data.vertices), "verts", len(obj.data.polygons), "faces")

    # Lay the parts out in a row for anyone opening the .blend (the files were exported at the origin)
    for i, obj in enumerate(parts):
        obj.location.x = i * 3.0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)


main()
