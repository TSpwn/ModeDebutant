using System;
using System.Globalization;
using System.Threading;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La géométrie du ciel (Calculs.cs), comparée à des valeurs publiées
    /// (Jean Meeus, « Astronomical Algorithms ») et à un second calcul écrit
    /// autrement (des vecteurs que l'on fait tourner).
    /// </summary>
    public class CalculsCielTests {

        // ---- La monture bouge-t-elle ? --------------------------------

        [Theory]
        [InlineData(359.999, 47, 0.001, 47, false)]   // suivi, passage du nord
        [InlineData(0.001, 47, 359.999, 47, false)]   // le même, dans l'autre sens
        [InlineData(180, 89.9, 181, 89.9, false)]     // suivi tout près du zénith
        [InlineData(359.9, 30, 0.1, 30, true)]        // vrai déplacement par le nord
        [InlineData(120, 30, 120.05, 30, true)]
        [InlineData(120, 30, 120, 30.05, true)]
        [InlineData(120, 30, 120, 30, false)]
        public void Seul_un_vrai_deplacement_compte_comme_un_mouvement(double az1, double h1, double az2, double h2, bool bouge) {
            Assert.Equal(bouge, Calculs.DeplacementCiel(az1, h1, az2, h2) > 0.02);
        }

        // ---- Lecture des nombres --------------------------------------

        [Theory]
        [InlineData("12", 12)]
        [InlineData("  12,5 ", 12.5)]
        [InlineData("12.5", 12.5)]
        [InlineData("0", 0)]
        [InlineData("-10", -10)]
        [InlineData("-7,25", -7.25)]
        [InlineData("", 99)]
        [InlineData(null, 99)]
        [InlineData("abc", 99)]
        [InlineData("12°", 99)]
        [InlineData("1,234.5", 99)]
        [InlineData("NaN", 99)]
        [InlineData("Infinity", 99)]
        public void Un_nombre_tape_est_lu_a_la_francaise_comme_a_l_anglaise(string texte, double attendu) {
            // Le même résultat quel que soit le Windows de l'utilisateur
            var avant = Thread.CurrentThread.CurrentCulture;
            try {
                foreach (var culture in new[] { "fr-FR", "fr-CA", "en-US", "de-DE", "ar-SA" }) {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                    Assert.Equal(attendu, Calculs.Nombre(texte, 99));
                }
            } finally {
                Thread.CurrentThread.CurrentCulture = avant;
            }
        }

        // ---- Séparation ------------------------------------------------

        [Fact]
        public void La_separation_Arcturus_Epi_est_celle_du_livre_de_Meeus() {
            // Exemple 17.a : 32,7930°
            Assert.Equal(32.7930, Calculs.SeparationDegres(213.9154, 19.1825, 201.2983, -11.1614), 3);
        }

        [Theory]
        [InlineData(10, 20, 10, 20, 0)]          // le même point (l'arrondi ne doit pas donner « pas un nombre »)
        [InlineData(0, 90, 123, 90, 0)]          // au pôle, l'ascension droite ne compte plus
        [InlineData(0, 90, 0, -90, 180)]         // d'un pôle à l'autre
        [InlineData(0, 0, 180, 0, 180)]          // points opposés
        [InlineData(359.5, 0, 0.5, 0, 1)]        // de part et d'autre de 0 h
        [InlineData(45, 30, 45, -30, 60)]
        public void La_separation_est_juste_dans_les_cas_particuliers(double ra1, double dec1, double ra2, double dec2, double attendu) {
            Assert.Equal(attendu, Calculs.SeparationDegres(ra1, dec1, ra2, dec2), 6);
            Assert.Equal(attendu, Calculs.SeparationDegres(ra2, dec2, ra1, dec1), 6);
        }

        // ---- Hauteur et azimut ------------------------------------------

        [Fact]
        public void Venus_vue_de_Washington_est_ou_dit_le_livre_de_Meeus() {
            // Exemple 13.b : 10 avril 1987, 19 h 21 TU, observatoire naval.
            // Azimut 68,0337° compté depuis le SUD vers l'ouest, donc
            // 248,0337° depuis le nord ; hauteur 15,1249°.
            double ra = (23 + 9 / 60.0 + 16.641 / 3600) * 15;
            double dec = -(6 + 43 / 60.0 + 11.61 / 3600);
            double siderealGreenwich = 8 + 34 / 60.0 + 56.853 / 3600;
            double siderealLocal = siderealGreenwich - (77 + 3 / 60.0 + 56 / 3600.0) / 15;
            double latitude = 38 + 55 / 60.0 + 17 / 3600.0;

            Calculs.HauteurAzimut(ra, dec, siderealLocal, latitude, out double hauteur, out double azimut);

            Assert.Equal(15.1249, hauteur, 3);
            Assert.Equal(248.0337, azimut, 3);
        }

        [Theory]
        // Au méridien : hauteur = 90 − |latitude − déclinaison|
        [InlineData(45, 20, 0, 65, 180)]         // hémisphère nord, plein sud
        [InlineData(45, 70, 0, 65, 0)]           // plus au nord que le zénith : plein nord
        [InlineData(-33.87, -60, 0, 63.87, 180)] // Sydney, la Croix du Sud : plein sud
        [InlineData(-33.87, 0, 0, 56.13, 0)]     // Sydney, l'équateur céleste : plein NORD
        [InlineData(-33.87, 40, 0, 16.13, 0)]    // Sydney, un objet boréal, bas au nord
        // L'équateur céleste se lève plein est et se couche plein ouest, partout
        [InlineData(45, 0, -6, 0, 90)]
        [InlineData(45, 0, 6, 0, 270)]
        [InlineData(-33.87, 0, -6, 0, 90)]
        [InlineData(-33.87, 0, 6, 0, 270)]
        public void Un_objet_est_ou_on_l_attend(double latitude, double dec, double angleHoraire, double hauteurAttendue, double azimutAttendu) {
            const double raHeures = 3;
            Calculs.HauteurAzimut(raHeures * 15, dec, raHeures + angleHoraire, latitude, out double hauteur, out double azimut);
            Assert.Equal(hauteurAttendue, hauteur, 6);
            Assert.Equal(0, EcartCercle(azimutAttendu, azimut), 6);
        }

        [Fact]
        public void Au_pole_nord_les_objets_tournent_sans_monter_ni_descendre() {
            for (double tsl = 0; tsl < 24; tsl += 1.5) {
                Calculs.HauteurAzimut(80, 35, tsl, 90, out double hauteur, out double azimut);
                Assert.Equal(35, hauteur, 6);
                Assert.InRange(azimut, 0, 360);
            }
        }

        [Fact]
        public void L_etoile_polaire_est_a_la_hauteur_de_la_latitude() {
            for (double tsl = 0; tsl < 24; tsl += 1) {
                Calculs.HauteurAzimut(0, 90, tsl, 45.5, out double hauteur, out double azimut);
                Assert.Equal(45.5, hauteur, 6);
                Assert.Equal(0, EcartCercle(0, azimut), 6);
            }
        }

        [Fact]
        public void Partout_et_a_toute_heure_un_second_calcul_donne_la_meme_chose() {
            for (double latitude = -88; latitude <= 88; latitude += 22) {
                for (double dec = -85; dec <= 85; dec += 17) {
                    for (double tsl = 0; tsl < 24; tsl += 1.7) {
                        const double ra = 123.4;
                        Calculs.HauteurAzimut(ra, dec, tsl, latitude, out double hauteur, out double azimut);
                        ParVecteurs(ra, dec, tsl, latitude, out double hauteurBis, out double azimutBis);
                        Assert.Equal(hauteurBis, hauteur, 5);
                        Assert.Equal(0, EcartCercle(azimutBis, azimut) * Math.Cos(hauteur * Math.PI / 180), 5);
                    }
                }
            }
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(360, 0)]
        [InlineData(725, 5)]
        [InlineData(-10, 350)]
        [InlineData(-370, 350)]
        public void Un_angle_est_ramene_entre_0_et_360(double angle, double attendu) {
            Assert.Equal(attendu, Calculs.Normaliser360(angle), 9);
        }

        [Fact]
        public void Un_angle_negatif_minuscule_ne_donne_pas_360() {
            // Un objet pile au nord sort du calcul avec −0,00000000000001° :
            // « 360 » le faisait sortir d'une fenêtre « 0 → 90 »
            Assert.InRange(Calculs.Normaliser360(-1e-14), 0, 359.9999);
            Assert.True(Calculs.DansFenetre(-1e-14, 40, 0, 90, 15, 90));
        }

        // ---- La fenêtre de ciel -----------------------------------------

        [Theory]
        // Fenêtre simple, de l'est au sud
        [InlineData(90, 180, 135, 40, true)]
        [InlineData(90, 180, 90, 40, true)]
        [InlineData(90, 180, 180, 40, true)]
        [InlineData(90, 180, 89.9, 40, false)]
        [InlineData(90, 180, 270, 40, false)]
        // À cheval sur le nord : 309 → 0, et 309 → 20
        [InlineData(309, 0, 330, 40, true)]
        [InlineData(309, 0, 359.99, 40, true)]
        [InlineData(309, 0, 0, 40, true)]
        [InlineData(309, 0, 0.1, 40, false)]
        [InlineData(309, 0, 308.9, 40, false)]
        [InlineData(309, 20, 5, 40, true)]
        [InlineData(309, 20, 180, 40, false)]
        [InlineData(309, 360, 330, 40, true)]    // « 360 » et « 0 » disent la même chose
        [InlineData(309, 360, 10, 40, false)]
        [InlineData(-51, 0, 330, 40, true)]      // −51 = 309
        // Tout l'horizon
        [InlineData(0, 360, 222, 40, true)]
        [InlineData(100, 100, 222, 40, true)]
        // Trop bas, trop haut, et pile sur les bords
        [InlineData(0, 360, 222, 14.9, false)]
        [InlineData(0, 360, 222, 15, true)]
        [InlineData(0, 360, 222, 70, true)]
        [InlineData(0, 360, 222, 70.1, false)]
        public void La_fenetre_de_ciel_sait_ce_qui_est_dedans(double de, double a, double azimut, double hauteur, bool dedans) {
            Assert.Equal(dedans, Calculs.DansFenetre(azimut, hauteur, de, a, 15, 70));
        }

        // ---- Les repères de qualité --------------------------------------

        [Fact]
        public void Un_record_aberrant_ne_devient_pas_le_repere() {
            Assert.Equal(2.2, Calculs.ReferenceBasse(new[] { 0.3, 2.1, 2.2, 2.3, 2.4, 5.0, 6.0 }));
            Assert.Equal(300, Calculs.ReferenceHaute(new[] { 9000, 310, 300, 290, 280, 50, 10 }));
        }

        [Fact]
        public void Les_reperes_restent_sages_avec_peu_ou_pas_de_photos() {
            Assert.True(double.IsNaN(Calculs.ReferenceBasse(new double[0])));
            Assert.True(double.IsNaN(Calculs.ReferenceBasse(new[] { double.NaN, double.NaN })));
            Assert.Equal(2.5, Calculs.ReferenceBasse(new[] { double.NaN, 2.5 }));
            Assert.Equal(2.0, Calculs.ReferenceBasse(new[] { 3.0, 2.0 }));
            Assert.Equal(0, Calculs.ReferenceHaute(new int[0]));
            Assert.Equal(120, Calculs.ReferenceHaute(new[] { 100, 120 }));
        }

        [Fact]
        public void Le_repere_n_oublie_pas_le_beau_ciel_du_debut_de_nuit() {
            // Cinq belles photos, puis cinquante dans les nuages
            var hfr = new double[55];
            for (int i = 0; i < hfr.Length; i++) { hfr[i] = i < 5 ? 2.0 + i * 0.1 : 6.0; }
            Assert.Equal(2.2, Calculs.ReferenceBasse(hfr), 9);
        }

        // ---- Outils ------------------------------------------------------

        private static double EcartCercle(double a, double b) {
            double e = Math.Abs(a - b) % 360;
            return Math.Min(e, 360 - e);
        }

        /// <summary>Le même calcul, écrit autrement : on place l'étoile sur
        /// une sphère, puis on projette sur « nord », « est » et « haut ».</summary>
        private static void ParVecteurs(double raDeg, double decDeg, double tslHeures, double latDeg, out double hauteur, out double azimut) {
            double r = Math.PI / 180, ra = raDeg * r, dec = decDeg * r, zenith = tslHeures * 15 * r, lat = latDeg * r;
            double x = Math.Cos(dec) * Math.Cos(ra), y = Math.Cos(dec) * Math.Sin(ra), z = Math.Sin(dec);
            double haut = x * Math.Cos(lat) * Math.Cos(zenith) + y * Math.Cos(lat) * Math.Sin(zenith) + z * Math.Sin(lat);
            double est = -x * Math.Sin(zenith) + y * Math.Cos(zenith);
            double nord = -x * Math.Sin(lat) * Math.Cos(zenith) - y * Math.Sin(lat) * Math.Sin(zenith) + z * Math.Cos(lat);
            hauteur = Math.Atan2(haut, Math.Sqrt(est * est + nord * nord)) / r;
            azimut = Math.Atan2(est, nord) / r;
        }
    }
}
