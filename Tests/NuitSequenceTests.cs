using ModeDebutant.Sequenceur;
using NINA.Core.Enum;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>La nuit sans surveillance, sur la VRAIE série : nuages, buée,
    /// fenêtre de ciel, et les boutons qu'on touche à ce moment-là.</summary>
    public class NuitSequenceTests {

        /// <summary>Un ciel qui se couvre à la 6e photo.</summary>
        private static BancSequenceur Nuageux(int photos = 12, bool pause = true) {
            var banc = new BancSequenceur { Etoiles = n => n >= 6 && n <= 8 ? 0 : 100 };
            banc.Regler(v => { v.NbPhotosTexte = photos.ToString(); v.PoseSecondesTexte = "60"; v.PauseCielActive = pause; });
            return banc;
        }

        private static int Photos(BancSequenceur banc) => banc.Poses.Count;

        // ---- Les étoiles ----

        [Fact]
        public async Task Les_etoiles_partent_puis_reviennent() {
            using var banc = Nuageux();
            banc.EtoilesDEssai = n => n < 3 ? 0 : 90;
            string pendant = null;
            banc.PendantLaPause = t => pendant ??= banc.Lire(v => v.MessageSecurite);
            await banc.LancerEtFinir();

            Assert.Equal(12, Photos(banc));
            Assert.Equal(3, banc.PhotosDEssai);
            Assert.Equal(6, banc.TempsDePause.TotalMinutes, 1);
            Assert.StartsWith("⏸ Série en pause", pendant);
            Assert.Contains("nuages", pendant);
            Assert.Equal("", banc.Lire(v => v.MessageSecurite));
            // L'attente a lieu juste après la 3e photo vide
            Assert.Equal(8, Array.IndexOf(banc.OrdresRecus, "photo d'essai"));
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Sans_l_option_la_serie_continue_et_l_ecran_le_dit() {
            using var banc = Nuageux(8, pause: false);
            await banc.LancerEtFinir();
            Assert.Equal(8, Photos(banc));
            Assert.Equal(0, banc.PhotosDEssai);
            Assert.Contains("La série continue", banc.Lire(v => v.MessageSecurite));
        }

        [FactAvecNina]
        public async Task Les_etoiles_ne_reviennent_pas_la_nuit_se_finit_proprement() {
            using var banc = Nuageux();
            banc.Etoiles = n => n >= 6 ? 0 : 100;
            banc.EtoilesDEssai = n => 0;
            banc.Monture.Connected = banc.Monture.TrackingEnabled = true;
            banc.Regler(v => { v.PauseCielMaxTexte = "30"; v.ParkFinActif = v.RefroidirActif = true; v.FlipActif = v.RecentrageDeriveActif = false; });
            await banc.LancerEtFinir();

            Assert.Equal(9, Photos(banc)); // une dernière, puis on range
            Assert.InRange(banc.TempsDePause.TotalMinutes, 29, 32);
            Assert.Equal(new[] { "parquer", "réchauffer" }, banc.OrdresRecus.Where(o => o == "réchauffer" || o == "parquer"));
            Assert.Contains("pas revenues", banc.Lire(v => v.ResumeBilan + v.TitreBilan));
        }

        [Fact]
        public async Task Arreter_pendant_la_pause_arrete_tout_de_suite() {
            using var banc = Nuageux();
            banc.EtoilesDEssai = n => 0;
            bool clique = false;
            banc.PendantLaPause = t => { if (!clique && t.TotalSeconds >= 10) { clique = true; banc.Cliquer(v => v.ArreterCommand); } };
            await banc.LancerEtFinir();
            Assert.Equal(8, Photos(banc));
            Assert.Equal("⏹ Série arrêtée", banc.Lire(v => v.TitreBilan));
            Assert.InRange(banc.TempsDePause.TotalSeconds, 10, 14);
        }

        [Fact]
        public async Task Finir_apres_celle_ci_n_attend_pas_le_retour_des_etoiles() {
            using var banc = Nuageux();
            banc.EtoilesDEssai = n => 0;
            bool clique = false;
            banc.PendantLaPause = t => { if (!clique && t.TotalSeconds >= 10) { clique = true; banc.Cliquer(v => v.FinirApresCommand); } };
            await banc.LancerEtFinir();
            Assert.Equal(9, Photos(banc));
            Assert.InRange(banc.TempsDePause.TotalSeconds, 10, 14);
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Changer_d_avis_apres_Finir_remet_la_pause_en_service() {
            using var banc = Nuageux();
            banc.PendantLaPose = n => {
                if (n == 2) { banc.Cliquer(v => v.FinirApresCommand); banc.Cliquer(v => v.PlusDixCommand); }
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal(12, Photos(banc)); // 2 + 10
            Assert.Equal(1, banc.PhotosDEssai);
        }

        [Fact]
        public async Task Decocher_la_pause_fait_repartir_la_serie() {
            using var banc = Nuageux();
            banc.EtoilesDEssai = n => 0;
            banc.PendantLaPause = t => { if (t.TotalSeconds >= 10) { banc.Regler(v => v.PauseCielActive = false); } };
            await banc.LancerEtFinir();
            Assert.Equal(12, Photos(banc));
            Assert.InRange(banc.TempsDePause.TotalSeconds, 10, 14);
        }

        [Fact]
        public async Task Les_etoiles_d_une_photo_d_essai_se_comptent_comme_les_autres() {
            // Une sensibilité plus forte réglée dans N.I.N.A. : les photos de la
            // série en profitent, les photos d'essai doivent en profiter aussi
            using var banc = Nuageux();
            banc.Profil.ImageSettings.StarSensitivity = StarSensitivityEnum.High;
            await banc.LancerEtFinir();
            Assert.Equal(12, Photos(banc));
            Assert.Equal(1, banc.PhotosDEssai);
        }

        [Fact]
        public async Task Une_photo_d_essai_ratee_n_arrete_rien() {
            using var banc = Nuageux();
            Faux.Derriere(banc.FausseImagerie).Repondre("CaptureAndPrepareImage", _ => {
                if (++banc.PhotosDEssai < 3) { throw new InvalidOperationException("la caméra tousse"); }
                return Task.FromResult<NINA.Image.Interfaces.IRenderedImage>(null);
            });
            banc.PendantLaPause = t => { if (t.TotalMinutes >= 9) { banc.Regler(v => v.PauseCielActive = false); } };
            await banc.LancerEtFinir();
            Assert.Equal(12, Photos(banc));
            Assert.Equal(4, banc.PhotosDEssai);
        }

        [FactAvecNina]
        public async Task Le_retournement_au_meridien_passe_avant_la_pause() {
            using var banc = Nuageux();
            banc.Etoiles = n => n >= 6 && n <= 9 ? 0 : 100;
            banc.EtoilesDEssai = n => n < 5 ? 0 : 100;
            banc.Monture.Connected = banc.Monture.TrackingEnabled = true;
            banc.Regler(v => { v.FlipActif = true; v.RecentrageDeriveActif = false; });
            TimeSpan? sortie = null;
            banc.PendantLaPause = t => { if (t.TotalMinutes >= 5 && sortie == null) { sortie = t; banc.Monture.TimeToMeridianFlip = 0.05; } };
            banc.PendantLaPose = n => { banc.Monture.TimeToMeridianFlip = 10; return Task.CompletedTask; };
            await banc.LancerEtFinir();

            Assert.Equal(12, Photos(banc));
            // On rend la main tout de suite ; après la photo suivante, encore
            // vide, l'attente reprend là où elle en était
            var ordres = banc.OrdresRecus.SkipWhile(o => o != "photo d'essai").ToArray();
            Assert.Equal(new[] { "photo d'essai", "photo d'essai", "photo LIGHT", "photo d'essai", "photo d'essai", "photo d'essai", "photo LIGHT" }, ordres.Take(7));
        }

        [Fact]
        public async Task Nuages_sur_les_dernieres_photos_la_serie_se_termine_sans_bloquer() {
            using var banc = Nuageux(8);
            banc.EtoilesDEssai = n => 0;
            await banc.LancerEtFinir();
            Assert.Equal(8, Photos(banc));
            Assert.Equal(0, banc.PhotosDEssai);
            Assert.DoesNotContain("pause", banc.Lire(v => v.MessageSecurite));
        }

        // ---- La fenêtre de ciel ----

        /// <summary>Une fenêtre dont le haut est à « marge » degrés au-dessus de
        /// la cible, qui monte.</summary>
        private static BancSequenceur AvecFenetre(double marge, string pose) {
            var banc = BancSequenceur.DeNuit();
            banc.Regler(v => {
                v.NbPhotosTexte = "5"; v.PoseSecondesTexte = pose; v.FenetreCielActive = v.ArretFenetreActif = true;
                v.FenetreHauteurMinTexte = "5"; v.CentrageActif = v.ArretBasActif = v.FlipActif = v.RecentrageDeriveActif = false;
            });
            HautDeLaFenetre(banc, marge);
            return banc;
        }

        private static void HautDeLaFenetre(BancSequenceur banc, double marge) {
            object[] position = { banc.Lire(v => v.CibleChoisie).Coordonnees, 0.0, 0.0 };
            banc.Appeler("PositionMaintenant", position);
            banc.Regler(v => v.FenetreHauteurMaxTexte = ((double)position[1] + marge).ToString("0.000"));
        }

        /// <summary>Le tic de 2 secondes, sans attendre les 20 secondes entre
        /// deux vérifications.</summary>
        private static void Tic(BancSequenceur banc) {
            banc.Mettre("fenetreVerifieeLe", default(DateTime));
            banc.Appeler("TicMinuteur");
        }

        [FactAvecCiel]
        public async Task La_cible_quitte_la_fenetre_la_photo_en_cours_se_finit_et_on_range() {
            using var banc = AvecFenetre(20, "60");
            banc.Regler(v => v.ParkFinActif = true);
            banc.PendantLaPose = n => {
                if (n == 3) { HautDeLaFenetre(banc, -1); } // le toit est là
                Tic(banc);
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal(3, Photos(banc));
            Assert.Equal("parquer", banc.OrdresRecus.Last());
            Assert.Contains("fenêtre de ciel", banc.Lire(v => v.TitreBilan + v.ResumeBilan));
        }

        [FactAvecCiel]
        public async Task Partie_juste_avant_la_sortie_la_serie_s_arrete_aussi() {
            // 1° de marge et des poses de 10 minutes : la cible (2° par pose) est
            // dans la fenêtre au départ, dehors avant la fin de la première photo
            using var banc = AvecFenetre(1, "600");
            banc.PendantLaPose = n => { Tic(banc); return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(1, Photos(banc));
        }

        [FactAvecCiel]
        public async Task Lancee_hors_de_la_fenetre_en_connaissance_de_cause_la_serie_va_au_bout() {
            using var banc = AvecFenetre(-10, "60");
            banc.PendantLaPose = n => { Tic(banc); return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(5, Photos(banc));
        }

        [FactAvecCiel]
        public async Task Un_calcul_du_ciel_rate_n_arrete_pas_la_nuit() {
            // N.I.N.A. répond « pas un nombre » quand sa base de données est
            // occupée : ce n'est pas une cible derrière le mur
            using var banc = AvecFenetre(20, "60");
            double latitude = banc.Profil.AstrometrySettings.Latitude;
            banc.PendantLaPose = n => {
                banc.Profil.AstrometrySettings.Latitude = n == 2 ? double.NaN : latitude;
                Tic(banc);
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal(5, Photos(banc));
        }

        [FactAvecCiel]
        public async Task Rajouter_des_photos_apres_l_arret_de_la_fenetre_est_un_choix_respecte() {
            using var banc = AvecFenetre(20, "60");
            banc.PendantLaPose = n => {
                if (n == 2) { HautDeLaFenetre(banc, -1); }
                Tic(banc);
                if (n == 2) { banc.Cliquer(v => v.PlusUnCommand); }
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal(6, Photos(banc));
        }

        [FactAvecCiel]
        public async Task Rajouter_des_photos_apres_les_nuages_garde_la_garde_de_la_fenetre() {
            using var banc = AvecFenetre(20, "60");
            banc.Etoiles = n => n >= 4 && n <= 6 ? 0 : 100;
            banc.EtoilesDEssai = n => 0;
            banc.Regler(v => { v.NbPhotosTexte = "12"; v.PauseCielActive = true; });
            banc.PendantLaPose = n => {
                if (n == 7) { banc.Cliquer(v => v.PlusDixCommand); } // la série se finissait, faute d'étoiles
                if (n == 9) { HautDeLaFenetre(banc, -1); }
                Tic(banc);
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal(9, Photos(banc));
        }

        // ---- L'heure ----

        [Fact]
        public void Aucune_duree_n_est_mesuree_avec_l_heure_affichee() {
            // Les deux nuits de changement d'heure, l'heure affichée saute de
            // 60 minutes : une pause durerait une heure de trop, ou finirait
            // aussitôt. Les durées se mesurent avec DateTime.UtcNow.
            var suspects = Sources.Lignes(".cs").Where(l =>
                System.Text.RegularExpressions.Regex.IsMatch(l.Texte, @"DateTime\.Now\s*(-|<|>)|(-|<|>)=?\s*DateTime\.Now\b(?!\.(ToString|AddMinutes))"));
            Assert.Empty(suspects.Select(l => l.ToString()));
        }
    }
}
