using ModeDebutant.AlignementPolaire;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Après un alignement, le plugin REGARDE le suivi et prévient ; il ne le
    /// remet plus lui-même. Un arrêt du suivi voulu par l'utilisateur pendant
    /// la veille doit donc rester un arrêt.
    /// </summary>
    public class VeilleSuiviTests {

        private static readonly Func<TimeSpan, CancellationToken, Task> SansAttendre = (d, j) => Task.CompletedTask;

        [Fact]
        public async Task Suivi_coupe_pendant_la_veille_il_reste_coupe_et_on_previent() {
            // Une monture dont le suivi tombe au 5e coup d'œil (TPPA, ou l'utilisateur)
            var monture = new FausseMonture { SuiviActif = true };
            int coupsDOeil = 0;
            var signaux = new List<bool>();

            bool coupe = await VeilleSuivi.Observer(
                () => {
                    if (++coupsDOeil == 5) { monture.SuiviActif = false; }
                    return new VeilleSuivi.Etat { Connectee = true, Parquee = false, SuiviActif = monture.SuiviActif };
                },
                TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(2), signaux.Add, CancellationToken.None, SansAttendre);

            Assert.Equal(30, coupsDOeil);              // 60 s, un coup d'œil toutes les 2 s
            Assert.False(monture.SuiviActif);          // personne ne l'a remis en marche
            Assert.True(coupe);
            Assert.Equal(new[] { true }, signaux);     // prévenu une fois, pas trente
            Assert.Empty(monture.Ordres);              // aucun ordre à la monture
        }

        [Fact]
        public async Task Suivi_remis_par_l_utilisateur_le_message_s_efface() {
            var etats = new Queue<bool>(new[] { true, false, false, true, true });   // suivi actif ?
            var signaux = new List<bool>();

            bool coupe = await VeilleSuivi.Observer(
                () => new VeilleSuivi.Etat { Connectee = true, SuiviActif = etats.Dequeue() },
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(2), signaux.Add, CancellationToken.None, SansAttendre);

            Assert.False(coupe);
            Assert.Equal(new[] { true, false }, signaux);
        }

        [Theory]
        [InlineData(false, false)]   // monture débranchée : rien à signaler
        [InlineData(true, true)]     // monture parquée : suivi coupé, c'est normal
        public async Task Monture_absente_ou_parquee_rien_a_signaler(bool connectee, bool parquee) {
            var signaux = new List<bool>();
            bool coupe = await VeilleSuivi.Observer(
                () => new VeilleSuivi.Etat { Connectee = connectee, Parquee = parquee, SuiviActif = false },
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(2), signaux.Add, CancellationToken.None, SansAttendre);

            Assert.False(coupe);
            Assert.Empty(signaux);
        }

        [Fact]
        public async Task Nouvel_alignement_la_veille_s_arrete() {
            using (var jeton = new CancellationTokenSource()) {
                jeton.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => VeilleSuivi.Observer(
                    () => new VeilleSuivi.Etat(), TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(2),
                    null, jeton.Token));
            }
        }
    }
}
