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
        private static async Task<TestCharge.Resultat> Lancer(FausseMonture monture, CancellationToken jeton = default) {
            var options = TestCharge.Normal();
            Brancher(options, monture);
            return await new TestCharge(monture).Lancer(options, _ => { }, jeton);
        }

        /// <summary>Remplace l'attente et l'horloge réelles par celles de la fausse monture.</summary>
        private static void Brancher(TestCharge.Options options, FausseMonture monture) {
            options.Attendre = (ms, jeton) => {
                jeton.ThrowIfCancellationRequested();
                monture.Avancer(ms);
                return Task.CompletedTask;
            };
            options.Maintenant = () => monture.Heure;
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
            Assert.Equal(1, monture.NbReglagesSuivi);   // … en une seule fois, à la fin
            // Le dernier ordre reçu par chaque axe est un arrêt
            Assert.Equal(0.0, monture.Ordres.Last(o => o.axe == 0).vitesse);
            Assert.Equal(0.0, monture.Ordres.Last(o => o.axe == 1).vitesse);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Interrompu_en_plein_mouvement_l_arret_est_verifie(bool bougeEncore) {
            var monture = new FausseMonture();
            if (bougeEncore) { monture.ArretIgnore.Add(0); }
            using var annuler = new CancellationTokenSource();
            var options = TestCharge.Normal();
            Brancher(options, monture);
            var attendre = options.Attendre;
            options.Attendre = (ms, jeton) => {
                if (monture.NbMouvements > 0) { annuler.Cancel(); } // bouton ARRÊTER, axes en marche
                return attendre(ms, jeton);
            };
            var r = await new TestCharge(monture).Lancer(options, _ => { }, annuler.Token);
            Assert.Equal(bougeEncore, r.Abandon != "");
            Assert.Equal(bougeEncore ? 1 : 0, r.PasArrete);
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
            // … et en sortant, le test redemande l'arrêt des DEUX axes
            Assert.Equal(2, monture.NbArrets(0));
            Assert.Equal(2, monture.NbArrets(1));
            Assert.Equal(2, r.ArretsRefuses);           // l'axe 1 a refusé les deux fois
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
            // Monture qui n'obéit plus : on ne touche pas non plus au suivi
            Assert.Equal(0, monture.NbReglagesSuivi);
        }

        [Fact]
        public async Task Une_erreur_pendant_le_test_le_suivi_n_est_pas_remis() {
            var monture = new FausseMonture { PousseesRefusees = 1 };
            var r = await Lancer(monture);

            Assert.True(r.Erreurs >= 1);
            Assert.Equal("", r.Abandon);                // les axes, eux, se sont bien arrêtés
            Assert.Equal(0, monture.NbReglagesSuivi);
            Assert.True(r.SuiviNonRemis);
            Assert.DoesNotContain(r.Journal, ligne => ligne.Contains(Langue.T("Suivi remis dans son etat initial : ")));
        }

        [Fact]
        public async Task Une_coupure_de_liaison_le_suivi_n_est_pas_remis() {
            var monture = new FausseMonture();
            var options = TestCharge.Normal();
            Brancher(options, monture);
            var attendre = options.Attendre;
            options.Attendre = (ms, jeton) => {
                monture.Connectee = monture.NbMouvements != 4;  // la liaison décroche un moment, puis revient
                return attendre(ms, jeton);
            };
            var r = await new TestCharge(monture).Lancer(options, _ => { }, default);

            Assert.True(monture.Connectee);
            Assert.True(r.Deconnexions >= 1);
            Assert.Equal(0, monture.NbReglagesSuivi);
            Assert.True(r.SuiviNonRemis);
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
            // … mais le suivi n'est pas remis : le test a été abandonné
            Assert.Equal(0, monture.NbReglagesSuivi);
        }

        [Fact]
        public async Task Mesure_du_suivi_coupee_ce_n_est_pas_un_suivi_qui_fonctionne() {
            var monture = new FausseMonture();
            var options = TestCharge.VerificationSuivi();
            Brancher(options, monture);
            var entiere = await new TestCharge(monture).Lancer(options, _ => { }, CancellationToken.None);
            Assert.True(entiere.DeriveFiable);
            var coupee = await new TestCharge(monture).Lancer(options, _ => { }, new CancellationToken(true));
            Assert.False(coupee.DeriveFiable);
        }

        [Fact]
        public async Task Verification_du_suivi_aucun_ordre_a_la_monture() {
            var monture = new FausseMonture();
            var options = TestCharge.VerificationSuivi();
            Brancher(options, monture);
            await new TestCharge(monture).Lancer(options, _ => { }, CancellationToken.None);

            Assert.Empty(monture.Ordres);
        }

        [Fact]
        public async Task Monture_a_l_arret_la_derive_mesuree_est_celle_du_ciel() {
            // Suivi coupé : la position rapportée file à la vitesse sidérale (15″/s)
            var monture = new FausseMonture();
            monture.Bouger(0, 15.0 / 3600);
            monture.Ordres.Clear();
            var options = TestCharge.VerificationSuivi();
            Brancher(options, monture);
            var r = await new TestCharge(monture).Lancer(options, _ => { }, CancellationToken.None);

            Assert.Equal(15.0, r.DeriveReposDegParSec * 3600, 1);
        }

        [Fact]
        public async Task Arret_par_l_utilisateur_en_plein_mouvement_les_deux_axes_sont_arretes() {
            var monture = new FausseMonture();
            using (var arret = new CancellationTokenSource()) {
                var options = TestCharge.Normal();
                Brancher(options, monture);
                var attendre = options.Attendre;
                // L'utilisateur clique « Arrêter » pendant la première poussée
                options.Attendre = (ms, jeton) => {
                    if (monture.NbMouvements > 0) { arret.Cancel(); }
                    return attendre(ms, jeton);
                };
                var r = await new TestCharge(monture).Lancer(options, _ => { }, arret.Token);

                Assert.True(r.Interrompu);
                Assert.Equal(2, monture.NbMouvements);
                Assert.Equal(0.0, monture.Ordres.Last(o => o.axe == 0).vitesse);
                Assert.Equal(0.0, monture.Ordres.Last(o => o.axe == 1).vitesse);
                Assert.True(monture.SuiviActif);
            }
        }

        [Fact]
        public async Task Arret_par_l_utilisateur_pendant_la_mesure_au_repos_aucun_ordre() {
            // Rien n'a été mis en marche : il n'y a rien à arrêter (et sur
            // certaines montures un ordre d'arrêt coupe aussi le suivi).
            var monture = new FausseMonture();
            using (var arret = new CancellationTokenSource()) {
                arret.Cancel();
                var r = await Lancer(monture, arret.Token);

                Assert.True(r.Interrompu);
                Assert.Empty(monture.Ordres);
            }
        }
    }
}
