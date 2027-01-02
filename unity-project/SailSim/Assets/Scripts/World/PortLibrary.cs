using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEngine;

namespace SailSim.World
{
    public enum PortFile
    {
        Bathymetry,
        Hills,
        Harbour,
        Seamarks
    }

    [Serializable]
    public sealed class PortFileInfo
    {
        [JsonProperty("sha256")] public string sha256;
        [JsonProperty("bytes")] public long bytes;
    }

    /// <summary>A port that can be sailed from. Its files use metres from its own origin.</summary>
    [Serializable]
    public sealed class PortInfo
    {
        private const long MostBytes = 50_000_000;

        [JsonProperty("id")] public string id;
        [JsonProperty("name")] public string name;
        [JsonProperty("version")] public string version;
        [JsonProperty("latitude")] public double latitude;
        [JsonProperty("longitude")] public double longitude;
        [JsonProperty("origin_etrs89_utm31n")] public double[] origin;
        /// <summary>Where the boat starts in open water. Torredembarra's is in the scene.</summary>
        [JsonProperty("start_xz")] public float[] startXZ;
        /// <summary>By the name of PortFile in lower case.</summary>
        [JsonProperty("files")] public Dictionary<string, PortFileInfo> files = new();

        [JsonIgnore] public long Bytes
        {
            get
            {
                long all = 0;
                foreach (PortFileInfo file in files.Values) all += file.bytes;
                return all;
            }
        }

        public static string NameOf(PortFile file) => file.ToString().ToLowerInvariant();

        /// <summary>Whether it is complete and can be stored. Its id becomes the name of a folder.</summary>
        public bool IsValid()
        {
            if (id == null || !Regex.IsMatch(id, "^[a-z0-9_-]{1,40}$") || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(version)) return false;
            if (origin is not { Length: 2 } || startXZ is not { Length: 2 } || files == null) return false;
            foreach (PortFile file in Enum.GetValues(typeof(PortFile)))
                if (!files.TryGetValue(NameOf(file), out PortFileInfo info) || info?.sha256 == null || info.bytes <= 0 || info.bytes > MostBytes) return false;
            return true;
        }
    }

    [Serializable]
    public sealed class PortIndex
    {
        [JsonProperty("ports")] public List<PortInfo> ports = new();

        /// <summary>The usable ports in an index. Throws JsonException if the text isn't one.</summary>
        public static List<PortInfo> Parse(string json)
        {
            List<PortInfo> ports = JsonConvert.DeserializeObject<PortIndex>(json)?.ports ?? throw new JsonSerializationException("There are no ports.");
            ports.RemoveAll(port => port == null || !port.IsValid() || port.id == PortLibrary.Torredembarra.id);
            return ports;
        }
    }

    /// <summary>The ports on this console: Torredembarra comes with the game and the others are downloaded.</summary>
    public static class PortLibrary
    {
        private const string PreferenceKey = "port", InfoFile = "port.json";

        public static readonly PortInfo Torredembarra = new()
        {
            id = "torredembarra",
            name = "Torredembarra",
            version = "1",
            latitude = 41.133,
            longitude = 1.404,
            // The same origin as in tools/import_bathymetry.py.
            origin = new double[] { 365651, 4554594 }
        };

        private static PortInfo current;
        private static string folder;

        /// <summary>Tests use another one.</summary>
        public static string Folder
        {
            get => folder ?? Path.Combine(Application.persistentDataPath, "Ports");
            set
            {
                folder = value;
                current = null;
            }
        }

        /// <summary>The port that the scene shows. Changing it only takes effect when the scene is loaded again.</summary>
        public static PortInfo Current
        {
            get => current ??= Find(PlayerPrefs.GetString(PreferenceKey, "")) ?? Torredembarra;
            set
            {
                current = value;
                PlayerPrefs.SetString(PreferenceKey, value.id);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Torredembarra first.</summary>
        public static List<PortInfo> Installed()
        {
            var ports = new List<PortInfo> { Torredembarra };
            if (!Directory.Exists(Folder)) return ports;
            string[] folders = Directory.GetDirectories(Folder);
            Array.Sort(folders, StringComparer.Ordinal);
            foreach (string path in folders)
                if (Find(Path.GetFileName(path)) is { } port && port != Torredembarra) ports.Add(port);
            return ports;
        }

        private static PortInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id) || id == Torredembarra.id) return Torredembarra;
            try
            {
                string path = Path.Combine(Folder, id, InfoFile);
                PortInfo port = File.Exists(path) ? JsonConvert.DeserializeObject<PortInfo>(File.ReadAllText(path)) : null;
                return port != null && port.IsValid() && port.id == id ? port : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                return null;
            }
        }

        public static string PathOf(PortFile file)
        {
            if (Current != Torredembarra) return Path.Combine(Folder, Current.id, PortInfo.NameOf(file) + ".json");
            string kind = PortInfo.NameOf(file), place = file == PortFile.Hills ? "Harbour" : file.ToString();
            return Path.Combine(Application.streamingAssetsPath, place, $"torredembarra_{kind}.json");
        }

        /// <summary>Keeps a downloaded port once every file is the one that the index describes. Returns false if one isn't.</summary>
        public static bool Install(PortInfo port, IReadOnlyDictionary<PortFile, byte[]> contents)
        {
            if (!port.IsValid()) return false;
            foreach (PortFile file in Enum.GetValues(typeof(PortFile)))
                if (!contents.TryGetValue(file, out byte[] data) || !string.Equals(Sha256(data), port.files[PortInfo.NameOf(file)].sha256, StringComparison.OrdinalIgnoreCase))
                    return false;

            // In another folder first, so that a port is never left half way.
            string final = Path.Combine(Folder, port.id), fresh = final + ".new";
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            foreach (KeyValuePair<PortFile, byte[]> file in contents)
                File.WriteAllBytes(Path.Combine(fresh, PortInfo.NameOf(file.Key) + ".json"), file.Value);
            File.WriteAllText(Path.Combine(fresh, InfoFile), JsonConvert.SerializeObject(port, Formatting.Indented));
            if (Directory.Exists(final)) Directory.Delete(final, true);
            Directory.Move(fresh, final);
            return true;
        }

        public static string Sha256(byte[] data)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }
    }
}
