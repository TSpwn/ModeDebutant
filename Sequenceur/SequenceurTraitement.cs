using ModeDebutant.Traitement;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using System;
using System.IO;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Le lien entre la série de photos et la fabrication de l'image finie
    /// (dossier Traitement\).
    ///
    /// Deux promesses : rien ne se fabrique pendant une série, et un ennui ici
    /// ne touche jamais la série (tout est attrapé et noté).
    /// </summary>
    public partial class SequenceurDockableVM : IHoteTraitement {

        /// <summary>Le cerveau du bloc « Obtenir ma photo » (BlocPhoto.xaml), à
        /// montrer dans ce panneau comme dans « Ma soirée ».</summary>
        public TraitementNuit Traitement { get; private set; }

        private Phase phaseVueParTraitement = Phase.Preparation;

        private void PreparerTraitement() {
            Traitement = new TraitementNuit(this, new TraitementSiril(() => CheminSiril));
        }

        /// <summary>Appelé à chaque changement d'écran du panneau : on y repère
        /// le début et la fin des séries (photos, flats ou darks).</summary>
        private void PrevenirTraitement() {
            if (Traitement == null || phase == phaseVueParTraitement) { return; }
            phaseVueParTraitement = phase;
            try {
                if (phase == Phase.EnCours) { Traitement.DebutDeSerie(); }
                if (phase == Phase.Terminee) { Traitement.FinDeSerie(nbLightsFaits > 0 ? nbLightsFaits : PhotosFaites); }
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        /// <summary>Appelé toutes les deux secondes (voir TicMinuteur).</summary>
        private void SurveillerTraitement() {
            try {
                Traitement?.Surveiller();
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        // ---- Ce que le traitement nous demande ----

        /// <summary>
        /// Le dossier de LA NUIT. Si N.I.N.A. nous a dit où il a écrit les
        /// photos, c'est le vrai (…\LIGHT : on remonte d'un cran). Sinon on le
        /// devine d'après le motif habituel ($$DATEMINUS12$$ : une nuit qui
        /// passe minuit garde la date de la veille).
        /// </summary>
        public string DossierNuit {
            get {
                if (!string.IsNullOrEmpty(dossierReel)) {
                    bool rangeParType = string.Equals(Path.GetFileName(dossierReel), "LIGHT", StringComparison.OrdinalIgnoreCase);
                    return rangeParType ? (Path.GetDirectoryName(dossierReel) ?? dossierReel) : dossierReel;
                }
                var soir = serieDebut == default ? DateTime.Now : serieDebut;
                return Path.Combine(profileService.ActiveProfile.ImageFileSettings.FilePath ?? "", soir.AddHours(-12).ToString("yyyy-MM-dd"));
            }
        }

        string IHoteTraitement.Cible => nomCibleEnCours;

        string IHoteTraitement.Occupation {
            get {
                if (phase == Phase.EnCours) { return Langue.T("Une série de photos est en cours : votre image se fabriquera après, quand la caméra aura fini."); }
                if (phase == Phase.AttenteDarks || phase == Phase.AttenteFlats) {
                    return Langue.T("La série n'est pas tout à fait finie : faites les dernières photos proposées (ou passez-les), puis revenez ici.");
                }
                if (cameraMediator.GetInfo()?.IsExposing == true || sequenceMediator.IsAdvancedSequenceRunning()) {
                    return Langue.T("La caméra ou la monture travaille encore : réessayez quand elle aura fini.");
                }
                return "";
            }
        }

        public bool TraitementAutomatique {
            get => reglages.GetValueBoolean(nameof(TraitementAutomatique), false);
            set { reglages.SetValueBoolean(nameof(TraitementAutomatique), value); RaisePropertyChanged(); }
        }

        public string CheminSiril {
            get => reglages.GetValueString(nameof(CheminSiril), "");
            set => reglages.SetValueString(nameof(CheminSiril), value ?? "");
        }

        void IHoteTraitement.Prevenir(string message, bool reussi) {
            if (reussi) { Notification.ShowSuccess(message); } else { Notification.ShowWarning(message); }
        }
    }
}
