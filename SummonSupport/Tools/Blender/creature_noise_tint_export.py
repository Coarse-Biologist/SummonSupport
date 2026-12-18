"""
Exports a rigged creature for the ElementalVisuals noise tint (see Assets/Scripts/ElementalVisuals/README.md),
without opening it in your Blender session: a separate background Blender runs it and the .blend is never saved.

  blender -b <Creature.blend> --python creature_noise_tint_export.py -- --fbx <out.fbx> --noise <out_Noise.png>
          --slot ElementalBlend_0_Armour=BackArmour --slot ElementalBlend_1_Head=head1,head2
          --slot ElementalBlend_2_Body=Belly,frontleg_l,frontleg_r,backleg_l,backleg_r [--size 512] [--noise-scale 3]

What it does, on the loaded copy only:
  * Gives each listed mesh object one material, named after its slot (ElementalBlend_<order>_<Part>), so
    ElementalModel's Auto-Detect Tint Slots reveals them in order. Every skinned mesh must be listed.
  * Unwraps all skinned meshes into one shared, non-overlapping UV map (UV0).
  * Bakes an object-space noise (Emit bake, Non-Color) into one greyscale texture for that UV map: the _NoiseMap of
    the ElementalNoiseTint materials. The tint spreads from the brightest noise to the darkest as affinity grows.
  * Exports the armature and meshes to FBX with one take per NLA strip (clean clip names, no "Armature|" copies).
"""
import argparse
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--fbx", required=True)
    parser.add_argument("--noise", required=True)
    parser.add_argument("--slot", action="append", required=True, help="MaterialName=Object1,Object2")
    parser.add_argument("--size", type=int, default=512)
    parser.add_argument("--noise-scale", type=float, default=3.0)
    return parser.parse_args(argv)


def skinned_meshes(armature):
    return [o for o in bpy.data.objects if o.type == 'MESH' and
            (o.parent == armature or any(m.type == 'ARMATURE' and m.object == armature for m in o.modifiers))]


def assign_slots(slot_args, meshes):
    by_name = {o.name: o for o in meshes}
    assigned = {}
    for arg in slot_args:
        name, _, objects = arg.partition("=")
        material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        for object_name in filter(None, objects.split(",")):
            obj = by_name.get(object_name)
            if obj is None:
                raise SystemExit(f"'{object_name}' is not a mesh skinned to the armature: {sorted(by_name)}")
            obj.data.materials.clear()
            obj.data.materials.append(material)
            for poly in obj.data.polygons:
                poly.material_index = 0
            assigned[obj.name] = material
    missing = sorted(set(by_name) - set(assigned))
    if missing:
        raise SystemExit(f"These meshes have no slot: {missing}")
    return sorted(set(assigned.values()), key=lambda m: m.name)


def select_only(objects, active):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = active


def unwrap_shared(meshes):
    for obj in meshes:
        while len(obj.data.uv_layers) > 1:
            obj.data.uv_layers.remove(obj.data.uv_layers[-1])
        if not obj.data.uv_layers:
            obj.data.uv_layers.new(name="UVMap")
    select_only(meshes, meshes[0])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15192, island_margin=0.02, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')


def bake_noise(meshes, materials, path, size, noise_scale):
    image = bpy.data.images.new("CreatureNoise", size, size, alpha=False, is_data=True)
    image.colorspace_settings.name = 'Non-Color'

    for material in materials:
        material.use_nodes = True
        nodes, links = material.node_tree.nodes, material.node_tree.links
        nodes.clear()
        coords = nodes.new('ShaderNodeTexCoord')
        noise = nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value = noise_scale
        noise.inputs['Detail'].default_value = 4.0
        noise.inputs['Roughness'].default_value = 0.55
        spread = nodes.new('ShaderNodeMapRange')  # noise sits around 0.3..0.7: stretch it to the full 0..1
        spread.inputs['From Min'].default_value = 0.3
        spread.inputs['From Max'].default_value = 0.7
        emission = nodes.new('ShaderNodeEmission')
        output = nodes.new('ShaderNodeOutputMaterial')
        target = nodes.new('ShaderNodeTexImage')
        target.image = image
        links.new(coords.outputs['Object'], noise.inputs['Vector'])
        links.new(noise.outputs['Fac'], spread.inputs['Value'])
        links.new(spread.outputs['Result'], emission.inputs['Color'])
        links.new(emission.outputs['Emission'], output.inputs['Surface'])
        nodes.active = target  # the bake writes into the active image node

    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 1
    select_only(meshes, meshes[0])
    bpy.ops.object.bake(type='EMIT', margin=8, use_clear=True)

    image.filepath_raw = path
    image.file_format = 'PNG'
    image.save()


def main():
    args = parse_args()
    armatures = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if len(armatures) != 1:
        raise SystemExit(f"Expected exactly one armature, found {len(armatures)}")
    armature = armatures[0]
    meshes = skinned_meshes(armature)

    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    materials = assign_slots(args.slot, meshes)
    unwrap_shared(meshes)

    armature.data.pose_position = 'REST'  # bake the rest shape, not whatever frame the file was saved on
    bake_noise(meshes, materials, args.noise, args.size, args.noise_scale)
    armature.data.pose_position = 'POSE'
    print(f"Baked {args.noise}")

    tracks = [t.name for t in armature.animation_data.nla_tracks] if armature.animation_data else []
    print(f"Exporting {len(meshes)} meshes, slots {[m.name for m in materials]}, takes {tracks}")
    select_only([armature, *meshes], armature)
    bpy.ops.export_scene.fbx(
        filepath=args.fbx,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
    )
    print(f"Wrote {args.fbx}")


main()
