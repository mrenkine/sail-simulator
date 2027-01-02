using System.Text;
using SailSim.Career;

namespace SailSim.UI
{
    /// <summary>The logbook's page in the port menu.</summary>
    public static class LogbookText
    {
        private const int TripsShown = 10;

        public static string Build(Logbook book)
        {
            SailedLog all = book.total;
            var text = new StringBuilder(Localization.Pick("<b>LOGBOOK</b>\n\n", "<b>CUADERNO DE BITÁCORA</b>\n\n"));
            void Line(string english, string spanish, string value) =>
                text.Append(Localization.Pick(english, spanish)).Append(": ").Append(value).Append('\n');
            Line("Miles", "Millas", $"<b>{Miles(all.Miles)}</b>");
            Line("   under sail", "   a vela", Miles(all.sailMiles));
            Line("   under engine", "   a motor", Miles(all.motorMiles));
            Line("   on autopilot", "   con piloto automático", Miles(all.autopilotMiles));
            Line("   at night", "   de noche", Miles(all.nightMiles));
            Line("Time under way", "Tiempo navegando", Duration(all.hours));
            Line("Top speed", "Velocidad máxima", Knots(all.topSpeedKnots));
            Line("Strongest wind", "Viento máximo", Knots(all.topWindKnots));
            int next = book.NextMilestone();
            if (next > 0) Line("Next milestone", "Próximo hito", $"{next} M");
            text.Append(Localization.Pick("\n<b>Last trips</b>\n", "\n<b>Últimas salidas</b>\n"));
            if (book.trips.Count == 0) text.Append(Localization.Pick("None yet.\n", "Todavía ninguna.\n"));
            for (int i = book.trips.Count - 1; i >= 0 && i >= book.trips.Count - TripsShown; i--)
            {
                SailedLog trip = book.trips[i];
                text.Append($"{trip.started}   {Miles(trip.Miles)}   {Duration(trip.hours)}");
                text.Append(trip.moored ? "\n" : Localization.Pick("   not moored\n", "   sin amarrar\n"));
            }
            return text.ToString();
        }

        public static string Miles(double miles) => Localization.Format($"{miles:0.0} M", $"{miles:0.0} M");

        private static string Knots(float knots) => Localization.Format($"{knots:0.0} kn", $"{knots:0.0} kn");

        private static string Duration(double hours)
        {
            int minutes = (int)(hours * 60.0);
            return $"{minutes / 60} h {minutes % 60:00} min";
        }
    }
}
