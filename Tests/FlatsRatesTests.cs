using System.Threading.Tasks;
using Xunit;
using static ModeDebutant.Tests.NuitDEssai;

namespace ModeDebutant.Tests {

    /// <summary>Les flats ratés : on dit pourquoi, on peut recommencer, et les
    /// photos ne risquent rien.</summary>
    public class FlatsRatesTests {

        [Theory]
        [InlineData(10.0, "Pas assez de lumière")]          // bouchon resté en place
        [InlineData(100000000.0, "Trop de lumière")]        // écran à fond, plein soleil
        public async Task Mauvaise_lumiere_on_dit_laquelle_et_on_peut_recommencer(double clarteParSeconde, string attendu) {
            using var banc = Banc(darks: 0);
            banc.Lumiere = s => clarteParSeconde * s;
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("flats", Etape(banc));
            Assert.Equal("⚠ Pas de bon temps de pose trouvé", banc.Lire(v => v.TitreAttenteFlats));
            Assert.Contains(attendu, banc.Lire(v => v.AttenteFlatsTexte));
            Assert.Equal(0, Gardees(banc, "FLAT"));

            // On corrige la lumière et on relance : tout se finit bien
            banc.Lumiere = s => 30000 * s;
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("✅ Série complète !", banc.Lire(v => v.TitreBilan));
            Assert.Contains("4 flats", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task La_camera_refuse_les_flats_on_n_accuse_pas_la_lumiere() {
            using var banc = Banc(darks: 0);
            await banc.LancerEtFinir();
            banc.PoseReussie = n => false;
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("flats", Etape(banc));
            Assert.Contains("La caméra n'a pas réussi", banc.Lire(v => v.TitreAttenteFlats));
            Assert.DoesNotContain("Trop de lumière", banc.Lire(v => v.AttenteFlatsTexte));
        }

        [Fact]
        public async Task Flats_brules_on_le_dit_et_le_bilan_ne_les_compte_pas() {
            using var banc = Banc(darks: 0);
            banc.PartBrulee = 0.2;
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("flats", Etape(banc));
            Assert.Equal("⚠ Flats trop clairs par endroits", banc.Lire(v => v.TitreAttenteFlats));
            await Cliquer(banc, v => v.PasserFlatsCommand);
            Assert.Equal("bilan", Etape(banc));
            Assert.DoesNotContain("flats", banc.Lire(v => v.ResumeBilan));
        }

        [Fact]
        public async Task Quelques_pixels_chauds_ne_font_pas_un_flat_brule() {
            using var banc = Banc(darks: 0);
            banc.PartBrulee = 0.005;
            await banc.LancerEtFinir();
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("✅ Série complète !", banc.Lire(v => v.TitreBilan));
        }

        [Fact]
        public async Task Flats_arretes_en_route_les_photos_restent_au_bilan() {
            using var banc = Banc(darks: 0);
            await banc.LancerEtFinir();
            banc.PendantLaPose = async n => {
                if (Gardees(banc, "FLAT") < 2) { return; }
                await Task.Yield();
                banc.Cliquer(v => v.ArreterCommand);
            };
            await Cliquer(banc, v => v.LancerFlatsCommand);
            Assert.Equal("⏹ Flats arrêtés", banc.Lire(v => v.TitreAttenteFlats));
            Assert.Contains("2 flats sur 4", banc.Lire(v => v.AttenteFlatsTexte));
            await Cliquer(banc, v => v.PasserFlatsCommand);
            string resume = banc.Lire(v => v.ResumeBilan);
            Assert.True(resume.Contains("3 photos de 60 s") && resume.Contains("2 flats"), resume);
        }
    }
}
