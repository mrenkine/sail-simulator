using System;
using System.Collections.Generic;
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
        private BathymetryDataset activeDataset;

        public void LoadBathymetry(string json = null)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            activeDataset = JsonConvert.DeserializeObject<BathymetryDataset>(json);
        }

        public float SampleDepthMeters(Vector2 worldXZ)
        {
            if (activeDataset?.grid?.depthsMeters == null) return defaultDepthMeters;
            return defaultDepthMeters;
        }

        public bool HasDraftClearance(Vector2 worldXZ, float vesselDraftMeters, float safetyMarginMeters = 0.5f)
        {
            return SampleDepthMeters(worldXZ) >= vesselDraftMeters + safetyMarginMeters;
        }
    }
}
