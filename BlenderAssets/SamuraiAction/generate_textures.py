import os
import math
import numpy as np
import bpy


def save_rgba_png(arr_rgba, filepath):
    """Save HxWx4 float32 [0..1] array (row 0 = bottom, Blender image convention) as PNG."""
    h, w, _ = arr_rgba.shape
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(filepath), width=w, height=h, alpha=True)
    img.pixels.foreach_set(np.clip(arr_rgba, 0.0, 1.0).astype(np.float32).ravel())
    img.filepath_raw = filepath
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_face_texture(filepath, fierce=False):
    """1024x1024 Genshin-inspired sharp anime samurai face texture."""
    size = 1024
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)
    fx = (u - 0.5) * 2.0   # -1..1
    fy = (v - 0.5) * 2.0   # -1..1
    ax = np.abs(fx)

    # Smooth warm anime skin with soft cel cheek/jaw shading
    skin_base = np.array([0.965, 0.845, 0.745, 1.0], dtype=np.float32)
    skin_shadow = np.array([0.855, 0.680, 0.585, 1.0], dtype=np.float32)
    blush = np.array([0.945, 0.665, 0.610, 1.0], dtype=np.float32)

    img = np.zeros((size, size, 4), dtype=np.float32)
    img[:] = skin_base

    # Soft jawline & temple shading
    edge_shade = smoothstep(0.36, 0.85, ax) * 0.42
    chin_shade = smoothstep(-0.34, -0.78, fy) * 0.34
    forehead_shade = smoothstep(0.30, 0.68, fy) * 0.16
    s_mix = np.clip(edge_shade + chin_shade + forehead_shade, 0.0, 0.75)[..., None]
    img = img * (1.0 - s_mix) + skin_shadow * s_mix

    # Subtle warm blush on cheekbones
    cheek_d = np.sqrt(((ax - 0.27) / 0.16) ** 2 + ((fy + 0.07) / 0.09) ** 2)
    b_mix = (1.0 - smoothstep(0.0, 1.0, cheek_d))[..., None] * 0.18
    img = img * (1.0 - b_mix) + blush * b_mix

    # Delicate anime nose shadow (crisp side triangle + subtle tip)
    nose_side = np.exp(-((fx - 0.018) / 0.013) ** 2) * (1.0 - smoothstep(0.0, 0.11, np.abs(fy + 0.125)))
    nose_dot = np.exp(-(((fx - 0.014) / 0.010) ** 2 + ((fy + 0.175) / 0.012) ** 2))
    n_mix = np.clip(nose_side * 0.38 + nose_dot * 0.58, 0.0, 0.75)[..., None]
    nose_col = np.array([0.74, 0.54, 0.45, 1.0], dtype=np.float32)
    img = img * (1.0 - n_mix) + nose_col * n_mix

    # Clean anime mouth (confident slight set line + tiny center break + lower lip shadow)
    mouth_y = -0.345 + (fx ** 2) * 0.22 + (0.010 if not fierce else -0.008) * ax
    mouth_band = 1.0 - smoothstep(0.004, 0.0105, np.abs(fy - mouth_y))
    mouth_x = (1.0 - smoothstep(0.095, 0.135, ax)) * (1.0 - 0.35 * np.exp(-((ax) / 0.015) ** 2))
    m_mix = (mouth_band * mouth_x)[..., None] * 0.88
    mouth_col = np.array([0.36, 0.19, 0.18, 1.0], dtype=np.float32)
    img = img * (1.0 - m_mix) + mouth_col * m_mix

    lip_shadow = np.exp(-((ax / 0.055) ** 2 + ((fy + 0.385) / 0.014) ** 2))[..., None] * 0.34
    img = img * (1.0 - lip_shadow) + skin_shadow * lip_shadow

    # === SHARP ANIME EYES (Genshin / Sheet style) ===
    ex_c = 0.245
    ey_c = 0.015
    tilt = 0.16 if fierce else 0.09
    # Local eye coords
    lex = (ax - ex_c) / 0.135
    ley = (fy - ey_c - (ax - ex_c) * tilt) / 0.088

    # Almond-shaped sclera mask
    upper_curve = 0.88 - 0.52 * (lex ** 2) + 0.10 * lex
    lower_curve = -0.70 + 0.45 * (lex ** 2) - 0.08 * lex
    in_sclera = (np.abs(lex) < 1.02) & (ley < upper_curve) & (ley > lower_curve)
    sclera_aa = smoothstep(1.04, 0.94, np.abs(lex)) * smoothstep(upper_curve + 0.08, upper_curve - 0.05, ley) * smoothstep(lower_curve - 0.08, lower_curve + 0.05, ley)

    # Sclera color with soft blue-gray upper eyelid shadow
    sclera_col = np.zeros_like(img)
    sclera_col[:] = np.array([0.975, 0.970, 0.960, 1.0], dtype=np.float32)
    lid_sh = smoothstep(0.18, 0.78, ley)[..., None] * 0.26
    sclera_col = sclera_col * (1.0 - lid_sh) + np.array([0.70, 0.73, 0.82, 1.0], dtype=np.float32) * lid_sh

    # Rich detailed iris
    ix = (ax - (ex_c - 0.005)) / 0.068
    iy = (fy - (ey_c - 0.003)) / 0.072
    ir = np.sqrt(ix ** 2 + iy ** 2)
    in_iris = smoothstep(1.04, 0.92, ir)

    iris_top = np.array([0.07, 0.06, 0.09, 1.0], dtype=np.float32)
    iris_mid = np.array([0.46, 0.16, 0.13, 1.0] if fierce else [0.24, 0.22, 0.25, 1.0], dtype=np.float32)
    iris_bot = np.array([0.78, 0.34, 0.20, 1.0] if fierce else [0.56, 0.44, 0.34, 1.0], dtype=np.float32)
    ig = smoothstep(-0.65, 0.55, -iy)[..., None]
    iris_col = iris_top * (1.0 - ig) + iris_mid * ig
    glow_ring = (smoothstep(0.45, 0.78, ir) * smoothstep(0.95, 0.75, ir) * smoothstep(-0.1, -0.75, iy))[..., None]
    iris_col = iris_col * (1.0 - glow_ring * 0.85) + iris_bot * (glow_ring * 0.85)
    # Dark outer limbal ring & crisp dark pupil
    limbal = smoothstep(0.78, 0.98, ir)[..., None] * 0.65
    pupil = (1.0 - smoothstep(0.28, 0.40, ir))[..., None]
    iris_col = iris_col * (1.0 - limbal) + np.array([0.04, 0.04, 0.06, 1.0], dtype=np.float32) * limbal
    iris_col = iris_col * (1.0 - pupil) + np.array([0.03, 0.03, 0.04, 1.0], dtype=np.float32) * pupil

    # Upper eyelid cast shadow inside iris
    iris_top_sh = smoothstep(0.15, 0.55, iy)[..., None] * 0.55
    iris_col = iris_col * (1.0 - iris_top_sh) + np.array([0.04, 0.04, 0.06, 1.0], dtype=np.float32) * iris_top_sh

    # Catchlights (crisp Genshin-style twin reflections)
    hl1 = 1.0 - smoothstep(0.015, 0.024, np.sqrt((ax - (ex_c - 0.026)) ** 2 + (fy - (ey_c + 0.026)) ** 2))
    hl2 = 1.0 - smoothstep(0.008, 0.014, np.sqrt((ax - (ex_c + 0.024)) ** 2 + (fy - (ey_c - 0.022)) ** 2))
    hl = np.clip(hl1 + hl2 * 0.9, 0.0, 1.0)[..., None]

    eye_interior = sclera_col * (1.0 - in_iris[..., None]) + iris_col * in_iris[..., None]
    eye_interior = eye_interior * (1.0 - hl) + np.array([1.0, 0.99, 0.97, 1.0], dtype=np.float32) * hl

    img = img * (1.0 - sclera_aa[..., None]) + eye_interior * sclera_aa[..., None]

    # Sharp bold upper eyelash + winged corner
    lash_thick = 0.24 + 0.14 * smoothstep(-0.3, 0.9, lex)
    upper_lash = smoothstep(1.16, 1.02, np.abs(lex)) * smoothstep(upper_curve - 0.08, upper_curve + 0.04, ley) * smoothstep(upper_curve + lash_thick + 0.08, upper_curve + lash_thick - 0.04, ley)
    # Subtle crease fold line above eye
    crease = smoothstep(0.90, 0.72, np.abs(lex)) * (1.0 - smoothstep(0.02, 0.08, np.abs(ley - (upper_curve + 0.42)))) * 0.45
    # Fine lower lash
    lower_lash = smoothstep(0.84, 0.65, np.abs(lex)) * (1.0 - smoothstep(0.03, 0.10, np.abs(ley - (lower_curve - 0.04)))) * 0.65

    lash_col = np.array([0.06, 0.055, 0.07, 1.0], dtype=np.float32)
    img = img * (1.0 - upper_lash[..., None]) + lash_col * upper_lash[..., None]
    img = img * (1.0 - lower_lash[..., None]) + np.array([0.22, 0.15, 0.14, 1.0], dtype=np.float32) * lower_lash[..., None]
    img = img * (1.0 - crease[..., None]) + np.array([0.52, 0.36, 0.30, 1.0], dtype=np.float32) * crease[..., None]

    # Sharp swordfighter eyebrows
    brow_y = (0.195 if fierce else 0.215) + (ax - 0.14) * (0.30 if fierce else 0.16) - 0.45 * np.maximum(0.0, ax - 0.32) ** 2
    brow_half = 0.017 * (1.0 - 0.55 * smoothstep(0.24, 0.40, ax))
    brow_mask = smoothstep(0.095, 0.125, ax) * smoothstep(0.41, 0.37, ax) * (1.0 - smoothstep(brow_half * 0.7, brow_half * 1.3, np.abs(fy - brow_y)))
    img = img * (1.0 - brow_mask[..., None] * 0.92) + np.array([0.08, 0.075, 0.09, 1.0], dtype=np.float32) * (brow_mask[..., None] * 0.92)

    img[..., 3] = 1.0
    save_rgba_png(img, filepath)


def make_kimono_texture(filepath, primary_rgb, trim_rgb):
    """1024x1024 woven indigo/crimson kimono fabric with subtle vertical grain, hem weathering & fine linen weave."""
    size = 1024
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)

    weave = (np.sin(u * 620.0) * np.sin(v * 620.0)) * 0.025
    slub = np.sin(u * 72.0 + np.sin(v * 18.0) * 1.2) * 0.022 + np.sin(v * 95.0) * 0.015
    fold = np.sin(u * math.pi * 12.0) * 0.045
    hem_grad = smoothstep(0.28, 0.0, v) * 0.16

    shade = 0.95 + weave + slub + fold - hem_grad
    img = np.zeros((size, size, 4), dtype=np.float32)
    for ch in range(3):
        img[..., ch] = primary_rgb[ch] * shade
    # Subtle darker hem border trim
    hem_trim = smoothstep(0.035, 0.012, v)[..., None] * 0.35
    trim_arr = np.array([trim_rgb[0], trim_rgb[1], trim_rgb[2], 1.0], dtype=np.float32)
    img[..., 3] = 1.0
    img = img * (1.0 - hem_trim) + trim_arr * hem_trim
    save_rgba_png(img, filepath)


def make_hakama_texture(filepath):
    """1024x1024 cream pleated hakama cloth with soft vertical fold shading & subtle road dust at bottom hem."""
    size = 1024
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)

    base = np.array([0.895, 0.870, 0.815], dtype=np.float32)
    dust = np.array([0.66, 0.62, 0.56], dtype=np.float32)
    pleat = np.sin(u * math.pi * 16.0) * 0.055
    weave = (np.sin(u * 520.0) * np.sin(v * 520.0)) * 0.015
    hem_dust = smoothstep(0.22, 0.0, v) * (0.45 + 0.35 * np.sin(u * 29.0) * np.cos(u * 13.0 + v * 17.0))
    hem_dust = np.clip(hem_dust, 0.0, 0.42)[..., None]

    img = np.ones((size, size, 4), dtype=np.float32)
    for ch in range(3):
        img[..., ch] = base[ch] * (0.96 + pleat + weave)
    img[..., :3] = img[..., :3] * (1.0 - hem_dust) + dust * hem_dust
    save_rgba_png(img, filepath)


def make_amigasa_texture(filepath):
    """1024x1024 concentric woven bamboo/straw amigasa texture."""
    size = 1024
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)
    dx = (u - 0.5) * 2.0
    dy = (v - 0.5) * 2.0
    r = np.sqrt(dx ** 2 + dy ** 2)
    ang = np.arctan2(dy, dx)

    ring = np.sin(r * 135.0) * 0.5 + 0.5
    spoke = np.sin(ang * 44.0) * 0.5 + 0.5
    cross = np.sin(r * 135.0 + np.floor((ang + math.pi) / (2.0 * math.pi) * 44.0) * 1.5) * 0.5 + 0.5
    rim = smoothstep(0.86, 0.96, r)
    center_cap = 1.0 - smoothstep(0.05, 0.13, r)

    light = np.array([0.83, 0.72, 0.49], dtype=np.float32)
    mid = np.array([0.66, 0.54, 0.34], dtype=np.float32)
    dark = np.array([0.34, 0.26, 0.15], dtype=np.float32)

    img = np.ones((size, size, 4), dtype=np.float32)
    mix1 = (ring * 0.55 + cross * 0.45)[..., None]
    c = mid * (1.0 - mix1) + light * mix1
    c = c * (0.86 + 0.14 * spoke[..., None])
    c = c * (1.0 - rim[..., None] * 0.75) + dark * (rim[..., None] * 0.75)
    c = c * (1.0 - center_cap[..., None] * 0.45) + dark * (center_cap[..., None] * 0.45)
    img[..., :3] = c
    save_rgba_png(img, filepath)


def make_bandage_texture(filepath):
    """512x512 wrapped cloth forearm/ankle bandage with diagonal overlap ridges."""
    size = 512
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)

    diag = (v * 9.0 + u * 1.0) % 1.0
    seam = smoothstep(0.0, 0.08, diag) * smoothstep(1.0, 0.88, diag)
    grain = np.sin(u * 260.0) * np.sin(v * 260.0) * 0.018
    base = np.array([0.90, 0.87, 0.80], dtype=np.float32)
    img = np.ones((size, size, 4), dtype=np.float32)
    for ch in range(3):
        img[..., ch] = base[ch] * (0.78 + 0.22 * seam + grain)
    save_rgba_png(img, filepath)


def make_katana_blade_texture(filepath):
    """512x512 polished steel blade with wavy hamon temper line."""
    size = 512
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)   # across cross-section (0.5 = sharp edge)
    v = y_idx / (size - 1.0)   # along length

    hamon_wave = 0.50 + 0.06 * np.sin(v * 42.0) + 0.025 * np.sin(v * 110.0)
    edge_zone = 1.0 - smoothstep(0.06, 0.14, np.abs(u - hamon_wave))
    spine_col = np.array([0.62, 0.66, 0.72], dtype=np.float32)
    edge_col = np.array([0.95, 0.96, 0.99], dtype=np.float32)
    img = np.ones((size, size, 4), dtype=np.float32)
    img[..., :3] = spine_col * (1.0 - edge_zone[..., None]) + edge_col * edge_zone[..., None]
    save_rgba_png(img, filepath)


def make_hilt_texture(filepath):
    """512x512 diamond-wrapped tsuka-ito katana hilt texture."""
    size = 512
    y_idx, x_idx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x_idx / (size - 1.0)
    v = y_idx / (size - 1.0)

    d1 = np.abs(((u * 4.0 + v * 12.0) % 1.0) - 0.5)
    d2 = np.abs(((u * 4.0 - v * 12.0) % 1.0) - 0.5)
    diamond = smoothstep(0.18, 0.24, d1 + d2)
    ray_skin = np.array([0.82, 0.80, 0.74], dtype=np.float32)
    cord = np.array([0.11, 0.10, 0.11], dtype=np.float32)
    img = np.ones((size, size, 4), dtype=np.float32)
    img[..., :3] = ray_skin * (1.0 - diamond[..., None]) + cord * diamond[..., None]
    save_rgba_png(img, filepath)


def generate_all(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    make_face_texture(os.path.join(out_dir, "tex_face_player.png"), fierce=False)
    make_face_texture(os.path.join(out_dir, "tex_face_enemy.png"), fierce=True)
    make_kimono_texture(os.path.join(out_dir, "tex_kimono_blue.png"), (0.24, 0.34, 0.48), (0.14, 0.19, 0.28))
    make_kimono_texture(os.path.join(out_dir, "tex_kimono_red.png"), (0.58, 0.16, 0.18), (0.34, 0.08, 0.10))
    make_hakama_texture(os.path.join(out_dir, "tex_hakama.png"))
    make_amigasa_texture(os.path.join(out_dir, "tex_amigasa.png"))
    make_bandage_texture(os.path.join(out_dir, "tex_bandage.png"))
    make_katana_blade_texture(os.path.join(out_dir, "tex_blade.png"))
    make_hilt_texture(os.path.join(out_dir, "tex_hilt.png"))
    print(f"[SamuraiTextures] Generated all textures in {out_dir}")


if __name__ == "__main__":
    out = r"C:\Users\k0629\KKKMC\Assets\Prefub\SamuraiAction\Models\Textures"
    generate_all(out)
