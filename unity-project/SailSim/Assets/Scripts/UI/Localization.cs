using System;
using System.Globalization;
using SailSim.Boat;
using UnityEngine;

namespace SailSim.UI
{
    public enum Language
    {
        English,
        Spanish
    }

    /// <summary>
    /// The language of all text shown to the player. Both versions of a text are written side by side
    /// where it is used, so none can be left untranslated.
    /// </summary>
    public static class Localization
    {
        private const string PreferenceKey = "language";

        // Built by hand so that they don't depend on the console having the culture installed.
        private static readonly NumberFormatInfo EnglishNumbers = new() { PercentPositivePattern = 1, PercentNegativePattern = 1 };
        private static readonly NumberFormatInfo SpanishNumbers = new()
        {
            NumberDecimalSeparator = ",",
            PercentDecimalSeparator = ",",
            PercentPositivePattern = 0,
            PercentNegativePattern = 0
        };

        private static Language? current;

        /// <summary>Follows the console's language until the player chooses one, and remembers the choice.</summary>
        public static Language Current
        {
            get => current ??= Load();
            set
            {
                current = value;
                PlayerPrefs.SetString(PreferenceKey, value.ToString());
                PlayerPrefs.Save();
            }
        }

        public static string Pick(string english, string spanish) =>
            Current == Language.Spanish ? spanish : english;

        /// <summary>Like Pick, but also writes numbers the way each language does.</summary>
        public static string Format(FormattableString english, FormattableString spanish) =>
            Current == Language.Spanish ? spanish.ToString(SpanishNumbers) : english.ToString(EnglishNumbers);

        public static string SailName(SailSelection sail) => sail switch
        {
            SailSelection.Mainsail => Pick("Mainsail", "Mayor"),
            SailSelection.Jib => Pick("Jib", "Foque"),
            SailSelection.Genoa => Pick("Genoa", "Génova"),
            SailSelection.GennakerSpinnaker => Pick("Gennaker / spinnaker", "Gennaker / espinaquer"),
            SailSelection.StormJib => Pick("Storm jib", "Tormentín"),
            _ => sail.ToString()
        };

        public static string SheetName(SailSelection sail) => sail == SailSelection.Mainsail
            ? Pick("Mainsheet", "Escota de mayor")
            : Pick($"{SailName(sail)} sheet", $"Escota de {SailName(sail).ToLowerInvariant()}");

        private static Language Load() =>
            Enum.TryParse(PlayerPrefs.GetString(PreferenceKey), out Language saved) ? saved
            : Application.systemLanguage == SystemLanguage.Spanish ? Language.Spanish
            : Language.English;
    }
}
