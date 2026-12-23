namespace ModeDebutant {

    /// <summary>
    /// Le nom sous lequel le plugin se présente aux services Internet qu'il
    /// interroge (météo, altitude, alertes) : son nom et sa version, rien
    /// d'autre. La version suit celle du plugin toute seule.
    /// </summary>
    internal static class CarteDeVisite {
        public static string PourInternet { get; } =
            "ModeDebutant-NINA-Plugin/" + typeof(CarteDeVisite).Assembly.GetName().Version.ToString(3);
    }
}
