"""
Fire elemental: rig, animations and FBX export.

Run headless on the creature's .blend (it is saved in place; Blender keeps the previous file as .blend1):
  blender -b "FireElemental.blend" --factory-startup --python Tools/Blender/fire_elemental.py -- <export.fbx>

What it does, once (running it again on the rigged file only re-keys the actions and re-exports):
  - Turns the model from facing +X to facing -Y (Blender's front view, which the FBX export turns into Unity's +Z),
    centres it over the origin and stands it on z = 0.
  - Rig: one bone per part, each part parented to its bone, so it moves about its joint (shoulder, wrist, neck, the
    base of the torso, the front of the slug):
        Root -> Slug, Torso -> Head -> Crown, Torso -> Arm.L -> Hand.L, Torso -> Arm.R -> Hand.R (the fire fist)
  - Actions: Idle, Run, Melee, Projectile, Buff (the creature setup tool maps Buff to SpecialAbility).

Animation style: few keyframes with slow Bezier eases. Only the melee strike and the projectile recoil are sudden
(a few frames); everything else moves slowly.
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

FPS = 24
RIG_NAME = "FireElementalRig"
BONE_LENGTH = 0.4

# Part objects in the source file -> the bone that carries them.
PARTS = {
    "sluglegs": "Slug",
    "torso": "Torso",
    "head": "Head",
    "crown": "Crown",
    "arm.l": "Arm.L",
    "hand.l": "Hand.L",
    "arm.r": "Arm.R",
    "hand.r": "Hand.R",
}
BONE_PARENTS = {
    "Root": None, "Slug": "Root", "Torso": "Root", "Head": "Torso", "Crown": "Head",
    "Arm.L": "Torso", "Hand.L": "Arm.L", "Arm.R": "Torso", "Hand.R": "Arm.R",
}
# Joints in the source file's coordinates (facing +X): where each part turns.
JOINTS = {
    "Root": (0.0, 0.0, -0.18),
    "Slug": (2.4, 0.0, -0.18),     # the front of the slug: it stretches and squashes backwards from there
    "Torso": (2.79, 0.0, 1.2),     # where the torso sits in the slug
    "Head": (3.3, 0.0, 4.55),      # neck
    "Crown": (3.62, 0.0, 5.85),
    "Arm.L": (2.86, 0.77, 4.25),   # shoulder: the top end of the arm
    "Hand.L": (2.86, 2.19, 2.75),  # wrist: the bottom end of the arm
    "Arm.R": (2.86, -0.82, 4.34),
    "Hand.R": (2.86, -2.48, 2.68),
}


# --------------------------------------------------------------------------------------------------------------- rig
def reorient(parts):
    """Faces the model -Y, centres it over the origin and stands it on z = 0. Returns the matrix it applied."""
    corners = [ob.matrix_world @ v.co for ob in parts for v in ob.data.vertices]
    centre = Vector(((min(c.x for c in corners) + max(c.x for c in corners)) / 2,
                     (min(c.y for c in corners) + max(c.y for c in corners)) / 2,
                     min(c.z for c in corners)))
    turn = Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Translation(-centre)
    for ob in parts:
        ob.matrix_world = turn @ ob.matrix_world
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return turn


def build_rig():
    parts = {name: bpy.data.objects[name] for name in PARTS}
    turn = reorient(list(parts.values()))
    heads = {bone: turn @ Vector(point) for bone, point in JOINTS.items()}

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
        pb.rotation_mode = "YXZ"  # turn about world up first, then lean
    return rig


# ------------------------------------------------------------------------------------------------------- animation
# Every bone points up with roll 0, so its axes are world X, world Z (along the bone) and world -Y. key() takes
# world-axis values: loc in metres, rot in degrees about world X, Y and Z, and scale along world X, Y, Z.
# The creature faces -Y and its left is +X, so:
#   rot X +   leans a part above its joint forward, and swings a hanging part (arm, hand) backward
#   rot Y +   tips the top towards +X (its left); raises the right arm (at -X) sideways, lowers the left
#   rot Z +   turns counter-clockwise seen from above: the right shoulder comes forward, the left goes back
def key(rig, bone, frame, loc=None, rot=None, scale=None):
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


def pose(rig, frame, **bones):
    """Keys several bones at one frame: pose(rig, 20, Torso=dict(rot=(5, 0, 0)), ...)."""
    for bone, values in bones.items():
        key(rig, bone.replace("_", "."), frame, **values)


def idle(rig):
    """Slow breathing: the torso swells and leans back a little, the head nods, the arms drift out, the slug settles."""
    n = 72
    new_action(rig, "Idle", n)
    pose(rig, 36,
         Slug=dict(scale=(1.02, 1.02, 0.96)),
         Torso=dict(rot=(-2, 0, 0), scale=(1.03, 1.03, 1.02)),
         Head=dict(rot=(4, 0, 3)),
         Crown=dict(rot=(0, 0, -4)),
         Arm_R=dict(rot=(-3, 5, 0)),
         Arm_L=dict(rot=(3, -5, 0)),
         Hand_R=dict(rot=(-6, 0, 0)),
         Hand_L=dict(rot=(6, 0, 0)))


def run(rig):
    """A slug's heave: the tail stretches back and draws in, the torso leans into it, the arms swing against each other."""
    n = 48
    new_action(rig, "Run", n)
    for frame, side in ((0, 1), (24, -1), (48, 1)):
        pose(rig, frame,
             Torso=dict(rot=(10, 3 * side, -5 * side)),
             Head=dict(rot=(-6, -2 * side, 3 * side)),
             Arm_R=dict(rot=(-18 * side, 6, 0)),
             Arm_L=dict(rot=(18 * side, -6, 0)),
             Hand_R=dict(rot=(-10 * side, 0, 0)),
             Hand_L=dict(rot=(10 * side, 0, 0)))
    for frame in (12, 36):
        pose(rig, frame,
             Slug=dict(scale=(0.96, 1.12, 0.92)),
             Torso=dict(rot=(14, 0, 0), loc=(0, -0.15, -0.12)))
    for frame in (0, 24, 48):
        key(rig, "Slug", frame, scale=(1.02, 0.95, 1.04))


def melee(rig):
    """A slow wind-up of the fire fist over the shoulder, a sudden strike forward, a slow recovery."""
    n = 50
    new_action(rig, "Melee", n)
    pose(rig, 20,
         Torso=dict(rot=(-8, 4, -22)),
         Head=dict(rot=(-4, 0, 10)),
         Arm_R=dict(rot=(55, 35, 0)),
         Hand_R=dict(rot=(30, 0, 0)),
         Arm_L=dict(rot=(-15, -10, 0)),
         Slug=dict(scale=(1.03, 0.97, 0.97)))
    # The strike: six frames.
    pose(rig, 26,
         Torso=dict(rot=(16, -4, 20), loc=(0, -0.12, 0)),
         Head=dict(rot=(8, 0, -6)),
         Arm_R=dict(rot=(-75, 10, 0)),
         Hand_R=dict(rot=(-25, 0, 0)),
         Arm_L=dict(rot=(20, -12, 0)),
         Slug=dict(scale=(0.98, 1.08, 0.94)))


def projectile(rig):
    """The fists gather fire in front of the chest; the shot kicks the body back suddenly, then it settles slowly."""
    n = 44
    new_action(rig, "Projectile", n)
    pose(rig, 20,
         Torso=dict(rot=(6, 0, 0)),
         Head=dict(rot=(4, 0, 0)),
         Arm_R=dict(rot=(-45, -14, 0)),
         Arm_L=dict(rot=(-45, 14, 0)),
         Hand_R=dict(rot=(-20, 0, 0)),
         Hand_L=dict(rot=(-20, 0, 0)))
    # The recoil: four frames.
    pose(rig, 24,
         Torso=dict(rot=(-12, 0, 0), loc=(0, 0.3, 0)),
         Head=dict(rot=(-10, 0, 0)),
         Crown=dict(rot=(-6, 0, 0)),
         Arm_R=dict(rot=(-20, 10, 0)),
         Arm_L=dict(rot=(-20, -10, 0)),
         Hand_R=dict(rot=(10, 0, 0)),
         Hand_L=dict(rot=(10, 0, 0)),
         Slug=dict(scale=(1.04, 1.06, 0.92)))


def buff(rig):
    """Rears up slowly with its arms spread and its head thrown back, the crown flaring, then sinks back."""
    n = 60
    new_action(rig, "Buff", n)
    for frame, flare in ((20, 1.0), (40, 1.15)):
        pose(rig, frame,
             Slug=dict(scale=(1.04, 1.04, 0.92)),
             Torso=dict(rot=(-8, 0, 0), loc=(0, 0, 0.3), scale=(1, 1, 1.05)),
             Head=dict(rot=(-14, 0, 0)),
             Crown=dict(scale=flare),
             Arm_R=dict(rot=(-20, 40, 0)),
             Arm_L=dict(rot=(-20, -40, 0)),
             Hand_R=dict(rot=(-10, 0, 0)),
             Hand_L=dict(rot=(-10, 0, 0)))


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
    fbx_path = args[0]
    scene = bpy.context.scene
    scene.render.fps = FPS

    rig = bpy.data.objects.get(RIG_NAME) or build_rig()
    parts = [bpy.data.objects[name] for name in PARTS]
    for make in (idle, run, melee, projectile, buff):
        make(rig)

    scene.frame_start, scene.frame_end = 0, 72
    export(rig, parts, fbx_path)
    bpy.ops.wm.save_mainfile()
    print("FIRE ELEMENTAL DONE", [a.name for a in bpy.data.actions])


if __name__ == "__main__":
    main()
