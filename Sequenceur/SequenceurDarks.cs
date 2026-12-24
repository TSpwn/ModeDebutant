using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Camera;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.Sequencer.Utility;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    /// <summary>Les darks de fin de série.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Les darks : mêmes réglages que les photos, télescope couvert
        // ------------------------------------------------------------------

        /// <summary>Texte de l'escale « couvrez le télescope ».</summary>
        public string AttenteDarksTexte { get; private set; } = "";

        /// <summary>Titre de l'escale : « Photos terminées ! » ou « Série
        /// arrêtée — 12 photos dans la boîte ».</summary>
        public string TitreAttenteDarks { get; private set; } = "";

        public ICommand LancerDarksCommand { get; }
        public ICommand PasserDarksCommand { get; }

        private async Task LancerDarks() {
            if (phase != Phase.AttenteDarks) { return; }
            if (!cameraMediator.GetInfo().Connected) {
                AttenteDarksTexte = Langue.T("⚠ La caméra n'est plus connectée ! Reconnectez-la (onglet Équipement > Caméra) puis relancez les darks.");
                RaisePropertyChanged(nameof(AttenteDarksTexte));
                return;
            }

            // Le bouchon est-il vraiment en place ? Des darks pris à ciel ouvert
            // abîmeraient toutes les photos de la nuit. Un second appui passe
            // outre : c'est l'utilisateur qui voit le tube, pas nous.
            if (VerificationBouchon) { return; }
            string refus = Occupation.Refus("sequenceur");
            if (refus != "") {
                AttenteDarksTexte = refus;
                RaisePropertyChanged(nameof(AttenteDarksTexte));
                return;
            }
            bool decouvert = !bouchonSignale && await TubeDecouvert();
            VerificationBouchon = false;
            if (phase != Phase.AttenteDarks) { NotifierToutChange(); return; } // « sans darks », entre-temps
            bouchonSignale = decouvert;
            if (decouvert) {
                AttenteDarksTexte = Langue.T("⚠ Le bouchon n'est pas en place : la photo d'essai montre de la lumière ou des étoiles. Couvrez bien le télescope, puis relancez. (S'il est vraiment couvert, relancez aussi : les darks partiront.)");
                NotifierToutChange();
                return;
            }

            int nbDarks = EntierOuDefaut(NbDarksTexte, 15);

            // La séquence des darks : la même mécanique que les photos, mais
            // ImageType DARK, pas de dithering, pas de retournement — le
            // télescope est couvert, il ne se passe rien dehors
            var racine = new SequenceRootContainer();
            var zoneDebut = new StartAreaContainer();
            var zoneCibles = new TargetAreaContainer();
            var zoneFin = new EndAreaContainer();
            racine.Add(zoneDebut);
            racine.Add(zoneCibles);
            racine.Add(zoneFin);
            racine.SequenceTitle = TitreSequenceDarks;

            // Télescope bouché : le suivi ne sert plus à rien, et plus rien ne
            // surveille le méridien pendant les darks (pas de retournement ici).
            // On l'arrête pour que la monture ne tourne pas, sans surveillance,
            // vers le trépied. La prochaine série et le bouton « Pointer »
            // remettent eux-mêmes le sidéral.
            var montureDarks = telescopeMediator.GetInfo();
            bool suiviCoupe = montureDarks.Connected && !montureDarks.AtPark;
            if (suiviCoupe) {
                zoneDebut.Add(new SetTracking(telescopeMediator) { TrackingMode = TrackingMode.Stopped });
            }

            var conteneurCible = fabrique.Cible();
            conteneurCible.Name = "Darks";
            // Même nom de cible que les photos : les fichiers se rangent au
            // même endroit (le type DARK les distingue)
            conteneurCible.Target.TargetName = nomCibleEnCours;

            var poseIntelligente = fabrique.PoseIntelligente();
            var priseDark = poseIntelligente.GetTakeExposure();
            priseDark.ExposureTime = poseSecondesEnCours;   // identiques aux photos,
            priseDark.Gain = gainEnCours;                   // c'est toute l'idée
            priseDark.Offset = offsetEnCours;               // des darks
            priseDark.Binning = new BinningMode(binningEnCours, binningEnCours);
            priseDark.ImageType = "DARK";

            boucle = poseIntelligente.GetLoopCondition();
            boucle.Iterations = nbDarks;
            boucle.PropertyChanged += QuandProgression;
            SuivrePrise(priseDark);
            poseIntelligente.GetDitherAfterExposures().AfterExposures = 0;

            conteneurCible.Add(poseIntelligente);
            zoneCibles.Add(conteneurCible);

            darksEnCours = true;
            flatsEnCours = false;
            nbPhotosTotal = nbDarks;
            PhotosFaites = 0;
            arretDemande = false;
            DerniereImage = null;   // place aux images noires
            NbEtoilesTexte = "";
            VerdictPhoto = "";
            NotesSerie = Langue.T("Télescope couvert · ") + nbDarks + Langue.T(" darks de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + " s"
                + (suiviCoupe ? Langue.T(" · suivi de la monture arrêté (inutile, télescope bouché)") : "");
            ReinitialiserSurveillance();
            ReinitialiserSecurite();
            phase = Phase.EnCours;
            NotifierToutChange();

            var duree = TimeSpan.FromSeconds(nbDarks * (poseSecondesEnCours + MargeParPhotoSecondes));
            EnvoyerAlerte(Langue.T("Darks lances"),
                "🌡 " + nbDarks + Langue.T(" darks de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + Langue.T(" s — fin vers ")
                + CalculsNuit.HeureDans(DateTime.Now, duree.TotalMinutes).ToString(Langue.FormatHeure) + Langue.T(". Vous pouvez retourner au chaud."));

            try {
                sequenceMediator.SetAdvancedSequence(racine);
                await sequenceMediator.StartAdvancedSequence(false);
                await TerminerSerie(null);
            } catch (Exception ex) {
                await TerminerSerie(ex);
            }
        }

        private bool bouchonSignale; // on a déjà dit que le tube semble découvert

        /// <summary>true pendant la courte photo d'essai d'avant les darks.</summary>
        public bool VerificationBouchon { get; private set; }

        /// <summary>Une courte photo d'essai, jamais enregistrée. Si elle ne
        /// marche pas, on ne bloque rien : les darks diront eux-mêmes pourquoi.</summary>
        private async Task<bool> TubeDecouvert() {
            VerificationBouchon = true;
            NotifierToutChange();
            double pose = Math.Min(poseSecondesEnCours, 5);
            try {
                using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(pose + 60));
                var rendu = await PrendrePhotoDEssai(pose, binningEnCours, gainEnCours, offsetEnCours,
                    new Progress<NINA.Core.Model.ApplicationStatus>(), limite.Token);
                if (rendu == null) { return false; }
                int etoiles = (await AideImage.CompterEtoiles(rendu, limite.Token))?.DetectedStars ?? 0;
                if (VeilleEtoiles.TubeDecouvert(etoiles, 0)) { return true; }
                double clarte = 0;
                if (rendu.RawImageData?.Statistics is { } mesures) {
                    var statistiques = await mesures;
                    clarte = statistiques.Median / Math.Pow(2, statistiques.BitDepth);
                }
                return VeilleEtoiles.TubeDecouvert(etoiles, clarte);
            } catch (Exception ex) {
                ErreurIgnoree.Noter("vérifier que le télescope est couvert", ex);
                return false;
            }
        }

        /// <summary>« Non merci » : on conclut sans darks.</summary>
        private void PasserDarks() {
            if (phase != Phase.AttenteDarks) { return; }
            bouchonSignale = false;
            if (ReprendreFlatsReportes(0, true)) { return; }
            phase = Phase.Terminee;
            RechaufferSiDiffere();
            // (On peut arriver ici après une série arrêtée en route : le
            // titre ne doit pas crier victoire à sa place.)
            bool complete = nbLightsFaits >= nbPhotosTotal;
            TitreBilan = complete ? Langue.T("✅ Série terminée !") : Langue.T("⏹ Série arrêtée");
            ResumeBilan = complete
                ? nbLightsFaits + Langue.T(" photos de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + Langue.T(" s sont dans la boîte (darks sautés). Bravo !")
                : nbLightsFaits + Langue.T(" photos sur ") + nbPhotosTotal + Langue.T(" prévues sont dans la boîte, toutes enregistrées (darks sautés).");
            CouleurBilan = complete && PhrasePhotosVides == "" ? BrosseVert : BrosseOrange;
            CorrigerBilanSiFichiersPerdus(nbLightsFaits, 0);
            ResumeBilan += PhraseFlatsBilan + PhrasePhotosVides;
            GenererBilanNuit(nbLightsFaits, 0);
            NotifierToutChange();
        }

        /// <summary>
        /// Le réchauffement mis de côté pour les darks (voir Demarrer), fait
        /// en toute fin de séance — darks faits, sautés, ou série interrompue.
        /// Même instruction que la zone de fin d'une série sans darks.
        /// </summary>
        private void RechaufferSiDiffere() {
            if (!rechauffementDiffere) { return; }
            rechauffementDiffere = false;
            LancerRechauffement();
        }

        private void LancerRechauffement() {
            ArreterRefroidissement();
            AnnulerRechauffement();
            cameraFroideDite = false;
            rechauffementArret = new CancellationTokenSource();
            rechauffement = Rechauffer(rechauffementArret);
        }

        private async Task Rechauffer(CancellationTokenSource arret) {
            try {
                if (!cameraMediator.GetInfo().Connected) { return; }
                var rechauffe = new WarmCamera(cameraMediator) { Duration = 5 };
                await rechauffe.Run(new Progress<NINA.Core.Model.ApplicationStatus>(), arret.Token);
                // N.I.N.A. ne lève pas d'erreur : l'échec est seulement noté sur l'instruction
                if (rechauffe.Status == SequenceEntityStatus.FAILED) { SignalerCameraFroide(); }
            } catch (OperationCanceledException) {
                // une nouvelle série, ou « Déconnecter sans attendre »
            } catch (Exception ex) {
                // Personne n'attend forcément cette tâche : rien ne doit en sortir
                ErreurIgnoree.Noter("réchauffer la caméra en fin de séance", ex);
            } finally {
                if (ReferenceEquals(rechauffementArret, arret)) { rechauffementArret = null; }
                arret.Dispose();
            }
        }

        private bool cameraFroideDite;

        internal string TexteCameraFroide => Langue.T("⚠ La caméra n'a pas confirmé la fin de son réchauffement : elle est peut-être encore froide. Regardez-la dans N.I.N.A. (Équipement > Caméra) avant de la débrancher.");

        /// <summary>Le réchauffement a raté : une alerte sur le téléphone, une seule.</summary>
        internal void SignalerCameraFroide() {
            if (cameraFroideDite) { return; }
            cameraFroideDite = true;
            Logger.Warning("ModeDebutant : rechauffement de la camera non confirme");
            EnvoyerAlerte(Langue.T("Camera a verifier"), TexteCameraFroide, true);
        }

        /// <summary>
        /// Après un réchauffement : le refroidissement marche-t-il encore ? Ce
        /// que N.I.N.A. sait de la caméra a quelques secondes de retard, on
        /// regarde donc plusieurs fois avant de conclure.
        /// </summary>
        internal async Task<bool> ResteFroide() {
            for (int i = 0; i < 3 && CameraARechauffer; i++) { await ArretMonture.Attendre(2000); }
            return CameraARechauffer;
        }

        /// <summary>Arrête le réchauffement en cours, s'il y en a un.</summary>
        private void AnnulerRechauffement() => Annulation.Arreter(rechauffementArret);

        /// <summary>true = la caméra se réchauffe, ou elle est encore froide :
        /// la débrancher maintenant la brusquerait.</summary>
        public bool CameraARechauffer {
            get {
                var cam = cameraMediator.GetInfo();
                return cam.Connected && (!rechauffement.IsCompleted || (cam.CanSetTemperature && cam.CoolerOn));
            }
        }

        /// <summary>
        /// À appeler avant de déconnecter la caméra. Laisse finir le
        /// réchauffement en cours, ou en lance un si la caméra est encore froide.
        /// Le jeton sert à ne pas attendre : le réchauffement est alors arrêté
        /// AVANT de rendre la main, il ne parlera pas à une caméra débranchée.
        /// </summary>
        public async Task RechaufferAvantDeconnexion(CancellationToken sansAttendre) {
            if (!sansAttendre.IsCancellationRequested && rechauffement.IsCompleted && CameraARechauffer) {
                rechauffementDiffere = false;
                LancerRechauffement();
            }
            ArreterRefroidissement();
            using (sansAttendre.Register(AnnulerRechauffement)) {
                // Une caméra qui ne rend pas la main ne doit pas bloquer le
                // rangement : 10 secondes après l'ordre d'arrêt, on continue.
                var enCours = rechauffement;
                var patience = Task.Delay(Timeout.Infinite, sansAttendre);
                if (await Task.WhenAny(enCours, patience) != enCours) {
                    await Task.WhenAny(enCours, Task.Delay(TimeSpan.FromSeconds(10)));
                }
            }
        }
    }
}
