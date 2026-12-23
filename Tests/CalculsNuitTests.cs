using ModeDebutant.Sequenceur;
using System;
using System.Linq;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La nuit étudiée et le passage d'une cible dans la fenêtre de ciel
    /// (CalculsNuit.cs). Le Soleil et le temps sidéral viennent ici d'une
    /// formule simple (« Astronomical Almanac », précise à 0,01°) : ces
    /// tests tournent donc aussi sans N.I.N.A.
    /// </summary>
    public class CalculsNuitTests {

        private const double LatMontreal = 45.5, LonMontreal = -73.6;

        private static NuitEtudiee Nuit(DateTime maintenant, double lat, double lon, double heuresMax = 16, TimeZoneInfo fuseau = null) {
            fuseau ??= TimeZoneInfo.Utc;
            return CalculsNuit.PreparerNuit(maintenant, lat, heuresMax,
                t => CielSimple.HauteurSoleil(CielSimple.EnUtc(t, fuseau), lat, lon),
                t => CielSimple.TempsSideral(CielSimple.EnUtc(t, fuseau), lon), fuseau);
        }

        private static DateTime Utc(int annee, int mois, int jour, int heure, int minute = 0)
            => new DateTime(annee, mois, jour, heure, minute, 0, DateTimeKind.Utc);

        private static FenetreCiel Fenetre(double de, double a, double min = 15, double max = 90)
            => new FenetreCiel { Active = true, AzimutDe = de, AzimutA = a, HauteurMin = min, HauteurMax = max };

        // ---- La nuit étudiée ---------------------------------------------

        [Fact]
        public void En_plein_jour_la_nuit_commence_au_crepuscule_et_finit_a_l_aube() {
            // Montréal, 21 mars, midi heure d'hiver (17 h TU)
            var maintenant = Utc(2026, 3, 21, 17);
            var nuit = Nuit(maintenant, LatMontreal, LonMontreal);

            Assert.False(nuit.CommenceMaintenant);
            Assert.True(nuit.FinitALAube);
            // Soleil sous −12° au premier instant, mais pas dix minutes avant
            Assert.True(CielSimple.HauteurSoleil(nuit.Instants[0], LatMontreal, LonMontreal) < -12);
            Assert.True(CielSimple.HauteurSoleil(nuit.Instants[0].AddMinutes(-10), LatMontreal, LonMontreal) >= -12);
            // Toute la nuit est noire, et la fin est à moins d'un pas de l'aube
            Assert.All(nuit.Instants.Take(nuit.Instants.Length - 1),
                t => Assert.True(CielSimple.HauteurSoleil(t, LatMontreal, LonMontreal) < -12));
            Assert.True(CielSimple.HauteurSoleil(nuit.Instants.Last().AddMinutes(20), LatMontreal, LonMontreal) >= -12);
            // Équinoxe : 12 h de jour, donc un peu moins de 10 h de nuit noire
            Assert.InRange((nuit.Instants.Last() - nuit.Instants[0]).TotalHours, 9, 10);
        }

        [Fact]
        public void En_pleine_nuit_on_etudie_des_maintenant_en_passant_minuit() {
            var maintenant = Utc(2026, 12, 31, 23, 50);
            var nuit = Nuit(maintenant, 48.8, 0); // il est minuit moins dix à Paris-Greenwich
            Assert.True(nuit.CommenceMaintenant);
            Assert.Equal(maintenant, nuit.Instants[0]);
            Assert.Equal(2027, nuit.Instants[1].Year);
            Assert.True(nuit.FinitALAube);
        }

        [Fact]
        public void La_nuit_etudiee_est_coupee_a_la_duree_demandee() {
            var nuit = Nuit(Utc(2026, 12, 21, 23), 48.8, 0, heuresMax: 6);
            Assert.False(nuit.FinitALAube);
            Assert.Equal(6, (nuit.Instants.Last() - nuit.Instants[0]).TotalHours, 6);
        }

        [Fact]
        public void En_ete_tres_au_nord_il_n_y_a_pas_de_nuit_noire_et_rien_ne_casse() {
            // Stockholm au solstice : le Soleil ne descend qu'à −7°
            var maintenant = Utc(2026, 6, 21, 20);
            var nuit = Nuit(maintenant, 59.3, 18, heuresMax: 6);
            Assert.True(nuit.CommenceMaintenant);      // faute de nuit : les heures qui viennent
            Assert.False(nuit.FinitALAube);
            Assert.Equal(maintenant, nuit.Instants[0]);
            Assert.Equal(25, nuit.Instants.Length);    // 6 h, un instant tous les quarts d'heure
        }

        [Fact]
        public void Au_pole_en_hiver_la_nuit_n_a_pas_de_fin() {
            var nuit = Nuit(Utc(2026, 12, 21, 12), 89, 0, heuresMax: 16);
            Assert.True(nuit.CommenceMaintenant);
            Assert.False(nuit.FinitALAube);
        }

        [Fact]
        public void Dans_l_hemisphere_sud_la_longue_nuit_est_en_juin() {
            double Duree(int mois) {
                var n = Nuit(Utc(2026, mois, 21, 2), -33.87, 151.2); // midi à Sydney
                return (n.Instants.Last() - n.Instants[0]).TotalHours;
            }
            Assert.True(Duree(6) > Duree(12) + 3);
        }

        [Fact]
        public void Le_temps_sideral_deduit_suit_le_vrai_temps_sideral() {
            var nuit = Nuit(Utc(2026, 1, 15, 17), LatMontreal, LonMontreal);
            for (int i = 0; i < nuit.Instants.Length; i++) {
                double ecart = (nuit.TempsSideral[i] - CielSimple.TempsSideral(nuit.Instants[i], LonMontreal)) % 24;
                if (ecart > 12) { ecart -= 24; }
                if (ecart < -12) { ecart += 24; }
                Assert.InRange(ecart, -0.0005, 0.0005); // moins de 2 secondes
            }
        }

        // ---- Le changement d'heure ---------------------------------------

        [Theory]
        [InlineData(2026, 3, 28)]   // la nuit où l'on avance les pendules à Paris
        [InlineData(2026, 10, 24)]  // la nuit où on les recule
        public void La_nuit_du_changement_d_heure_reste_juste(int annee, int mois, int jour) {
            var paris = TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");
            var maintenant = new DateTime(annee, mois, jour, 22, 0, 0); // heure de Paris
            var nuit = Nuit(maintenant, 48.8, 2.3, 16, paris);
            var utc = nuit.Instants.Select(t => CielSimple.EnUtc(t, paris)).ToArray();

            Assert.True(nuit.CommenceMaintenant);
            Assert.True(nuit.FinitALAube);
            // Aucune heure qui n'existe pas (2 h 15 le matin du 29 mars)
            Assert.DoesNotContain(nuit.Instants, t => paris.IsInvalidTime(t));
            // L'aube annoncée est la vraie aube
            Assert.True(CielSimple.HauteurSoleil(utc.Last().AddMinutes(20), 48.8, 2.3) >= -12);
            Assert.True(CielSimple.HauteurSoleil(utc.Last(), 48.8, 2.3) < -11);
            // Et le ciel tourne au même rythme que les heures affichées
            for (int i = 0; i < utc.Length; i++) {
                if (paris.IsAmbiguousTime(nuit.Instants[i])) { continue; } // « 2 h 15 » existe deux fois
                double ecart = (nuit.TempsSideral[i] - CielSimple.TempsSideral(utc[i], 2.3)) % 24;
                if (ecart > 12) { ecart -= 24; }
                if (ecart < -12) { ecart += 24; }
                Assert.InRange(ecart, -0.001, 0.001);
            }
        }

        // ---- Le passage dans la fenêtre ------------------------------------

        /// <summary>Une nuit inventée : temps sidéral de départ choisi, un
        /// instant tous les quarts d'heure à partir de 21 h.</summary>
        private static NuitEtudiee NuitInventee(double tslDepart, double heures, double lat = 45, bool aube = true, bool maintenant = false) {
            int nb = (int)(heures * 4) + 1;
            return new NuitEtudiee {
                Instants = Enumerable.Range(0, nb).Select(i => new DateTime(2026, 1, 1, 21, 0, 0).AddMinutes(15 * i)).ToArray(),
                TempsSideral = Enumerable.Range(0, nb).Select(i => tslDepart + i * 0.25 * CalculsNuit.HeuresSideralesParHeure).ToArray(),
                Latitude = lat, PasMinutes = 15, FinitALAube = aube, CommenceMaintenant = maintenant
            };
        }

        [Fact]
        public void Une_cible_traverse_une_fenetre_au_sud() {
            // Cible à l'équateur céleste (ascension droite 5 h), balcon plein
            // sud de 150° à 210°. À 45° de latitude, l'azimut 150° est
            // atteint quand tan(H) = sin(45°)·tan(30°) : 22,2°, soit 1 h 29.
            var nuit = NuitInventee(tslDepart: 1, heures: 10);
            var passage = CalculsNuit.ChercherPassage(nuit, 75, 0, Fenetre(150, 210));

            Assert.True(passage.Existe);
            Assert.False(passage.DesLeDebut);
            Assert.False(passage.JusquALaFin);
            Assert.InRange(passage.Minutes, 2 * 89 - 30, 2 * 89);
            // Milieu du passage = passage au méridien, 4 h sidérales après 21 h
            var milieu = passage.Entree.AddMinutes(passage.Minutes / 2.0);
            Assert.InRange((milieu - new DateTime(2026, 1, 2, 0, 59, 0)).TotalMinutes, -10, 10);
            Assert.InRange(passage.HauteurMoyenne, 40, 45);
        }

        [Fact]
        public void Une_cible_circumpolaire_reste_dans_une_fenetre_au_nord_qui_passe_par_0() {
            // Déclinaison 85°, vue de 45° : jamais à plus de 7,1° du nord
            var nuit = NuitInventee(0, 10);
            var passage = CalculsNuit.ChercherPassage(nuit, 0, 85, Fenetre(309, 20));
            Assert.True(passage.DesLeDebut && passage.JusquALaFin);
            Assert.Equal(600, passage.Minutes);
            // La même, coupée au nord pile : 6 h du mauvais côté, 4 h du bon
            var moitie = CalculsNuit.ChercherPassage(NuitInventee(18, 10), 0, 85, Fenetre(309, 0));
            Assert.InRange(moitie.Minutes, 225, 240);
            Assert.True(moitie.JusquALaFin && !moitie.DesLeDebut);
        }

        [Fact]
        public void Une_cible_jamais_levee_ne_passe_pas() {
            var nuit = NuitInventee(0, 10);
            var passage = CalculsNuit.ChercherPassage(nuit, 0, -80, Fenetre(0, 360));
            Assert.False(passage.Existe);
            Assert.Equal(Langue.T("🚫 ne passe pas dans votre fenêtre de ciel cette nuit"), CalculsNuit.DecrirePassage(passage, nuit));
        }

        [Fact]
        public void De_deux_passages_on_garde_le_plus_long() {
            // Vue de 45°, une étoile de déclinaison 60° passe près du zénith.
            // Une fenêtre « entre 20° et 70° » la voit monter, la perd au
            // zénith, puis la revoit descendre plus longtemps.
            var nuit = NuitInventee(tslDepart: 20, heures: 12);
            var passage = CalculsNuit.ChercherPassage(nuit, 0, 60, Fenetre(0, 360, 20, 70));
            Assert.True(passage.Existe);
            Assert.True(passage.Entree > nuit.Instants[0].AddHours(4), "le long passage est le second");
            Assert.True(passage.JusquALaFin);
        }

        [Fact]
        public void Le_passage_est_raconte_avec_les_bonnes_heures() {
            var nuit = NuitInventee(0, 10);
            var passage = new Passage { Existe = true, Entree = nuit.Instants[6], Sortie = nuit.Instants[15], Minutes = 135 };
            Assert.Equal(Langue.T("🏠 dans votre fenêtre ") + Langue.T("à partir de ") + "22h30, " + Langue.T("jusqu'à ") + "0h45 (2 h 15)",
                CalculsNuit.DecrirePassage(passage, nuit));

            var toute = new Passage { Existe = true, Entree = nuit.Instants[0], Sortie = nuit.Instants.Last(), Minutes = 600, DesLeDebut = true, JusquALaFin = true };
            Assert.Contains(Langue.T("dès la nuit tombée (") + "21h00)", CalculsNuit.DecrirePassage(toute, nuit));
            Assert.Contains(Langue.T("jusqu'à l'aube"), CalculsNuit.DecrirePassage(toute, nuit));
            nuit.CommenceMaintenant = true;
            nuit.FinitALAube = false;
            Assert.Contains(Langue.T("dès maintenant"), CalculsNuit.DecrirePassage(toute, nuit));
            Assert.Contains(Langue.T("jusqu'à ") + "7h00", CalculsNuit.DecrirePassage(toute, nuit));
        }

        // ---- La sortie de fenêtre pendant une série -------------------------

        [Fact]
        public void On_sait_quand_la_cible_sortira_de_la_fenetre() {
            // Cible au méridien, fenêtre 150° → 210° : dehors après 1 h 29
            double? reste = CalculsNuit.MinutesAvantSortie(75, 0, 5, 45, Fenetre(150, 210), 600);
            Assert.True(reste.HasValue);
            Assert.InRange(reste.Value, 80, 89);
            // Une série plus courte tient dans la fenêtre
            Assert.Null(CalculsNuit.MinutesAvantSortie(75, 0, 5, 45, Fenetre(150, 210), 60));
            // Une cible qui n'en sort jamais, même sur une durée absurde
            Assert.Null(CalculsNuit.MinutesAvantSortie(0, 85, 5, 45, Fenetre(309, 20), 1e6));
        }

        [Fact]
        public void Une_cible_qui_se_couche_sort_par_le_bas() {
            // Équateur céleste vu de 45° : 15° de haut 4 h 34 après le méridien
            double? reste = CalculsNuit.MinutesAvantSortie(75, 0, 5, 45, Fenetre(0, 360), 600);
            Assert.InRange(reste.Value, 264, 274);
        }

        // ---- L'heure qu'il sera --------------------------------------------

        [Fact]
        public void L_heure_de_fin_tient_compte_du_changement_d_heure() {
            var paris = TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");
            // 29 mars 2026 : à 2 h, il est 3 h
            var soir = new DateTime(2026, 3, 29, 0, 0, 0);
            Assert.Equal(new DateTime(2026, 3, 29, 6, 0, 0), CalculsNuit.HeureDans(soir, 5 * 60, paris));
            Assert.Equal(5 * 60, CalculsNuit.MinutesEntre(soir, new DateTime(2026, 3, 29, 6, 0, 0), paris), 6);
            // 25 octobre 2026 : à 3 h, il est 2 h
            soir = new DateTime(2026, 10, 25, 0, 0, 0);
            Assert.Equal(new DateTime(2026, 10, 25, 4, 0, 0), CalculsNuit.HeureDans(soir, 5 * 60, paris));
            // Un soir ordinaire
            Assert.Equal(new DateTime(2026, 5, 2, 1, 30, 0), CalculsNuit.HeureDans(new DateTime(2026, 5, 1, 22, 0, 0), 210, paris));
        }

        [Theory]
        [InlineData(0, "nord")]
        [InlineData(22, "nord")]
        [InlineData(23, "nord-est")]
        [InlineData(90, "est")]
        [InlineData(180, "sud")]
        [InlineData(270, "ouest")]
        [InlineData(338, "nord")]
        [InlineData(-45, "nord-ouest")]
        [InlineData(360, "nord")]
        public void Une_direction_a_un_nom(double azimut, string nom) {
            Assert.Equal(Langue.T(nom), CalculsNuit.NomDirection(azimut));
        }
    }

    /// <summary>Soleil et temps sidéral par les formules courtes de
    /// l'« Astronomical Almanac » : indépendantes de N.I.N.A.</summary>
    internal static class CielSimple {

        public static DateTime EnUtc(DateTime t, TimeZoneInfo fuseau)
            => t.Kind == DateTimeKind.Utc ? t : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(t, DateTimeKind.Unspecified), fuseau);

        private static double Jours(DateTime utc) => (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;

        /// <summary>Temps sidéral local, en heures [0 ; 24[.</summary>
        public static double TempsSideral(DateTime utc, double longitude) {
            double h = (18.697374558 + 24.06570982441908 * Jours(utc) + longitude / 15) % 24;
            return h < 0 ? h + 24 : h;
        }

        public static double HauteurSoleil(DateTime utc, double latitude, double longitude) {
            double r = Math.PI / 180, n = Jours(utc);
            double g = (357.528 + 0.9856003 * n) * r;
            double longitudeSoleil = (280.460 + 0.9856474 * n + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * r;
            double obliquite = (23.439 - 0.0000004 * n) * r;
            double ra = Math.Atan2(Math.Cos(obliquite) * Math.Sin(longitudeSoleil), Math.Cos(longitudeSoleil));
            double dec = Math.Asin(Math.Sin(obliquite) * Math.Sin(longitudeSoleil));
            double angleHoraire = TempsSideral(utc, longitude) * 15 * r - ra;
            double lat = latitude * r;
            return Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(angleHoraire)) / r;
        }
    }
}
