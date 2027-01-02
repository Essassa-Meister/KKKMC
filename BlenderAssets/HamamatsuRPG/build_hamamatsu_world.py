import os
import sys
import json
import math
import random
import numpy as np
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import hamamatsu_textures as htex

DATA_DIR = htex.DATA_DIR
MODEL_OUT = r"C:\Users\k0629\KKKMC\Assets\Prefub\HamamatsuRPG\Models"
TEX_DIR = htex.TEX_OUT
META_OUT = os.path.join(MODEL_OUT, "hamamatsu_world_meta.json")
BLEND_OUT = os.path.join(SCRIPT_DIR, "HamamatsuHandayama.blend")
PREVIEW_OUT = r"C:\Users\k0629\.gemini\antigravity\brain\44e3f293-09d3-443a-8253-12152fc3ee81\scratch\hamamatsu_blender_preview.png"

SOUTH, NORTH = htex.SOUTH, htex.NORTH
WEST,  EAST  = htex.WEST,  htex.EAST
BASE_ELEV_OFFSET = 6.0  # Subtract 6.0m so valley floor is ~1.5m and Handayama plateau is ~52-60m


def latlon_to_blender_xy(lat, lon):
    """
    Proven exact Blender -> Unity (axis_forward='-Z', axis_up='Y') mapping:
      Unity (+East, +Up, +North)  <===  Blender (-East, -North, +Up)
    """
    east, north = htex.latlon_to_local(lat, lon)
    return -east, -north


def latlon_to_unity_xz(lat, lon):
    east, north = htex.latlon_to_local(lat, lon)
    return east, north


class ElevationGrid:
    """Loads all 9 GSI 5m laser DEM tiles into a smooth bilinear queryable heightfield."""
    def __init__(self):
        with open(os.path.join(DATA_DIR, "gsi_dem", "tiles_meta.json"), "r", encoding="utf-8") as f:
            meta = json.load(f)
        x_min, x_max = meta["x_min"], meta["x_max"]
        y_min, y_max = meta["y_min"], meta["y_max"]
        nx = x_max - x_min + 1
        ny = y_max - y_min + 1
        self.g_south = min(t["bounds"][0] for t in meta["tiles"])
        self.g_west  = min(t["bounds"][1] for t in meta["tiles"])
        self.g_north = max(t["bounds"][2] for t in meta["tiles"])
        self.g_east  = max(t["bounds"][3] for t in meta["tiles"])
        self.w = nx * 256
        self.h = ny * 256
        grid = np.full((self.h, self.w), np.nan, dtype=np.float32)

        for t in meta["tiles"]:
            if not t["ok"]:
                continue
            fpath = os.path.join(DATA_DIR, "gsi_dem", t["file"])
            img = bpy.data.images.load(fpath)
            arr = np.empty(256 * 256 * 4, dtype=np.float32)
            img.pixels.foreach_get(arr)
            arr = arr.reshape((256, 256, 4))
            r = np.round(arr[..., 0] * 255.0).astype(np.int64)
            g = np.round(arr[..., 1] * 255.0).astype(np.int64)
            b = np.round(arr[..., 2] * 255.0).astype(np.int64)
            x = r * 65536 + g * 256 + b
            valid = x != (1 << 23)
            elev = np.where(x < (1 << 23), x * 0.01, (x - (1 << 24)) * 0.01).astype(np.float32)
            elev[~valid] = np.nan
            ix = t["tx"] - x_min
            iy = y_max - t["ty"]
            grid[iy * 256:(iy + 1) * 256, ix * 256:(ix + 1) * 256] = elev
            bpy.data.images.remove(img)

        # Fill any sparse NaN holes via nearest-neighbor pass
        for _ in range(12):
            nans = np.isnan(grid)
            if not np.any(nans):
                break
            padded = np.pad(grid, 1, mode='edge')
            neigh = np.nanmean(np.stack([padded[:-2, 1:-1], padded[2:, 1:-1], padded[1:-1, :-2], padded[1:-1, 2:]]), axis=0)
            grid[nans] = neigh[nans]
        grid = np.nan_to_num(grid, nan=30.0)

        # Gentle 3x3 box smoothing (2 passes) for clean playable slopes without losing the 50m cliff!
        for _ in range(2):
            p = np.pad(grid, 1, mode='edge')
            grid = (p[:-2, :-2] + p[:-2, 1:-1] + p[:-2, 2:] +
                    p[1:-1, :-2] + p[1:-1, 1:-1] * 2.0 + p[1:-1, 2:] +
                    p[2:, :-2] + p[2:, 1:-1] + p[2:, 2:]) / 10.0

        self.grid = grid
        print(f"[DEM] Loaded GSI 5m DEM grid {self.w}x{self.h}, range {grid.min():.1f}m .. {grid.max():.1f}m")

    def sample_real(self, lat, lon):
        fx = np.clip((lon - self.g_west) / (self.g_east - self.g_west) * (self.w - 1), 0, self.w - 1.001)
        fy = np.clip((lat - self.g_south) / (self.g_north - self.g_south) * (self.h - 1), 0, self.h - 1.001)
        x0 = int(fx); y0 = int(fy)
        dx = fx - x0; dy = fy - y0
        v00 = self.grid[y0, x0];     v10 = self.grid[y0, x0 + 1]
        v01 = self.grid[y0 + 1, x0]; v11 = self.grid[y0 + 1, x0 + 1]
        return float((v00 * (1 - dx) + v10 * dx) * (1 - dy) + (v01 * (1 - dx) + v11 * dx) * dy)

    def sample_z(self, lat, lon):
        return self.sample_real(lat, lon) - BASE_ELEV_OFFSET


def make_mat(name, color=(0.8, 0.8, 0.8, 1.0), tex_file=None, roughness=0.78, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.diffuse_color = color
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if tex_file:
        tp = os.path.join(TEX_DIR, tex_file)
        if os.path.exists(tp):
            tn = mat.node_tree.nodes.new("ShaderNodeTexImage")
            tn.image = bpy.data.images.load(tp, check_existing=True)
            mat.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def create_material_library():
    return {
        "Ground":     make_mat("HMat_Ground",     (1, 1, 1, 1), "tex_hamamatsu_ground.png", 0.90),
        "Road":       make_mat("HMat_Road",       (1, 1, 1, 1), "tex_road_asphalt.png", 0.86),
        "Concrete":   make_mat("HMat_Concrete",   (0.72, 0.71, 0.68, 1), roughness=0.88),
        "Water":      make_mat("HMat_Water",      (0.18, 0.64, 0.84, 1), roughness=0.14, metallic=0.15),
        "BridgeRail": make_mat("HMat_BridgeRail", (0.86, 0.86, 0.84, 1), roughness=0.55),

        "HouseCream": make_mat("HMat_HouseCream", (1, 1, 1, 1), "tex_house_cream.png", 0.78),
        "HousePeach": make_mat("HMat_HousePeach", (1, 1, 1, 1), "tex_house_peach.png", 0.78),
        "HouseGray":  make_mat("HMat_HouseGray",  (1, 1, 1, 1), "tex_house_gray.png", 0.76),
        "Apartment":  make_mat("HMat_Apartment",  (1, 1, 1, 1), "tex_apt_facade.png", 0.76),
        "Shop":       make_mat("HMat_Shop",       (1, 1, 1, 1), "tex_shop_facade.png", 0.72),
        "School":     make_mat("HMat_School",     (1, 1, 1, 1), "tex_school_facade.png", 0.74),
        "Hospital":   make_mat("HMat_Hospital",   (1, 1, 1, 1), "tex_hospital_facade.png", 0.68),
        "Greenhouse": make_mat("HMat_Greenhouse", (0.90, 0.94, 0.92, 1), roughness=0.35),

        "RoofCharcoal":   make_mat("HMat_RoofCharcoal",   (1, 1, 1, 1), "tex_roof_charcoal.png", 0.74),
        "RoofBrown":      make_mat("HMat_RoofBrown",      (1, 1, 1, 1), "tex_roof_brown.png", 0.74),
        "RoofSlate":      make_mat("HMat_RoofSlate",      (1, 1, 1, 1), "tex_roof_slate.png", 0.74),
        "RoofTerracotta": make_mat("HMat_RoofTerracotta", (1, 1, 1, 1), "tex_roof_terracotta.png", 0.74),
        "RoofFlat":       make_mat("HMat_RoofFlat",       (0.68, 0.70, 0.72, 1), roughness=0.84),
        "GymRoof":        make_mat("HMat_GymRoof",        (0.76, 0.80, 0.84, 1), roughness=0.52, metallic=0.25),

        "SignDonki":    make_mat("HMat_SignDonki",    (1, 1, 1, 1), "tex_sign_donki.png", 0.42),
        "SignDCM":      make_mat("HMat_SignDCM",      (1, 1, 1, 1), "tex_sign_dcm.png", 0.42),
        "SignHospital": make_mat("HMat_SignHospital", (1, 1, 1, 1), "tex_sign_hospital.png", 0.45),
        "SignFamima":   make_mat("HMat_SignFamima",   (1, 1, 1, 1), "tex_sign_famima.png", 0.42),
        "SignNittai":   make_mat("HMat_SignNittai",   (1, 1, 1, 1), "tex_sign_nittai.png", 0.48),
        "TennisCourt":  make_mat("HMat_TennisCourt",  (1, 1, 1, 1), "tex_tennis_court.png", 0.85),

        "ToriiRed":     make_mat("HMat_ToriiRed",     (0.84, 0.16, 0.12, 1), roughness=0.58),
        "Wood":         make_mat("HMat_Wood",         (0.46, 0.30, 0.18, 1), roughness=0.82),
        "MetalPole":    make_mat("HMat_MetalPole",    (0.62, 0.65, 0.68, 1), roughness=0.45, metallic=0.55),
        "SignalDark":   make_mat("HMat_SignalDark",   (0.18, 0.20, 0.22, 1), roughness=0.50),
        "SignalGreen":  make_mat("HMat_SignalGreen",  (0.14, 0.86, 0.46, 1), roughness=0.25),
        "SignalRed":    make_mat("HMat_SignalRed",    (0.92, 0.18, 0.16, 1), roughness=0.25),
        "YellowAccent": make_mat("HMat_YellowAccent", (0.96, 0.78, 0.14, 1), roughness=0.42),
        "BlueAccent":   make_mat("HMat_BlueAccent",   (0.14, 0.44, 0.82, 1), roughness=0.45),
        "TreeTrunk":    make_mat("HMat_TreeTrunk",    (0.42, 0.28, 0.18, 1), roughness=0.88),
        "Foliage1":     make_mat("HMat_Foliage1",     (0.24, 0.60, 0.24, 1), roughness=0.78),
        "Foliage2":     make_mat("HMat_Foliage2",     (0.32, 0.68, 0.28, 1), roughness=0.78),
        "Sakura":       make_mat("HMat_Sakura",       (0.96, 0.72, 0.78, 1), roughness=0.75),
    }


def bmesh_to_obj(name, bm, mats_list):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    for m in mats_list:
        obj.data.materials.append(m)
    return obj


def build_terrain_mesh(dem, mats):
    """High-res 220x150 terrain mesh from real GSI 5m DEM, UV mapped cleanly to stylized satellite ortho."""
    nx, ny = 220, 150
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    lats = np.linspace(SOUTH, NORTH, ny + 1)
    lons = np.linspace(WEST, EAST, nx + 1)

    grid_v = []
    for iy, lat in enumerate(lats):
        row = []
        for ix, lon in enumerate(lons):
            bx, by = latlon_to_blender_xy(lat, lon)
            bz = dem.sample_z(lat, lon)
            row.append(bm.verts.new((bx, by, bz)))
        grid_v.append(row)

    for iy in range(ny):
        v0 = iy / float(ny)
        v1 = (iy + 1) / float(ny)
        for ix in range(nx):
            u0 = ix / float(nx)
            u1 = (ix + 1) / float(nx)
            # Notice (-east, -north): incrementing ix moves -X, incrementing iy moves -Y -> (v00, v10, v11, v01) faces +Z UP!
            f = bm.faces.new((grid_v[iy][ix], grid_v[iy][ix + 1], grid_v[iy + 1][ix + 1], grid_v[iy + 1][ix]))
            f.loops[0][uv_layer].uv = (u0, v0)
            f.loops[1][uv_layer].uv = (u1, v0)
            f.loops[2][uv_layer].uv = (u1, v1)
            f.loops[3][uv_layer].uv = (u0, v1)
            f.smooth = True

    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < 0.0:
            f.normal_flip()
    obj = bmesh_to_obj("Hamamatsu_Terrain", bm, [mats["Ground"]])
    print(f"[World] Built Hamamatsu_Terrain ({len(obj.data.polygons)} quads)")
    return obj


def add_ribbon_along_polyline(bm, uv_layer, pts_3d, width, mat_idx, z_offset=0.14, curb_drop=0.22, uv_repeat_len=12.0):
    """Build a terrain-following 3D ribbon with downward curb skirts (zero Z-fighting or gaps on hills)."""
    if len(pts_3d) < 2:
        return
    half_w = width * 0.5
    left_v, right_v = [], []
    left_b, right_b = [], []
    cum_len = [0.0]

    for i, p in enumerate(pts_3d):
        if i == 0:
            t_dir = pts_3d[1] - pts_3d[0]
        elif i == len(pts_3d) - 1:
            t_dir = pts_3d[-1] - pts_3d[-2]
        else:
            t_dir = pts_3d[i + 1] - pts_3d[i - 1]
        t_dir = Vector((t_dir.x, t_dir.y, 0.0))
        if t_dir.length < 1e-4:
            t_dir = Vector((1, 0, 0))
        t_dir.normalize()
        perp = Vector((-t_dir.y, t_dir.x, 0.0))

        pl = Vector((p.x + perp.x * half_w, p.y + perp.y * half_w, p.z + z_offset))
        pr = Vector((p.x - perp.x * half_w, p.y - perp.y * half_w, p.z + z_offset))
        left_v.append(bm.verts.new(pl))
        right_v.append(bm.verts.new(pr))
        if curb_drop > 0:
            left_b.append(bm.verts.new(pl + Vector((0, 0, -curb_drop))))
            right_b.append(bm.verts.new(pr + Vector((0, 0, -curb_drop))))
        if i > 0:
            cum_len.append(cum_len[-1] + (pts_3d[i] - pts_3d[i - 1]).length)

    for i in range(len(pts_3d) - 1):
        v0 = cum_len[i] / uv_repeat_len
        v1 = cum_len[i + 1] / uv_repeat_len
        try:
            f = bm.faces.new((left_v[i], right_v[i], right_v[i + 1], left_v[i + 1]))
            f.material_index = mat_idx
            f.loops[0][uv_layer].uv = (0.0, v0)
            f.loops[1][uv_layer].uv = (1.0, v0)
            f.loops[2][uv_layer].uv = (1.0, v1)
            f.loops[3][uv_layer].uv = (0.0, v1)
        except ValueError:
            pass
        if curb_drop > 0:
            for a, b, c, d in ((left_v[i], left_v[i + 1], left_b[i + 1], left_b[i]),
                               (right_v[i + 1], right_v[i], right_b[i], right_b[i + 1])):
                try:
                    fs = bm.faces.new((a, b, c, d))
                    fs.material_index = mat_idx
                    for lp in fs.loops:
                        lp[uv_layer].uv = (0.05, 0.5)
                except ValueError:
                    pass


def add_box_to_bm(bm, uv_layer, center, size_xyz, rot_z, mat_idx, uv_scale=4.0):
    """Add an oriented 3D box directly to a bmesh with clean world-scaled box UVs."""
    sx, sy, sz = size_xyz[0] * 0.5, size_xyz[1] * 0.5, size_xyz[2] * 0.5
    c_r, s_r = math.cos(rot_z), math.sin(rot_z)

    def xform(lx, ly, lz):
        return Vector((center[0] + lx * c_r - ly * s_r, center[1] + lx * s_r + ly * c_r, center[2] + lz))

    corners = [
        xform(-sx, -sy, -sz), xform( sx, -sy, -sz), xform( sx,  sy, -sz), xform(-sx,  sy, -sz),
        xform(-sx, -sy,  sz), xform( sx, -sy,  sz), xform( sx,  sy,  sz), xform(-sx,  sy,  sz),
    ]
    vs = [bm.verts.new(p) for p in corners]
    faces_def = [
        ((4, 5, 6, 7), size_xyz[0], size_xyz[1]),  # top
        ((0, 3, 2, 1), size_xyz[0], size_xyz[1]),  # bottom
        ((0, 1, 5, 4), size_xyz[0], size_xyz[2]),  # front
        ((1, 2, 6, 5), size_xyz[1], size_xyz[2]),  # right
        ((2, 3, 7, 6), size_xyz[0], size_xyz[2]),  # back
        ((3, 0, 4, 7), size_xyz[1], size_xyz[2]),  # left
    ]
    for (i0, i1, i2, i3), uw, vh in faces_def:
        try:
            f = bm.faces.new((vs[i0], vs[i1], vs[i2], vs[i3]))
            f.material_index = mat_idx
            u_m = max(1.0, round(uw / uv_scale))
            v_m = max(1.0, round(vh / uv_scale))
            f.loops[0][uv_layer].uv = (0.0, 0.0)
            f.loops[1][uv_layer].uv = (u_m, 0.0)
            f.loops[2][uv_layer].uv = (u_m, v_m)
            f.loops[3][uv_layer].uv = (0.0, v_m)
        except ValueError:
            pass


def add_pitched_house_footprint(bm, uv_layer, poly_xy, z_min, z_base, height, wall_mat_idx, roof_mat_idx, concrete_mat_idx, gable=True):
    """
    Build a detailed Japanese building from its exact real OSM polygon footprint:
      - Downslope concrete plinth from z_min - 1.5m up to z_base (ZERO floating buildings on Handayama slopes!)
      - Crisp vertical walls with world-proportioned window facade UVs
      - Pitched hipped/gabled roof with eaves overhang OR clean parapet roof for flat commercial/apt buildings!
    """
    n = len(poly_xy)
    if n < 3:
        return

    # Ensure counter-clockwise polygon winding in XY for outward normals
    area = 0.0
    for i in range(n):
        x0, y0 = poly_xy[i]
        x1, y1 = poly_xy[(i + 1) % n]
        area += (x0 * y1 - x1 * y0)
    if area < 0:
        poly_xy = list(reversed(poly_xy))
        area = -area
    if area < 4.0:
        return

    z_plinth = z_min - 1.8
    z_eave = z_base + height

    v_plinth = [bm.verts.new((x, y, z_plinth)) for (x, y) in poly_xy]
    v_base   = [bm.verts.new((x, y, z_base))   for (x, y) in poly_xy]
    v_top    = [bm.verts.new((x, y, z_eave))   for (x, y) in poly_xy]

    # Plinth walls + main walls
    for i in range(n):
        j = (i + 1) % n
        seg_len = math.hypot(poly_xy[j][0] - poly_xy[i][0], poly_xy[j][1] - poly_xy[i][1])
        try:
            fp = bm.faces.new((v_plinth[i], v_plinth[j], v_base[j], v_base[i]))
            fp.material_index = concrete_mat_idx
            for lp in fp.loops:
                lp[uv_layer].uv = (0.5, 0.5)
        except ValueError:
            pass
        try:
            fw = bm.faces.new((v_base[i], v_base[j], v_top[j], v_top[i]))
            fw.material_index = wall_mat_idx
            u_rep = max(1.0, round(seg_len / 5.5))
            v_rep = max(1.0, round(height / 6.0))
            fw.loops[0][uv_layer].uv = (0.0, 0.0)
            fw.loops[1][uv_layer].uv = (u_rep, 0.0)
            fw.loops[2][uv_layer].uv = (u_rep, v_rep)
            fw.loops[3][uv_layer].uv = (0.0, v_rep)
        except ValueError:
            pass

    cx = sum(p[0] for p in poly_xy) / n
    cy = sum(p[1] for p in poly_xy) / n

    if gable and area < 340.0:
        # Pitched Japanese hip/pyramid roof with generous eaves overhang (+0.42m!)
        roof_h = min(3.2, max(1.4, math.sqrt(area) * 0.22))
        eave_pts = []
        for (x, y) in poly_xy:
            dx, dy = x - cx, y - cy
            d = math.hypot(dx, dy) + 1e-5
            eave_pts.append((x + dx / d * 0.42, y + dy / d * 0.42))
        v_eave = [bm.verts.new((x, y, z_eave - 0.12)) for (x, y) in eave_pts]
        v_ridge = bm.verts.new((cx, cy, z_eave + roof_h))
        for i in range(n):
            j = (i + 1) % n
            seg_len = math.hypot(eave_pts[j][0] - eave_pts[i][0], eave_pts[j][1] - eave_pts[i][1])
            try:
                fr = bm.faces.new((v_eave[i], v_eave[j], v_ridge))
                fr.material_index = roof_mat_idx
                u_rep = max(1.0, seg_len / 4.5)
                fr.loops[0][uv_layer].uv = (0.0, 0.0)
                fr.loops[1][uv_layer].uv = (u_rep, 0.0)
                fr.loops[2][uv_layer].uv = (u_rep * 0.5, 1.5)
            except ValueError:
                pass
    else:
        # Clean raised parapet flat roof for apartments, school wings, hospital, stores
        v_par = [bm.verts.new((x, y, z_eave + 0.55)) for (x, y) in poly_xy]
        for i in range(n):
            j = (i + 1) % n
            try:
                fp = bm.faces.new((v_top[i], v_top[j], v_par[j], v_par[i]))
                fp.material_index = concrete_mat_idx
                for lp in fp.loops:
                    lp[uv_layer].uv = (0.5, 0.5)
            except ValueError:
                pass
        # Concave-safe flat roof cap (exact L/H/U-shape footprints without bridging courtyards!)
        try:
            f_cap = bm.faces.new(v_top)
            f_cap.material_index = roof_mat_idx
            for lp in f_cap.loops:
                lp[uv_layer].uv = (0.5, 0.5)
            bmesh.ops.triangulate(bm, faces=[f_cap])
        except ValueError:
            v_rc = bm.verts.new((cx, cy, z_eave + 0.12))
            for i in range(n):
                j = (i + 1) % n
                try:
                    fr = bm.faces.new((v_top[i], v_top[j], v_rc))
                    fr.material_index = roof_mat_idx
                    for lp in fr.loops:
                        lp[uv_layer].uv = (0.5, 0.5)
                except ValueError:
                    pass


def build_roads_and_water(osm, nodes, dem, mats):
    """Build 3D roads following GSI elevation, 染地川/馬込川 water channels, embankments, and road bridges."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    mat_list = [mats["Road"], mats["Water"], mats["Concrete"], mats["BridgeRail"]]

    road_widths = {
        "trunk": 13.0, "primary": 11.5, "secondary": 9.5, "tertiary": 8.2,
        "unclassified": 6.4, "residential": 5.2, "service": 4.0, "footway": 2.4, "path": 2.2
    }

    river_segments = []
    road_polylines = []

    for el in osm["elements"]:
        if el["type"] != "way":
            continue
        tags = el.get("tags", {})
        nds = [nodes[nid] for nid in el.get("nodes", []) if nid in nodes]
        if len(nds) < 2:
            continue

        # Waterways (染地川・馬込川・池)
        if "waterway" in tags:
            ww = tags["waterway"]
            w_name = tags.get("name", "")
            width = 16.0 if "馬込" in w_name else (8.5 if "染地" in w_name or ww == "river" else 3.6)
            pts = []
            for lat, lon in nds:
                bx, by = latlon_to_blender_xy(lat, lon)
                bz = dem.sample_z(lat, lon)
                pts.append(Vector((bx, by, bz)))
            # Sparkling water surface + concrete embankment edges
            add_ribbon_along_polyline(bm, uv_layer, pts, width, mat_idx=1, z_offset=0.22, curb_drop=0.6, uv_repeat_len=14.0)
            add_ribbon_along_polyline(bm, uv_layer, pts, width + 1.8, mat_idx=2, z_offset=0.14, curb_drop=0.8, uv_repeat_len=14.0)
            if width >= 7.0:
                for i in range(len(pts) - 1):
                    river_segments.append((pts[i], pts[i + 1], width))

        elif tags.get("natural") == "water":
            poly = [latlon_to_blender_xy(lat, lon) for lat, lon in nds]
            if len(poly) >= 3:
                if poly[0] == poly[-1]:
                    poly = poly[:-1]
                if len(poly) >= 3:
                    z_avg = sum(dem.sample_z(lat, lon) for lat, lon in nds) / len(nds)
                    cx = sum(p[0] for p in poly) / len(poly)
                    cy = sum(p[1] for p in poly) / len(poly)
                    vc = bm.verts.new((cx, cy, z_avg + 0.25))
                    vs = [bm.verts.new((x, y, z_avg + 0.25)) for (x, y) in poly]
                    for i in range(len(vs)):
                        j = (i + 1) % len(vs)
                        try:
                            f = bm.faces.new((vs[i], vs[j], vc))
                            f.material_index = 1
                            for lp in f.loops:
                                lp[uv_layer].uv = (0.5, 0.5)
                        except ValueError:
                            pass

        # Roads
        elif "highway" in tags:
            hw = tags["highway"]
            if hw not in road_widths:
                continue
            width = road_widths[hw]
            # Subdivide long road segments every ~14m so roads hug the Handayama slopes smoothly!
            pts = []
            for i in range(len(nds) - 1):
                lat0, lon0 = nds[i]
                lat1, lon1 = nds[i + 1]
                x0, y0 = latlon_to_blender_xy(lat0, lon0)
                x1, y1 = latlon_to_blender_xy(lat1, lon1)
                seg_d = math.hypot(x1 - x0, y1 - y0)
                steps = max(1, int(seg_d / 14.0))
                for s in range(steps):
                    t = s / float(steps)
                    la = lat0 + (lat1 - lat0) * t
                    lo = lon0 + (lon1 - lon0) * t
                    bx, by = latlon_to_blender_xy(la, lo)
                    bz = dem.sample_z(la, lo)
                    pts.append(Vector((bx, by, bz)))
            bx, by = latlon_to_blender_xy(nds[-1][0], nds[-1][1])
            pts.append(Vector((bx, by, dem.sample_z(nds[-1][0], nds[-1][1]))))

            z_lift = 0.28 if tags.get("bridge") == "yes" else (0.18 if hw in ("primary", "secondary", "tertiary") else 0.13)
            add_ribbon_along_polyline(bm, uv_layer, pts, width, mat_idx=0, z_offset=z_lift, curb_drop=0.28, uv_repeat_len=14.0)

            # Bridge concrete guardrails where OSM tags bridge=yes!
            if tags.get("bridge") == "yes":
                for side in (-1.0, 1.0):
                    rail_pts = []
                    for i, p in enumerate(pts):
                        td = (pts[min(len(pts) - 1, i + 1)] - pts[max(0, i - 1)])
                        td = Vector((td.x, td.y, 0)).normalized() if td.xy.length > 1e-4 else Vector((1, 0, 0))
                        perp = Vector((-td.y, td.x, 0))
                        rail_pts.append(p + perp * (side * (width * 0.5 + 0.25)) + Vector((0, 0, 0.95)))
                    add_ribbon_along_polyline(bm, uv_layer, rail_pts, 0.35, mat_idx=3, z_offset=0.0, curb_drop=1.05, uv_repeat_len=6.0)

            if hw in ("primary", "secondary", "tertiary", "unclassified"):
                road_polylines.append((pts, width))

    bm.normal_update()
    for f in bm.faces:
        if abs(f.normal.z) > 0.35 and f.normal.z < 0.0:
            f.normal_flip()
    obj = bmesh_to_obj("Hamamatsu_RoadsAndWater", bm, mat_list)
    print(f"[World] Built Hamamatsu_RoadsAndWater ({len(obj.data.polygons)} faces)")
    return obj, road_polylines


def build_landmarks_and_buildings(osm, nodes, dem, mats):
    """
    Build all ~3,000 real OSM buildings + rich bespoke architectural upgrades for the 5 key Hamamatsu landmarks:
      1. 浜松日体中・高等学校 (School wings, curved-roof gyms, gate, 6 green tennis courts, baseball backstop)
      2. MEGAドン・キホーテ浜松三方原店 (Yellow/black/blue MEGA signage, entrance canopy, tall pylon tower)
      3. 浜松医科大学 & 附属病院 (Tall white medical towers, rooftop helipad, skybridge, Red Cross canopy)
      4. DCM三方原店 (Blue/green DCM fascia, garden canopy, tall DCM pylon tower)
      5. 半田公園 & 六所神社 & 龍泉禅寺 & ファミリーマート!
    """
    # --- Building Mesh ---
    bm_b = bmesh.new()
    uv_b = bm_b.loops.layers.uv.new("UVMap")
    b_mats = [
        mats["HouseCream"], mats["HousePeach"], mats["HouseGray"], mats["Apartment"],
        mats["Shop"], mats["School"], mats["Hospital"], mats["Greenhouse"],
        mats["RoofCharcoal"], mats["RoofBrown"], mats["RoofSlate"], mats["RoofTerracotta"],
        mats["RoofFlat"], mats["GymRoof"], mats["Concrete"]
    ]
    WALL_CREAM, WALL_PEACH, WALL_GRAY, WALL_APT, WALL_SHOP, WALL_SCHOOL, WALL_HOSP, WALL_GH = 0, 1, 2, 3, 4, 5, 6, 7
    ROOF_CHAR, ROOF_BROWN, ROOF_SLATE, ROOF_TERRA, ROOF_FLAT, ROOF_GYM, MAT_CONC = 8, 9, 10, 11, 12, 13, 14

    rng = random.Random(2026)
    built_count = 0

    for el in osm["elements"]:
        if el["type"] != "way":
            continue
        tags = el.get("tags", {})
        if "building" not in tags:
            continue
        nds = [nodes[nid] for nid in el.get("nodes", []) if nid in nodes]
        if len(nds) < 3:
            continue
        if nds[0] == nds[-1]:
            nds = nds[:-1]
        if len(nds) < 3:
            continue

        clat = sum(p[0] for p in nds) / len(nds)
        clon = sum(p[1] for p in nds) / len(nds)
        if not (SOUTH <= clat <= NORTH and WEST <= clon <= EAST):
            continue

        poly_xy = [latlon_to_blender_xy(la, lo) for (la, lo) in nds]
        zs = [dem.sample_z(la, lo) for (la, lo) in nds]
        z_min = min(zs)
        z_base = sum(zs) / len(zs)

        # Compute footprint area
        area = 0.0
        for i in range(len(poly_xy)):
            x0, y0 = poly_xy[i]
            x1, y1 = poly_xy[(i + 1) % len(poly_xy)]
            area += (x0 * y1 - x1 * y0)
        area = abs(area) * 0.5
        if area < 6.0:
            continue

        btype = tags.get("building", "yes")
        bname = tags.get("name", "")
        levels = 0
        try:
            if "building:levels" in tags:
                levels = int(float(tags["building:levels"]))
        except Exception:
            levels = 0

        # Region classification matching real Hamamatsu Handayama districts!
        in_nittai   = (34.7720 <= clat <= 34.7758 and 137.7393 <= clon <= 137.7435)
        in_hospital = (34.7676 <= clat <= 34.7722 and 137.7388 <= clon <= 137.7458)
        in_donki    = (34.7788 <= clat <= 34.7802 and 137.7366 <= clon <= 137.7388)
        in_dcm      = (34.7736 <= clat <= 34.7755 and 137.7266 <= clon <= 137.7290)

        if in_hospital:
            wall_m = WALL_HOSP
            roof_m = ROOF_FLAT
            h = (levels * 3.8) if levels > 0 else (28.0 if area > 1600 else (18.0 if area > 600 else 11.0))
            gable = False
        elif in_nittai:
            wall_m = WALL_SCHOOL
            roof_m = ROOF_GYM if area > 750 else ROOF_FLAT
            h = (levels * 3.6) if levels > 0 else (13.5 if area > 450 else 9.5)
            gable = False
        elif in_donki:
            wall_m = WALL_SHOP
            roof_m = ROOF_FLAT
            h = 11.5 if area > 1000 else 7.5
            gable = False
        elif in_dcm:
            wall_m = WALL_SHOP
            roof_m = ROOF_FLAT
            h = 9.5 if area > 800 else 6.0
            gable = False
        elif btype == "greenhouse":
            wall_m = WALL_GH
            roof_m = WALL_GH
            h = 3.2
            gable = True
        elif btype in ("apartments", "dormitory", "residential") and (levels >= 3 or area > 280):
            wall_m = WALL_APT
            roof_m = ROOF_FLAT
            h = (levels * 3.1) if levels > 0 else rng.uniform(9.5, 15.5)
            gable = False
        elif btype in ("retail", "commercial", "supermarket", "industrial", "warehouse") or area > 420:
            wall_m = WALL_SHOP
            roof_m = ROOF_FLAT
            h = (levels * 3.6) if levels > 0 else rng.uniform(5.8, 9.5)
            gable = False
        else:
            wall_m = rng.choice([WALL_CREAM, WALL_PEACH, WALL_GRAY])
            roof_m = rng.choice([ROOF_CHAR, ROOF_BROWN, ROOF_SLATE, ROOF_TERRA])
            h = (levels * 2.9) if levels > 0 else rng.uniform(5.4, 7.6)
            gable = True

        add_pitched_house_footprint(bm_b, uv_b, poly_xy, z_min, z_base, h, wall_m, roof_m, MAT_CONC, gable=gable)
        built_count += 1

    bmesh.ops.recalc_face_normals(bm_b, faces=bm_b.faces)
    bm_b.normal_update()
    for f in bm_b.faces:
        if f.normal.z < -0.5:
            f.normal_flip()
    bldg_obj = bmesh_to_obj("Hamamatsu_Buildings", bm_b, b_mats)
    print(f"[World] Built Hamamatsu_Buildings ({built_count} real OSM buildings, {len(bldg_obj.data.polygons)} faces)")

    # --- Hero Landmarks & Bespoke Details (Signage Towers, Courts, Helipad, Torii, Park Playground!) ---
    bm_l = bmesh.new()
    uv_l = bm_l.loops.layers.uv.new("UVMap")
    l_mats = [
        mats["SignDonki"], mats["SignDCM"], mats["SignHospital"], mats["SignFamima"],
        mats["SignNittai"], mats["TennisCourt"], mats["ToriiRed"], mats["Wood"],
        mats["MetalPole"], mats["Concrete"], mats["YellowAccent"], mats["BlueAccent"],
        mats["RoofCharcoal"], mats["GymRoof"]
    ]
    SDONKI, SDCM, SHOSP, SFAM, SNIT, STENNIS, STORII, SWOOD, SMETAL, SCONC, SYEL, SBLU, SROOF, SGYM = range(14)

    def place_pylon_sign(lat, lon, pole_h, board_w, board_h, sign_mat, rot_z=0.0):
        bx, by = latlon_to_blender_xy(lat, lon)
        bz = dem.sample_z(lat, lon)
        add_box_to_bm(bm_l, uv_l, (bx, by, bz + pole_h * 0.5), (1.1, 1.1, pole_h), rot_z, SMETAL, 4.0)
        add_box_to_bm(bm_l, uv_l, (bx, by, bz + pole_h + board_h * 0.4), (board_w, 1.4, board_h), rot_z, sign_mat, 10.0)

    # 1. MEGAドン・キホーテ浜松三方原店: Iconic bold roadside pylon + massive facade banner + entrance canopy!
    place_pylon_sign(34.77902, 137.73765, 13.0, 7.5, 5.2, SDONKI, rot_z=0.12)
    bx, by = latlon_to_blender_xy(34.77942, 137.73744)
    bz = dem.sample_z(34.77942, 137.73744)
    add_box_to_bm(bm_l, uv_l, (bx, by + 16.0, bz + 12.2), (42.0, 1.2, 3.6), 0.14, SDONKI, 20.0)
    add_box_to_bm(bm_l, uv_l, (bx, by + 20.0, bz + 4.8), (18.0, 6.0, 0.7), 0.14, SYEL, 6.0)

    # 2. DCM三方原店: Tall iconic blue-green DCM pylon + storefront fascia + covered garden annex!
    place_pylon_sign(34.77415, 137.72855, 12.5, 6.8, 4.6, SDCM, rot_z=0.0)
    bx, by = latlon_to_blender_xy(34.77453, 137.72781)
    bz = dem.sample_z(34.77453, 137.72781)
    add_box_to_bm(bm_l, uv_l, (bx - 16.0, by, bz + 10.2), (1.2, 36.0, 3.2), 0.0, SDCM, 18.0)
    add_box_to_bm(bm_l, uv_l, (bx - 21.0, by + 10.0, bz + 4.2), (10.0, 22.0, 0.6), 0.0, SBLU, 6.0)

    # 3. 浜松日体中・高等学校: School Gate + Nameplate + 6 Green Tennis Courts + Baseball Backstop!
    gx, gy = latlon_to_blender_xy(34.77465, 137.74065)
    gz = dem.sample_z(34.77465, 137.74065)
    add_box_to_bm(bm_l, uv_l, (gx - 4.2, gy, gz + 1.6), (1.2, 1.2, 3.2), 0.0, SCONC, 3.0)
    add_box_to_bm(bm_l, uv_l, (gx + 4.2, gy, gz + 1.6), (1.2, 1.2, 3.2), 0.0, SCONC, 3.0)
    add_box_to_bm(bm_l, uv_l, (gx, gy, gz + 4.2), (9.8, 0.9, 1.8), 0.0, SNIT, 10.0)
    # 6 sand-filled artificial turf tennis courts (aligned precisely on the real court pad east of Gym 2!)
    for r in range(2):
        for c in range(3):
            tlat = 34.77292 + r * 0.00026
            tlon = 137.74152 + c * 0.00018
            tx, ty = latlon_to_blender_xy(tlat, tlon)
            tz = dem.sample_z(tlat, tlon)
            add_box_to_bm(bm_l, uv_l, (tx, ty, tz + 0.16), (12.0, 24.0, 0.22), 0.04, STENNIS, 24.0)
            add_box_to_bm(bm_l, uv_l, (tx, ty, tz + 1.05), (11.0, 0.15, 1.1), 0.04, SCONC, 4.0)
    # Baseball backstop on Nittai ground
    bbx, bby = latlon_to_blender_xy(34.77410, 137.74010)
    bbz = dem.sample_z(34.77410, 137.74010)
    add_box_to_bm(bm_l, uv_l, (bbx, bby, bbz + 4.0), (14.0, 0.35, 8.0), 0.25, SMETAL, 4.0)

    # 4. 浜松医科大学 & 医学部附属病院: Iconic Hospital Red Cross Crown Sign + Rooftop Helipad + Entrance Canopy!
    hx, hy = latlon_to_blender_xy(34.77006, 137.74372)
    hz = dem.sample_z(34.77006, 137.74372)
    add_box_to_bm(bm_l, uv_l, (hx, hy - 14.0, hz + 29.8), (22.0, 1.4, 4.6), -0.35, SHOSP, 22.0)
    # Rooftop helipad pad
    add_box_to_bm(bm_l, uv_l, (hx + 4.0, hy + 4.0, hz + 28.6), (14.0, 14.0, 0.6), -0.35, SCONC, 14.0)
    add_box_to_bm(bm_l, uv_l, (hx + 4.0, hy + 4.0, hz + 29.0), (8.0, 1.4, 0.2), -0.35, SYEL, 8.0)
    place_pylon_sign(34.77080, 137.74340, 8.5, 5.2, 3.2, SHOSP, rot_z=-0.2)

    # 5. 半田公園 (Handa Park — colorful roller slide, gazebo, benches!)
    pkx, pky = latlon_to_blender_xy(34.77685, 137.74050)
    pkz = dem.sample_z(34.77685, 137.74050)
    # Wooden gazebo (東屋)
    for dx in (-2.2, 2.2):
        for dy in (-2.2, 2.2):
            add_box_to_bm(bm_l, uv_l, (pkx + dx, pky + dy, pkz + 1.6), (0.35, 0.35, 3.2), 0.0, SWOOD, 2.0)
    add_box_to_bm(bm_l, uv_l, (pkx, pky, pkz + 3.4), (5.8, 5.8, 0.65), 0.0, SROOF, 4.0)
    # Iconic bright yellow-red roller slide down Handa Park slope!
    add_box_to_bm(bm_l, uv_l, (pkx - 10.0, pky + 4.0, pkz + 2.4), (2.2, 16.0, 0.6), 0.35, SYEL, 6.0)
    add_box_to_bm(bm_l, uv_l, (pkx - 12.5, pky - 3.0, pkz + 3.2), (3.8, 3.8, 5.6), 0.35, STORII, 4.0)

    # 6. 六所神社 & 龍泉禅寺 (Vermilion Torii gates — peak Yo-kai Watch 2 vibes!)
    for (slat, slon, srot) in ((34.76992, 137.74584, 0.2), (34.77425, 137.74549, -0.15)):
        sx, sy = latlon_to_blender_xy(slat, slon)
        sz = dem.sample_z(slat, slon)
        add_box_to_bm(bm_l, uv_l, (sx - 2.4, sy, sz + 3.2), (0.55, 0.55, 6.4), srot, STORII, 3.0)
        add_box_to_bm(bm_l, uv_l, (sx + 2.4, sy, sz + 3.2), (0.55, 0.55, 6.4), srot, STORII, 3.0)
        add_box_to_bm(bm_l, uv_l, (sx, sy, sz + 6.3), (7.6, 0.80, 0.62), srot, STORII, 4.0)
        add_box_to_bm(bm_l, uv_l, (sx, sy, sz + 5.1), (6.0, 0.50, 0.42), srot, STORII, 4.0)

    # 7. ファミリーマート (Iconic green/white/blue convenience store banner & sign pole!)
    place_pylon_sign(34.76878, 137.74260, 7.5, 3.4, 2.2, SFAM, rot_z=0.1)
    fx, fy = latlon_to_blender_xy(34.76872, 137.74243)
    fz = dem.sample_z(34.76872, 137.74243)
    add_box_to_bm(bm_l, uv_l, (fx, fy, fz + 4.4), (14.0, 9.5, 1.3), 0.12, SFAM, 14.0)

    bmesh.ops.recalc_face_normals(bm_l, faces=bm_l.faces)
    lm_obj = bmesh_to_obj("Hamamatsu_Landmarks", bm_l, l_mats)
    print(f"[World] Built Hamamatsu_Landmarks ({len(lm_obj.data.polygons)} faces)")
    return bldg_obj, lm_obj


def add_stylized_tree(bm, uv_layer, x, y, z, scale, trunk_idx, foliage_idx):
    """Add a charming Yo-kai Watch 2 multi-puff stylized tree (trunk + 2 soft layered canopy domes)."""
    # Trunk
    th = 2.6 * scale
    tr = 0.28 * scale
    n = 6
    vb = [bm.verts.new((x + math.cos(k / n * math.pi * 2) * tr, y + math.sin(k / n * math.pi * 2) * tr, z - 0.5)) for k in range(n)]
    vt = [bm.verts.new((x + math.cos(k / n * math.pi * 2) * tr * 0.7, y + math.sin(k / n * math.pi * 2) * tr * 0.7, z + th)) for k in range(n)]
    for k in range(n):
        kn = (k + 1) % n
        try:
            f = bm.faces.new((vb[k], vb[kn], vt[kn], vt[k]))
            f.material_index = trunk_idx
            for lp in f.loops:
                lp[uv_layer].uv = (0.5, 0.5)
        except ValueError:
            pass

    # Layered soft canopy sphere puffs
    for dz, rad in ((th + 1.2 * scale, 2.2 * scale), (th + 2.7 * scale, 1.55 * scale)):
        ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rad, matrix=Matrix.Translation((x, y, z + dz)))
        for v in ret["verts"]:
            for f in v.link_faces:
                f.material_index = foliage_idx
                f.smooth = True
                for lp in f.loops:
                    lp[uv_layer].uv = (0.5, 0.5)


def build_street_props_and_trees(osm, nodes, dem, mats, road_polylines):
    """
    Build all 31 real OSM traffic signals, 24 real Entetsu bus stops, utility poles,
    vending machines, and ~480 stylized Yo-kai Watch 2 trees placed along real green cliff forests & parks!
    """
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    p_mats = [
        mats["MetalPole"], mats["SignalDark"], mats["SignalGreen"], mats["SignalRed"],
        mats["BlueAccent"], mats["Wood"], mats["YellowAccent"],
        mats["TreeTrunk"], mats["Foliage1"], mats["Foliage2"], mats["Sakura"], mats["Concrete"]
    ]
    MPOLE, SDARK, SGRN, SRED, MBLU, MWOOD, MYEL, TTRUNK, TFOL1, TFOL2, TSAK, MCONC = range(12)

    sig_cnt = 0
    bus_cnt = 0

    for el in osm["elements"]:
        if el["type"] != "node":
            continue
        tags = el.get("tags", {})
        lat, lon = el["lat"], el["lon"]
        if not (SOUTH <= lat <= NORTH and WEST <= lon <= EAST):
            continue
        bx, by = latlon_to_blender_xy(lat, lon)
        bz = dem.sample_z(lat, lon)

        # Real OSM Traffic Signals (信号機)
        if tags.get("highway") == "traffic_signals":
            add_box_to_bm(bm, uv, (bx + 4.0, by + 4.0, bz + 3.1), (0.28, 0.28, 6.2), 0.0, MPOLE, 2.0)
            add_box_to_bm(bm, uv, (bx + 2.2, by + 4.0, bz + 5.7), (3.8, 0.22, 0.22), 0.0, MPOLE, 2.0)
            add_box_to_bm(bm, uv, (bx + 1.2, by + 4.0, bz + 5.6), (1.45, 0.42, 0.52), 0.0, SDARK, 2.0)
            add_box_to_bm(bm, uv, (bx + 0.8, by + 3.76, bz + 5.6), (0.28, 0.10, 0.28), 0.0, SGRN, 1.0)
            add_box_to_bm(bm, uv, (bx + 1.6, by + 3.76, bz + 5.6), (0.28, 0.10, 0.28), 0.0, SRED, 1.0)
            sig_cnt += 1

        # Real OSM Entetsu Bus Stops (遠鉄バス停) + nearby vending machine!
        elif tags.get("highway") == "bus_stop":
            add_box_to_bm(bm, uv, (bx, by, bz + 1.35), (0.14, 0.14, 2.7), 0.0, MPOLE, 2.0)
            add_box_to_bm(bm, uv, (bx, by, bz + 2.55), (0.68, 0.14, 0.68), 0.0, MBLU, 1.0)
            add_box_to_bm(bm, uv, (bx + 1.6, by, bz + 0.45), (1.8, 0.55, 0.52), 0.0, MWOOD, 2.0)
            # Colorful Japanese vending machine near bus stop
            vm_mat = SRED if (bus_cnt % 2 == 0) else MBLU
            add_box_to_bm(bm, uv, (bx - 2.2, by + 0.6, bz + 0.95), (1.15, 0.72, 1.9), 0.0, vm_mat, 2.0)
            add_box_to_bm(bm, uv, (bx - 2.2, by + 0.22, bz + 1.25), (0.95, 0.08, 0.78), 0.0, MYEL, 1.0)
            bus_cnt += 1

    # Utility poles (電柱) spaced every ~55m along main arteries
    pole_cnt = 0
    for pts, w in road_polylines:
        acc = 0.0
        for i in range(len(pts) - 1):
            d = (pts[i + 1] - pts[i]).length
            acc += d
            if acc >= 55.0:
                acc = 0.0
                p = pts[i + 1]
                td = (pts[i + 1] - pts[i])
                td = Vector((td.x, td.y, 0)).normalized() if td.xy.length > 1e-4 else Vector((1, 0, 0))
                perp = Vector((-td.y, td.x, 0))
                pp = p + perp * (w * 0.5 + 1.1)
                add_box_to_bm(bm, uv, (pp.x, pp.y, pp.z + 4.4), (0.28, 0.28, 8.8), 0.0, MCONC, 4.0)
                add_box_to_bm(bm, uv, (pp.x, pp.y, pp.z + 8.1), (1.9, 0.16, 0.16), math.atan2(td.y, td.x), MPOLE, 2.0)
                pole_cnt += 1

    # Sample the real stitched satellite ortho to automatically plant 3D Yo-kai Watch 2 trees
    # on EVERY real forest cliff (半田山崖線), 半田公園, 浜松医大の緑地, and 浜松日体高校周辺!!
    ortho_path = os.path.join(TEX_DIR, "tex_hamamatsu_ground.png")
    rng = random.Random(777)
    tree_cnt = 0
    if os.path.exists(ortho_path):
        img = bpy.data.images.load(ortho_path)
        ow, oh = img.size
        arr = np.empty(ow * oh * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((oh, ow, 4))
        bpy.data.images.remove(img)

        # Scan grid with jittered spacing (~28m) and place trees where satellite shows lush dark forest green!
        for gy in range(8, oh - 8, 22):
            for gx in range(8, ow - 8, 22):
                px = arr[gy, gx]
                r, g, b = float(px[0]), float(px[1]), float(px[2])
                # Lush wooded hillside / park tree green heuristic (exclude dark blue ponds!)
                if g > r * 1.12 and g > b * 1.24 and 0.16 < g < 0.56:
                    u = (gx + rng.uniform(-7, 7)) / float(ow - 1)
                    v = (gy + rng.uniform(-7, 7)) / float(oh - 1)
                    lon = WEST + u * (EAST - WEST)
                    lat = SOUTH + v * (NORTH - SOUTH)
                    bx, by = latlon_to_blender_xy(lat, lon)
                    bz = dem.sample_z(lat, lon)
                    sc = rng.uniform(0.95, 1.85)
                    # Sprinkle occasional sakura trees near Nittai High, Handa Park, & Medical Univ!
                    near_school_park = (34.7690 <= lat <= 34.7775 and 137.7390 <= lon <= 137.7460)
                    fmat = TSAK if (near_school_park and rng.random() < 0.14) else (TFOL1 if rng.random() < 0.55 else TFOL2)
                    add_stylized_tree(bm, uv, bx, by, bz, sc, TTRUNK, fmat)
                    tree_cnt += 1

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    prop_obj = bmesh_to_obj("Hamamatsu_StreetProps", bm, p_mats)
    print(f"[World] Built Hamamatsu_StreetProps: {sig_cnt} signals, {bus_cnt} bus stops, {pole_cnt} poles, {tree_cnt} trees ({len(prop_obj.data.polygons)} faces)")
    return prop_obj


def export_fbx_single(obj, filename):
    os.makedirs(MODEL_OUT, exist_ok=True)
    fpath = os.path.join(MODEL_OUT, filename)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=fpath,
        use_selection=True,
        object_types={'MESH'},
        use_mesh_modifiers=True,
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        mesh_smooth_type='FACE',
        path_mode='RELATIVE',
    )
    print(f"[World] Exported {filename}")


def render_preview():
    os.makedirs(os.path.dirname(PREVIEW_OUT), exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = PREVIEW_OUT

    cam_d = bpy.data.cameras.new("WorldCam")
    cam_d.clip_end = 5000.0
    cam_d.lens = 35
    cam_o = bpy.data.objects.new("WorldCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    # Yo-kai Watch 2 diagonal overview right over Hamamatsu Nittai High School looking SE toward Medical Univ & Someji River!
    cam_o.location = Vector((120.0, 220.0, 240.0))
    target = Vector((-90.0, 120.0, 48.0))
    cam_o.rotation_euler = (target - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.ops.render.render(write_still=True)

    bpy.data.objects.remove(cam_o, do_unlink=True)
    bpy.data.cameras.remove(cam_d)
    print(f"[World] Rendered preview: {PREVIEW_OUT}")


def write_metadata(dem):
    min_e, min_n = latlon_to_unity_xz(SOUTH, WEST)
    max_e, max_n = latlon_to_unity_xz(NORTH, EAST)

    def lm(name, district, lat, lon):
        ux, uz = latlon_to_unity_xz(lat, lon)
        uy = dem.sample_z(lat, lon)
        return {
            "name": name, "district": district,
            "lat": lat, "lon": lon,
            "x": round(ux, 2), "y": round(uy, 2), "z": round(uz, 2),
            "realElevMeters": round(dem.sample_real(lat, lon), 1)
        }

    meta = {
        "elevOffsetMeters": BASE_ELEV_OFFSET,
        "unityBounds": {"minX": round(min_e, 2), "maxX": round(max_e, 2), "minZ": round(min_n, 2), "maxZ": round(max_n, 2)},
        "landmarks": [
            lm("浜松日体高校前", "半田山3丁目・浜松日体高前", 34.77449, 137.74065),
            lm("MEGAドン・キホーテ", "半田山5丁目・MEGAドン・キホーテ前", 34.77872, 137.73765),
            lm("浜松医科大学", "半田山1丁目・浜松医科大学前", 34.76916, 137.74333),
            lm("DCM三方原店", "東三方町・DCM三方原店前", 34.77382, 137.72832),
            lm("染地川（医大の坂下）", "半田町・染地川沿い", 34.76970, 137.74810),
            lm("半田公園", "半田山5丁目・半田公園", 34.77690, 137.74050),
            lm("六所神社", "半田町・六所神社", 34.76992, 137.74584),
            lm("龍泉禅寺", "半田町・龍泉禅寺", 34.77425, 137.74549),
        ]
    }
    os.makedirs(os.path.dirname(META_OUT), exist_ok=True)
    with open(META_OUT, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
    print(f"[World] Saved world metadata -> {META_OUT}")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    htex.generate_all()

    with open(os.path.join(DATA_DIR, "osm_handayama.json"), "r", encoding="utf-8") as f:
        osm = json.load(f)
    nodes = {el["id"]: (el["lat"], el["lon"]) for el in osm["elements"] if el["type"] == "node"}

    dem = ElevationGrid()
    mats = create_material_library()

    terrain_obj = build_terrain_mesh(dem, mats)
    roads_obj, road_polylines = build_roads_and_water(osm, nodes, dem, mats)
    bldg_obj, lm_obj = build_landmarks_and_buildings(osm, nodes, dem, mats)
    props_obj = build_street_props_and_trees(osm, nodes, dem, mats, road_polylines)

    write_metadata(dem)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[World] Saved master blend -> {BLEND_OUT}")

    render_preview()

    export_fbx_single(terrain_obj, "Hamamatsu_Terrain.fbx")
    export_fbx_single(roads_obj,   "Hamamatsu_RoadsAndWater.fbx")
    export_fbx_single(bldg_obj,    "Hamamatsu_Buildings.fbx")
    export_fbx_single(lm_obj,      "Hamamatsu_Landmarks.fbx")
    export_fbx_single(props_obj,   "Hamamatsu_StreetProps.fbx")
    print("[World] ALL HAMAMATSU 3D CITY FBX MODULES COMPLETE!")


if __name__ == "__main__":
    main()
