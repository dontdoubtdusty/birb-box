# Builds the rain's two meshes for Birb Cube in Blender and exports each one as a .glb into resources/rain/.
# Run headless:  blender -b --python tools/blender/make_rain_parts.py -- "<birb-box folder>"
# Also saves tools/blender/rain_parts.blend for looking at (hand edits are lost the next time this runs).
#
#   rain_streak: a falling drop with its tail. Origin at the bottom of the round head, tail tapering up to a point at
#                y = 1. One unit wide at its widest, so RainDrawing scales it like the old block (width, length, width).
#   rain_splash: the crown a drop throws up where it lands: a shallow cup whose rim breaks into points.
#                Origin at the middle of its foot, one unit wide (rim points included) and one unit tall.
#
# Written in GAME coordinates (+Y up); to_blender() turns that into Blender's Z-up space and the glTF exporter's
# "+Y up" turns it back. Faceted on purpose, like the birb parts (make_finch_parts.py).
import bmesh
import bpy
import math
import os
import sys
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
REPO = args[0] if args else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(REPO, "resources", "rain")
BLEND = os.path.join(REPO, "tools", "blender", "rain_parts.blend")

# THE STREAK: (height, radius) from the bottom of the head up to the tip
STREAK_SIDES = 6
STREAK_RINGS = [(0.0, 0.0), (0.03, 0.36), (0.09, 0.5), (0.17, 0.44), (0.4, 0.24), (0.72, 0.1), (1.0, 0.0)]

# THE CROWN: the outer wall (height, radius), the rim's points and dips, and how thick the wall is
CROWN_POINTS = 8                      # points around the rim
CROWN_OUTSIDE = [(0.0, 0.24), (0.12, 0.34), (0.32, 0.42)]
CROWN_POINT = (1.0, 0.5)              # a point's tip (height, radius)
CROWN_DIP = (0.5, 0.4)                # the rim between two points
CROWN_WALL = 0.07                     # how much smaller the inside is than the outside
CROWN_FLOOR = 0.06                    # the inside's floor sits this far above the foot


# Game (x, y, z) to Blender (x, -z, y): a plain turn, so faces keep their winding (same as make_finch_parts.py).
def to_blender(p):
    return Vector((p[0], -p[2], p[1]))


# Makes a closed object from game-space points and faces, with every face pointing outward.
def add_object(name, verts, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([to_blender(v) for v in verts], [], faces)
    mesh.validate()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# Stitches rows of points round the Y axis into a closed shape. Each row is a list of (height, radius) per corner;
# a row of one point closes that end. Every full row must have the same number of corners.
def lathe(rows):
    verts, ids, faces = [], [], []
    for row in rows:
        start = len(verts)
        if len(row) == 1:
            verts.append((0.0, row[0][0], 0.0))
        else:
            n = len(row)
            for i, (y, r) in enumerate(row):
                a = i / n * math.tau
                verts.append((math.cos(a) * r, y, math.sin(a) * r))
        ids.append(list(range(start, len(verts))))
    for lower, upper in zip(ids, ids[1:]):
        if len(lower) == 1:
            n = len(upper)
            faces += [(lower[0], upper[i], upper[(i + 1) % n]) for i in range(n)]
        elif len(upper) == 1:
            n = len(lower)
            faces += [(lower[i], lower[(i + 1) % n], upper[0]) for i in range(n)]
        else:
            n = len(lower)
            faces += [(lower[i], lower[(i + 1) % n], upper[(i + 1) % n], upper[i]) for i in range(n)]
    return verts, faces


# The drop: a round head at the bottom and a long tail narrowing to a point.
def streak():
    rows = []
    for y, r in STREAK_RINGS:
        rows.append([(y, 0.0)] if r == 0 else [(y, r)] * STREAK_SIDES)
    return lathe(rows)


# The crown: outside wall up from the foot, the rim of points and dips, then the inside wall back down to its floor.
def crown():
    corners = CROWN_POINTS * 2
    rim = [CROWN_POINT if i % 2 == 0 else CROWN_DIP for i in range(corners)]
    inner_rim = [(y - CROWN_WALL * 0.5, r - CROWN_WALL) for y, r in rim]
    rows = [[(0.0, 0.0)]]
    rows += [[(y, r)] * corners for y, r in CROWN_OUTSIDE]
    rows.append(rim)
    rows.append(inner_rim)
    rows += [[(y + CROWN_FLOOR, r - CROWN_WALL)] * corners for y, r in reversed(CROWN_OUTSIDE[1:])]
    rows.append([(CROWN_FLOOR, 0.0)])
    return lathe(rows)


# Exports one object on its own as a glTF binary: no materials (the game colors each drop), no UVs, +Y up.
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

    parts = [add_object("rain_streak", *streak()), add_object("rain_splash", *crown())]
    for obj in parts:
        export(obj)
        print("exported", obj.name, len(obj.data.vertices), "verts", len(obj.data.polygons), "faces")

    for i, obj in enumerate(parts):
        obj.location.x = i * 2.0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)


main()
