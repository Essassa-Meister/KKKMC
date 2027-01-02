import os
import json
import math
import time
import urllib.request
import urllib.parse

OUT_DIR = r"C:\Users\k0629\KKKMC\BlenderAssets\HamamatsuRPG\data"
os.makedirs(OUT_DIR, exist_ok=True)

# Exact real-world bounding box covering:
#   Center: 浜松日体中・高等学校 (34.77425, 137.74034)
#   North:  MEGAドン・キホーテ浜松三方原店 (34.77941, 137.73787)
#   South:  浜松医科大学・附属病院 (34.76947, 137.74096)
#   West:   DCM三方原店 (34.77453, 137.72781)
#   East:   染地川（浜松医大の坂の下の川）(~137.7495 - 137.7520)
SOUTH = 34.7672
NORTH = 34.7810
WEST  = 137.7258
EAST  = 137.7525

HEADERS = {"User-Agent": "HamamatsuRPGBuilder/1.0 (UnityBlenderLocalProject)"}


def latlon_to_tile(lat, lon, z):
    lat_r = math.radians(lat)
    n = 2 ** z
    x = int((lon + 180.0) / 360.0 * n)
    y = int((1.0 - math.asinh(math.tan(lat_r)) / math.pi) / 2.0 * n)
    return x, y


def tile_to_latlon_bounds(tx, ty, z):
    n = 2 ** z
    lon_w = tx / n * 360.0 - 180.0
    lon_e = (tx + 1) / n * 360.0 - 180.0
    lat_n = math.degrees(math.atan(math.sinh(math.pi * (1 - 2 * ty / n))))
    lat_s = math.degrees(math.atan(math.sinh(math.pi * (1 - 2 * (ty + 1) / n))))
    return lat_s, lon_w, lat_n, lon_e


def download_bytes(url, data=None, timeout=60):
    req = urllib.request.Request(url, data=data, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def fetch_overpass():
    out_json = os.path.join(OUT_DIR, "osm_handayama.json")
    query = f"""
[out:json][timeout:60];
(
  way["building"]({SOUTH},{WEST},{NORTH},{EAST});
  relation["building"]({SOUTH},{WEST},{NORTH},{EAST});
  way["highway"]({SOUTH},{WEST},{NORTH},{EAST});
  way["waterway"]({SOUTH},{WEST},{NORTH},{EAST});
  way["natural"]({SOUTH},{WEST},{NORTH},{EAST});
  way["landuse"]({SOUTH},{WEST},{NORTH},{EAST});
  way["leisure"]({SOUTH},{WEST},{NORTH},{EAST});
  way["amenity"]({SOUTH},{WEST},{NORTH},{EAST});
  way["shop"]({SOUTH},{WEST},{NORTH},{EAST});
  node["amenity"]({SOUTH},{WEST},{NORTH},{EAST});
  node["shop"]({SOUTH},{WEST},{NORTH},{EAST});
  node["highway"="traffic_signals"]({SOUTH},{WEST},{NORTH},{EAST});
  node["highway"="bus_stop"]({SOUTH},{WEST},{NORTH},{EAST});
  node["highway"="crossing"]({SOUTH},{WEST},{NORTH},{EAST});
);
out body;
>;
out skel qt;
"""
    endpoints = [
        "https://overpass-api.de/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter",
        "https://lz4.overpass-api.de/api/interpreter",
    ]
    payload = urllib.parse.urlencode({"data": query}).encode("utf-8")
    last_err = None
    for ep in endpoints:
        try:
            print(f"[OSM] Querying {ep} ...")
            raw = download_bytes(ep, data=payload, timeout=90)
            parsed = json.loads(raw.decode("utf-8"))
            with open(out_json, "wb") as f:
                f.write(raw)
            print(f"[OSM] Saved {len(parsed.get('elements', []))} elements -> {out_json}")
            return
        except Exception as ex:
            print(f"[OSM] Endpoint failed ({ep}): {ex}")
            last_err = ex
            time.sleep(1.0)
    raise RuntimeError(f"All Overpass endpoints failed: {last_err}")


def fetch_gsi_tiles(layer_name, z, ext, sub_dir, fallback_layer=None):
    t_dir = os.path.join(OUT_DIR, sub_dir)
    os.makedirs(t_dir, exist_ok=True)
    x0, y0 = latlon_to_tile(NORTH, WEST, z)
    x1, y1 = latlon_to_tile(SOUTH, EAST, z)
    meta = {
        "layer": layer_name,
        "zoom": z,
        "ext": ext,
        "x_min": x0, "x_max": x1,
        "y_min": y0, "y_max": y1,
        "tiles": []
    }
    print(f"[GSI] Fetching {layer_name} z={z} tiles x=[{x0}..{x1}] y=[{y0}..{y1}]")
    for tx in range(x0, x1 + 1):
        for ty in range(y0, y1 + 1):
            fname = f"{z}_{tx}_{ty}.{ext}"
            fpath = os.path.join(t_dir, fname)
            used_layer = layer_name
            ok = False
            for lyr in ([layer_name, fallback_layer] if fallback_layer else [layer_name]):
                url = f"https://cyberjapandata.gsi.go.jp/xyz/{lyr}/{z}/{tx}/{ty}.{ext}"
                try:
                    raw = download_bytes(url, timeout=30)
                    with open(fpath, "wb") as f:
                        f.write(raw)
                    used_layer = lyr
                    ok = True
                    break
                except Exception:
                    continue
            lat_s, lon_w, lat_n, lon_e = tile_to_latlon_bounds(tx, ty, z)
            meta["tiles"].append({
                "tx": tx, "ty": ty, "file": fname, "ok": ok, "layer": used_layer,
                "bounds": [lat_s, lon_w, lat_n, lon_e]
            })
            time.sleep(0.08)
    meta_path = os.path.join(t_dir, "tiles_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2)
    ok_cnt = sum(1 for t in meta["tiles"] if t["ok"])
    print(f"[GSI] {layer_name}: {ok_cnt}/{len(meta['tiles'])} tiles saved -> {t_dir}")


if __name__ == "__main__":
    fetch_overpass()
    # GSI 5m laser/photogrammetry DEM (fallback to 10m dem_png where gaps exist)
    fetch_gsi_tiles("dem5a_png", 15, "png", "gsi_dem", fallback_layer="dem_png")
    # GSI Seamless Aerial Ortho Photography z=16 (~2.4m/px across entire 2.4x1.5km town!)
    fetch_gsi_tiles("seamlessphoto", 16, "jpg", "gsi_ortho")
    print("[GIS] ALL REAL MAP & TERRAIN DATA FETCHED SUCCESSFULLY!")
