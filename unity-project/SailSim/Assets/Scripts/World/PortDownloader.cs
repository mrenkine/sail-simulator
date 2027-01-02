using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace SailSim.World
{
    public enum PortServerStatus
    {
        /// <summary>The player hasn't given an address.</summary>
        None,
        Connecting,
        Ready,
        Unreachable
    }

    /// <summary>
    /// Gets ports from a plain web server, such as one on a laptop at home, with an index.json and a folder for each port.
    /// </summary>
    public sealed class PortDownloader : MonoBehaviour
    {
        public const string AddressFileName = "ports_server.txt";
        private const int TimeoutSeconds = 10, DownloadTimeoutSeconds = 120;

        /// <summary>Tests give one directly. Otherwise it is read from the file.</summary>
        public static string Address { get; set; }

        private readonly List<PortInfo> offered = new();

        public PortServerStatus Status { get; private set; }
        /// <summary>What the server has, whether it is installed or not.</summary>
        public IReadOnlyList<PortInfo> Offered => offered;
        /// <summary>From 0 to 1, or null when nothing is being downloaded.</summary>
        public float? Progress { get; private set; }
        public bool LastFailed { get; private set; }

        private static string ReadAddress()
        {
            if (Address != null) return Address.TrimEnd('/');
            try
            {
                string path = Path.Combine(Application.persistentDataPath, AddressFileName);
                return File.Exists(path) ? File.ReadAllText(path).Trim().TrimEnd('/') : "";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }

        private void Start() => StartCoroutine(FetchIndex());

        private IEnumerator FetchIndex()
        {
            string address = ReadAddress();
            if (address == "") yield break;
            Status = PortServerStatus.Connecting;
            using UnityWebRequest request = UnityWebRequest.Get(address + "/index.json");
            request.timeout = TimeoutSeconds;
            yield return request.SendWebRequest();
            Status = PortServerStatus.Unreachable;
            if (request.result != UnityWebRequest.Result.Success) yield break;
            try
            {
                offered.AddRange(PortIndex.Parse(request.downloadHandler.text));
                Status = PortServerStatus.Ready;
            }
            catch (JsonException e)
            {
                Debug.LogWarning($"The ports' index can't be read: {e.Message}");
            }
        }

        public void Download(PortInfo port, Action done)
        {
            if (Progress == null) StartCoroutine(DownloadFiles(port, done));
        }

        private IEnumerator DownloadFiles(PortInfo port, Action done)
        {
            string address = ReadAddress();
            LastFailed = false;
            Progress = 0f;
            var contents = new Dictionary<PortFile, byte[]>();
            Array files = Enum.GetValues(typeof(PortFile));
            foreach (PortFile file in files)
            {
                using UnityWebRequest request = UnityWebRequest.Get($"{address}/{port.id}/{PortInfo.NameOf(file)}.json");
                request.timeout = DownloadTimeoutSeconds;
                UnityWebRequestAsyncOperation loading = request.SendWebRequest();
                while (!loading.isDone)
                {
                    Progress = (contents.Count + request.downloadProgress) / files.Length;
                    yield return null;
                }
                if (request.result != UnityWebRequest.Result.Success) break;
                contents[file] = request.downloadHandler.data;
            }
            bool installed = false;
            try
            {
                installed = contents.Count == files.Length && PortLibrary.Install(port, contents);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not keep {port.id}: {e.Message}");
            }
            Progress = null;
            LastFailed = !installed;
            if (installed) done();
        }
    }
}
