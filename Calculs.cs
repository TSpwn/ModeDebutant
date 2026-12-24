using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ModeDebutant {

    /// <summary>
    /// Les calculs « purs » du plugin : aucun matériel, aucun écran, aucun
    /// appel à N.I.N.A. — des nombres en entrée, des nombres en sortie.
    /// Rangés ici pour être relus (et testés) sans rien brancher.
    /// </summary>
    public static class Calculs {

        /// <summary>
        /// Latitude ET longitude à zéro : personne n'observe de là (c'est en
        /// plein océan), le lieu n'a donc jamais été réglé dans N.I.N.A.
        /// </summary>
        public static bool SansLieu(double latitude, double longitude) =>
            Math.Abs(latitude) < 0.001 && Math.Abs(longitude) < 0.001;

        // ------------------------------------------------------------------
        // Lecture tolérante des nombres tapés par l'utilisateur
        // ------------------------------------------------------------------

        /// <summary>
        /// Lit un nombre (virgule française acceptée, zéro et négatifs
        /// compris). Texte vide ou illisible = la valeur par défaut.
        /// </summary>
        public static double Nombre(string texte, double defaut) {
            texte = texte?.Trim().Replace(',', '.');
            return double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                && !double.IsNaN(d) && !double.IsInfinity(d) ? d : defaut;
        }

        // ------------------------------------------------------------------
        // Géométrie du ciel
        // ------------------------------------------------------------------

        /// <summary>Écart angulaire entre deux points du ciel, en degrés.</summary>
        public static double SeparationDegres(double ra1Deg, double dec1Deg, double ra2Deg, double dec2Deg) {
            double versRadians = Math.PI / 180.0;
            double d1 = dec1Deg * versRadians, d2 = dec2Deg * versRadians;
            double cosSep = Math.Sin(d1) * Math.Sin(d2) + Math.Cos(d1) * Math.Cos(d2) * Math.Cos((ra1Deg - ra2Deg) * versRadians);
            return Math.Acos(Math.Max(-1.0, Math.Min(1.0, cosSep))) / versRadians;
        }

        /// <summary>
        /// Hauteur et azimut (degrés) d'un point du ciel, pour un temps
        /// sidéral local (heures) et une latitude (degrés).
        /// Azimut compté depuis le NORD vers l'est : 0 = nord, 90 = est,
        /// 180 = sud, 270 = ouest. Sans réfraction (négligeable ici : sert
        /// à dire « dans la fenêtre / hors fenêtre », pas à pointer).
        /// </summary>
        public static void HauteurAzimut(double raDeg, double decDeg, double tempsSideralHeures, double latitudeDeg,
            out double hauteurDeg, out double azimutDeg) {
            double versRadians = Math.PI / 180.0;
            double angleHoraire = (tempsSideralHeures * 15.0 - raDeg) * versRadians;
            double dec = decDeg * versRadians, lat = latitudeDeg * versRadians;

            double sinHauteur = Math.Sin(dec) * Math.Sin(lat) + Math.Cos(dec) * Math.Cos(lat) * Math.Cos(angleHoraire);
            hauteurDeg = Math.Asin(Math.Max(-1.0, Math.Min(1.0, sinHauteur))) / versRadians;

            double az = Math.Atan2(
                -Math.Sin(angleHoraire) * Math.Cos(dec),
                Math.Sin(dec) * Math.Cos(lat) - Math.Cos(dec) * Math.Cos(angleHoraire) * Math.Sin(lat)) / versRadians;
            azimutDeg = Normaliser360(az);
        }

        /// <summary>Le ciel tourne un peu plus vite que nos montres : en une
        /// heure, le temps sidéral avance d'une heure et 10 secondes.</summary>
        public const double HeuresSideralesParHeure = 1.00273790935;

        /// <summary>
        /// Dans combien de minutes un astre quitte-t-il une zone du ciel ?
        /// (la dernière minute où il y est encore ; null = il y reste pendant
        /// toute la durée étudiée, 24 h au plus)
        /// </summary>
        /// <param name="dedans">Reçoit l'azimut puis la hauteur.</param>
        public static int? MinutesAvantSortie(double raDeg, double decDeg, double tempsSideralHeures, double latitudeDeg,
            double minutesMax, Func<double, double, bool> dedans) {
            for (int m = 1; m <= Math.Min(minutesMax, 24 * 60); m++) {
                HauteurAzimut(raDeg, decDeg, tempsSideralHeures + HeuresSideralesParHeure * m / 60.0, latitudeDeg,
                    out double hauteur, out double azimut);
                if (!dedans(azimut, hauteur)) { return m - 1; }
            }
            return null;
        }

        /// <summary>
        /// De combien la monture a tourné dans le ciel entre deux lectures, en
        /// degrés. Passer de 359,9° à 0° au nord ne fait que 0,1°, et près du
        /// zénith un grand écart d'azimut n'est qu'un tout petit déplacement.
        /// </summary>
        public static double DeplacementCiel(double azimutAvant, double hauteurAvant, double azimut, double hauteur) {
            double tour = Normaliser360(azimut - azimutAvant);
            double ecartAzimut = Math.Min(tour, 360 - tour);
            double hauteurMoyenne = (hauteurAvant + hauteur) / 2 * Math.PI / 180;
            return ecartAzimut * Math.Abs(Math.Cos(hauteurMoyenne)) + Math.Abs(hauteur - hauteurAvant);
        }

        /// <summary>Ramène un angle dans [0 ; 360[.</summary>
        public static double Normaliser360(double degres) {
            double r = degres % 360.0;
            if (r < 0) { r += 360.0; }
            return r >= 360.0 ? 0.0 : r; // −0,00000000000001° + 360 s'arrondit à 360
        }

        /// <summary>
        /// Le point (azimut, hauteur) est-il dans la « fenêtre de ciel » ?
        /// La fenêtre va de azimutDe à azimutA EN TOURNANT VERS L'EST
        /// (sens des aiguilles d'une montre vu de dessus) : « 309 → 0 »
        /// couvre le nord-ouest jusqu'au nord, en passant par 359°.
        /// « 0 → 360 » (ou deux valeurs égales) = tout le tour d'horizon.
        /// </summary>
        public static bool DansFenetre(double azimutDeg, double hauteurDeg,
            double azimutDe, double azimutA, double hauteurMin, double hauteurMax) {
            if (hauteurDeg < hauteurMin || hauteurDeg > hauteurMax) { return false; }

            double tour = Math.Abs(azimutA - azimutDe);
            if (tour < 0.001 || Math.Abs(tour - 360.0) < 0.001) { return true; } // tout l'horizon

            double az = Normaliser360(azimutDeg), de = Normaliser360(azimutDe), a = Normaliser360(azimutA);
            return de <= a ? (az >= de && az <= a)     // fenêtre « simple » : 90 → 180
                           : (az >= de || az <= a);    // fenêtre à cheval sur le nord : 309 → 0
        }

        // ------------------------------------------------------------------
        // Repères de qualité d'une série (verdict « photo validée »)
        //
        // Avant : on comparait chaque photo au RECORD de la série (plus petit
        // HFR, plus grand nombre d'étoiles). Un seul record aberrant — un HFR
        // minuscule mesuré sur trois étoiles à travers un nuage, un pic
        // d'étoiles dû à des pixels chauds — et toutes les photos suivantes
        // passaient à l'orange jusqu'au matin, alertes téléphone comprises.
        //
        // Maintenant : le repère est la MÉDIANE DES 5 MEILLEURES. Une ou deux
        // valeurs folles ne comptent plus, et le repère n'« oublie » jamais
        // le beau ciel du début de nuit (il ne redescend pas si les nuages
        // s'installent). Avec très peu de photos, on retombe sur le record,
        // comme avant.
        // ------------------------------------------------------------------

        /// <summary>Repère « petit = bien » (HFR) : médiane des 5 plus PETITES
        /// valeurs. NaN si la liste est vide.</summary>
        public static double ReferenceBasse(IEnumerable<double> valeurs) {
            var tri = valeurs.Where(v => !double.IsNaN(v)).OrderBy(v => v).Take(5).ToList();
            return tri.Count == 0 ? double.NaN : tri[(tri.Count - 1) / 2];
        }

        /// <summary>Repère « grand = bien » (nombre d'étoiles) : médiane des
        /// 5 plus GRANDES valeurs. 0 si la liste est vide.</summary>
        public static int ReferenceHaute(IEnumerable<int> valeurs) {
            var tri = valeurs.OrderByDescending(v => v).Take(5).ToList();
            return tri.Count == 0 ? 0 : tri[(tri.Count - 1) / 2];
        }
    }
}
