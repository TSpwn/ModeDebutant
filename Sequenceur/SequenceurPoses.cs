using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Sequencer.SequenceItem.Imaging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // Ce qui cloche EN CE MOMENT dans la série.
    //
    // Le chien de garde (SequenceurSurveillance.cs) attend un quart d'heure
    // avant de sonner : c'est voulu, une alerte au téléphone doit être rare.
    // Mais pendant ce temps l'écran répondait « Tout va bien », même avec une
    // caméra muette. Ici, on regarde toutes les 2 secondes et on le dit à
    // l'écran seulement, tout de suite. Le message part de lui-même dès que
    // les photos reviennent.
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        /// <summary>« Une photo n'est pas arrivée… » (vide = rien à signaler).</summary>
        public string AlerteEnDirect { get; private set; } = "";

        private long poseCommencee; // en « ticks » universels, 0 = aucune pose en route

        /// <summary>Change la prise de vue surveillée (null = plus aucune).</summary>
        private void SuivrePrise(TakeExposure prise) {
            if (priseEnCours != null) { priseEnCours.PropertyChanged -= QuandPoseChange; }
            System.Threading.Volatile.Write(ref poseCommencee, 0);
            priseEnCours = prise;
            if (prise != null) { prise.PropertyChanged += QuandPoseChange; }
        }

        // (Fil de la séquence : on ne note qu'une heure.)
        private void QuandPoseChange(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(TakeExposure.Status) || !ReferenceEquals(sender, priseEnCours)) { return; }
            bool enRoute = ((TakeExposure)sender).Status == SequenceEntityStatus.RUNNING;
            System.Threading.Volatile.Write(ref poseCommencee, enRoute ? DateTime.UtcNow.Ticks : 0);
        }

        /// <summary>Appelé toutes les 2 secondes pendant une série.</summary>
        private void SurveillerEnDirect() {
            SurveillerRetournement();
            string texte = echecsPhotos ? Langue.T("❌ Trois poses de suite ont échoué : la caméra ne répond plus. La série s'arrête.")
                : arretEnCours || FinCommencee ? ""
                : echecsConsecutifs > 0 ? Langue.T("⚠ Une photo n'est pas arrivée : nouvel essai en cours. Si cela recommence, vérifiez le câble et l'alimentation de la caméra.")
                : PoseEnRetard() ? Langue.T("⚠ La photo tarde à arriver : la caméra ne répond peut-être plus. N.I.N.A. attend encore un peu, puis réessaie.")
                : coteFauxSignale ? TexteCoteFaux
                : "";
            if (texte == AlerteEnDirect) { return; }
            AlerteEnDirect = texte;
            RaisePropertyChanged(nameof(AlerteEnDirect));
        }

        /// <summary>La pose devrait être finie ET téléchargée depuis un bon moment.</summary>
        private bool PoseEnRetard() {
            long debut = System.Threading.Volatile.Read(ref poseCommencee);
            var prise = priseEnCours;
            if (debut == 0 || prise == null) { return false; }
            double telechargement = cameraMediator.GetInfo().LastDownloadTime;
            if (!(telechargement > 0)) { telechargement = 0; } // inconnu (NaN) compris
            return (DateTime.UtcNow - new DateTime(debut, DateTimeKind.Utc)).TotalSeconds > prise.ExposureTime + 30 + 2 * telechargement;
        }

        // ---- Le retournement au méridien a-t-il eu lieu ? ----

        // N.I.N.A. s'en charge. S'il échoue sans rien dire, la monture continue
        // de suivre et le tube finit par s'approcher du trépied. On ne prévient
        // que si le côté annoncé par la monture a déjà été le bon pendant cette
        // série : certaines montures l'annoncent à l'envers, ou pas du tout.
        private const double MargeRetournementMinutes = 30;
        private bool coteDejaBon, coteFauxSignale;
        private DateTime coteFauxDepuis;

        private static string TexteCoteFaux => Langue.T("⚠ La cible a passé le méridien depuis longtemps et la monture n'a pas changé de côté. Allez voir : le tube s'approche peut-être du trépied.");

        private void SurveillerRetournement() {
            if (!FlipActif || CalibrationEnCours || arretEnCours || FinCommencee) { coteFauxDepuis = default; coteFauxSignale = false; return; }
            var reglagesNina = profileService.ActiveProfile.MeridianFlipSettings;
            var monture = telescopeMediator.GetInfo();
            if (!reglagesNina.UseSideOfPier || !monture.Connected || !monture.TrackingEnabled || monture.Slewing || monture.AtPark
                || monture.SideOfPier == PierSide.pierUnknown || monture.Coordinates == null || double.IsNaN(monture.SiderealTime)) { return; }

            var attendu = MeridianFlip.ExpectedPierSide(monture.Coordinates, Angle.ByHours(monture.SiderealTime));
            if (monture.SideOfPier == attendu) { coteDejaBon = true; coteFauxDepuis = default; coteFauxSignale = false; return; }
            if (!coteDejaBon) { return; }
            if (coteFauxDepuis == default) { coteFauxDepuis = DateTime.UtcNow; }
            if (coteFauxSignale || (DateTime.UtcNow - coteFauxDepuis).TotalMinutes < reglagesNina.MaxMinutesAfterMeridian + MargeRetournementMinutes) { return; }
            coteFauxSignale = true;
            Logger.Warning("ModeDebutant : retournement attendu mais pas constate, cote annonce " + monture.SideOfPier + ", attendu " + attendu);
            EnvoyerAlerte(Langue.T("Monture a verifier"), TexteCoteFaux, true);
        }

        // ---- Le rythme de la série ----

        private DateTime dernierTourLe;                               // fin du dernier tour, réussi ou non
        private double pauseDepuisDernierTour;                        // secondes passées à attendre le ciel
        private readonly List<double> dureesDesTours = new List<double>(); // photos réussies seulement

        private void OublierLeRythme() {
            dernierTourLe = default;
            pauseDepuisDernierTour = 0;
            dureesDesTours.Clear();
            cadenceSecondes = 0;
        }

        /// <summary>
        /// Combien de temps prend UNE photo, téléchargement et dithering
        /// compris. Les ratés, les pauses et les longs arrêts (retournement,
        /// mise au point) n'en font pas partie : les compter ferait croire que
        /// toute la suite ira aussi lentement.
        /// </summary>
        private void NoterLeTour(bool reussi) {
            var maintenant = DateTime.UtcNow;
            double duree = dernierTourLe == default ? 0 : (maintenant - dernierTourLe).TotalSeconds - pauseDepuisDernierTour;
            dernierTourLe = maintenant;
            pauseDepuisDernierTour = 0;
            if (!reussi || duree <= 0) { return; } // la toute première photo suit le centrage : on ne la chronomètre pas
            dureesDesTours.Add(duree);
            cadenceSecondes = RythmeDe(dureesDesTours);
        }

        /// <summary>La moyenne, sans les tours anormalement longs.</summary>
        public static double RythmeDe(IReadOnlyCollection<double> durees) {
            if (durees.Count == 0) { return 0; }
            double milieu = durees.OrderBy(d => d).ElementAt((durees.Count - 1) / 2);
            return durees.Where(d => d <= 3 * milieu + 30).Average();
        }
    }
}
