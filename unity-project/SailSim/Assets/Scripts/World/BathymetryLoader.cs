using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace SailSim.World
{
    [Serializable]
    public sealed class BathymetryGridData
    {
        [JsonProperty("origin_xz")] public float[] originXZ;
        [JsonProperty("cell_size_meters")] public float cellSizeMeters;
        [JsonProperty("columns")] public int columns;
        [JsonProperty("rows")] public int rows;
        [JsonProperty("depths_meters")] public float[][] depthsMeters;
    }

    [Serializable]
    public sealed class BathymetryHazardData
    {
        [JsonProperty("id")] public string id;
        [JsonProperty("type")] public string type;
        [JsonProperty("position_xz")] public float[] positionXZ;
        [JsonProperty("radius_meters")] public float radiusMeters;
        [JsonProperty("depth_meters")] public float depthMeters;
    }

    [Serializable]
    public sealed class BathymetryDataset
    {
        [JsonProperty("dataset_id")] public string datasetId;
        [JsonProperty("version")] public string version;
        [JsonProperty("grid")] public BathymetryGridData grid;
        [JsonProperty("hazards")] public List<BathymetryHazardData> hazards;
    }

    public sealed class BathymetryLoader : MonoBehaviour
    {
        [SerializeField] private string bathymetryFileName = "torredembarra_bathymetry.json";
        [SerializeField] private float defaultDepthMeters = 12f;
        [SerializeField] private string hillsFileName = "torredembarra_hills.json";
        private BathymetryDataset activeDataset;

        /// <summary>The land around the charted area, on a coarse grid.</summary>
        public BathymetryGridData Hills { get; set; }

        public BathymetryDataset Dataset => activeDataset;

        private void Awake()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Bathymetry", bathymetryFileName);
            if (File.Exists(path)) LoadBathymetry(File.ReadAllText(path));
            else Debug.LogWarning($"No bathymetry at {path}; using {defaultDepthMeters} m everywhere.");

            path = Path.Combine(Application.streamingAssetsPath, "Harbour", hillsFileName);
            if (File.Exists(path)) Hills = JsonConvert.DeserializeObject<BathymetryGridData>(File.ReadAllText(path));
        }

        public void LoadBathymetry(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            activeDataset = JsonConvert.DeserializeObject<BathymetryDataset>(json);
        }

        public float SampleDepthMeters(Vector2 worldXZ)
        {
            float depth = SampleGrid(worldXZ);
            if (activeDataset?.hazards == null) return depth;
            foreach (BathymetryHazardData hazard in activeDataset.hazards)
            {
                var position = new Vector2(hazard.positionXZ[0], hazard.positionXZ[1]);
                if ((worldXZ - position).sqrMagnitude <= hazard.radiusMeters * hazard.radiusMeters)
                    depth = Mathf.Min(depth, hazard.depthMeters);
            }
            return depth;
        }

        /// <summary>Interpolates between grid points. Rows run north and columns run east from the origin.</summary>
        private float SampleGrid(Vector2 worldXZ)
        {
            if (TrySample(activeDataset?.grid, worldXZ, out float depth)) return depth;
            // Beyond the chart only the land is known.
            return TrySample(Hills, worldXZ, out float land) && land < -0.5f ? land : defaultDepthMeters;
        }

        private static bool TrySample(BathymetryGridData grid, Vector2 worldXZ, out float depth)
        {
            depth = 0f;
            if (grid?.depthsMeters == null || grid.cellSizeMeters <= 0f) return false;

            float column = (worldXZ.x - grid.originXZ[0]) / grid.cellSizeMeters;
            float row = (worldXZ.y - grid.originXZ[1]) / grid.cellSizeMeters;
            if (column < 0f || row < 0f || column > grid.columns - 1 || row > grid.rows - 1) return false;

            int c0 = Mathf.FloorToInt(column), r0 = Mathf.FloorToInt(row);
            int c1 = Mathf.Min(c0 + 1, grid.columns - 1), r1 = Mathf.Min(r0 + 1, grid.rows - 1);
            float[][] d = grid.depthsMeters;
            depth = Mathf.Lerp(
                Mathf.Lerp(d[r0][c0], d[r0][c1], column - c0),
                Mathf.Lerp(d[r1][c0], d[r1][c1], column - c0),
                row - r0);
            return true;
        }

        public bool HasDraftClearance(Vector2 worldXZ, float vesselDraftMeters, float safetyMarginMeters = 0.5f)
        {
            return SampleDepthMeters(worldXZ) >= vesselDraftMeters + safetyMarginMeters;
        }
    }
}
