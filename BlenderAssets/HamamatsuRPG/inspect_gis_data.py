import os
import json
import math
import numpy as np
import bpy

DATA_DIR = r"C:\Users\k0629\KKKMC\BlenderAssets\HamamatsuRPG\data"
SCRATCH_ORTHO = r"C:\Users\k0629\.gemini\antigravity\brain\44e3f293-09d3-443a-8253-12152fc3ee81\scratch\hamamatsu_ortho.png"

SOUTH, NORTH = 34.7672, 34.7810
WEST,  EAST  = 137.7258, 137.7525
CENTER_LAT = 34.77425
CENTER_LON = 137.74034

with open(os.path.join(DATA_DIR, "osm_handayama.json"), "r", encoding="utf-8") as f:
    osm = json.load(f)

nodes = {}
ways = []
named_pois = []
bldg_count = 0
road_count = 0
water_ways = []
signals = 0
bus_stops = []

for el in osm["elements"]:
    t = el["type"]
    if t == "node":
        nodes[el["id"]] = (el["lat"], el["lon"])
        tags = el.get("tags", {})
        if tags.get("highway") == "traffic_signals":
            signals += 1
        if tags.get("highway") == "bus_stop":
            bus_stops.append((tags.get("name", "バス停"), el["lat"], el["lon"]))
        if "name" in tags and any(k in tags for k in ("shop", "amenity", "leisure", "building")):
            named_pois.append((tags["name"], tags.get("shop") or tags.get("amenity") or tags.get("leisure") or "bldg", el["lat"], el["lon"]))
    elif t == "way":
        ways.append(el)
        tags = el.get("tags", {})
        if "building" in tags:
            bldg_count += 1
        if "highway" in tags:
            road_count += 1
        if "waterway" in tags or tags.get("natural") == "water":
            water_ways.append((tags.get("name", tags.get("waterway", "water")), len(el.get("nodes", []))))
        if "name" in tags and any(k in tags for k in ("building", "amenity", "shop", "leisure", "landuse")):
            pts = [nodes[nid] for nid in el.get("nodes", []) if nid in nodes]
            if pts:
                clat = sum(p[0] for p in pts) / len(pts)
                clon = sum(p[1] for p in pts) / len(pts)
                named_pois.append((tags["name"], tags.get("amenity") or tags.get("shop") or tags.get("leisure") or tags.get("building") or tags.get("landuse"), clat, clon))

print(f"Nodes={len(nodes)} Ways={len(ways)} Buildings={bldg_count} Roads={road_count} Waters={len(water_ways)} Signals={signals} BusStops={len(bus_stops)}")
print("=== WATERWAYS ===")
for w in water_ways[:20]:
    print(" ", w)
print("=== KEY LANDMARKS ===")
seen = set()
for name, kind, lat, lon in named_pois:
    if name in seen:
        continue
    seen.add(name)
    if any(kw in name for kw in ("日体", "医科", "ドン", "DCM", "カーマ", "デイツー", "半田", "セブン", "ファミ", "ローソン", "ミニストップ", "公園", "染地", "バロー", "杏林", "ドラッグ", "スタバ", "マクド", "郵便", "交番", "神社", "寺")):
        print(f"  [{kind}] {name}: ({lat:.5f}, {lon:.5f})")
print("=== BUS STOPS ===")
for bs in bus_stops[:20]:
    print(" ", bs)

# Check GSI DEM elevation stats
with open(os.path.join(DATA_DIR, "gsi_dem", "tiles_meta.json"), "r", encoding="utf-8") as f:
    dmeta = json.load(f)

elevs = []
for t in dmeta["tiles"]:
    if not t["ok"]:
        continue
    fpath = os.path.join(DATA_DIR, "gsi_dem", t["file"])
    img = bpy.data.images.load(fpath)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    arr = arr.reshape((h, w, 4))
    r = np.round(arr[..., 0] * 255.0).astype(np.int64)
    g = np.round(arr[..., 1] * 255.0).astype(np.int64)
    b = np.round(arr[..., 2] * 255.0).astype(np.int64)
    x = r * 65536 + g * 256 + b
    valid = x != (1 << 23)
    val = np.where(x < (1 << 23), x * 0.01, (x - (1 << 24)) * 0.01)
    if np.any(valid):
        elevs.append((t["tx"], t["ty"], float(val[valid].min()), float(val[valid].max()), t["layer"]))
    bpy.data.images.remove(img)

print("=== GSI DEM ELEVATION (meters) ===")
for e in elevs:
    print(f"  tile({e[0]},{e[1]}) [{e[4]}]: min={e[2]:.2f}m max={e[3]:.2f}m")

# Stitch aerial ortho preview
with open(os.path.join(DATA_DIR, "gsi_ortho", "tiles_meta.json"), "r", encoding="utf-8") as f:
    ometa = json.load(f)
nx = ometa["x_max"] - ometa["x_min"] + 1
ny = ometa["y_max"] - ometa["y_min"] + 1
canvas = np.zeros((ny * 256, nx * 256, 4), dtype=np.float32)
for t in ometa["tiles"]:
    if not t["ok"]:
        continue
    fpath = os.path.join(DATA_DIR, "gsi_ortho", t["file"])
    img = bpy.data.images.load(fpath)
    arr = np.empty(256 * 256 * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    arr = arr.reshape((256, 256, 4))
    ix = t["tx"] - ometa["x_min"]
    iy = ometa["y_max"] - t["ty"]  # Blender bottom-up row 0 = south
    canvas[iy * 256:(iy + 1) * 256, ix * 256:(ix + 1) * 256] = arr
    bpy.data.images.remove(img)

out_img = bpy.data.images.new("OrthoStitch", width=nx * 256, height=ny * 256, alpha=True)
out_img.pixels.foreach_set(canvas.ravel())
out_img.filepath_raw = SCRATCH_ORTHO
out_img.file_format = 'PNG'
out_img.save()
bpy.data.images.remove(out_img)
print(f"Saved stitched satellite ortho ({nx*256}x{ny*256}) -> {SCRATCH_ORTHO}")
