using ModeDebutant.Soiree;
using NINA.Core.Enum;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Telescope;
using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le signal de fermeture de N.I.N.A., du début à la fin. Seul : il ferme
    /// ce que tous les écrans du plugin partagent (SoireeLien).
    /// </summary>
    [CollectionDefinition(Nom, DisableParallelization = true)]
    public class FermetureDuPlugin { public const string Nom = "Fermeture du plugin"; }

    [Collection(FermetureDuPlugin.Nom)]
    public class TeardownTests {

        private static FieldInfo Partage(string nom) => typeof(SoireeLien).GetField(nom, BindingFlags.Static | BindingFlags.NonPublic);

        [Fact]
        public async Task Teardown_ferme_les_panneaux_et_le_raccourci_du_bureau() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            try {
                Assert.Same(seq.VM, SoireeLien.Sequenceur);
                Assert.NotNull(Partage("sonnette").GetValue(null));
                var profils = Faux.Derriere(seq.FauxProfils);
                var plugin = seq.Ecran.Faire(() => new ModeDebutantPlugin(seq.FauxProfils));
                Assert.Contains("ModeDebutantPlugin.QuandProfilChange", profils.Abonnes("ProfileChanged"));

                await seq.Ecran.Faire(() => plugin.Teardown());

                Assert.Equal("", profils.Abonnes("ProfileChanged") + profils.Abonnes("LocationChanged"));
                Assert.Equal("", al.Profils.Abonnes("ProfileChanged") + al.Profils.Abonnes("LocationChanged"));
                Assert.Equal(0, Faux.Derriere(seq.FauxDisque).NbAbonnes("ImageSaved"));
                Assert.Null(Partage("sonnette").GetValue(null));
                Assert.Null(Partage("ecoute").GetValue(null));
                await seq.Ecran.Faire(() => plugin.Teardown()); // deux fois de suite : sans danger
            } finally {
                Partage("ferme").SetValue(null, false);
            }
        }
    }

    /// <summary>
    /// Les demandes du mainteneur de N.I.N.A. du 23 décembre 2026 (0.9.10) :
    /// aucune monture qui suit le ciel sans personne, aucune caméra débranchée
    /// en plein réchauffement, un changement de profil suivi partout, et plus
    /// rien qui tourne quand N.I.N.A. se ferme.
    /// </summary>
    public class FinDeNuitTests {

        private static string DerniereAlerte(BancSequenceur seq) => (string)seq.VM.GetType()
            .GetProperty("DerniereAlerte", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(seq.VM);

        private static SoireeVM OuvrirSoiree(BancSequenceur seq, BancAlignement al) =>
            seq.Ecran.Faire(() => new SoireeVM(al.VM, seq.VM, seq.FausseCamera, seq.FausseMonture, seq.FauxProfils));

        [Fact]
        public void Recommencer_une_soiree_apres_une_serie_finie_ramene_a_la_premiere_etape() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            seq.Mettre("phase", Enum.Parse(seq.VM.GetType().GetField("phase", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FieldType, "Terminee"));
            var soiree = OuvrirSoiree(seq, al);
            Assert.Equal(6, seq.Ecran.Faire(() => soiree.EtapeAffichee));
            seq.Ecran.Faire(() => { soiree.NouvelleSoireeCommand.Execute(null); return 0; });
            Assert.Equal(1, seq.Ecran.Faire(() => soiree.EtapeAffichee));
            Assert.False(seq.VM.EstTerminee);
            seq.Ecran.Faire(() => { soiree.Fermer(); return 0; });
        }

        /// <summary>Le matériel de fin de nuit : caméra froide, monture qui suit. « rechauffe » dit quand le réchauffement est fini.</summary>
        private static void FinDeNuit(BancSequenceur seq, Task rechauffe) {
            seq.Monture.Connected = seq.Monture.CanPark = seq.Monture.TrackingEnabled = true;
            seq.Camera.Connected = seq.Camera.CanSetTemperature = seq.Camera.CoolerOn = true;
            Faux.Derriere(seq.FausseMonture).Repondre("Disconnect", _ => {
                seq.Ordres.Enqueue("débrancher la monture"); seq.Monture.Connected = false; return Task.CompletedTask;
            });
            Faux.Derriere(seq.FausseCamera)
                .Repondre("Disconnect", _ => {
                    seq.Ordres.Enqueue("débrancher la caméra"); seq.Camera.Connected = false; return Task.CompletedTask;
                })
                .Repondre("WarmCamera", a => {
                    async Task<bool> Chauffer(CancellationToken jeton) {
                        seq.Ordres.Enqueue("réchauffer");
                        try {
                            await rechauffe.WaitAsync(jeton);
                        } catch (OperationCanceledException) {
                            seq.Ordres.Enqueue("réchauffement arrêté");
                            throw;
                        }
                        seq.Camera.CoolerOn = false;
                        seq.Ordres.Enqueue("caméra tiède");
                        return true;
                    }
                    return Chauffer(a.OfType<CancellationToken>().Single());
                });
        }

        // ---- La fin de la série ----

        [FactAvecCiel]
        public async Task Parcage_rate_le_suivi_est_coupe_avant_de_rechauffer() {
            using var banc = BancSequenceur.DeNuit();
            Faux.Derriere(banc.FausseMonture)
                .Repondre("ParkTelescope", _ => { banc.Ordres.Enqueue("parcage raté"); return Task.FromResult(false); })
                .Repondre("SetTrackingEnabled", a => { banc.Ordres.Enqueue("suivi " + a[0]); banc.Monture.TrackingEnabled = (bool)a[0]; return true; });
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; v.RefroidirActif = v.ParkFinActif = true; v.DarksActif = v.FlatsActif = false; });
            await banc.LancerEtFinir();

            var ordres = banc.OrdresRecus.ToList();
            int rate = ordres.IndexOf("parcage raté"), coupe = ordres.IndexOf("suivi False"), chauffe = ordres.IndexOf("réchauffer");
            Assert.True(rate >= 0 && coupe > rate && chauffe > coupe, string.Join(", ", ordres));
        }

        [FactAvecCiel]
        public async Task Le_pilote_refuse_le_parcage_sans_le_dire_le_suivi_est_coupe_quand_meme() {
            using var banc = BancSequenceur.DeNuit();
            // Ce que fait N.I.N.A. 3.2 quand le pilote lève une erreur : elle va au journal, et la réponse est « réussi »
            Faux.Derriere(banc.FausseMonture)
                .Repondre("ParkTelescope", _ => { banc.Ordres.Enqueue("parcage refusé"); return Task.FromResult(true); })
                .Repondre("SetTrackingEnabled", a => { banc.Ordres.Enqueue("suivi " + a[0]); banc.Monture.TrackingEnabled = (bool)a[0]; return a[0]; });
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; v.RefroidirActif = v.ParkFinActif = true; v.DarksActif = v.FlatsActif = false; });
            await banc.LancerEtFinir();

            var ordres = banc.OrdresRecus.ToList();
            int refuse = ordres.IndexOf("parcage refusé"), coupe = ordres.IndexOf("suivi False"), chauffe = ordres.IndexOf("réchauffer");
            Assert.True(refuse >= 0 && coupe > refuse && chauffe > coupe, string.Join(", ", ordres));
            await banc.Ecran.Attendre(() => banc.VM.ResumeBilan.Contains("n'a pas confirmé son parcage"), "l'avertissement au bilan");
        }

        [FactAvecCiel]
        public async Task La_monture_ne_sait_pas_se_parquer_on_coupe_son_suivi_sans_la_deplacer() {
            using var banc = BancSequenceur.DeNuit();
            banc.Monture.CanPark = false;
            banc.Regler(v => { v.NbPhotosTexte = "2"; v.PoseSecondesTexte = "60"; v.RefroidirActif = v.ParkFinActif = true; v.DarksActif = v.FlatsActif = false; });
            await banc.LancerEtFinir();
            Assert.DoesNotContain("parquer", banc.OrdresRecus);
            Assert.Equal(new[] { "suivi Stopped", "réchauffer" }, banc.OrdresRecus.Where(o => !o.StartsWith("refroidi")).TakeLast(2));
        }

        // Les mêmes règles, sans avoir besoin du ciel : ceux-ci tournent aussi sur GitHub.
        // La fin d'instruction est annoncée comme le fait N.I.N.A., et tout doit
        // être parti AVANT que la méthode rende la main.

        private static void Annoncer(BancSequenceur banc, SequenceItem instruction, SequenceEntityStatus etat) {
            instruction.Status = etat;
            banc.Appeler("QuandMontureDeFin", instruction, new PropertyChangedEventArgs(nameof(SequenceItem.Status)));
        }

        private static BancSequenceur MontureQuiSuit(bool obeit) {
            var banc = new BancSequenceur();
            banc.Monture.Connected = banc.Monture.TrackingEnabled = true;
            Faux.Derriere(banc.FausseMonture).Repondre("SetTrackingEnabled", a => {
                if (obeit) { banc.Monture.TrackingEnabled = (bool)a[0]; }
                return banc.Monture.TrackingEnabled;    // N.I.N.A. répond « suit-elle encore ? »
            });
            return banc;
        }

        [Theory]
        [InlineData(SequenceEntityStatus.FINISHED, true, "pas confirmé son parcage")]   // refus que N.I.N.A. ne signale pas
        [InlineData(SequenceEntityStatus.FAILED, true, "pas confirmé son parcage")]
        [InlineData(SequenceEntityStatus.SKIPPED, true, "pas confirmé son parcage")]
        [InlineData(SequenceEntityStatus.FINISHED, false, "n'a pas confirmé la fin du suivi")]
        public async Task Pas_parquee_suivi_coupe_et_prevenu_tout_de_suite(SequenceEntityStatus etat, bool obeit, string dit) {
            using var banc = MontureQuiSuit(obeit);
            Annoncer(banc, new ParkScope(banc.FausseMonture, Faux.De<IGuiderMediator>()), etat);
            Assert.Contains(Faux.Derriere(banc.FausseMonture).Appels("SetTrackingEnabled"), a => Equals(a.Arguments[0], false));
            await banc.Ecran.Attendre(() => banc.VM.AlerteBlocage.Contains(dit), "l'avertissement");
        }

        [Fact]
        public async Task Bien_parquee_plus_aucun_ordre() {
            using var banc = MontureQuiSuit(true);
            banc.Monture.AtPark = true;
            Annoncer(banc, new ParkScope(banc.FausseMonture, Faux.De<IGuiderMediator>()), SequenceEntityStatus.FINISHED);
            await Task.Delay(300);
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("SetTrackingEnabled"));
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("StopSlew"));
            Assert.Equal("", banc.Lire(v => v.AlerteBlocage));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Sans_parcage_la_coupure_du_suivi_est_verifiee(bool obeit) {
            using var banc = MontureQuiSuit(obeit);
            Annoncer(banc, new SetTracking(banc.FausseMonture) { TrackingMode = TrackingMode.Stopped }, SequenceEntityStatus.FINISHED);
            if (obeit) {
                await Task.Delay(300);
                Assert.False(banc.Monture.TrackingEnabled);
                Assert.Equal("", banc.Lire(v => v.AlerteBlocage));
            } else {
                await banc.Ecran.Attendre(() => banc.VM.AlerteBlocage.Contains("n'a pas confirmé la fin du suivi"), "l'avertissement");
            }
        }

        [Fact]
        public async Task Suivi_coupe_avec_un_peu_de_retard_pas_de_fausse_alerte() {
            using var banc = MontureQuiSuit(true);
            int demandes = 0;
            Faux.Derriere(banc.FausseMonture).Repondre("SetTrackingEnabled", a => ++demandes == 1);  // la première réponse date d'avant l'ordre
            Annoncer(banc, new SetTracking(banc.FausseMonture) { TrackingMode = TrackingMode.Stopped }, SequenceEntityStatus.FINISHED);
            var (phrase, grave) = await banc.Champ<Task<(string, bool)>>("reposDeFin");
            Assert.Equal(2, demandes);
            Assert.False(grave);
            Assert.Contains("suivi du ciel coupé", phrase);
            Assert.Equal("", banc.Lire(v => v.AlerteBlocage));
        }

        [Fact]
        public async Task Annonce_deux_fois_une_seule_verification() {
            using var banc = MontureQuiSuit(true);
            var parquer = new ParkScope(banc.FausseMonture, Faux.De<IGuiderMediator>());
            Annoncer(banc, parquer, SequenceEntityStatus.FAILED);
            var premiere = banc.Champ<Task<(string, bool)>>("reposDeFin");
            Annoncer(banc, parquer, SequenceEntityStatus.FAILED);
            Assert.Same(premiere, banc.Champ<Task<(string, bool)>>("reposDeFin"));
            await premiere;
        }

        [Fact]
        public async Task Ma_soiree_ne_parle_pas_de_photos_quand_c_est_la_monture() {
            using var seq = MontureQuiSuit(true);
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            var soiree = OuvrirSoiree(seq, al);
            Annoncer(seq, new ParkScope(seq.FausseMonture, Faux.De<IGuiderMediator>()), SequenceEntityStatus.FAILED);
            await seq.Ecran.Attendre(() => seq.VM.AlerteBlocage != "", "l'avertissement");
            var sante = typeof(SoireeVM).GetMethod("Sante", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var (texte, _) = seq.Ecran.Faire(() => ((string, System.Windows.Media.Brush))sante.Invoke(soiree, null));
            Assert.Equal("À vérifier : le message est ci-dessous", texte);
        }

        // ---- « Ranger » ----

        [Theory]
        [InlineData(false, true, "Son suivi du ciel est coupé")]
        [InlineData(true, true, "Son suivi du ciel est coupé")]        // N.I.N.A. dit « réussi », la monture n'est pas parquée
        [InlineData(true, false, "coupez son alimentation")]
        public async Task Ranger_parcage_rate_le_suivi_est_coupe_et_rien_n_est_debranche(bool reponse, bool obeit, string dit) {
            using var seq = MontureQuiSuit(obeit);
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            Faux.Derriere(seq.FausseMonture).Repondre("ParkTelescope", _ => Task.FromResult(reponse));
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => soiree.ReparquerVisible, "la fin annoncée du parcage");
            Assert.Equal(!obeit, seq.Monture.TrackingEnabled);
            Assert.True(seq.Monture.Connected);
            Assert.Contains(dit, seq.Ecran.Faire(() => soiree.RangementTexte));
        }

        [Fact]
        public async Task Ranger_parque_debranche_la_monture_puis_attend_la_camera() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            var fini = new TaskCompletionSource();
            FinDeNuit(seq, fini.Task);
            var soiree = OuvrirSoiree(seq, al);

            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => seq.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            await Task.Delay(300);
            Assert.True(seq.Camera.Connected);      // on l'attend
            Assert.Contains("sans attendre", seq.Ecran.Faire(() => soiree.RangementBouton));

            fini.SetResult();
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la fin du rangement");
            Assert.Equal(new[] { "parquer", "débrancher la monture", "réchauffer", "caméra tiède", "débrancher la caméra" }, seq.OrdresRecus);
        }

        [Fact]
        public async Task Deconnecter_sans_attendre_arrete_d_abord_le_rechauffement() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, new TaskCompletionSource().Task);     // ne finira jamais
            var soiree = OuvrirSoiree(seq, al);

            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => seq.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));  // « Déconnecter sans attendre »
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la caméra débranchée");
            Assert.Equal(new[] { "parquer", "débrancher la monture", "réchauffer", "réchauffement arrêté", "débrancher la caméra" }, seq.OrdresRecus);
        }

        [Theory]
        [InlineData(true)]      // N.I.N.A. dit « réussi », le refroidissement tourne toujours
        [InlineData(false)]     // l'instruction échoue : N.I.N.A. ne lève pas d'erreur
        public async Task Rechauffement_rate_la_camera_reste_branchee_et_on_le_dit(bool enSilence) {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, Task.CompletedTask);
            Faux.Derriere(seq.FausseCamera).Repondre("WarmCamera", _ => enSilence ? Task.FromResult(true) : Task.FromException<bool>(new InvalidOperationException("essai")));
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => soiree.RangementTexte.Contains("n'a pas confirmé la fin de son réchauffement"), "l'avertissement");
            Assert.True(seq.Camera.Connected);
            Assert.False(seq.Monture.Connected);
            Assert.Equal(Langue.T("Camera a verifier"), DerniereAlerte(seq));
            Assert.Contains("sans attendre", seq.Ecran.Faire(() => soiree.RangementBouton));

            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));      // « Déconnecter sans attendre »
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la caméra débranchée");
        }

        [Fact]
        public async Task La_monture_suit_encore_on_le_dit_jusqu_au_bout_meme_si_la_camera_reste_froide() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, Task.CompletedTask);
            seq.Monture.CanPark = false;
            Faux.Derriere(seq.FausseMonture).Repondre("SetTrackingEnabled", _ => true);     // elle suit toujours
            var rechauffe = new TaskCompletionSource<bool>();
            Faux.Derriere(seq.FausseCamera).Repondre("WarmCamera", _ => rechauffe.Task);
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => soiree.RangementTexte.Contains("coupez son alimentation maintenant"), "l'avertissement");
            Assert.Equal(Langue.T("Monture a verifier"), DerniereAlerte(seq));

            rechauffe.SetResult(false);
            await seq.Ecran.Attendre(() => soiree.RangementTexte.Contains("Caméra) avant de la débrancher"), "la caméra encore froide");
            Assert.Contains("fin du suivi", seq.Ecran.Faire(() => soiree.RangementTexte));
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la caméra débranchée");
            await seq.Ecran.Attendre(() => soiree.RangementTexte.Contains("Matériel déconnecté, mais la monture"), "l'avertissement final");
        }

        [Fact]
        public async Task Changer_de_camera_encore_froide_demande_un_second_clic() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, Task.CompletedTask);
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => { soiree.ChoisirEtapeCommand.Execute(1); soiree.ChangerCameraCommand.Execute(null); soiree.ActualiserAppareilsCommand.Execute(null); });
            await seq.Ecran.Attendre(() => soiree.ListeAppareilsInfo.Contains("encore froide"), "l'avertissement, au lieu de : " + seq.Ecran.Faire(() => soiree.ListeAppareilsInfo));
            Assert.True(seq.Camera.Connected);
            seq.Ecran.Faire(() => soiree.ActualiserAppareilsCommand.Execute(null));
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la caméra débranchée");
        }

        [Fact]
        public void Pendant_la_fin_de_nuit_plus_d_alerte_aucune_photo() {
            using var banc = MontureQuiSuit(true);
            var parquer = new ParkScope(banc.FausseMonture, Faux.De<IGuiderMediator>());
            banc.Mettre("finMonture", parquer);
            banc.Mettre("derniereActivite", DateTime.UtcNow.AddHours(-1));
            parquer.Status = SequenceEntityStatus.RUNNING;
            banc.Ecran.Faire(() => banc.Appeler("SurveillerBlocage"));
            Assert.Equal("", banc.Lire(v => v.AlerteBlocage));
            parquer.Status = SequenceEntityStatus.CREATED;      // pas commencée : là, l'alerte est utile
            banc.Ecran.Faire(() => banc.Appeler("SurveillerBlocage"));
            Assert.Contains("Aucune nouvelle photo", banc.Lire(v => v.AlerteBlocage));
        }

        [Fact]
        public async Task Camera_deja_tiede_on_range_tout_de_suite() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, Task.CompletedTask);
            seq.Camera.CoolerOn = false;
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => !seq.Camera.Connected, "la fin du rangement");
            Assert.DoesNotContain("réchauffer", seq.OrdresRecus);
        }

        // ---- Changer de profil ----

        [Fact]
        public void Alignement_un_autre_profil_tout_est_relu() {
            using var al = new BancAlignement();
            al.Ecran.Faire(() => al.VM.MontureGoto = false);
            al.Cliquer(v => v.OuvrirModificationPositionCommand);
            al.Cliquer(v => v.OuvrirModificationMaterielCommand);
            Assert.True(al.Lire(v => v.ModificationPositionOuverte && v.ModificationMaterielOuverte));

            var autre = new Profile("Autre");
            autre.TelescopeSettings.FocalLength = 135;
            autre.AstrometrySettings.Latitude = -33.5;
            autre.AstrometrySettings.Longitude = 151;
            al.ChangerDeProfil(autre);

            // Un formulaire resté ouvert écrirait l'ancien lieu dans le nouveau profil
            Assert.False(al.Lire(v => v.ModificationPositionOuverte || v.ModificationMaterielOuverte));
            Assert.Contains("135", al.Lire(v => v.MaterielTexte));
            Assert.Contains("33", al.Lire(v => v.PositionTexte));
            Assert.True(al.Lire(v => v.MontureGoto));       // le réglage du nouveau profil (oui par défaut)
            al.ChangerDeProfil(al.Profil);
            Assert.False(al.Lire(v => v.MontureGoto));      // … et celui de l'ancien, retrouvé
            Assert.Contains("480", al.Lire(v => v.MaterielTexte));
        }

        [FactAvecCiel]
        public void Sequenceur_un_autre_profil_la_cible_de_l_ancien_est_oubliee() {
            using var banc = BancSequenceur.DeNuit();
            banc.Regler(v => v.NbPhotosTexte = "37");
            banc.Mettre("dernierCentrageCible", "NGC 7000");
            banc.Mettre("previsionsNuages", new System.Collections.Generic.List<Tuple<DateTime, int>>());
            banc.ChangerDeProfil(new Profile("Autre"));
            Assert.Null(banc.Lire(v => v.CibleChoisie));
            Assert.Equal("", banc.Champ<string>("dernierCentrageCible"));
            Assert.Null(banc.Lire(v => v.PrevisionsNuages));
            Assert.NotEqual("37", banc.Lire(v => v.NbPhotosTexte));
        }

        [FactAvecCiel]
        public async Task Sequenceur_un_autre_profil_pendant_la_serie_elle_continue() {
            using var banc = BancSequenceur.DeNuit();
            banc.Regler(v => { v.NbPhotosTexte = "3"; v.PoseSecondesTexte = "60"; v.DarksActif = v.FlatsActif = false; });
            string cible = null;
            var autre = new Profile("Autre");       // même terrasse, autre matériel
            autre.AstrometrySettings.Latitude = banc.Profil.AstrometrySettings.Latitude;
            autre.AstrometrySettings.Longitude = banc.Profil.AstrometrySettings.Longitude;
            autre.ImageFileSettings.FilePath = banc.DossierPhotos;
            banc.PendantLaPose = n => {
                if (n == 2) { banc.ChangerDeProfil(autre); cible = banc.Lire(v => v.CibleChoisie?.NomCatalogue); }
                return Task.CompletedTask;
            };
            await banc.LancerEtFinir();
            Assert.Equal("NGC 7000", cible);
            Assert.Equal(3, banc.OrdresRecus.Count(o => o == "photo LIGHT"));
        }

        [Fact]
        public void Ma_soiree_suit_le_changement_de_profil() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            var soiree = OuvrirSoiree(seq, al);
            int toutRelu = 0;
            seq.Ecran.Faire(() => soiree.PropertyChanged += (s, e) => { if (e.PropertyName == "") { toutRelu++; } });
            seq.ChangerDeProfil(new Profile("Autre"));
            Assert.Equal(1, toutRelu);
        }

        // ---- N.I.N.A. se ferme ----

        private sealed class FenetreCommeNina : System.Windows.Window {
            public readonly System.Collections.Generic.List<string> Ordre = new System.Collections.Generic.List<string>();
            protected override void OnClosing(CancelEventArgs e) { Ordre.Add("N.I.N.A. se ferme"); base.OnClosing(e); }
        }

        [Fact]
        public void On_est_prevenu_avant_que_N_I_N_A_debranche_le_materiel() {
            using var ecran = new FilEcran();
            var ordre = ecran.Faire(() => {
                var f = new FenetreCommeNina { Left = -20000, Top = -20000, Width = 100, Height = 100, ShowInTaskbar = false, ShowActivated = false };
                f.Closing += (s, e) => f.Ordre.Add("matériel débranché");
                Assert.False(AvantFermeture.Prevenir(f, () => { }));    // pas encore affichée
                f.Show();
                Assert.True(AvantFermeture.Prevenir(f, () => f.Ordre.Add("prévenu")));
                f.Close();
                return f.Ordre;
            });
            Assert.Equal(new[] { "prévenu", "N.I.N.A. se ferme", "matériel débranché" }, ordre);
        }

        [Fact]
        public async Task Fermer_pendant_le_test_de_la_monture_arrete_les_deux_axes_avant_la_deconnexion() {
            using var al = new BancAlignement();
            al.Monture.Connected = true;
            var fausse = Faux.Derriere(al.FausseMonture);
            al.Cliquer(v => v.TestChargeCommand);
            await al.Ecran.Attendre(() => fausse.Appels("MoveAxis").Any(a => Convert.ToDouble(a.Arguments[1]) != 0), "le premier mouvement", 30);
            int avant = al.Ecran.Faire(() => {
                int deja = fausse.Appels("MoveAxis").Count();
                al.VM.ArreterAvantFermeture();
                al.Monture.Connected = false;       // N.I.N.A. débranche aussitôt après
                return deja;
            });
            await al.Ecran.Attendre(() => !al.VM.TestChargeEnCours, "la fin du test", 30);
            var apres = fausse.Appels("MoveAxis").Skip(avant).ToList();
            Assert.Equal(new[] { TelescopeAxes.Primary, TelescopeAxes.Secondary }, apres.Take(2).Select(a => (TelescopeAxes)a.Arguments[0]));
            Assert.All(apres, a => Assert.Equal(0.0, Convert.ToDouble(a.Arguments[1])));
            Assert.Contains(fausse.Appels("SetTrackingEnabled"), a => Equals(a.Arguments[0], false));
        }

        [Fact]
        public void Fermer_plus_un_abonnement_plus_un_minuteur() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            var soiree = OuvrirSoiree(seq, al);
            var profils = Faux.Derriere(seq.FauxProfils);
            var minuteurs = new[] {
                Minuteur(soiree, "minuteur"), Minuteur(seq.VM, "tableauBordMinuteur"), Minuteur(al.VM, "montureMinuteur") };
            Assert.All(minuteurs, m => Assert.True(m.IsEnabled));
            Assert.Equal(
                "ModeDebutant.Sequenceur.SequenceurDockableVM.QuandProfilChange, ModeDebutant.Soiree.SoireeVM.QuandProfilChange"
                + "|ModeDebutant.Sequenceur.SequenceurDockableVM.QuandLieuChange, ModeDebutant.Soiree.SoireeVM.QuandLieuChange"
                + "|ModeDebutant.AlignementPolaire.AlignementPolaireDockableVM.QuandProfilChange"
                + "|ModeDebutant.AlignementPolaire.AlignementPolaireDockableVM.QuandLieuChange",
                profils.Abonnes("ProfileChanged") + "|" + profils.Abonnes("LocationChanged") + "|" + al.Profils.Abonnes("ProfileChanged") + "|" + al.Profils.Abonnes("LocationChanged"));

            seq.Ecran.Faire(() => { soiree.Fermer(); seq.VM.Fermer(); al.VM.Fermer(); });

            Assert.All(minuteurs, m => Assert.False(m.IsEnabled));
            Assert.Equal("", profils.Abonnes("ProfileChanged") + profils.Abonnes("LocationChanged"));
            Assert.Equal("", al.Profils.Abonnes("ProfileChanged") + al.Profils.Abonnes("LocationChanged"));
            Assert.Equal(0, Faux.Derriere(seq.FausseImagerie).NbAbonnes("ImagePrepared"));
            Assert.Equal(0, Faux.Derriere(al.FausseImagerie).NbAbonnes("ImagePrepared"));
            Assert.Equal(0, Faux.Derriere(seq.FauxDisque).NbAbonnes("ImageSaved"));
            Assert.Equal(al.Radio.Appels("Subscribe").Select(a => a.Arguments[0]), al.Radio.Appels("Unsubscribe").Select(a => a.Arguments[0]));

            // Deux fois de suite : sans danger
            seq.Ecran.Faire(() => { soiree.Fermer(); seq.VM.Fermer(); al.VM.Fermer(); });
        }

        [Fact]
        public async Task Fermer_arrete_le_rechauffement_en_cours() {
            using var seq = new BancSequenceur();
            using var al = new BancAlignement(seq.Ecran, seq.Occupation);
            FinDeNuit(seq, new TaskCompletionSource().Task);
            var soiree = OuvrirSoiree(seq, al);
            seq.Ecran.Faire(() => soiree.RangerCommand.Execute(null));
            await seq.Ecran.Attendre(() => seq.OrdresRecus.Contains("réchauffer"), "le réchauffement");
            seq.Ecran.Faire(() => { soiree.Fermer(); seq.VM.Fermer(); });
            await seq.Ecran.Attendre(() => seq.OrdresRecus.Contains("réchauffement arrêté"), "l'arrêt du réchauffement");
        }

        private static System.Windows.Threading.DispatcherTimer Minuteur(object ecran, string champ) =>
            (System.Windows.Threading.DispatcherTimer)ecran.GetType()
                .GetField(champ, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ecran);

        // ---- Les jetons d'arrêt ----

        [Fact]
        public void Annulation_ne_leve_jamais_d_erreur() {
            Annulation.Arreter(null);
            var a = new CancellationTokenSource();
            var jeton = a.Token;
            var b = Annulation.Remplacer(a);
            Assert.True(jeton.IsCancellationRequested);
            Assert.False(b.IsCancellationRequested);
            Annulation.Arreter(a);          // déjà libéré
            Annulation.Fermer(ref b);
            Assert.Null(b);
            Annulation.Fermer(ref b);
        }
    }
}
