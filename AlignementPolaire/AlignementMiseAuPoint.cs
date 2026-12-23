using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Image.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>L'aide à la mise au point à la main.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Aide à la mise au point à la main (focuser non motorisé)
        //
        // À faire AVANT l'alignement : TPPA a besoin d'étoiles nettes pour
        // analyser ses photos. Le mode « réglage » : photos courtes en
        // boucle, netteté (HFR) affichée en énorme avec une flèche de
        // tendance. Vous tournez la molette entre deux photos, l'écran dit
        // si vous améliorez.
        // ------------------------------------------------------------------

        private bool modeReglage;
        private CancellationTokenSource reglageAnnulation;
        private double dernierHfrReglage = double.NaN;
        private double meilleurHfrReglage = double.NaN;

        // Les dernières mesures de netteté, pour voir la tendance d'un coup d'œil
        private readonly List<double> historiqueHfr = new List<double>();
        private const int TailleHistoriqueHfr = 6;

        // En dessous de 5 % d'écart entre deux photos, c'est la turbulence de
        // l'air qui parle, pas votre molette. (3 % au départ : l'écran disait
        // « ça se dégrade, inversez » alors qu'on n'avait touché à rien.)
        private const double MargeHfr = 0.05;

        public bool EnReglage => modeReglage;

        /// <summary>Pose des photos de réglage, en secondes (défaut 2).</summary>
        public string PoseReglageTexte {
            get => reglages.GetValueString(nameof(PoseReglageTexte), "2");
            set { reglages.SetValueString(nameof(PoseReglageTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Le HFR en énorme (« 2,41 ») — petit = net.</summary>
        public string HfrGeantTexte { get; private set; } = "—";

        /// <summary>La flèche de tendance : ↘ mieux, ↗ moins bien, → stable.</summary>
        public string TendanceFleche { get; private set; } = "";

        /// <summary>La consigne : « continuez dans ce sens » / « inversez ».</summary>
        public string TendanceTexte { get; private set; } = "";

        public Brush CouleurTendance { get; private set; } = BrosseVert;

        /// <summary>Étoiles + record de la session de réglage.</summary>
        public string ReglageInfoTexte { get; private set; } = "";

        public ICommand CommencerReglageCommand { get; }
        public ICommand ArreterReglageCommand { get; }

        private async Task CommencerReglage() {
            if (phase != Phase.Attente || modeReglage || demarrageEnCours) { return; }
            string refus = TestChargeEnCours || VerificationEnCours
                ? Langue.T("⚠ Un test de la monture est en cours : attendez qu'il se termine avant la mise au point.")
                : occupation.Refus("alignement");
            if (refus != "") {
                Avertissement = refus;
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            if (!cameraMediator.GetInfo().Connected) {
                Avertissement = Langue.T("⚠ La caméra n'est pas connectée. Allez dans l'onglet Équipement > Caméra, connectez-la, puis revenez.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            Avertissement = "";
            dernierHfrReglage = double.NaN;
            meilleurHfrReglage = double.NaN;
            historiqueHfr.Clear();
            HfrGeantTexte = "—";
            TendanceFleche = "";
            TendanceTexte = Langue.T("Première photo en cours…");
            CouleurTendance = BrosseVert;
            ReglageInfoTexte = "";
            modeReglage = true;
            NotifierToutChange();

            reglageAnnulation = new CancellationTokenSource();
            try {
                while (!reglageAnnulation.IsCancellationRequested && phase == Phase.Attente) {
                    double pose = VersDouble(PoseReglageTexte) is double p && p > 0 ? p : 2.0;
                    // Une photo « instantanée » (SNAPSHOT = pas enregistrée
                    // dans les fichiers de la nuit), binning 1x1
                    var capture = new CaptureSequence(pose, CaptureSequence.ImageTypes.SNAPSHOT,
                        null, new NINA.Core.Model.Equipment.BinningMode(1, 1), 1);
                    var rendu = await imagingMediator.CaptureAndPrepareImage(capture,
                        new PrepareImageParameters(true, false), reglageAnnulation.Token, null);
                    if (reglageAnnulation.IsCancellationRequested) { break; }
                    await AnalyserPhotoReglage(rendu);
                }
            } catch (OperationCanceledException) {
                // Arrêt demandé : tout va bien
            } catch (Exception ex) {
                Avertissement = Langue.T("⚠ Le réglage s'est interrompu : ") + ex.Message;
            } finally {
                reglageAnnulation?.Dispose();
                reglageAnnulation = null;
            }

            modeReglage = false;
            // Au moins une mesure de netteté : la mise au point compte comme faite
            if (!double.IsNaN(meilleurHfrReglage)) {
                MiseAuPointFaiteLe = DateTime.Now;
                MeilleurHfrMiseAuPoint = meilleurHfrReglage;
            }
            NotifierToutChange();
        }

        private async Task AnalyserPhotoReglage(IRenderedImage rendu) {
            if (rendu == null) { return; }
            try {
                var analyse = await AideImage.CompterEtoiles(rendu);

                int etoiles = analyse?.DetectedStars ?? 0;
                double hfr = analyse?.HFR ?? double.NaN;

                if (etoiles <= 0 || double.IsNaN(hfr) || hfr <= 0) {
                    HfrGeantTexte = "—";
                    TendanceFleche = "❓";
                    TendanceTexte = Langue.T("Aucune étoile détectée : visez une étoile bien visible, ou allongez un peu la pose.");
                    CouleurTendance = BrosseOrange;
                    ReglageInfoTexte = "";
                } else {
                    HfrGeantTexte = hfr.ToString("0.00", Langue.Culture);

                    // Le record de la session (le plus PETIT HFR atteint)
                    if (double.IsNaN(meilleurHfrReglage) || hfr < meilleurHfrReglage) { meilleurHfrReglage = hfr; }

                    // La tendance par rapport à la photo précédente
                    // (en dessous de la marge, c'est du bruit de mesure)
                    if (double.IsNaN(dernierHfrReglage)) {
                        TendanceFleche = "→";
                        TendanceTexte = Langue.T("Tournez LÉGÈREMENT la molette de mise au point, puis attendez la photo suivante.");
                        CouleurTendance = BrosseVert;
                    } else if (hfr < dernierHfrReglage * (1 - MargeHfr)) {
                        TendanceFleche = "↘";
                        TendanceTexte = Langue.T("Ça s'améliore — continuez DANS LE MÊME SENS, par petites touches.");
                        CouleurTendance = BrosseVert;
                    } else if (hfr > dernierHfrReglage * (1 + MargeHfr)) {
                        TendanceFleche = "↗";
                        TendanceTexte = Langue.T("Ça se dégrade — tournez dans L'AUTRE SENS.");
                        CouleurTendance = BrosseOrange;
                    } else {
                        TendanceFleche = "→";
                        TendanceTexte = hfr <= meilleurHfrReglage * 1.05
                            ? Langue.T("Stable et proche de votre record : c'est très bon, vous pouvez arrêter là !")
                            : Langue.T("Stable. Tournez un peu la molette pour chercher mieux.");
                        CouleurTendance = BrosseVert;
                    }
                    dernierHfrReglage = hfr;

                    historiqueHfr.Add(hfr);
                    if (historiqueHfr.Count > TailleHistoriqueHfr) { historiqueHfr.RemoveAt(0); }

                    ReglageInfoTexte = "⭐ " + etoiles + (etoiles > 1 ? Langue.T(" étoiles") : Langue.T(" étoile"))
                        + Langue.T("   ·   record de la session : ") + meilleurHfrReglage.ToString("0.00", Langue.Culture) + Langue.T(" (petit = net)");
                    if (historiqueHfr.Count > 1) {
                        ReglageInfoTexte += Environment.NewLine + Langue.T("Dernières photos : ")
                            + string.Join("  →  ", historiqueHfr.ConvertAll(h => h.ToString("0.00", Langue.Culture)));
                    }
                }

                RaisePropertyChanged(nameof(HfrGeantTexte));
                RaisePropertyChanged(nameof(TendanceFleche));
                RaisePropertyChanged(nameof(TendanceTexte));
                RaisePropertyChanged(nameof(CouleurTendance));
                RaisePropertyChanged(nameof(ReglageInfoTexte));
            } catch (Exception ex) {
                // L'analyse d'une photo de réglage peut échouer sans gravité :
                // la suivante arrive dans quelques secondes
                ErreurIgnoree.Noter("analyser une photo de mise au point", ex);
            }
        }

        private void ArreterReglage() {
            try { reglageAnnulation?.Cancel(); } catch { }
        }
    }
}
