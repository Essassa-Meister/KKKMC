import os
import json
import math
import numpy as np
import bpy

DATA_DIR = r"C:\Users\k0629\KKKMC\BlenderAssets\HamamatsuRPG\data"
TEX_OUT = r"C:\Users\k0629\KKKMC\Assets\Prefub\HamamatsuRPG\Models\Textures"

# Shared projection parameters (1 Unity unit = 1 real meter, origin = 浜松日体高前)
SOUTH, NORTH = 34.7672, 34.7810
WEST,  EAST  = 137.7258, 137.7525
ORIGIN_LAT = 34.77465
ORIGIN_LON = 137.74000
METERS_PER_DEG_LAT = 110940.0
METERS_PER_DEG_LON = 111320.0 * math.cos(math.radians(ORIGIN_LAT))


def latlon_to_local(lat, lon):
    """Returns (x_east_meters, y_north_meters) in Blender XY (which maps cleanly to Unity XZ)."""
    x = (lon - ORIGIN_LON) * METERS_PER_DEG_LON
    y = (lat - ORIGIN_LAT) * METERS_PER_DEG_LAT
    return x, y


def save_rgba(arr, path):
    h, w, _ = arr.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=True)
    img.pixels.foreach_set(np.clip(arr, 0.0, 1.0).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def build_ground_and_minimap_textures():
    """
    Stitch GSI 24-tile seamless aerial photo, crop exactly to our [SOUTH..NORTH, WEST..EAST] bbox,
    stylize into warm sunlit Yo-kai Watch 2 palette, and save both 2048x1366 ground texture and 1024x683 minimap!
    """
    with open(os.path.join(DATA_DIR, "gsi_ortho", "tiles_meta.json"), "r", encoding="utf-8") as f:
        meta = json.load(f)

    x_min, x_max = meta["x_min"], meta["x_max"]
    y_min, y_max = meta["y_min"], meta["y_max"]
    nx = x_max - x_min + 1
    ny = y_max - y_min + 1

    # Full stitched tile lat/lon bounds
    # Find global tile bounds from tile list
    g_south = min(t["bounds"][0] for t in meta["tiles"])
    g_west  = min(t["bounds"][1] for t in meta["tiles"])
    g_north = max(t["bounds"][2] for t in meta["tiles"])
    g_east  = max(t["bounds"][3] for t in meta["tiles"])

    full_h = ny * 256
    full_w = nx * 256
    canvas = np.zeros((full_h, full_w, 4), dtype=np.float32)

    for t in meta["tiles"]:
        if not t["ok"]:
            continue
        fpath = os.path.join(DATA_DIR, "gsi_ortho", t["file"])
        img = bpy.data.images.load(fpath)
        arr = np.empty(256 * 256 * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((256, 256, 4))
        ix = t["tx"] - x_min
        iy = y_max - t["ty"]  # row 0 = south
        canvas[iy * 256:(iy + 1) * 256, ix * 256:(ix + 1) * 256] = arr
        bpy.data.images.remove(img)

    # Resample accurately onto exact [SOUTH..NORTH, WEST..EAST] grid
    out_w, out_h = 2048, 1366
    u_grid = np.linspace(WEST, EAST, out_w, dtype=np.float32)
    v_grid = np.linspace(SOUTH, NORTH, out_h, dtype=np.float32)
    px = np.clip((u_grid - g_west) / (g_east - g_west) * (full_w - 1), 0, full_w - 1.001)
    py = np.clip((v_grid - g_south) / (g_north - g_south) * (full_h - 1), 0, full_h - 1.001)

    ix0 = px.astype(np.int32)
    iy0 = py.astype(np.int32)
    fx = (px - ix0)[None, :, None]
    fy = (py - iy0)[:, None, None]

    c00 = canvas[iy0[:, None], ix0[None, :]]
    c10 = canvas[iy0[:, None], ix0[None, :] + 1]
    c01 = canvas[iy0[:, None] + 1, ix0[None, :]]
    c11 = canvas[iy0[:, None] + 1, ix0[None, :] + 1]
    cropped = (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy

    # Warm, cheerful, clean Yo-kai Watch 2 daylight stylization!
    rgb = cropped[..., :3].copy()
    luma = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    # Boost saturation gently + warm sunlit lift + subtle bright greens
    sat_boost = 1.28
    rgb = luma[..., None] + (rgb - luma[..., None]) * sat_boost
    rgb[..., 0] = np.clip(rgb[..., 0] * 1.06 + 0.03, 0.0, 1.0)
    rgb[..., 1] = np.clip(rgb[..., 1] * 1.09 + 0.035, 0.0, 1.0)
    rgb[..., 2] = np.clip(rgb[..., 2] * 0.98 + 0.02, 0.0, 1.0)
    # Soft gamma lift so shadows aren't muddy dark
    rgb = np.power(np.clip(rgb, 0.0, 1.0), 0.88)

    ground = np.ones((out_h, out_w, 4), dtype=np.float32)
    ground[..., :3] = rgb
    save_rgba(ground, os.path.join(TEX_OUT, "tex_hamamatsu_ground.png"))

    # Crisp slightly brighter 1024x683 minimap texture
    mini = ground[::2, ::2].copy()
    mini[..., :3] = np.clip(mini[..., :3] * 1.08 + 0.04, 0.0, 1.0)
    save_rgba(mini, os.path.join(TEX_OUT, "tex_hamamatsu_minimap.png"))
    print(f"[HamamatsuTex] Saved stylized satellite ground ({out_w}x{out_h}) & minimap")


def make_building_facade(path, wall_rgb, window_rgb, frame_rgb, cols=4, rows=2, balcony=False, shop_ground=False):
    """512x512 crisp Yo-kai Watch 2 style Japanese architectural facade texture."""
    size = 512
    y_i, x_i = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_i / (size - 1.0)
    v = y_i / (size - 1.0)

    img = np.ones((size, size, 4), dtype=np.float32)
    # Warm textured stucco / tile wall with subtle floor lines
    tile_x = np.sin(u * 120.0) * 0.012
    tile_y = np.sin(v * 160.0) * 0.012
    ao_bot = smoothstep(0.0, 0.14, v) * 0.10 + 0.90
    for c in range(3):
        img[..., c] = wall_rgb[c] * (ao_bot + tile_x + tile_y)

    # Repeating floor windows
    fu = (u * cols) % 1.0
    fv = (v * rows) % 1.0
    floor_idx = np.floor(v * rows)

    in_frame = (fu > 0.16) & (fu < 0.84) & (fv > 0.24) & (fv < 0.82)
    in_glass = (fu > 0.21) & (fu < 0.79) & (fv > 0.29) & (fv < 0.77)
    in_mullion = (np.abs(fu - 0.50) < 0.025) | (np.abs(fv - 0.53) < 0.020)

    # Glass sky gradient + sunlit diagonal glint
    glass_grad = smoothstep(0.28, 0.78, fv)
    glint = smoothstep(0.08, 0.0, np.abs((fu - 0.35) + (fv - 0.55) * 0.8)) * 0.35
    glass_col = np.zeros_like(img[..., :3])
    for c in range(3):
        glass_col[..., c] = window_rgb[c] * (0.72 + 0.38 * glass_grad) + glint

    img[in_frame, :3] = frame_rgb
    img[in_glass, :3] = glass_col[in_glass]
    img[in_glass & in_mullion, :3] = frame_rgb

    if balcony:
        # Japanese mansion horizontal balcony ledge + railing strip per floor
        in_ledge = (fv < 0.22) & (fv > 0.02)
        in_rail = (fv > 0.18) & (fv < 0.24)
        img[in_ledge, :3] = np.array(wall_rgb) * 0.86
        img[in_rail, :3] = np.array(frame_rgb) * 0.90

    if shop_ground:
        # Ground floor storefront window & colorful awning
        g_win = (v < (0.72 / rows)) & (v > (0.08 / rows)) & (fu > 0.08) & (fu < 0.92)
        g_awn = (v >= (0.72 / rows)) & (v < (0.94 / rows))
        img[g_win, :3] = glass_col[g_win] * 1.05
        stripe = ((np.floor(u * 20.0) % 2) == 0)
        img[g_awn & stripe, :3] = np.array([0.86, 0.26, 0.20])
        img[g_awn & (~stripe), :3] = np.array([0.96, 0.94, 0.88])

    save_rgba(img, path)


def make_roof_texture(path, base_rgb):
    """512x512 Japanese kawara / slate shingle roof texture."""
    size = 512
    y_i, x_i = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_i / (size - 1.0)
    v = y_i / (size - 1.0)
    wave_u = np.sin(u * math.pi * 24.0) * 0.07
    step_v = ((v * 18.0) % 1.0)
    shingle = 0.84 + 0.18 * smoothstep(0.0, 0.18, step_v) + wave_u
    img = np.ones((size, size, 4), dtype=np.float32)
    for c in range(3):
        img[..., c] = base_rgb[c] * shingle
    save_rgba(img, path)


def make_road_texture(path):
    """512x512 crisp Japanese asphalt road with white edge lines and dashed yellow/white center line."""
    size = 512
    y_i, x_i = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_i / (size - 1.0)
    v = y_i / (size - 1.0)

    noise = (np.sin(u * 310.0) * np.cos(v * 290.0) + np.sin((u + v) * 430.0)) * 0.015
    asphalt = np.array([0.27, 0.285, 0.31], dtype=np.float32)
    sidewalk = np.array([0.66, 0.65, 0.62], dtype=np.float32)

    img = np.ones((size, size, 4), dtype=np.float32)
    for c in range(3):
        img[..., c] = asphalt[c] + noise

    # Sidewalk strips on outer 14%
    in_sw = (u < 0.14) | (u > 0.86)
    sw_tile = np.sin(v * 80.0) * 0.018
    for c in range(3):
        img[in_sw, c] = sidewalk[c] + sw_tile[in_sw]

    # Curb line
    curb = ((u >= 0.135) & (u < 0.155)) | ((u > 0.845) & (u <= 0.865))
    img[curb, :3] = np.array([0.78, 0.77, 0.74])

    # White road shoulder lines
    edge_line = ((u > 0.175) & (u < 0.200)) | ((u > 0.800) & (u < 0.825))
    img[edge_line, :3] = np.array([0.95, 0.95, 0.93])

    # Dashed center line
    dash = ((v * 4.0) % 1.0) < 0.55
    center_line = (np.abs(u - 0.50) < 0.016) & dash
    img[center_line, :3] = np.array([0.96, 0.82, 0.26])

    save_rgba(img, path)


def make_sign_texture(path, bg_rgb, stripe_rgb, accent_rgb, style="donki"):
    """512x256 stylized Japanese commercial signage band (MEGA Donki / DCM / Nittai / Hospital / Famima)."""
    w, h = 512, 256
    y_i, x_i = np.mgrid[0:h, 0:w].astype(np.float32)
    u = x_i / (w - 1.0)
    v = y_i / (h - 1.0)
    img = np.ones((h, w, 4), dtype=np.float32)
    img[..., :3] = bg_rgb

    if style == "donki":
        # Bold yellow-black-blue MEGA Don Quijote iconic color bands!
        img[v < 0.22, :3] = np.array([0.08, 0.08, 0.10])
        img[v > 0.82, :3] = np.array([0.10, 0.34, 0.76])
        # Bold geometric emblem blocks representing MEGA signage
        block = (v > 0.32) & (v < 0.74) & (u > 0.08) & (u < 0.92)
        sub = ((np.floor(u * 14.0) % 2) == 0)
        img[block & sub, :3] = np.array([0.10, 0.10, 0.12])
        img[(v > 0.36) & (v < 0.70) & (u > 0.10) & (u < 0.28), :3] = np.array([0.90, 0.16, 0.14])
    elif style == "dcm":
        # Iconic DCM crisp deep-blue & fresh-green home center fascia!
        img[v < 0.26, :3] = np.array([0.10, 0.56, 0.30])
        img[v > 0.76, :3] = np.array([0.08, 0.24, 0.52])
        # Crisp white center badge
        badge = (v > 0.30) & (v < 0.72) & (u > 0.34) & (u < 0.66)
        img[badge, :3] = np.array([0.96, 0.97, 0.98])
        inner = (v > 0.38) & (v < 0.64) & (u > 0.38) & (u < 0.62)
        img[inner, :3] = np.array([0.08, 0.26, 0.56])
    elif style == "hospital":
        # Clean white/teal medical center + iconic Red Cross emblem
        img[v < 0.18, :3] = np.array([0.16, 0.52, 0.62])
        cx, cy = 0.5, 0.55
        cross_v = (np.abs(u - cx) < 0.045) & (np.abs(v - cy) < 0.24)
        cross_h = (np.abs(u - cx) < 0.12) & (np.abs(v - cy) < 0.085)
        img[cross_v | cross_h, :3] = np.array([0.86, 0.14, 0.16])
    elif style == "famima":
        # Iconic FamilyMart bright green / white / blue triple stripe!
        img[v > 0.66, :3] = np.array([0.00, 0.62, 0.30])
        img[(v >= 0.34) & (v <= 0.66), :3] = np.array([0.97, 0.98, 0.99])
        img[v < 0.34, :3] = np.array([0.00, 0.46, 0.78])
    elif style == "nittai":
        # Crisp navy & gold academic crest banner for Hamamatsu Nittai High School
        img[v < 0.16, :3] = np.array([0.78, 0.62, 0.22])
        img[v > 0.84, :3] = np.array([0.78, 0.62, 0.22])
        emblem = np.sqrt(((u - 0.5) * 2.0) ** 2 + ((v - 0.5) * 1.4) ** 2) < 0.32
        img[emblem, :3] = np.array([0.96, 0.94, 0.88])

    save_rgba(img, path)


def make_tennis_court_texture(path):
    """512x512 Japanese sand-filled artificial turf tennis court (green court + white court lines)."""
    size = 512
    y_i, x_i = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_i / (size - 1.0)
    v = y_i / (size - 1.0)

    img = np.ones((size, size, 4), dtype=np.float32)
    # Outer green apron + brighter playing court
    img[..., :3] = np.array([0.16, 0.46, 0.28])
    in_court = (u > 0.14) & (u < 0.86) & (v > 0.10) & (v < 0.90)
    img[in_court, :3] = np.array([0.20, 0.56, 0.36])

    # Crisp white court boundary, service boxes, center line
    lw = 0.012
    line = (
        ((np.abs(u - 0.14) < lw) | (np.abs(u - 0.86) < lw) | (np.abs(u - 0.24) < lw) | (np.abs(u - 0.76) < lw)) & (v >= 0.10) & (v <= 0.90)
    ) | (
        ((np.abs(v - 0.10) < lw) | (np.abs(v - 0.90) < lw) | (np.abs(v - 0.50) < lw)) & (u >= 0.14) & (u <= 0.86)
    ) | (
        ((np.abs(v - 0.28) < lw) | (np.abs(v - 0.72) < lw)) & (u >= 0.24) & (u <= 0.76)
    ) | (
        (np.abs(u - 0.50) < lw) & (v >= 0.28) & (v <= 0.72)
    )
    img[line, :3] = np.array([0.96, 0.97, 0.96])
    save_rgba(img, path)


def generate_all():
    os.makedirs(TEX_OUT, exist_ok=True)
    build_ground_and_minimap_textures()

    # Architectural facades
    make_building_facade(os.path.join(TEX_OUT, "tex_house_cream.png"), (0.93, 0.89, 0.80), (0.48, 0.68, 0.82), (0.28, 0.26, 0.25), cols=3, rows=2)
    make_building_facade(os.path.join(TEX_OUT, "tex_house_peach.png"), (0.92, 0.84, 0.75), (0.46, 0.66, 0.80), (0.32, 0.26, 0.22), cols=3, rows=2)
    make_building_facade(os.path.join(TEX_OUT, "tex_house_gray.png"),  (0.84, 0.85, 0.87), (0.44, 0.64, 0.78), (0.22, 0.24, 0.28), cols=3, rows=2)
    make_building_facade(os.path.join(TEX_OUT, "tex_apt_facade.png"),  (0.88, 0.83, 0.76), (0.44, 0.64, 0.80), (0.34, 0.30, 0.28), cols=5, rows=4, balcony=True)
    make_building_facade(os.path.join(TEX_OUT, "tex_shop_facade.png"), (0.92, 0.91, 0.88), (0.50, 0.72, 0.86), (0.24, 0.26, 0.30), cols=4, rows=2, shop_ground=True)
    make_building_facade(os.path.join(TEX_OUT, "tex_school_facade.png"), (0.94, 0.91, 0.84), (0.42, 0.66, 0.84), (0.56, 0.44, 0.32), cols=6, rows=4)
    make_building_facade(os.path.join(TEX_OUT, "tex_hospital_facade.png"), (0.94, 0.95, 0.96), (0.38, 0.64, 0.82), (0.52, 0.58, 0.64), cols=7, rows=6)

    # Japanese roof tiles
    make_roof_texture(os.path.join(TEX_OUT, "tex_roof_charcoal.png"), (0.24, 0.26, 0.30))
    make_roof_texture(os.path.join(TEX_OUT, "tex_roof_brown.png"),    (0.46, 0.30, 0.22))
    make_roof_texture(os.path.join(TEX_OUT, "tex_roof_slate.png"),    (0.24, 0.34, 0.44))
    make_roof_texture(os.path.join(TEX_OUT, "tex_roof_terracotta.png"), (0.62, 0.34, 0.24))

    # Roads, tennis court, signage
    make_road_texture(os.path.join(TEX_OUT, "tex_road_asphalt.png"))
    make_tennis_court_texture(os.path.join(TEX_OUT, "tex_tennis_court.png"))
    make_sign_texture(os.path.join(TEX_OUT, "tex_sign_donki.png"), (0.96, 0.82, 0.12), (0.08, 0.08, 0.10), (0.10, 0.34, 0.76), "donki")
    make_sign_texture(os.path.join(TEX_OUT, "tex_sign_dcm.png"),   (0.10, 0.28, 0.58), (0.10, 0.56, 0.30), (0.96, 0.97, 0.98), "dcm")
    make_sign_texture(os.path.join(TEX_OUT, "tex_sign_hospital.png"), (0.95, 0.97, 0.98), (0.16, 0.52, 0.62), (0.86, 0.14, 0.16), "hospital")
    make_sign_texture(os.path.join(TEX_OUT, "tex_sign_famima.png"), (0.97, 0.98, 0.99), (0.00, 0.62, 0.30), (0.00, 0.46, 0.78), "famima")
    make_sign_texture(os.path.join(TEX_OUT, "tex_sign_nittai.png"), (0.12, 0.22, 0.42), (0.78, 0.62, 0.22), (0.96, 0.94, 0.88), "nittai")
    print(f"[HamamatsuTex] Generated all Yo-kai Watch 2 stylized Hamamatsu textures in {TEX_OUT}")


if __name__ == "__main__":
    generate_all()
