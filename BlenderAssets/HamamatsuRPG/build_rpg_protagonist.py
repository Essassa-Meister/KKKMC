import os
import math
import numpy as np
import bpy
import bmesh
from mathutils import Vector, Euler

TEX_OUT = r"C:\Users\k0629\KKKMC\Assets\Prefub\HamamatsuRPG\Models\Textures"
FBX_OUT = r"C:\Users\k0629\KKKMC\Assets\Prefub\HamamatsuRPG\Models\RPG_Protagonist.fbx"
BLEND_OUT = r"C:\Users\k0629\KKKMC\BlenderAssets\HamamatsuRPG\RPG_Protagonist.blend"


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_yokai_face_texture(filepath):
    """512x512 bright, expressive Yo-kai Watch 2 style protagonist face texture."""
    size = 512
    y_i, x_i = np.mgrid[0:size, 0:size].astype(np.float32)
    fx = (x_i / (size - 1.0) - 0.5) * 2.0
    fy = (y_i / (size - 1.0) - 0.5) * 2.0
    ax = np.abs(fx)

    img = np.ones((size, size, 4), dtype=np.float32)
    img[..., :3] = np.array([0.98, 0.86, 0.75], dtype=np.float32)

    # Warm cheerful cheek blush
    blush = (1.0 - smoothstep(0.0, 0.17, np.sqrt((ax - 0.30) ** 2 + (fy + 0.08) ** 2)))[..., None] * 0.28
    img[..., :3] = img[..., :3] * (1.0 - blush) + np.array([0.98, 0.58, 0.56]) * blush

    # Cheerful bright smile
    smile_y = -0.32 + (fx ** 2) * 0.55
    smile = (1.0 - smoothstep(0.008, 0.018, np.abs(fy - smile_y))) * (1.0 - smoothstep(0.11, 0.16, ax))
    img[..., :3] = img[..., :3] * (1.0 - smile[..., None] * 0.85) + np.array([0.42, 0.18, 0.16]) * (smile[..., None] * 0.85)

    # Big vibrant Yo-kai Watch style eyes
    ex_c, ey_c = 0.25, 0.04
    d_eye = np.sqrt(((ax - ex_c) / 0.135) ** 2 + ((fy - ey_c) / 0.125) ** 2)
    sclera = smoothstep(1.04, 0.92, d_eye)
    img[..., :3] = img[..., :3] * (1.0 - sclera[..., None]) + np.array([0.99, 0.99, 0.98]) * sclera[..., None]

    d_iris = np.sqrt(((ax - (ex_c - 0.005)) / 0.088) ** 2 + ((fy - ey_c) / 0.098) ** 2)
    iris = smoothstep(1.05, 0.90, d_iris) * sclera
    iris_col = np.array([0.16, 0.14, 0.18]) * (1.0 - smoothstep(-0.08, 0.08, -(fy - ey_c))[..., None]) + np.array([0.38, 0.24, 0.16]) * smoothstep(-0.08, 0.08, -(fy - ey_c))[..., None]
    img[..., :3] = img[..., :3] * (1.0 - iris[..., None]) + iris_col * iris[..., None]

    # Big bright twin catchlights
    hl1 = 1.0 - smoothstep(0.022, 0.032, np.sqrt((ax - (ex_c - 0.032)) ** 2 + (fy - (ey_c + 0.036)) ** 2))
    hl2 = 1.0 - smoothstep(0.012, 0.020, np.sqrt((ax - (ex_c + 0.028)) ** 2 + (fy - (ey_c - 0.028)) ** 2))
    hl = np.clip(hl1 + hl2, 0.0, 1.0)[..., None] * sclera[..., None]
    img[..., :3] = img[..., :3] * (1.0 - hl) + np.array([1.0, 1.0, 1.0]) * hl

    # Upper eyelid arch + bold brows
    lid = smoothstep(1.12, 0.96, np.abs((ax - ex_c) / 0.14)) * (1.0 - smoothstep(0.012, 0.026, np.abs(fy - (ey_c + 0.105 - 0.16 * ((ax - ex_c) / 0.14) ** 2))))
    brow = smoothstep(0.11, 0.14, ax) * smoothstep(0.40, 0.36, ax) * (1.0 - smoothstep(0.014, 0.024, np.abs(fy - (0.24 - 0.12 * (ax - 0.24) ** 2))))
    dark = np.clip(lid + brow, 0.0, 1.0)[..., None]
    img[..., :3] = img[..., :3] * (1.0 - dark) + np.array([0.10, 0.08, 0.10]) * dark

    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    bimg = bpy.data.images.new("ProtagFace", width=size, height=size, alpha=True)
    bimg.pixels.foreach_set(np.clip(img, 0.0, 1.0).ravel())
    bimg.filepath_raw = filepath
    bimg.file_format = 'PNG'
    bimg.save()
    bpy.data.images.remove(bimg)


def make_mat(name, col, tex=None, rough=0.65, metal=0.0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = col
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = col
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if tex and os.path.exists(tex):
        tn = m.node_tree.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(tex, check_existing=True)
        m.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def set_smooth(obj, subsurf=1):
    if subsurf > 0:
        mod = obj.modifiers.new("Sub", 'SUBSURF')
        mod.levels = subsurf
        mod.render_levels = subsurf
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.data.polygons.foreach_set('use_smooth', [True] * len(obj.data.polygons))
    obj.data.update()


def add_sphere_part(name, loc, scale, mat, subsurf=1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    o.data.materials.append(mat)
    set_smooth(o, subsurf)
    return o


def add_cyl_part(name, loc, rot, radius, depth, mat, subsurf=1):
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=radius, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    o.data.materials.append(mat)
    set_smooth(o, subsurf)
    return o


def build_face_head(mat_face):
    """Cute slightly stylized Yo-kai Watch 2 proportions head facing -Y (Z: 1.08 .. 1.44)."""
    u_s, v_s = 32, 24
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    zc, rx, ry, rz = 1.25, 0.145, 0.155, 0.155
    grid = []
    for iv in range(v_s + 1):
        v = iv / float(v_s)
        phi = -math.pi * 0.49 + math.pi * 0.98 * v
        row = []
        for iu in range(u_s):
            u = iu / float(u_s)
            th = (u - 0.5) * math.pi * 2.0
            taper = (0.45 + 0.55 * (v / 0.40)) if v < 0.40 else 1.0
            x = -math.sin(th) * rx * math.cos(phi) * taper
            y = -math.cos(th) * ry * math.cos(phi) * (0.95 if math.cos(th) > 0.2 else 1.0)
            z = zc + math.sin(phi) * rz
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for iv in range(v_s):
        v0 = max(0.0, min(1.0, (iv / float(v_s) - 0.08) / 0.78))
        v1 = max(0.0, min(1.0, ((iv + 1) / float(v_s) - 0.08) / 0.78))
        for iu in range(u_s):
            iun = (iu + 1) % u_s
            u0 = max(0.0, min(1.0, (iu / float(u_s) - 0.27) / 0.46))
            u1 = max(0.0, min(1.0, ((iu + 1) / float(u_s) - 0.27) / 0.46))
            try:
                f = bm.faces.new((grid[iv][iu], grid[iv][iun], grid[iv + 1][iun], grid[iv + 1][iu]))
                f.loops[0][uv].uv = (u0, v0)
                f.loops[1][uv].uv = (u1, v0)
                f.loops[2][uv].uv = (u1, v1)
                f.loops[3][uv].uv = (u0, v1)
                f.smooth = True
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("ProtagHead_Mesh")
    bm.to_mesh(mesh); bm.free()
    obj = bpy.data.objects.new("ProtagHead", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat_face)
    set_smooth(obj, 1)
    return obj


def build_protagonist():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    face_path = os.path.join(TEX_OUT, "tex_protag_face.png")
    make_yokai_face_texture(face_path)

    mats = {
        "Face":     make_mat("PMat_Face",     (1, 1, 1, 1), face_path, 0.70),
        "Skin":     make_mat("PMat_Skin",     (0.98, 0.86, 0.75, 1), rough=0.72),
        "Hair":     make_mat("PMat_Hair",     (0.24, 0.16, 0.12, 1), rough=0.48),
        "Jacket":   make_mat("PMat_Jacket",   (0.88, 0.20, 0.18, 1), rough=0.68),  # Vibrant Yo-kai Watch red-white hoodie!
        "White":    make_mat("PMat_White",    (0.96, 0.96, 0.94, 1), rough=0.72),
        "Shorts":   make_mat("PMat_Shorts",   (0.18, 0.26, 0.44, 1), rough=0.76),
        "Shoes":    make_mat("PMat_Shoes",    (0.90, 0.24, 0.20, 1), rough=0.58),
        "Pack":     make_mat("PMat_Pack",     (0.94, 0.72, 0.16, 1), rough=0.72),  # Sunny yellow school backpack!
        "BikeRed":  make_mat("PMat_BikeRed",  (0.14, 0.56, 0.86, 1), rough=0.28, metal=0.65),
        "Tire":     make_mat("PMat_Tire",     (0.12, 0.13, 0.14, 1), rough=0.88),
        "Chrome":   make_mat("PMat_Chrome",   (0.84, 0.86, 0.90, 1), rough=0.20, metal=0.92),
    }

    # Build Armature (~1.42m tall cheerful Yo-kai Watch 2 protagonist!)
    arm_data = bpy.data.armatures.new("Protag_Armature")
    arm_obj = bpy.data.objects.new("Protag_Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def ab(n, h, t, p=None, c=False):
        b = eb.new(n); b.head = Vector(h); b.tail = Vector(t)
        if p:
            b.parent = eb[p]; b.use_connect = c
        return b

    ab("Hips",  (0, 0, 0.66), (0, 0, 0.84))
    ab("Chest", (0, 0, 0.84), (0, 0, 1.08), "Hips", True)
    ab("Head",  (0, 0, 1.08), (0, 0, 1.42), "Chest", True)
    for s, sf in ((-1.0, "R"), (1.0, "L")):
        ab(f"UpperArm_{sf}", (s * 0.16, 0, 1.02), (s * 0.25, 0, 0.82), "Chest")
        ab(f"LowerArm_{sf}", (s * 0.25, 0, 0.82), (s * 0.27, -0.04, 0.64), f"UpperArm_{sf}", True)
        ab(f"UpperLeg_{sf}", (s * 0.085, 0, 0.64), (s * 0.085, -0.01, 0.35), "Hips")
        ab(f"LowerLeg_{sf}", (s * 0.085, -0.01, 0.35), (s * 0.085, 0, 0.07), f"UpperLeg_{sf}", True)
    ab("Bike_Root", (0, 0, 0.34), (0, -0.45, 0.34), "Hips")
    bpy.ops.object.mode_set(mode='OBJECT')

    def skin(obj, bname):
        obj.parent = arm_obj
        m = obj.modifiers.new("Arm", 'ARMATURE'); m.object = arm_obj
        vg = obj.vertex_groups.new(name=bname)
        vg.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')
        return obj

    body_parts = []
    # Head + messy cheerful hair cap & bangs + watch on left wrist!
    body_parts.append(skin(build_face_head(mats["Face"]), "Head"))
    body_parts.append(skin(add_sphere_part("Hair_Back", (0, 0.032, 1.285), (0.158, 0.152, 0.162), mats["Hair"]), "Head"))
    for i, ang in enumerate((-38, -18, 0, 18, 38)):
        rad = math.radians(ang)
        bpy.ops.mesh.primitive_cone_add(vertices=10, radius1=0.045, depth=0.14, location=(-math.sin(rad) * 0.085, -math.cos(rad) * 0.125, 1.36), rotation=(math.radians(140), 0, rad))
        bang = bpy.context.active_object
        bang.data.materials.append(mats["Hair"]); set_smooth(bang, 1)
        body_parts.append(skin(bang, "Head"))
    # Iconic upward anime cowlick (ahoge!)
    bpy.ops.mesh.primitive_cone_add(vertices=10, radius1=0.036, depth=0.16, location=(0.0, 0.02, 1.46), rotation=(math.radians(-30), math.radians(18), 0))
    ahoge = bpy.context.active_object
    ahoge.data.materials.append(mats["Hair"]); set_smooth(ahoge, 1)
    body_parts.append(skin(ahoge, "Head"))

    # Torso hoodie + white inner shirt stripe + yellow backpack
    body_parts.append(skin(add_cyl_part("Torso_Hoodie", (0, 0, 0.91), (0, 0, 0), 0.135, 0.34, mats["Jacket"]), "Chest"))
    body_parts.append(skin(add_cyl_part("Torso_Shirt",  (0, -0.028, 0.92), (0, 0, 0), 0.115, 0.30, mats["White"]), "Chest"))
    body_parts.append(skin(add_sphere_part("Neck",      (0, 0, 1.09), (0.048, 0.048, 0.06), mats["Skin"]), "Chest"))
    body_parts.append(skin(add_sphere_part("Backpack",  (0, 0.165, 0.93), (0.14, 0.085, 0.16), mats["Pack"]), "Chest"))
    body_parts.append(skin(add_sphere_part("Pelvis",    (0, 0, 0.69), (0.135, 0.115, 0.11), mats["Shorts"]), "Hips"))

    # Arms + Watch + Legs + Sneakers
    for s, sf in ((-1.0, "R"), (1.0, "L")):
        body_parts.append(skin(add_cyl_part(f"UA_{sf}", (s * 0.20, 0, 0.92), (0, s * math.radians(24), 0), 0.052, 0.22, mats["Jacket"]), f"UpperArm_{sf}"))
        body_parts.append(skin(add_cyl_part(f"LA_{sf}", (s * 0.26, -0.02, 0.73), (math.radians(-12), s * math.radians(6), 0), 0.036, 0.20, mats["Skin"]), f"LowerArm_{sf}"))
        body_parts.append(skin(add_sphere_part(f"Hand_{sf}", (s * 0.27, -0.04, 0.63), (0.042, 0.042, 0.048), mats["Skin"]), f"LowerArm_{sf}"))
        if sf == "L":
            # Iconic Yo-kai Watch style wristwatch on left wrist!
            body_parts.append(skin(add_cyl_part("HeroWatch", (s * 0.265, -0.032, 0.675), (math.radians(-12), 0, 0), 0.046, 0.036, mats["White"], 0), f"LowerArm_{sf}"))
        body_parts.append(skin(add_cyl_part(f"UL_{sf}", (s * 0.085, 0, 0.50), (0, 0, 0), 0.068, 0.30, mats["Shorts"]), f"UpperLeg_{sf}"))
        body_parts.append(skin(add_cyl_part(f"LL_{sf}", (s * 0.085, 0, 0.22), (0, 0, 0), 0.044, 0.28, mats["Skin"]), f"LowerLeg_{sf}"))
        body_parts.append(skin(add_sphere_part(f"Shoe_{sf}", (s * 0.085, -0.045, 0.055), (0.060, 0.115, 0.055), mats["Shoes"]), f"LowerLeg_{sf}"))

    bpy.ops.object.select_all(action='DESELECT')
    for o in body_parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = body_parts[0]
    bpy.ops.object.join()
    hero_mesh = body_parts[0]
    hero_mesh.name = "RPG_Hero_Body"

    # Separate Cute Japanese City Bicycle mesh (toggled on when player presses B!)
    bike_parts = []
    # Front & Rear tires
    for wy in (-0.54, 0.52):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.30, minor_radius=0.038, major_segments=24, minor_segments=10, location=(0, wy, 0.33), rotation=(0, math.radians(90), 0))
        t = bpy.context.active_object; t.data.materials.append(mats["Tire"]); set_smooth(t, 0)
        bike_parts.append(skin(t, "Bike_Root"))
        bike_parts.append(skin(add_cyl_part("Hub", (0, wy, 0.33), (0, math.radians(90), 0), 0.045, 0.08, mats["Chrome"], 0), "Bike_Root"))
    # Frame tubes, seat, handlebars, front basket!
    bike_parts.append(skin(add_cyl_part("DownTube", (0, -0.22, 0.44), (math.radians(52), 0, 0), 0.022, 0.72, mats["BikeRed"], 0), "Bike_Root"))
    bike_parts.append(skin(add_cyl_part("SeatTube", (0, 0.14, 0.54), (math.radians(-16), 0, 0), 0.022, 0.58, mats["BikeRed"], 0), "Bike_Root"))
    bike_parts.append(skin(add_cyl_part("RearStay", (0, 0.34, 0.46), (math.radians(56), 0, 0), 0.018, 0.52, mats["BikeRed"], 0), "Bike_Root"))
    bike_parts.append(skin(add_cyl_part("FrontFork", (0, -0.46, 0.58), (math.radians(-16), 0, 0), 0.022, 0.56, mats["BikeRed"], 0), "Bike_Root"))
    bike_parts.append(skin(add_cyl_part("Handlebar", (0, -0.40, 0.88), (0, math.radians(90), 0), 0.018, 0.52, mats["Chrome"], 0), "Bike_Root"))
    bike_parts.append(skin(add_sphere_part("Saddle", (0, 0.18, 0.79), (0.09, 0.14, 0.04), mats["Tire"], 0), "Bike_Root"))
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, -0.60, 0.74))
    basket = bpy.context.active_object; basket.scale = (0.30, 0.22, 0.22); bpy.ops.object.transform_apply(scale=True)
    basket.data.materials.append(mats["Chrome"]); bike_parts.append(skin(basket, "Bike_Root"))

    bpy.ops.object.select_all(action='DESELECT')
    for o in bike_parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = bike_parts[0]
    bpy.ops.object.join()
    bike_mesh = bike_parts[0]
    bike_mesh.name = "RPG_Hero_Bicycle"

    # === 4 Looping RPG Animations (Idle, Walk, Run, Bike_Ride) ===
    bpy.context.scene.render.fps = 30
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    def set_q(bname, rx, ry, rz):
        pb = arm_obj.pose.bones[bname]
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_quaternion()

    def kf_all(frame):
        for pb in arm_obj.pose.bones:
            pb.keyframe_insert(data_path="location", frame=frame)
            pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    def make_clip(name, pose_frames):
        act = bpy.data.actions.new(name=name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        max_f = 1
        for f, fn in pose_frames:
            for pb in arm_obj.pose.bones:
                pb.rotation_mode = 'QUATERNION'
                pb.location = Vector((0, 0, 0))
                pb.rotation_quaternion = Euler((0, 0, 0), 'XYZ').to_quaternion()
            fn()
            kf_all(f)
            max_f = max(max_f, f)
        tr = arm_obj.animation_data.nla_tracks.new(); tr.name = name
        st = tr.strips.new(name, 1, act); st.action_frame_start = 1; st.action_frame_end = max_f
        arm_obj.animation_data.action = None

    # 1. Idle (cheerful gentle breathing bounce)
    def p_idle_a():
        arm_obj.pose.bones["Hips"].location = Vector((0, 0, 0))
        set_q("Chest", 2, 0, 0); set_q("UpperArm_L", 6, 0, 8); set_q("UpperArm_R", 6, 0, -8)
    def p_idle_b():
        arm_obj.pose.bones["Hips"].location = Vector((0, -0.025, 0))
        set_q("Chest", 5, 0, 0); set_q("Head", -3, 0, 0); set_q("UpperArm_L", 10, 0, 12); set_q("UpperArm_R", 10, 0, -12)
    make_clip("Idle", [(1, p_idle_a), (16, p_idle_b), (31, p_idle_a)])

    # 2. Walk (bouncy cheerful RPG walk cycle)
    def make_stride(phase, amp_leg, amp_arm, lean):
        def fn():
            s = math.sin(phase)
            arm_obj.pose.bones["Hips"].location = Vector((0, abs(math.cos(phase)) * 0.04, 0))
            set_q("Chest", lean, s * 6, 0); set_q("Head", -lean * 0.6, 0, 0)
            set_q("UpperLeg_L",  s * amp_leg, 0, 0); set_q("LowerLeg_L", max(0, -s) * amp_leg * 1.1, 0, 0)
            set_q("UpperLeg_R", -s * amp_leg, 0, 0); set_q("LowerLeg_R", max(0,  s) * amp_leg * 1.1, 0, 0)
            set_q("UpperArm_L", -s * amp_arm, 0, 10); set_q("LowerArm_L", -28, 0, 0)
            set_q("UpperArm_R",  s * amp_arm, 0, -10); set_q("LowerArm_R", -28, 0, 0)
        return fn

    make_clip("Walk", [(1, make_stride(0, 32, 28, 5)), (7, make_stride(math.pi * 0.5, 32, 28, 5)), (13, make_stride(math.pi, 32, 28, 5)), (19, make_stride(math.pi * 1.5, 32, 28, 5)), (25, make_stride(0, 32, 28, 5))])
    make_clip("Run",  [(1, make_stride(0, 52, 48, 16)), (5, make_stride(math.pi * 0.5, 52, 48, 16)), (9, make_stride(math.pi, 52, 48, 16)), (13, make_stride(math.pi * 1.5, 52, 48, 16)), (17, make_stride(0, 52, 48, 16))])

    # 4. Bike_Ride (seated pedaling with hands gripping handlebars!)
    def make_pedal(phase):
        def fn():
            s = math.sin(phase)
            arm_obj.pose.bones["Hips"].location = Vector((0, 0.16, 0.16))
            set_q("Chest", 18, 0, 0); set_q("Head", -14, 0, 0)
            set_q("UpperArm_L", -56, 0, 4); set_q("LowerArm_L", -14, 0, 0)
            set_q("UpperArm_R", -56, 0, -4); set_q("LowerArm_R", -14, 0, 0)
            set_q("UpperLeg_L", -52 + s * 22, 0, 0); set_q("LowerLeg_L", 64 - s * 24, 0, 0)
            set_q("UpperLeg_R", -52 - s * 22, 0, 0); set_q("LowerLeg_R", 64 + s * 24, 0, 0)
        return fn

    make_clip("Bike_Ride", [(1, make_pedal(0)), (5, make_pedal(math.pi * 0.5)), (9, make_pedal(math.pi)), (13, make_pedal(math.pi * 1.5)), (17, make_pedal(0))])

    # Reset pose before FBX export
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Euler((0, 0, 0), 'XYZ').to_quaternion()
    bpy.ops.object.mode_set(mode='OBJECT')

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True); hero_mesh.select_set(True); bike_mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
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
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        path_mode='RELATIVE',
    )
    print(f"[Protag] Exported {FBX_OUT} ({len(hero_mesh.data.polygons)} hero faces + bicycle + 4 animations)")


if __name__ == "__main__":
    build_protagonist()
