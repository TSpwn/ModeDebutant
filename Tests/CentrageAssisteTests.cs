using ModeDebutant.Sequenceur;
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.SequenceItem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le centrage qui parle : nouvelles tentatives rapides, pose qui
    /// s'allonge, et la bonne explication quand ça rate. La monture et la
    /// reconnaissance du ciel sont fausses.
    /// </summary>
    public class CentrageAssisteTests {

        private readonly List<string> etapes = new List<string>();
        private readonly List<double> poses = new List<double>();
        private readonly List<int> essaisParAppel = new List<int>();
        private readonly List<TimeSpan> attentes = new List<TimeSpan>();
        private readonly ITelescopeMediator monture = Factice.Creer<ITelescopeMediator>();
        private readonly IProfileService profil = Factice.Creer<IProfileService>();
        private readonly Coordinates cible = new Coordinates(Angle.ByDegree(83.8), Angle.ByDegree(-5.4), Epoch.J2000);
        private bool deplacementAccepte = true;
        private double ecartApresDeplacement; // degrés
        private Func<int, IProgress<PlateSolveProgress>, PlateSolveResult> ciel = (_, __) => new PlateSolveResult { Success = true };

        private CentrageAssiste Centrage(int essaisMax = CentrageAssiste.EssaisDuBouton, Action pendantAttente = null) {
            Factice.De(monture)
                .Repondre("GetInfo", _ => new TelescopeInfo { Connected = true })
                .Repondre("SlewToCoordinatesAsync", _ => Task.FromResult(deplacementAccepte))
                .Repondre("GetCurrentPosition", _ => new Coordinates(Angle.ByDegree(83.8), Angle.ByDegree(-5.4 + ecartApresDeplacement), Epoch.J2000));

            var reglages = profil.ActiveProfile.PlateSolveSettings;
            reglages.ExposureTime = 2;
            reglages.NumberOfAttempts = 5;
            reglages.ReattemptDelay = 2;
            reglages.Threshold = 1;
            reglages.Binning = 1;

            var solveur = Factice.Creer<ICenteringSolver>();
            Factice.De(solveur).Repondre("Center", a => {
                poses.Add(((CaptureSequence)a[0]).ExposureTime);
                essaisParAppel.Add(((CenterSolveParameter)a[1]).Attempts);
                return Task.FromResult(ciel(poses.Count, (IProgress<PlateSolveProgress>)a[2]));
            });
            var fabrique = Factice.Creer<IPlateSolverFactory>();
            Factice.De(fabrique).Repondre("GetCenteringSolver", _ => solveur);

            var centrage = new CentrageAssiste(profil, monture, Factice.Creer<IImagingMediator>(),
                Factice.Creer<IFilterWheelMediator>(), Factice.Creer<IGuiderMediator>(), Factice.Creer<IDomeMediator>(),
                Factice.Creer<IDomeFollower>(), fabrique, Factice.Creer<IWindowServiceFactory>(), essaisMax, etapes.Add,
                (duree, jeton) => {
                    attentes.Add(duree);
                    pendantAttente?.Invoke();
                    jeton.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                });
            centrage.Coordinates.Coordinates = cible;
            return centrage;
        }

        private static Task Lancer(ISequenceItem centrage, CancellationToken jeton = default) =>
            centrage.Run(new Progress<ApplicationStatus>(), jeton);

        [Fact]
        public async Task Le_ciel_reconnu_du_premier_coup() {
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(SequenceEntityStatus.FINISHED, centrage.Status);
            Assert.Equal(EchecCentrage.Aucun, centrage.Echec);
            Assert.Equal(new[] { 2.0 }, poses);
            Assert.Empty(attentes);
            Assert.Equal("", etapes.Last()); // rien ne reste affiché
        }

        [Fact]
        public async Task Ciel_non_reconnu_la_pose_s_allonge_et_on_recommence_vite() {
            ciel = (essai, _) => new PlateSolveResult { Success = essai == 3 };
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(SequenceEntityStatus.FINISHED, centrage.Status);
            Assert.Equal(new[] { 2.0, 4.0, 8.0 }, poses);
            // Un essai à la fois : sinon N.I.N.A. attendrait 2 minutes en silence
            Assert.All(essaisParAppel, n => Assert.Equal(1, n));
            Assert.All(attentes, a => Assert.True(a <= TimeSpan.FromSeconds(10)));
            // Un seul déplacement : on n'agite pas la monture à chaque essai
            Assert.Single(Factice.De(monture).Appels, a => a == "SlewToCoordinatesAsync");
        }

        [Fact]
        public async Task Le_bouton_abandonne_apres_trois_essais_et_dit_pourquoi() {
            ciel = (_, __) => new PlateSolveResult { Success = false };
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(SequenceEntityStatus.FAILED, centrage.Status);
            Assert.Equal(EchecCentrage.CielNonReconnu, centrage.Echec);
            Assert.Equal(3, poses.Count);
            Assert.Equal(8, centrage.DernierePose);
        }

        [Fact]
        public async Task La_serie_suit_le_nombre_d_essais_du_profil() {
            ciel = (_, __) => new PlateSolveResult { Success = false };
            await Lancer(Centrage(essaisMax: 0));
            Assert.Equal(new[] { 2.0, 4.0, 8.0, 15.0, 15.0 }, poses);
            // Vite au début, puis au rythme du profil (sans doute des nuages)
            Assert.Equal(new[] { 10.0, 10.0, 120.0, 120.0 }, attentes.Select(a => a.TotalSeconds));
        }

        [Fact]
        public async Task La_monture_refuse_aucune_photo_n_est_prise() {
            deplacementAccepte = false;
            ecartApresDeplacement = 40;
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(SequenceEntityStatus.FAILED, centrage.Status);
            Assert.Equal(EchecCentrage.MontureRefuse, centrage.Echec);
            Assert.Empty(poses);
        }

        [Fact]
        public async Task La_monture_dit_non_mais_elle_est_arrivee() {
            deplacementAccepte = false;
            ecartApresDeplacement = 0.3;
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(SequenceEntityStatus.FINISHED, centrage.Status);
            Assert.Single(poses);
        }

        [Fact]
        public async Task Le_ciel_est_reconnu_mais_la_monture_ne_tombe_jamais_juste() {
            ciel = (_, suivi) => {
                suivi.Report(new PlateSolveProgress { PlateSolveResult = new PlateSolveResult { Success = true, Separation = Ecart(12) } });
                return new PlateSolveResult { Success = false };
            };
            var centrage = Centrage();
            await Lancer(centrage);
            Assert.Equal(EchecCentrage.CibleJamaisAtteinte, centrage.Echec);
            Assert.Single(poses); // une pose plus longue n'y changerait rien
            Assert.Contains(etapes, e => e.Contains("12′"));
        }

        [Fact]
        public async Task Chaque_correction_a_son_numero() {
            ciel = (_, suivi) => {
                foreach (var ecart in new[] { 18.0, 17.0, 0.2 }) {
                    suivi.Report(new PlateSolveProgress { PlateSolveResult = new PlateSolveResult { Success = true, Separation = Ecart(ecart) } });
                }
                return new PlateSolveResult { Success = true };
            };
            await Lancer(Centrage());
            var ecarts = etapes.Where(e => e.Contains("′")).ToList();
            Assert.Equal(2, ecarts.Count);
            Assert.DoesNotContain("n° ", ecarts[0]);
            Assert.Contains("n° 2", ecarts[1]);
        }

        [Fact]
        public async Task Une_monture_qui_n_arrive_jamais_est_signalee() {
            var arrivee = new TaskCompletionSource<bool>();
            // Pendant la longue attente, la monture n'arrive pas ; elle finit après le message
            var centrage = Centrage();
            Factice.De(monture).Repondre("SlewToCoordinatesAsync", _ => {
                Task.Delay(300).ContinueWith(__ => arrivee.SetResult(true));
                return arrivee.Task;
            });
            await Lancer(centrage);
            Assert.Contains(CentrageAssiste.TrajetAnormal, attentes);
            Assert.Contains(etapes, e => e.StartsWith("⚠"));
            Assert.Equal(SequenceEntityStatus.FINISHED, centrage.Status); // prévenir, pas couper
        }

        [Fact]
        public async Task Annuler_pendant_l_attente_arrete_tout() {
            ciel = (_, __) => new PlateSolveResult { Success = false };
            var arret = new CancellationTokenSource();
            var centrage = Centrage(pendantAttente: arret.Cancel);
            try { await Lancer(centrage, arret.Token); } catch (OperationCanceledException) { }
            Assert.Single(poses);
            Assert.NotEqual(SequenceEntityStatus.FINISHED, centrage.Status);
            Assert.Equal("", etapes.Last());
        }

        private Separation Ecart(double minutesDArc) =>
            new Separation { Distance = Angle.ByDegree(minutesDArc / 60) };

        [Theory]
        [InlineData(2, 1, 2)]
        [InlineData(2, 4, 15)]
        [InlineData(0, 1, 2)]   // profil vide : 2 s
        [InlineData(30, 1, 30)] // déjà long : on n'allonge plus
        [InlineData(30, 3, 30)]
        public void La_pose_s_allonge_avec_une_limite(double profil, int essai, double attendue) =>
            Assert.Equal(attendue, CentrageAssiste.PoseDEssai(profil, essai));
    }

    public class HeureDeSortieTests {

        // Une étoile sur l'équateur céleste, vue de 45° nord, plein est au départ
        private static int? Sortie(double minutesMax, Func<double, double, bool> dedans) =>
            Calculs.MinutesAvantSortie(90, 0, 0, 45, minutesMax, dedans);

        [Fact]
        public void La_derniere_minute_dans_la_fenetre() {
            int? minutes = Sortie(600, (azimut, _) => azimut <= 120);
            Assert.NotNull(minutes);
            Calculs.HauteurAzimut(90, 0, Calculs.HeuresSideralesParHeure * minutes.Value / 60.0, 45, out _, out double dedans);
            Calculs.HauteurAzimut(90, 0, Calculs.HeuresSideralesParHeure * (minutes.Value + 1) / 60.0, 45, out _, out double dehors);
            Assert.True(dedans <= 120 && dehors > 120, dedans + " / " + dehors);
        }

        [Fact]
        public void Elle_reste_jusqu_au_bout() => Assert.Null(Sortie(30, (azimut, _) => azimut <= 120));

        [Fact]
        public void Sortie_immediate() => Assert.Equal(0, Sortie(60, (_, __) => false));

        [Fact]
        public void Jamais_plus_de_24_heures() => Assert.Null(Sortie(1e9, (_, __) => true));
    }
}
