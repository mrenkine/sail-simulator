using UnityEngine;
using UnityEngine.InputSystem;

namespace SailSim.UI
{
    /// <summary>What only a PC has: graphics to choose, a window and a keyboard.</summary>
    public static class PcSettings
    {
        private const string QualityKey = "quality";
        private static readonly string[] SpanishQuality = { "Muy baja", "Baja", "Media", "Alta", "Muy alta", "Máxima" };

        public static bool IsPc => Application.platform is
            RuntimePlatform.WindowsPlayer or RuntimePlatform.LinuxPlayer or RuntimePlatform.OSXPlayer;

        /// <summary>Whether hints should name keys instead of the controller's buttons.</summary>
        public static bool UsesKeyboard => IsPc && Gamepad.current == null;

        public static string QualityName
        {
            get
            {
                int level = QualitySettings.GetQualityLevel();
                return Localization.Pick(QualitySettings.names[level], level < SpanishQuality.Length ? SpanishQuality[level] : QualitySettings.names[level]);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Restore()
        {
            if (IsPc && PlayerPrefs.HasKey(QualityKey))
                QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1));
        }

        public static void ChangeQuality(int step)
        {
            int count = QualitySettings.names.Length;
            QualitySettings.SetQualityLevel((QualitySettings.GetQualityLevel() + step + count) % count);
            PlayerPrefs.SetInt(QualityKey, QualitySettings.GetQualityLevel());
            PlayerPrefs.Save();
        }

        public static void ToggleFullScreen()
        {
            Resolution screen = Screen.currentResolution;
            if (Screen.fullScreen) Screen.SetResolution(screen.width * 3 / 4, screen.height * 3 / 4, FullScreenMode.Windowed);
            else Screen.SetResolution(screen.width, screen.height, FullScreenMode.FullScreenWindow);
        }

        public static string BuildKeyboardText() => Localization.Pick(
            "<b>CONTROLS</b>  (or connect an Xbox controller)\n\n" +
            "A / D: turn the wheel   S: amidships\n" +
            "P: autopilot (heading, wind, off)\n" +
            "J / L / I / K: camera   V: camera zoom\n" +
            "Q / E: trim in / ease, or less / more throttle\n" +
            "Tab: choose a sheet or the throttle\n" +
            "H: make the sail fast where it is / let it go\n" +
            "Up / down: hoist / lower, or unroll / furl\n" +
            "Left / right: take in / shake out a reef\n" +
            "M: start / stop the engine\n" +
            "F: drop / weigh anchor\n" +
            "T: make fast to the pontoon / cast off\n" +
            "Esc: port and weather menu\n" +
            "Enter: accept in the menu",
            "<b>CONTROLES</b>  (o conecta un mando de Xbox)\n\n" +
            "A / D: girar la rueda   S: a la vía\n" +
            "P: piloto automático (rumbo, viento, apagado)\n" +
            "J / L / I / K: cámara   V: zoom de la cámara\n" +
            "Q / E: cazar / lascar, o menos / más gas\n" +
            "Tab: elegir escota o gas\n" +
            "H: hacer firme la vela donde está / soltarla\n" +
            "Arriba / abajo: izar / arriar, o desenrollar / enrollar\n" +
            "Izq. / der.: tomar / largar un rizo\n" +
            "M: arrancar / parar el motor\n" +
            "F: fondear / levar el ancla\n" +
            "T: amarrar al pantalán / soltar amarras\n" +
            "Esc: menú de puerto y meteo\n" +
            "Intro: aceptar en el menú");
    }
}
