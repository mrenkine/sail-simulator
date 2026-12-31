"""Rebuilds torredembarra_harbour.json: buildings, streets, pontoons, plants and the hills behind the town.

Setup: pip install rasterio numpy scipy
Usage: python tools/import_harbour.py unity-project/SailSim/Assets/StreamingAssets
Run import_bathymetry.py first, because this reads its result.

Data: © OpenStreetMap contributors, ODbL 1.0. The harbour file is under the same licence.
torredembarra_hills.json was produced using Copernicus WorldDEM-30 (see import_bathymetry.py).
Not for navigation.
"""
import json
import sys
import urllib.parse
import urllib.request
from collections import deque

import numpy as np
from rasterio.features import rasterize
from rasterio.transform import from_origin
from rasterio.warp import transform
from scipy import ndimage

from import_bathymetry import ORIGIN_EAST, ORIGIN_NORTH, read_hills

SERVER = "https://overpass-api.de/api/interpreter"
AREA = "41.125,1.385,41.150,1.425"
KINDS = ('way["building"]', 'way["man_made"="pier"]', 'way["natural"]', 'way["highway"]', 'way["landuse"]', 'way["leisure"]')
# The port, from the building row to the outside of the breakwaters.
PORT = [(-10, 190), (60, 190), (190, 215), (140, 150), (150, 90), (205, 95), (300, 180), (510, 520), (490, 575),
        (330, 640), (255, 650), (130, 460), (115, 385), (40, 345), (-10, 300)]
# The fuelling jetty is only drawn as part of the coastline.
JETTY = [[141, 341, 214, 298], [208, 288, 226, 317]]
# From the head of the breakwater to the other shore. Everything behind this line is sheltered.
ENTRANCE = ((150, 118), (118, 222))
BASIN = (280, 406)
SHELTER = (-50, 100, 750, 900)
ROAD_WIDTHS = {"residential": 8, "tertiary": 9, "living_street": 7, "pedestrian": 6, "service": 5, "unclassified": 7}


def world(geometry):
    east, north = transform("EPSG:4326", "EPSG:25831", [p["lon"] for p in geometry], [p["lat"] for p in geometry])
    return [(e - ORIGIN_EAST, n - ORIGIN_NORTH) for e, n in zip(east, north)]


def simplify(ring):
    """Drops the repeated end and the corners that hardly turn, and runs anticlockwise seen from above."""
    ring = [p for p, q in zip(ring, ring[1:]) if np.hypot(p[0] - q[0], p[1] - q[1]) > 0.8]
    kept = []
    for i, p in enumerate(ring):
        a, b = np.subtract(p, ring[i - 1]), np.subtract(ring[(i + 1) % len(ring)], p)
        if abs(a[0] * b[1] - a[1] * b[0]) > 0.12 * np.hypot(*a) * np.hypot(*b):
            kept.append(p)
    return kept[::-1] if area(kept) < 0 else kept


def area(ring):
    return sum(ring[i - 1][0] * p[1] - p[0] * ring[i - 1][1] for i, p in enumerate(ring)) / 2


def main(folder):
    with open(f"{folder}/Bathymetry/torredembarra_bathymetry.json", encoding="utf-8") as f:
        grid = json.load(f)["grid"]
    height = -np.array(grid["depths_meters"])
    (west, south), cell = grid["origin_xz"], grid["cell_size_meters"]
    rows, columns = height.shape
    cells = from_origin(west - cell / 2, south - cell / 2, cell, -cell)

    if len(sys.argv) > 2:
        with open(sys.argv[2], encoding="utf-8") as f:
            elements = json.load(f)["elements"]
    else:
        query = f'[out:json][timeout:60];({"".join(f"{kind}({AREA});" for kind in KINDS)});out body geom;'
        request = urllib.request.Request(
            SERVER, urllib.parse.urlencode({"data": query}).encode(), {"User-Agent": "harbour-import-script"})
        with urllib.request.urlopen(request, timeout=90) as response:
            elements = json.load(response)["elements"]
    ways = [(e["tags"], world(e["geometry"])) for e in sorted(elements, key=lambda e: e["id"])
            if "geometry" in e and "tags" in e]

    def at(x, z):
        return int(np.clip(round((z - south) / cell), 0, rows - 1)), int(np.clip(round((x - west) / cell), 0, columns - 1))

    def burn(shapes):
        return rasterize(shapes, (rows, columns), transform=cells).astype(bool) if shapes else np.zeros(height.shape, bool)

    def polygon(ring):
        return {"type": "Polygon", "coordinates": [ring + ring[:1]]}

    port = burn([polygon(PORT)])
    sea = height <= 0
    to_sea = ndimage.distance_transform_edt(~sea) * cell

    buildings = []
    for tags, ring in ways:
        if "building" not in tags or tags["building"] in ("ruins", "roof"):
            continue
        ring = simplify(ring)
        size = area(ring) if len(ring) > 2 else 0
        spots = [at(*p) for p in ring]
        middle = np.mean(ring, axis=0) if ring else (0, 0)
        if size < 25 or any(sea[s] for s in spots) or not (west < middle[0] < west + (columns - 1) * cell) \
                or not (south < middle[1] < south + (rows - 1) * cell):
            continue
        house = size < 260 and tags["building"] != "apartments"
        varied = int(abs(middle[0] * 7 + middle[1] * 13)) % 3
        levels = float(tags.get("building:levels", 0)) or (2 if port[at(*middle)] else 2 if house else 3 + varied)
        buildings.append({"height": round(levels * 3 + 0.4, 1), "house": house,
                          "outline": [round(v, 1) for p in ring for v in p]})

    # What the ground is made of: s sand, r rock, c concrete, a asphalt, g gardens, v scrub, w wood, b buildings, . seabed.
    slope = np.hypot(*np.gradient(ndimage.gaussian_filter(np.minimum(height, 28), 0.7), cell))
    built = burn([polygon([(o[i], o[i + 1]) for i in range(0, len(o), 2)]) for o in (b["outline"] for b in buildings)])
    town = ndimage.gaussian_filter(built.astype(float), 8) > 0.06
    ground = np.full(height.shape, "v")
    ground[town] = "g"
    for tag, value, mark in (("natural", "wood", "w"), ("natural", "scrub", "v"), ("landuse", "grass", "g"), ("leisure", "park", "w")):
        ground[burn([polygon(r) for t, r in ways if t.get(tag) == value and len(r) > 3])] = mark
    beach = burn([polygon(r) for t, r in ways if t.get("natural") == "beach" and len(r) > 3])
    ground[(beach | (to_sea < 110) & (height < 4.5)) & (slope < 0.3) & ~(ground == "w")] = "s"
    ground[(to_sea < 90) & (slope > 0.42)] = "r"
    roads = [({"type": "LineString", "coordinates": r}, ROAD_WIDTHS[t["highway"]]) for t, r in ways
             if t.get("highway") in ROAD_WIDTHS and len(r) > 1]
    ground[burn([shape for shape, _ in roads])] = "a"
    basin = flood(sea, at)
    quay = ndimage.distance_transform_edt(~basin) * cell
    ground[port] = "r"
    ground[port & ((quay < 24) & (height < 2.7) | burn([polygon([(100, 370), (165, 330), (330, 600), (255, 650)])])
                   | burn([polygon([(-10, 215), (60, 205), (150, 225), (130, 345), (40, 345), (-10, 300)])]))] = "c"
    ground[built] = "b"
    ground[sea] = "."

    # The coastline has the water on its right.
    quays = []
    near_concrete = ndimage.distance_transform_edt(ground != "c") * cell
    for tags, line in ways:
        if tags.get("natural") != "coastline":
            continue
        for a, b in zip(line, line[1:]):
            size = np.hypot(b[0] - a[0], b[1] - a[1])
            middle = at((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            if size > 0.5 and port[middle] and quay[middle] < 12 and near_concrete[middle] < 9:
                quays.append([round(v, 1) for v in (*a, *b)])

    pontoons = [[round(v, 1) for p in (ring[0], ring[-1]) for v in p] for t, ring in ways if t.get("man_made") == "pier"]
    # From the entrance inwards.
    pontoons.sort(key=lambda p: p[1])

    data = {
        "dataset_id": "port_de_torredembarra_harbour",
        "attribution": "© OpenStreetMap contributors",
        "license": "Open Database License (ODbL) 1.0, https://opendatacommons.org/licenses/odbl/1-0/",
        "warning": "Not for navigation. Building heights are mostly estimated.",
        "coordinate_system": "unity_world_xz_meters",
        "pontoons": pontoons,
        "jetties": JETTY,
        "quays": quays,
        "shelter": shelter(sea, basin, at),
        "ground": {"origin_xz": [west, south], "cell_size_meters": cell, "rows": ["".join(row) for row in ground]},
        "buildings": buildings,
    }
    save(f"{folder}/Harbour/torredembarra_harbour.json", data)

    hills = read_hills(-9000, -1500, 9000, 9000, 75)
    save(f"{folder}/Harbour/torredembarra_hills.json", {
        "dataset_id": "torredembarra_hills",
        "attribution": "Produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH "
                       "2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved. The "
                       "organisations in charge of the Copernicus programme do not incur any liability for any use of it.",
        "origin_xz": [-9000, -1500], "cell_size_meters": 75, "columns": hills.shape[1], "rows": hills.shape[0],
        "depths_meters": (-np.round(hills, 1) + 0.0).tolist(),
    })
    print(f"{len(buildings)} buildings, {len(pontoons)} pontoons, {len(quays)} pieces of quay, hills up to {hills.max():.0f} m, "
          f"ground {dict(zip(*(a.tolist() for a in np.unique(ground, return_counts=True))))}")


def flood(sea, at):
    """The water behind the entrance line."""
    line = np.zeros(sea.shape, bool)
    (x0, z0), (x1, z1) = ENTRANCE
    for t in np.linspace(-0.4, 1.3, 200):
        r, c = at(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t)
        line[r, c:c + 2] = True
    labels, _ = ndimage.label(sea & ~line)
    return labels == labels[at(*BASIN)]


def shelter(sea, basin, at):
    """Height of the waves compared with the open sea, from A (none) to Z (the same), fading in from the entrance."""
    west, south, east, north = SHELTER
    distance = np.full(sea.shape, -1.0)
    edge = ndimage.binary_dilation(sea & ~basin, iterations=2) & basin
    queue = deque(zip(*np.nonzero(edge)))
    distance[edge] = 0
    while queue:
        r, c = queue.popleft()
        for dr, dc in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            n = r + dr, c + dc
            if basin[n] and distance[n] < 0:
                distance[n] = distance[r, c] + 5
                queue.append(n)
    share = np.where(basin, 0.1 + 0.9 * (1 - np.clip(distance / 190, 0, 1)) ** 1.5, 1.0)
    # Land takes the value of the nearest water.
    row, column = ndimage.distance_transform_edt(~sea, return_distances=False, return_indices=True)
    share = ndimage.gaussian_filter(share[row, column], 1)
    (r0, c0), (r1, c1) = at(west, south), at(east, north)
    part = share[r0:r1 + 1, c0:c1 + 1]
    part[0] = part[-1] = part[:, 0] = part[:, -1] = 1
    return {"origin_xz": [west, south], "cell_size_meters": 5,
            "rows": ["".join(chr(65 + round(v * 25)) for v in row) for row in part]}


def save(path, data):
    text = "{\n" + ",\n".join(f"  {json.dumps(k)}: {lines(v)}" for k, v in data.items()) + "\n}\n"
    json.loads(text)
    with open(path, "w", encoding="utf-8") as out:
        out.write(text)


def lines(value):
    """One line for each item of a long list."""
    if isinstance(value, dict):
        return "{" + ", ".join(f"{json.dumps(k)}: {lines(v)}" for k, v in value.items()) + "}"
    if isinstance(value, list) and len(value) > 4:
        return "[\n    " + ",\n    ".join(json.dumps(v, ensure_ascii=False, separators=(",", ":")) for v in value) + "\n  ]"
    return json.dumps(value, ensure_ascii=False)


if __name__ == "__main__":
    main(sys.argv[1])
