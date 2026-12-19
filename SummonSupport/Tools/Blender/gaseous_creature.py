"""
Gaseous creature: rig, animations, gas noise atlas and FBX export.

Run headless on the creature's .blend (it is saved in place; Blender keeps the previous file as .blend1):
  blender -b "GaseousCreature.blend" --factory-startup --python Tools/Blender/gaseous_creature.py -- <export.fbx> <noise.png>

What it does, once (running it again on the rigged file only re-bakes and re-exports):
  - Rig: one bone per part, each part parented to its bone, so the parts move and scale about their own centres.
        Root -> Base (gas feet), Body -> Head, Orbit (on the body's axis, carries the arms) -> Arm.L, Arm.R
  - Actions: Idle, Buff, Run, Projectile, Melee (the creature setup tool maps Buff to SpecialAbility).
  - UVs: one non-overlapping atlas over all five parts, baked with a cloudy greyscale gas noise. In Unity the noise
    is ElementalNoiseTint's _NoiseMap, which looks up the creature's element gradient; the parts' material is named
    ElementalBlend_Gas so the elemental tint finds it as a blend slot.

Front is -Y (Blender's front view), which the FBX export turns into Unity's +Z.
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

FPS = 24
RIG_NAME = "GaseousRig"
MATERIAL_NAME = "ElementalBlend_Gas"
NOISE_SIZE = 1024

# Part objects in the source file -> the bone that carries them.
PARTS = {
    "Icosphere": "Base",
    "Cone": "Body",
    "Icosphere.003": "Head",
    "Icosphere.001": "Arm.R",
    "Icosphere.002": "Arm.L",
}
BONE_PARENTS = {"Root": None, "Base": "Root", "Body": "Root", "Head": "Body", "Orbit": "Body", "Arm.R": "Orbit", "Arm.L": "Orbit"}
BONE_LENGTH = 0.4


# --------------------------------------------------------------------------------------------------------------- rig
def build_rig():
    parts = {name: bpy.data.objects[name] for name in PARTS}

    # Bake each part's rotation and scale into its mesh, so it sits at its centre with an identity transform: the
    # atlas then gets texels of one size everywhere, and bone scale grows a part about its own centre.
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts.values():
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts["Cone"]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    heads = {bone: parts[obj].location.copy() for obj, bone in PARTS.items()}
    heads["Root"] = Vector((0, 0, 0))
    arms_height = (heads["Arm.R"].z + heads["Arm.L"].z) / 2
    heads["Orbit"] = Vector((0, 0, arms_height))

    rig_data = bpy.data.armatures.new(RIG_NAME)
    rig = bpy.data.objects.new(RIG_NAME, rig_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent in BONE_PARENTS.items():
        bone = rig_data.edit_bones.new(name)
        bone.head = heads[name]
        bone.tail = heads[name] + Vector((0, 0, BONE_LENGTH))  # every bone points up, roll 0: see key()
        bone.roll = 0
        bone.use_deform = False
        if parent:
            bone.parent = rig_data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")

    for obj, bone in PARTS.items():
        ob = parts[obj]
        world = ob.matrix_world.copy()
        ob.parent = rig
        ob.parent_type = "BONE"
        ob.parent_bone = bone
        ob.matrix_parent_inverse = Matrix.Identity(4)
        bpy.context.view_layer.update()
        ob.matrix_world = world

    for pb in rig.pose.bones:
        pb.rotation_mode = "YXZ"  # spin about the bone (world up) first, then lean
    return rig


# ------------------------------------------------------------------------------------------------------- animation
# Every bone points up with roll 0, so its axes are world X, world Z (along the bone) and world -Y. key() takes
# world-axis values: loc in metres, rot in degrees about world X (lean forward is +), Y (sway) and Z (spin), and
# scale along world X, Y, Z.
def key(rig, bone, frame, loc=None, rot=None, scale=None, linear=False):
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
    if scale is not None:
        sx, sy, sz = (scale, scale, scale) if isinstance(scale, (int, float)) else scale
        pb.scale = (sx, sz, sy)
        paths.append("scale")
    for path in paths:
        pb.keyframe_insert(path, frame=frame)
        if linear:
            action = rig.animation_data.action
            for index in range(3):
                curve = action.fcurves.find(f'pose.bones["{bone}"].{path}', index=index)
                for point in curve.keyframe_points:
                    if point.co.x == frame:
                        point.interpolation = "LINEAR"


REST = dict(loc=(0, 0, 0), rot=(0, 0, 0), scale=1)


def new_action(rig, name, length):
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)
    # Every bone starts and ends at rest, so clips blend into each other and loops close.
    for bone in BONE_PARENTS:
        key(rig, bone, 0, **REST)
        key(rig, bone, length, **REST)
    return action


def spin(rig, bone, length, turns, **rest_of_pose):
    """A steady spin about world up over the clip, whole turns so it loops."""
    key(rig, bone, 0, rot=(0, 0, 0), linear=True, **rest_of_pose)
    key(rig, bone, length, rot=(0, 0, 360 * turns), linear=True, **rest_of_pose)


def idle(rig):
    """Slow: the arms orbit the body and spin, the gas feet turn the other way, everything breathes a little."""
    n = 144
    new_action(rig, "Idle", n)
    spin(rig, "Orbit", n, 1)
    spin(rig, "Arm.R", n, 2)
    spin(rig, "Arm.L", n, -2)
    spin(rig, "Base", n, -1)
    key(rig, "Arm.R", 36, scale=1.07); key(rig, "Arm.R", 72, scale=0.95, loc=(0, 0, 0.15)); key(rig, "Arm.R", 108, scale=1.05)
    key(rig, "Arm.L", 36, scale=0.95); key(rig, "Arm.L", 72, scale=1.06, loc=(0, 0, -0.15)); key(rig, "Arm.L", 108, scale=0.96)
    key(rig, "Base", 72, scale=(1.05, 1.05, 0.94))
    key(rig, "Body", 72, loc=(0, 0, 0.1))
    key(rig, "Head", 80, loc=(0, 0, 0.14), rot=(0, 0, 8))


def buff(rig):
    """Idle, faster, with three bounces: the feet squash on each landing, everything swells at the top."""
    n = 72
    new_action(rig, "Buff", n)
    spin(rig, "Orbit", n, 1)
    spin(rig, "Arm.R", n, 3)
    spin(rig, "Arm.L", n, -3)
    for top in (12, 36, 60):
        key(rig, "Body", top, loc=(0, 0, 0.35), scale=1.06)
        key(rig, "Head", top + 3, loc=(0, 0, 0.45))
        key(rig, "Arm.R", top, scale=1.18)
        key(rig, "Arm.L", top, scale=1.18)
        key(rig, "Base", top, loc=(0, 0, 0.15), scale=(0.95, 0.95, 1.08), rot=(0, 0, -5 * top))  # a turn over the clip
    for landing in (24, 48):
        key(rig, "Body", landing, loc=(0, 0, 0), scale=0.97)
        key(rig, "Head", landing + 3, loc=(0, 0, 0))
        key(rig, "Arm.R", landing, scale=0.92)
        key(rig, "Arm.L", landing, scale=0.92)
        key(rig, "Base", landing, loc=(0, 0, 0), scale=(1.1, 1.1, 0.88), rot=(0, 0, -5 * landing))
    key(rig, "Base", n, rot=(0, 0, -360), scale=1, loc=(0, 0, 0))


def run(rig):
    """Flying: leaning forward, the body swaying, the head and the trailing gas feet swaying against it."""
    n = 32
    new_action(rig, "Run", n)
    spin(rig, "Arm.R", n, 1, loc=(0, 0.5, 0))
    spin(rig, "Arm.L", n, -1, loc=(0, 0.5, 0))
    spin(rig, "Base", n, -1, loc=(0, 0.35, 0.1))
    for frame, side in ((0, -1), (16, 1), (32, -1)):
        key(rig, "Body", frame, rot=(16, 6 * side, -4 * side), loc=(0, 0, 0))
        key(rig, "Head", frame, rot=(6, -4 * side, 0))
        key(rig, "Orbit", frame, rot=(0, 0, 25 * side))
        key(rig, "Base", frame, rot=(28, -8 * side, -360 * frame / n), loc=(0, 0.35, 0.1))
    for frame in (8, 24):
        key(rig, "Body", frame, loc=(0, 0, 0.1))


def projectile(rig):
    """The arms swing to the front spinning fast, swell, and burst with a recoil; the body draws back with them."""
    n = 30
    new_action(rig, "Projectile", n)
    for arm, inward in (("Arm.R", -1.1), ("Arm.L", 1.1)):
        turn = 1 if arm == "Arm.R" else -1
        key(rig, arm, 10, loc=(inward, -1.5, 0.1), scale=1.2, rot=(0, 0, 360 * turn))
        key(rig, arm, 14, loc=(inward, -1.5, 0.1), scale=1.45, rot=(0, 0, 720 * turn))
        key(rig, arm, 16, loc=(inward, -0.9, 0.1), scale=1.7, rot=(0, 0, 790 * turn))
        key(rig, arm, 22, loc=(inward * 0.55, -0.6, 0), scale=0.85, rot=(0, 0, 1000 * turn))
        key(rig, arm, n, rot=(0, 0, 1080 * turn))
    key(rig, "Body", 12, rot=(-7, 0, 0), loc=(0, 0.05, 0), scale=1.04)
    key(rig, "Body", 16, rot=(-12, 0, 0), loc=(0, 0.25, 0), scale=0.96)
    key(rig, "Body", 22, rot=(-3, 0, 0), loc=(0, 0.08, 0), scale=1)
    key(rig, "Head", 12, rot=(-5, 0, 0))
    key(rig, "Head", 16, rot=(-10, 0, 0), loc=(0, 0, -0.1))
    key(rig, "Base", 12, scale=(1.06, 1.06, 0.92))
    key(rig, "Base", 16, scale=(1.15, 1.15, 0.85), loc=(0, 0.2, 0))


def melee(rig):
    """The arms draw back and swell, then burst forward; the body leans back and lunges with them."""
    n = 24
    new_action(rig, "Melee", n)
    for arm, inward in (("Arm.R", -0.9), ("Arm.L", 0.9)):
        turn = 1 if arm == "Arm.R" else -1
        key(rig, arm, 7, loc=(0, 0.6, 0.2), scale=1.2, rot=(0, 0, 180 * turn))
        key(rig, arm, 11, loc=(inward, -2.2, -0.1), scale=1.55, rot=(0, 0, 420 * turn))
        key(rig, arm, 14, loc=(inward, -2.0, -0.1), scale=1.45, rot=(0, 0, 480 * turn))
        key(rig, arm, n, rot=(0, 0, 720 * turn))
    key(rig, "Body", 7, rot=(-6, 0, 0), loc=(0, 0.1, 0))
    key(rig, "Body", 11, rot=(14, 0, 0), loc=(0, -0.35, 0))
    key(rig, "Body", 14, rot=(12, 0, 0), loc=(0, -0.3, 0))
    key(rig, "Head", 7, rot=(-4, 0, 0))
    key(rig, "Head", 11, rot=(8, 0, 0), loc=(0, -0.1, 0))
    key(rig, "Base", 7, scale=(1.08, 1.08, 0.9))
    key(rig, "Base", 11, scale=(0.92, 0.92, 1.1), loc=(0, 0.15, 0))


# ---------------------------------------------------------------------------------------------- UV atlas and noise
def build_atlas(parts):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
        # One UV map: Unity's UV0 is the atlas.
        while len(ob.data.uv_layers) > 1:
            ob.data.uv_layers.remove(ob.data.uv_layers[-1])
        if not ob.data.uv_layers:
            ob.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")


def gas_material(image):
    """The parts' one material: the baked noise as its colour, and the procedural gas it was baked from."""
    mat = bpy.data.materials.get(MATERIAL_NAME) or bpy.data.materials.new(MATERIAL_NAME)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial"); out.location = (600, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (300, 0)
    baked = nodes.new("ShaderNodeTexImage"); baked.location = (0, 0); baked.image = image; baked.name = "Baked Gas Noise"
    links.new(baked.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Procedural gas, in world space so it flows across the parts: wispy noise, bent by a broader noise.
    geo = nodes.new("ShaderNodeNewGeometry"); geo.location = (-1200, -400)
    warp = nodes.new("ShaderNodeTexNoise"); warp.location = (-1000, -600)
    warp.inputs["Scale"].default_value = 0.35
    warp.inputs["Detail"].default_value = 2
    mix = nodes.new("ShaderNodeVectorMath"); mix.location = (-800, -400); mix.operation = "MULTIPLY_ADD"
    mix.inputs[1].default_value = (1.6, 1.6, 1.6)
    noise = nodes.new("ShaderNodeTexNoise"); noise.location = (-600, -400)
    noise.inputs["Scale"].default_value = 0.9
    noise.inputs["Detail"].default_value = 6
    noise.inputs["Roughness"].default_value = 0.62
    noise.inputs["Distortion"].default_value = 0.6
    ramp = nodes.new("ShaderNodeValToRGB"); ramp.location = (-400, -400)
    ramp.color_ramp.elements[0].position = 0.32
    ramp.color_ramp.elements[1].position = 0.72
    emit = nodes.new("ShaderNodeEmission"); emit.location = (-100, -400); emit.name = "Gas Noise (bake source)"
    links.new(geo.outputs["Position"], warp.inputs["Vector"])
    links.new(warp.outputs["Color"], mix.inputs[0])
    links.new(geo.outputs["Position"], mix.inputs[2])
    links.new(mix.outputs["Vector"], noise.inputs["Vector"])
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], emit.inputs["Color"])
    return mat, out, bsdf, emit, baked


def bake_noise(parts, image_path):
    image = bpy.data.images.get("GaseousCreature_GasNoise")
    if image is None:
        image = bpy.data.images.new("GaseousCreature_GasNoise", NOISE_SIZE, NOISE_SIZE, alpha=False)
    image.colorspace_settings.name = "Non-Color"
    mat, out, bsdf, emit, baked = gas_material(image)
    for ob in parts:
        ob.data.materials.clear()
        ob.data.materials.append(mat)

    links = mat.node_tree.links
    surface = out.inputs["Surface"]
    for link in list(surface.links):
        links.remove(link)
    links.new(emit.outputs["Emission"], surface)
    mat.node_tree.nodes.active = baked

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    scene.render.bake.margin = 16
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.bake(type="EMIT", use_clear=True, margin=16)

    image.filepath_raw = image_path
    image.file_format = "PNG"
    image.save()
    for link in list(surface.links):
        links.remove(link)
    links.new(bsdf.outputs["BSDF"], surface)


# ------------------------------------------------------------------------------------------------------------ export
def export(rig, parts, path):
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
        armature_nodetype="NULL", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, bake_anim_step=1.0,
        apply_scale_options="FBX_SCALE_NONE", use_armature_deform_only=False, path_mode="STRIP")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    fbx_path, noise_path = args[0], args[1]
    scene = bpy.context.scene
    scene.render.fps = FPS

    rig = bpy.data.objects.get(RIG_NAME) or build_rig()
    parts = [bpy.data.objects[name] for name in PARTS]
    if "Idle" not in bpy.data.actions:
        build_atlas(parts)
    for make in (idle, buff, run, projectile, melee):
        make(rig)
    bake_noise(parts, noise_path)

    for unused in [m for m in bpy.data.materials if m.users == 0]:
        bpy.data.materials.remove(unused)
    scene.frame_start, scene.frame_end = 0, 144
    export(rig, parts, fbx_path)
    bpy.ops.wm.save_mainfile()
    print("GASEOUS DONE", [a.name for a in bpy.data.actions])


if __name__ == "__main__":
    main()
