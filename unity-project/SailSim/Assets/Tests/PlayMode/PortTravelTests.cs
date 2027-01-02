using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using NUnit.Framework;
using SailSim.Boat;
using SailSim.UI;
using SailSim.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SailSim.Tests.PlayMode
{
    /// <summary>Downloads a port from a web server on this machine and sails from it.</summary>
    public sealed class PortTravelTests
    {
        private const string Address = "http://127.0.0.1:18765/";
        private readonly Dictionary<string, byte[]> served = new();
        private HttpListener server;
        private Gamepad pad;
        private string folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pad = InputSystem.AddDevice<Gamepad>();
            folder = Path.Combine(Application.temporaryCachePath, $"ports_{Guid.NewGuid():N}");
            PortLibrary.Folder = folder;
            // A copy of Torredembarra under another name.
            var port = new PortInfo
            {
                id = "copy", name = "Copy Harbour", version = "1", latitude = 41.133, longitude = 1.404,
                origin = PortLibrary.Torredembarra.origin, startXZ = new[] { 20f, -30f }
            };
            foreach (PortFile file in Enum.GetValues(typeof(PortFile)))
            {
                byte[] data = File.ReadAllBytes(PortLibrary.PathOf(file));
                port.files[PortInfo.NameOf(file)] = new PortFileInfo { sha256 = PortLibrary.Sha256(data), bytes = data.Length };
                served[$"/copy/{PortInfo.NameOf(file)}.json"] = data;
            }
            served["/index.json"] = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new PortIndex { ports = { port } }));
            server = new HttpListener();
            server.Prefixes.Add(Address);
            server.Start();
            new Thread(Serve) { IsBackground = true }.Start();
            PortDownloader.Address = Address;
            yield return SceneManager.LoadSceneAsync("SailingPrototype");
            yield return null;
        }

        private void Serve()
        {
            try
            {
                while (true)
                {
                    HttpListenerContext context = server.GetContext();
                    if (served.TryGetValue(context.Request.Url.AbsolutePath, out byte[] data)) context.Response.OutputStream.Write(data, 0, data.Length);
                    else context.Response.StatusCode = 404;
                    context.Response.Close();
                }
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                // The test is over.
            }
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            InputSystem.RemoveDevice(pad);
            server.Close();
            PortDownloader.Address = null;
            PortLibrary.Current = PortLibrary.Torredembarra;
            PortLibrary.Folder = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        private static IEnumerator Until(Func<bool> done, string what)
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, giveUp, what);
                yield return null;
            }
        }

        private static HarborMenu Menu => Object.FindAnyObjectByType<HarborMenu>();

        private IEnumerator ChooseTheCopy()
        {
            yield return Until(() => Object.FindAnyObjectByType<PortDownloader>().Status == PortServerStatus.Ready, "The index should arrive.");
            // The port is the last row but one.
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.DpadRight);
            StringAssert.Contains("Copy Harbour", Menu.BuildMenuText());
            yield return Press(GamepadButton.DpadDown);
            yield return Press(GamepadButton.DpadDown);
        }

        [UnityTest]
        public IEnumerator Port_IsDownloadedAndSailedFromEvenWithoutTheServerLater()
        {
            yield return ChooseTheCopy();
            HarborMenu before = Menu;
            before.Loadout.HasAnchor = false;
            yield return Press(GamepadButton.South);
            yield return Until(() => Menu != null && Menu != before, "Should load the other port.");
            yield return null;
            Assert.AreEqual("copy", PortLibrary.Current.id);
            Assert.IsTrue(Menu.IsOpen);
            Assert.IsFalse(Menu.Loadout.HasAnchor, "What was chosen for the trip should stay.");
            Assert.Greater(Object.FindAnyObjectByType<Harbour>().MooredBoats, 150);
            StringAssert.Contains(Localization.Pick("Go aboard", "Embarcar"), Menu.BuildMenuText());

            server.Close();
            yield return SceneManager.LoadSceneAsync("SailingPrototype");
            yield return null;
            Menu.GoAboard();
            Assert.IsTrue(Object.FindAnyObjectByType<Mooring>().IsMoored);
            Assert.AreEqual("copy", PortLibrary.Current.id);
        }

        [UnityTest]
        public IEnumerator DamagedDownload_LeavesThePlayerWhereTheyWere()
        {
            served["/copy/hills.json"] = Encoding.UTF8.GetBytes("{}");
            yield return ChooseTheCopy();
            yield return Press(GamepadButton.South);
            yield return Until(() => Object.FindAnyObjectByType<PortDownloader>().LastFailed, "Should refuse it.");
            StringAssert.Contains(Localization.Pick("download failed", "no se pudo descargar"), Menu.BuildMenuText());
            Assert.AreEqual("torredembarra", PortLibrary.Current.id);
            Assert.AreEqual(1, PortLibrary.Installed().Count);
        }
    }
}
