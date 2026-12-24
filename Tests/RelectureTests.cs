using ModeDebutant.Soiree;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Container;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les défauts trouvés par la relecture du 23 décembre 2026 : un test
    /// chacun, pour qu'ils ne reviennent pas.
    /// </summary>
    public class RelectureTests {

        // Comme la vraie N.I.N.A. : l'annulation arrête l'attente, pas la monture
        private static async Task JusquALAnnulation(CancellationToken t) => await Task.Delay(Timeout.Infinite, t);

        private static int Arrets(BancSequenceur banc) => Faux.Derriere(banc.FausseMonture).Appels("StopSlew").Count;

        private static SoireeVM OuvrirSoiree(BancSequenceur seq, BancAlignement al) {
            var profils = Faux.De<IProfileService>();
            Faux.Derriere(profils).Repondre("get_ActiveProfile", _ => seq.Profil);
            return seq.Ecran.Faire(() => new SoireeVM(al.VM, seq.VM, seq.FausseCamera, seq.FausseMonture, profils));
        }

        // ---- 1. Arrêter la monture pour de vrai ----

        [Fact]
        public async Task Annuler_le_parcage_arrete_la_monture() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            seq.Monture.Connected = true; seq.Monture.CanPark = true; seq.Monture.TrackingEnabled = true;
            bool parti = false;
            Faux.Derriere(seq.FausseMonture).Repondre("ParkTelescope", a => {
                async Task<bool> Parc(CancellationToken t) {
                    parti = true;
                    try { await JusquALAnnulation(t); } catch (OperationCanceledException) { return false; }
                    return true;
                }
                return Parc((CancellationToken)a[1]);
            });
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => parti, "le départ du parcage");
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null)); // « Annuler le parcage »
            await seq.Ecran.Attendre(() => soiree.ReparquerVisible, "la fin annoncée du parcage");
            Assert.True(Arrets(seq) >= 1);
        }

        [FactAvecCiel]
        public async Task Arreter_la_serie_pendant_un_deplacement_arrete_la_monture() {
            using var banc = BancSequenceur.DeNuit();
            bool parti = false;
            Faux.Derriere(banc.FausseMonture).Repondre("SlewToCoordinatesAsync", a => {
                async Task<bool> Aller(CancellationToken t) { parti = true; await JusquALAnnulation(t); return true; }
                return Aller((CancellationToken)a[1]);
            });
            banc.Regler(v => { v.NbPhotosTexte = "5"; v.PoseSecondesTexte = "60"; });
            banc.Lancer();
            await banc.Ecran.Attendre(() => parti, "le départ du télescope");
            banc.Cliquer(v => v.ArreterCommand);
            await banc.AttendreLaFin();
            Assert.True(Arrets(banc) >= 1);
        }

        [Theory]
        [InlineData(0.0, true, false, "")]               // immobile
        [InlineData(0.5, true, false, "BOUGE ENCORE")]   // la position change toujours
        [InlineData(0.0, true, true, "BOUGE ENCORE")]    // elle se dit elle-même en mouvement
        [InlineData(0.0, false, false, "Impossible de vérifier")]
        [InlineData(double.NaN, true, false, "Impossible de vérifier")]
        public async Task L_arret_se_mesure(double pas, bool reliee, bool enMouvement, string attendu) {
            var monture = Faux.De<NINA.Equipment.Interfaces.Mediator.ITelescopeMediator>();
            // Comme la vraie N.I.N.A. : un seul objet, mis à jour sur place
            var info = new NINA.Equipment.Equipment.MyTelescope.TelescopeInfo { Connected = reliee, Slewing = enMouvement, Declination = 10 };
            Faux.Derriere(monture).Repondre("GetInfo", _ => { info.Declination += pas; return info; });
            string phrase = ArretMonture.Avertissement(await ArretMonture.ArreterEtVerifier(monture, "essai"));
            if (attendu == "") { Assert.Equal("", phrase); } else { Assert.Contains(attendu, phrase); }
            Assert.Single(Faux.Derriere(monture).Appels("StopSlew")); // un seul ordre, jamais répété
        }

        // ---- 2. Une seule chose à la fois ----

        [FactAvecCiel]
        public async Task Rien_d_autre_ne_part_pendant_la_serie() {
            using var seq = BancSequenceur.DeNuit();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            al.Monture.Connected = true; al.Monture.TrackingEnabled = true;
            seq.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; });
            int ordresTppa = -1, mouvements = -1; string averti = "", verdict = "";
            seq.PendantLaPose = async n => {
                if (n != 1) { return; }
                al.Cliquer(v => v.DemarrerCommand);
                al.Cliquer(v => v.TestChargeCommand);
                await Task.Delay(300);
                averti = al.Lire(v => v.Avertissement);
                verdict = al.Lire(v => v.TestChargeVerdict);
                ordresTppa = al.OrdresATppa;
                mouvements = Faux.Derriere(al.FausseMonture).Appels("MoveAxis").Count;
            };
            await seq.LancerEtFinir();
            Assert.Equal(0, ordresTppa);
            Assert.Equal(0, mouvements);
            Assert.Contains("la série de photos", averti);
            Assert.Contains("la série de photos", verdict);
        }

        [FactAvecCiel]
        public void La_serie_ne_part_pas_pendant_un_alignement() {
            using var seq = BancSequenceur.DeNuit();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            al.Monture.Connected = true;
            al.Cliquer(v => v.DemarrerCommand);
            Assert.True(al.Lire(v => v.EnMesure));
            seq.Regler(v => { v.NbPhotosTexte = "1"; v.PoseSecondesTexte = "60"; });
            seq.Lancer();
            Assert.Empty(seq.Racines);
            Assert.Contains("l'alignement polaire", seq.Lire(v => v.Avertissement));
        }

        [FactAvecCiel]
        public void La_serie_ne_part_pas_quand_nina_se_sert_de_la_camera() {
            using var seq = BancSequenceur.DeNuit();
            seq.CameraLibre = false;
            seq.Regler(v => { v.NbPhotosTexte = "1"; v.PoseSecondesTexte = "60"; });
            seq.Lancer();
            Assert.Empty(seq.Racines);
            Assert.Contains("N.I.N.A.", seq.Lire(v => v.Avertissement));
        }

        // ---- 3 et 5. La fin de la série ----

        [FactAvecCiel]
        public async Task Arreter_a_la_main_rechauffe_la_camera_et_coupe_le_suivi() {
            using var banc = BancSequenceur.DeNuit();
            banc.Regler(v => { v.NbPhotosTexte = "20"; v.PoseSecondesTexte = "60"; v.RefroidirActif = true; v.ParkFinActif = true; v.DarksActif = v.FlatsActif = false; });
            banc.PendantLaPose = n => { if (n == 3) { banc.Cliquer(v => v.ArreterCommand); } return Task.CompletedTask; };
            await banc.LancerEtFinir();
            await banc.Ecran.Attendre(() => banc.VM.ResumeBilan.Contains("suivi du ciel coupé"), "l'état de la monture au bilan");
            await banc.Ecran.Attendre(() => banc.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            Assert.True(Arrets(banc) >= 1);
            Assert.Contains(Faux.Derriere(banc.FausseMonture).Appels("SetTrackingEnabled"), a => Equals(a.Arguments[0], false));
            Assert.Contains("pas parquée", banc.Lire(v => v.ResumeBilan));
        }

        [FactAvecCiel]
        public async Task Une_serie_normale_ne_recoit_pas_d_ordre_d_arret() {
            using var banc = BancSequenceur.DeNuit();
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; v.DarksActif = v.FlatsActif = false; });
            await banc.LancerEtFinir();
            Assert.Equal(0, Arrets(banc));
            Assert.DoesNotContain("Monture", banc.Lire(v => v.ResumeBilan));
        }

        // ---- 6. Des photos prises, mais jamais enregistrées ----

        [FactAvecCiel]
        public async Task Aucun_fichier_ecrit_le_bilan_le_dit() {
            using var banc = BancSequenceur.DeNuit();
            var champ = typeof(BancSequenceur).GetField("photosEnregistrees", BindingFlags.NonPublic | BindingFlags.Instance);
            Faux.Derriere(banc.FauxDisque).Repondre("Enqueue", a => {
                champ.SetValue(banc, (int)champ.GetValue(banc) + 1); // la photo part… et rien n'arrive
                return Task.CompletedTask;
            });
            banc.Regler(v => { v.NbPhotosTexte = "5"; v.PoseSecondesTexte = "60"; v.DarksActif = v.FlatsActif = false; });
            await banc.LancerEtFinir();
            Assert.Contains("manquent sur le disque", banc.Lire(v => v.TitreBilan));
            Assert.Contains("5 photo(s)", banc.Lire(v => v.ResumeBilan));
            Assert.DoesNotContain("Bravo", banc.Lire(v => v.ResumeBilan));
        }

        [FactAvecCiel]
        public async Task Les_fichiers_n_arrivent_plus_l_alerte_vient_pendant_la_serie() {
            using var banc = BancSequenceur.DeNuit();
            var champ = typeof(BancSequenceur).GetField("photosEnregistrees", BindingFlags.NonPublic | BindingFlags.Instance);
            Faux.Derriere(banc.FauxDisque).Repondre("Enqueue", a => {
                champ.SetValue(banc, (int)champ.GetValue(banc) + 1);
                return Task.CompletedTask;
            });
            banc.Regler(v => { v.NbPhotosTexte = "6"; v.PoseSecondesTexte = "60"; });
            string tropTot = null, alerte = null;
            banc.PendantLaPose = n => {
                if (n != 5) { return Task.CompletedTask; }
                banc.Appeler("SurveillerFichiers");
                tropTot = banc.Lire(v => v.AlerteBlocage);
                banc.Mettre("dernierFichierLe", DateTime.UtcNow.AddMinutes(-5)); // plus rien depuis 5 minutes
                banc.Appeler("SurveillerFichiers");
                alerte = banc.Lire(v => v.AlerteBlocage);
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal("", tropTot);
            Assert.Contains("ne s'enregistrent plus", alerte);
        }

        // ---- 7. Centrage décoché ----

        [FactAvecCiel]
        public async Task Sans_centrage_le_telescope_va_quand_meme_vers_la_cible() {
            using var banc = BancSequenceur.DeNuit();
            banc.Regler(v => { v.NbPhotosTexte = "1"; v.PoseSecondesTexte = "60"; v.CentrageActif = false; });
            await banc.LancerEtFinir();
            Assert.Contains("pointer", banc.OrdresRecus);
            Assert.DoesNotContain("centrer", banc.OrdresRecus);
        }

        // ---- 9. La séquence préparée par l'utilisateur ----

        [FactAvecCiel]
        public void Une_sequence_personnelle_n_est_pas_remplacee_sans_prevenir() {
            using var banc = BancSequenceur.DeNuit();
            var sienne = Faux.De<IDeepSkyObjectContainer>();
            Faux.Derriere(banc.FauxSequenceur).Repondre("GetAllTargetsInAdvancedSequence",
                _ => new List<IDeepSkyObjectContainer> { sienne });
            banc.Regler(v => { v.NbPhotosTexte = "1"; v.PoseSecondesTexte = "60"; });
            banc.Lancer();
            Assert.Empty(banc.Racines);
            Assert.Contains("REMPLACÉE", banc.Lire(v => v.Avertissement));
        }

        // ---- Vu à l'essai dans N.I.N.A. : le bandeau du suivi coupé n'avait pas de texte ----

        [Fact]
        public async Task Suivi_coupe_le_bandeau_a_toujours_un_texte() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            al.Monture.Connected = true; al.Monture.TrackingEnabled = false;
            var soiree = OuvrirSoiree(seq, al);
            await seq.Ecran.Attendre(() => al.VM.BoutonSuiviVisible, "le bouton qui remet le suivi");
            Assert.Equal("", al.Lire(v => v.SuiviCoupeTexte)); // TPPA n'y est pour rien
            await seq.Ecran.Attendre(() => soiree.SuiviAlerte.Contains("ne suit pas le ciel"), "le texte du bandeau");
            al.Monture.TrackingEnabled = true;
            await seq.Ecran.Attendre(() => soiree.SuiviAlerte == "", "la disparition du bandeau");
        }

        // ---- 10. Vie privée ----

        [Theory]
        [InlineData(45.50884, "45.5")]
        [InlineData(-73.58781, "-73.6")]
        [InlineData(48.0, "48.0")]
        public void La_position_part_arrondie(double exacte, string envoyee) => Assert.Equal(envoyee, InfosDuLieu.Arrondir(exacte));
    }
}
