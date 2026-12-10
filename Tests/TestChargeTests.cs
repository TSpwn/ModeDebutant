using ModeDebutant.AlignementPolaire;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le test de charge face à une monture qui se conduit mal.
    /// Ces cas sont ceux qu'on ne veut surtout pas provoquer sur du vrai
    /// matériel — d'où la fausse monture.
    /// </summary>
    // Les messages sont comparés à travers Langue.T : les tests passent en français comme en anglais.
    public class TestChargeTests {

        /// <summary>Lance un test « normal » (4 allers-retours) sans attendre pour de vrai.</summary>
        private static async Task<TestCharge.Resultat> Lancer(FausseMonture monture) {
            var options = TestCharge.Normal();
            options.Attendre = (ms, jeton) => { monture.Avancer(ms); return Task.CompletedTask; };
            return await new TestCharge(monture).Lancer(options, _ => { }, CancellationToken.None);
        }

        [Fact]
        public async Task Monture_saine_le_test_va_au_bout() {
            var monture = new FausseMonture();
            var r = await Lancer(monture);

            Assert.Equal("", r.Abandon);
            Assert.Equal(8, r.Mesures);                 // 4 cycles × (aller + retour)
            Assert.Equal(0, r.PasArrete);
            Assert.Equal(0, r.ArretsRefuses);
            Assert.Equal(16, monture.NbMouvements);     // 8 poussées × 2 axes
            Assert.True(monture.SuiviActif);            // suivi rendu comme on l'avait trouvé
        }

        [Fact]
        public async Task Arret_refuse_sur_le_premier_axe_le_second_est_arrete_quand_meme() {
            var monture = new FausseMonture();
            monture.ArretRefuse.Add(0);
            var r = await Lancer(monture);

            // Le défaut corrigé : « !Bouger(0, 0) || !Bouger(1, 0) » sautait l'axe 2
            Assert.True(monture.NbArrets(1) >= 1, "l'axe 2 doit recevoir son ordre d'arrêt");
            int premierArret = monture.Ordres.FindIndex(o => o.vitesse == 0);
            Assert.Equal((0, 0.0), monture.Ordres[premierArret]);
            Assert.Equal((1, 0.0), monture.Ordres[premierArret + 1]);
        }

        [Fact]
        public async Task Arret_refuse_le_test_s_interrompt_avec_une_erreur_claire() {
            var monture = new FausseMonture();
            monture.ArretRefuse.Add(0);
            var r = await Lancer(monture);

            Assert.Equal(2, monture.NbMouvements);      // la toute première poussée, et plus rien ensuite
            Assert.Equal(0, r.Mesures);
            Assert.True(r.ArretsRefuses >= 1);
            Assert.Contains("la monture ne répond pas", r.Abandon);
            Assert.Contains(r.Journal, ligne => ligne.Contains(Langue.T("TEST INTERROMPU : ")));
            // Aucun ordre de mouvement après le premier ordre d'arrêt
            int premierArret = monture.Ordres.FindIndex(o => o.vitesse == 0);
            Assert.DoesNotContain(monture.Ordres.Skip(premierArret), o => o.vitesse != 0);
        }

        [Fact]
        public async Task Arret_refuse_sur_le_second_axe_seulement_meme_reaction() {
            var monture = new FausseMonture();
            monture.ArretRefuse.Add(1);
            var r = await Lancer(monture);

            Assert.Equal(2, monture.NbMouvements);
            Assert.True(monture.NbArrets(0) >= 1);
            Assert.NotEqual("", r.Abandon);
        }

        [Fact]
        public async Task La_monture_continue_de_bouger_le_test_s_interrompt() {
            var monture = new FausseMonture();
            monture.ArretIgnore.Add(0);                 // ordre accepté sans erreur, mais l'axe tourne toujours
            var r = await Lancer(monture);

            Assert.Equal(1, r.PasArrete);
            Assert.Equal(1, r.Mesures);                 // arrêté dès la première mesure
            Assert.Equal(2, monture.NbMouvements);      // aucun nouveau cycle
            Assert.NotEqual("", r.Abandon);
            Assert.Contains(r.Journal, ligne => ligne.Contains(Langue.T("TEST INTERROMPU : ")));
            // Et les deux axes ont reçu un dernier ordre d'arrêt en sortant
            Assert.True(monture.NbArrets(0) >= 2);
            Assert.True(monture.NbArrets(1) >= 2);
        }

        [Fact]
        public async Task Verification_du_suivi_aucun_ordre_a_la_monture() {
            var monture = new FausseMonture();
            var options = TestCharge.VerificationSuivi();
            options.Attendre = (ms, jeton) => Task.CompletedTask;
            await new TestCharge(monture).Lancer(options, _ => { }, CancellationToken.None);

            Assert.Empty(monture.Ordres);
        }
    }
}
