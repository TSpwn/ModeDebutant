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

    /// <summary>La monture en direct : position et mouvement.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // La monture en direct : position + « est-ce qu'elle bouge ? »
        //
        // Pendant l'alignement (et après un Stop), on ne sait jamais si la
        // monture travaille encore. Ce bandeau lit sa position chaque
        // seconde et croise DEUX indices : ce que le pilote déclare
        // (Slewing) et le mouvement réel de la position — si l'azimut ou la
        // hauteur changent vraiment, c'est qu'elle bouge, point.
        // ------------------------------------------------------------------

        private System.Windows.Threading.DispatcherTimer montureMinuteur;
        private double dernierAzimutMonture = double.NaN;
        private double derniereHauteurMonture = double.NaN;

        /// <summary>Toujours vrai : le bandeau reste affiché même monture
        /// déconnectée (sinon on croit que la fonction n'existe pas).</summary>
        public bool MontureVisible => true;

        /// <summary>« Az 123,4° · Haut 45,6° »</summary>
        public string MonturePositionTexte { get; private set; } = "";

        /// <summary>« 🟢 EN MOUVEMENT » / « suivi actif » / « immobile »…</summary>
        public string MontureEtatTexte { get; private set; } = "";

        public Brush CouleurMonture { get; private set; } = BrosseGris;

        /// <summary>Bouton « Déparquer » du bandeau : seulement quand elle est parquée.</summary>
        public bool BoutonDeparquerVisible { get; private set; }

        /// <summary>Bouton « Remettre le suivi » : seulement quand il est coupé.</summary>
        public bool BoutonSuiviVisible { get; private set; }

        public ICommand DeparquerCommand { get; }
        public ICommand RemettreSuiviCommand { get; }

        private bool deparquageEnCours;
        private string derniereErreurMinuteur = "";

        private void SurveillerMonture() {
            // MinuteurEcran (Commandes.cs) et non « new DispatcherTimer() » :
            // créé ici, pendant le démarrage de N.I.N.A., il ne tiquerait jamais
            montureMinuteur = MinuteurEcran.Demarrer("Alignement", TimeSpan.FromSeconds(1), TicMinuteur);
            TicMinuteur();
        }

        /// <summary>
        /// Chaque seconde. Une exception qui s'échappe d'un minuteur d'écran
        /// fait tomber N.I.N.A. tout entier : on attrape tout, et on ne note
        /// la panne qu'une fois (pas une ligne de journal par seconde).
        /// </summary>
        private void TicMinuteur() {
            try {
                RafraichirMonture();
                RafraichirMaterielSiChange();
                RafraichirFraicheur();
            } catch (Exception ex) {
                if (derniereErreurMinuteur != ex.Message) {
                    derniereErreurMinuteur = ex.Message;
                    Logger.Error(ex);
                }
            }
        }

        private void NotifierBoutonsMonture(bool deparquer, bool suivi) {
            if (BoutonDeparquerVisible != deparquer) {
                BoutonDeparquerVisible = deparquer;
                RaisePropertyChanged(nameof(BoutonDeparquerVisible));
            }
            if (BoutonSuiviVisible != suivi) {
                BoutonSuiviVisible = suivi;
                RaisePropertyChanged(nameof(BoutonSuiviVisible));
            }
        }

        /// <summary>Sort la monture de sa position repos (bouton du bandeau).</summary>
        private async Task Deparquer() {
            if (deparquageEnCours) { return; }
            string refus = occupation.Refus("alignement");
            if (refus != "") { Notification.ShowWarning("Mode Débutant : " + refus); return; }
            deparquageEnCours = true;
            try {
                bool ok = await DeparquerMonture();
                if (!ok) {
                    Notification.ShowWarning(Langue.T("Mode Débutant : la monture n'a pas pu être déparquée. Essayez depuis l'onglet Équipement > Monture, bouton « Unpark »."));
                }
            } finally {
                deparquageEnCours = false;
            }
        }

        /// <summary>Déparque et dit si c'est fait (1 minute maximum).</summary>
        private async Task<bool> DeparquerMonture() {
            try {
                using (var limite = new CancellationTokenSource(TimeSpan.FromSeconds(60))) {
                    await telescopeMediator.UnparkTelescope(new Progress<NINA.Core.Model.ApplicationStatus>(), limite.Token);
                }
            } catch (Exception ex) {
                Logger.Error(ex);
            }
            // On ne croit que l'état réel de la monture, pas la réponse de l'ordre
            var apres = telescopeMediator.GetInfo();
            bool deparquee = apres.Connected && !apres.AtPark;
            // N.I.N.A. 3.3 coupe le suivi en déparquant : on le remet, une fois
            if (deparquee) { SuiviMonture.Remettre(telescopeMediator, "deparcage"); }
            return deparquee;
        }

        /// <summary>Remet le suivi sidéral (bouton du bandeau).</summary>
        private void RemettreSuivi() {
            if (!SuiviMonture.Remettre(telescopeMediator, "bouton du bandeau monture")) { return; }
            // Le message « TPPA a coupé le suivi » n'a plus lieu d'être
            if (SuiviCoupeTexte != "") { SuiviCoupeTexte = ""; NotifierToutChange(); }
        }

        private void RafraichirMonture() {
            var monture = telescopeMediator.GetInfo();

            // L'avertissement « suivi coupé » ne vaut que tant qu'il l'est :
            // dès que le suivi revient (bouton, centrage, séquence, ou depuis
            // N.I.N.A.), que la monture est parquée ou débranchée, on l'efface.
            // (La veille de 60 s ne suffit pas : passé ce délai elle ne regarde plus.)
            if (SuiviCoupeTexte != "" && (!monture.Connected || monture.AtPark || monture.TrackingEnabled)) {
                SuiviCoupeTexte = "";
                RaisePropertyChanged(nameof(SuiviCoupeTexte));
            }
            if (!monture.Connected) {
                // On l'affiche quand même : un bandeau qui disparaît laisse
                // croire que la fonction n'existe pas
                MonturePositionTexte = "—";
                MontureEtatTexte = Langue.T("○ non connectée — onglet Équipement > Monture");
                CouleurMonture = BrosseGrisClair;
                dernierAzimutMonture = double.NaN;
                derniereHauteurMonture = double.NaN;
                RaisePropertyChanged(nameof(MonturePositionTexte));
                RaisePropertyChanged(nameof(MontureEtatTexte));
                RaisePropertyChanged(nameof(CouleurMonture));
                NotifierBoutonsMonture(false, false);
                return;
            }

            double azimut = monture.Azimuth;
            double hauteur = monture.Altitude;
            MonturePositionTexte = Langue.T("Az ") + azimut.ToString("0.0", Langue.Culture) + Langue.T("°  ·  Haut ") + hauteur.ToString("0.0", Langue.Culture) + "°";

            // Bouge-t-elle VRAIMENT ? Le suivi normal dérive d'au plus
            // ~0,004°/s (rotation de la Terre) : au-delà de 0,02° en une
            // seconde, c'est un vrai déplacement.
            bool bougeVraiment = false;
            if (!double.IsNaN(dernierAzimutMonture)) {
                bougeVraiment = Calculs.DeplacementCiel(dernierAzimutMonture, derniereHauteurMonture, azimut, hauteur) > 0.02;
            }
            dernierAzimutMonture = azimut;
            derniereHauteurMonture = hauteur;

            if (monture.AtPark) {
                MontureEtatTexte = Langue.T("⏸ PARQUÉE (position repos) — elle sera déparquée toute seule au démarrage de l'alignement");
                CouleurMonture = BrosseOrangeClair;
            } else if (monture.Slewing || bougeVraiment) {
                MontureEtatTexte = Langue.T("🟢 EN MOUVEMENT — laissez-la finir");
                CouleurMonture = BrosseVertClair;
            } else if (monture.TrackingEnabled) {
                MontureEtatTexte = Langue.T("✓ immobile, suivi actif (elle compense la Terre, c'est normal)");
                CouleurMonture = BrosseGrisClair;
            } else {
                MontureEtatTexte = Langue.T("■ immobile, suivi coupé");
                CouleurMonture = BrosseOrangeClair;
            }

            RaisePropertyChanged(nameof(MonturePositionTexte));
            RaisePropertyChanged(nameof(MontureEtatTexte));
            RaisePropertyChanged(nameof(CouleurMonture));

            // Les deux boutons du bandeau n'apparaissent que quand c'est à
            // VOUS d'agir. Pendant un alignement ou un test, c'est TPPA (ou
            // le test) qui pilote la monture : on ne propose rien.
            bool libre = phase == Phase.Attente && !TestChargeEnCours && !VerificationEnCours
                && !deparquageEnCours && !demarrageEnCours;
            NotifierBoutonsMonture(
                libre && monture.AtPark,
                libre && !monture.AtPark && !monture.TrackingEnabled && !monture.Slewing && !bougeVraiment);
        }
    }
}
