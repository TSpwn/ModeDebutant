using ModeDebutant.Sequenceur;
using System.Linq;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Une série qui ne montre rien dès la première photo (capuchon
    /// oublié) : sans alerte, toute la nuit serait passée à photographier du noir.</summary>
    public class PhotosNoiresTests {

        private static int[] AlertesPour(params int[] etoiles) {
            var veille = new VeilleEtoiles();
            return etoiles.Select((n, i) => veille.NoterDepart(n) ? i + 1 : 0).Where(i => i > 0).ToArray();
        }

        [Fact]
        public void Une_seule_alerte_a_la_cinquieme_photo_noire() =>
            Assert.Equal(new[] { 5 }, AlertesPour(0, 0, 0, 0, 0, 0, 0, 0));

        [Fact]
        public void Le_bruit_ne_passe_pas_pour_des_etoiles() =>
            Assert.Equal(new[] { 5 }, AlertesPour(1, 0, 2, 0, 1, 0));

        [Fact]
        public void De_vraies_etoiles_meme_une_fois_et_on_se_tait() =>
            Assert.Empty(AlertesPour(0, 0, 12, 0, 0, 0, 0, 0, 0));

        [Fact]
        public void Le_message_s_en_va_quand_les_etoiles_arrivent() {
            var veille = new VeilleEtoiles();
            for (int i = 0; i < 6; i++) { veille.NoterDepart(0); }
            Assert.True(veille.RienDepuisLeDebut);
            veille.NoterDepart(40);
            Assert.False(veille.RienDepuisLeDebut);
        }
    }
}
