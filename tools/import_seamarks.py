"""Rebuilds torredembarra_seamarks.json, the lights and beacons near the harbour, from OpenStreetMap.

Setup: pip install rasterio
Usage: python tools/import_seamarks.py unity-project/SailSim/Assets/StreamingAssets/Seamarks/torredembarra_seamarks.json

Data: © OpenStreetMap contributors, ODbL 1.0. The output file is under the same licence.
Not for navigation.
"""
import json
import re
import sys
import urllib.parse
import urllib.request

from rasterio.warp import transform

from import_bathymetry import ORIGIN_EAST, ORIGIN_NORTH

SERVER = "https://overpass-api.de/api/interpreter"
AREA = "41.10,1.36,41.16,1.45"
QUERY = f'[out:json][timeout:30];node["seamark:type"]["seamark:light:character"]({AREA});out meta;'


def light_sequence(tags):
    """Seconds on, off, on, off... for one period, starting with a flash."""
    period = float(tags["seamark:light:period"])
    explicit = tags.get("seamark:light:sequence")
    if explicit:
        sequence = [float(value) for value in re.findall(r"[\d.]+", explicit)]
    elif tags["seamark:light:character"] == "Q":
        sequence = [0.4, 0.6] * int(tags["seamark:light:group"])
        # Under the IALA rules a south cardinal mark ends with one long flash.
        if tags.get("seamark:beacon_cardinal:category") == "south":
            sequence += [2.0, 0.0]
        sequence[-1] += period - sum(sequence)
    else:
        sys.exit(f"No rule for this light yet: {tags}")
    if abs(sum(sequence) - period) > 0.01 or min(sequence) < 0:
        sys.exit(f"The flashes don't add up to the period: {tags}")
    return [round(value, 2) for value in sequence]


def main(path):
    request = urllib.request.Request(
        SERVER, urllib.parse.urlencode({"data": QUERY}).encode(), {"User-Agent": "seamark-import-script"})
    with urllib.request.urlopen(request, timeout=60) as response:
        nodes = json.load(response)["elements"]

    marks = []
    for node in sorted(nodes, key=lambda n: n["id"]):
        tags = node["tags"]
        (east,), (north,) = transform("EPSG:4326", "EPSG:25831", [node["lon"]], [node["lat"]])
        marks.append({
            "osm_node": node["id"],
            "name": tags.get("seamark:name", ""),
            "type": tags["seamark:type"],
            "cardinal": tags.get("seamark:beacon_cardinal:category", ""),
            "position_xz": [round(east - ORIGIN_EAST, 1), round(north - ORIGIN_NORTH, 1)],
            "light_colour": tags["seamark:light:colour"],
            "light_height_meters": float(tags["seamark:light:height"]),
            "light_range_miles": float(tags["seamark:light:range"]),
            "light_sequence_seconds": light_sequence(tags),
        })

    data = {
        "dataset_id": "port_de_torredembarra_seamarks",
        "attribution": "© OpenStreetMap contributors",
        "license": "Open Database License (ODbL) 1.0, https://opendatacommons.org/licenses/odbl/1-0/",
        "warning": "Not for navigation",
        "coordinate_system": "unity_world_xz_meters",
        "marks": marks,
    }
    with open(path, "w", encoding="utf-8") as out:
        json.dump(data, out, indent=2, ensure_ascii=False)
        out.write("\n")
    print(f"{len(marks)} marks")


if __name__ == "__main__":
    main(sys.argv[1])
