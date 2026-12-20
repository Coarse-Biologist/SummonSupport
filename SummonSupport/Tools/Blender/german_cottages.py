"""
Exports the four cottages of GermanCottages.blend, one FBX each, as the villagers' houses (GermanCottage1..4.fbx).

The cottages stand side by side along Blender's Y axis with their doors on the -X side. Each is exported on its
own: centred on its walls, its floor at 0 and turned so the door faces -Y (Unity's forward, +Z, which the world
generator turns towards the village centre). Its door object is named "Door", so the house can hide it once it is
broken. The .blend is not saved.

Run headless:
  blender -b "GermanCottages.blend" --factory-startup --python Tools/Blender/german_cottages.py -- <output folder>
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

# Where each cottage stands along Y, in the order they are numbered.
COTTAGE_ROWS = [(-5.0, 5.0), (5.0, 15.0), (-15.0, -5.0), (-25.0, -15.0)]


def world_bounds(ob):
    corners = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return Vector([min(c[i] for c in corners) for i in range(3)]), Vector([max(c[i] for c in corners) for i in range(3)])


def middle_y(ob):
    low, high = world_bounds(ob)
    return (low.y + high.y) * 0.5


def export_cottage(parts, path):
    walls = next(ob for ob in parts if ob.name.startswith("house"))
    low, high = world_bounds(walls)
    centre = Vector(((low.x + high.x) * 0.5, (low.y + high.y) * 0.5, low.z))
    # Centred on the walls, floor at 0, then turned a quarter round Z so the door (-X) faces -Y.
    place = Matrix.Rotation(math.radians(90.0), 4, "Z") @ Matrix.Translation(-centre)
    originals = {ob: ob.matrix_world.copy() for ob in parts}
    names = {ob: ob.name for ob in parts}
    for ob in parts:
        ob.matrix_world = place @ originals[ob]
        if ob.name.startswith("door"):
            ob.name = "Door"
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             apply_unit_scale=True, use_mesh_modifiers=True, mesh_smooth_type="FACE", path_mode="STRIP")
    for ob in parts:
        ob.matrix_world = originals[ob]
        ob.name = names[ob]


def main():
    folder = sys.argv[sys.argv.index("--") + 1]
    meshes = [ob for ob in bpy.data.objects if ob.type == "MESH"]
    for number, (low, high) in enumerate(COTTAGE_ROWS, start=1):
        parts = [ob for ob in meshes if low <= middle_y(ob) < high]
        export_cottage(parts, f"{folder}/GermanCottage{number}.fbx")
        print("COTTAGE", number, sorted(ob.name for ob in parts))


main()
