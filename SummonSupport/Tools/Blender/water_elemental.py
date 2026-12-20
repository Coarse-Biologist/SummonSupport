"""
Water elemental: a low-poly swirling water creature, its rig and its Idle animation, built from nothing.

Run headless; it saves the result to the given .blend:
  blender -b --factory-startup --python Tools/Blender/water_elemental.py -- <WaterElemental.blend>

The creature (about 2.2 m tall, facing -Y, Blender's front view, which the FBX export turns into Unity's +Z):
  - Vortex: a winding, twisted funnel of water it stands on, rising from a swirling pool
  - Body and Head, twisted the same way, with a crest curling back like a breaking wave and two glowing eyes
  - Arm.L / Arm.R: tendrils curving out and down, ending in fists of water
  - Ribbon: a spiral of foam around it; Droplets: drops orbiting its chest
Materials are semi-transparent, vibrant blues (alpha blended, flat shaded).

Rig: one bone per part, each part parented to its bone (Root -> Vortex, Ribbon, Body -> Head, Orbit, Arm.L, Arm.R).
Action: Idle only, in few slow keys: the vortex, ribbon and droplets turn steadily (whole turns, so it loops), the
body rises and sinks, the head and arms drift.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

FPS = 24
IDLE_FRAMES = 96
RIG_NAME = "WaterElementalRig"
BONE_LENGTH = 0.15


# --------------------------------------------------------------------------------------------------------- materials
def water_material(name, color, alpha, emission, strength, roughness=0.12):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Alpha"].default_value = alpha
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Emission Color"].default_value = (*emission, 1)
    bsdf.inputs["Emission Strength"].default_value = strength
    mat.diffuse_color = (*color, alpha)  # viewport solid colour
    mat.surface_render_method = "BLENDED"
    mat.use_backface_culling = False
    mat.use_transparency_overlap = True
    return mat


def materials():
    return {
        "deep": water_material("Water_Deep", (0.01, 0.22, 0.95), 0.62, (0.0, 0.12, 0.55), 0.6),
        "bright": water_material("Water_Bright", (0.0, 0.62, 1.0), 0.5, (0.0, 0.35, 0.8), 0.8),
        "foam": water_material("Water_Foam", (0.3, 0.88, 1.0), 0.6, (0.1, 0.6, 1.0), 1.0),
        "eyes": water_material("Water_Eyes", (0.85, 1.0, 1.0), 1.0, (0.6, 0.95, 1.0), 6.0),
    }


# ------------------------------------------------------------------------------------------------------------ meshes
def new_object(name, bm, material):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False  # low poly: flat facets
    mesh.materials.append(material)
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def frame_for(tangent):
    """Two unit vectors across a tangent, for laying a ring around a path."""
    up = Vector((0, 0, 1)) if abs(tangent.z) < 0.95 else Vector((1, 0, 0))
    side = tangent.cross(up).normalized()
    return side, side.cross(tangent).normalized()


def loft(name, path, radii, twists, sides, material, cap_start=True, cap_end=True, squash=1.0):
    """A low-poly tube along a path of points: one ring of `sides` per point, its radius and twist (degrees) per point."""
    bm = bmesh.new()
    rings = []
    for i, centre in enumerate(path):
        tangent = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        a, b = frame_for(tangent)
        ring = []
        for s in range(sides):
            angle = 2 * math.pi * s / sides + math.radians(twists[i])
            ring.append(bm.verts.new(centre + radii[i] * (math.cos(angle) * a + math.sin(angle) * b * squash)))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for s in range(sides):
            bm.faces.new((r0[s], r0[(s + 1) % sides], r1[(s + 1) % sides], r1[s]))
    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_object(name, bm, material)


def column(name, rings, sides, material, x=0.0, y=0.0):
    """A twisted column round the vertical: rings of (height, radius, twist degrees)."""
    path = [Vector((x, y, z)) for z, _, _ in rings]
    return loft(name, path, [r for _, r, _ in rings], [t for _, _, t in rings], sides, material)


def gem(name, centre, radius, material, scale=(1, 1, 1), subdivisions=1):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    return new_object(name, bm, material)


def ribbon(name, material, turns=1.6, z0=0.25, z1=1.75, r0=0.78, r1=0.62, width=0.13, steps=28):
    """A flat spiral strip of foam around the body (both faces show: backface culling is off)."""
    bm = bmesh.new()
    pairs = []
    for i in range(steps + 1):
        t = i / steps
        angle = 2 * math.pi * turns * t
        radius = r0 + (r1 - r0) * t
        z = z0 + (z1 - z0) * t
        w = width * math.sin(math.pi * min(1.0, t * 1.15 + 0.08))  # tapers at both ends
        p = Vector((radius * math.cos(angle), radius * math.sin(angle), z))
        pairs.append((bm.verts.new(p + Vector((0, 0, w / 2))), bm.verts.new(p - Vector((0, 0, w / 2)))))
    for (a0, b0), (a1, b1) in zip(pairs, pairs[1:]):
        bm.faces.new((a0, b0, b1, a1))
    return new_object(name, bm, material)


def pool(name, material, sides=10, rings=((0.16, 0.07, 0), (0.4, 0.04, 35), (0.66, 0.01, 70))):
    """A low swirling pool on the ground: rings of (radius, height, twist degrees), the facets spiralling outward."""
    bm = bmesh.new()
    verts = []
    for radius, z, twist in rings:
        ring = []
        for s in range(sides):
            angle = 2 * math.pi * s / sides + math.radians(twist)
            ring.append(bm.verts.new((radius * math.cos(angle), radius * math.sin(angle), z)))
        verts.append(ring)
    for r0, r1 in zip(verts, verts[1:]):
        for s in range(sides):
            bm.faces.new((r0[s], r0[(s + 1) % sides], r1[(s + 1) % sides], r1[s]))
    bm.faces.new(verts[0])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_object(name, bm, material)


def arc(start, end, sag, bend_forward, count):
    """Points from start to end bulging down by `sag` and forward (-Y) by `bend_forward`."""
    points = []
    for i in range(count):
        t = i / (count - 1)
        p = start.lerp(end, t)
        p += Vector((0, -bend_forward, -sag)) * math.sin(math.pi * t)
        points.append(p)
    return points


def build_parts(mat):
    parts = {}
    # The funnel's centre winds round a small circle as it rises, so its twisted facets read as a whirl.
    funnel = [(0.04, 0.1, 0), (0.2, 0.18, 45), (0.4, 0.28, 95), (0.62, 0.38, 145), (0.84, 0.46, 195), (1.02, 0.42, 240)]
    path = [Vector((0.07 * math.cos(math.radians(t)), 0.07 * math.sin(math.radians(t)), z)) for z, _, t in funnel]
    parts["Vortex"] = loft("Vortex", path, [r for _, r, _ in funnel], [t for _, _, t in funnel], 7, mat["bright"])
    parts["Pool"] = pool("Pool", mat["bright"])
    parts["Body"] = column("Body", [
        (0.85, 0.36, 0), (1.1, 0.5, 20), (1.38, 0.54, 42), (1.6, 0.44, 62), (1.78, 0.24, 80),
    ], 8, mat["deep"])
    parts["Head"] = gem("Head", Vector((0, -0.04, 1.98)), 0.3, mat["deep"], scale=(1.0, 0.95, 1.05))
    # A wave breaking backwards over the head: up, back, and curling down.
    crest_path = [Vector(p) for p in ((0, 0.04, 2.12), (0, 0.1, 2.42), (0, 0.3, 2.6), (0, 0.5, 2.55), (0, 0.58, 2.38),
                                      (0, 0.5, 2.26))]
    parts["Crest"] = loft("Crest", crest_path, [0.17, 0.15, 0.12, 0.09, 0.06, 0.02], [0, 25, 50, 75, 100, 125], 5,
                          mat["bright"], cap_end=False, squash=0.7)
    parts["Eye.L"] = gem("Eye.L", Vector((0.11, -0.3, 2.02)), 0.055, mat["eyes"], scale=(1.0, 0.6, 0.8))
    parts["Eye.R"] = gem("Eye.R", Vector((-0.11, -0.3, 2.02)), 0.055, mat["eyes"], scale=(1.0, 0.6, 0.8))
    for side, sign in (("L", 1), ("R", -1)):
        path = arc(Vector((sign * 0.38, 0, 1.6)), Vector((sign * 0.95, -0.25, 0.95)), -0.2, 0.15, 6)
        parts[f"Arm.{side}"] = loft(f"Arm.{side}", path, [0.15, 0.13, 0.11, 0.09, 0.08, 0.08], [0, 35, 70, 105, 140, 175],
                                    6, mat["bright"])
        parts[f"Fist.{side}"] = gem(f"Fist.{side}", path[-1] + Vector((sign * 0.03, -0.03, -0.08)), 0.17, mat["bright"],
                                    scale=(1.0, 1.0, 1.15))
    parts["Ribbon"] = ribbon("Ribbon", mat["foam"])
    for i, (angle, z, radius) in enumerate(((20, 1.05, 0.08), (110, 1.35, 0.06), (200, 1.15, 0.09), (290, 1.45, 0.065))):
        a = math.radians(angle)
        parts[f"Droplet.{i}"] = gem(f"Droplet.{i}", Vector((0.88 * math.cos(a), 0.88 * math.sin(a), z)), radius,
                                    mat["bright"], scale=(1.0, 1.0, 1.4), subdivisions=1)
    return parts


# --------------------------------------------------------------------------------------------------------------- rig
BONES = {  # bone: (head, parent)
    "Root": ((0, 0, 0), None),
    "Vortex": ((0, 0, 0), "Root"),
    "Ribbon": ((0, 0, 0), "Root"),
    "Body": ((0, 0, 0.9), "Root"),
    "Head": ((0, 0, 1.75), "Body"),
    "Orbit": ((0, 0, 1.2), "Body"),
    "Arm.L": ((0.38, 0, 1.6), "Body"),
    "Arm.R": ((-0.38, 0, 1.6), "Body"),
}
PART_BONES = {
    "Vortex": "Vortex", "Pool": "Vortex", "Ribbon": "Ribbon", "Body": "Body", "Head": "Head", "Crest": "Head", "Eye.L": "Head",
    "Eye.R": "Head", "Arm.L": "Arm.L", "Fist.L": "Arm.L", "Arm.R": "Arm.R", "Fist.R": "Arm.R",
    "Droplet.0": "Orbit", "Droplet.1": "Orbit", "Droplet.2": "Orbit", "Droplet.3": "Orbit",
}


def build_rig(parts):
    rig_data = bpy.data.armatures.new(RIG_NAME)
    rig = bpy.data.objects.new(RIG_NAME, rig_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (head, parent) in BONES.items():
        bone = rig_data.edit_bones.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(head) + Vector((0, 0, BONE_LENGTH))  # every bone points up, roll 0: see key()
        bone.roll = 0
        bone.use_deform = False
        if parent:
            bone.parent = rig_data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for part, bone in PART_BONES.items():
        ob = parts[part]
        world = ob.matrix_world.copy()
        ob.parent = rig
        ob.parent_type = "BONE"
        ob.parent_bone = bone
        ob.matrix_parent_inverse = Matrix.Identity(4)
        bpy.context.view_layer.update()
        ob.matrix_world = world
    for pb in rig.pose.bones:
        pb.rotation_mode = "YXZ"  # turn about world up first, then lean
    return rig


# ------------------------------------------------------------------------------------------------------- animation
# Bones point up with roll 0, so key() takes world-axis values: loc in metres, rot in degrees about world X (a part
# above its joint leans forward with +), Y (tips toward +X, its left) and Z (turns counter-clockwise seen from above).
def key(rig, bone, frame, loc=None, rot=None, linear=False):
    pb = rig.pose.bones[bone]
    paths = []
    if loc is not None:
        x, y, z = loc
        pb.location = (x, z, -y)
        paths.append("location")
    if rot is not None:
        rx, ry, rz = (math.radians(a) for a in rot)
        pb.rotation_euler = (rx, rz, -ry)
        paths.append("rotation_euler")
    for path in paths:
        pb.keyframe_insert(path, frame=frame)
        if linear:
            for curve in rig.animation_data.action.fcurves:
                if curve.data_path == f'pose.bones["{bone}"].{path}':
                    for point in curve.keyframe_points:
                        if point.co.x == frame:
                            point.interpolation = "LINEAR"


def idle(rig):
    n = IDLE_FRAMES
    action = bpy.data.actions.new("Idle")
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    for bone in BONES:
        key(rig, bone, 0, loc=(0, 0, 0), rot=(0, 0, 0))
        key(rig, bone, n, loc=(0, 0, 0), rot=(0, 0, 0))
    # Steady swirls, whole turns so the loop closes: two keys each, linear.
    for bone, turns in (("Vortex", 1), ("Ribbon", -1), ("Orbit", 1)):
        key(rig, bone, 0, rot=(0, 0, 0), linear=True)
        key(rig, bone, n, rot=(0, 0, 360 * turns), linear=True)
    # Slow drift: the body rises and sinks once, the head and arms sway against it.
    key(rig, "Body", 48, loc=(0, 0, 0.08), rot=(0, 2, 6))
    key(rig, "Head", 24, rot=(3, -3, -5))
    key(rig, "Head", 72, rot=(-2, 3, 5))
    key(rig, "Arm.L", 48, rot=(-6, -8, 4))
    key(rig, "Arm.R", 48, rot=(-6, 8, -4))
    return action


# -------------------------------------------------------------------------------------------------------------- main
def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    blend_path = args[0]
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    for unused in list(bpy.data.materials):
        bpy.data.materials.remove(unused)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 0, IDLE_FRAMES

    parts = build_parts(materials())
    rig = build_rig(parts)
    idle(rig)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print("WATER ELEMENTAL DONE", len(parts), "parts", sum(len(p.data.polygons) for p in parts.values()), "faces")


if __name__ == "__main__":
    main()
