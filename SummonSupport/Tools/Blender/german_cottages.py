"""
Exports the cottages of GermanCottages.blend, one FBX each, as the villagers' houses (GermanCottage1..5.fbx).

The cottages stand side by side along Blender's Y axis. Each is exported on its own: centred on its walls (the
faces of the plaster material), its floor at 0 and turned so the side its door is on faces -Y (Unity's forward, +Z,
which the world generator turns towards the village centre). Its door (the faces of the door material, split off
into an object of their own where a cottage is one mesh) is named "Door", so the house can hide it once it is
broken. The .blend is not saved.

Run headless:
  blender -b "GermanCottages.blend" --factory-startup --python Tools/Blender/german_cottages.py -- <output folder>
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

# Where each cottage stands along Y, in the order they are numbered.
COTTAGE_ROWS = [(-5.0, 5.0), (5.0, 15.0), (-15.0, -5.0), (-25.0, -15.0), (-37.0, -25.0)]
WALL_MATERIAL = "classic german"
DOOR_MATERIAL = "door"


def world_bounds(ob):
    corners = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return Vector([min(c[i] for c in corners) for i in range(3)]), Vector([max(c[i] for c in corners) for i in range(3)])


def middle_y(ob):
    low, high = world_bounds(ob)
    return (low.y + high.y) * 0.5


def material_bounds(parts, material):
    """World bounds of the cottage's faces of one material."""
    points = []
    for ob in parts:
        slots = [i for i, slot in enumerate(ob.material_slots) if slot.name == material]
        for face in ob.data.polygons:
            if face.material_index in slots:
                points.extend(ob.matrix_world @ ob.data.vertices[v].co for v in face.vertices)
    return Vector([min(p[i] for p in points) for i in range(3)]), Vector([max(p[i] for p in points) for i in range(3)])


def split_door(ob):
    """Moves the door material's faces of a joined cottage into an object of their own, named as a door object is."""
    slots = {i for i, slot in enumerate(ob.material_slots) if slot.name == DOOR_MATERIAL}
    rest = bmesh.new()
    rest.from_mesh(ob.data)
    door = rest.copy()
    bmesh.ops.delete(door, geom=[f for f in door.faces if f.material_index not in slots], context="FACES")
    bmesh.ops.delete(rest, geom=[f for f in rest.faces if f.material_index in slots], context="FACES")
    rest.to_mesh(ob.data)
    mesh = bpy.data.meshes.new("door")
    door.to_mesh(mesh)
    for material in ob.data.materials:
        mesh.materials.append(material)
    part = bpy.data.objects.new("door", mesh)
    part.matrix_world = ob.matrix_world.copy()
    ob.users_collection[0].objects.link(part)
    return part


def export_cottage(parts, path):
    low, high = material_bounds(parts, WALL_MATERIAL)
    centre = Vector(((low.x + high.x) * 0.5, (low.y + high.y) * 0.5, low.z))
    # The side the door is on: the wall its middle is nearest, as one of the four axes.
    door_low, door_high = material_bounds(parts, DOOR_MATERIAL)
    out = (door_low + door_high) * 0.5 - centre
    side = math.copysign(1.0, out.x) * Vector((1, 0)) if abs(out.x) > abs(out.y) else math.copysign(1.0, out.y) * Vector((0, 1))
    # Centred on the walls, floor at 0, then turned round Z so that side faces -Y.
    turn = math.radians(-90.0) - math.atan2(side.y, side.x)
    place = Matrix.Rotation(turn, 4, "Z") @ Matrix.Translation(-centre)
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
        if not any(ob.name.startswith("door") for ob in parts):
            parts.append(split_door(next(ob for ob in parts if DOOR_MATERIAL in ob.material_slots)))
        export_cottage(parts, f"{folder}/GermanCottage{number}.fbx")
        print("COTTAGE", number, sorted(ob.name for ob in parts))


main()
