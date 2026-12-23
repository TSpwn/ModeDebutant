using ModeDebutant.AlignementPolaire;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le panneau d'alignement : ce qu'il dit quand une mesure est coupée,
    /// quand on demande deux choses à la fois, et quand une réponse arrive trop
    /// tard. Le vrai test de monture n'est JAMAIS lancé ici : on vérifie
    /// seulement qu'il est refusé.
    /// </summary>
    public class AlignementTests {
        private const string Occupe = "⚠ Un alignement est en cours";

        // ---- Une mesure coupée n'est pas une bonne mesure ----

        [Fact]
        public async Task Mesure_du_suivi_arretee_elle_n_est_pas_annoncee_reussie() {
            using var banc = new BancAlignement();
            banc.Monture.Connected = true;
            banc.Camera.Connected = false;
            banc.Cliquer(v => v.VerificationGeneraleCommand);
            Assert.StartsWith("Mesure du suivi", banc.Lire(v => v.VerificationEtape));
            banc.Cliquer(v => v.ArreterTestChargeCommand);
            await banc.Ecran.Attendre(() => !banc.VM.VerificationEnCours, "la fin de la vérification");
            Assert.Equal("Vérification interrompue.", banc.Lire(v => v.VerificationBilan));
            Assert.DoesNotContain(banc.Lire(v => v.Controles.ToList()), c => c.Nom == "Suivi sidéral");
            Assert.False(banc.Lire(v => v.PretPourSequenceur));
        }

        [Fact]
        public async Task La_liaison_decroche_pendant_la_mesure_le_suivi_est_non_mesure() {
            using var banc = new BancAlignement();
            banc.Monture.Connected = true;
            banc.Camera.Connected = false;
            banc.PendantLaLecture = () => {
                if (banc.VM?.VerificationEtape.StartsWith("Mesure du suivi") == true) { throw new InvalidOperationException("liaison coupée"); }
            };
            banc.Cliquer(v => v.VerificationGeneraleCommand);
            await banc.Ecran.Attendre(() => !banc.VM.VerificationEnCours, "la fin de la vérification");
            var suivi = Assert.Single(banc.Lire(v => v.Controles.ToList()), c => c.Nom == "Suivi sidéral");
            Assert.StartsWith("Non mesuré", suivi.Detail);
            Assert.Equal(NiveauControle.Attention, suivi.Niveau);
        }

        // ---- Une seule chose à la fois ----

        [Fact]
        public void Pendant_un_alignement_le_test_de_monture_est_refuse() {
            using var banc = new BancAlignement();
            banc.DemarrerALaMain();
            Assert.True(banc.Lire(v => v.EnMesure));
            // (La monture n'est pas connectée : même si le refus disparaissait,
            // aucun mouvement ne partirait, le message serait seulement différent.)
            foreach (var bouton in new Func<AlignementPolaireDockableVM, System.Windows.Input.ICommand>[] {
                v => v.TestChargeCommand, v => v.TestChargeDurCommand, v => v.VerifierSuiviCommand }) {
                banc.Cliquer(bouton);
                Assert.StartsWith(Occupe, banc.Lire(v => v.TestChargeVerdict));
                Assert.True(banc.Lire(v => v.TestChargeVerdictVisible));
                Assert.False(banc.Lire(v => v.TestChargeEnCours));
            }
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("MoveAxis"));
        }

        [Fact]
        public void Pendant_un_alignement_la_verification_generale_est_refusee() {
            using var banc = new BancAlignement();
            banc.DemarrerALaMain();
            banc.Cliquer(v => v.VerificationGeneraleCommand);
            Assert.StartsWith(Occupe, banc.Lire(v => v.VerificationBilan));
            Assert.Empty(banc.Lire(v => v.Controles.ToList()));
        }

        [Fact]
        public async Task Pendant_une_verification_l_alignement_ne_demarre_pas() {
            using var banc = new BancAlignement();
            banc.Monture.Connected = true;
            banc.Cliquer(v => v.VerificationGeneraleCommand);
            Assert.True(banc.Lire(v => v.VerificationEnCours));
            banc.DemarrerALaMain();
            Assert.StartsWith("⚠ Un test de la monture est en cours", banc.Lire(v => v.Avertissement));
            Assert.True(banc.Lire(v => v.EnAttente));
            Assert.Equal(0, banc.OrdresATppa);
            banc.Cliquer(v => v.ArreterTestChargeCommand);
            await banc.Ecran.Attendre(() => !banc.VM.VerificationEnCours, "la fin de la vérification");
        }

        // ---- Les derniers mots de TPPA ----

        [Fact]
        public void Apres_Arreter_les_messages_en_retard_de_TPPA_sont_ignores() {
            using var banc = new BancAlignement();
            banc.DemarrerALaMain();
            banc.TppaAvance("Solving");
            Assert.Equal(EtapesTppa.EnClair("Solving"), banc.Lire(v => v.DetailTechnique));
            banc.TppaMesure(0.2, 0.1);
            Assert.True(banc.Lire(v => v.EnAjustement));

            banc.Cliquer(v => v.ArreterCommand);
            Assert.True(banc.Lire(v => v.EnAttente));
            banc.TppaAvance("Slewing");
            Assert.True(banc.Lire(v => v.EnAttente), "l'écran repart en « Mesure en cours »");
            banc.TppaMesure(0.2, 0.1);
            Assert.True(banc.Lire(v => v.EnAttente), "l'écran repart en « Ajustement »");
            Assert.Equal("", banc.Lire(v => v.DetailTechnique));

            // … mais un nouvel alignement, lancé aussitôt, est bien écouté
            banc.DemarrerALaMain();
            banc.TppaMesure(0.2, 0.1);
            Assert.True(banc.Lire(v => v.EnAjustement));
        }

        // ---- Le nom de la ville ----

        private const string Montreal = @"{""city"":""Montréal"",""countryName"":""Canada""}";
        private const string Paris = @"{""city"":""Paris"",""countryName"":""France""}";

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task La_reponse_de_l_ancienne_position_est_ignoree(bool ancienneEnDernier) {
            using var banc = new BancAlignement();
            banc.Demenager(45.5, -73.5);
            banc.Demenager(48.8, 2.3);
            Assert.Equal(1, banc.Internet.Questions("latitude=45.5"));
            Assert.Equal(1, banc.Internet.Questions("latitude=48.8"));

            if (!ancienneEnDernier) {
                banc.Internet.Repondre("latitude=45.5", Montreal);
                await Digerer(banc);
                Assert.Equal("", banc.Lire(v => v.VilleTexte));
            }
            banc.Internet.Repondre("latitude=48.8", Paris);
            await banc.Ecran.Attendre(() => banc.VM.VilleTexte != "", "le nom de la ville");
            if (ancienneEnDernier) {
                banc.Internet.Repondre("latitude=45.5", Montreal);
                await Digerer(banc);
            }
            Assert.Equal("📍 Paris (France)", banc.Lire(v => v.VilleTexte));
        }

        [Fact]
        public async Task Changer_de_position_efface_tout_de_suite_l_ancienne_ville() {
            using var banc = new BancAlignement();
            banc.Demenager(45.5, -73.5);
            banc.Internet.Repondre("latitude=45.5", Montreal);
            await banc.Ecran.Attendre(() => banc.VM.VilleTexte != "", "le nom de la ville");
            Assert.Equal("📍 Montréal (Canada)", banc.Lire(v => v.VilleTexte));
            banc.Demenager(48.8, 2.3);
            Assert.Equal("", banc.Lire(v => v.VilleTexte));
        }

        /// <summary>Laisse le temps à une réponse d'arriver jusqu'à l'écran. Rien
        /// à y attendre (elle doit être ignorée) : juste quelques tours de fil.</summary>
        private static async Task Digerer(BancAlignement banc) {
            for (int i = 0; i < 20; i++) { await Task.Delay(5); banc.Ecran.Faire(() => { }); }
        }
    }
}
