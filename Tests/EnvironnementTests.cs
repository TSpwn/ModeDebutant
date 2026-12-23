using System;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Les tests ne lisent et n'écrivent rien chez l'utilisateur.</summary>
    public class EnvironnementTests {

        [Theory]
        [InlineData(Environment.SpecialFolder.LocalApplicationData)] // langue, appareils déjà vus
        [InlineData(Environment.SpecialFolder.Desktop)]              // compte rendu du test de monture
        public void Les_dossiers_de_l_utilisateur_sont_hors_d_atteinte(Environment.SpecialFolder dossier) {
            Assert.StartsWith(Environnement.Dossier, Environment.GetFolderPath(dossier), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Les_tests_parlent_francais_quelle_que_soit_la_langue_choisie_dans_N_I_N_A() {
            Assert.False(Langue.EnAnglais);
        }
    }
}
