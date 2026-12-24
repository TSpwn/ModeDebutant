using NINA.Core.Enum;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>La série de photos, du clic sur LANCER au bilan : ce qui est
    /// fabriqué, ce que le matériel reçoit, ce que l'écran annonce.</summary>
    public class SequenceTests {

        private static BancSequenceur Banc(int photos, string pose = "60") {
            var banc = new BancSequenceur();
            banc.Regler(v => { v.NbPhotosTexte = photos.ToString(); v.PoseSecondesTexte = pose; });
            return banc;
        }

        // ---- L'ordre des choses ----

        [FactAvecCiel]
        public async Task Tout_se_fait_dans_le_bon_ordre() {
            using var banc = BancSequenceur.DeNuit();
            banc.Monture.AtPark = true;
            banc.Profil.CameraSettings.ReadoutModeForNormalImages = 0;
            banc.Regler(v => {
                v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "30";
                v.CentrageActif = v.RefroidirActif = v.ParkFinActif = v.ArretBasActif = v.FlipActif = v.RecentrageDeriveActif = v.PauseCielActive = true;
            });
            await banc.LancerEtFinir();

            Assert.Equal(new[] { "mode de lecture 0", "déparquer", "suivi Sidereal", "pointer", "centrer",
                    "photo LIGHT", "photo LIGHT", "parquer", "réchauffer" },
                banc.OrdresRecus.Where(o => !o.StartsWith("refroidi")));
            Assert.Contains(banc.OrdresRecus, o => o.StartsWith("refroidir"));

            // Les gardiens de la nuit sont à leur place
            var cible = BancSequenceur.Instructions(banc.Racine).OfType<DeepSkyObjectContainer>().Single();
            Assert.Equal("NGC 7000", cible.Target.TargetName);
            Assert.Contains(cible.GetConditionsSnapshot(), c => c is AltitudeCondition);
            Assert.Equal(1, cible.GetConditionsSnapshot().OfType<LoopCondition>().Single().Iterations);
            Assert.Contains(cible.GetTriggersSnapshot(), t => t is CenterAfterDriftTrigger);
            Assert.Contains(cible.GetTriggersSnapshot(), t => t is Sequenceur.PauseCielTrigger);
            Assert.Contains(cible.GetTriggersSnapshot(), t => t is MeridianFlipTrigger);
            // … et aucun ne veille encore pendant la fin de nuit : un retournement y remettrait le suivi
            Assert.Empty(((ITriggerable)banc.Racine).GetTriggersSnapshot());
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Sans_monture_aucun_ordre_ne_lui_est_envoye() {
            using var banc = Banc(2);
            banc.Regler(v => { v.ParkFinActif = v.FlipActif = v.RecentrageDeriveActif = v.CentrageActif = true; });
            await banc.LancerEtFinir();
            Assert.Equal(new[] { "photo LIGHT", "photo LIGHT" }, banc.OrdresRecus);
            Assert.Empty(((ITriggerable)banc.Racine).GetTriggersSnapshot());
        }

        [Fact]
        public async Task Un_mode_de_lecture_inconnu_de_la_camera_est_ignore() {
            using var banc = Banc(1);
            banc.Profil.CameraSettings.ReadoutModeForNormalImages = 2; // profil d'une autre caméra
            await banc.LancerEtFinir();
            Assert.DoesNotContain(banc.OrdresRecus, o => o.StartsWith("mode de lecture"));
            Assert.Contains("ignoré", banc.Lire(v => v.NotesSerie));
        }

        [Fact]
        public async Task Les_reglages_de_pose_arrivent_a_la_camera() {
            using var banc = Banc(1, "12,5");
            banc.Regler(v => { v.GainSerieTexte = "120"; v.OffsetSerieTexte = "8"; v.BinningSerieTexte = "2"; });
            await banc.LancerEtFinir();
            var pose = Assert.Single(banc.Poses);
            Assert.Equal((12.5, 120, 8, (short)2, "LIGHT"), (pose.ExposureTime, pose.Gain, pose.Offset, pose.Binning.X, pose.ImageType));
        }

        [Fact]
        public async Task Case_vide_la_camera_garde_ses_reglages() {
            using var banc = Banc(1);
            banc.Regler(v => { v.GainSerieTexte = ""; v.OffsetSerieTexte = ""; v.BinningSerieTexte = ""; });
            await banc.LancerEtFinir();
            var pose = Assert.Single(banc.Poses);
            Assert.Equal((-1, -1, (short)1), (pose.Gain, pose.Offset, pose.Binning.X));
        }

        // Gain 0 et offset 0 sont de vrais réglages (gain « unité » de
        // beaucoup de caméras), pas des cases vides
        [Fact]
        public async Task Gain_zero_et_offset_zero_sont_respectes() {
            using var banc = Banc(1);
            banc.Regler(v => { v.GainSerieTexte = "0"; v.OffsetSerieTexte = "0"; });
            await banc.LancerEtFinir();
            var pose = Assert.Single(banc.Poses);
            Assert.Equal((0, 0), (pose.Gain, pose.Offset));
        }

        [Theory]
        [InlineData("-10", -10)]
        [InlineData("-5", -5)]
        [InlineData("0", 0)]
        [InlineData("5", 5)]
        [InlineData("-12,5", -12.5)]
        [InlineData("", -10)]
        public async Task La_temperature_demandee_est_celle_envoyee(string saisie, double attendue) {
            using var banc = Banc(1);
            banc.Regler(v => { v.RefroidirActif = true; v.TemperatureCibleTexte = saisie; });
            await banc.LancerEtFinir();
            Assert.Contains("refroidir " + attendue, banc.OrdresRecus);
        }

        // Une série courte finit avant que la caméra soit froide : les deux
        // ordres se battraient, l'un baissant la consigne, l'autre la montant
        [Fact]
        public async Task On_arrete_de_refroidir_avant_de_rechauffer() {
            using var banc = Banc(1);
            banc.Regler(v => v.RefroidirActif = true);
            await banc.LancerEtFinir();
            var suite = banc.OrdresRecus.Where(o => !o.StartsWith("photo")).ToArray();
            Assert.Equal(new[] { "refroidir -10", "refroidissement arrêté", "réchauffer" }, suite);
        }

        // ---- Les blocages avant de lancer ----

        [Fact]
        public void Camera_absente_on_ne_lance_rien() {
            using var banc = Banc(5);
            banc.Camera.Connected = false;
            banc.Lancer();
            Assert.Contains("La caméra n'est pas connectée", banc.Lire(v => v.Avertissement));
            Assert.Empty(banc.Racines);
        }

        [Fact]
        public void Une_autre_sequence_tourne_on_n_y_touche_pas() {
            using var banc = Banc(5);
            Faux.Derriere(banc.FauxSequenceur).Repondre("IsAdvancedSequenceRunning", true);
            banc.Lancer();
            Assert.Contains("déjà en cours", banc.Lire(v => v.Avertissement));
            Assert.Empty(banc.Racines);
        }

        [Fact]
        public void Pointage_en_cours_on_attend() {
            using var banc = Banc(5);
            banc.Mettre("pointageEnCours", true);
            banc.Lancer();
            Assert.Contains("Un pointage est en cours", banc.Lire(v => v.Avertissement));
            Assert.Empty(banc.Racines);
        }

        [Theory]
        [InlineData("0", "60")]
        [InlineData("-3", "60")]
        [InlineData("dix", "60")]
        [InlineData("10", "0")]
        [InlineData("10", "")]
        public void Nombres_impossibles_on_le_dit(string photos, string pose) {
            using var banc = new BancSequenceur();
            banc.Regler(v => { v.NbPhotosTexte = photos; v.PoseSecondesTexte = pose; });
            banc.Lancer();
            Assert.Contains("plus grands que zéro", banc.Lire(v => v.Avertissement));
            Assert.Empty(banc.Racines);
        }

        [FactAvecCiel]
        public async Task Un_souci_demande_un_second_clic_mais_pas_un_double_clic() {
            using var banc = BancSequenceur.DeNuit(avecMonture: false);
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; });
            banc.Lancer();
            Assert.Contains("ne sera PAS pointé", banc.Lire(v => v.Avertissement));
            Assert.Contains("QUAND MÊME", banc.Lire(v => v.TexteBoutonGo));
            banc.Lancer(); // double-clic nerveux
            Assert.Empty(banc.Racines);

            banc.LaisserLeTempsDeLire();
            banc.Lancer();
            await banc.AttendreLaFin();
            Assert.Equal(2, banc.Poses.Count);
        }

        [FactAvecCiel]
        public void Un_nouveau_souci_redemande_confirmation() {
            using var banc = BancSequenceur.DeNuit(avecMonture: false);
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; });
            banc.Lancer();
            banc.LaisserLeTempsDeLire();
            banc.Regler(v => { v.NbPhotosTexte = "2000"; }); // finira au grand jour
            banc.Lancer();
            Assert.Empty(banc.Racines);
            var avis = banc.Lire(v => v.Avertissement);
            Assert.True(avis.Contains("Aube"), avis);
        }

        [Fact]
        public async Task Un_clic_pendant_la_serie_ne_relance_rien() {
            using var banc = Banc(3);
            banc.PendantLaPose = n => { banc.Lancer(); return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Single(banc.Racines);
            Assert.Equal(3, banc.Poses.Count);
        }

        // ---- Compter les vraies photos ----

        [Fact]
        public async Task Une_photo_ratee_est_refaite() {
            using var banc = Banc(5);
            banc.PoseReussie = n => n != 2 && n != 5;
            await banc.LancerEtFinir();
            Assert.Equal(5, banc.Poses.Count);
            Assert.Equal(5, banc.Lire(v => v.PhotosFaites));
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Trois_echecs_de_suite_arretent_la_serie() {
            using var banc = Banc(20);
            int essais = 0;
            banc.PoseReussie = n => { essais = n; return n <= 2; };
            banc.Regler(v => v.DarksActif = true); // pas d'escale darks avec une caméra muette
            await banc.LancerEtFinir();
            Assert.Equal(5, essais);
            Assert.Equal(2, banc.Lire(v => v.PhotosFaites));
            Assert.Contains("la caméra ne prenait plus de photos", banc.Lire(v => v.TitreBilan));
            Assert.Contains("2 photo(s)", banc.Lire(v => v.ResumeBilan));
        }

        // ---- Changer d'avis pendant la série ----

        [Fact]
        public async Task Bouton_arreter() {
            using var banc = Banc(20);
            banc.PendantLaPose = n => { if (n == 3) { banc.Cliquer(v => v.ArreterCommand); } return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(2, banc.Lire(v => v.PhotosFaites));
            Assert.Equal("⏹ Série arrêtée", banc.Lire(v => v.TitreBilan));
            Assert.DoesNotContain("Pourquoi", banc.Lire(v => v.ResumeBilan)); // c'est vous
        }

        [Fact]
        public async Task Finir_apres_celle_ci() {
            using var banc = Banc(20);
            banc.PendantLaPose = n => { if (n == 3) { banc.Cliquer(v => v.FinirApresCommand); } return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(3, banc.Lire(v => v.PhotosFaites));
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Ajouter_puis_retirer_des_photos_en_route() {
            using var banc = Banc(3);
            banc.PendantLaPose = n => {
                if (n == 1) { banc.Cliquer(v => v.PlusDixCommand); banc.Cliquer(v => v.MoinsUnCommand); }
                return Task.CompletedTask;
            };
            banc.PoseReussie = n => n != 4;
            await banc.LancerEtFinir();
            Assert.Equal(12, banc.Lire(v => v.NbPhotosTotal));
            Assert.Equal(12, banc.Poses.Count);
        }

        // Après la dernière photo, la série réchauffe et parque : ajouter des
        // photos à ce moment-là ne les ferait pas, et le bilan annoncerait une
        // série « arrêtée » alors qu'elle est complète
        [Fact]
        public async Task Ajouter_des_photos_trop_tard_ne_change_rien() {
            using var banc = Banc(2);
            banc.Regler(v => v.RefroidirActif = true);
            Faux.Derriere(banc.FausseCamera).Repondre("WarmCamera", a => { banc.Cliquer(v => v.PlusDixCommand); return Task.FromResult(true); });
            await banc.LancerEtFinir();
            Assert.Equal(2, banc.Lire(v => v.NbPhotosTotal));
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        // ---- Le centrage ----

        [FactAvecCiel]
        public async Task Centrage_rate_aucune_photo_au_mauvais_endroit() {
            using var banc = BancSequenceur.DeNuit();
            banc.CentrageReussi = false;
            banc.Regler(v => { v.NbPhotosTexte = "5"; v.PoseSecondesTexte = "60"; v.CentrageActif = v.ParkFinActif = v.DarksActif = true; });
            await banc.LancerEtFinir();
            Assert.Empty(banc.Poses);
            Assert.Equal("parquer", banc.OrdresRecus.Last());
            Assert.Contains("le centrage a échoué", banc.Lire(v => v.TitreBilan));
        }

        // ---- Les darks ----

        [FactAvecNina]
        public async Task Les_darks_sont_identiques_aux_photos() {
            using var banc = Banc(2, "45");
            banc.Monture.Connected = banc.Monture.TrackingEnabled = true;
            banc.Regler(v => {
                v.GainSerieTexte = "110"; v.OffsetSerieTexte = "12"; v.BinningSerieTexte = "2";
                v.DarksActif = v.RefroidirActif = true; v.NbDarksTexte = "3"; v.ParkFinActif = false;
            });
            await banc.LancerEtFinir();
            Assert.True(banc.Lire(v => v.EnAttenteDarks));
            Assert.Equal("✅ Photos terminées !", banc.Lire(v => v.TitreAttenteDarks));
            // La caméra reste froide : des darks tièdes ne serviraient à rien
            Assert.DoesNotContain("réchauffer", banc.OrdresRecus);

            banc.Cliquer(v => v.LancerDarksCommand);
            await banc.Ecran.Attendre(() => banc.VM.EstTerminee, "la fin des darks");
            Assert.Equal(new[] { "LIGHT", "LIGHT", "DARK", "DARK", "DARK" }, banc.Poses.Select(p => p.ImageType));
            Assert.All(banc.Poses, p => Assert.Equal((45.0, 110, 12, (short)2), (p.ExposureTime, p.Gain, p.Offset, p.Binning.X)));
            // Le suivi est coupé AVANT le premier dark : la monture ne tourne
            // plus vers le trépied sans surveillance
            var ordres = banc.OrdresRecus;
            Assert.True(Array.IndexOf(ordres, "suivi Stopped") > 0 && Array.IndexOf(ordres, "suivi Stopped") < Array.IndexOf(ordres, "photo DARK"));
            await banc.Ecran.Attendre(() => banc.OrdresRecus.Last() == "réchauffer", "le réchauffement après les darks");
            Assert.Contains("la nuit est complète", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task Serie_arretee_a_la_main_les_darks_sont_quand_meme_proposes() {
            using var banc = Banc(20);
            banc.Regler(v => v.DarksActif = true);
            banc.PendantLaPose = n => { if (n == 4) { banc.Cliquer(v => v.ArreterCommand); } return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.True(banc.Lire(v => v.EnAttenteDarks));
            Assert.Contains("3 photos", banc.Lire(v => v.TitreAttenteDarks));
            Assert.Contains("à votre demande", banc.Lire(v => v.AttenteDarksTexte));

            banc.Cliquer(v => v.PasserDarksCommand);
            Assert.True(banc.Lire(v => v.EstTerminee));
            Assert.Equal("⏹ Série arrêtée", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Darks_refuses_la_camera_se_rechauffe_quand_meme() {
            using var banc = Banc(1);
            banc.Regler(v => v.DarksActif = v.RefroidirActif = true);
            await banc.LancerEtFinir();
            banc.Cliquer(v => v.PasserDarksCommand);
            await banc.Ecran.Attendre(() => banc.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
        }

        // Remettre à zéro sans répondre aux darks : la caméra gardée froide pour
        // eux resterait froide toute la nuit
        [Fact]
        public async Task Nouvelle_session_au_lieu_des_darks_la_camera_se_rechauffe_une_fois() {
            using var banc = Banc(1);
            banc.Regler(v => v.DarksActif = v.RefroidirActif = true);
            await banc.LancerEtFinir();
            Assert.True(banc.Lire(v => v.EnAttenteDarks));
            banc.Cliquer(v => v.NouvelleSessionCommand);
            await banc.Ecran.Attendre(() => banc.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            Assert.True(banc.Lire(v => v.EnPreparation));
            banc.Cliquer(v => v.NouvelleSessionCommand);
            Assert.Single(banc.OrdresRecus, "réchauffer");
        }

        // ---- Plusieurs séries de suite, et les abonnements ----

        [Fact]
        public async Task Une_seconde_serie_repart_de_zero() {
            using var banc = Banc(3);
            await banc.LancerEtFinir();
            var premiereBoucle = banc.Champ<LoopCondition>("boucle");
            banc.Cliquer(v => v.NouvelleSerieCommand);
            await banc.LancerEtFinir();
            Assert.Equal(6, banc.Poses.Count);
            Assert.Equal(3, banc.Lire(v => v.PhotosFaites));
            Assert.NotSame(premiereBoucle, banc.Champ<LoopCondition>("boucle"));
            Assert.Equal(1, Faux.Derriere(banc.FausseImagerie).NbAbonnes("ImagePrepared"));
            Assert.Equal(1, Faux.Derriere(banc.FauxDisque).NbAbonnes("ImageSaved"));
        }

        [Fact]
        public void N_I_N_A_refuse_de_demarrer_on_le_dit_et_on_peut_recommencer() {
            using var banc = Banc(3);
            Faux.Derriere(banc.FauxSequenceur).Repondre("StartAdvancedSequence", _ => throw new InvalidOperationException("onglet fermé"));
            banc.Lancer();
            Assert.Contains("s'est arrêtée sur une erreur", banc.Lire(v => v.TitreBilan));
            Assert.Contains("onglet fermé", banc.Lire(v => v.ResumeBilan));
            banc.Cliquer(v => v.NouvelleSerieCommand);
            Assert.True(banc.Lire(v => v.EnPreparation));
        }
    }
}
