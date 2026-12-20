"""
Sym water elemental: rig and animations for SymWaterElemental.blend (the user's model).

Run headless on the .blend (it is saved in place; Blender keeps the previous file as .blend1), optionally exporting
the FBX the game uses:
  blender -b "SymWaterElemental.blend" --factory-startup --python Tools/Blender/sym_water_elemental.py -- [<export.fbx>]

Once (the file has no rig yet), it rigs the model:
  - Rigid parts hang from their own bone: puddle, Cone (base), body, heart, head, headcore.
  - The two rings (ring1 low, ring2 high) are open coils with a pointed tip at each end. Each is skinned to two
    bone chains (Ring1.L.1-4, Ring1.R.1-4, ...) running from the point opposite its gap out to its two tips, under a
    control bone at the ring's centre (Ring1, Ring2) that turns and tilts the whole ring. Unrolled, the chains are
    four arms.
  - The four claw crystals hang from Claw bones under Orbit1 / Orbit2 (they swirl round the rings), and each has a
    Child Of constraint ("ToTip") to one ring tip: its influence, keyed per action, carries the crystal out to the
    tip, pointing along the arm, for the melee and the projectile.
Every run (re)keys the actions, in few keys with slow eases; only the melee strike and the projectile recoil are
sudden:
  - Idle, Run: the rings swirl (whole turns, so they loop) and wobble; the crystals swirl round in them.
  - Buff: the rings swirl chaotically, tilting and swelling and shrinking out of step; the heart and core pulse.
  - Melee: the rings turn their gaps forward, the crystals go to the tips, and the rings unroll into four arms that
    rear back and lash down and forward like a breaking wave, then coil back up.
  - Projectile: the crystals go to the tips; the upper ring unrolls into two arms that aim forward and are kicked
    up by the shot while the lower ring tilts its tips at the target.
Front is -Y (Blender's front view, which the FBX export turns into Unity's +Z).
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 24
RIG_NAME = "SymWaterRig"
CONTROL_LENGTH = 0.4
CHAIN = 4  # bones per arm
RINGS = {"Ring1": "ring1", "Ring2": "ring2"}
RIGID = {  # part -> (bone, joint, parent bone)
    "puddle": ("Puddle", (0, 0, 0), "Root"),
    "Cone": ("Base", (0, 0, 0), "Root"),
    "body": ("Body", (0, 0, 1.0), "Root"),
    "heart": ("Heart", (-0.05, 0.02, 4.1), "Body"),
    "head": ("Head", (0, 0, 5.5), "Body"),
    "headcore": ("HeadCore", (0, 0, 6.42), "Head"),
}
CRYSTALS = ["clawcrystals", "clawcrystals.003", "clawcrystals.001", "clawcrystals.002"]  # the first two ride ring1


# --------------------------------------------------------------------------------------------------------------- rig
def ring_layout(ob):
    """Centre, centreline radius, the angle opposite its gap and its two tips (apex position, angle) of a ring."""
    centre = ob.matrix_world.translation.copy()
    world = [ob.matrix_world @ v.co for v in ob.data.vertices]
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    apexes = [world[v.index] for v in bm.verts if len(v.link_edges) > 4]
    bm.free()
    flat = [Vector((p.x - centre.x, p.y - centre.y)).length for p in world]
    radius = (min(flat) + max(flat)) / 2
    tips = [(p, math.degrees(math.atan2(p.y - centre.y, p.x - centre.x)) % 360) for p in apexes]
    gap = math.degrees(math.atan2(sum(math.sin(math.radians(a)) for _, a in tips),
                                  sum(math.cos(math.radians(a)) for _, a in tips)))
    return centre, radius, (gap + 180) % 360, tips


def on_ring(centre, radius, angle):
    a = math.radians(angle)
    return Vector((centre.x + radius * math.cos(a), centre.y + radius * math.sin(a), centre.z))


def build_rig():
    O = bpy.data.objects
    parts = [O[n] for n in list(RIGID) + list(RINGS.values()) + CRYSTALS]
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    layouts = {bone: ring_layout(O[obj]) for bone, obj in RINGS.items()}

    rig = bpy.data.objects.new(RIG_NAME, bpy.data.armatures.new(RIG_NAME))
    bpy.context.scene.collection.objects.link(rig)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones

    def upright(name, head, parent):
        b = bones.new(name)
        b.head = Vector(head)
        b.tail = Vector(head) + Vector((0, 0, CONTROL_LENGTH))  # points up, roll 0: see key()
        b.roll = 0
        b.use_deform = False
        if parent:
            b.parent = bones[parent]
        return b

    upright("Root", (0, 0, 0), None)
    for bone, joint, parent in RIGID.values():
        upright(bone, joint, parent)
    chains = {}
    for ring, (centre, radius, middle, tips) in layouts.items():
        upright(ring, centre, "Body")
        upright(ring.replace("Ring", "Orbit"), centre, "Body")
        for side in ("L", "R"):
            # L runs clockwise from the middle (round by +X once the gap faces forward), R counter-clockwise.
            sign = -1 if side == "L" else 1
            tip, tip_angle = min(tips, key=lambda t: (sign * (t[1] - middle)) % 360)
            span = (sign * (tip_angle - middle)) % 360
            joints = [on_ring(centre, radius, middle + sign * span * k / CHAIN) for k in range(CHAIN)] + [tip]
            names = []
            for k in range(CHAIN):
                b = bones.new(f"{ring}.{side}.{k + 1}")
                b.head, b.tail = joints[k], joints[k + 1]
                b.align_roll(Vector((0, 0, 1)))
                b.parent = bones[names[-1]] if names else bones[ring]
                b.use_connect = bool(names)
                names.append(b.name)
            chains[(ring, side)] = (names, sign, span)
    for i, crystal in enumerate(CRYSTALS):
        ob = O[crystal]
        upright(f"Claw{i + 1}", ob.matrix_world.translation, "Orbit1" if i < 2 else "Orbit2")
    bpy.ops.object.mode_set(mode="OBJECT")

    # Rigid parts and crystals ride their bones.
    def hang(ob, bone):
        world = ob.matrix_world.copy()
        ob.parent = rig
        ob.parent_type = "BONE"
        ob.parent_bone = bone
        ob.matrix_parent_inverse = Matrix.Identity(4)
        bpy.context.view_layer.update()
        ob.matrix_world = world

    for part, (bone, _, _) in RIGID.items():
        hang(O[part], bone)
    for i, crystal in enumerate(CRYSTALS):
        hang(O[crystal], f"Claw{i + 1}")

    # Rings are skinned to their chains, blended across each joint and across the middle where the two arms meet.
    for ring, obj in RINGS.items():
        ob = O[obj]
        centre, radius, middle, tips = layouts[ring]
        world = ob.matrix_world.copy()
        ob.data.transform(world)
        ob.matrix_world = Matrix.Identity(4)
        ob.parent = rig
        ob.parent_type = "OBJECT"
        ob.matrix_parent_inverse = Matrix.Identity(4)
        mod = ob.modifiers.new("Armature", "ARMATURE")
        mod.object = rig
        groups = {}
        for side in ("L", "R"):
            for name in chains[(ring, side)][0]:
                groups[name] = ob.vertex_groups.new(name=name)
        for v in ob.data.vertices:
            angle = math.degrees(math.atan2(v.co.y - centre.y, v.co.x - centre.x)) % 360
            weights = {}
            for side, other in (("L", "R"), ("R", "L")):
                names, sign, span = chains[(ring, side)]
                d = (sign * (angle - middle)) % 360
                if d > span + 8:
                    continue
                u = min(d / span * CHAIN, CHAIN - 1e-4)
                i, f = int(u), u - int(u)
                w_prev = max(0.0, 0.5 - 2 * f)
                w_next = max(0.0, 2 * (f - 0.75)) if i < CHAIN - 1 else 0.0
                weights[names[i]] = weights.get(names[i], 0) + 1 - w_prev - w_next
                if w_prev:
                    before = names[i - 1] if i > 0 else chains[(ring, other)][0][0]
                    weights[before] = weights.get(before, 0) + w_prev
                if w_next:
                    weights[names[i + 1]] = weights.get(names[i + 1], 0) + w_next
                break
            total = sum(weights.values())
            for name, w in weights.items():
                groups[name].add([v.index], w / total, "REPLACE")

    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION" if pb.bone.use_connect or ".L." in pb.name or ".R." in pb.name else "YXZ"

    # The crystals' way to the tips: Child Of each tip bone, the crystal standing on the tip pointing along the arm.
    bpy.context.view_layer.update()
    free_tips = {"Ring1": ["Ring1.L.4", "Ring1.R.4"], "Ring2": ["Ring2.L.4", "Ring2.R.4"]}
    for i, crystal in enumerate(CRYSTALS):
        ob = O[crystal]
        claw = rig.pose.bones[f"Claw{i + 1}"]
        candidates = free_tips["Ring1" if i < 2 else "Ring2"]
        tip = rig.pose.bones[tips_for(rig, ob, candidates)]
        candidates.remove(tip.name)
        corners = [ob.matrix_world @ v.co for v in ob.data.vertices]
        base = Vector((sum(c.x for c in corners) / len(corners), sum(c.y for c in corners) / len(corners),
                       min(c.z for c in corners)))
        along = (tip.tail - tip.head).normalized()
        turn = Vector((0, 0, 1)).rotation_difference(along).to_matrix().to_4x4()
        wanted_object = Matrix.Translation(tip.tail - along * 0.15) @ turn @ Matrix.Translation(-base) @ ob.matrix_world
        wanted_claw = wanted_object @ ob.matrix_world.inverted() @ claw.bone.matrix_local
        con = claw.constraints.new("CHILD_OF")
        con.name = "ToTip"
        con.target = rig
        con.subtarget = tip.name
        con.inverse_matrix = tip.bone.matrix_local.inverted() @ wanted_claw @ claw.bone.matrix_local.inverted()
        con.influence = 0
    return rig


def tips_for(rig, ob, candidates):
    """The tip bone nearest a crystal (each crystal goes to the tip at its own side)."""
    here = ob.matrix_world.translation
    return min(candidates, key=lambda n: (rig.pose.bones[n].tail - here).length)


# ------------------------------------------------------------------------------------------------------- animation
# Upright bones (rotation mode YXZ, roll 0): key() takes world-axis values: loc in metres, rot in degrees about world
# X (a part above its joint leans forward with +; a level ring's front dips with +), Y (tips toward +X, its left) and
# Z (turns counter-clockwise seen from above), scale along world X, Y, Z.
def key(rig, bone, frame, loc=None, rot=None, scale=None):
    pb = rig.pose.bones[bone]
    if loc is not None:
        x, y, z = loc
        pb.location = (x, z, -y)
        pb.keyframe_insert("location", frame=frame)
    if rot is not None:
        rx, ry, rz = (math.radians(a) for a in rot)
        pb.rotation_euler = (rx, rz, -ry)
        pb.keyframe_insert("rotation_euler", frame=frame)
    if scale is not None:
        sx, sy, sz = (scale, scale, scale) if isinstance(scale, (int, float)) else scale
        pb.scale = (sx, sz, sy)
        pb.keyframe_insert("scale", frame=frame)


def linear_spin(rig, bones):
    """Spins (world Z, the bone's own Y channel) go at an even pace, so whole turns loop without easing."""
    for curve in rig.animation_data.action.fcurves:
        if curve.array_index == 1 and curve.data_path.endswith("rotation_euler") and any(f'"{b}"' in curve.data_path for b in bones):
            for point in curve.keyframe_points:
                point.interpolation = "LINEAR"


def tip_influence(rig, frame, value):
    for i in range(4):
        con = rig.pose.bones[f"Claw{i + 1}"].constraints["ToTip"]
        con.influence = value
        con.keyframe_insert("influence", frame=frame)


def chain_names(ring, side):
    return [f"{ring}.{side}.{k + 1}" for k in range(CHAIN)]


def key_chains_rest(rig, frame, rings=("Ring1", "Ring2")):
    for ring in rings:
        for side in ("L", "R"):
            for name in chain_names(ring, side):
                pb = rig.pose.bones[name]
                pb.rotation_quaternion = Quaternion()
                pb.keyframe_insert("rotation_quaternion", frame=frame)
                last_quaternion[name] = Quaternion()


def pose_arm(rig, ring, side, frame, offsets):
    """Lays an arm through points given as offsets (x to its own side, -y forward, z up) from its ring's centre, in
    the body's frame, so the arms lean with the body. Bones keep their length; each swings from where its parent
    carries it to point at its next point, without twisting (so the skin never pinches).
    The body and ring must already be keyed at this frame: the pose is read back from the animation."""
    bpy.context.scene.frame_set(frame)
    body = rig.pose.bones["Body"]
    body_turn = body.matrix.to_3x3() @ body.bone.matrix_local.to_3x3().inverted()
    centre = rig.pose.bones[ring].head.copy()
    sign = 1 if side == "L" else -1
    for name, (x, y, z) in zip(chain_names(ring, side), offsets):
        pb = rig.pose.bones[name]
        target = centre + body_turn @ Vector((sign * x, y, z))
        carried = pb.parent.matrix @ pb.parent.bone.matrix_local.inverted() @ pb.bone.matrix_local
        head = carried.translation
        unturned = carried.to_3x3().normalized()
        swing = unturned.col[1].rotation_difference(target - head).to_matrix()
        pb.matrix = Matrix.Translation(head) @ (swing @ unturned).to_4x4()
        q = pb.rotation_quaternion.copy()
        previous = last_quaternion.get(name)
        if previous is not None and previous.dot(q) < 0:
            q.negate()  # the short way round from the previous key
        pb.rotation_quaternion = q
        last_quaternion[name] = q
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        bpy.context.view_layer.update()  # the next bone hangs from this one


last_quaternion = {}
CONTROLS = ["Root", "Puddle", "Base", "Body", "Heart", "Head", "HeadCore", "Ring1", "Ring2", "Orbit1", "Orbit2",
            "Claw1", "Claw2", "Claw3", "Claw4"]
GAP_FORWARD = {}  # ring -> spin (degrees) that turns its gap to face forward


def new_action(rig, name, length):
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    last_quaternion.clear()
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.rotation_quaternion = Quaternion()
        pb.scale = (1, 1, 1)
    # Every bone starts and ends at rest, so clips blend into each other and loops close.
    for frame in (0, length):
        for bone in CONTROLS:
            key(rig, bone, frame, loc=(0, 0, 0), rot=(0, 0, 0), scale=1)
        key_chains_rest(rig, frame)
        tip_influence(rig, frame, 0)
    return action


def swirl(rig, n, turns, wobble):
    """The rings and the crystals turning, whole turns over the clip, the rings tilting by `wobble` (frame: tilts)."""
    for bone, t in turns.items():
        for frame in sorted({0, n, *wobble.get(bone, {})}):
            tilt = wobble.get(bone, {}).get(frame, (0, 0))
            key(rig, bone, frame, rot=(tilt[0], tilt[1], 360 * t * frame / n))
    linear_spin(rig, list(turns))


def idle(rig):
    n = 96
    new_action(rig, "Idle", n)
    swirl(rig, n, {"Ring1": 1, "Ring2": -1, "Orbit1": 2, "Orbit2": -2},
          {"Ring1": {24: (3, -2), 48: (0, 3), 72: (-3, -1)}, "Ring2": {24: (-2, 3), 48: (3, 0), 72: (-1, -3)}})
    key(rig, "Body", 48, loc=(0, 0, 0.08))
    key(rig, "Head", 30, rot=(3, -2, 4))
    key(rig, "Head", 70, rot=(-2, 2, -4))
    key(rig, "Heart", 48, scale=1.1)
    for frame in (24, 72):
        key(rig, "HeadCore", frame, scale=1.18)
    key(rig, "Puddle", 48, scale=(1.04, 1.04, 1))


def run(rig):
    n = 40
    new_action(rig, "Run", n)
    for frame in (0, 20, n):
        key(rig, "Body", frame, rot=(10, 0, 0), loc=(0, 0, 0.05 if frame == 20 else 0))
        key(rig, "Head", frame, rot=(-6, 0, 0))
        key(rig, "Puddle", frame, scale=(0.95, 1.12, 1) if frame == 20 else (0.98, 1.05, 1))
    swirl(rig, n, {"Ring1": 1, "Ring2": -1, "Orbit1": 2, "Orbit2": -2},
          {"Ring1": {0: (-7, 3), 20: (-10, -3), 40: (-7, 3)}, "Ring2": {0: (-6, -3), 20: (-9, 3), 40: (-6, -3)}})


def buff(rig):
    n = 60
    new_action(rig, "Buff", n)
    swirl(rig, n, {"Ring1": 2, "Ring2": -2, "Orbit1": 3, "Orbit2": -3},
          {"Ring1": {15: (14, -10), 30: (-16, 8), 45: (10, 14)}, "Ring2": {15: (-12, 12), 30: (15, -9), 45: (-10, -14)}})
    for bone, sizes in (("Ring1", {15: 1.25, 30: 0.82, 45: 1.2}), ("Ring2", {15: 0.85, 30: 1.25, 45: 0.88})):
        orbit = bone.replace("Ring", "Orbit")
        for frame, size in sizes.items():
            key(rig, bone, frame, scale=size)
            key(rig, orbit, frame, scale=size)
    key(rig, "Body", 30, loc=(0, 0, 0.2))
    key(rig, "Head", 30, rot=(-8, 0, 0))
    key(rig, "Heart", 30, scale=1.35)
    for frame in (15, 45):
        key(rig, "HeadCore", frame, scale=1.4)


def turn_gaps_forward(rig, frame, tilt=(0, 0)):
    for ring in ("Ring1", "Ring2"):
        key(rig, ring, frame, rot=(tilt[0], tilt[1], GAP_FORWARD[ring]))


# Arm shapes: offsets of joints 1-4 from the ring's centre (x out to the arm's side, -y forward, z up). Each arm's
# root stays at the back of its ring, where its two halves meet.
UPPER_REAR = [(1.8, 1.7, 0.3), (2.6, 0.6, 1.6), (2.2, 0.4, 3.3), (1.4, 1.4, 4.2)]      # reared up, curling back
UPPER_CRASH = [(1.8, 1.6, 0.2), (2.4, -0.1, 0.6), (1.9, -1.8, -0.2), (1.2, -2.8, -1.8)]  # breaking down in front
UPPER_FOLLOW = [(1.8, 1.6, 0.2), (2.3, -0.2, 0.3), (1.7, -1.7, -0.8), (1.0, -2.3, -2.6)]  # the tips crack down
LOWER_COCK = [(1.4, 1.3, 0.1), (2.6, 0.7, 0.4), (3.4, -0.3, 0.9), (3.4, -1.5, 1.6)]     # drawn out to the sides
LOWER_LASH = [(1.4, 1.2, 0.0), (2.1, 0.0, 0.0), (1.9, -1.4, 0.0), (0.9, -2.4, -0.2)]     # whipping in in front
LOWER_FOLLOW = [(1.4, 1.2, 0.0), (2.0, -0.1, -0.1), (1.3, -1.3, -0.2), (0.0, -1.9, -0.3)]  # the tips cross
UPPER_AIM = [(1.6, 1.2, 0.2), (1.6, -0.6, 0.3), (0.9, -2.3, 0.4), (0.2, -4.0, 0.5)]     # a spear at the target
UPPER_KICK = [(1.8, 1.6, 0.3), (2.4, 0.1, 0.8), (1.8, -1.3, 1.6), (0.9, -2.2, 2.6)]      # kicked up by the shot


def arms(rig, frame, upper, lower=None):
    for side in ("L", "R"):
        pose_arm(rig, "Ring2", side, frame, upper)
        if lower:
            pose_arm(rig, "Ring1", side, frame, lower)


def melee(rig):
    n = 50
    new_action(rig, "Melee", n)
    # Turn the gaps to the foe and send the crystals to the tips.
    turn_gaps_forward(rig, 12)
    key_chains_rest(rig, 12)
    tip_influence(rig, 12, 1)
    key(rig, "Body", 12, rot=(-4, 0, 0))
    # Rear up: the upper arms rise and curl back over the head, the lower ones draw out wide.
    turn_gaps_forward(rig, 22)
    key(rig, "Body", 22, rot=(-9, 0, 0), loc=(0, 0.1, 0.1))
    key(rig, "Head", 22, rot=(-8, 0, 0))
    arms(rig, 22, UPPER_REAR, LOWER_COCK)
    # The wave breaks: five frames.
    turn_gaps_forward(rig, 27)
    key(rig, "Body", 27, rot=(14, 0, 0), loc=(0, -0.2, -0.05))
    key(rig, "Head", 27, rot=(8, 0, 0))
    arms(rig, 27, UPPER_CRASH, LOWER_LASH)
    turn_gaps_forward(rig, 31)
    key(rig, "Body", 31, rot=(16, 0, 0), loc=(0, -0.25, -0.08))
    arms(rig, 31, UPPER_FOLLOW, LOWER_FOLLOW)
    key(rig, "Puddle", 31, scale=(1.12, 1.15, 1))
    # Slowly coil back into rings, then turn back as the crystals return to their swirl.
    turn_gaps_forward(rig, 40)
    key_chains_rest(rig, 40)
    tip_influence(rig, 40, 1)
    key(rig, "Body", 40, rot=(0, 0, 0), loc=(0, 0, 0))


def projectile(rig):
    n = 44
    new_action(rig, "Projectile", n)
    turn_gaps_forward(rig, 12)
    key_chains_rest(rig, 12)
    tip_influence(rig, 12, 1)
    # Aim: the upper arms reach forward, tips together; the lower ring lifts its tips at the target.
    turn_gaps_forward(rig, 20)
    key(rig, "Ring1", 20, rot=(-10, 0, GAP_FORWARD["Ring1"]))
    key(rig, "Body", 20, rot=(5, 0, 0))
    key(rig, "Heart", 20, scale=1.2)
    for side in ("L", "R"):
        pose_arm(rig, "Ring2", side, 20, UPPER_AIM)
    # The shot kicks: four frames.
    key(rig, "Ring2", 24, rot=(0, 0, GAP_FORWARD["Ring2"]))
    key(rig, "Ring1", 24, rot=(-18, 0, GAP_FORWARD["Ring1"]))
    key(rig, "Body", 24, rot=(-10, 0, 0), loc=(0, 0.25, 0))
    key(rig, "Head", 24, rot=(-8, 0, 0))
    key(rig, "Heart", 24, scale=0.9)
    for side in ("L", "R"):
        pose_arm(rig, "Ring2", side, 24, UPPER_KICK)
    # Settle back into rings.
    turn_gaps_forward(rig, 34)
    key_chains_rest(rig, 34)
    tip_influence(rig, 34, 1)
    key(rig, "Body", 34, rot=(0, 0, 0), loc=(0, 0, 0))


# ------------------------------------------------------------------------------------------------------------ export
def export(rig, path):
    """The rig, the rigid parts and the skinned rings, every action as a clip (the crystals' Child Of baked in)."""
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for ob in bpy.data.objects:
        if ob.parent == rig and ob.type == "MESH":
            ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
        armature_nodetype="NULL", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, bake_anim_step=1.0,
        apply_scale_options="FBX_SCALE_NONE", use_armature_deform_only=False, path_mode="STRIP")


# -------------------------------------------------------------------------------------------------------------- main
def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = bpy.data.objects.get(RIG_NAME) or build_rig()
    bpy.context.view_layer.objects.active = rig
    rig.data.pose_position = "POSE"
    for ring in ("Ring1", "Ring2"):
        # The spin that brings the ring's gap (opposite its chains' roots) round to the front (-Y).
        bone = rig.data.bones[f"{ring}.L.1"]
        centre = rig.data.bones[ring].head_local
        root = bone.head_local - centre
        middle = math.degrees(math.atan2(root.y, root.x))
        GAP_FORWARD[ring] = (90 - middle + 180) % 360 - 180
    for make in (idle, run, buff, melee, projectile):
        make(rig)
    rig.animation_data.action = bpy.data.actions["Idle"]
    scene.frame_start, scene.frame_end = 0, 96
    scene.frame_set(0)
    if args:
        export(rig, args[0])
    bpy.ops.wm.save_mainfile()
    print("SYM WATER DONE", sorted(a.name for a in bpy.data.actions), GAP_FORWARD)


if __name__ == "__main__":
    main()
