import os
import math
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth(obj):
    if obj.type != 'MESH':
        return
    mesh = obj.data
    mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
    mesh.update()


def add_subsurf(obj, levels=2, apply_mod=True):
    mod = obj.modifiers.new(name="Subsurf", type='SUBSURF')
    mod.levels = levels
    mod.render_levels = levels
    mod.subdivision_type = 'CATMULL_CLARK'
    if apply_mod:
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    set_smooth(obj)


def add_solidify(obj, thickness=0.008, offset=0.0, apply_mod=True):
    mod = obj.modifiers.new(name="Solidify", type='SOLIDIFY')
    mod.thickness = thickness
    mod.offset = offset
    mod.use_even_offset = True
    if apply_mod:
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)


def create_material(name, base_color=(0.8, 0.8, 0.8, 1.0), tex_path=None, roughness=0.65, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.diffuse_color = base_color
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if tex_path and os.path.exists(tex_path):
        tex_node = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(tex_path, check_existing=True)
        tex_node.image = img
        nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def create_all_materials(tex_dir):
    def tp(fname):
        return os.path.join(tex_dir, fname)

    return {
        "Face": create_material("Mat_Face", (1, 1, 1, 1), tp("tex_face_player.png"), roughness=0.72),
        "Skin": create_material("Mat_Skin", (0.96, 0.84, 0.74, 1.0), roughness=0.72),
        "Hair": create_material("Mat_Hair", (0.12, 0.12, 0.15, 1.0), roughness=0.42, metallic=0.08),
        "Kimono": create_material("Mat_Kimono", (1, 1, 1, 1), tp("tex_kimono_blue.png"), roughness=0.78),
        "KimonoTrim": create_material("Mat_KimonoTrim", (0.13, 0.17, 0.25, 1.0), roughness=0.76),
        "InnerCollar": create_material("Mat_InnerCollar", (0.93, 0.91, 0.87, 1.0), roughness=0.80),
        "Hakama": create_material("Mat_Hakama", (1, 1, 1, 1), tp("tex_hakama.png"), roughness=0.80),
        "Obi": create_material("Mat_Obi", (0.91, 0.89, 0.83, 1.0), roughness=0.80),
        "Bandage": create_material("Mat_Bandage", (1, 1, 1, 1), tp("tex_bandage.png"), roughness=0.84),
        "Amigasa": create_material("Mat_Amigasa", (1, 1, 1, 1), tp("tex_amigasa.png"), roughness=0.82),
        "Rope": create_material("Mat_Rope", (0.68, 0.56, 0.38, 1.0), roughness=0.85),
        "Brass": create_material("Mat_Brass", (0.78, 0.63, 0.32, 1.0), roughness=0.28, metallic=0.88),
        "Blade": create_material("Mat_Blade", (1, 1, 1, 1), tp("tex_blade.png"), roughness=0.14, metallic=0.95),
        "Hilt": create_material("Mat_Hilt", (1, 1, 1, 1), tp("tex_hilt.png"), roughness=0.68, metallic=0.06),
        "Saya": create_material("Mat_Saya", (0.09, 0.08, 0.10, 1.0), roughness=0.26, metallic=0.25),
        "Waraji": create_material("Mat_Waraji", (0.62, 0.52, 0.34, 1.0), roughness=0.88),
        "Strap": create_material("Mat_Strap", (0.20, 0.18, 0.17, 1.0), roughness=0.82),
    }


def make_mesh_object(name, bm, material):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(material)
    set_smooth(obj)
    return obj


def build_loft_ring_mesh(name, rings_pts, rings_uv_v, material, closed_loop=True, cap_bottom=False, cap_top=False):
    """
    Create a clean quad-topology lofted mesh from rings of 3D points.
    Ensures outward-facing normals via bmesh.ops.recalc_face_normals.
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    ring_verts = []
    n_rings = len(rings_pts)
    n_seg = len(rings_pts[0])

    for pts in rings_pts:
        row = [bm.verts.new(Vector(p)) for p in pts]
        ring_verts.append(row)

    bm.verts.ensure_lookup_table()
    col_count = n_seg if closed_loop else (n_seg - 1)

    for r in range(n_rings - 1):
        v0 = rings_uv_v[r]
        v1 = rings_uv_v[r + 1]
        for c in range(col_count):
            cn = (c + 1) % n_seg
            u0 = c / float(col_count)
            u1 = (c + 1) / float(col_count)
            va = ring_verts[r][c]
            vb = ring_verts[r][cn]
            vc = ring_verts[r + 1][cn]
            vd = ring_verts[r + 1][c]
            try:
                f = bm.faces.new((va, vb, vc, vd))
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass

    if cap_bottom and closed_loop:
        center = sum((v.co for v in ring_verts[0]), Vector()) / len(ring_verts[0])
        cv = bm.verts.new(center)
        for c in range(n_seg):
            cn = (c + 1) % n_seg
            try:
                f = bm.faces.new((cv, ring_verts[0][cn], ring_verts[0][c]))
                for lp in f.loops:
                    lp[uv_layer].uv = (0.5, 0.0)
            except ValueError:
                pass

    if cap_top and closed_loop:
        center = sum((v.co for v in ring_verts[-1]), Vector()) / len(ring_verts[-1])
        cv = bm.verts.new(center)
        for c in range(n_seg):
            cn = (c + 1) % n_seg
            try:
                f = bm.faces.new((cv, ring_verts[-1][c], ring_verts[-1][cn]))
                for lp in f.loops:
                    lp[uv_layer].uv = (0.5, 1.0)
            except ValueError:
                pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return make_mesh_object(name, bm, material)


def build_anime_head(mats):
    """
    Sculpted anime head facing -Y (Blender front), Z from ~1.50 (chin) to ~1.735 (crown).
    Includes smooth jawline, cheekbone planes, subtle sculpted nose, and sculpted ears.
    """
    u_segs = 32
    v_segs = 24
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    z_base = 1.462
    h_head = 0.236
    rx_base = 0.092
    ry_base = 0.103

    grid = []
    for iv in range(v_segs + 1):
        v = iv / float(v_segs)
        phi = -math.pi * 0.49 + math.pi * 0.98 * v
        sin_p = math.sin(phi)
        cos_p = math.cos(phi)

        # Clean anime jawline taper (sharp chin, gentle rounded cheeks, full cranium)
        jaw_taper = (0.28 + 0.72 * ((v / 0.44) ** 0.72)) if v < 0.44 else 1.0
        rx = rx_base * cos_p * jaw_taper
        ry = ry_base * cos_p * ((0.55 + 0.45 * (v / 0.36)) if v < 0.36 else 1.0)
        z = z_base + (sin_p * 0.5 + 0.5) * h_head

        row = []
        for iu in range(u_segs):
            u = iu / float(u_segs)
            # u=0.5 -> theta=0 -> facing -Y (front of character!)
            theta = (u - 0.5) * math.pi * 2.0
            x = -math.sin(theta) * rx
            y = -math.cos(theta) * ry

            front = max(0.0, math.cos(theta))
            if front > 0.12:
                f_smooth = ((front - 0.12) / 0.88)
                f_smooth = f_smooth * f_smooth * (3.0 - 2.0 * f_smooth)
                # Flatten anime face slightly for clean lighting
                y *= (1.0 - 0.08 * f_smooth * min(1.0, abs(v - 0.46) * 2.2))
                # Delicate sculpted nose bridge + tip
                if abs(math.sin(theta)) < 0.13 and 0.30 < v < 0.53:
                    nt = 1.0 - abs(math.sin(theta)) / 0.13
                    nv = math.sin(((v - 0.30) / 0.23) * math.pi)
                    y -= 0.015 * nt * nv
                # Subtle eye-socket plane
                if 0.14 < abs(math.sin(theta)) < 0.42 and 0.44 < v < 0.58:
                    y += 0.004 * f_smooth
                # Clean pointed anime chin
                if v < 0.22:
                    y -= 0.012 * (1.0 - v / 0.22) * f_smooth

            row.append(bm.verts.new((x, y, z)))
        grid.append(row)

    for iv in range(v_segs):
        v0 = max(0.0, min(1.0, (iv / float(v_segs) - 0.06) / 0.80))
        v1 = max(0.0, min(1.0, ((iv + 1) / float(v_segs) - 0.06) / 0.80))
        for iu in range(u_segs):
            iun = (iu + 1) % u_segs
            u0 = iu / float(u_segs)
            u1 = (iu + 1) / float(u_segs)
            fu0 = max(0.0, min(1.0, (u0 - 0.27) / 0.46))
            fu1 = max(0.0, min(1.0, (u1 - 0.27) / 0.46))
            try:
                f = bm.faces.new((grid[iv][iu], grid[iv][iun], grid[iv + 1][iun], grid[iv + 1][iu]))
                f.loops[0][uv_layer].uv = (fu0, v0)
                f.loops[1][uv_layer].uv = (fu1, v0)
                f.loops[2][uv_layer].uv = (fu1, v1)
                f.loops[3][uv_layer].uv = (fu0, v1)
            except ValueError:
                pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    head_obj = make_mesh_object("Samurai_Head", bm, mats["Face"])
    add_subsurf(head_obj, levels=1, apply_mod=True)

    # Sculpted ears (left +X, right -X)
    ears = []
    for side in (-1.0, 1.0):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=0.022, location=(side * 0.090, 0.004, 1.560))
        ear = bpy.context.active_object
        ear.name = f"Ear_{'L' if side > 0 else 'R'}"
        ear.scale = (0.48, 0.82, 1.48)
        ear.rotation_euler = Euler((0.08, side * 0.14, side * -0.18), 'XYZ')
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        ear.data.materials.append(mats["Skin"])
        set_smooth(ear)
        ears.append(ear)

    return head_obj, ears


def build_curved_hair_strand(name, start, dir_vec, length, width, thickness, droop, side_curve, material, segs=9, radial=8):
    """Build one smooth curved tapered anime hair lock."""
    d = Vector(dir_vec).normalized()
    up_ref = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((0, -1, 0))
    right = d.cross(up_ref).normalized()
    up = right.cross(d).normalized()

    rings = []
    uv_v = []
    for i in range(segs + 1):
        t = i / float(segs)
        center = Vector(start) + d * (t * length) + Vector((0, 0, -droop * (t ** 1.85))) + right * (side_curve * (t ** 1.7))
        # Taper cleanly to a razor anime tip
        if t < 0.18:
            prof = 0.72 + 0.28 * (t / 0.18)
        else:
            prof = math.sin(((1.0 - t) / 0.82) * math.pi * 0.5) ** 0.72
        prof = max(0.02, prof)
        rx = width * 0.5 * prof
        ry = thickness * 0.5 * prof

        # Local frame along curve tangent
        tang = (d * length + Vector((0, 0, -droop * 1.85 * (t ** 0.85))) + right * (side_curve * 1.7 * (t ** 0.7))).normalized()
        r_loc = tang.cross(up_ref)
        if r_loc.length < 1e-4:
            r_loc = right
        else:
            r_loc.normalize()
        u_loc = r_loc.cross(tang).normalized()

        ring = []
        for k in range(radial):
            ang = (k / float(radial)) * math.pi * 2.0
            # Slightly diamond/sculpted cross-section for crisp anime hair highlights
            p = center + r_loc * (math.cos(ang) * rx) + u_loc * (math.sin(ang) * ry)
            ring.append(p)
        rings.append(ring)
        uv_v.append(t)

    return build_loft_ring_mesh(name, rings, uv_v, material, closed_loop=True, cap_bottom=True, cap_top=True)


def build_hair_system(mats):
    """
    Build rich Genshin-style layered samurai hair matching the design sheet:
    - Open-face smooth hair crown shell (never covers face!)
    - Layered spiky bangs framing forehead & temples
    - Cheek-framing sideburns & nape spikes
    - High tied ponytail (separated so it skins cleanly to Ponytail_1/2/3!)
    """
    # 1. Smooth full anime hair crown dome (hugging skull, framing forehead cleanly)
    u_segs = 36
    v_segs = 20
    rings = []
    uv_v = []
    z_base = 1.466
    h_head = 0.252
    for iv in range(v_segs + 1):
        v = iv / float(v_segs)
        vv = 0.18 + 0.82 * v
        phi = -math.pi * 0.42 + math.pi * 0.91 * vv
        sin_p = math.sin(phi)
        cos_p = math.cos(phi)
        z = z_base + (sin_p * 0.5 + 0.5) * h_head
        rx = 0.106 * cos_p
        ry = 0.116 * cos_p
        ring = []
        for iu in range(u_segs):
            u = iu / float(u_segs)
            theta = (u - 0.5) * math.pi * 2.0
            x = -math.sin(theta) * rx
            y = -math.cos(theta) * ry + 0.006
            front = max(0.0, math.cos(theta))
            if front > 0.34 and vv < 0.72:
                fm = ((front - 0.34) / 0.66)
                fm = fm * fm * (3.0 - 2.0 * fm)
                z_lifted = z + (z_base + h_head * 0.74 - z) * fm * (1.0 - max(0.0, (vv - 0.45) / 0.27))
                y = max(y, -0.094)
                ring.append((x, y, z_lifted))
            else:
                ring.append((x, y, z))
        rings.append(ring)
        uv_v.append(v)

    cap_obj = build_loft_ring_mesh("Hair_Cap", rings, uv_v, mats["Hair"], closed_loop=True, cap_bottom=False, cap_top=True)
    add_subsurf(cap_obj, levels=1, apply_mod=True)

    head_locks = [cap_obj]

    # 2. Lush layered bangs sweeping downward over forehead right to eyebrow/eye line (matching reference sheet!)
    bang_specs = [
        ((-0.074, -0.078, 1.668), (-0.12, -0.32, -0.94), 0.128, 0.044, 0.022, 0.014, -0.010),
        ((-0.052, -0.092, 1.676), (-0.06, -0.22, -0.97), 0.112, 0.042, 0.022, 0.012, -0.008),
        ((-0.026, -0.099, 1.680), (-0.02, -0.16, -0.98), 0.104, 0.040, 0.021, 0.010,  0.006),
        (( 0.000, -0.102, 1.682), ( 0.02, -0.16, -0.98), 0.110, 0.042, 0.022, 0.012, -0.006),
        (( 0.026, -0.099, 1.680), ( 0.05, -0.18, -0.98), 0.106, 0.040, 0.021, 0.010,  0.006),
        (( 0.052, -0.092, 1.676), ( 0.08, -0.22, -0.97), 0.114, 0.042, 0.022, 0.012,  0.008),
        (( 0.074, -0.078, 1.668), ( 0.14, -0.32, -0.94), 0.128, 0.044, 0.022, 0.014,  0.010),
        # Center parted layered strands right between the eyes
        ((-0.012, -0.104, 1.685), (-0.08, -0.24, -0.96), 0.096, 0.026, 0.016, 0.008, -0.010),
        (( 0.016, -0.104, 1.685), ( 0.09, -0.24, -0.96), 0.098, 0.026, 0.016, 0.008,  0.010),
    ]
    for i, (st, dv, ln, wd, th, dr, sc) in enumerate(bang_specs):
        head_locks.append(build_curved_hair_strand(f"Hair_Bang_{i}", st, dv, ln, wd, th, dr, sc, mats["Hair"]))

    # 3. Cheek-hugging side locks framing jawline smoothly (NOT sticking sideways!)
    for side in (-1.0, 1.0):
        head_locks.append(build_curved_hair_strand(
            f"Hair_SideFront_{side}", (side * 0.088, -0.046, 1.648), (side * 0.06, -0.18, -0.98),
            0.168, 0.046, 0.024, 0.010, -side * 0.020, mats["Hair"]
        ))
        head_locks.append(build_curved_hair_strand(
            f"Hair_SideMid_{side}", (side * 0.096, 0.002, 1.642), (side * 0.16, -0.06, -0.98),
            0.148, 0.048, 0.024, 0.012, -side * 0.010, mats["Hair"]
        ))
        head_locks.append(build_curved_hair_strand(
            f"Hair_SideBack_{side}", (side * 0.092, 0.045, 1.635), (side * 0.24, 0.12, -0.96),
            0.132, 0.044, 0.022, 0.012, side * 0.010, mats["Hair"]
        ))

    # 4. Subtle crown volume strands + nape spikes
    head_locks.append(build_curved_hair_strand("Hair_CrownL", (-0.018, 0.012, 1.702), (-0.28, 0.65, 0.70), 0.085, 0.032, 0.018, 0.042, -0.012, mats["Hair"]))
    head_locks.append(build_curved_hair_strand("Hair_CrownR", ( 0.020, 0.014, 1.704), ( 0.25, 0.70, 0.66), 0.082, 0.032, 0.018, 0.040,  0.012, mats["Hair"]))
    for i in range(-2, 3):
        head_locks.append(build_curved_hair_strand(
            f"Hair_Nape_{i}", (i * 0.028, 0.094, 1.535), (i * 0.14, 0.34, -0.93),
            0.092, 0.040, 0.020, 0.010, i * 0.008, mats["Hair"]
        ))

    # 5. Hair tie band + High tied spiky ponytail (matching sheet silhouette!)
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.032, minor_radius=0.010, major_segments=20, minor_segments=10,
        location=(0.0, 0.106, 1.658), rotation=(math.radians(52), 0.0, 0.0)
    )
    band = bpy.context.active_object
    band.name = "Hair_Band"
    band.data.materials.append(mats["KimonoTrim"])
    set_smooth(band)
    head_locks.append(band)

    ponytail_locks = []
    tail_origin = Vector((0.0, 0.112, 1.662))
    tail_specs = [
        ((0.0,   0.82,  0.56), 0.245, 0.056, 0.032, 0.125,  0.000),
        ((-0.34, 0.78,  0.52), 0.225, 0.050, 0.028, 0.115, -0.022),
        ((0.34,  0.78,  0.52), 0.225, 0.050, 0.028, 0.115,  0.022),
        ((-0.52, 0.72,  0.22), 0.205, 0.044, 0.024, 0.095, -0.028),
        ((0.52,  0.72,  0.22), 0.205, 0.044, 0.024, 0.095,  0.028),
        ((0.0,   0.92,  0.14), 0.255, 0.058, 0.030, 0.145,  0.008),
        ((-0.24, 0.88, -0.18), 0.215, 0.046, 0.026, 0.100, -0.018),
        ((0.24,  0.88, -0.18), 0.215, 0.046, 0.026, 0.100,  0.018),
        ((0.0,   0.65,  0.76), 0.165, 0.038, 0.022, 0.075, -0.012),
    ]
    for i, (dv, ln, wd, th, dr, sc) in enumerate(tail_specs):
        ponytail_locks.append(build_curved_hair_strand(f"Ponytail_Lock_{i}", tail_origin, dv, ln, wd, th, dr, sc, mats["Hair"]))

    return head_locks, ponytail_locks


def build_torso_and_kimono(mats):
    """
    Smooth sculpted torso, neck, kimono V-neck lapels, wide flowing sleeves, and 4 long split haori coat tails.
    """
    # 1. Neck (Z: 1.38 -> 1.49 — clean athletic anime neck proportion!)
    neck_specs = [
        (1.380, 0.064, 0.060, 0.004),
        (1.415, 0.049, 0.048, 0.002),
        (1.455, 0.046, 0.046, 0.000),
        (1.495, 0.044, 0.046, -0.002),
    ]
    rings, uvv = [], []
    for idx, (z, rx, ry, yoff) in enumerate(neck_specs):
        rings.append([(-math.sin((k / 20.0) * math.pi * 2.0) * rx, -math.cos((k / 20.0) * math.pi * 2.0) * ry + yoff, z) for k in range(20)])
        uvv.append(idx / 3.0)
    neck_obj = build_loft_ring_mesh("Body_Neck", rings, uvv, mats["Skin"], closed_loop=True, cap_bottom=True, cap_top=True)

    # 2. Upper Kimono Torso (Z: 0.94 -> 1.42, athletic hourglass silhouette)
    torso_specs = [
        (0.94, 0.146, 0.106, 0.000),
        (1.02, 0.138, 0.102, 0.000),
        (1.12, 0.150, 0.108, -0.004),
        (1.24, 0.175, 0.118, -0.008),
        (1.34, 0.194, 0.116, -0.004),
        (1.40, 0.170, 0.098, 0.004),
        (1.425, 0.088, 0.072, 0.006),
    ]
    rings, uvv = [], []
    for idx, (z, rx, ry, yoff) in enumerate(torso_specs):
        ring = []
        for k in range(28):
            ang = (k / 28.0) * math.pi * 2.0
            x = -math.sin(ang) * rx
            y = -math.cos(ang) * ry + yoff
            # Slight pectoral & back-blade shaping
            if z > 1.18 and math.cos(ang) > 0.2:
                y -= 0.008 * math.cos(ang)
            ring.append((x, y, z))
        rings.append(ring)
        uvv.append(idx / float(len(torso_specs) - 1))
    torso_obj = build_loft_ring_mesh("Kimono_Torso", rings, uvv, mats["Kimono"], closed_loop=True, cap_bottom=True, cap_top=True)
    add_subsurf(torso_obj, levels=1, apply_mod=True)

    # 3. Real 3D Sculpted Crossed V-Neck Kimono Lapels (Inner white juban + Outer dark kimono trim)
    lapels = []
    # White inner V-collar ribbon
    for side in (-1.0, 1.0):
        pts_rings = []
        u_vals = []
        for i in range(9):
            t = i / 8.0  # 0 = neck back/side, 1 = chest V-point
            x_c = side * (0.068 * (1.0 - t) + 0.006 * t)
            if side < 0:
                x_c += 0.010 * t  # right-over-left authentic kimono overlap
            z_c = 1.435 * (1.0 - t) + 1.180 * t
            y_c = -0.055 * (1.0 - t) - 0.128 * t - 0.016 * math.sin(t * math.pi)
            w = 0.022
            th = 0.008
            nrm = Vector((side * 0.25, -0.95, 0.15)).normalized()
            tan_x = Vector((side * 0.92, 0.25, 0.25)).normalized()
            c = Vector((x_c, y_c, z_c))
            pts_rings.append([
                c - tan_x * w - nrm * th,
                c + tan_x * w - nrm * th,
                c + tan_x * w + nrm * th,
                c - tan_x * w + nrm * th,
            ])
            u_vals.append(t)
        l_in = build_loft_ring_mesh(f"InnerCollar_{'L' if side > 0 else 'R'}", pts_rings, u_vals, mats["InnerCollar"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(l_in, levels=1, apply_mod=True)
        lapels.append(l_in)

        # Outer dark lapel border extending all the way down to the obi (Z=1.04)
        pts_rings2 = []
        u_vals2 = []
        for i in range(11):
            t = i / 10.0
            x_c = side * (0.088 * (1.0 - t) + 0.018 * t)
            if side > 0:
                x_c -= 0.018 * max(0.0, t - 0.4)
            z_c = 1.430 * (1.0 - t) + 1.035 * t
            y_c = -0.062 * (1.0 - t) - 0.118 * t - 0.026 * math.sin(t * math.pi)
            w = 0.026
            th = 0.010
            nrm = Vector((side * 0.22, -0.96, 0.12)).normalized()
            tan_x = Vector((side * 0.94, 0.22, 0.20)).normalized()
            c = Vector((x_c, y_c, z_c))
            pts_rings2.append([
                c - tan_x * w - nrm * th,
                c + tan_x * w - nrm * th,
                c + tan_x * w + nrm * th,
                c - tan_x * w + nrm * th,
            ])
            u_vals2.append(t)
        l_out = build_loft_ring_mesh(f"OuterLapel_{'L' if side > 0 else 'R'}", pts_rings2, u_vals2, mats["KimonoTrim"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(l_out, levels=1, apply_mod=True)
        lapels.append(l_out)

    # 4. Wide Flowing Kimono Sleeves (extending outward along +/-X in T-pose/A-pose for clean rigging!)
    # Character is modeled in a natural 32-degree A-pose (arms slightly lowered) for ultra-clean shoulder deformation!
    sleeves = []
    for side in (-1.0, 1.0):
        # Sleeve extends from shoulder (side*0.185, 0, 1.375) along A-pose arm direction down to elbow
        sh = Vector((side * 0.185, 0.0, 1.375))
        arm_dir = Vector((side * 0.84, 0.0, -0.54)).normalized()
        down_perp = Vector((0.0, 0.0, -1.0))
        rings, uvv = [], []
        n_steps = 8
        for i in range(n_steps + 1):
            t = i / float(n_steps)
            pos = sh + arm_dir * (t * 0.34)
            # Authentic wide Japanese kimono sleeve: snug on top of shoulder, dramatically draping below arm!
            r_top = 0.068 + 0.012 * t
            r_bot = 0.072 + 0.165 * (t ** 1.15)  # Hanging sleeve pouch!
            r_fb = 0.076 + 0.048 * t
            ring = []
            for k in range(22):
                ang = (k / 22.0) * math.pi * 2.0
                c_a = math.cos(ang)  # +1 = front(-Y), -1 = back(+Y)
                s_a = math.sin(ang)  # +1 = up, -1 = hanging down
                rad_v = r_top if s_a >= 0 else r_bot
                # Offset locally perpendicular to arm
                pt = pos + Vector((0, -c_a * r_fb, s_a * rad_v))
                # Pull inner shoulder edge smoothly into torso
                if i == 0:
                    pt.x -= side * 0.035
                ring.append(pt)
            rings.append(ring)
            uvv.append(1.0 - t)
        sl = build_loft_ring_mesh(f"Kimono_Sleeve_{'L' if side > 0 else 'R'}", rings, uvv, mats["Kimono"], closed_loop=True, cap_bottom=False, cap_top=False)
        add_solidify(sl, thickness=0.008, offset=-1.0, apply_mod=True)
        add_subsurf(sl, levels=1, apply_mod=True)
        sleeves.append(sl)

    # 5. Long Flowing Split Haori Coat Tails (4 sculpted curved cloth panels hanging cleanly outside the hakama!)
    coat_tails = []
    # Panel definitions: (name, angle_start_deg, angle_end_deg, z_top, z_bot, r_top, r_bot, flare_z_wave)
    # Angles around Z: 0 = front(-Y), +90 = left(+X), -90 = right(-X), 180 = back(+Y)
    tail_defs = [
        ("CoatTail_L",  26.0,  114.0, 1.02, 0.22, 0.184, 0.305),
        ("CoatTail_R", -114.0, -26.0, 1.02, 0.22, 0.184, 0.305),
        ("CoatTail_BL", 116.0, 178.0, 1.02, 0.20, 0.172, 0.290),
        ("CoatTail_BR",-178.0,-116.0, 1.02, 0.20, 0.172, 0.290),
    ]
    for tname, a0, a1, zt, zb, rt, rb in tail_defs:
        rings, uvv = [], []
        n_rows = 12
        n_cols = 9
        for ir in range(n_rows + 1):
            v = ir / float(n_rows)  # 0 = waist, 1 = hem
            z = zt + (zb - zt) * v
            r_cur = rt + (rb - rt) * (v ** 0.85)
            ring = []
            for ic in range(n_cols):
                u = ic / float(n_cols - 1)
                ang = math.radians(a0 + (a1 - a0) * u)
                # Natural vertical cloth ripples growing toward hem
                ripple = math.sin(u * math.pi * 3.0) * 0.016 * (v ** 1.2)
                r = r_cur + ripple
                x = math.sin(ang) * r
                y = -math.cos(ang) * (r * 0.82)
                ring.append((x, y, z))
            rings.append(ring)
            uvv.append(1.0 - v)
        ct = build_loft_ring_mesh(tname, rings, uvv, mats["Kimono"], closed_loop=False, cap_bottom=False, cap_top=False)
        add_solidify(ct, thickness=0.009, offset=0.0, apply_mod=True)
        add_subsurf(ct, levels=1, apply_mod=True)
        coat_tails.append(ct)

    return neck_obj, torso_obj, lapels, sleeves, coat_tails


def build_arms_hands_and_wraps(mats):
    """Build wrapped forearms + sculpted hands with thumb and curled grip fingers in matching 32-deg A-pose."""
    forearms = []
    hands = []
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.185, 0.0, 1.375))
        arm_dir = Vector((side * 0.84, 0.0, -0.54)).normalized()
        elbow = sh + arm_dir * 0.270
        wrist = elbow + arm_dir * 0.250

        # Upper arm inner sleeve core (so sleeve opening never looks hollow)
        rings, uvv = [], []
        for i in range(6):
            t = i / 5.0
            pos = sh + arm_dir * (t * 0.275)
            rad = 0.052 - 0.008 * t
            up_r = Vector((0, 0, 1))
            perp1 = arm_dir.cross(Vector((0, 1, 0))).normalized()
            perp2 = Vector((0, 1, 0))
            rings.append([pos + perp1 * (math.cos(k / 16.0 * math.pi * 2.0) * rad) + perp2 * (math.sin(k / 16.0 * math.pi * 2.0) * rad) for k in range(16)])
            uvv.append(t)
        ua = build_loft_ring_mesh(f"Arm_Upper_{'L' if side > 0 else 'R'}", rings, uvv, mats["KimonoTrim"], closed_loop=True, cap_bottom=True, cap_top=True)
        forearms.append(ua)

        # Wrapped forearm bandage (elbow -> wrist)
        rings, uvv = [], []
        perp1 = arm_dir.cross(Vector((0, 1, 0))).normalized()
        perp2 = Vector((0, 1, 0))
        for i in range(9):
            t = i / 8.0
            pos = elbow + arm_dir * (t * 0.248)
            rad = 0.047 - 0.015 * t + 0.0018 * math.sin(t * math.pi * 10.0)
            rings.append([pos + perp1 * (math.cos(k / 18.0 * math.pi * 2.0) * rad) + perp2 * (math.sin(k / 18.0 * math.pi * 2.0) * rad * 0.94) for k in range(18)])
            uvv.append(t)
        fa = build_loft_ring_mesh(f"Forearm_Bandage_{'L' if side > 0 else 'R'}", rings, uvv, mats["Bandage"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(fa, levels=1, apply_mod=True)
        forearms.append(fa)

        # Sculpted Hand (palm + curled fingers + opposable thumb)
        rings, uvv = [], []
        palm_profile = [
            (0.00, 0.030, 0.022),
            (0.03, 0.040, 0.020),
            (0.07, 0.042, 0.018),
            (0.11, 0.034, 0.014),
            (0.135, 0.016, 0.009),
        ]
        for idx, (dist, rw, rt) in enumerate(palm_profile):
            pos = wrist + arm_dir * dist + Vector((0, -0.006 * (dist / 0.135), -0.008 * (dist / 0.135) ** 2))
            rings.append([pos + perp2 * (math.cos(k / 16.0 * math.pi * 2.0) * rw) + perp1 * (math.sin(k / 16.0 * math.pi * 2.0) * rt) for k in range(16)])
            uvv.append(idx / 4.0)
        hand = build_loft_ring_mesh(f"Hand_{'L' if side > 0 else 'R'}", rings, uvv, mats["Skin"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(hand, levels=1, apply_mod=True)

        # Thumb
        t_base = wrist + arm_dir * 0.032 + Vector((0, -0.032, -0.006))
        t_dir = (arm_dir * 0.65 + Vector((0, -0.72, -0.22))).normalized()
        thumb = build_curved_hair_strand(f"Thumb_{'L' if side > 0 else 'R'}", t_base, t_dir, 0.062, 0.022, 0.020, 0.008, 0.0, mats["Skin"], segs=5, radial=8)
        hands.append(hand)
        hands.append(thumb)

    return forearms, hands


def build_obi_hakama_and_feet(mats):
    """
    Build sculpted wrapped obi sash + 2 flowing front obi ribbons + true 3D pleated hakama + ankle bandages + tabi & waraji.
    """
    # 1. Obi waist sash (Z: 0.94 -> 1.09, multi-fold horizontal ridges)
    rings, uvv = [], []
    for i in range(9):
        t = i / 8.0
        z = 0.94 + 0.15 * t
        fold = 0.004 * math.sin(t * math.pi * 5.0)
        rx = 0.158 + fold
        ry = 0.122 + fold
        rings.append([(-math.sin(k / 28.0 * math.pi * 2.0) * rx, -math.cos(k / 28.0 * math.pi * 2.0) * ry, z) for k in range(28)])
        uvv.append(t)
    obi_wrap = build_loft_ring_mesh("Obi_Wrap", rings, uvv, mats["Obi"], closed_loop=True, cap_bottom=True, cap_top=True)
    add_subsurf(obi_wrap, levels=1, apply_mod=True)

    # Front Obi knot
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.046, location=(0.0, -0.132, 1.005))
    obi_knot = bpy.context.active_object
    obi_knot.name = "Obi_Knot"
    obi_knot.scale = (1.25, 0.68, 0.92)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obi_knot.data.materials.append(mats["Obi"])
    set_smooth(obi_knot)

    # 2 Flowing front obi sash ribbons (skin to ObiTail_L/R_1/2/3!)
    obi_ribbons = []
    for side, length in ((-1.0, 0.44), (1.0, 0.49)):
        rings, uvv = [], []
        for ir in range(10):
            v = ir / 9.0
            z = 0.995 - v * length
            x_c = side * (0.026 + 0.048 * (v ** 0.9))
            y_c = -0.146 - 0.024 * math.sin(v * math.pi * 0.75)
            w = 0.028 + 0.022 * v
            rings.append([
                (x_c - w, y_c, z),
                (x_c,     y_c - 0.008, z),
                (x_c + w, y_c, z),
            ])
            uvv.append(1.0 - v)
        rib = build_loft_ring_mesh(f"Obi_Ribbon_{'L' if side > 0 else 'R'}", rings, uvv, mats["Obi"], closed_loop=False)
        add_solidify(rib, thickness=0.008, offset=0.0, apply_mod=True)
        add_subsurf(rib, levels=1, apply_mod=True)
        obi_ribbons.append(rib)

    # 2. Pleated Cream Hakama (both legs with TRUE 3D sculpted box pleats, Z: 0.96 -> 0.25)
    hakama_parts = []
    for side in (-1.0, 1.0):
        rings, uvv = [], []
        n_rows = 12
        n_seg = 28
        for ir in range(n_rows + 1):
            v = ir / float(n_rows)  # 0 = hip, 1 = mid-shin hem
            z = 0.95 - v * 0.70
            x_c = side * (0.084 + 0.028 * v)
            rx = 0.086 + 0.036 * (v ** 0.85)
            ry = 0.094 + 0.038 * (v ** 0.85)
            ring = []
            for k in range(n_seg):
                ang = (k / float(n_seg)) * math.pi * 2.0
                # Authentic sculpted vertical hakama pleats (6 crisp ridges!)
                pleat = 0.011 * math.sin(ang * 6.0) * (0.35 + 0.65 * v)
                px = x_c - math.sin(ang) * (rx + pleat)
                py = -math.cos(ang) * (ry + pleat)
                ring.append((px, py, z))
            rings.append(ring)
            uvv.append(1.0 - v)
        hk = build_loft_ring_mesh(f"Hakama_Leg_{'L' if side > 0 else 'R'}", rings, uvv, mats["Hakama"], closed_loop=True, cap_bottom=False, cap_top=True)
        add_solidify(hk, thickness=0.007, offset=-1.0, apply_mod=True)
        add_subsurf(hk, levels=1, apply_mod=True)
        hakama_parts.append(hk)

    # Upper pelvis bridge inside hakama so crotch never shows a gap
    rings, uvv = [], []
    for i in range(5):
        t = i / 4.0
        z = 0.78 + 0.18 * t
        rx = 0.145 + 0.010 * t
        ry = 0.112 + 0.008 * t
        rings.append([(-math.sin(k / 24.0 * math.pi * 2.0) * rx, -math.cos(k / 24.0 * math.pi * 2.0) * ry, z) for k in range(24)])
        uvv.append(t)
    hakama_pelvis = build_loft_ring_mesh("Hakama_Pelvis", rings, uvv, mats["Hakama"], closed_loop=True, cap_bottom=True, cap_top=True)
    hakama_parts.append(hakama_pelvis)

    # 3. Wrapped Shin Kyahan Bandages + White Tabi Socks + Straw Waraji Sandals
    legs_lower = []
    feet_objs = []
    for side in (-1.0, 1.0):
        x_c = side * 0.112
        # Shin bandage wrap (Z: 0.08 -> 0.44)
        rings, uvv = [], []
        for i in range(9):
            t = i / 8.0
            z = 0.085 + t * 0.36
            rad = 0.044 + 0.024 * math.sin(t * math.pi * 0.78) + 0.0018 * math.sin(t * math.pi * 10.0)
            rings.append([(x_c - math.sin(k / 18.0 * math.pi * 2.0) * rad, -math.cos(k / 18.0 * math.pi * 2.0) * rad * 1.04, z) for k in range(18)])
            uvv.append(t)
        calf = build_loft_ring_mesh(f"Shin_Bandage_{'L' if side > 0 else 'R'}", rings, uvv, mats["Bandage"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(calf, levels=1, apply_mod=True)
        legs_lower.append(calf)

        # Tabi sock foot (Z: 0.018 -> 0.085, extending toward -Y)
        rings, uvv = [], []
        foot_prof = [
            (0.055,  0.040, 0.036, 0.052),
            (0.000,  0.046, 0.040, 0.048),
            (-0.075, 0.048, 0.032, 0.040),
            (-0.145, 0.044, 0.024, 0.034),
            (-0.175, 0.026, 0.016, 0.030),
        ]
        for idx, (y_p, rx, rz, zc) in enumerate(foot_prof):
            rings.append([(x_c + math.cos(k / 16.0 * math.pi * 2.0) * rx, y_p, zc + math.sin(k / 16.0 * math.pi * 2.0) * rz) for k in range(16)])
            uvv.append(idx / 4.0)
        tabi = build_loft_ring_mesh(f"Foot_Tabi_{'L' if side > 0 else 'R'}", rings, uvv, mats["InnerCollar"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(tabi, levels=1, apply_mod=True)
        feet_objs.append(tabi)

        # Straw waraji sandal sole + dark strap
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(x_c, -0.058, 0.011))
        sole = bpy.context.active_object
        sole.name = f"Foot_Waraji_{'L' if side > 0 else 'R'}"
        sole.scale = (0.098, 0.245, 0.020)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        sole.data.materials.append(mats["Waraji"])
        add_subsurf(sole, levels=2, apply_mod=True)
        feet_objs.append(sole)

        bpy.ops.mesh.primitive_torus_add(
            major_radius=0.048, minor_radius=0.008, major_segments=16, minor_segments=8,
            location=(x_c, -0.075, 0.038), rotation=(math.radians(82), 0.0, 0.0)
        )
        strap = bpy.context.active_object
        strap.name = f"Foot_Strap_{'L' if side > 0 else 'R'}"
        strap.data.materials.append(mats["Strap"])
        set_smooth(strap)
        feet_objs.append(strap)

    return obi_wrap, obi_knot, obi_ribbons, hakama_parts, legs_lower, feet_objs


def build_amigasa_and_cord(mats):
    """Woven bamboo conical amigasa slung on back + sculpted 3D hemp cord across upper chest."""
    # Amigasa positioned on back of upper chest (Y > 0 is BACK!)
    radial = 48
    rings_n = 14
    radius = 0.255
    depth = 0.128
    center = Vector((0.0, 0.155, 1.355))
    # Tilted so conical straw peak points cleanly OUTWARD (+Y back), matching BACK/SIDE reference views!
    rot = Euler((math.radians(-82), 0.0, 0.0), 'XYZ').to_matrix()

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    ring_verts = []
    for ir in range(rings_n + 1):
        t = ir / float(rings_n)
        r = 0.004 + (radius - 0.004) * t
        z_loc = depth * (1.0 - (t ** 0.86))
        row = []
        for ia in range(radial):
            ang = (ia / float(radial)) * math.pi * 2.0
            local_p = Vector((math.cos(ang) * r, math.sin(ang) * r, z_loc))
            row.append(bm.verts.new(center + rot @ local_p))
        ring_verts.append(row)

    for ir in range(rings_n):
        t0 = ir / float(rings_n)
        t1 = (ir + 1) / float(rings_n)
        for ia in range(radial):
            ian = (ia + 1) % radial
            a0 = (ia / float(radial)) * math.pi * 2.0
            a1 = ((ia + 1) / float(radial)) * math.pi * 2.0
            try:
                f = bm.faces.new((ring_verts[ir][ia], ring_verts[ir][ian], ring_verts[ir + 1][ian], ring_verts[ir + 1][ia]))
                f.loops[0][uv_layer].uv = (0.5 + math.cos(a0) * t0 * 0.48, 0.5 + math.sin(a0) * t0 * 0.48)
                f.loops[1][uv_layer].uv = (0.5 + math.cos(a1) * t0 * 0.48, 0.5 + math.sin(a1) * t0 * 0.48)
                f.loops[2][uv_layer].uv = (0.5 + math.cos(a1) * t1 * 0.48, 0.5 + math.sin(a1) * t1 * 0.48)
                f.loops[3][uv_layer].uv = (0.5 + math.cos(a0) * t1 * 0.48, 0.5 + math.sin(a0) * t1 * 0.48)
            except ValueError:
                pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hat = make_mesh_object("Amigasa_BackHat", bm, mats["Amigasa"])
    add_solidify(hat, thickness=0.010, offset=-1.0, apply_mod=True)

    # 3D Braided hemp cord wrapping from hat over both shoulders to chest knot + dangling ends
    cords = []
    for side in (-1.0, 1.0):
        pts = [
            Vector((side * 0.115,  0.145, 1.385)),
            Vector((side * 0.112,  0.070, 1.430)),
            Vector((side * 0.095, -0.020, 1.425)),
            Vector((side * 0.068, -0.105, 1.365)),
            Vector((side * 0.028, -0.132, 1.300)),
            Vector((0.000,        -0.138, 1.275)),
        ]
        rings, uvv = [], []
        for idx, p in enumerate(pts):
            t_dir = (pts[min(len(pts) - 1, idx + 1)] - pts[max(0, idx - 1)]).normalized()
            r1 = t_dir.cross(Vector((1, 0, 0)))
            if r1.length < 1e-4:
                r1 = t_dir.cross(Vector((0, 0, 1)))
            r1.normalize()
            r2 = t_dir.cross(r1).normalized()
            rings.append([p + r1 * (math.cos(k / 10.0 * math.pi * 2.0) * 0.009) + r2 * (math.sin(k / 10.0 * math.pi * 2.0) * 0.009) for k in range(10)])
            uvv.append(idx / float(len(pts) - 1))
        c_obj = build_loft_ring_mesh(f"Amigasa_Cord_{'L' if side > 0 else 'R'}", rings, uvv, mats["Rope"], closed_loop=True, cap_bottom=True, cap_top=True)
        add_subsurf(c_obj, levels=1, apply_mod=True)
        cords.append(c_obj)

        # Short dangling cord end at chest knot
        tail = build_curved_hair_strand(
            f"Amigasa_CordTail_{'L' if side > 0 else 'R'}",
            (side * 0.008, -0.138, 1.275), (side * 0.24, -0.12, -0.96),
            0.095, 0.014, 0.014, 0.005, side * 0.008, mats["Rope"], segs=5, radial=8
        )
        cords.append(tail)

    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.016, location=(0.0, -0.140, 1.275))
    knot = bpy.context.active_object
    knot.name = "Amigasa_CordKnot"
    knot.data.materials.append(mats["Rope"])
    set_smooth(knot)
    cords.append(knot)

    return hat, cords


def build_katana_set(mats, name_prefix="Katana", blade_len=1.32, hilt_len=0.31, sori=0.036, blade_h=0.038, blade_w=0.011):
    """
    Build high-detail curved shinogi-zukuri Katana centered at grip origin (0,0,0) with blade along -Y (forward) and edge along -Z.
    Wait: in weapon bone local space (+Y along bone, or we align weapon bone so blade runs cleanly along +Y bone axis!).
    Here we build along +Y (from y=0 tsuba to y=+blade_len tip; hilt along y=-hilt_len..0; edge facing -Z, spine +Z curve!).
    """
    parts = []
    # 1. Curved Shinogi-zukuri Blade (along +Y, curve sori toward +Z spine)
    segs = 22
    rings, uvv = [], []
    for i in range(segs + 1):
        t = i / float(segs)
        y = 0.028 + t * blade_len
        z_curve = (t ** 2) * sori
        h = (blade_h * (1.0 - 0.22 * (t / 0.88))) if t < 0.88 else (blade_h * 0.78 * (1.0 - (t - 0.88) / 0.12) + 0.002)
        w = blade_w * (1.0 - 0.52 * t)
        spine_z = z_curve + h * 0.5
        edge_z = (z_curve - h * 0.5) if t < 0.88 else (z_curve - h * 0.5 + (spine_z - (z_curve - h * 0.5)) * ((t - 0.88) / 0.12))
        mid_z = (spine_z + edge_z) * 0.5
        # 6-point authentic diamond shinogi cross-section (spine flat + ridges + razor edge)
        rings.append([
            (-w * 0.30, y, spine_z),
            ( w * 0.30, y, spine_z),
            ( w * 0.55, y, mid_z + h * 0.12),
            ( 0.000,    y, edge_z),
            (-w * 0.55, y, mid_z + h * 0.12),
        ])
        uvv.append(t)
    blade = build_loft_ring_mesh(f"{name_prefix}_Blade", rings, uvv, mats["Blade"], closed_loop=True, cap_bottom=True, cap_top=True)
    parts.append(blade)

    # 2. Brass Habaki collar
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.018, 0.0))
    habaki = bpy.context.active_object
    habaki.name = f"{name_prefix}_Habaki"
    habaki.scale = (0.018, 0.032, 0.042)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    habaki.data.materials.append(mats["Brass"])
    parts.append(habaki)

    # 3. Engraved Round Tsuba Guard
    bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=0.050, depth=0.009, location=(0.0, 0.0, 0.0), rotation=(math.radians(90), 0.0, 0.0))
    tsuba = bpy.context.active_object
    tsuba.name = f"{name_prefix}_Tsuba"
    tsuba.scale = (0.94, 1.0, 1.04)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    tsuba.data.materials.append(mats["Brass"])
    set_smooth(tsuba)
    parts.append(tsuba)

    # 4. Diamond-wrapped Tsuka (Hilt along -Y from 0 to -hilt_len)
    rings, uvv = [], []
    for i in range(9):
        t = i / 8.0
        y = -0.005 - t * hilt_len
        z_c = (t ** 2) * (sori * 0.12)
        rx = 0.0145
        rz = 0.0205
        rings.append([(math.cos(k / 16.0 * math.pi * 2.0) * rx, y, z_c + math.sin(k / 16.0 * math.pi * 2.0) * rz) for k in range(16)])
        uvv.append(t)
    hilt = build_loft_ring_mesh(f"{name_prefix}_Hilt", rings, uvv, mats["Hilt"], closed_loop=True, cap_bottom=True, cap_top=True)
    parts.append(hilt)

    # 5. Kashira Pommel Cap
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.018, depth=0.022, location=(0.0, -hilt_len - 0.008, sori * 0.12), rotation=(math.radians(90), 0.0, 0.0))
    pommel = bpy.context.active_object
    pommel.name = f"{name_prefix}_Pommel"
    pommel.scale = (0.86, 1.0, 1.15)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    pommel.data.materials.append(mats["Brass"])
    set_smooth(pommel)
    parts.append(pommel)

    # Join weapon parts into one multi-material mesh with origin at (0,0,0) = tsuba!
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = blade
    bpy.ops.object.join()
    blade.name = f"Weapon_{name_prefix}"
    return blade


def build_scabbard(mats, length=1.36, sori=0.038):
    """Curved lacquered Saya scabbard + brass koiguchi mouth + kojiri endcap + sageo cord wrap."""
    parts = []
    segs = 18
    rings, uvv = [], []
    for i in range(segs + 1):
        t = i / float(segs)
        y = t * length
        z_c = (t ** 2) * sori
        rx = 0.016
        rz = 0.027
        rings.append([(math.cos(k / 16.0 * math.pi * 2.0) * rx, y, z_c + math.sin(k / 16.0 * math.pi * 2.0) * rz) for k in range(16)])
        uvv.append(t)
    saya = build_loft_ring_mesh("Scabbard_Saya", rings, uvv, mats["Saya"], closed_loop=True, cap_bottom=True, cap_top=True)
    parts.append(saya)

    # Brass collar at mouth + kojiri tip
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.022, depth=0.034, location=(0.0, 0.015, 0.0), rotation=(math.radians(90), 0.0, 0.0))
    mouth = bpy.context.active_object
    mouth.scale = (0.82, 1.0, 1.28)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    mouth.data.materials.append(mats["Brass"])
    set_smooth(mouth)
    parts.append(mouth)

    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.020, depth=0.042, location=(0.0, length - 0.015, sori), rotation=(math.radians(90), 0.0, 0.0))
    tip = bpy.context.active_object
    tip.scale = (0.82, 1.0, 1.26)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    tip.data.materials.append(mats["Brass"])
    set_smooth(tip)
    parts.append(tip)

    # Sageo cord wrap band
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.024, depth=0.075, location=(0.0, 0.24, sori * 0.04), rotation=(math.radians(90), 0.0, 0.0))
    sageo = bpy.context.active_object
    sageo.scale = (0.86, 1.0, 1.28)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    sageo.data.materials.append(mats["Rope"])
    set_smooth(sageo)
    parts.append(sageo)

    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = saya
    bpy.ops.object.join()
    saya.name = "Scabbard_Saya"
    return saya


def build_armature():
    """
    Create complete anatomical skeleton + cloth/ponytail/weapon bones in Blender coordinates (+Z up, -Y forward, +X left, -X right).
    """
    arm_data = bpy.data.armatures.new("Samurai_Armature")
    arm_obj = bpy.data.objects.new("Samurai_Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')

    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent_name=None, connect=False, roll=0.0):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = roll
        if parent_name:
            b.parent = eb[parent_name]
            b.use_connect = connect
        return b

    # Core Spine
    add_bone("Hips",       (0.0, 0.0, 0.94), (0.0, 0.0, 1.06))
    add_bone("Spine",      (0.0, 0.0, 1.06), (0.0, 0.0, 1.22), "Hips", True)
    add_bone("Chest",      (0.0, 0.0, 1.22), (0.0, 0.0, 1.39), "Spine", True)
    add_bone("Neck",       (0.0, 0.0, 1.39), (0.0, 0.0, 1.47), "Chest", True)
    add_bone("Head",       (0.0, 0.0, 1.47), (0.0, 0.0, 1.70), "Neck", True)

    # Ponytail chain
    add_bone("Ponytail_1", (0.0, 0.11, 1.662), (0.0, 0.21, 1.688), "Head")
    add_bone("Ponytail_2", (0.0, 0.21, 1.688), (0.0, 0.30, 1.648), "Ponytail_1", True)
    add_bone("Ponytail_3", (0.0, 0.30, 1.648), (0.0, 0.37, 1.560), "Ponytail_2", True)

    # Arms (matching 32-deg A-pose geometry!)
    for side, sfx in ((-1.0, "R"), (1.0, "L")):
        sh = Vector((side * 0.185, 0.0, 1.375))
        arm_dir = Vector((side * 0.84, 0.0, -0.54)).normalized()
        elbow = sh + arm_dir * 0.270
        wrist = elbow + arm_dir * 0.250
        hand_tip = wrist + arm_dir * 0.110

        add_bone(f"Shoulder_{sfx}", (side * 0.06, 0.0, 1.375), sh, "Chest")
        add_bone(f"UpperArm_{sfx}", sh, elbow, f"Shoulder_{sfx}", True)
        add_bone(f"LowerArm_{sfx}", elbow, wrist, f"UpperArm_{sfx}", True)
        add_bone(f"Hand_{sfx}",     wrist, hand_tip, f"LowerArm_{sfx}", True)

        # Wide kimono sleeve drape bones
        sl_root = sh + arm_dir * 0.16 + Vector((0, 0, -0.06))
        add_bone(f"Sleeve_{sfx}_1", sl_root, sl_root + Vector((0, 0, -0.14)), f"UpperArm_{sfx}")
        add_bone(f"Sleeve_{sfx}_2", sl_root + Vector((0, 0, -0.14)), sl_root + Vector((0, 0, -0.26)), f"Sleeve_{sfx}_1", True)

    # Weapon socket bones (blade runs along bone +Y!)
    # Right weapon held in Hand_R, pointing forward (-Y in rest pose -> rotated naturally by hand/weapon bone)
    rh_pos = Vector((-0.185, 0.0, 1.375)) + Vector((-0.84, 0.0, -0.54)).normalized() * 0.565
    add_bone("Weapon_R", rh_pos, rh_pos + Vector((0.0, -0.35, 0.0)), "Hand_R")

    lh_pos = Vector((0.185, 0.0, 1.375)) + Vector((0.84, 0.0, -0.54)).normalized() * 0.565
    add_bone("Weapon_L", lh_pos, lh_pos + Vector((0.0, -0.30, 0.0)), "Hand_L")

    # Scabbard bone on left hip (+X), angled cleanly back at classic samurai hip pitch (never drags floor)
    add_bone("Scabbard_L", (0.195, -0.065, 0.965), (0.220, 0.335, 0.805), "Hips")

    # Legs (Left = +X, Right = -X)
    for side, sfx in ((-1.0, "R"), (1.0, "L")):
        x_hip = side * 0.105
        x_foot = side * 0.112
        add_bone(f"UpperLeg_{sfx}", (x_hip,  0.0,   0.92), (x_foot, -0.01, 0.48), "Hips")
        add_bone(f"LowerLeg_{sfx}", (x_foot, -0.01, 0.48), (x_foot,  0.00, 0.08), f"UpperLeg_{sfx}", True)
        add_bone(f"Foot_{sfx}",     (x_foot,  0.00, 0.08), (x_foot, -0.14, 0.02), f"LowerLeg_{sfx}", True)

    # Dynamic Cloth Bone Chains (4 Coat Tails + 2 Front Obi Ribbons)
    cloth_chains = [
        ("Coat_L",    (0.20,  -0.02, 0.99), (0.25,  -0.02, 0.72), (0.28, -0.02, 0.46), (0.30, -0.02, 0.22)),
        ("Coat_R",    (-0.20, -0.02, 0.99), (-0.25, -0.02, 0.72), (-0.28,-0.02, 0.46), (-0.30,-0.02, 0.22)),
        ("Coat_BL",   (0.11,   0.15, 0.99), (0.13,   0.20, 0.72), (0.15,  0.23, 0.46), (0.16,  0.25, 0.20)),
        ("Coat_BR",   (-0.11,  0.15, 0.99), (-0.13,  0.20, 0.72), (-0.15, 0.23, 0.46), (-0.16, 0.25, 0.20)),
        ("ObiTail_L", (0.04,  -0.15, 0.98), (0.055, -0.165,0.82), (0.068,-0.17, 0.66), (0.075,-0.17, 0.50)),
        ("ObiTail_R", (-0.04, -0.15, 0.98), (-0.055,-0.165,0.82), (-0.068,-0.17,0.66), (-0.075,-0.17,0.52)),
    ]
    for prefix, p0, p1, p2, p3 in cloth_chains:
        add_bone(f"{prefix}_1", p0, p1, "Hips")
        add_bone(f"{prefix}_2", p1, p2, f"{prefix}_1", True)
        add_bone(f"{prefix}_3", p2, p3, f"{prefix}_2", True)

    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj


def assign_rigid_weight(obj, arm_obj, bone_name):
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')


def assign_chain_weights(obj, arm_obj, bone_names, z_top, z_bot, root_bone="Hips"):
    """Smoothly blend cloth or ponytail vertex weights across a 3-bone chain based on vertical falloff."""
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    groups = {name: obj.vertex_groups.new(name=name) for name in ([root_bone] + bone_names)}
    n = len(bone_names)
    for v in obj.data.vertices:
        t = (z_top - v.co.z) / max(0.001, (z_top - z_bot))
        t = max(0.0, min(1.0, t))
        if t < 0.08:
            w_root = 1.0 - t / 0.08
            groups[root_bone].add([v.index], w_root, 'REPLACE')
            groups[bone_names[0]].add([v.index], 1.0 - w_root, 'REPLACE')
        else:
            ft = (t - 0.08) / 0.92 * (n - 1)
            idx = min(n - 2, int(ft))
            frac = ft - idx
            groups[bone_names[idx]].add([v.index], 1.0 - frac, 'REPLACE')
            groups[bone_names[idx + 1]].add([v.index], frac, 'REPLACE')


def assign_ponytail_weights(obj, arm_obj):
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    names = ["Head", "Ponytail_1", "Ponytail_2", "Ponytail_3"]
    groups = {n: obj.vertex_groups.new(name=n) for n in names}
    origin = Vector((0.0, 0.112, 1.662))
    for v in obj.data.vertices:
        d = (v.co - origin).length
        t = max(0.0, min(1.0, d / 0.25))
        ft = t * 3.0
        idx = min(2, int(ft))
        frac = ft - idx
        groups[names[idx]].add([v.index], 1.0 - frac, 'REPLACE')
        groups[names[idx + 1]].add([v.index], frac, 'REPLACE')


def assign_torso_weights(obj, arm_obj):
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    names = ["Hips", "Spine", "Chest", "Neck", "Shoulder_L", "Shoulder_R"]
    groups = {n: obj.vertex_groups.new(name=n) for n in names}
    for v in obj.data.vertices:
        z = v.co.z
        x = v.co.x
        w = {}
        if z < 1.05:
            t = max(0.0, min(1.0, (z - 0.94) / 0.11))
            w["Hips"] = 1.0 - t
            w["Spine"] = t
        elif z < 1.24:
            t = (z - 1.05) / 0.19
            w["Spine"] = 1.0 - t
            w["Chest"] = t
        elif z < 1.40:
            w["Chest"] = 1.0
        else:
            t = max(0.0, min(1.0, (z - 1.40) / 0.05))
            w["Chest"] = 1.0 - t
            w["Neck"] = t
        # Soft shoulder pull on outer upper chest
        if z > 1.30 and abs(x) > 0.13:
            sw = min(0.55, (abs(x) - 0.13) / 0.08 * 0.55)
            sb = "Shoulder_L" if x > 0 else "Shoulder_R"
            for k in list(w.keys()):
                w[k] *= (1.0 - sw)
            w[sb] = sw
        for k, val in w.items():
            if val > 0.001:
                groups[k].add([v.index], val, 'REPLACE')


def assign_sleeve_weights(obj, arm_obj, side):
    sfx = "L" if side > 0 else "R"
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    sh = Vector((side * 0.185, 0.0, 1.375))
    arm_dir = Vector((side * 0.84, 0.0, -0.54)).normalized()
    names = ["Chest", f"Shoulder_{sfx}", f"UpperArm_{sfx}", f"LowerArm_{sfx}", f"Sleeve_{sfx}_1", f"Sleeve_{sfx}_2"]
    groups = {n: obj.vertex_groups.new(name=n) for n in names}

    for v in obj.data.vertices:
        rel = v.co - sh
        along = rel.dot(arm_dir)
        # Distance hanging below arm centerline
        proj = sh + arm_dir * max(0.0, along)
        drop = max(0.0, proj.z - v.co.z)

        w = {}
        if along < 0.04:
            t = max(0.0, (along + 0.04) / 0.08)
            w["Chest"] = (1.0 - t) * 0.65
            w[f"Shoulder_{sfx}"] = (1.0 - t) * 0.35 + t * 0.5
            w[f"UpperArm_{sfx}"] = t * 0.5
        elif along < 0.24:
            w[f"UpperArm_{sfx}"] = 1.0
        else:
            t = min(1.0, (along - 0.24) / 0.10)
            w[f"UpperArm_{sfx}"] = 1.0 - t * 0.45
            w[f"LowerArm_{sfx}"] = t * 0.45

        # Blend lower hanging drape into dynamic sleeve cloth bones!
        if drop > 0.095:
            dt = min(1.0, (drop - 0.095) / 0.16)
            for k in list(w.keys()):
                w[k] *= (1.0 - dt * 0.82)
            w[f"Sleeve_{sfx}_1"] = dt * 0.82 * (1.0 - dt * 0.55)
            w[f"Sleeve_{sfx}_2"] = dt * 0.82 * (dt * 0.55)

        for k, val in w.items():
            if val > 0.001:
                groups[k].add([v.index], val, 'REPLACE')


def assign_leg_weights(obj, arm_obj, side):
    sfx = "L" if side > 0 else "R"
    obj.parent = arm_obj
    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    groups = {n: obj.vertex_groups.new(name=n) for n in ["Hips", f"UpperLeg_{sfx}", f"LowerLeg_{sfx}", f"Foot_{sfx}"]}
    for v in obj.data.vertices:
        z = v.co.z
        if z > 0.88:
            t = min(1.0, (z - 0.88) / 0.08)
            groups["Hips"].add([v.index], t, 'REPLACE')
            groups[f"UpperLeg_{sfx}"].add([v.index], 1.0 - t, 'REPLACE')
        elif z > 0.54:
            groups[f"UpperLeg_{sfx}"].add([v.index], 1.0, 'REPLACE')
        elif z > 0.42:
            t = (z - 0.42) / 0.12
            groups[f"UpperLeg_{sfx}"].add([v.index], t, 'REPLACE')
            groups[f"LowerLeg_{sfx}"].add([v.index], 1.0 - t, 'REPLACE')
        elif z > 0.11:
            groups[f"LowerLeg_{sfx}"].add([v.index], 1.0, 'REPLACE')
        else:
            t = max(0.0, min(1.0, (z - 0.06) / 0.05))
            groups[f"LowerLeg_{sfx}"].add([v.index], t, 'REPLACE')
            groups[f"Foot_{sfx}"].add([v.index], 1.0 - t, 'REPLACE')


def attach_weapon_to_bone(weapon_obj, arm_obj, bone_name):
    """Place weapon mesh at bone head aligned with bone +Y axis and skin rigidly to that weapon bone."""
    # Attach weapon mesh offset slightly forward so right palm grips just behind tsuba!
    bone = arm_obj.data.bones[bone_name]
    b_dir = (bone.tail_local - bone.head_local).normalized()
    rot_q = Vector((0, 1, 0)).rotation_difference(b_dir)
    grip_shift = b_dir * 0.075 if "Weapon" in bone_name else Vector((0, 0, 0))
    weapon_obj.location = bone.head_local + grip_shift
    weapon_obj.rotation_mode = 'QUATERNION'
    weapon_obj.rotation_quaternion = rot_q
    bpy.context.view_layer.objects.active = weapon_obj
    bpy.ops.object.select_all(action='DESELECT')
    weapon_obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    assign_rigid_weight(weapon_obj, arm_obj, bone_name)


def build_complete_samurai(tex_dir):
    clear_scene()
    mats = create_all_materials(tex_dir)
    arm_obj = build_armature()

    # Build all sculpted mesh components
    head_obj, ears = build_anime_head(mats)
    head_locks, ponytail_locks = build_hair_system(mats)
    neck_obj, torso_obj, lapels, sleeves, coat_tails = build_torso_and_kimono(mats)
    forearms, hands = build_arms_hands_and_wraps(mats)
    obi_wrap, obi_knot, obi_ribbons, hakama_parts, legs_lower, feet_objs = build_obi_hakama_and_feet(mats)
    amigasa_hat, amigasa_cords = build_amigasa_and_cord(mats)

    # Weapons (separate meshes skinned to Weapon_R / Weapon_L / Scabbard_L so Unity can toggle & scale cleanly!)
    katana_r = build_katana_set(mats, "Katana_R", blade_len=1.34, hilt_len=0.31, sori=0.036, blade_h=0.038, blade_w=0.011)
    wakizashi_l = build_katana_set(mats, "Wakizashi_L", blade_len=0.86, hilt_len=0.23, sori=0.022, blade_h=0.033, blade_w=0.009)
    scabbard_l = build_scabbard(mats, length=1.38, sori=0.038)

    # === Skinning / Weighting ===
    assign_rigid_weight(head_obj, arm_obj, "Head")
    for e in ears:
        assign_rigid_weight(e, arm_obj, "Head")
    for hl in head_locks:
        assign_rigid_weight(hl, arm_obj, "Head")
    for pl in ponytail_locks:
        assign_ponytail_weights(pl, arm_obj)

    assign_rigid_weight(neck_obj, arm_obj, "Neck")
    assign_torso_weights(torso_obj, arm_obj)
    for lp in lapels:
        assign_torso_weights(lp, arm_obj)
    assign_rigid_weight(amigasa_hat, arm_obj, "Chest")
    for cd in amigasa_cords:
        assign_torso_weights(cd, arm_obj)

    # Sleeves (0 = Right, 1 = Left)
    assign_sleeve_weights(sleeves[0], arm_obj, -1.0)
    assign_sleeve_weights(sleeves[1], arm_obj,  1.0)

    # Arms & Hands (forearms: [ua_R, fa_R, ua_L, fa_L]; hands: [h_R, t_R, h_L, t_L])
    assign_rigid_weight(forearms[0], arm_obj, "UpperArm_R")
    assign_rigid_weight(forearms[1], arm_obj, "LowerArm_R")
    assign_rigid_weight(forearms[2], arm_obj, "UpperArm_L")
    assign_rigid_weight(forearms[3], arm_obj, "LowerArm_L")
    assign_rigid_weight(hands[0], arm_obj, "Hand_R")
    assign_rigid_weight(hands[1], arm_obj, "Hand_R")
    assign_rigid_weight(hands[2], arm_obj, "Hand_L")
    assign_rigid_weight(hands[3], arm_obj, "Hand_L")

    # Obi & Coat tails
    assign_rigid_weight(obi_wrap, arm_obj, "Hips")
    assign_rigid_weight(obi_knot, arm_obj, "Hips")
    assign_chain_weights(obi_ribbons[0], arm_obj, ["ObiTail_R_1", "ObiTail_R_2", "ObiTail_R_3"], 0.995, 0.55)
    assign_chain_weights(obi_ribbons[1], arm_obj, ["ObiTail_L_1", "ObiTail_L_2", "ObiTail_L_3"], 0.995, 0.50)

    assign_chain_weights(coat_tails[0], arm_obj, ["Coat_L_1", "Coat_L_2", "Coat_L_3"], 1.01, 0.22)
    assign_chain_weights(coat_tails[1], arm_obj, ["Coat_R_1", "Coat_R_2", "Coat_R_3"], 1.01, 0.22)
    assign_chain_weights(coat_tails[2], arm_obj, ["Coat_BL_1", "Coat_BL_2", "Coat_BL_3"], 1.01, 0.20)
    assign_chain_weights(coat_tails[3], arm_obj, ["Coat_BR_1", "Coat_BR_2", "Coat_BR_3"], 1.01, 0.20)

    # Hakama, Shins, Feet (0 = R, 1 = L)
    assign_leg_weights(hakama_parts[0], arm_obj, -1.0)
    assign_leg_weights(hakama_parts[1], arm_obj,  1.0)
    assign_rigid_weight(hakama_parts[2], arm_obj, "Hips")
    assign_leg_weights(legs_lower[0], arm_obj, -1.0)
    assign_leg_weights(legs_lower[1], arm_obj,  1.0)
    for fi in range(3):
        assign_rigid_weight(feet_objs[fi], arm_obj, "Foot_R")
    for fi in range(3, 6):
        assign_rigid_weight(feet_objs[fi], arm_obj, "Foot_L")

    # Join all body/clothing meshes into ONE unified high-poly SkinnedMesh ("Samurai_Body")
    # while keeping Weapon_Katana_R, Weapon_Wakizashi_L, and Scabbard_Saya as clean separate SkinnedMeshes!
    body_objs = (
        [head_obj] + ears + head_locks + ponytail_locks +
        [neck_obj, torso_obj] + lapels + sleeves + coat_tails +
        forearms + hands + [obi_wrap, obi_knot] + obi_ribbons +
        hakama_parts + legs_lower + feet_objs + [amigasa_hat] + amigasa_cords
    )
    bpy.ops.object.select_all(action='DESELECT')
    for o in body_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = torso_obj
    bpy.ops.object.join()
    torso_obj.name = "Samurai_Body"
    set_smooth(torso_obj)

    # Attach weapon meshes cleanly to their weapon bones
    attach_weapon_to_bone(katana_r, arm_obj, "Weapon_R")
    attach_weapon_to_bone(wakizashi_l, arm_obj, "Weapon_L")
    attach_weapon_to_bone(scabbard_l, arm_obj, "Scabbard_L")

    poly_count = len(torso_obj.data.polygons)
    print(f"[SamuraiMeshGen] Built Samurai_Body ({poly_count} smooth faces) + 3 weapon meshes + {len(arm_obj.data.bones)} bones")
    return arm_obj, torso_obj, katana_r, wakizashi_l, scabbard_l
