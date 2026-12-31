import os
import sys
import math
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import generate_textures
import samurai_mesh_gen
import samurai_anim_gen


PROJECT_ROOT = r"C:\Users\k0629\KKKMC"
TEX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Prefub", "SamuraiAction", "Models", "Textures")
FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Prefub", "SamuraiAction", "Models", "SamuraiCharacter.fbx")
BLEND_PATH = os.path.join(SCRIPT_DIR, "SamuraiCharacter.blend")
PREVIEW_PATH = r"C:\Users\k0629\.gemini\antigravity\brain\44e3f293-09d3-443a-8253-12152fc3ee81\scratch\blender_preview.png"


def render_preview(arm_obj, wakizashi_obj, filepath):
    """Render a clean Blender Workbench preview of our samurai in posed Chudan stance."""
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    wakizashi_obj.hide_render = True
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.render.resolution_x = 960
    scene.render.resolution_y = 960
    scene.render.filepath = filepath

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    cam_data.lens = 55
    cam_obj.location = Vector((-0.85, -2.65, 1.18))
    direction = Vector((0.0, 0.0, 0.96)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    bpy.ops.render.render(write_still=True)

    wakizashi_obj.hide_render = False
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data)
    print(f"[BuildAll] Rendered preview: {filepath}")


def export_fbx(arm_obj, meshes, filepath):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)

    # Reset pose to rest pose cleanly before FBX export (NLA tracks remain intact!)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    samurai_anim_gen.reset_pose(arm_obj)
    bpy.ops.object.mode_set(mode='OBJECT')

    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        armature_nodetype='NULL',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.2,
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        path_mode='RELATIVE',
    )
    print(f"[BuildAll] Exported FBX: {filepath}")


def main():
    generate_textures.generate_all(TEX_DIR)
    arm_obj, body_obj, katana_r, wakizashi_l, scabbard_l = samurai_mesh_gen.build_complete_samurai(TEX_DIR)
    samurai_anim_gen.create_all_animations(arm_obj)

    # Save master .blend file so user can also open & sculpt/edit directly in Blender 5.1!
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[BuildAll] Saved master blend: {BLEND_PATH}")

    # Render preview in Chudan pose (hide offhand wakizashi for single-katana preview)
    render_preview(arm_obj, wakizashi_l, PREVIEW_PATH)

    # Export clean rigged + 17-animation FBX directly into Unity project!
    export_fbx(arm_obj, [body_obj, katana_r, wakizashi_l, scabbard_l], FBX_PATH)
    print("[BuildAll] COMPLETE!")


if __name__ == "__main__":
    main()
