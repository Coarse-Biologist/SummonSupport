"""
Player ability animations, authored procedurally on the HumanMale_Character rig.

Run inside Blender (Scripting tab: open this file and press Run Script), or from Python with
    path = r"<project>/Tools/Blender/player_ability_animations.py"
    exec(open(path).read(), {"__file__": path, "__name__": "__main__"})

It imports the player model if the scene has no "Armature", builds one action per clip from the key poses below,
saves PlayerAbilityAnims.blend next to this script and exports every clip to
Assets/Animation/Animations/PlayerAbilityAnims.fbx (Unity imports it as Humanoid, avatar from the player model).

How poses are written
- Every pose is a set of rotations away from the rig's T-pose, in the T-pose's own axes:
    P = pitch about the character's left axis (+ tips the top of a bone forward; on a T-pose arm it twists the arm)
    Y = yaw about up (+ turns toward the character's left)
    R = roll about forward (+ tips the top of a bone toward the character's right)
  A list of (axis, degrees) is applied first to last. Children follow their parents.
- Arms and legs are written once, as for the LEFT side; limb() mirrors them for the right side.
  Left arm: R- lowers it, Y- swings it forward, Y+ back, R+ raises it; P-90 first turns it so the elbow bends upward.
  Elbows bend with Y-. Wrists: R+ lifts the fingers. Legs: hip P- lifts the thigh forward, knee P+ bends,
  ankle P+ points the toes, hip R+ spreads the leg out.
- Thighs are given in the world frame: the pelvis rotation (Root_M) is taken out of them, so the legs stay where
  they are written however the body leans.
- '_loc' moves the pelvis (cm; x = character left, y = up, z = forward). 'curl_L' / 'curl_R' close the fingers.
- Upper-body clips (casts, beam, buff, turret) play on the upper-body layer, so only their spine, head and arms show.

Unity import (kept in PlayerAbilityAnims.fbx.meta): Humanoid, avatar created from this file using the player
model's (HumanMale_Character) bone mapping and T-pose, root motion baked into the pose, BeamChannel and ChargeLoop
looping. A clip added here must also be added to the importer's clip list; a clip whose length changes needs its
frame range updated there. The new states in LowPolyHumanAnimator are named after their clips.
"""
import math
import os
import bpy
from mathutils import Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", ".."))
MODEL = os.path.join(PROJECT, "Assets/Z_GetThisCornOutOfMyFace/Z_Blink/Art/Characters/LowPoly/FREE_HumanLowPoly/Meshes_Humans/HumanMale_Character.fbx")
EXPORT = os.path.join(PROJECT, "Assets/Animation/Animations/PlayerAbilityAnims.fbx")
BLEND = os.path.join(HERE, "PlayerAbilityAnims.blend")
FPS = 30

AX = {"P": Vector((1, 0, 0)), "Y": Vector((0, 1, 0)), "R": Vector((0, 0, 1))}
FINGER_BONES = [f"{f}Finger{i}" for f in ("Index", "Middle", "Ring", "Pinky") for i in (1, 2, 3)]
# The rig's T-pose arms angle 18 degrees backward with an 18 degree bend at the elbow. Every pose is written as
# if the arms pointed straight out sideways, and this is put in front of what is written (left side; mirrored).
REST_FIX = {"Shoulder": [("Y", -18)], "Elbow": [("Y", 18)]}
LIMB_NAMES = {"sc": "Scapula", "sh": "Shoulder", "el": "Elbow", "wr": "Wrist",
              "hip": "Hip", "kn": "Knee", "an": "Ankle", "toe": "Toes"}


# ---------------------------------------------------------------- pose helpers
def mirror_spec(spec):
    return [(a, d if a == "P" else -d) for a, d in spec]


def other_side(name):
    if name.endswith("_L"): return name[:-2] + "_R"
    if name.endswith("_R"): return name[:-2] + "_L"
    return name


def mirror(pose):
    out = {}
    for k, v in pose.items():
        if k == "_loc": out[k] = (-v[0], v[1], v[2])
        elif k == "curl_L": out["curl_R"] = v
        elif k == "curl_R": out["curl_L"] = v
        else: out[other_side(k)] = mirror_spec(v)
    return out


def limb(side, curl=None, **bones):
    """Bones of one arm or leg, written as for the left side."""
    out = {}
    for key, spec in bones.items():
        out[f"{LIMB_NAMES[key]}_{side}"] = spec if side == "L" else mirror_spec(spec)
    if curl is not None: out[f"curl_{side}"] = curl
    return out


def arms(curl=None, **bones):
    """The same arm pose on both sides."""
    return {**limb("L", curl, **bones), **limb("R", curl, **bones)}


def legs(**bones):
    return {**limb("L", **bones), **limb("R", **bones)}


def pose(*parts):
    """NEUTRAL with the given parts laid over it, later parts winning."""
    out = dict(NEUTRAL)
    for p in parts: out.update(p)
    return out


def body(root=(), loc=(0, -2, 0), s1=(), s2=(), ch=(), nk=(), hd=()):
    return {"Root_M": list(root), "_loc": loc, "Spine1_M": list(s1), "Spine2_M": list(s2),
            "Chest_M": list(ch), "Neck_M": list(nk), "Head_M": list(hd)}


# ---------------------------------------------------------------- neutral stance
NEUTRAL = {
    **body(s1=[("P", 4)], s2=[("P", 3)], ch=[("P", 2)], nk=[("P", -4)], hd=[("P", -3)]),
    **arms(curl=25, sh=[("R", -72), ("Y", 4)], el=[("Y", -22)], wr=[]),
    **legs(hip=[("P", -6), ("R", 3)], kn=[("P", 12)], an=[("P", -6)]),
}

# ---------------------------------------------------------------- cast projectile (right hand; left is mirrored)
CAST_WINDUP = pose(
    body(s1=[("P", 2), ("Y", -8)], s2=[("Y", -10)], ch=[("P", -4), ("Y", -14)], nk=[("Y", 14)], hd=[("P", -2), ("Y", 14)]),
    limb("R", curl=15, sh=[("P", -90), ("R", -5), ("Y", 45)], el=[("Y", -115)], wr=[("R", 20)]),
    limb("L", curl=45, sh=[("R", -25), ("Y", -65)], el=[("Y", -20)]),
)
CAST_RELEASE = pose(
    body(s1=[("P", 6), ("Y", 8)], s2=[("P", 6), ("Y", 12)], ch=[("P", 6), ("Y", 16)], nk=[("P", -6), ("Y", -16)], hd=[("P", -6), ("Y", -18)]),
    limb("R", curl=0, sh=[("P", -30), ("R", -2), ("Y", -85)], el=[("Y", -8)], wr=[("R", 45)]),
    limb("L", curl=60, sh=[("R", -62), ("Y", 22)], el=[("Y", -85)]),
)
CAST_FOLLOW = pose(
    body(s1=[("P", 8), ("Y", 10)], s2=[("P", 8), ("Y", 14)], ch=[("P", 8), ("Y", 20)], nk=[("P", -8), ("Y", -20)], hd=[("P", -8), ("Y", -22)]),
    limb("R", curl=0, sh=[("P", -20), ("R", -12), ("Y", -88)], el=[("Y", -14)], wr=[("R", 35)]),
    limb("L", curl=60, sh=[("R", -62), ("Y", 22)], el=[("Y", -85)]),
)
CAST_RECOVER = pose(
    body(s1=[("P", 6), ("Y", 4)], s2=[("P", 5), ("Y", 6)], ch=[("P", 4), ("Y", 8)], nk=[("P", -6), ("Y", -8)], hd=[("P", -4), ("Y", -10)]),
    limb("R", curl=15, sh=[("P", -10), ("R", -32), ("Y", -58)], el=[("Y", -32)], wr=[("R", 15)]),
    limb("L", curl=40, sh=[("R", -66), ("Y", 8)], el=[("Y", -55)]),
)
CAST_R = [(0, NEUTRAL), (4, CAST_WINDUP), (7, CAST_RELEASE), (10, CAST_FOLLOW), (14, CAST_RECOVER), (20, NEUTRAL)]

# ---------------------------------------------------------------- throw turret (two-handed heave)
TURRET_GATHER = pose(
    body(s1=[("P", 14), ("Y", -6)], s2=[("P", 14), ("Y", -6)], ch=[("P", 10), ("Y", -6)], nk=[("P", -12)], hd=[("P", -12)]),
    arms(curl=55, sh=[("R", -78), ("Y", -40)], el=[("Y", -45)]),
)
TURRET_LOAD = pose(
    body(s1=[("P", 18), ("Y", -10)], s2=[("P", 16), ("Y", -10)], ch=[("P", 12), ("Y", -10)], nk=[("P", -14), ("Y", 8)], hd=[("P", -14), ("Y", 8)]),
    arms(curl=65, sh=[("R", -85), ("Y", -10)], el=[("Y", -45)]),
)
TURRET_HEAVE = pose(
    body(s1=[("P", -4), ("Y", 4)], s2=[("P", -8), ("Y", 4)], ch=[("P", -10)], nk=[("P", 0)], hd=[("P", -6)]),
    arms(curl=5, sh=[("Y", -90), ("P", 2)], el=[("Y", -12)], wr=[("R", 25)]),
)
TURRET_FOLLOW = pose(
    body(s1=[("P", -4)], s2=[("P", -10)], ch=[("P", -12)], nk=[("P", 2)], hd=[("P", -4)]),
    arms(curl=0, sh=[("Y", -88), ("P", -14)], el=[("Y", -8)], wr=[("R", 30)]),
)
TURRET_SETTLE = pose(
    body(s1=[("P", 6)], s2=[("P", 4)], ch=[("P", 2)], nk=[("P", -4)], hd=[("P", -4)]),
    arms(curl=15, sh=[("R", -40), ("Y", -45)], el=[("Y", -30)], wr=[("R", 10)]),
)
THROW_TURRET = [(0, NEUTRAL), (6, TURRET_GATHER), (10, TURRET_LOAD), (14, TURRET_HEAVE), (18, TURRET_FOLLOW),
                (22, TURRET_SETTLE), (28, NEUTRAL)]

# ---------------------------------------------------------------- buff (gather, then burst outward)
BUFF_GATHER = pose(
    body(s1=[("P", 10)], s2=[("P", 12)], ch=[("P", 12)], nk=[("P", 8)], hd=[("P", 10)]),
    arms(curl=90, sh=[("R", -50), ("Y", -88)], el=[("Y", -95)]),
)
BUFF_BURST = pose(
    body(s1=[("P", -4)], s2=[("P", -10)], ch=[("P", -14)], nk=[("P", -10)], hd=[("P", -14)]),
    arms(curl=85, sh=[("R", 38), ("Y", 2)], el=[("Y", -20)]),
)
BUFF_HOLD = pose(
    body(s1=[("P", -5)], s2=[("P", -11)], ch=[("P", -16)], nk=[("P", -10)], hd=[("P", -12)]),
    arms(curl=90, sh=[("R", 44), ("Y", 4)], el=[("Y", -28)]),
)
BUFF_RELAX = pose(
    body(s1=[("P", 2)], s2=[("P", -2)], ch=[("P", -6)], nk=[("P", -4)], hd=[("P", -4)]),
    arms(curl=40, sh=[("R", 5), ("Y", -15)], el=[("Y", -30)]),
)
BUFF_START = [(0, NEUTRAL), (7, BUFF_GATHER), (11, BUFF_BURST), (17, BUFF_HOLD), (22, BUFF_RELAX), (30, NEUTRAL)]

# ---------------------------------------------------------------- beam (start, channel loop, end)
BEAM_DRAW = pose(
    body(s2=[("P", -4)], ch=[("P", -8)], nk=[("P", 4)], hd=[("P", 4)]),
    arms(curl=30, sh=[("R", -72), ("Y", 28)], el=[("Y", -125)], wr=[("R", 10)]),
)


def beam(push=0.0, wobble=0.0, nod=0.0):
    return pose(
        body(s1=[("P", 8 + push * .5)], s2=[("P", 6 + push * .5)], ch=[("P", 4 + push)], nk=[("P", -8 - push * .5)],
             hd=[("P", -6 - push * .5 + nod), ("R", wobble * .5)]),
        limb("L", curl=0, sh=[("Y", -86 - wobble * .5), ("P", -16 - push * .6 + wobble)], el=[("Y", -6 - abs(wobble))], wr=[("R", 55)]),
        limb("R", curl=0, sh=[("Y", -86 + wobble * .5), ("P", -16 - push * .6 - wobble)], el=[("Y", -6 - abs(wobble))], wr=[("R", 55)]),
    )


BEAM_START = [(0, NEUTRAL), (4, BEAM_DRAW), (8, beam(4, 0)), (10, beam(0, 0))]
BEAM_CHANNEL = [(0, beam(0, 0)), (6, beam(3, 2, 1)), (12, beam(-2, -2)), (18, beam(4, -1, -1)), (24, beam(0, 3)),
                (30, beam(-3, -2, 1)), (36, beam(3, 1)), (42, beam(-1, -1, -1)), (48, beam(0, 0))]
BEAM_SNAP = pose(
    body(s1=[("P", 2)], s2=[("P", -2)], ch=[("P", -6)], nk=[("P", 2)], hd=[("P", 2)]),
    arms(curl=10, sh=[("R", -40), ("Y", 5)], el=[("Y", -110)], wr=[("R", -10)]),
)
BEAM_SHAKE = pose(
    body(s1=[("P", 5)], s2=[("P", 3)], ch=[("P", 2)]),
    arms(curl=15, sh=[("R", -65), ("Y", -5)], el=[("Y", -40)], wr=[("R", -15)]),
)
BEAM_END = [(0, beam(0, 0)), (4, BEAM_SNAP), (8, BEAM_SHAKE), (12, NEUTRAL)]

# ---------------------------------------------------------------- charge (full body)
CHARGE_COIL = pose(
    body(root=[("P", 12), ("Y", -8)], loc=(0, -14, -3), s1=[("P", 8)], s2=[("P", 6)], ch=[("P", 4), ("Y", -10)],
         nk=[("P", -10), ("Y", 8)], hd=[("P", -12), ("Y", 8)]),
    limb("L", hip=[("P", -45), ("R", 4)], kn=[("P", 85)], an=[("P", -20)]),
    limb("R", hip=[("P", 10), ("R", 4)], kn=[("P", 75)], an=[("P", 5)]),
    limb("L", curl=90, sh=[("R", -45), ("Y", -60)], el=[("Y", -110)]),
    limb("R", curl=90, sh=[("R", -70), ("Y", 35)], el=[("Y", -60)]),
)
CHARGE_BODY = body(root=[("P", 30), ("Y", -10)], loc=(0, -6, 4), s1=[("P", 8)], s2=[("P", 8)], ch=[("P", 10), ("Y", -12)],
                   nk=[("P", -22), ("Y", 10)], hd=[("P", -22), ("Y", 12)])
CHARGE_GUARD = limb("L", curl=90, sh=[("R", -38), ("Y", -72)], el=[("Y", -118)])


def charge_step(lead, flight, arm_swing):
    """lead: the leg reaching forward ('L'/'R'); flight: passing phase (feet under the body, body up)."""
    back = "R" if lead == "L" else "L"
    if flight:
        stride = {**limb(lead, hip=[("P", -15)], kn=[("P", 30)], an=[("P", 0)]),
                  **limb(back, hip=[("P", -38)], kn=[("P", 110)], an=[("P", 15)])}
    else:
        stride = {**limb(lead, hip=[("P", -50)], kn=[("P", 25)], an=[("P", -10)]),
                  **limb(back, hip=[("P", 30)], kn=[("P", 35)], an=[("P", 30)])}
    loc = (0, -2, 4) if flight else (0, -8, 4)
    return pose(CHARGE_BODY, {"_loc": loc}, stride, CHARGE_GUARD,
                limb("R", curl=90, sh=[("R", -62), ("Y", arm_swing)], el=[("Y", -85 + abs(arm_swing) * .3)]))


CHARGE_A = charge_step("L", False, -22)
CHARGE_LOOP = [(0, CHARGE_A), (3, charge_step("R", True, 5)), (6, charge_step("R", False, 40)),
               (9, charge_step("L", True, 5)), (12, CHARGE_A)]
CHARGE_START = [(0, NEUTRAL), (4, CHARGE_COIL), (8, CHARGE_A)]
CHARGE_SKID = pose(
    body(root=[("P", -10)], loc=(0, -15, -6), s1=[("P", -4)], s2=[("P", -6)], ch=[("P", -6)], nk=[("P", 4)], hd=[("P", 6)]),
    limb("L", hip=[("P", -65), ("R", 6)], kn=[("P", 8)], an=[("P", -25)]),
    limb("R", hip=[("P", 8), ("R", 6)], kn=[("P", 85)], an=[("P", 20)]),
    limb("L", curl=20, sh=[("R", -15), ("Y", -45)], el=[("Y", -25)]),
    limb("R", curl=20, sh=[("R", -5), ("Y", -35)], el=[("Y", -20)]),
)
CHARGE_REBOUND = pose(
    body(root=[("P", 10)], loc=(0, -9, 2), s1=[("P", 8)], s2=[("P", 8)], ch=[("P", 6)], nk=[("P", -6)], hd=[("P", -6)]),
    limb("L", hip=[("P", -30)], kn=[("P", 40)], an=[("P", -10)]),
    limb("R", hip=[("P", -5)], kn=[("P", 45)], an=[("P", 0)]),
    arms(curl=40, sh=[("R", -55), ("Y", -30)], el=[("Y", -50)]),
)
CHARGE_END = [(0, CHARGE_A), (4, CHARGE_SKID), (9, CHARGE_REBOUND), (16, NEUTRAL)]

# ---------------------------------------------------------------- dash (full body; Dash<Dir> holds its last pose)
# The burst lands by 0.1 s (the base dash length) and the stretch by 0.2 s, when PlayerMovement starts DashEnd<Dir>.
DASH_DIP = pose(
    body(root=[("P", 6)], loc=(0, -6, 0), s1=[("P", 8)], s2=[("P", 4)]),
    legs(hip=[("P", -12), ("R", 3)], kn=[("P", 30)], an=[("P", -12)]),
    arms(curl=40, sh=[("R", -70), ("Y", 10)], el=[("Y", -30)]),
)


def dash_forward(stretch):
    s = stretch
    return pose(
        body(root=[("P", 34 + 4 * s)], loc=(0, -9 - s, 12 + 2 * s), s1=[("P", 6)], s2=[("P", 6)], ch=[("P", 8)],
             nk=[("P", -24)], hd=[("P", -22)]),
        arms(curl=50, sh=[("R", -58 + 3 * s), ("Y", 50 + 8 * s)], el=[("Y", -12)], wr=[("R", -15)]),
        limb("L", hip=[("P", 40 + 8 * s)], kn=[("P", 45 - 15 * s)], an=[("P", 35 + 5 * s)]),
        limb("R", hip=[("P", -45 - 5 * s), ("R", 3)], kn=[("P", 95 + 5 * s)], an=[("P", 10)]),
    )


DASH_FWD_PLANT = pose(
    body(root=[("P", -8)], loc=(0, -14, -5), s1=[("P", -2)], s2=[("P", -4)], ch=[("P", -6)], nk=[("P", 6)], hd=[("P", 6)]),
    limb("R", hip=[("P", -55), ("R", 4)], kn=[("P", 10)], an=[("P", -20)]),
    limb("L", hip=[("P", 12), ("R", 4)], kn=[("P", 80)], an=[("P", 25)]),
    arms(curl=30, sh=[("R", -30), ("Y", -55)], el=[("Y", -35)]),
)
DASH_FWD_REBOUND = pose(
    body(root=[("P", 12)], loc=(0, -8, 3), s1=[("P", 8)], s2=[("P", 8)], ch=[("P", 6)], nk=[("P", -8)], hd=[("P", -6)]),
    limb("R", hip=[("P", -25), ("R", 3)], kn=[("P", 30)], an=[("P", -8)]),
    limb("L", hip=[("P", -5), ("R", 3)], kn=[("P", 40)], an=[("P", 5)]),
    arms(curl=35, sh=[("R", -62), ("Y", -25)], el=[("Y", -45)]),
)


def dash_back(stretch):
    s = stretch
    return pose(
        body(root=[("P", 22 + 3 * s)], loc=(0, -8, -14 - 3 * s), s1=[("P", 10)], s2=[("P", 8)], ch=[("P", 8)],
             nk=[("P", -18)], hd=[("P", -18)]),
        limb("L", curl=30, sh=[("R", -22 + 4 * s), ("Y", -70 - 6 * s), ("P", -40)], el=[("Y", -20)], wr=[("R", 20)]),
        limb("R", curl=40, sh=[("R", -45 + 4 * s), ("Y", -45 - 6 * s), ("P", -30)], el=[("Y", -40)]),
        limb("L", hip=[("P", -58 - 6 * s), ("R", 6)], kn=[("P", 40 - 10 * s)], an=[("P", -20)]),
        limb("R", hip=[("P", -30), ("R", 6)], kn=[("P", 85)], an=[("P", 25)]),
    )


DASH_BACK_LAND = pose(
    body(root=[("P", 22)], loc=(0, -16, -4), s1=[("P", 10)], s2=[("P", 8)], ch=[("P", 6)], nk=[("P", -14)], hd=[("P", -12)]),
    limb("L", hip=[("P", -55), ("R", 6)], kn=[("P", 95)], an=[("P", -25)]),
    limb("R", hip=[("P", -40), ("R", 6)], kn=[("P", 80)], an=[("P", -15)]),
    limb("L", curl=40, sh=[("R", -30), ("Y", -60)], el=[("Y", -40)]),
    limb("R", curl=40, sh=[("R", -55), ("Y", -20)], el=[("Y", -40)]),
)
DASH_BACK_REBOUND = pose(
    body(root=[("P", 4)], loc=(0, -7, 0), s1=[("P", 6)], s2=[("P", 4)], ch=[("P", 2)], nk=[("P", -6)], hd=[("P", -4)]),
    legs(hip=[("P", -20), ("R", 4)], kn=[("P", 40)], an=[("P", -10)]),
    arms(curl=30, sh=[("R", -60), ("Y", -25)], el=[("Y", -35)]),
)
DASH_SIDE_DIP = pose(DASH_DIP, {"Root_M": [("R", 6)], "_loc": (-3, -6, 0)})


def dash_left(stretch):
    s = stretch
    return pose(
        body(root=[("R", -24 - 4 * s), ("Y", 6)], loc=(14 + 2 * s, -8, 0), s1=[("R", -4)], s2=[("R", -4)], ch=[("R", -2)],
             nk=[("R", 12)], hd=[("R", 14)]),
        limb("L", hip=[("P", -35), ("R", 18)], kn=[("P", 70)], an=[("P", -10)]),
        limb("R", hip=[("P", 5), ("R", 38 + 4 * s)], kn=[("P", 12)], an=[("P", 25)]),
        limb("R", curl=20, sh=[("R", 10), ("Y", 10)], el=[("Y", -10)]),
        limb("L", curl=70, sh=[("R", -65), ("Y", -55)], el=[("Y", -95)]),
    )


DASH_LEFT_PLANT = pose(
    body(root=[("R", 10)], loc=(8, -14, 0), s1=[("R", 4)], s2=[("R", 4)], ch=[("R", 4)], nk=[("R", -6)], hd=[("R", -8)]),
    limb("L", hip=[("P", -5), ("R", 30)], kn=[("P", 25)], an=[("P", -10)]),
    limb("R", hip=[("P", -15), ("R", -5)], kn=[("P", 60)], an=[("P", 5)]),
    limb("L", curl=30, sh=[("R", -10), ("Y", -20)], el=[("Y", -20)]),
    limb("R", curl=40, sh=[("R", -60), ("Y", -50)], el=[("Y", -70)]),
)
DASH_LEFT_REBOUND = pose(
    body(root=[("R", -6)], loc=(3, -7, 0), s1=[("R", -2), ("P", 4)], s2=[("R", -2)], nk=[("R", 3)], hd=[("R", 3)]),
    legs(hip=[("P", -10), ("R", 8)], kn=[("P", 30)], an=[("P", -8)]),
    arms(curl=30, sh=[("R", -55), ("Y", -20)], el=[("Y", -40)]),
)

DASH_FORWARD = [(0, NEUTRAL), (1, DASH_DIP), (3, dash_forward(0)), (6, dash_forward(1))]
DASH_END_FORWARD = [(0, dash_forward(1)), (3, DASH_FWD_PLANT), (7, DASH_FWD_REBOUND), (13, NEUTRAL)]
DASH_BACK = [(0, NEUTRAL), (1, DASH_DIP), (3, dash_back(0)), (6, dash_back(1))]
DASH_END_BACK = [(0, dash_back(1)), (3, DASH_BACK_LAND), (7, DASH_BACK_REBOUND), (13, NEUTRAL)]
DASH_LEFT = [(0, NEUTRAL), (1, DASH_SIDE_DIP), (3, dash_left(0)), (6, dash_left(1))]
DASH_END_LEFT = [(0, dash_left(1)), (3, DASH_LEFT_PLANT), (7, DASH_LEFT_REBOUND), (13, NEUTRAL)]


def mirrored(keys):
    return [(f, mirror(p)) for f, p in keys]


CLIPS = {
    "CastProjectileR": CAST_R,
    "CastProjectileL": mirrored(CAST_R),
    "ThrowTurret": THROW_TURRET,
    "BuffStart": BUFF_START,
    "BeamStart": BEAM_START,
    "BeamChannel": BEAM_CHANNEL,
    "BeamEnd": BEAM_END,
    "ChargeStart": CHARGE_START,
    "ChargeLoop": CHARGE_LOOP,
    "ChargeEnd": CHARGE_END,
    "DashForward": DASH_FORWARD,
    "DashEndForward": DASH_END_FORWARD,
    "DashBack": DASH_BACK,
    "DashEndBack": DASH_END_BACK,
    "DashLeft": DASH_LEFT,
    "DashEndLeft": DASH_END_LEFT,
    "DashRight": mirrored(DASH_LEFT),
    "DashEndRight": mirrored(DASH_END_LEFT),
}


# ---------------------------------------------------------------- building
def rot(spec):
    q = Quaternion()
    for a, d in spec:
        q = Quaternion(AX[a], math.radians(d)) @ q
    return q


def context_override(**extra):
    win = bpy.context.window_manager.windows[0]
    area = next((a for a in win.screen.areas if a.type == "VIEW_3D"), win.screen.areas[0])
    return bpy.context.temp_override(window=win, area=area, scene=win.scene, view_layer=win.view_layer, **extra)


def get_armature():
    arm = bpy.data.objects.get("Armature")
    if arm is None or arm.type != "ARMATURE":
        with context_override():
            bpy.ops.import_scene.fbx(filepath=MODEL, automatic_bone_orientation=False, ignore_leaf_bones=False)
        arm = bpy.data.objects["Armature"]
    return arm


def apply_pose(arm, p, frame, last):
    rest = {b.name: b.matrix_local.to_quaternion() for b in arm.data.bones}
    root_q = rot(p.get("Root_M", []))
    for pb in arm.pose.bones:
        n = pb.name
        side = n[-2:] if n[-2:] in ("_L", "_R") else ""
        base = n[:-2] if side else n
        if base in FINGER_BONES:
            curl = p.get("curl" + side, 0)
            spec = [("R", -curl)] if side == "_L" else [("R", curl)]
        else:
            spec = p.get(n, [])
            if base in REST_FIX:
                fix = REST_FIX[base]
                spec = (fix if side == "_L" else mirror_spec(fix)) + spec
        rd = rot(spec)
        if base == "Hip":
            rd = root_q.inverted() @ rd
        r = rest[n]
        q = r.inverted() @ rd @ r
        if n in last: q.make_compatible(last[n])
        last[n] = q
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=n)
        if n == "Root_M":
            pb.location = rest[n].inverted() @ Vector(p.get("_loc", (0, 0, 0)))
            pb.keyframe_insert("location", frame=frame, group=n)


def build(arm):
    arm.animation_data_create()
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for name, keys in CLIPS.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        arm.animation_data.action = act
        last = {}
        for frame, p in keys:
            apply_pose(arm, p, frame, last)
        act.use_frame_range = True
        act.frame_start, act.frame_end = keys[0][0], keys[-1][0]
    arm.animation_data.action = bpy.data.actions[next(iter(CLIPS))]


def export(arm):
    # The exporter writes the current pose as the file's default pose, and Unity builds the avatar from that,
    # so the armature must be in its rest (T) pose with no action assigned.
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
        pb.scale = Vector((1, 1, 1))
    bpy.context.view_layer.update()
    with context_override(active_object=arm, selected_objects=[arm]):
        for o in bpy.context.view_layer.objects: o.select_set(o == arm)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(
            filepath=EXPORT, use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False,
            armature_nodetype="NULL", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
            bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, bake_anim_step=1.0,
            apply_scale_options="FBX_SCALE_NONE", use_armature_deform_only=False)


def run(save=True, do_export=True):
    bpy.context.scene.render.fps = FPS
    arm = get_armature()
    build(arm)
    if do_export: export(arm)
    if save: bpy.ops.wm.save_as_mainfile(filepath=BLEND, copy=True)
    return arm


if __name__ == "__main__":
    run()
