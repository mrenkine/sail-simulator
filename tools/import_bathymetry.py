"""Rebuilds torredembarra_bathymetry.json from ICGC's 1 m model of the Catalan coast.

Setup: pip install rasterio numpy scipy
Usage: python tools/import_bathymetry.py unity-project/SailSim/Assets/StreamingAssets/Bathymetry/torredembarra_bathymetry.json

Only the needed area of the 3.3 GB source is downloaded.
Data: Institut Cartogràfic i Geològic de Catalunya (ICGC), CC BY 4.0. Not for navigation.
The land behind the survey was produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence
and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved.
"""
import json
import sys

import numpy as np
import rasterio
from rasterio.enums import Resampling
from rasterio.vrt import WarpedVRT
from rasterio.windows import from_bounds
from scipy import ndimage

SOURCE = ("https://datacloud.icgc.cat/datacloud/batimetria/tif_unzip/"
          "batimetria-v2r1-elevacions-2021-2025.tif")
# World (0, 0) in ETRS89 / UTM 31N: open water just south-west of the harbour entrance.
ORIGIN_EAST, ORIGIN_NORTH = 365651, 4554594
WEST, SOUTH, EAST, NORTH = -2000, -1500, 2000, 1500
CELL = 5
# The source stops about 50 m inland and where the sea is deeper than about 55 m.
OFFSHORE_HEIGHT = -55.0
HILLS = ("https://copernicus-dem-30m.s3.amazonaws.com/Copernicus_DSM_COG_10_N41_00_E001_00_DEM/"
         "Copernicus_DSM_COG_10_N41_00_E001_00_DEM.tif")


def read_hills(west, south, east, north, cell):
    """Height of the land on a grid in world metres, rows running north. Smoothed, because the source includes roofs."""
    margin = 10
    columns, rows = round((east - west) / cell) + 1 + 2 * margin, round((north - south) / cell) + 1 + 2 * margin
    left, bottom = ORIGIN_EAST + west - (margin + 0.5) * cell, ORIGIN_NORTH + south - (margin + 0.5) * cell
    with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN="EMPTY_DIR"), rasterio.open("/vsicurl/" + HILLS) as source, \
            WarpedVRT(source, crs="EPSG:25831", resampling=Resampling.bilinear) as utm:
        window = from_bounds(left, bottom, left + columns * cell, bottom + rows * cell, utm.transform)
        height = utm.read(1, window=window, out_shape=(rows, columns), resampling=Resampling.bilinear)[::-1]
    smooth = ndimage.gaussian_filter(height.astype(float), 45 / cell)
    return smooth[margin:-margin, margin:-margin]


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
    height = np.where(missing, np.where(offshore, OFFSHORE_HEIGHT, -1000), height)

    # Keep the highest point of each cell so that narrow walls and rocks are not averaged away.
    highest = height.reshape(rows, CELL, columns, CELL).max(axis=(1, 3))[::-1]
    inland = highest == -1000
    # Follow the hills inland, starting from the height where the survey ends.
    hills = read_hills(WEST, SOUTH, EAST, NORTH, CELL)
    distance, (row, column) = ndimage.distance_transform_edt(inland, return_indices=True)
    step = ndimage.gaussian_filter((np.minimum(highest, 28) - hills)[row, column], 6)
    highest = np.where(inland, np.maximum(1.5, hills + step * np.exp(-distance * CELL / 90)), highest)
    # The survey also shows roofs and the lighthouse. Cut off what is narrow and tall, but not the breakwaters.
    level = ndimage.grey_opening(highest, 9)
    highest = np.where((highest - level > 4) & (level > 1.5), level, highest)
    depth = np.round(-highest, 1) + 0.0

    header = {
        "dataset_id": "port_de_torredembarra_bathymetry",
        "version": "1.0.0",
        "source": SOURCE,
        "attribution": "Institut Cartogràfic i Geològic de Catalunya (ICGC), CC BY 4.0, resampled to 5 m. Land behind the coast produced using "
                       "Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 "
                       "provided under COPERNICUS by the European Union and ESA; all rights reserved",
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
