using NINA.Core.Model.Equipment;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static ModeDebutant.Tests.NuitDEssai;

namespace ModeDebutant.Tests {

    /// <summary>Le moteur de mise au point et le guidage : dans le bon ordre,
    /// jamais au prix d'une photo, et rien de changé quand il n'y en a pas.</summary>
    public class MiseAuPointEtGuidageTests {

        // ---- Mise au point et guidage ----

        private static void AvecMoteurEtGuidage(BancSequenceur banc, string guideur = "PHD2_Single") {
            banc.Moteur = new FocuserInfo { Connected = true, Temperature = 5 };
            banc.Guidage.Connected = true;
            banc.Guidage.DeviceId = guideur;
            banc.Regler(v => { v.MiseAuPointAutoActif = true; v.DitherActif = false; });
        }

        [Fact]
        public async Task Mise_au_point_puis_guidage_puis_photos_et_le_guidage_s_arrete_a_la_fin() {
            using var banc = Banc(photos: 2, flats: 0, darks: 0);
            AvecMoteurEtGuidage(banc);
            await banc.LancerEtFinir();
            // (« guider » est redemandé avant chaque photo : sans effet si PHD2 guide déjà)
            Assert.Equal("mise au point, guider, guider, photo LIGHT, guider, photo LIGHT, arrêter le guidage",
                string.Join(", ", banc.OrdresRecus));
            string notes = banc.Lire(v => v.NotesSerie);
            Assert.True(notes.Contains("Mise au point automatique") && notes.Contains("Guidage démarré tout seul"), notes);
        }

        [Fact]
        public async Task Avec_une_roue_le_filtre_est_pose_avant_la_mise_au_point() {
            using var banc = Banc(photos: 1, flats: 0, darks: 0);
            var rouge = new FilterInfo("Rouge", 0, 0);
            await Task.Run(() => banc.Profil.FilterWheelSettings.FilterWheelFilters.Add(rouge));     // (liste créée hors écran)
            banc.Roue = new NINA.Equipment.Equipment.MyFilterWheel.FilterWheelInfo { Connected = true };
            AvecMoteurEtGuidage(banc);
            banc.Regler(v => v.FiltreSerieTexte = "Rouge");
            await banc.LancerEtFinir();
            var types = BancSequenceur.Instructions(banc.Racine).Select(i => i.GetType().Name).ToList();
            Assert.InRange(types.IndexOf("SwitchFilter"), 0, types.IndexOf("RunAutofocus") - 1);
            Assert.InRange(types.IndexOf("RunAutofocus"), 0, types.IndexOf("StartGuiding") - 1);
            Assert.InRange(types.IndexOf("StartGuiding"), 0, types.IndexOf("SmartExposure") - 1);
        }

        [Fact]
        public async Task Mise_au_point_ratee_toutes_les_photos_sont_prises() {
            using var banc = Banc(photos: 6, flats: 0, darks: 0);
            AvecMoteurEtGuidage(banc);
            banc.MiseAuPointReussie = () => false;
            string pendant = null;
            banc.PendantLaPose = n => { pendant ??= banc.Lire(v => v.MessageMateriel); return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(6, Gardees(banc, "LIGHT"));
            Assert.Equal(1, banc.OrdresRecus.Count(o => o == "mise au point ratée"));     // on ne s'acharne pas
            Assert.Contains("Mise au point automatique ratée", pendant);
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
            Assert.Equal("", banc.Lire(v => v.MessageMateriel));
        }

        [Fact]
        public async Task Etoile_guide_perdue_la_serie_continue_sans_guidage() {
            using var banc = Banc(photos: 6, flats: 0, darks: 0);
            AvecMoteurEtGuidage(banc);
            banc.GuidageReussi = () => false;
            string pendant = null;
            banc.PendantLaPose = n => { if (n == 5) { pendant = banc.Lire(v => v.MessageMateriel); } return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(6, Gardees(banc, "LIGHT"));
            Assert.Equal(3, banc.OrdresRecus.Count(o => o == "guidage raté"));            // trois essais, puis repos
            Assert.Contains("La série continue sans guidage", pendant);
        }

        [Fact]
        public async Task Etoile_guide_retrouvee_le_message_disparait() {
            using var banc = Banc(photos: 4, flats: 0, darks: 0);
            AvecMoteurEtGuidage(banc);
            int essais = 0;
            banc.GuidageReussi = () => ++essais > 1;
            var messages = new List<string>();
            banc.PendantLaPose = n => { messages.Add(banc.Lire(v => v.MessageMateriel)); return Task.CompletedTask; };
            await banc.LancerEtFinir();
            Assert.Equal(4, Gardees(banc, "LIGHT"));
            Assert.All(messages, m => Assert.Equal("", m));
        }

        [Fact]
        public async Task Serie_arretee_a_la_main_le_guidage_est_lache() {
            using var banc = Banc(photos: 5, darks: 0);
            AvecMoteurEtGuidage(banc);
            banc.PendantLaPose = async n => {
                if (n != 2) { return; }
                await Task.Yield();
                banc.Cliquer(v => v.ArreterCommand);
            };
            await banc.LancerEtFinir();
            Assert.Equal("arrêter le guidage", banc.OrdresRecus.Last());
        }

        [Fact]
        public async Task Les_flats_et_les_darks_se_font_sans_guidage_ni_mise_au_point() {
            using var banc = Banc();
            AvecMoteurEtGuidage(banc);
            await banc.LancerEtFinir();
            Assert.Equal("arrêter le guidage", banc.OrdresRecus.Last());
            while (banc.Ordres.TryDequeue(out _)) { }
            await Cliquer(banc, v => v.LancerFlatsCommand);
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.All(banc.OrdresRecus, o => Assert.StartsWith("photo ", o));
        }

        // ---- Sans matériel de plus : la même séquence qu'avant ----

        /// <summary>La séquence, en une ligne : « Bloc[instructions] ?condition !déclencheur ».</summary>
        private static string Decrire(ISequenceItem item) {
            string texte = item.GetType().Name;
            if (item is ISequenceContainer bloc) { texte += "[" + string.Join(" ", bloc.GetItemsSnapshot().Select(Decrire)) + "]"; }
            if (item is IConditionable avecConditions) { texte += string.Concat(avecConditions.GetConditionsSnapshot().Select(c => " ?" + c.GetType().Name)); }
            if (item is ITriggerable avecDeclencheurs) { texte += string.Concat(avecDeclencheurs.GetTriggersSnapshot().Select(d => " !" + d.GetType().Name)); }
            return texte;
        }

        // Relevé sur la version d'avant le matériel (c69e566)
        private const string SequenceDeBase = "SequenceRootContainer[StartAreaContainer[] "
            + "TargetAreaContainer[DeepSkyObjectContainer[SmartExposure[SwitchFilter TakeExposure] ?LoopCondition !DitherAfterExposures]] "
            + "EndAreaContainer[]]";

        [Theory]
        [InlineData(false, null)]                  // ni moteur, ni guideur
        [InlineData(true, null)]                   // la case est cochée, mais aucun moteur n'est branché
        [InlineData(false, "Direct_Guider")]       // un « guideur » qui ne guide pas
        public async Task Sans_moteur_ni_guideur_la_sequence_ne_change_pas(bool miseAuPointCochee, string guideur) {
            using var banc = Banc(photos: 2, flats: 0, darks: 0);
            banc.Guidage.Connected = guideur != null;
            banc.Guidage.DeviceId = guideur;
            banc.Regler(v => { v.MiseAuPointAutoActif = miseAuPointCochee; v.DitherActif = v.PauseCielActive = v.ArretFenetreActif = false; });
            await banc.LancerEtFinir();
            Assert.Equal(SequenceDeBase, Decrire(banc.Racine));
            Assert.Equal("photo LIGHT, photo LIGHT", string.Join(", ", banc.OrdresRecus));
            Assert.Equal(miseAuPointCochee, banc.Lire(v => v.NotesSerie).Contains("moteur non connecté"));
        }

        [Fact]
        public async Task Moteur_branche_mais_case_decochee_rien_ne_change() {
            using var banc = Banc(photos: 1, flats: 0, darks: 0);
            banc.Moteur = new FocuserInfo { Connected = true };
            banc.Regler(v => v.PauseCielActive = v.ArretFenetreActif = false);
            await banc.LancerEtFinir();
            Assert.Equal(SequenceDeBase, Decrire(banc.Racine));
        }
    }
}
