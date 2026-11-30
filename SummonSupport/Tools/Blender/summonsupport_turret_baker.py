"""
SummonSupport Turret Baker (Blender add-on)

Bakes a turret's Blender materials (procedural or not) into image textures and exports it as an FBX that the Unity
tool SummonSupport > Turrets > Set Up Turret From Mesh can use directly.

How it works, on temporary copies of the selected objects (your objects, meshes and materials are left as they are):
  1. Each mesh copy gets a fresh, non-overlapping UV layout (Smart UV Project).
  2. All of the copy's materials are baked into one Base Color texture (and an Emission texture when a material
     glows) per part: <Name>_<Part>_BaseColor.png, saved in a Textures folder next to the FBX.
  3. The copy's materials are replaced by one material per part that uses the baked textures, keeping the
     original roughness and metallic values (averaged by face area).
  4. The copies are exported with the turret FBX settings, then deleted.

Model layout the Unity tool expects: Base and Head are top-level objects (no parent empty); Barrel and Muzzle are
children of Head. Select the top-level objects; their children are included automatically.

Install: Edit > Preferences > Add-ons > Install from Disk, pick this file, enable "SummonSupport Turret Baker".
Use: 3D Viewport > N sidebar > SummonSupport tab.
"""

bl_info = {
    "name": "SummonSupport Turret Baker",
    "author": "SummonSupport",
    "version": (1, 0, 0),
    "blender": (4, 2, 0),
    "location": "View3D > Sidebar > SummonSupport",
    "description": "Bake turret materials to textures and export an FBX for Unity",
    "category": "Import-Export",
}

import math
import os

import bpy
from bpy.props import EnumProperty, IntProperty, PointerProperty, StringProperty
from bpy.types import Operator, Panel, PropertyGroup

TEXTURES_SUBFOLDER = "Textures"
TEMP_COLLECTION = "SummonSupport_BakeTemp"
SOURCE_SUFFIX = "__bake_source"

# FBX settings for turrets (same as the "SummonSupport Turret" export preset): Blender's default axes, units baked
# so Unity doesn't add a x100 scale, no animation (the head turn and recoil are done by TurretAimRig in Unity).
FBX_SETTINGS = dict(
    use_selection=True,
    object_types={'EMPTY', 'MESH'},
    use_custom_props=False,
    global_scale=1.0,
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL',
    use_space_transform=True,
    bake_space_transform=False,
    axis_forward='-Z',
    axis_up='Y',
    use_mesh_modifiers=True,
    mesh_smooth_type='OFF',
    use_tspace=False,
    add_leaf_bones=False,
    bake_anim=False,
    path_mode='RELATIVE',
    embed_textures=False,
)


class SUMMONSUPPORT_PG_turret_bake(PropertyGroup):
    turret_name: StringProperty(
        name="Name",
        description="FBX and texture file name. Empty: the .blend file's name",
        default="",
    )
    export_folder: StringProperty(
        name="Folder",
        description="Where the FBX goes (textures go in a Textures folder inside it), e.g. the Unity project's "
                    "Assets/Meshes/Turrets_Meshes",
        subtype='DIR_PATH',
        default="",
    )
    texture_size: EnumProperty(
        name="Texture Size",
        items=[("512", "512", ""), ("1024", "1024", ""), ("2048", "2048", "")],
        default="1024",
    )
    margin: IntProperty(
        name="Bleed (px)",
        description="How far the baked colour bleeds past each UV island, so mipmaps don't show seams",
        default=8, min=0, max=64,
    )

    def resolved_name(self):
        if self.turret_name.strip():
            return bpy.path.clean_name(self.turret_name.strip())
        return bpy.path.clean_name(bpy.path.display_name_from_filepath(bpy.data.filepath)) or "Turret"


def _with_descendants(objects):
    result = []
    def add(obj):
        if obj in result or obj.type not in {'MESH', 'EMPTY'}:
            return
        result.append(obj)
        for child in obj.children:
            add(child)
    for obj in objects:
        add(obj)
    return result


def _principled(material):
    if material is None or not material.use_nodes:
        return None
    return next((n for n in material.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)


def _input_value(node, name, fallback):
    if node is None or name not in node.inputs:
        return fallback
    return node.inputs[name].default_value


def _emits(material):
    node = _principled(material)
    if node is None:
        return False
    strength_input = node.inputs.get("Emission Strength")
    color_input = node.inputs.get("Emission Color")
    if strength_input is None or color_input is None:
        return False
    if not strength_input.is_linked and strength_input.default_value <= 0.0:
        return False
    return color_input.is_linked or any(c > 0.0 for c in color_input.default_value[:3])


def _area_weighted(mesh, slot_values, fallback):
    """slot_values[i] is the value for material slot i; averaged over the faces by area."""
    total, weight = 0.0, 0.0
    for poly in mesh.polygons:
        if poly.material_index < len(slot_values):
            total += slot_values[poly.material_index] * poly.area
            weight += poly.area
    return total / weight if weight > 0.0 else fallback


class SUMMONSUPPORT_OT_bake_export_turret(Operator):
    """Bake the selected turret's materials into textures and export it as an FBX for Unity"""
    bl_idname = "summonsupport.bake_export_turret"
    bl_label = "Bake & Export Turret"
    bl_options = {'REGISTER'}

    @classmethod
    def poll(cls, context):
        return context.mode == 'OBJECT' and any(o.type in {'MESH', 'EMPTY'} for o in context.selected_objects)

    def execute(self, context):
        settings = context.scene.summonsupport_turret_bake
        folder = bpy.path.abspath(settings.export_folder)
        if not settings.export_folder.strip() or not os.path.isdir(folder):
            self.report({'ERROR'}, "Set an existing export folder first.")
            return {'CANCELLED'}

        selected = set(context.selected_objects)
        tops = [o for o in context.selected_objects if o.parent not in selected]
        sources = _with_descendants(tops)
        if not any(o.type == 'MESH' for o in sources):
            self.report({'ERROR'}, "Select the turret's meshes.")
            return {'CANCELLED'}
        parented_tops = [o.name for o in tops if o.parent is not None]
        if parented_tops:
            self.report({'WARNING'}, f"{', '.join(parented_tops)} have unselected parents; they are exported as top-level objects.")

        name = settings.resolved_name()
        texture_folder = os.path.join(folder, TEXTURES_SUBFOLDER)
        os.makedirs(texture_folder, exist_ok=True)
        fbx_path = os.path.join(folder, name + ".fbx")

        baker = _TurretBake(context, sources, name, int(settings.texture_size), settings.margin, texture_folder)
        try:
            baker.make_copies()
            written = baker.bake_all()
            baker.export(fbx_path)
        except RuntimeError as error:
            self.report({'ERROR'}, f"Bake failed: {error}")
            return {'CANCELLED'}
        finally:
            baker.clean_up()

        self.report({'INFO'}, f"Exported {fbx_path} with {len(written)} textures.")
        return {'FINISHED'}


class _TurretBake:
    """Holds everything the bake creates, so clean_up can remove it whatever happens."""

    def __init__(self, context, sources, name, size, margin, texture_folder):
        self.context = context
        self.sources = sources
        self.name = name
        self.size = size
        self.margin = margin
        self.texture_folder = texture_folder
        self.copies = {}            # source -> copy
        self.original_names = {}    # source -> its name before the bake
        self.temp_ids = []          # meshes, materials and images made for the bake
        self.collection = None
        self.scene_state = None
        self.active = context.view_layer.objects.active
        self.selected = list(context.selected_objects)

    def make_copies(self):
        scene = self.context.scene
        self.collection = bpy.data.collections.new(TEMP_COLLECTION)
        scene.collection.children.link(self.collection)

        # The copies take the sources' names (the Unity tool finds Head, Barrel and Muzzle by name).
        for source in self.sources:
            self.original_names[source] = source.name
            source.name = source.name + SOURCE_SUFFIX
        for source in self.sources:
            copy = source.copy()
            if source.type == 'MESH':
                copy.data = source.data.copy()
                self.temp_ids.append(copy.data)
            copy.animation_data_clear()
            self.collection.objects.link(copy)
            copy.name = self.original_names[source]
            self.copies[source] = copy
        for source, copy in self.copies.items():
            parent_copy = self.copies.get(source.parent)
            if parent_copy is not None:
                copy.parent = parent_copy
                copy.matrix_parent_inverse = source.matrix_parent_inverse.copy()
            else:
                world = source.matrix_world.copy()
                copy.parent = None
                copy.matrix_world = world
        self.context.view_layer.update()

    def _select_only(self, objects):
        for obj in self.context.view_layer.objects:
            obj.select_set(False)
        for obj in objects:
            obj.hide_set(False)
            obj.select_set(True)
        self.context.view_layer.objects.active = objects[0]

    def _unwrap(self, copy):
        mesh = copy.data
        while mesh.uv_layers:
            mesh.uv_layers.remove(mesh.uv_layers[0])
        mesh.uv_layers.new(name="UVMap")
        self._select_only([copy])
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode='OBJECT')

    def _new_image(self, label):
        image = bpy.data.images.new(f"{self.name}_{label}", self.size, self.size, alpha=False)
        self.temp_ids.append(image)
        return image

    def _bake_into(self, copy, image, bake_type, pass_filter):
        # Every material on the copy gets the target image as its active node: Blender bakes into that node.
        for material in copy.data.materials:
            if material is None or not material.use_nodes:
                continue
            nodes = material.node_tree.nodes
            target = nodes.get("SummonSupport_BakeTarget") or nodes.new("ShaderNodeTexImage")
            target.name = "SummonSupport_BakeTarget"
            target.image = image
            for node in nodes:
                node.select = False
            target.select = True
            nodes.active = target
        self._select_only([copy])
        bpy.ops.object.bake(type=bake_type, pass_filter=pass_filter, margin=self.margin,
                            margin_type='EXTEND', use_clear=True, target='IMAGE_TEXTURES')

    def _save(self, image, label):
        path = os.path.join(self.texture_folder, f"{self.name}_{label}.png")
        image.filepath_raw = path
        image.file_format = 'PNG'
        image.save()
        return path

    def bake_all(self):
        scene = self.context.scene
        self.scene_state = (scene.render.engine, scene.cycles.samples, scene.cycles.device,
                            scene.render.bake.use_selected_to_active)
        scene.render.engine = 'CYCLES'
        scene.cycles.samples = 4
        scene.cycles.device = 'CPU'
        scene.render.bake.use_selected_to_active = False

        written = []
        for source, copy in self.copies.items():
            if copy.type != 'MESH':
                continue
            mesh = copy.data
            if not any(m is not None and m.use_nodes for m in mesh.materials):
                continue
            part = self.original_names[source]

            # Material copies, so the bake nodes never touch the source materials.
            slot_materials = []
            for index, material in enumerate(mesh.materials):
                if material is None:
                    continue
                material_copy = material.copy()
                self.temp_ids.append(material_copy)
                mesh.materials[index] = material_copy
                slot_materials.append(material_copy)

            principled = [_principled(m) for m in mesh.materials]
            roughness = _area_weighted(mesh, [_input_value(p, "Roughness", 0.5) for p in principled], 0.5)
            metallic = _area_weighted(mesh, [_input_value(p, "Metallic", 0.0) for p in principled], 0.0)
            emits = any(_emits(m) for m in mesh.materials)

            self._unwrap(copy)

            base_color = self._new_image(f"{part}_BaseColor")
            self._bake_into(copy, base_color, 'DIFFUSE', {'COLOR'})
            written.append(self._save(base_color, f"{part}_BaseColor"))

            emission = None
            if emits:
                emission = self._new_image(f"{part}_Emission")
                self._bake_into(copy, emission, 'EMIT', set())
                written.append(self._save(emission, f"{part}_Emission"))

            baked = self._baked_material(part, base_color, emission, roughness, metallic)
            mesh.materials.clear()
            mesh.materials.append(baked)
            for poly in mesh.polygons:
                poly.material_index = 0
        return written

    def _baked_material(self, part, base_color, emission, roughness, metallic):
        material = bpy.data.materials.new(f"{self.name}_{part}")
        self.temp_ids.append(material)
        material.use_nodes = True
        nodes, links = material.node_tree.nodes, material.node_tree.links
        bsdf = _principled(material)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        color_node = nodes.new("ShaderNodeTexImage")
        color_node.image = base_color
        links.new(color_node.outputs["Color"], bsdf.inputs["Base Color"])
        if emission is not None:
            emission_node = nodes.new("ShaderNodeTexImage")
            emission_node.image = emission
            links.new(emission_node.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0
        return material

    def export(self, fbx_path):
        copies = list(self.copies.values())
        self._select_only(copies)
        bpy.ops.export_scene.fbx(filepath=fbx_path, **FBX_SETTINGS)

    def clean_up(self):
        if self.context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        scene = self.context.scene
        if self.scene_state is not None:
            (scene.render.engine, scene.cycles.samples, scene.cycles.device,
             scene.render.bake.use_selected_to_active) = self.scene_state
        for copy in self.copies.values():
            bpy.data.objects.remove(copy, do_unlink=True)
        for data in reversed(self.temp_ids):
            collection = {bpy.types.Mesh: bpy.data.meshes, bpy.types.Material: bpy.data.materials,
                          bpy.types.Image: bpy.data.images}[type(data)]
            if data.name in collection and collection[data.name] == data:
                collection.remove(data)
        if self.collection is not None:
            bpy.data.collections.remove(self.collection)
        for source, name in self.original_names.items():
            source.name = name
        for obj in self.context.view_layer.objects:
            obj.select_set(obj in self.selected)
        self.context.view_layer.objects.active = self.active


class SUMMONSUPPORT_PT_turret_bake(Panel):
    bl_label = "Turret Bake & Export"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "SummonSupport"

    def draw(self, context):
        settings = context.scene.summonsupport_turret_bake
        layout = self.layout
        layout.prop(settings, "turret_name")
        layout.label(text=f"Exports {settings.resolved_name()}.fbx")
        layout.prop(settings, "export_folder")
        row = layout.row()
        row.prop(settings, "texture_size")
        row.prop(settings, "margin")
        layout.operator(SUMMONSUPPORT_OT_bake_export_turret.bl_idname, icon='RENDER_STILL')
        layout.label(text="Select Base and Head (children come along).", icon='INFO')


classes = (SUMMONSUPPORT_PG_turret_bake, SUMMONSUPPORT_OT_bake_export_turret, SUMMONSUPPORT_PT_turret_bake)


def register():
    for cls in classes:
        bpy.utils.register_class(cls)
    bpy.types.Scene.summonsupport_turret_bake = PointerProperty(type=SUMMONSUPPORT_PG_turret_bake)


def unregister():
    del bpy.types.Scene.summonsupport_turret_bake
    for cls in reversed(classes):
        bpy.utils.unregister_class(cls)


if __name__ == "__main__":
    register()
