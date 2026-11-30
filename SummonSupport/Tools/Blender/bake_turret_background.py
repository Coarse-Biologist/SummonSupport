"""
Bakes and exports a turret .blend without opening it in your Blender session (runs a separate background Blender,
so an open file with unsaved changes is never touched, and the .blend is never saved).

Usage:
  blender -b <Turret.blend> --python bake_turret_background.py -- <summonsupport_turret_baker.py> <export folder> <Name>
          [mode=GRAYSCALE|COLOR] [bright=Material1,Material2] [dark=Material3,Material4]

  mode defaults to GRAYSCALE. bright/dark set those materials' Tone for this bake only (the .blend is never saved);
  other materials keep the Tone saved in the .blend (Bright if never set).

Example (PowerShell):
  & "C:\\Program Files\\Blender Foundation\\Blender 4.2\\blender.exe" -b "...\\Turrets\\FireTurret.blend" `
    --python Tools\\Blender\\bake_turret_background.py -- Tools\\Blender\\summonsupport_turret_baker.py `
    Assets\\Meshes\\Turrets_Meshes\\ FireTurret

The .blend must have top-level Base and Head objects (Barrel and Muzzle under Head), like the other turrets.
"""
import importlib.util
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
addon_path, export_folder, name = args[:3]
options = dict(arg.split("=", 1) for arg in args[3:])
spec = importlib.util.spec_from_file_location("summonsupport_turret_baker", addon_path)
baker = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = baker
spec.loader.exec_module(baker)
baker.register()

settings = bpy.context.scene.summonsupport_turret_bake
settings.export_folder = export_folder
settings.turret_name = name
settings.texture_size = "1024"
settings.mode = options.get("mode", "GRAYSCALE").upper()
for tone in ("bright", "dark"):
    for material_name in filter(None, options.get(tone, "").split(",")):
        bpy.data.materials[material_name.strip()].summonsupport_tone = tone.upper()

if bpy.context.mode != 'OBJECT':          # the file may have been saved in Edit Mode
    bpy.ops.object.mode_set(mode='OBJECT')
for obj in bpy.context.view_layer.objects:
    obj.select_set(False)
for part in ("Base", "Head"):
    bpy.data.objects[part].select_set(True)
bpy.context.view_layer.objects.active = bpy.data.objects["Head"]

print("BAKE RESULT", bpy.ops.summonsupport.bake_export_turret())
