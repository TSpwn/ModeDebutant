using NINA.Astrometry;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.Utility;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    /// <summary>Pourquoi un centrage n'a pas abouti.</summary>
    public enum EchecCentrage {
        Aucun,
        /// <summary>La monture n'est pas allée vers la cible.</summary>
        MontureRefuse,
        /// <summary>Le ciel photographié n'a jamais été reconnu.</summary>
        CielNonReconnu,
        /// <summary>Le ciel est reconnu, mais la monture ne tombe jamais juste.</summary>
        CibleJamaisAtteinte
    }

    /// <summary>
    /// Le centrage de N.I.N.A. (« Center »), avec trois choses en plus :
    ///
    /// 1. il DIT ce qu'il fait. Avant, l'écran affichait « le télescope bouge »
    ///    pendant deux minutes alors que N.I.N.A. attendait, immobile ;
    /// 2. après une photo où le ciel n'est pas reconnu, il recommence presque
    ///    tout de suite, avec une pose plus longue (N.I.N.A. attend 2 minutes
    ///    et refait exactement la même photo) ;
    /// 3. il sait dire POURQUOI il a échoué.
    ///
    /// Le vrai travail (photo, reconnaissance du ciel, correction de la monture,
    /// jusqu'à la tolérance du profil) reste celui de N.I.N.A.
    /// </summary>
    public class CentrageAssiste : Center {

        /// <summary>Le nombre d'essais du bouton « Pointer » : on est devant
        /// l'écran, mieux vaut une réponse rapide.</summary>
        public const int EssaisDuBouton = 3;

        /// <summary>En dessous de ce nombre d'étoiles sur la photo, le ciel ne
        /// peut pas être reconnu.</summary>
        public const int EtoilesPourReconnaitre = 10;

        // Les deux premiers nouveaux essais suivent de près (la pose trop
        // courte est la panne la plus banale). Ensuite, ce sont sans doute des
        // nuages : on prend le rythme réglé dans le profil.
        private const int EssaisRapproches = 2;
        private static readonly TimeSpan AttenteCourte = TimeSpan.FromSeconds(10);

        // Au-delà, une pose plus longue n'apporte plus rien à la reconnaissance
        private const double PoseMaxSecondes = 15;

        /// <summary>Même une petite monture fait un demi-tour en deux ou trois minutes.</summary>
        public static readonly TimeSpan TrajetAnormal = TimeSpan.FromMinutes(4);

        private readonly int essaisMax;
        private readonly Action<string> dire;
        private readonly Func<TimeSpan, CancellationToken, Task> attendre;

        /// <param name="essaisMax">0 = le nombre d'essais du profil (au moins 3).</param>
        /// <param name="dire">Reçoit chaque étape, en clair et déjà traduite ;
        /// un texte vide à la fin, réussie ou non.</param>
        /// <param name="attendre">Pour les tests ; sinon une vraie attente.</param>
        public CentrageAssiste(IProfileService profileService, ITelescopeMediator telescopeMediator,
            IImagingMediator imagingMediator, IFilterWheelMediator filterWheelMediator, IGuiderMediator guiderMediator,
            IDomeMediator domeMediator, IDomeFollower domeFollower, IPlateSolverFactory plateSolverFactory,
            IWindowServiceFactory windowServiceFactory, int essaisMax, Action<string> dire,
            Func<TimeSpan, CancellationToken, Task> attendre = null)
            : base(profileService, telescopeMediator, imagingMediator, filterWheelMediator, guiderMediator,
                domeMediator, domeFollower, plateSolverFactory, windowServiceFactory) {
            this.essaisMax = essaisMax;
            this.dire = dire ?? (_ => { });
            this.attendre = attendre ?? ((duree, jeton) => Task.Delay(duree, jeton));
        }

        public override object Clone() {
            var copie = new CentrageAssiste(profileService, telescopeMediator, imagingMediator, filterWheelMediator,
                guiderMediator, domeMediator, domeFollower, plateSolverFactory, windowServiceFactory, essaisMax, dire, attendre);
            copie.CopyMetaData(this);
            copie.Coordinates = Coordinates?.Clone();
            return copie;
        }

        /// <summary>Pourquoi le dernier centrage a échoué.</summary>
        public EchecCentrage Echec { get; private set; }

        /// <summary>La pose de la dernière photo de contrôle, en secondes.</summary>
        public double DernierePose { get; private set; }

        /// <summary>La pose double à chaque essai (2, 4, 8 s…), sans dépasser
        /// 15 s — sauf si le profil demande déjà davantage.</summary>
        public static double PoseDEssai(double poseDuProfil, int essai) {
            double depart = poseDuProfil > 0 ? poseDuProfil : 2;
            double longue = depart * Math.Pow(2, Math.Max(0, Math.Min(essai, 10) - 1));
            return Math.Min(longue, Math.Max(depart, PoseMaxSecondes));
        }

        /// <summary>Combien de temps attendre après l'essai numéro « essai ».</summary>
        public static TimeSpan AttenteApres(int essai, double minutesDuProfil) {
            if (essai <= EssaisRapproches) { return AttenteCourte; }
            var duProfil = TimeSpan.FromMinutes(Math.Max(0, minutesDuProfil));
            return duProfil > AttenteCourte ? duProfil : AttenteCourte;
        }

        protected override async Task<PlateSolveResult> DoCenter(IProgress<ApplicationStatus> progress, CancellationToken token) {
            try {
                return await Centrer(progress, token);
            } finally {
                dire(""); // rien ne reste affiché une fois le centrage fini
            }
        }

        private async Task<PlateSolveResult> Centrer(IProgress<ApplicationStatus> progress, CancellationToken token) {
            Echec = EchecCentrage.Aucun;
            if (telescopeMediator.GetInfo().AtPark) {
                Echec = EchecCentrage.MontureRefuse;
                throw new SequenceEntityFailedException(Langue.T("La monture est parquée."));
            }

            if (Inherited) {
                var contexte = ItemUtility.RetrieveContextCoordinates(Parent);
                if (contexte != null) { Coordinates.Coordinates = contexte.Coordinates; }
            }
            var visee = Coordinates?.Coordinates ?? telescopeMediator.GetCurrentPosition();

            dire(Langue.T("Le télescope se déplace vers la cible"));
            bool deplace = await AllerVers(visee, token);
            token.ThrowIfCancellationRequested();
            // N.I.N.A. ignore ce refus et photographie quand même. On vérifie :
            // certains pilotes répondent « non » alors qu'ils sont arrivés.
            if (!deplace && !PresDe(visee)) {
                Echec = EchecCentrage.MontureRefuse;
                return new PlateSolveResult { Success = false };
            }
            await SuivreAvecLeDome(progress);

            var reglages = profileService.ActiveProfile.PlateSolveSettings;
            int essais = essaisMax > 0 ? essaisMax : Math.Max(EssaisDuBouton, reglages.NumberOfAttempts);
            for (int essai = 1; ; essai++) {
                bool reconnu = false;
                int corrections = 0;
                var suivi = new Relais<PlateSolveProgress>(etape => {
                    PlateSolveStatusVM.Progress?.Report(etape);
                    var resultat = etape?.PlateSolveResult;
                    if (resultat == null) { return; }
                    reconnu = resultat.Success;
                    // L'écart n'arrive que dans un second message, une fois calculé
                    if (reconnu && resultat.Separation != null) { DireEcart(resultat.Separation, reglages.Threshold, ref corrections); }
                });

                DernierePose = PoseDEssai(reglages.ExposureTime, essai);
                dire(Langue.T("Photo du ciel pour vérifier (essai ") + essai + Langue.T(" sur ") + essais
                    + Langue.T(", pose de ") + Secondes(DernierePose) + " s)");
                var resultat = await UnEssai(visee, DernierePose, suivi, progress, token);
                if (resultat?.Success == true) { return resultat; }
                token.ThrowIfCancellationRequested();

                if (reconnu) {
                    // Dix corrections de suite sans tomber juste : une pose
                    // plus longue n'y changerait rien
                    Echec = EchecCentrage.CibleJamaisAtteinte;
                    return resultat;
                }
                if (essai >= essais) {
                    Echec = EchecCentrage.CielNonReconnu;
                    return resultat ?? new PlateSolveResult { Success = false };
                }

                var attente = AttenteApres(essai, reglages.ReattemptDelay);
                Logger.Info($"Mode Débutant : ciel non reconnu (essai {essai} sur {essais}, pose {DernierePose} s), nouvel essai dans {attente.TotalSeconds:0} s");
                dire(attente <= AttenteCourte
                    ? Langue.T("Ciel non reconnu : nouvel essai dans ") + attente.TotalSeconds.ToString("0") + " s"
                    // Une heure plutôt qu'une durée : elle reste juste pendant toute l'attente
                    : Langue.T("Ciel non reconnu (nuages ?) : nouvel essai à ") + DateTime.Now.Add(attente).ToString("H\\hmm", CultureInfo.InvariantCulture));
                await attendre(attente, token);
            }
        }

        /// <summary>Une photo, sa reconnaissance et les corrections qui suivent :
        /// c'est N.I.N.A. qui fait tout, avec les réglages du profil.</summary>
        private Task<PlateSolveResult> UnEssai(Coordinates visee, double pose, IProgress<PlateSolveProgress> suivi,
            IProgress<ApplicationStatus> progress, CancellationToken token) {
            var profil = profileService.ActiveProfile;
            var reglages = profil.PlateSolveSettings;
            var parametres = new CenterSolveParameter {
                Attempts = 1, // les nouveaux essais, c'est nous qui les menons
                ReattemptDelay = TimeSpan.Zero,
                Binning = reglages.Binning,
                Coordinates = visee,
                DownSampleFactor = reglages.DownSampleFactor,
                FocalLength = profil.TelescopeSettings.FocalLength,
                MaxObjects = reglages.MaxObjects,
                PixelSize = profil.CameraSettings.PixelSize,
                Regions = reglages.Regions,
                SearchRadius = reglages.SearchRadius,
                Threshold = reglages.Threshold,
                NoSync = profil.TelescopeSettings.NoSync,
                BlindFailoverEnabled = reglages.BlindFailoverEnabled
            };
            var photo = new CaptureSequence(pose, CaptureSequence.ImageTypes.SNAPSHOT, reglages.Filter,
                new BinningMode(reglages.Binning, reglages.Binning), 1) { Gain = reglages.Gain };

            var solveur = plateSolverFactory.GetCenteringSolver(plateSolverFactory.GetPlateSolver(reglages),
                plateSolverFactory.GetBlindSolver(reglages), imagingMediator, telescopeMediator, filterWheelMediator,
                domeMediator, domeFollower);
            return solveur.Center(photo, parametres, suivi, progress, token);
        }

        /// <summary>
        /// Le déplacement, en prévenant s'il s'éternise : N.I.N.A. attend
        /// l'arrivée sans limite de temps. On ne coupe rien (une grosse monture
        /// peut être lente), on dit quoi regarder.
        /// </summary>
        private async Task<bool> AllerVers(Coordinates visee, CancellationToken token) {
            var trajet = telescopeMediator.SlewToCoordinatesAsync(visee, token);
            if (trajet.IsCompleted) { return await trajet; }
            using (var fini = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                var patience = attendre(TrajetAnormal, fini.Token);
                if (await Task.WhenAny(trajet, patience) == patience && !trajet.IsCompleted && !token.IsCancellationRequested) {
                    Logger.Warning($"Mode Débutant : la monture n'est toujours pas arrivée après {TrajetAnormal.TotalMinutes:0} minutes");
                    dire(Langue.T("⚠ La monture n'est toujours pas arrivée. Regardez-la : si elle est immobile ou coincée, arrêtez, puis relancez."));
                }
                fini.Cancel(); // la montre s'arrête avec le trajet
            }
            return await trajet;
        }

        /// <summary>La monture annonce-t-elle être à moins de 2° de la cible ?</summary>
        private bool PresDe(Coordinates visee) {
            try {
                var ici = telescopeMediator.GetCurrentPosition();
                var la = visee.Transform(ici.Epoch);
                return Calculs.SeparationDegres(ici.RADegrees, ici.Dec, la.RADegrees, la.Dec) < 2;
            } catch (Exception ex) {
                ErreurIgnoree.Noter("comparer la position de la monture avec la cible", ex);
                return false;
            }
        }

        /// <summary>Comme N.I.N.A. : si une coupole ne suit pas toute seule, on
        /// l'amène en face du télescope avant la photo.</summary>
        private async Task SuivreAvecLeDome(IProgress<ApplicationStatus> progress) {
            var dome = domeMediator.GetInfo();
            if (dome == null || !dome.Connected || !dome.CanSetAzimuth || domeFollower.IsFollowing) { return; }
            dire(Langue.T("La coupole se place devant le télescope"));
            if (!await domeFollower.TriggerTelescopeSync()) {
                Logger.Warning("Mode Débutant : la coupole ne s'est pas placée devant le télescope, on continue");
            }
        }

        private void DireEcart(Separation ecart, double toleranceArcmin, ref int corrections) {
            double minutes = Math.Abs(ecart.Distance.ArcMinutes);
            if (minutes <= toleranceArcmin) {
                dire(Langue.T("Ciel reconnu : la cible est au centre"));
                return;
            }
            // Le numéro change à chaque fois : sans lui, une monture qui
            // corrige mal affichait dix fois la même phrase, l'air figé
            corrections++;
            dire(Langue.T("Ciel reconnu : la cible est à ") + Ecart(minutes)
                + (corrections == 1
                    ? Langue.T(", correction puis nouvelle photo")
                    : Langue.T(", correction n° ") + corrections + Langue.T(" puis nouvelle photo")));
        }

        private static string Ecart(double minutesDArc) =>
            minutesDArc >= 60 ? (minutesDArc / 60).ToString("0.#", Langue.Culture) + "°" : Math.Max(1, minutesDArc).ToString("0", Langue.Culture) + "′";

        private static string Secondes(double valeur) => valeur.ToString("0.#", Langue.Culture);

        /// <summary>Un « Progress » qui prévient tout de suite, sur le même fil :
        /// l'ordre des messages est garanti.</summary>
        private sealed class Relais<T> : IProgress<T> {
            private readonly Action<T> suite;
            public Relais(Action<T> suite) { this.suite = suite; }
            public void Report(T valeur) => suite(valeur);
        }
    }
}
