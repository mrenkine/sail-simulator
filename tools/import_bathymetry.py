"""Rebuilds torredembarra_bathymetry.json from ICGC's 1 m model of the Catalan coast.

Setup: pip install rasterio numpy
Usage: python tools/import_bathymetry.py unity-project/SailSim/Assets/StreamingAssets/Bathymetry/torredembarra_bathymetry.json

Only the needed area of the 3.3 GB source is downloaded.
Data: Institut Cartogràfic i Geològic de Catalunya (ICGC), CC BY 4.0. Not for navigation.
"""
import json
import sys

import numpy as np
import rasterio
from rasterio.windows import from_bounds

SOURCE = ("https://datacloud.icgc.cat/datacloud/batimetria/tif_unzip/"
          "batimetria-v2r1-elevacions-2021-2025.tif")
# World (0, 0) in ETRS89 / UTM 31N: open water just south-west of the harbour entrance.
ORIGIN_EAST, ORIGIN_NORTH = 365651, 4554594
WEST, SOUTH, EAST, NORTH = -2000, -1500, 2000, 1500
CELL = 5
# The source stops about 50 m inland and where the sea is deeper than about 55 m.
INLAND_HEIGHT = 5.0
OFFSHORE_HEIGHT = -55.0


def main(path):
    with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN="EMPTY_DIR"), rasterio.open("/vsicurl/" + SOURCE) as source:
        # Half a cell of margin centres each value on its grid point.
        half = CELL / 2
        left, bottom = round(ORIGIN_EAST + WEST - half), round(ORIGIN_NORTH + SOUTH - half)
        columns, rows = (EAST - WEST) // CELL + 1, (NORTH - SOUTH) // CELL + 1
        window = from_bounds(left, bottom, left + columns * CELL, bottom + rows * CELL, source.transform)
        height = source.read(1, window=window)
        missing = height == source.nodata

    # The coast faces south, so in each column a gap south of all the data is deep water
    # and any other gap is inland.
    offshore = np.cumprod(missing[::-1], axis=0)[::-1].astype(bool)
    if missing.all(axis=0).any():
        sys.exit("Part of the area has no data at all. Choose a different area.")
    height = np.where(offshore, OFFSHORE_HEIGHT, np.where(missing, INLAND_HEIGHT, height))

    # Keep the highest point of each cell so that narrow walls and rocks are not averaged away.
    highest = height.reshape(rows, CELL, columns, CELL).max(axis=(1, 3))[::-1]
    depth = np.round(-highest, 1) + 0.0

    header = {
        "dataset_id": "port_de_torredembarra_bathymetry",
        "version": "1.0.0",
        "source": SOURCE,
        "attribution": "Institut Cartogràfic i Geològic de Catalunya (ICGC), CC BY 4.0, resampled to 5 m",
        "warning": "Not for navigation",
        "coordinate_system": "unity_world_xz_meters",
        "origin_etrs89_utm31n": [ORIGIN_EAST, ORIGIN_NORTH],
        "datum": "Mean sea level (EGM08D595). Positive is depth, negative is height above the sea.",
    }
    text = json.dumps(header, indent=2, ensure_ascii=False)[:-2]
    grid_rows = ",\n".join("      [" + ",".join(f"{v:g}" for v in row) + "]" for row in depth)
    text += (f',\n  "grid": {{\n    "origin_xz": [{WEST}, {SOUTH}],\n    "cell_size_meters": {CELL},\n'
             f'    "columns": {columns},\n    "rows": {rows},\n    "depths_meters": [\n{grid_rows}\n    ]\n  }},\n'
             '  "hazards": []\n}\n')
    json.loads(text)
    with open(path, "w", encoding="utf-8") as out:
        out.write(text)
    print(f"{columns} x {rows} points, depth {depth.min()} to {depth.max()} m, gaps: {(missing & ~offshore).mean():.0%} inland, {offshore.mean():.0%} deep")


if __name__ == "__main__":
    main(sys.argv[1])
