using NINA.Profile;
using NINA.Profile.Interfaces;
using System;
using System.Globalization;

namespace ModeDebutant {

    /// <summary>
    /// Ce que le plugin demande à Internet au sujet du lieu : la météo et le
    /// nom de la ville. Deux règles :
    ///  - on n'envoie jamais la position exacte, seulement arrondie à 0,1°
    ///    (une dizaine de kilomètres) : largement assez pour les nuages ;
    ///  - une case de la page d'options permet de ne rien demander du tout.
    /// </summary>
    public static class InfosDuLieu {

        public const string Reglage = "InfosDuLieuParInternet";

        public static bool Autorisees(IPluginOptionsAccessor reglages) => reglages.GetValueBoolean(Reglage, true);

        /// <summary>45,50884 → « 45.5 » (avec un point, comme le veulent ces services).</summary>
        public static string Arrondir(double degres) =>
            Math.Round(degres, 1).ToString("0.0", CultureInfo.InvariantCulture);
    }
}
