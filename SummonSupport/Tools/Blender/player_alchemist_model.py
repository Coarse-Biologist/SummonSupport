"""
Player model: the alchemist (a hooded, beak-masked witch doctor), built procedurally on the HumanMale_Character rig.

Run inside Blender (Scripting tab: open this file and press Run Script), or from Python with
    path = r"<project>/Tools/Blender/player_alchemist_model.py"
    exec(open(path).read(), {"__file__": path, "__name__": "__main__"})

It clears the scene, imports the player model (HumanMale_Character.fbx), dresses it and exports the result to
Assets/Meshes/Characters/PlayerAlchemist/PlayerAlchemist.fbx, then saves PlayerAlchemist.blend next to this script.
The armature is the player model's own, untouched (same bone names and rest/T-pose), so every Humanoid clip that
plays on HumanMale_Character plays on this model unchanged.

What is built
- Clothes: a shirt with leather bracers, trousers and boots made as offset shells of the body pieces they replace,
  so they keep the body's own skin weights; leather gloves from the hands. The head and neck are wrapped in dark
  cloth (the model's own head and neck meshes, recoloured): no skin shows anywhere.
- Mask: a bone beak mask moulded over the face, with brass goggle eyes and a brass band round the beak.
- Cloak: a deep hood pulled low over the mask, and a low, ragged diamond poncho (long torn points front and back,
  slit up the middle so each flap follows its own leg; short over the hips so the belt potions show), worn grey
  cloth with faded and dirty patches (separate materials per face, no textures) and a few holes torn through it.
- Gear: an alchemy belt with two potion holsters on each hip, a diagonal bandolier (right shoulder to left hip)
  with two more holsters, a brass pocket watch and a tool roll.
- Potion sockets: empties AbilityPotionSlot1..6 on the bones, one in each holster (1, 2 left hip; 4, 5 right hip;
  3, 6 on the bandolier). PlayerStats lists them; PotionHandler puts the slotted abilities' flasks on them.

How the poncho is fitted
The poncho is modelled around the body with the arms hanging (the way the character mostly stands), weighted
there, and then un-posed: every vertex is moved by the inverse of its own blended bone transform, so the rest-pose
mesh is exactly the one that skins back to the modelled shape. The part that lies over the arms follows the upper
arms partly, so the cloth lifts when an arm is raised instead of being pierced by it.

Unity import (kept in PlayerAlchemist.fbx.meta): Humanoid, avatar created from this file with the player model's
(HumanMale_Character) bone mapping, every material remapped to the URP/Lit .mat of the same name in
Assets/Meshes/Characters/PlayerAlchemist/Materials (their colours follow PALETTE).
"""
import math
import os
import random
import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", ".."))
ANIMS = os.path.join(HERE, "player_ability_animations.py")
EXPORT = os.path.join(PROJECT, "Assets/Meshes/Characters/PlayerAlchemist/PlayerAlchemist.fbx")
BLEND = os.path.join(HERE, "PlayerAlchemist.blend")

# Body pieces kept as they are, and the ones replaced by clothes.
KEEP = ["Body_Head", "Body_Neck"]
SHELLS = ["Body_Chest", "Body_Arms", "Body_Legs", "Body_Feet"]
DROP = ["Hair7", "Underwear", "Eyes", "Eyebrows", "Eyelashes", "Beard6", "Moustache4"]
# Materials the kept pieces are given (Unity remaps every material by name).
KEEP_MATERIAL = {"Body_Head": "Alch_Wrap", "Body_Neck": "Alch_Wrap"}

# name: (sRGB hex, metallic, roughness, emission strength)
PALETTE = {
    "Alch_Poncho": ("6b6660", 0.0, 0.95, 0.0),
    "Alch_PonchoWorn": ("878279", 0.0, 0.95, 0.0),
    "Alch_PonchoDirt": ("4c4741", 0.0, 0.95, 0.0),
    "Alch_PonchoLining": ("2d2a27", 0.0, 0.95, 0.0),
    "Alch_Wrap": ("24211e", 0.0, 0.95, 0.0),
    "Alch_Linen": ("4a4642", 0.0, 0.9, 0.0),
    "Alch_Trousers": ("423f3b", 0.0, 0.9, 0.0),
    "Alch_Leather": ("6b4630", 0.0, 0.7, 0.0),
    "Alch_LeatherDark": ("33251c", 0.0, 0.65, 0.0),
    "Alch_Bone": ("c2b79c", 0.0, 0.75, 0.0),
    "Alch_Brass": ("a8823c", 1.0, 0.5, 0.0),
    "Alch_Cork": ("8f6b45", 0.0, 0.85, 0.0),
    "Alch_WatchFace": ("d6ccb0", 0.0, 0.4, 0.0),
    "Alch_Lens": ("6b4a1c", 0.3, 0.1, 0.5),
}
CLOTH_SHADES = ("Alch_PonchoWorn", "Alch_Poncho", "Alch_PonchoDirt")

# Potion sockets: hip flasks and the smaller ones on the bandolier. Filled by the builders, exported as empties.
HIP_POTION_SCALE = 0.65
STRAP_POTION_SCALE = 0.5
SOCKETS = []  # (name, world position, outward direction, scale, bone)

TAU = 2 * math.pi
UP = Vector((0, 0, 1))
N_COLS = 40            # poncho columns around the body
CENTER = Vector((0, 0.055, 0))  # body axis in the horizontal plane (the torso sits behind the origin)
SLIT_TOP = 0.88        # the poncho's front and back points are split up to here, one flap per leg


# ---------------------------------------------------------------- small math helpers
def clamp(x, a=0.0, b=1.0):
    return a if x < a else b if x > b else x


def smooth(a, b, x):
    """0 at a, 1 at b (a may be above b), smoothstepped."""
    t = clamp((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def wrap(a):
    return (a + math.pi) % TAU - math.pi


def heading(p):
    """Angle around the body axis: 0 in front (-Y), +90 degrees on the character's left (+X)."""
    return math.atan2(p.x - CENTER.x, -(p.y - CENTER.y))


def facing(theta):
    return Vector((math.sin(theta), -math.cos(theta), 0))


def ellipse_r(theta, rx, ry_front, ry_back):
    d = facing(theta)
    ry = ry_front if d.y < 0 else ry_back
    return 1 / math.sqrt((d.x / rx) ** 2 + (d.y / ry) ** 2)


def ring_point(theta, r, z):
    return Vector((CENTER.x, CENTER.y, z)) + facing(theta) * r


def frame(origin, z, x=None):
    """World matrix with the given origin and z axis; x is kept as close to the hint as it can be."""
    z = Vector(z).normalized()
    x = Vector(x) if x is not None else Vector((1, 0, 0))
    x = x - z * x.dot(z)
    if x.length < 1e-4: x = z.orthogonal()
    x.normalize()
    y = z.cross(x)
    m = Matrix.Identity(4)
    for i in range(3):
        m[i][0], m[i][1], m[i][2], m[i][3] = x[i], y[i], z[i], origin[i]
    return m


def dist_to_segment(p, a, b):
    ab = b - a
    t = clamp((p - a).dot(ab) / ab.length_squared)
    return (p - (a + ab * t)).length


def blend(w, other, t):
    out = {k: v * (1 - t) for k, v in w.items()}
    for k, v in other.items(): out[k] = out.get(k, 0) + v * t
    return out


# ---------------------------------------------------------------- weights
SPINE = None  # [(bone, world height)] filled in from the armature, Root_M up to Head_M


def chain_w(z, table):
    if z <= table[0][1]: return {table[0][0]: 1.0}
    for (a, za), (b, zb) in zip(table, table[1:]):
        if z <= zb:
            t = (z - za) / (zb - za) if zb > za else 1.0
            return blend({a: 1.0}, {b: 1.0}, t)
    return {table[-1][0]: 1.0}


def torso_w(p):
    """Torso cloth and gear: the spine chain by height, held on the chest up to the collar."""
    return chain_w(min(p.z, 1.50), SPINE[:4] + [("Chest_M", 1.50)])


def hood_w(p):
    return chain_w(p.z, [("Chest_M", 1.50), ("Neck_M", 1.55), ("Head_M", 1.61)])


def poncho_w(p, upper_arms):
    w = torso_w(p)
    # The lower points follow the thighs, each half of a panel its own thigh, so a raised knee lifts the cloth in
    # front of it instead of pushing through it.
    legs = smooth(1.04, 0.80, p.z)
    if legs > 0:
        slit = smooth(SLIT_TOP + 0.02, SLIT_TOP - 0.04, p.z)  # below the slit each flap is all on its own side
        left = lerp(smooth(-0.07, 0.07, p.x), 1.0 if p.x > 0 else 0.0, slit)
        w = blend(w, {"Hip_L": left, "Hip_R": 1 - left}, legs)
    # The part lying over an arm follows the upper arm partly.
    for side, (a, b) in upper_arms.items():
        if (p.x > 0) != (side == "L"): continue
        s = 0.6 * smooth(0.15, 0.25, abs(p.x)) * clamp((0.21 - dist_to_segment(p, a, b)) / 0.09)
        if s > 0: w = blend(w, {f"Shoulder_{side}": 1.0}, s)
    return w


# ---------------------------------------------------------------- mesh building
class Part:
    """Vertices in world space with one material per face and one weight table per vertex."""

    def __init__(self):
        self.v, self.f, self.fm, self.w = [], [], [], []

    def add(self, geo, mat, weights):
        verts, faces = geo
        o = len(self.v)
        self.v += [Vector(v) for v in verts]
        self.f += [[i + o for i in f] for f in faces]
        self.fm += mat if isinstance(mat, list) else [mat] * len(faces)
        self.w += [weights(v) if callable(weights) else weights for v in verts]


def lathe(profile, n, m, closed=False):
    """Revolve (r, z) points about local z (r = 0 is a pole) and place the result with matrix m."""
    verts, faces, rings = [], [], []
    for r, z in profile:
        if r < 1e-7:
            rings.append([len(verts)])
            verts.append(m @ Vector((0, 0, z)))
        else:
            rings.append(list(range(len(verts), len(verts) + n)))
            verts += [m @ Vector((r * math.cos(TAU * k / n), r * math.sin(TAU * k / n), z)) for k in range(n)]
    pairs = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in pairs:
        if len(a) == 1 and len(b) == 1: continue
        for k in range(n):
            k1 = (k + 1) % n
            if len(a) == 1: faces.append([a[0], b[k1], b[k]])
            elif len(b) == 1: faces.append([a[k], a[k1], b[0]])
            else: faces.append([a[k], a[k1], b[k1], b[k]])
    return verts, faces


def box(size, m):
    sx, sy, sz = (s / 2 for s in size)
    verts = [m @ Vector((x, y, z)) for z in (-sz, sz) for y in (-sy, sy) for x in (-sx, sx)]
    faces = [[0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]]
    return verts, faces


def torus(radius, thickness, n, m, segments=6):
    profile = [(radius + thickness * math.cos(TAU * i / segments), thickness * math.sin(TAU * i / segments))
               for i in range(segments)]
    return lathe(profile, n, m, closed=True)


def merge(*geos):
    verts, faces = [], []
    for v, f in geos:
        o = len(verts)
        verts += v
        faces += [[i + o for i in face] for face in f]
    return verts, faces


def ribbon(points, normals, width, thickness):
    """Closed strap along points (already lifted off the surface), its flat side facing normals."""
    n = len(points)
    verts, faces = [], []
    for i in range(n):
        t = (points[(i + 1) % n] - points[i - 1]).normalized()
        s = t.cross(normals[i]).normalized() * (width / 2)
        up = normals[i] * thickness
        p = points[i]
        verts += [p - s, p + s, p + s + up, p - s + up]
    for i in range(n):
        a, b = 4 * i, 4 * ((i + 1) % n)
        for k in range(4):
            k1 = (k + 1) % 4
            faces.append([a + k, b + k, b + k1, a + k1])
    return verts, faces


def bvh_of(*geos):
    verts, faces = merge(*geos)
    return BVHTree.FromPolygons(verts, faces)


def wrap_loop(bvh, center, u, v, n, lift, fallback=None):
    """Points around center in the (u, v) plane, each lying lift above the outermost surface of bvh."""
    u = u.normalized()
    v = (v - u * v.dot(u)).normalized()
    pts, nrm = [], []
    for i in range(n):
        a = TAU * i / n
        e = u * math.cos(a) + v * math.sin(a)
        hit, normal, _, _ = bvh.ray_cast(center + e * 1.2, -e)
        if hit is None and fallback is not None:
            hit, normal, _, _ = fallback.ray_cast(center + e * 1.2, -e)
        if hit is None:
            hit, normal = center + e * 0.2, e
        if normal.dot(e) < 0: normal = -normal
        pts.append(hit)
        nrm.append(normal)
    for _ in range(3):  # even out the bumps of a low-poly surface, then lift back off it
        pts = [(pts[i - 1] + pts[i] * 2 + pts[(i + 1) % n]) / 4 for i in range(n)]
        nrm = [(nrm[i - 1] + nrm[i] * 2 + nrm[(i + 1) % n]).normalized() for i in range(n)]
    out = []
    for p, nn in zip(pts, nrm):
        q = p
        for bv in (bvh, fallback):
            if bv is None: continue
            near, _, _, d = bv.find_nearest(q)
            if near is not None and (q - near).dot(nn) < lift:
                q = q + nn * (lift - (q - near).dot(nn))
        out.append(q)
    return out, nrm


def loop_at(loop, a):
    """Point, normal and tangent of a wrap_loop result at angle a (radians)."""
    pts, nrm = loop
    n = len(pts)
    f = (a % TAU) / TAU * n
    i = int(f) % n
    t = f - int(f)
    p = pts[i].lerp(pts[(i + 1) % n], t)
    nn = nrm[i].lerp(nrm[(i + 1) % n], t).normalized()
    tan = (pts[(i + 1) % n] - pts[i - 1]).normalized()
    return p, nn, tan


# ---------------------------------------------------------------- clearance around the posed body
class Clearance:
    """Outermost body radius per poncho column and height, and highest body point per column and radius."""

    def __init__(self):
        self.radial, self.height = {}, {}

    def add(self, p, margin):
        rel = Vector((p.x - CENTER.x, p.y - CENTER.y, 0))
        if rel.length < 1e-5: return
        ang = heading(p)
        k0 = math.floor(ang / TAU * N_COLS)
        for k in range(k0 - 1, k0 + 3):
            th = TAU * k / N_COLS
            if abs(wrap(ang - th)) > 1.3 * TAU / N_COLS: continue
            proj = rel.dot(facing(th))
            key = (k % N_COLS, round(p.z / 0.02))
            self.radial[key] = max(self.radial.get(key, 0), proj + margin)
            hkey = (k % N_COLS, round(proj / 0.02))
            self.height[hkey] = max(self.height.get(hkey, -1), p.z + margin)

    def r(self, k, z, span=0.03):
        return max((self.radial.get((k % N_COLS, zi), 0) for zi in
                    range(round((z - span) / 0.02), round((z + span) / 0.02) + 1)), default=0)

    def z(self, k, r, span=0.03):
        return max((self.height.get((k % N_COLS, ri), -1) for ri in
                    range(round((r - span) / 0.02), round((r + span) / 0.02) + 1)), default=-1)


def sample_posed(obj, clearance, margin):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    mw = obj.matrix_world
    co = [mw @ v.co for v in me.vertices]
    me.calc_loop_triangles()
    for tri in me.loop_triangles:
        a, b, c = (co[i] for i in tri.vertices)
        for i in range(4):
            for j in range(4 - i):
                clearance.add(a + (b - a) * (i / 3) + (c - a) * (j / 3), margin)
    ev.to_mesh_clear()


# ---------------------------------------------------------------- scene
def anim_lib():
    ns = {"__file__": ANIMS, "__name__": "player_ability_animations"}
    exec(compile(open(ANIMS).read(), ANIMS, "exec"), ns)
    return ns


def reset_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for coll in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images):
        for d in list(coll):
            if d.users == 0: coll.remove(d)


def materials():
    mats = {}
    for name, (hexcol, metal, rough, emit) in PALETTE.items():
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        srgb = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*lin, 1)
        bsdf.inputs["Metallic"].default_value = metal
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Emission Color"].default_value = (*lin, 1)
        bsdf.inputs["Emission Strength"].default_value = emit
        m.diffuse_color = (*lin, 1)
        mats[name] = m
    return mats


def to_object(name, part, ref, arm, mats):
    me = bpy.data.meshes.new(name)
    inv = ref.matrix_world.inverted()
    me.from_pydata([inv @ v for v in part.v], [], part.f)
    order = list(dict.fromkeys(part.fm))
    for m in order: me.materials.append(mats[m])
    for poly, m in zip(me.polygons, part.fm): poly.material_index = order.index(m)
    me.validate()
    obj = bpy.data.objects.new(name, me)
    ref.users_collection[0].objects.link(obj)
    obj.parent = arm
    obj.matrix_parent_inverse = ref.matrix_parent_inverse.copy()
    obj.matrix_basis = ref.matrix_basis.copy()
    groups = {}
    for i, w in enumerate(part.w):
        for bone, x in w.items():
            if x <= 1e-4: continue
            if bone not in groups: groups[bone] = obj.vertex_groups.new(name=bone)
            groups[bone].add([i], x, "REPLACE")
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    finish_normals(me)
    bpy.context.view_layer.update()  # matrix_world is stale until the parenting is evaluated
    return obj


def finish_normals(me):
    """Flat faces, like the game's other low-poly models."""
    me.shade_flat()


def outward(obj, center_fn):
    """Point every face away from the body (the surfaces are open, so recalc alone cannot tell)."""
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mw = obj.matrix_world
    score = sum((mw.to_3x3() @ f.normal).dot(mw @ f.calc_center_median() - center_fn(mw @ f.calc_center_median()))
                for f in bm.faces)
    if score < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()


def solidify(obj, thickness, mats, inner):
    """Give a cloth surface its thickness inward; the inside and the cut edges get the inner material."""
    me = obj.data
    if inner not in [m.name for m in me.materials]: me.materials.append(mats[inner])
    slot = [m.name for m in me.materials].index(inner)
    mod = obj.modifiers.new("Solidify", "SOLIDIFY")
    mod.thickness = thickness / obj.matrix_world.to_scale()[0]  # mesh units are the import's centimetres
    mod.offset = -1
    mod.use_rim = True
    mod.material_offset = slot
    mod.material_offset_rim = slot
    obj.modifiers.move(obj.modifiers.find("Solidify"), 0)
    with bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj]):
        bpy.ops.object.modifier_apply(modifier="Solidify")
    # Faces already using a later slot would be pushed past the list by the offset; those keep their own.
    for poly in me.polygons:
        if poly.material_index >= len(me.materials): poly.material_index = slot


def world_geo(obj):
    mw = obj.matrix_world
    return [mw @ v.co for v in obj.data.vertices], [list(p.vertices) for p in obj.data.polygons]


def unpose(obj, arm):
    """Move every vertex by the inverse of its blended bone transform, so it skins back to where it is now."""
    A = arm.matrix_world
    Ai = A.inverted()
    O = obj.matrix_world
    Oi = O.inverted()
    skin = {pb.name: pb.matrix @ pb.bone.matrix_local.inverted() for pb in arm.pose.bones}
    names = {g.index: g.name for g in obj.vertex_groups}
    for v in obj.data.vertices:
        acc = [[0.0] * 4 for _ in range(4)]
        total = 0.0
        for g in v.groups:
            m = skin.get(names[g.group])
            if m is None or g.weight <= 0: continue
            total += g.weight
            for r in range(4):
                for c in range(4): acc[r][c] += m[r][c] * g.weight
        if total <= 0: continue
        M = Matrix([[x / total for x in row] for row in acc])
        v.co = Oi @ (A @ (M.inverted() @ (Ai @ (O @ v.co))))


# ---------------------------------------------------------------- the outfit, modelled with the arms hanging
def build_belt(gear_part, waist):
    """Alchemy belt round the hips, with potion holsters on both hips where the poncho is cut short.
    waist is the clearance of the torso and trousers only, so the belt sits on them and not round the hands."""
    z0, z1 = 0.968, 1.018
    rs = [max(waist.r(k, (z0 + z1) / 2, 0.03) - 0.018, 0.12) for k in range(N_COLS)]  # 3 cm margin -> 1.2 cm
    rs = [(rs[k - 1] + 2 * rs[k] + rs[(k + 1) % N_COLS]) / 4 for k in range(N_COLS)]
    verts, faces = [], []
    for k in range(N_COLS):
        th = TAU * k / N_COLS
        r = rs[k]
        verts += [ring_point(th, r, z0), ring_point(th, r + 0.012, z0), ring_point(th, r + 0.012, z1),
                  ring_point(th, r, z1)]
    for k in range(N_COLS):
        a, b = 4 * k, 4 * ((k + 1) % N_COLS)
        for i in range(4):
            i1 = (i + 1) % 4
            faces.append([a + i, b + i, b + i1, a + i1])
    root = {"Root_M": 1.0}
    gear_part.add((verts, faces), "Alch_Leather", root)

    def belt_r(theta):
        f = (theta % TAU) / TAU * N_COLS
        k = int(f)
        return lerp(rs[k % N_COLS], rs[(k + 1) % N_COLS], f - k) + 0.012

    # Two holsters on each hip, in front of and behind where the arm hangs, below the poncho's short sides.
    for slot, deg in ((1, 64), (2, 116), (4, -64), (5, -116)):
        th = math.radians(deg)
        out = facing(th)
        socket = ring_point(th, belt_r(th) + 0.05, 1.0)
        add_holster(gear_part, slot, socket, out, HIP_POTION_SCALE, "Root_M")
        # Tab from the belt out to the ring, riveted to the belt.
        inner = ring_point(th, belt_r(th) - 0.002, 1.0)
        gear_part.add(box(((socket - inner).length, 0.024, 0.005), frame((socket + inner) / 2, UP, out)),
                      "Alch_LeatherDark", root)
        gear_part.add(lathe([(0, 0), (0.0045, 0), (0.0045, 0.002), (0, 0.004)], 6,
                            frame(ring_point(th, belt_r(th) + 0.001, 1.004), out)), "Alch_Brass", root)
    # Brass studs between the vials.
    for deg in (50, 76, 90, 104, 130, -50, -76, -90, -104, -130):
        th = math.radians(deg)
        gear_part.add(lathe([(0, 0), (0.005, 0), (0.005, 0.002), (0, 0.0045)], 6,
                            frame(ring_point(th, belt_r(th), 0.993), facing(th))), "Alch_Brass", root)


def add_holster(part, slot, socket, out, scale, bone):
    """Leather ring that holds a potion flask by the neck, and the socket the game puts the flask on.

    The flasks (Assets/Meshes/CharacterGear/Potions) are Erlenmeyers about 20 cm wide at the scale the sockets give
    them, pivoted at the neck; the socket's scale sizes them for where they hang."""
    w = {bone: 1.0}
    m = frame(socket, UP, out)
    r = 0.03 * scale
    part.add(lathe([(r, -0.012), (r + 0.005, -0.012), (r + 0.005, 0.010), (r, 0.010)], 10, m, closed=True),
             "Alch_Leather", w)
    part.add(lathe([(0, 0), (0.004, 0), (0.004, 0.002), (0, 0.0035)], 6,
                   frame(socket + out * (r + 0.005), out)), "Alch_Brass", w)
    SOCKETS.append((f"AbilityPotionSlot{slot}", socket.copy(), out.copy(), scale, bone))


def cloth_shade(p):
    """Worn, plain or dirty cloth for a face centred at p: patchy, and grimier towards the hem."""
    v = noise.noise(p * 7.0) + 0.5 * noise.noise(p * 17.0 + Vector((3.1, 1.7, 0.4)))
    v += 0.6 * smooth(1.05, 0.55, p.z)
    return CLOTH_SHADES[0] if v < -0.35 else CLOTH_SHADES[2] if v > 0.4 else CLOTH_SHADES[1]


def build_poncho(clearance, upper_arms):
    rng = random.Random(11)
    cols = []
    for k in range(N_COLS):
        th = TAU * k / N_COLS
        s2 = math.sin(th) ** 2
        back = math.cos(th) < 0
        rows = [(ellipse_r(th, 0.118, 0.100, 0.125), 1.580), (ellipse_r(th, 0.150, 0.135, 0.150), 1.566)]
        # Over the shoulders: slope down from the cowl, resting on whatever is below.
        r_c, z_c = rows[-1]
        r_s = ellipse_r(th, 0.27, 0.19, 0.20)
        z_s = 1.415 + 0.07 * s2
        for t in (0.25, 0.5, 0.75, 1.0):
            r = lerp(r_c, r_s, t)
            z = max(lerp(z_c, z_s, t ** 1.4), clearance.z(k, r, 0.02) + 0.012)
            rows.append((r, z))
        r_top, z_top = rows[-1]
        r_top = max(r_top, clearance.r(k, z_top, 0.02))
        rows[-1] = (r_top, z_top)
        # Diamond hem: long points front and back, short over the hips; torn and uneven.
        hem = 1.17 - 0.66 * abs(math.cos(th)) ** 3.5 - (0.03 * abs(math.cos(th)) if back else 0.0)
        hem += rng.uniform(-0.03, 0.03) + (0.075, -0.015, 0.02)[(k + 2) % 3]  # notch, long tatter, middling
        flare = 0.16 + 0.40 * s2
        prev = r_top
        hang = 12
        for i in range(1, hang + 1):
            t = i / hang
            z = lerp(z_top, hem, t ** 0.95)
            r = max(r_top * (1 + flare * (z_top - z)), clearance.r(k, z), prev * 0.995)
            prev = r
            r += 0.014 * t * math.sin(TAU * k / 4)  # folds, deeper towards the hem
            rows.append((r, z))
        cols.append([ring_point(th, r, z) for r, z in rows])
    n_rows = len(cols[0])
    verts = [p for col in cols for p in col]
    # Slits up the front and back points: the centre column is split below SLIT_TOP, the copy on the right (-X).
    side = Vector((0.004, 0, 0))
    split = {}
    for k in (0, N_COLS // 2):
        for i, p in enumerate(cols[k]):
            if p.z >= SLIT_TOP: continue
            verts[k * n_rows + i] = p + side
            split[(k, i)] = len(verts)
            verts.append(p - side)

    def vid(k, i, right):
        return split.get((k, i), k * n_rows + i) if right else k * n_rows + i

    # A few holes torn through the lower front and back panels, away from the slits and from each other.
    holes = set()
    while len(holes) < 7:
        k = rng.randrange(N_COLS)
        i = rng.randrange(n_rows - 9, n_rows - 3)
        if abs(math.cos(TAU * k / N_COLS)) < 0.35 or min(k % (N_COLS // 2), -k % (N_COLS // 2)) < 2: continue
        if any(abs(wrap(TAU * (k - hk) / N_COLS)) < 2.5 * TAU / N_COLS and abs(i - hi) < 3 for hk, hi in holes):
            continue
        holes.add((k, i))
    faces, mats = [], []
    for k in range(N_COLS):
        k1 = (k + 1) % N_COLS
        rk, rk1 = k == N_COLS // 2, k1 == 0  # the centre column seen from its right-hand neighbour
        for i in range(n_rows - 1):
            if (k, i) in holes: continue
            face = [vid(k, i, rk), vid(k1, i, rk1), vid(k1, i + 1, rk1), vid(k, i + 1, rk)]
            faces.append(face)
            mats.append(cloth_shade(sum((verts[j] for j in face), Vector()) / 4))
    part = Part()
    part.add((verts, faces), mats, lambda p: poncho_w(p, upper_arms))
    return part


HOOPS = [  # y of the hoop, top height, half width at mid height, mid height, bottom end (x, y, z)
    # The brim comes down to just above the goggles, so the mask sits in the hood's shadow.
    (-0.165, 1.748, 0.140, 1.64, (0.090, -0.090, 1.560)),
    (-0.110, 1.860, 0.162, 1.67, (0.125, -0.055, 1.545)),
    (-0.045, 1.950, 0.174, 1.68, (0.150, -0.010, 1.530)),
    (0.025, 1.970, 0.178, 1.67, (0.158, 0.035, 1.515)),
    (0.095, 1.950, 0.172, 1.67, (0.155, 0.095, 1.505)),
    (0.160, 1.905, 0.158, 1.67, (0.140, 0.160, 1.500)),
    (0.215, 1.835, 0.118, 1.68, (0.100, 0.215, 1.510)),
]
HOOD_TIP = Vector((0, 0.292, 1.715))


def build_hood(poncho_bvh):
    rings = []
    for hi, (y, top, half, mid, (bx, by, bz)) in enumerate(HOOPS):
        upper = []
        for deg in range(-90, 91, 15):
            phi = math.radians(deg)
            peak = -0.03 * math.cos(phi) if hi == 0 else 0.0  # the brim juts forward over the face
            upper.append(Vector((half * math.sin(phi), y + peak, mid + (top - mid) * math.cos(phi))))
        right, left = [], []
        for t in (1 / 3, 2 / 3, 1.0):
            bulge = 0.012 * math.sin(math.pi * t)
            x = lerp(half, bx, t) + bulge
            left.append(Vector((x, lerp(y, by, t), lerp(mid, bz, t))))
            right.append(Vector((-x, lerp(y, by, t), lerp(mid, bz, t))))
        rings.append(list(reversed(right)) + upper + left)
    # Tuck the lower edge under the poncho collar wherever the poncho is beneath it.
    for ring in rings:
        for p in ring:
            if p.z > 1.62: continue
            hit = poncho_bvh.ray_cast(Vector((p.x, p.y, 2.5)), Vector((0, 0, -1)))[0]
            if hit is not None and p.z > hit.z - 0.012: p.z = hit.z - 0.012
    n = len(rings[0])
    verts = [p for ring in rings for p in ring] + [HOOD_TIP.copy()]
    tip = len(verts) - 1
    faces = []
    for h in range(len(rings) - 1):
        for j in range(n - 1):
            faces.append([h * n + j, h * n + j + 1, (h + 1) * n + j + 1, (h + 1) * n + j])
    last = (len(rings) - 1) * n
    for j in range(n - 1): faces.append([last + j, last + j + 1, tip])
    faces.append([last + n - 1, last, tip])  # closes the back below the tip
    part = Part()
    mats = [cloth_shade(sum((verts[j] for j in f), Vector()) / len(f)) for f in faces]
    part.add((verts, faces), mats, hood_w)
    return part


def closed(geo):
    """The same closed mesh with every face wound outward."""
    verts, faces = geo
    bm = bmesh.new()
    bv = [bm.verts.new(v) for v in verts]
    for f in faces: bm.faces.new([bv[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.verts.index_update()
    out = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return verts, out


def build_mask(gear_part, head):
    """Bone beak mask moulded over the face, with brass goggle eyes: nothing of the face shows."""
    w = {"Head_M": 1.0}
    hv, hf = world_geo(head)
    head_bvh = BVHTree.FromPolygons(hv, hf)

    def half_width(z):
        xs = [abs(v.x) for v in hv if abs(v.z - z) < 0.015 and v.y < 0.0]
        return max(xs, default=0.06)

    # The face surface, sampled from the front and smoothed over the nose and lips.
    cols, rows = 9, 10
    grid, hits = [], []
    for r in range(rows):
        z = lerp(1.585, 1.79, r / (rows - 1))
        hw = min(0.094, 0.85 * half_width(z))
        row = []
        for c in range(cols):
            x = lerp(-hw, hw, c / (cols - 1))
            hit = head_bvh.ray_cast(Vector((x, -0.5, z)), Vector((0, 1, 0)))[0]
            row.append(hit if hit is not None else Vector((x, -0.08, z)))
        grid.append(row)
        hits.append([p.copy() for p in row])
    for _ in range(3):
        grid = [[(grid[r][c] * 4 + grid[max(r - 1, 0)][c] + grid[min(r + 1, rows - 1)][c] +
                  grid[r][max(c - 1, 0)] + grid[r][min(c + 1, cols - 1)]) / 8 for c in range(cols)]
                for r in range(rows)]
    for r in range(rows):
        for c in range(cols):
            grid[r][c].y = min(grid[r][c].y, hits[r][c].y)  # never sink below the face it covers

    def normal(r, c):
        u = grid[r][min(c + 1, cols - 1)] - grid[r][max(c - 1, 0)]
        v = grid[min(r + 1, rows - 1)][c] - grid[max(r - 1, 0)][c]
        return u.cross(v).normalized()

    front = [[grid[r][c] + normal(r, c) * 0.010 for c in range(cols)] for r in range(rows)]
    back = [[grid[r][c] + normal(r, c) * 0.002 for c in range(cols)] for r in range(rows)]
    verts = [p for row in front for p in row] + [p for row in back for p in row]
    F = lambda r, c: r * cols + c
    B = lambda r, c: rows * cols + r * cols + c
    faces = []
    for r in range(rows - 1):
        for c in range(cols - 1):
            faces.append([F(r, c), F(r, c + 1), F(r + 1, c + 1), F(r + 1, c)])
            faces.append([B(r, c), B(r + 1, c), B(r + 1, c + 1), B(r, c + 1)])
    rim = [(0, c) for c in range(cols - 1)] + [(r, cols - 1) for r in range(rows - 1)] + \
          [(rows - 1, c) for c in range(cols - 1, 0, -1)] + [(r, 0) for r in range(rows - 1, 0, -1)]
    for (r0, c0), (r1, c1) in zip(rim, rim[1:] + rim[:1]):
        faces.append([F(r0, c0), B(r0, c0), B(r1, c1), F(r1, c1)])
    gear_part.add(closed((verts, faces)), "Alch_Bone", w)
    face_bvh = BVHTree.FromPolygons([p for row in front for p in row],
                                    [f for f in faces[:2 * (rows - 1) * (cols - 1):2]])

    def on_face(x, z):
        hit, n, _, _ = face_bvh.ray_cast(Vector((x, -0.5, z)), Vector((0, 1, 0)))
        if n.y > 0: n = -n
        return hit, n

    # The beak: rings along a spine that runs forward and curves down, a brass band near its root.
    root, _ = on_face(0.0, 1.655)
    root = root + Vector((0, 0.012, 0))
    length, drop = 0.20, 0.11
    spine = lambda t: root + Vector((0, -length * t, -drop * t ** 1.7))
    tangent = lambda t: Vector((0, -length, -drop * 1.7 * max(t, 1e-3) ** 0.7)).normalized()
    radii = lambda t: (0.048 * (1 - t) ** 0.8, 0.042 * (1 - t) ** 0.8)
    n_seg = 8
    verts, faces, rings = [spine(0.0)], [], []
    for t in (0.0, 0.15, 0.3, 0.45, 0.6, 0.75, 0.88):
        m = frame(spine(t), tangent(t), Vector((1, 0, 0)))
        rx, ry = radii(t)
        ring = []
        for s in range(n_seg):
            a = TAU * s / n_seg
            ridge = 1.18 if s == n_seg // 4 else 1.0  # a ridge along the top
            ring.append(len(verts))
            verts.append(m @ Vector((rx * math.cos(a), ry * math.sin(a) * ridge, 0)))
        rings.append(ring)
    verts.append(spine(1.0))
    for s in range(n_seg):
        s1 = (s + 1) % n_seg
        faces.append([0, rings[0][s1], rings[0][s]])
        faces.append([rings[-1][s], rings[-1][s1], len(verts) - 1])
        for a, b in zip(rings, rings[1:]): faces.append([a[s], a[s1], b[s1], b[s]])
    gear_part.add(closed((verts, faces)), "Alch_Bone", w)
    t = 0.12
    rx, ry = radii(t)
    band = frame(spine(t), tangent(t), Vector((1, 0, 0))) @ Matrix.Diagonal((1, ry / rx, 1, 1))
    gear_part.add(torus(rx + 0.001, 0.004, 12, band), "Alch_Brass", w)

    # Goggle eyes: deep brass cups with dark lenses, a bridge between them, rivets at the temples.
    cups = []
    for x in (0.042, -0.042):
        hit, n = on_face(x, 1.728)
        n = (n + Vector((0, -1, 0))).normalized()
        cups.append((hit, n))
        m = frame(hit - n * 0.004, n, Vector((1, 0, 0)))
        gear_part.add(lathe([(0.024, 0), (0.029, 0), (0.029, 0.006), (0.026, 0.024), (0.021, 0.024),
                             (0.021, 0.018)], 10, m, closed=True), "Alch_Brass", w)
        gear_part.add(lathe([(0, 0.016), (0.0215, 0.016), (0, 0.019)], 10, m), "Alch_Lens", w)
    (a, na), (b, nb) = cups
    mid = (a + b) / 2 + (na + nb).normalized() * 0.010
    gear_part.add(box((abs(a.x - b.x) - 0.05, 0.008, 0.006), frame(mid, na + nb, Vector((1, 0, 0)))),
                  "Alch_Brass", w)
    for r, c in ((5, 0), (5, cols - 1), (1, 1), (1, cols - 2)):
        p, n = front[r][c], normal(r, c)
        gear_part.add(lathe([(0, 0), (0.005, 0), (0.005, 0.002), (0, 0.0045)], 6, frame(p - n * 0.001, n)),
                      "Alch_Brass", w)


def build_bandolier(gear_part, surface, fallback):
    """Strap from the right shoulder across the chest to the left hip, with its vials and tools."""
    shoulder = Vector((-0.14, 0.06, 1.56))
    hip = Vector((0.215, 0.03, 1.045))
    center = (shoulder + hip) / 2
    along = hip - shoulder
    loop = wrap_loop(surface, center, along, Vector((0, -1, 0)), 56, 0.008, fallback)
    gear_part.add(ribbon(loop[0], loop[1], 0.045, 0.007), "Alch_Leather", torso_w)
    # Angles round the loop: 0 is the hip end, 90 degrees the front of the chest, 180 the shoulder.
    deg = lambda d: math.radians(d)

    def place(d, out):
        p, nn, tan = loop_at(loop, deg(d))
        return p + nn * out, nn, tan

    # Rivets.
    for d in (20, 38, 56, 74, 108, 126, 144, 162, 200, 230, 260, 290, 320, 340):
        p, nn, _ = place(d, 0.006)
        gear_part.add(lathe([(0, 0), (0.0045, 0), (0.0045, 0.002), (0, 0.004)], 6, frame(p, nn)), "Alch_Brass",
                      torso_w(p))
    # Buckle near the shoulder.
    p, nn, tan = place(150, 0.006)
    m = frame(p, nn, tan)
    w = torso_w(p)
    for size, off in (((0.008, 0.058, 0.006), (-0.022, 0, 0)), ((0.008, 0.058, 0.006), (0.022, 0, 0)),
                      ((0.052, 0.008, 0.006), (0, 0.025, 0)), ((0.052, 0.008, 0.006), (0, -0.025, 0)),
                      ((0.006, 0.05, 0.006), (0, 0, 0.002))):
        gear_part.add(box(size, m @ Matrix.Translation(off)), "Alch_Brass", w)
    # Pocket watch on the upper chest.
    p, nn, tan = place(128, 0.012)
    m = frame(p, nn, UP)
    w = torso_w(p)
    gear_part.add(lathe([(0, 0), (0.029, 0), (0.033, 0.004), (0.033, 0.010), (0.029, 0.014), (0, 0.014)], 12, m),
                  "Alch_Brass", w)
    gear_part.add(lathe([(0, 0.0135), (0.026, 0.0135), (0, 0.0165)], 12, m), "Alch_WatchFace", w)
    for size, rot in (((0.003, 0.020, 0.002), 20), ((0.003, 0.014, 0.002), 120)):
        r = Matrix.Rotation(math.radians(rot), 4, "Z")
        gear_part.add(box(size, m @ r @ Matrix.Translation((0, size[1] / 2, 0.017))), "Alch_LeatherDark", w)
    gear_part.add(lathe([(0, 0.032), (0.005, 0.032), (0.005, 0.042), (0, 0.042)], 6,
                        m @ Matrix.Rotation(math.radians(-90), 4, "X") @ Matrix.Translation((0, -0.007, 0))),
                  "Alch_Brass", w)
    gear_part.add(torus(0.008, 0.002, 10, m @ Matrix.Translation((0, 0.050, 0.007)) @
                        Matrix.Rotation(math.radians(90), 4, "Y")), "Alch_Brass", w)
    # The two remaining potion slots hang across the chest and the belly.
    for slot, d in ((3, 104), (6, 78)):
        p, nn, tan = place(d, 0.0)
        out = Vector((nn.x, nn.y, 0)).normalized()
        socket = p + out * 0.045
        w = torso_w(socket)
        add_holster(gear_part, slot, socket, out, STRAP_POTION_SCALE, max(w, key=w.get))
        gear_part.add(box((0.022, 0.03, 0.004), frame(p + out * 0.02 + nn * 0.004, UP, out)), "Alch_LeatherDark", w)
    # Rolled tools near the hip end.
    p, nn, tan = place(48, 0.03)
    m = frame(p, tan, nn)
    w = torso_w(p)
    gear_part.add(lathe([(0, -0.055), (0.021, -0.055), (0.024, -0.05), (0.024, 0.05), (0.021, 0.055),
                         (0, 0.055)], 8, m), "Alch_Leather", w)
    for z in (-0.03, 0.03):
        gear_part.add(lathe([(0.0245, z - 0.005), (0.027, z - 0.005), (0.027, z + 0.005), (0.0245, z + 0.005)],
                            8, m, closed=True), "Alch_LeatherDark", w)
    for (x, y), mat in (((0.008, 0.006), "Alch_Brass"), ((-0.007, 0.008), "Alch_Cork"),
                        ((0.0, -0.009), "Alch_Brass")):
        gear_part.add(lathe([(0, 0.05), (0.0045, 0.05), (0.0045, 0.085), (0.003, 0.09), (0, 0.09)], 6,
                            m @ Matrix.Translation((x, y, 0))), mat, w)


def build_shells(arm, mats, ref):
    """Shirt, bracers, trousers and boots: offset shells of the body pieces, keeping their skin weights."""
    pieces = []
    for name in SHELLS:
        src = bpy.data.objects[name]
        obj = src.copy()
        obj.data = src.data.copy()
        src.users_collection[0].objects.link(obj)
        obj.data.materials.clear()
        mw = obj.matrix_world
        for mat in ("Alch_Linen", "Alch_LeatherDark", "Alch_Trousers", "Alch_Leather"):  # dark bracers, brown boots
            obj.data.materials.append(mats[mat])
        for poly in obj.data.polygons:
            c = mw @ poly.center
            if name in ("Body_Chest", "Body_Arms"): poly.material_index = 1 if abs(c.x) > 0.50 else 0
            else: poly.material_index = 3 if c.z < 0.44 else 2
        pieces.append(obj)
    with bpy.context.temp_override(active_object=pieces[0], object=pieces[0], selected_objects=pieces,
                                   selected_editable_objects=pieces):
        bpy.ops.object.join()
    clothes = pieces[0]
    clothes.name = clothes.data.name = "Alch_Clothes"
    me = clothes.data
    if me.has_custom_normals:
        with bpy.context.temp_override(object=clothes, active_object=clothes):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    scale = clothes.matrix_world.to_scale()[0]
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0006 / scale)
    bm.normal_update()
    mw = clothes.matrix_world
    mwi3 = mw.inverted().to_3x3()
    moves = []
    for v in bm.verts:
        p = mw @ v.co
        n = (mw.to_3x3() @ v.normal).normalized()
        if p.z > 1.2:  # shirt, thicker leather bracers on the forearms
            d = lerp(0.010, 0.016, smooth(0.47, 0.52, abs(p.x)))
        else:  # trousers, boots with a turned-down cuff
            d = lerp(0.010, 0.018, smooth(0.46, 0.42, p.z))
            d += 0.010 * smooth(0.395, 0.425, p.z) * smooth(0.475, 0.445, p.z)
            d = lerp(d, 0.012, smooth(0.12, 0.08, p.z))
        q = p + n * d
        if p.z < 0.01: q.z = max(q.z, 0.0)
        moves.append((v, mw.inverted() @ q))
    for v, co in moves: v.co = co
    bm.to_mesh(me)
    bm.free()
    finish_normals(me)
    # Gloves from the hands.
    src = bpy.data.objects["Body_Hands"]
    gloves = src.copy()
    gloves.data = src.data.copy()
    src.users_collection[0].objects.link(gloves)
    gloves.name = gloves.data.name = "Alch_Gloves"
    gloves.data.materials.clear()
    gloves.data.materials.append(mats["Alch_LeatherDark"])
    if gloves.data.has_custom_normals:
        with bpy.context.temp_override(object=gloves, active_object=gloves):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    gmw = gloves.matrix_world
    gloves.data.update()
    for v in gloves.data.vertices:
        n = (gmw.to_3x3() @ v.normal).normalized()
        v.co = gmw.inverted() @ (gmw @ v.co + n * 0.003)
    finish_normals(gloves.data)
    return clothes, gloves


# ---------------------------------------------------------------- run
def pose_arms_down(arm, lib):
    p = lib["arms"](curl=0, sh=[("R", -74)], el=[("Y", -14)])
    arm.animation_data_create()
    lib["apply_pose"](arm, p, 1, {})
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()


def rest_pose(arm):
    if arm.animation_data and arm.animation_data.action:
        act = arm.animation_data.action
        arm.animation_data.action = None
        bpy.data.actions.remove(act)
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def add_sockets(arm):
    """The potion sockets as empties on their bones, so that in Unity each one stands upright (+Y) facing out from
    the body (+Z) at the size its flask is shown. Under a bone an empty keeps its local +Y and +Z in Unity. Unity converts the file's centimetres by moving positions, not by scaling nodes, so the
    empty's scale is given in the armature's units."""
    for name, pos, out, scale, bone in SOCKETS:
        e = bpy.data.objects.new(name, None)
        e.empty_display_type = "ARROWS"
        arm.users_collection[0].objects.link(e)
        e.parent = arm
        e.parent_type = "BONE"
        e.parent_bone = bone
        bpy.context.view_layer.update()
        s = scale * arm.matrix_world.to_scale()[0]
        e.matrix_world = frame(pos, out, UP.cross(out)) @ Matrix.Diagonal((s, s, s, 1))


def export(arm):
    objs = [arm] + [o for o in arm.children if o.type in ("MESH", "EMPTY")]
    with bpy.context.temp_override(active_object=arm, selected_objects=objs):
        for o in bpy.context.view_layer.objects: o.select_set(o in objs)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(
            filepath=EXPORT, use_selection=True, object_types={"ARMATURE", "MESH", "EMPTY"}, add_leaf_bones=False,
            armature_nodetype="NULL", bake_anim=False, use_armature_deform_only=False, use_mesh_modifiers=False,
            mesh_smooth_type="OFF", apply_scale_options="FBX_SCALE_NONE", path_mode="STRIP")


def run(save=True, do_export=True):
    global SPINE
    SOCKETS.clear()
    lib = anim_lib()
    reset_scene()
    arm = lib["get_armature"]()
    rest_pose(arm)
    A = arm.matrix_world
    SPINE = [(n, (A @ arm.data.bones[n].head_local).z) for n in ("Root_M", "Spine1_M", "Spine2_M", "Chest_M")]
    mats = materials()
    ref = bpy.data.objects["Body_Head"]

    pose_arms_down(arm, lib)
    upper_arms = {s: (A @ arm.pose.bones[f"Shoulder_{s}"].head, A @ arm.pose.bones[f"Elbow_{s}"].head)
                  for s in ("L", "R")}
    clearance = Clearance()
    for name, margin in (("Body_Chest", 0.03), ("Body_Legs", 0.03), ("Body_Neck", 0.02), ("Body_Arms", 0.035),
                         ("Body_Hands", 0.03)):
        sample_posed(bpy.data.objects[name], clearance, margin)

    # The belt hugs the torso and trousers alone: the hands hang at its height and would push it out past them.
    waist = Clearance()
    for name in ("Body_Chest", "Body_Legs"):
        sample_posed(bpy.data.objects[name], waist, 0.03)

    gear_part = Part()
    build_belt(gear_part, waist)
    for p in gear_part.v: clearance.add(p, 0.015)

    poncho = to_object("Alch_Poncho", build_poncho(clearance, upper_arms), ref, arm, mats)
    outward(poncho, lambda p: Vector((CENTER.x, CENTER.y, p.z)))
    poncho_bvh = bvh_of(world_geo(poncho))
    hood = to_object("Alch_Hood", build_hood(poncho_bvh), ref, arm, mats)
    outward(hood, lambda p: Vector((0, 0.03, 1.74)))
    belt_bvh = bvh_of((gear_part.v, gear_part.f))
    build_bandolier(gear_part, bvh_of(world_geo(poncho), (gear_part.v, gear_part.f)), belt_bvh)
    build_mask(gear_part, bpy.data.objects["Body_Head"])
    solidify(poncho, 0.012, mats, "Alch_PonchoLining")
    solidify(hood, 0.012, mats, "Alch_PonchoLining")
    gear = to_object("Alch_Gear", gear_part, ref, arm, mats)

    # The solidified shells carry the weights of the surface they grew from; un-pose everything modelled here.
    for obj in (poncho, hood, gear): unpose(obj, arm)
    rest_pose(arm)

    build_shells(arm, mats, ref)
    for name in SHELLS + DROP + ["Body_Hands"]:
        bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)
    for name, mat in KEEP_MATERIAL.items():
        me = bpy.data.objects[name].data
        me.materials.clear()
        me.materials.append(mats[mat])
        if me.has_custom_normals:
            with bpy.context.temp_override(object=bpy.data.objects[name], active_object=bpy.data.objects[name]):
                bpy.ops.mesh.customdata_custom_splitnormals_clear()
        finish_normals(me)
    with bpy.context.temp_override(active_object=hood, object=hood, selected_objects=[hood, poncho],
                                   selected_editable_objects=[hood, poncho]):
        bpy.ops.object.join()
    hood.name = hood.data.name = "Alch_Cloak"
    finish_normals(hood.data)  # the solidified sides and rims too
    add_sockets(arm)
    for coll in (bpy.data.meshes, bpy.data.materials):
        for d in list(coll):
            if d.users == 0: coll.remove(d)

    if do_export:
        os.makedirs(os.path.dirname(EXPORT), exist_ok=True)
        export(arm)
    if save: bpy.ops.wm.save_as_mainfile(filepath=BLEND, copy=True)
    return arm


if __name__ == "__main__":
    run()
