using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation.Peers;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les défauts trouvés en jouant une nuit complète avant la première vraie
    /// (0.9.11) : chacun a ici son test, pour ne plus jamais revenir.
    /// </summary>
    public class PremiereNuitTests {

        // ---- Le double clic ----

        private static GardeClic Garde(Func<long> heure) => new GardeClic { Active = true, Horloge = heure };

        [Fact]
        public void Un_double_clic_ne_declenche_qu_une_action() {
            long t = 10_000;
            var garde = Garde(() => t);
            Assert.True(garde.Voulu("1"));
            t += 200;
            Assert.False(garde.Voulu("1"));
            t += GardeClic.DelaiMs;
            Assert.True(garde.Voulu("1"));
        }

        [Fact]
        public void Entree_maintenue_ne_declenche_qu_une_action() {
            long t = 10_000;
            var garde = Garde(() => t);
            int faits = 0;
            for (int i = 0; i < 100; i++) { if (garde.Voulu("1")) { faits++; } t += 33; }
            Assert.Equal(1, faits);
        }

        [Fact]
        public void Le_bouton_vient_de_changer_de_texte_on_attend() {
            long t = 10_000;
            var garde = Garde(() => t);
            garde.Change("1");
            t += 300;
            Assert.False(garde.Voulu("1"));
            t += GardeClic.DelaiMs;
            Assert.True(garde.Voulu("1"));
        }

        [Fact]
        public void Arreter_reste_possible_tout_de_suite_apres_un_changement() {
            long t = 10_000;
            var garde = Garde(() => t);
            Assert.True(garde.Voulu("1"));          // « Lancer »
            garde.Change("2");
            t += 100;
            Assert.False(garde.ArretVoulu());       // le second clic du double clic
            t += GardeClic.DelaiArretMs;
            Assert.True(garde.ArretVoulu());
        }

        // ---- Les heures de la nuit ----

        private static double[] Course(double minimum) =>
            Enumerable.Range(0, 145).Select(i => 30 - (30 - minimum) * Math.Sin(Math.PI * i / 144)).ToArray();

        [Fact]
        public void L_hiver_la_nuit_noire_l_ete_le_ciel_assez_sombre_sinon_rien() {
            var (noire, hiver) = SoireeVM.NuitDe(Course(-60));
            Assert.True(noire);
            Assert.True(Course(-60)[hiver.Value.debut] < -18 && Course(-60)[hiver.Value.debut - 1] >= -18);
            Assert.True(Course(-60)[hiver.Value.fin.Value] >= -18 && Course(-60)[hiver.Value.fin.Value - 1] < -18);

            var (noireEte, ete) = SoireeVM.NuitDe(Course(-15));
            Assert.False(noireEte);
            Assert.True(Course(-15)[ete.Value.debut] < -12);

            Assert.Equal((false, null), SoireeVM.NuitDe(Course(-5)));
        }

        // ---- Le rythme et le temps restant ----

        [Fact]
        public void Un_long_arret_ne_ralentit_pas_toute_la_suite() {
            Assert.Equal(0, SequenceurDockableVM.RythmeDe(new double[0]));
            Assert.Equal(12, SequenceurDockableVM.RythmeDe(new double[] { 12, 12, 600, 12 }));
            Assert.Equal(12, SequenceurDockableVM.RythmeDe(new double[] { 12, 600 }));
            Assert.Equal(20, SequenceurDockableVM.RythmeDe(new double[] { 10, 20, 30 }));   // des écarts normaux comptent
        }

        // ---- L'alerte en direct ----

        private static void Serie(BancSequenceur banc, int photos) => banc.Regler(v => {
            v.NbPhotosTexte = photos.ToString(); v.PoseSecondesTexte = "60"; v.FlatsActif = v.DarksActif = false; v.FlipActif = true;
        });

        [FactAvecCiel]
        public async Task Une_pose_qui_n_arrive_pas_se_voit_tout_de_suite() {
            using var banc = BancSequenceur.DeNuit();
            var suite = new TaskCompletionSource();
            var enRoute = new TaskCompletionSource();
            banc.PendantLaPose = n => { if (n != 2) { return Task.CompletedTask; } enRoute.TrySetResult(); return suite.Task; };
            Serie(banc, 3);
            banc.Lancer();
            await enRoute.Task.WaitAsync(TimeSpan.FromSeconds(30));
            banc.Appeler("SurveillerEnDirect");
            Assert.Equal("", banc.Lire(v => v.AlerteEnDirect));
            banc.Mettre("poseCommencee", DateTime.UtcNow.AddMinutes(-2).Ticks);
            banc.Appeler("SurveillerEnDirect");
            Assert.StartsWith("⚠ La photo tarde", banc.Lire(v => v.AlerteEnDirect));
            suite.SetResult();
            await banc.AttendreLaFin();
            banc.Appeler("SurveillerEnDirect");
            Assert.Equal("", banc.Lire(v => v.AlerteEnDirect));
        }

        [FactAvecCiel]
        public async Task Une_photo_ratee_se_voit_puis_l_alerte_part() {
            using var banc = BancSequenceur.DeNuit();
            string pendant = null, apres = null;
            banc.PoseReussie = n => n != 2;
            banc.PendantLaPose = n => {
                if (n < 3) { return Task.CompletedTask; }
                return Task.Run(() => {
                    banc.Appeler("SurveillerEnDirect");
                    if (n == 3) { pendant = banc.Lire(v => v.AlerteEnDirect); } else { apres ??= banc.Lire(v => v.AlerteEnDirect); }
                });
            };
            Serie(banc, 4);
            await banc.LancerEtFinir();
            Assert.StartsWith("⚠ Une photo n'est pas arrivée", pendant);
            Assert.Equal("", apres);
        }

        [FactAvecCiel]
        public async Task Retournement_attendu_mais_pas_fait_on_previent_sans_arreter() {
            using var banc = BancSequenceur.DeNuit();
            var suite = new TaskCompletionSource();
            var enRoute = new TaskCompletionSource();
            banc.PendantLaPose = n => { enRoute.TrySetResult(); return suite.Task; };
            Serie(banc, 2);
            banc.Profil.MeridianFlipSettings.UseSideOfPier = true;
            banc.Lancer();
            await enRoute.Task.WaitAsync(TimeSpan.FromSeconds(30));

            double sideral = 6;
            banc.Monture.SiderealTime = sideral;
            banc.Monture.Coordinates = new Coordinates(Angle.ByHours(sideral - 1), Angle.ByDegree(30), Epoch.JNOW); // passée au méridien
            var bon = NINA.Astrometry.MeridianFlip.ExpectedPierSide(banc.Monture.Coordinates, Angle.ByHours(sideral));
            var faux = bon == PierSide.pierEast ? PierSide.pierWest : PierSide.pierEast;

            // Monture qui annonce son côté à l'envers depuis le début : on se tait
            banc.Monture.SideOfPier = faux;
            banc.Appeler("SurveillerEnDirect");
            banc.Mettre("coteFauxDepuis", DateTime.UtcNow.AddHours(-3));
            banc.Appeler("SurveillerEnDirect");
            Assert.Equal("", banc.Lire(v => v.AlerteEnDirect));

            banc.Monture.SideOfPier = bon;
            banc.Appeler("SurveillerEnDirect");
            banc.Monture.SideOfPier = faux;
            banc.Appeler("SurveillerEnDirect");
            Assert.Equal("", banc.Lire(v => v.AlerteEnDirect));             // le délai normal du retournement
            banc.Mettre("coteFauxDepuis", DateTime.UtcNow.AddHours(-3));
            banc.Appeler("SurveillerEnDirect");
            Assert.Contains("n'a pas changé de côté", banc.Lire(v => v.AlerteEnDirect));
            Assert.False(banc.Lire(v => v.EstTerminee));

            banc.Monture.SideOfPier = bon;                                  // elle s'est retournée : l'alerte part
            banc.Appeler("SurveillerEnDirect");
            Assert.Equal("", banc.Lire(v => v.AlerteEnDirect));
            suite.SetResult();
            await banc.AttendreLaFin();
        }

        // ---- La météo ----

        [Theory]
        [InlineData(1, "nuageux le reste")]
        [InlineData(0, "toute la nuit")]
        public void Une_nuit_presque_finie_a_moitie_couverte_n_est_pas_degagee(int heuresCouvertes, string dit) {
            using var banc = new BancSequenceur(); // sans position : la vraie météo ne vient pas se mêler au test
            var maintenant = DateTime.Now;
            var heure = maintenant.Date.AddHours(maintenant.Hour);
            // Deux heures seulement dans la nuit étudiée
            var debut = maintenant.Hour < 6 ? heure : heure > maintenant.Date.AddHours(21) ? heure : maintenant.Date.AddHours(21);
            var previsions = new List<Tuple<DateTime, int>> { Tuple.Create(debut, 0), Tuple.Create(debut.AddHours(1), heuresCouvertes == 1 ? 100 : 0) };
            banc.Mettre("previsionsNuages", previsions);
            banc.Appeler("ResumerMeteo");
            Assert.Contains(dit, banc.Lire(v => v.MeteoTexte));
        }

        // ---- La position ----

        [Fact]
        public async Task Position_saisie_pendant_la_recherche_c_est_elle_qui_est_gardee() {
            using var banc = new BancAlignement();
            banc.Cliquer(v => v.LocaliserParInternetCommand);
            banc.Demenager(45.5, -73.5);
            banc.Internet.Repondre("ipapi.co", @"{""latitude"":48.8,""longitude"":2.3,""city"":""Paris""}");
            await banc.Ecran.Attendre(() => !banc.VM.LocalisationEnCours, "la fin de la recherche");
            Assert.Empty(banc.Profils.Appels("ChangeLatitude"));
            Assert.Contains("la vôtre", banc.Lire(v => v.MessagePosition));
        }

        [Theory]
        [InlineData("NaN", "2")]
        [InlineData("48", "NaN")]
        [InlineData("Infinity", "2")]
        public void Une_position_qui_n_est_pas_un_nombre_est_refusee(string latitude, string longitude) {
            using var banc = new BancAlignement();
            banc.Ecran.Faire(() => { banc.VM.LatitudeSaisie = latitude; banc.VM.LongitudeSaisie = longitude; });
            banc.Cliquer(v => v.EnregistrerPositionCommand);
            Assert.Empty(banc.Profils.Appels("ChangeLatitude"));
            Assert.Empty(banc.Profils.Appels("ChangeLongitude"));
        }

        // ---- « Annuler » pendant que TPPA déplace la monture ----

        private static readonly PropertyInfo AlignementOccupe = typeof(AlignementPolaireDockableVM)
            .GetProperty("AlignementOccupe", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool Occupe(BancAlignement banc) => (bool)AlignementOccupe.GetValue(banc.VM);

        private static BancAlignement AvecMonture() {
            var banc = new BancAlignement();
            banc.Monture.Connected = banc.Monture.TrackingEnabled = true;
            banc.Ecran.Faire(() => banc.VM.MontureGoto = true);
            banc.Cliquer(v => v.DemarrerCommand);
            banc.TppaAvance("Slewing");
            return banc;
        }

        [Fact]
        public async Task Annuler_pendant_la_mesure_arrete_la_monture_et_le_verifie() {
            using var banc = AvecMonture();
            Assert.True(banc.Lire(v => v.EnMesure));
            banc.Cliquer(v => v.ArreterCommand);
            await banc.Ecran.Attendre(() => !Occupe(banc), "la vérification de l'arrêt", 30);
            Assert.NotEmpty(Faux.Derriere(banc.FausseMonture).Appels("StopSlew"));
        }

        [Fact]
        public async Task Annuler_pendant_le_reglage_des_vis_ne_touche_pas_a_la_monture() {
            using var banc = AvecMonture();
            banc.TppaMesure(0.2, 0.1);
            Assert.True(banc.Lire(v => v.EnAjustement));
            banc.Cliquer(v => v.ArreterCommand);
            await banc.Ecran.Attendre(() => !Occupe(banc), "la fin", 30);
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("StopSlew"));
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("MoveAxis"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Fermer_NINA_pendant_que_TPPA_pointe_arrete_la_monture(bool reglage) {
            using var banc = AvecMonture();
            if (reglage) { banc.TppaMesure(0.2, 0.1); }
            int avant = banc.OrdresATppa;
            banc.Ecran.Faire(() => banc.VM.ArreterAvantFermeture());
            Assert.Equal(reglage, !Faux.Derriere(banc.FausseMonture).Appels("StopSlew").Any());
            Assert.Equal(reglage ? 0 : 1, banc.OrdresATppa - avant);
        }

        // ---- Le test de la monture ----

        private static async Task<TestCharge.Resultat> Tester(IMontureTest monture, FausseMonture temps) {
            var options = TestCharge.Normal();
            options.Attendre = (ms, jeton) => { jeton.ThrowIfCancellationRequested(); temps.Avancer(ms); return Task.CompletedTask; };
            options.Maintenant = () => temps.Heure;
            return await new TestCharge(monture).Lancer(options, _ => { }, default);
        }

        /// <summary>Une monture dont un axe accepte les ordres sans bouger (moteur débranché, embrayage desserré).</summary>
        private sealed class AxeMort : IMontureTest {
            private readonly FausseMonture vraie;
            private readonly int mort;
            public AxeMort(FausseMonture vraie, int mort) { this.vraie = vraie; this.mort = mort; }
            public bool Connectee => vraie.Connectee;
            public bool SuiviActif { get => vraie.SuiviActif; set => vraie.SuiviActif = value; }
            public (double ad, double dec) Position() => vraie.Position();
            public void Bouger(int axe, double vitesse) { if (axe != mort) { vraie.Bouger(axe, vitesse); } }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public async Task Un_seul_axe_mort_est_vu_et_nomme(int mort) {
            var monture = new FausseMonture();
            var r = await Tester(new AxeMort(monture, mort), monture);
            Assert.True(r.PasBouge > 0);
            Assert.Equal(new[] { mort }, r.AxesImmobiles);
        }

        [Fact]
        public async Task Une_monture_qui_ignore_l_arret_est_reprise_en_quelques_secondes() {
            var monture = new FausseMonture();
            monture.ArretIgnore.Add(0);
            DateTime? premierArret = null;
            var options = TestCharge.Normal();
            options.Attendre = (ms, jeton) => {
                if (premierArret == null && monture.NbArrets(0) == 1) { premierArret = monture.Heure; }
                monture.Avancer(ms);
                return Task.CompletedTask;
            };
            options.Maintenant = () => monture.Heure;
            var r = await new TestCharge(monture).Lancer(options, _ => { }, default);
            Assert.NotEqual("", r.Abandon);
            Assert.True(monture.NbArrets(0) >= 2 && monture.NbArrets(1) >= 2);     // un second ordre est parti
            Assert.InRange((monture.Heure - premierArret.Value).TotalSeconds, 0, 4); // … et vite : à 3° par seconde, 4 s font déjà 12°
        }

        [Fact]
        public void La_position_est_lue_en_direct_pas_dans_la_copie() {
            var mediateur = Faux.De<ITelescopeMediator>();
            Faux.Derriere(mediateur)
                .Repondre("GetInfo", _ => new NINA.Equipment.Equipment.MyTelescope.TelescopeInfo { RightAscension = 1, Declination = 10 })
                .Repondre("GetCurrentPosition", _ => new Coordinates(45, 20, Epoch.JNOW, Coordinates.RAType.Degrees));
            var (ad, dec) = new MontureNina(mediateur).Position();
            Assert.Equal(45, ad, 6);
            Assert.Equal(20, dec, 6);
        }

        [Theory]
        [InlineData(true, true, true)]      // parquée
        [InlineData(false, true, false)]    // axe 2 non pilotable
        [InlineData(false, false, true)]    // axe 1 non pilotable
        public void Pas_de_test_si_la_monture_ne_peut_pas_bouger(bool parquee, bool axe1, bool axe2) {
            using var banc = new BancAlignement();
            banc.Monture.Connected = true;
            banc.Monture.AtPark = parquee;
            banc.Monture.CanMovePrimaryAxis = axe1;
            banc.Monture.CanMoveSecondaryAxis = axe2;
            banc.Cliquer(v => v.TestChargeCommand);
            Assert.False(banc.Lire(v => v.TestChargeEnCours));
            Assert.Empty(Faux.Derriere(banc.FausseMonture).Appels("MoveAxis"));
        }

        // ---- La vérification avant la nuit ----

        [Theory]
        [InlineData(1.0, true)]     // 1° d'erreur : très au-delà de l'objectif
        [InlineData(0.05, false)]   // 3 minutes d'angle
        public async Task Un_alignement_rate_n_est_pas_coche_en_vert(double erreur, bool attention) {
            using var banc = new BancAlignement();
            banc.DemarrerALaMain();
            banc.TppaMesure(erreur, 0);
            banc.Cliquer(v => v.ArreterCommand);
            banc.Cliquer(v => v.VerificationGeneraleCommand);
            await banc.Ecran.Attendre(() => !banc.VM.VerificationEnCours, "la fin de la vérification", 60);
            var ligne = banc.Lire(v => v.Controles.Single(c => c.Nom == "Alignement polaire"));
            Assert.Equal(attention ? NiveauControle.Attention : NiveauControle.Ok, ligne.Niveau);
        }

        // ---- TPPA lancé depuis sa propre fenêtre ----

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TPPA_lance_ailleurs_puis_silencieux_l_ecran_se_libere(bool parNous) {
            using var banc = new BancAlignement();
            if (parNous) { banc.DemarrerALaMain(); }
            banc.TppaAvance("Solving");
            Assert.True(banc.Lire(v => v.EnMesure));
            var prive = BindingFlags.Instance | BindingFlags.NonPublic;
            banc.Ecran.Faire(() => typeof(AlignementPolaireDockableVM).GetField("dernierSigneTppa", prive).SetValue(banc.VM, DateTime.UtcNow.AddMinutes(-5)));
            typeof(AlignementPolaireDockableVM).GetMethod("VerifierSigneDeVie", prive).Invoke(banc.VM, new object[] { null, null });
            Assert.Equal(!parNous, banc.Lire(v => v.EnAttente));
        }

        // ---- Les bandeaux et les lecteurs d'écran ----

        [Theory]
        [InlineData("", "Suivi coupé", true)]
        [InlineData("encore 42 s", "encore 41 s", false)]
        [InlineData("Suivi coupé", "", false)]
        [InlineData("Suivi coupé", "Photo ratée", true)]
        public void Un_bandeau_parle_quand_son_message_change(string ancien, string nouveau, bool parle) =>
            Assert.Equal(parle, Bandeau.AAnnoncer(ancien, nouveau));

        [Fact]
        public void Un_bandeau_se_lit_avec_son_texte() {
            using var fil = new FilEcran();
            fil.Faire(() => {
                var bandeau = new Bandeau { Content = "Suivi coupé" };
                var lecteur = UIElementAutomationPeer.CreatePeerForElement(bandeau);
                Assert.NotNull(lecteur);
                Assert.Equal("Suivi coupé", lecteur.GetName());
                Assert.Equal(AutomationControlType.Text, lecteur.GetAutomationControlType());
            });
        }
    }
}
