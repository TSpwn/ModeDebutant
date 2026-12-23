using System;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Le journal des erreurs que l'écran ne montre pas.</summary>
    public class ErreurIgnoreeTests {
        private static readonly DateTime Debut = new DateTime(2026, 12, 22, 3, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void La_premiere_erreur_est_ecrite_avec_ce_qu_on_faisait() {
            string ligne = ErreurIgnoree.Ligne("essai première", new InvalidOperationException("panne"), Debut);
            Assert.Contains("essai première", ligne);
            Assert.Contains("InvalidOperationException", ligne);
            Assert.Contains("panne", ligne);
        }

        [Fact]
        public void La_meme_erreur_ne_remplit_pas_le_journal() {
            Assert.NotNull(ErreurIgnoree.Ligne("essai répétée", new Exception("a"), Debut));
            for (int s = 1; s < 600; s++) {
                Assert.Null(ErreurIgnoree.Ligne("essai répétée", new Exception("a"), Debut.AddSeconds(s)));
            }
            string ligne = ErreurIgnoree.Ligne("essai répétée", new Exception("a"), Debut.AddMinutes(10));
            Assert.Contains("599 fois", ligne);
        }

        [Fact]
        public void Une_autre_erreur_au_meme_endroit_est_ecrite_tout_de_suite() {
            Assert.NotNull(ErreurIgnoree.Ligne("essai deux genres", new Exception("a"), Debut));
            Assert.NotNull(ErreurIgnoree.Ligne("essai deux genres", new ArgumentException("b"), Debut.AddSeconds(1)));
        }

        [Fact]
        public void Un_arret_voulu_n_est_pas_une_erreur_mais_un_delai_depasse_oui() {
            Assert.Null(ErreurIgnoree.Ligne("essai arrêt", new OperationCanceledException(), Debut));
            Assert.NotNull(ErreurIgnoree.Ligne("essai arrêt", new TaskCanceledException("trop long", new TimeoutException()), Debut));
        }
    }
}
