"""
SummonSupport Turret Baker (Blender add-on)

Bakes a turret's Blender materials (procedural or not) into image textures and exports it as an FBX that the Unity
tool SummonSupport > Turrets > Set Up Turret From Mesh can use directly.

Two modes:
  Grayscale (default): Unity colors the turret with an element's gradient, so one bake works for every element.
    All parts share one UV layout and are baked into one linear (non-colour) texture, <Name>_Pattern.png:
      R = the value that feeds each material's Color Ramp (remapped so the ramp's first..last stop is 0..1), or the
          material's brightness when it has no ramp: where on the element's gradient the surface sits.
      G = the material's Tone (Bright = white, Dark = black; set per material in the panel). Unity shows Bright
          materials at full gradient brightness and Dark ones darker.
      B = glow: where the material emits light.
  Color: each part's colors are baked as they are, one <Name>_<Part>_BaseColor.png (+ _Emission.png) per part.

How it works, on temporary copies of the selected objects (your objects, meshes and materials are left as they are):
  1. The mesh copies get a fresh, non-overlapping UV layout (Smart UV Project; shared by all parts in Grayscale).
  2. The copies' materials are baked into textures saved in a Textures folder next to the FBX.
  3. The copies' materials are replaced by one material (per part in Color mode) that uses the baked textures,
     keeping the original roughness and metallic values (averaged by face area) in Color mode.
  4. The copies are exported with the turret FBX settings, then deleted.

Model layout the Unity tool expects: Base and Head are top-level objects (no parent empty); Barrel and Muzzle are
children of Head. Select the top-level objects; their children are included automatically.

Install: Edit > Preferences > Add-ons > Install from Disk, pick this file, enable "SummonSupport Turret Baker".
Use: 3D Viewport > N sidebar > SummonSupport tab.
"""

bl_info = {
    "name": "SummonSupport Turret Baker",
    "author": "SummonSupport",
    "version": (1, 1, 0),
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


TONE_ITEMS = [
    ('BRIGHT', "Bright", "Shown at full brightness of the element's gradient in Unity"),
    ('DARK', "Dark", "Shown darker than the Bright materials in Unity"),
]


class SUMMONSUPPORT_PG_turret_bake(PropertyGroup):
    mode: EnumProperty(
        name="Mode",
        items=[
            ('GRAYSCALE', "Grayscale", "One pattern texture that Unity colors with each element's gradient"),
            ('COLOR', "Color", "Bake the materials' own colors"),
        ],
        default='GRAYSCALE',
    )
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


def _luminance(color):
    return 0.2126 * color[0] + 0.7152 * color[1] + 0.0722 * color[2]


def _link_source(socket):
    """The output socket feeding an input socket, skipping reroutes; None if it is not linked."""
    while socket.is_linked:
        link = socket.links[0]
        if link.from_node.type != 'REROUTE':
            return link.from_socket
        socket = link.from_node.inputs[0]
    return None


def _scalar(nodes, links, source, constant):
    """A float socket: the colour/float source converted to brightness, or a Value node holding the constant."""
    if source is None:
        node = nodes.new("ShaderNodeValue")
        node.outputs[0].default_value = constant
        return node.outputs[0]
    if source.type in {'RGBA', 'VECTOR'}:
        to_bw = nodes.new("ShaderNodeRGBToBW")
        links.new(source, to_bw.inputs[0])
        return to_bw.outputs[0]
    return source


def _pattern_value(material, nodes, links):
    """The R channel: where on the gradient this material sits (its Color Ramp's input, else its brightness)."""
    bsdf = _principled(material)
    if bsdf is None:
        return _scalar(nodes, links, None, _luminance(material.diffuse_color))
    base_color = bsdf.inputs["Base Color"]
    source = _link_source(base_color)
    if source is None:
        return _scalar(nodes, links, None, _luminance(base_color.default_value))
    ramp = source.node
    if ramp.type != 'VALTORGB':
        return _scalar(nodes, links, source, 0.0)

    # Unity's gradient replaces the ramp, so the ramp's first..last stop is stretched over the whole gradient.
    fac = ramp.inputs["Fac"]
    value = _scalar(nodes, links, _link_source(fac), fac.default_value)
    stops = ramp.color_ramp.elements
    low, high = stops[0].position, stops[len(stops) - 1].position
    if high - low < 1e-4:
        return value
    remap = nodes.new("ShaderNodeMapRange")
    remap.clamp = True
    links.new(value, remap.inputs["Value"])
    remap.inputs["From Min"].default_value = low
    remap.inputs["From Max"].default_value = high
    return remap.outputs["Result"]


def _glow_value(material, nodes, links):
    """The B channel: 1 where the material glows (its emission colour's brightness when that is a texture)."""
    if not _emits(material):
        return _scalar(nodes, links, None, 0.0)
    return _scalar(nodes, links, _link_source(_principled(material).inputs["Emission Color"]), 1.0)


def _output_pattern(material):
    """Rewires a (temporary) material to emit the pattern colour (value, tone, glow), so an EMIT bake records it."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    output = next((n for n in nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None)
    if output is None:
        output = nodes.new("ShaderNodeOutputMaterial")
    combine = nodes.new("ShaderNodeCombineColor")
    links.new(_pattern_value(material, nodes, links), combine.inputs["Red"])
    combine.inputs["Green"].default_value = 1.0 if material.summonsupport_tone == 'BRIGHT' else 0.0
    links.new(_glow_value(material, nodes, links), combine.inputs["Blue"])
    emission = nodes.new("ShaderNodeEmission")
    emission.inputs["Strength"].default_value = 1.0
    links.new(combine.outputs["Color"], emission.inputs["Color"])
    links.new(emission.outputs["Emission"], output.inputs["Surface"])


def _turret_materials(objects):
    """The materials used by these objects and their children, each once, in order."""
    found = []
    for obj in _with_descendants(objects):
        if obj.type == 'MESH':
            for material in obj.data.materials:
                if material is not None and material not in found:
                    found.append(material)
    return found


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
        folder = os.path.abspath(bpy.path.abspath(settings.export_folder))  # images save relative to the .blend otherwise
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
            written = baker.bake_pattern() if settings.mode == 'GRAYSCALE' else baker.bake_all()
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

    def _unwrap(self, copies):
        """One non-overlapping UV layout shared by all of the copies (Smart UV Project packs them together)."""
        for copy in copies:
            mesh = copy.data
            while mesh.uv_layers:
                mesh.uv_layers.remove(mesh.uv_layers[0])
            mesh.uv_layers.new(name="UVMap")
        self._select_only(copies)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode='OBJECT')

    def _new_image(self, label, linear=False):
        image = bpy.data.images.new(f"{self.name}_{label}", self.size, self.size, alpha=False)
        if linear:
            image.colorspace_settings.name = 'Non-Color'
        self.temp_ids.append(image)
        return image

    def _bake_into(self, copies, image, bake_type, pass_filter):
        # Every material on the copies gets the target image as its active node: Blender bakes into that node.
        for copy in copies:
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
        self._select_only(copies)
        bpy.ops.object.bake(type=bake_type, pass_filter=pass_filter, margin=self.margin,
                            margin_type='EXTEND', use_clear=True, target='IMAGE_TEXTURES')

    def _save(self, image, label):
        path = os.path.join(self.texture_folder, f"{self.name}_{label}.png")
        image.filepath_raw = path
        image.file_format = 'PNG'
        image.save()
        return path

    def _prepare_scene(self):
        scene = self.context.scene
        self.scene_state = (scene.render.engine, scene.cycles.samples, scene.cycles.device,
                            scene.render.bake.use_selected_to_active)
        scene.render.engine = 'CYCLES'
        scene.cycles.samples = 4
        scene.cycles.device = 'CPU'
        scene.render.bake.use_selected_to_active = False

    def _copy_materials(self, mesh):
        """Gives the mesh copies of its materials, so the bake nodes never touch the source materials."""
        for index, material in enumerate(mesh.materials):
            if material is None:
                continue
            material_copy = material.copy()
            self.temp_ids.append(material_copy)
            mesh.materials[index] = material_copy

    @staticmethod
    def _use_only(mesh, material):
        mesh.materials.clear()
        mesh.materials.append(material)
        for poly in mesh.polygons:
            poly.material_index = 0

    def bake_pattern(self):
        """Grayscale mode: every part into one shared <Name>_Pattern.png (value, tone, glow) and one material."""
        self._prepare_scene()
        copies = [c for c in self.copies.values()
                  if c.type == 'MESH' and any(m is not None and m.use_nodes for m in c.data.materials)]
        if not copies:
            raise RuntimeError("no mesh with node materials to bake")
        for copy in copies:
            self._copy_materials(copy.data)
        for material in {m for copy in copies for m in copy.data.materials if m is not None and m.use_nodes}:
            _output_pattern(material)

        self._unwrap(copies)
        pattern = self._new_image("Pattern", linear=True)
        self._bake_into(copies, pattern, 'EMIT', set())
        written = [self._save(pattern, "Pattern")]

        material = bpy.data.materials.new(f"{self.name}_Pattern")
        self.temp_ids.append(material)
        material.use_nodes = True
        image_node = material.node_tree.nodes.new("ShaderNodeTexImage")
        image_node.image = pattern
        material.node_tree.links.new(image_node.outputs["Color"], _principled(material).inputs["Base Color"])
        for copy in copies:
            self._use_only(copy.data, material)
        return written

    def bake_all(self):
        """Color mode: each part's own colours into <Name>_<Part>_BaseColor.png (+ _Emission.png)."""
        self._prepare_scene()
        written = []
        for source, copy in self.copies.items():
            if copy.type != 'MESH':
                continue
            mesh = copy.data
            if not any(m is not None and m.use_nodes for m in mesh.materials):
                continue
            part = self.original_names[source]

            self._copy_materials(mesh)
            principled = [_principled(m) for m in mesh.materials]
            roughness = _area_weighted(mesh, [_input_value(p, "Roughness", 0.5) for p in principled], 0.5)
            metallic = _area_weighted(mesh, [_input_value(p, "Metallic", 0.0) for p in principled], 0.0)
            emits = any(_emits(m) for m in mesh.materials)

            self._unwrap([copy])

            base_color = self._new_image(f"{part}_BaseColor")
            self._bake_into([copy], base_color, 'DIFFUSE', {'COLOR'})
            written.append(self._save(base_color, f"{part}_BaseColor"))

            emission = None
            if emits:
                emission = self._new_image(f"{part}_Emission")
                self._bake_into([copy], emission, 'EMIT', set())
                written.append(self._save(emission, f"{part}_Emission"))

            self._use_only(mesh, self._baked_material(part, base_color, emission, roughness, metallic))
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
        # Unity drops n-gons it can't triangulate (self-intersecting ones), leaving holes; Blender's triangulation keeps them.
        for copy in copies:
            if copy.type == 'MESH':
                triangulate = copy.modifiers.new("SummonSupport_Triangulate", 'TRIANGULATE')
                triangulate.quad_method = 'BEAUTY'
                triangulate.ngon_method = 'BEAUTY'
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
        layout.prop(settings, "mode", expand=True)
        layout.prop(settings, "turret_name")
        layout.label(text=f"Exports {settings.resolved_name()}.fbx")
        layout.prop(settings, "export_folder")
        row = layout.row()
        row.prop(settings, "texture_size")
        row.prop(settings, "margin")
        if settings.mode == 'GRAYSCALE':
            materials = _turret_materials(context.selected_objects)
            box = layout.box()
            box.label(text="Material Tone in Unity")
            if not materials:
                box.label(text="Select the turret to list its materials.")
            for material in materials:
                row = box.row()
                row.label(text=material.name, icon='MATERIAL')
                row.prop(material, "summonsupport_tone", expand=True)
        layout.operator(SUMMONSUPPORT_OT_bake_export_turret.bl_idname, icon='RENDER_STILL')
        layout.label(text="Select Base and Head (children come along).", icon='INFO')


classes = (SUMMONSUPPORT_PG_turret_bake, SUMMONSUPPORT_OT_bake_export_turret, SUMMONSUPPORT_PT_turret_bake)


def register():
    for cls in classes:
        bpy.utils.register_class(cls)
    bpy.types.Scene.summonsupport_turret_bake = PointerProperty(type=SUMMONSUPPORT_PG_turret_bake)
    # Saved with each material in the .blend, so the choice is made once per material.
    bpy.types.Material.summonsupport_tone = EnumProperty(
        name="Tone", items=TONE_ITEMS, default='BRIGHT',
        description="How bright this material shows the element's gradient in Unity (Grayscale bakes)",
    )


def unregister():
    del bpy.types.Material.summonsupport_tone
    del bpy.types.Scene.summonsupport_turret_bake
    for cls in reversed(classes):
        bpy.utils.unregister_class(cls)


if __name__ == "__main__":
    register()
