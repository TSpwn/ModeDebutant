using ModeDebutant.Sequenceur;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static ModeDebutant.Tests.NuitDEssai;

namespace ModeDebutant.Tests {

    /// <summary>Une petite nuit : quelques photos, flats et darks, dans le vrai panneau.</summary>
    internal static class NuitDEssai {

        public static BancSequenceur Banc(int photos = 3, int flats = 4, int darks = 2) {
            var banc = new BancSequenceur();
            banc.Regler(v => {
                v.NbPhotosTexte = photos.ToString(); v.PoseSecondesTexte = "60";
                v.FlatsActif = flats > 0; v.NbFlatsTexte = flats.ToString();
                v.DarksActif = darks > 0; v.NbDarksTexte = darks.ToString();
            });
            return banc;
        }

        public static async Task Cliquer(BancSequenceur banc, Func<SequenceurDockableVM, System.Windows.Input.ICommand> bouton) {
            banc.Cliquer(bouton);
            await banc.AttendreLaFin();
        }

        public static int Gardees(BancSequenceur banc, string type) => banc.Gardees.Count(t => t == type);

        public static string Etape(BancSequenceur banc) => banc.Lire(v =>
            v.EnAttenteFlats ? "flats" : v.EnAttenteDarks ? "darks" : v.EstTerminee ? "bilan" : "autre");
    }

    /// <summary>Une nuit entière, jusqu'au bilan : photos, flats, darks, dans
    /// tous les ordres possibles.</summary>
    public class NuitCompleteTests {

        // ---- Photos, flats, darks, bilan ----

        [Fact]
        public async Task Des_photos_sans_etoile_sont_signalees_au_bilan() {
            using var banc = Banc(photos: 4, flats: 0, darks: 0);
            banc.Etoiles = n => n <= 1 ? 0 : 100;
            await banc.LancerEtFinir();
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.Contains("Aucune étoile sur ", resume);
            Assert.Contains("regardez-les avant de les assembler", resume);
        }

        [Fact]
        public async Task Une_belle_serie_ne_parle_pas_de_photos_vides() {
            using var banc = Banc(flats: 0, darks: 0);
            await banc.LancerEtFinir();
            Assert.DoesNotContain("Aucune étoile", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task Photos_flats_darks_bilan() {
            using var banc = Banc();
            banc.Regler(v => { v.GainSerieTexte = "120"; v.OffsetSerieTexte = "8"; v.BinningSerieTexte = "2"; });
            await banc.LancerEtFinir();
            Assert.Equal("flats", Etape(banc));
            Assert.Equal("✅ Photos terminées !", banc.Lire(v => v.TitreAttenteFlats));
            Assert.Contains("Posez l'écran lumineux", banc.Lire(v => v.AttenteFlatsTexte));

            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("darks", Etape(banc));
            Assert.Equal("✅ Flats terminés !", banc.Lire(v => v.TitreAttenteDarks));
            Assert.Contains("4 flats de ", banc.Lire(v => v.AttenteDarksTexte));

            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("bilan", Etape(banc));
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.True(resume.Contains("3 photos de 60 s") && resume.Contains("2 darks") && resume.Contains("4 flats"), resume);
            Assert.Equal("3 / 3", banc.Lire(v => v.CompteurTexte)); // le grand chiffre compte les PHOTOS, pas les 2 darks
            Assert.Equal((3, 4, 2), (Gardees(banc, "LIGHT"), Gardees(banc, "FLAT"), Gardees(banc, "DARK")));

            // Mêmes réglages partout ; seul le temps de pose des flats change
            Assert.All(banc.Poses, p => Assert.Equal((120, 8, (short)2), (p.Gain, p.Offset, p.Binning.X)));
            Assert.All(banc.Poses.Where(p => p.ImageType != "FLAT"), p => Assert.Equal(60, p.ExposureTime));
            // Les flats gardés ont tous la même clarté : 40 %, à 10 % près
            double pose = banc.Poses.Where(p => p.ImageType == "FLAT").TakeLast(4).Select(p => p.ExposureTime).Distinct().Single();
            Assert.InRange(banc.Lumiere(pose) / 65535, 0.36, 0.44);
        }

        // ---- Le bouchon oublié avant les darks ----

        [Fact]
        public async Task Bouchon_oublie_les_darks_attendent() {
            using var banc = Banc();
            bool couvert = false;
            banc.EtoilesSousLeBouchon = () => couvert ? 2 : 300;
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.PasserFlatsCommand);
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("darks", Etape(banc));
            Assert.StartsWith("⚠ Le bouchon", banc.Lire(v => v.AttenteDarksTexte));
            Assert.Equal(0, Gardees(banc, "DARK"));      // rien d'inutilisable sur le disque

            couvert = true;
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.Equal(2, Gardees(banc, "DARK"));
        }

        [Fact]
        public async Task Bouchon_signale_a_tort_un_second_appui_lance_les_darks() {
            using var banc = Banc();
            banc.EtoilesSousLeBouchon = () => 300;
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.PasserFlatsCommand);
            await Cliquer(banc, v => v.LancerDarksCommand);
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.Equal(2, Gardees(banc, "DARK"));
        }

        [Theory]
        [InlineData(0, 0.01, false)]    // le noir
        [InlineData(8, 0.02, false)]    // quelques pixels chauds
        [InlineData(300, 0.05, true)]   // le ciel
        [InlineData(0, 0.4, true)]      // l'aube ou une lampe : clair, sans étoile
        public void Le_tube_est_il_decouvert(int etoiles, double clarte, bool decouvert) =>
            Assert.Equal(decouvert, VeilleEtoiles.TubeDecouvert(etoiles, clarte));

        [Fact]
        public async Task Flats_sans_darks_on_va_droit_au_bilan() {
            using var banc = Banc(darks: 0);
            await banc.LancerEtFinir();
            Assert.False(banc.Lire(v => v.FlatsReportables));     // rien après quoi les reporter
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.Equal("✅ Série complète !", banc.Lire(v => v.TitreBilan));
            Assert.DoesNotContain("darks", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task Flats_reportes_ils_reviennent_apres_les_darks() {
            using var banc = Banc();
            await banc.LancerEtFinir();
            Assert.True(banc.Lire(v => v.FlatsReportables));
            await Cliquer(banc, v => v.FlatsApresDarksCommand);
            Assert.Equal("darks", Etape(banc));
            Assert.Contains("Les flats attendront", banc.Lire(v => v.AttenteDarksTexte));

            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("flats", Etape(banc));
            Assert.Equal("✅ Darks terminés — il reste les flats", banc.Lire(v => v.TitreAttenteFlats));
            Assert.Contains("Retirez le bouchon", banc.Lire(v => v.AttenteFlatsTexte));
            Assert.False(banc.Lire(v => v.FlatsReportables));     // une fois, pas deux

            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("bilan", Etape(banc));
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.True(resume.Contains("3 photos de 60 s") && resume.Contains("2 darks") && resume.Contains("4 flats"), resume);
            Assert.Equal(new[] { "LIGHT", "DARK", "FLAT" }, banc.Gardees.Distinct());
        }

        [Fact]
        public async Task Flats_reportes_puis_darks_refuses_les_flats_restent_proposes() {
            using var banc = Banc();
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.FlatsApresDarksCommand);
            await Cliquer(banc, v => v.PasserDarksCommand);
            Assert.Equal("flats", Etape(banc));
            await Cliquer(banc, v => v.PasserFlatsCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.Equal("✅ Série terminée !", banc.Lire(v => v.TitreBilan));
            Assert.Contains("3 photos de 60 s", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task Flats_passes_les_darks_puis_un_bilan_sans_flats() {
            using var banc = Banc();
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.PasserFlatsCommand);
            Assert.Equal("darks", Etape(banc));
            Assert.Contains("Flats sautés", banc.Lire(v => v.AttenteDarksTexte));
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.DoesNotContain("flats", banc.Lire(v => v.ResumeBilan));
            Assert.Equal(0, Gardees(banc, "FLAT"));
        }

        [Fact]
        public async Task Serie_ecourtee_le_bilan_garde_le_vrai_compte_de_photos() {
            using var banc = Banc(photos: 5);
            banc.PendantLaPose = async n => {
                if (n != 3) { return; }
                await Task.Yield();
                banc.Cliquer(v => v.ArreterCommand);
            };
            await banc.LancerEtFinir();
            Assert.Equal("flats", Etape(banc));
            Assert.Contains("2 photos dans la boîte", banc.Lire(v => v.TitreAttenteFlats));
            Assert.Contains("à votre demande", banc.Lire(v => v.AttenteFlatsTexte));
            await Cliquer(banc, v => v.LancerFlatsCommand);
            await Cliquer(banc, v => v.LancerDarksCommand);
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.Equal("⏹ Série arrêtée", banc.Lire(v => v.TitreBilan));
            Assert.True(resume.Contains("2 photos sur 5") && resume.Contains("2 darks") && resume.Contains("4 flats"), resume);
        }

        [Fact]
        public async Task Serie_ecourtee_puis_darks_le_bilan_ne_crie_pas_victoire() {
            using var banc = Banc(photos: 5, flats: 0);
            banc.PendantLaPose = async n => {
                if (n != 3) { return; }
                await Task.Yield();
                banc.Cliquer(v => v.ArreterCommand);
            };
            await banc.LancerEtFinir();
            Assert.Equal("darks", Etape(banc));
            await Cliquer(banc, v => v.LancerDarksCommand);
            Assert.Equal("⏹ Série arrêtée", banc.Lire(v => v.TitreBilan));
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.True(resume.Contains("2 photos sur 5") && resume.Contains("2 darks"), resume);
        }

        [FactAvecNina]
        public async Task La_monture_ne_suit_plus_le_ciel_pendant_les_flats() {
            using var banc = Banc(darks: 0);
            banc.Monture.Connected = true;
            await banc.LancerEtFinir();
            while (banc.Ordres.TryDequeue(out _)) { }
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("suivi Stopped", banc.OrdresRecus.First());
        }

        [Fact]
        public async Task Panneau_motorise_il_se_ferme_et_s_allume_tout_seul() {
            using var banc = Banc(darks: 0);
            banc.PanneauFlats = new NINA.Equipment.Equipment.MyFlatDevice.FlatDeviceInfo {
                Connected = true, SupportsOpenClose = true, SupportsOnOff = true, MinBrightness = 0, MaxBrightness = 200
            };
            var panneau = Faux.Derriere(banc.FauxPanneauFlats);
            panneau.Repondre("CloseCover", _ => { banc.PanneauFlats.CoverState = NINA.Equipment.Interfaces.CoverState.Closed; return Task.FromResult(true); });
            panneau.Repondre("ToggleLight", a => { banc.PanneauFlats.LightOn = a.OfType<bool>().First(); return Task.FromResult(true); });
            panneau.Repondre("SetBrightness", a => { banc.PanneauFlats.Brightness = a.OfType<int>().First(); return Task.FromResult(true); });
            await banc.LancerEtFinir();
            Assert.Contains("rien à poser", banc.Lire(v => v.AttenteFlatsTexte));
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.Single(panneau.Appels("CloseCover"));
            Assert.Equal(100, panneau.Appels("SetBrightness").First().Arguments[0]);     // le milieu de sa plage
        }
    }
}
