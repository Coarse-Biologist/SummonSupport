"""
Lava elemental (the fire boss): clips named for the creature setup tool, an Idle, and the FBX export.

Run headless on the model's .blend; the file itself is left as it is (nothing is saved):
  blender -b "lavaElementalAdv.blend" --python Tools/Blender/lava_elemental_boss.py -- <export.fbx>

What it does, in memory:
  - Actions, renamed to what the creature setup tool looks for (CreatureFromMeshSetup):
        MoveForward -> Run, Melee -> Melee, slam.001 -> Melee2, projectile/FireBreath -> Projectile,
        Buff/SpecialAbilitiy -> Buff (played as SpecialAbility)
    and the one-frame leftovers (Armature, Armature.001) are dropped.
  - Idle: the walk's first pose, breathing: the spine rocks a little, the head nods, the lava tail sways.
  - The body's Geometry Nodes modifier has no node group, so it is removed; the empty Cylinder is not exported.

Front is -Y (the head points that way), which the FBX export turns into Unity's +Z.
"""
import math
import sys

import bpy
from mathutils import Quaternion

FPS = 24
RIG_NAME = "Armature"
BODY_NAME = "LavaElemental"

RENAMES = {
    "MoveForward": "Run",
    "Melee": "Melee",
    "slam.001": "Melee2",
    "projectile/FireBreath": "Projectile",
    "Buff/SpecialAbilitiy": "Buff",
}
LEFTOVERS = ("Armature", "Armature.001")

IDLE_FRAMES = 72  # a three second breath
# Bone -> (local axis, degrees either way, phase in turns): how far each part moves as it breathes.
IDLE_SWAY = {
    "spine2": ((1.0, 0.0, 0.0), 2.0, 0.0),
    "spine3": ((1.0, 0.0, 0.0), 2.5, 0.05),
    "neck": ((1.0, 0.0, 0.0), 2.0, 0.1),
    "head": ((1.0, 0.0, 0.0), 3.0, 0.15),
    "shoulder_r": ((0.0, 0.0, 1.0), 2.0, 0.1),
    "shoulder_l": ((0.0, 0.0, 1.0), -2.0, 0.1),
    "lavatail1": ((0.0, 0.0, 1.0), 4.0, 0.0),
    "lavaTale2": ((0.0, 0.0, 1.0), 5.0, 0.12),
    "lavaTale3": ((0.0, 0.0, 1.0), 6.0, 0.24),
}


def prepare_actions():
    for name in LEFTOVERS:
        if name in bpy.data.actions:
            bpy.data.actions.remove(bpy.data.actions[name])
    for old, new in RENAMES.items():
        bpy.data.actions[old].name = new


def pose_at(action, bone, frame):
    """The bone's location, rotation and scale in the action at a frame (rest values where it has no curve)."""
    def value(path, index, default):
        curve = action.fcurves.find(f'pose.bones["{bone}"].{path}', index=index)
        return curve.evaluate(frame) if curve else default

    location = [value("location", i, 0.0) for i in range(3)]
    rotation = Quaternion([value("rotation_quaternion", i, 1.0 if i == 0 else 0.0) for i in range(4)])
    scale = [value("scale", i, 1.0) for i in range(3)]
    return location, rotation.normalized(), scale


def build_idle(rig):
    base = bpy.data.actions["Run"]
    idle = bpy.data.actions.new("Idle")
    idle.use_fake_user = True
    rig.animation_data.action = idle
    for frame in range(0, IDLE_FRAMES + 1, 6):
        turn = frame / IDLE_FRAMES
        for pose_bone in rig.pose.bones:
            location, rotation, scale = pose_at(base, pose_bone.name, 0)
            sway = IDLE_SWAY.get(pose_bone.name)
            if sway:
                axis, degrees, phase = sway
                angle = math.radians(degrees) * math.sin(2.0 * math.pi * (turn + phase))
                rotation = rotation @ Quaternion(axis, angle)
            pose_bone.location = location
            pose_bone.rotation_quaternion = rotation
            pose_bone.scale = scale
            for path in ("location", "rotation_quaternion", "scale"):
                pose_bone.keyframe_insert(path, frame=frame)
    rig.animation_data.action = None


def export(rig, body, path):
    body.animation_data_clear()  # it carried the walk's action, which only fits the rig
    for modifier in [m for m in body.modifiers if m.type == "NODES" and m.node_group is None]:
        body.modifiers.remove(modifier)
    for track in rig.animation_data.nla_tracks:
        track.mute = True
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
        armature_nodetype="NULL", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, bake_anim_step=1.0,
        apply_scale_options="FBX_SCALE_NONE", use_armature_deform_only=False, path_mode="STRIP")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    fbx_path = args[0]
    bpy.context.scene.render.fps = FPS
    rig = bpy.data.objects[RIG_NAME]
    body = bpy.data.objects[BODY_NAME]
    prepare_actions()
    build_idle(rig)
    export(rig, body, fbx_path)


main()
