using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.WPF.Base.Interfaces.Mediator;
using System;
using System.ComponentModel;
using System.Windows.Input;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // La surveillance de la série en cours : ce qui permet de partir dormir.
    //
    //  1. Le VRAI compteur de photos. La boucle « répéter N fois » de
    //     N.I.N.A. avance à chaque TOUR, que la pose ait réussi ou non :
    //     caméra débranchée, chaque tour échoue en une fraction de seconde,
    //     la boucle « compte » les 200 photos restantes en un clin d'œil et
    //     le panneau annonçait « ✅ Série terminée ! ». On compte donc les
    //     poses réellement faites (TakeExposure.ExposureCount, qui n'avance
    //     qu'après une capture), et trois échecs de suite arrêtent la série.
    //
    //  2. Le chien de garde : plus aucun signe de vie (photo, centrage,
    //     fichier enregistré) depuis trop longtemps = alerte, une fois.
    //
    //  3. Le vrai dossier des photos, tel que N.I.N.A. l'a écrit.
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        // L'instruction « prendre une photo » de la série en cours
        private TakeExposure priseEnCours;

        private int dernierTourVu;       // dernier tour de boucle traité
        private int photosAuDernierTour; // photos réelles à ce moment-là
        private int toursRates;          // tours de boucle sans photo (cumul)
        private int echecsConsecutifs;   // tours ratés D'AFFILÉE
        private bool echecsPhotos;       // la série a été écourtée pour ça

        // Rythme réel de la série, pour un « il reste environ… » honnête
        private DateTime cadenceRepereLe;
        private int cadenceReperePhotos;
        private double cadenceSecondes;  // 0 = pas encore mesuré

        // Chien de garde
        private DateTime derniereActivite;
        private bool blocageSignale;

        /// <summary>Message orange « plus de nouvelles depuis X minutes »
        /// (vide = tout va bien).</summary>
        public string AlerteBlocage { get; private set; } = "";

        /// <summary>Remet les compteurs à zéro au départ d'une série (photos
        /// ou darks).</summary>
        private void ReinitialiserSurveillance() {
            dernierTourVu = 0;
            photosAuDernierTour = 0;
            toursRates = 0;
            echecsConsecutifs = 0;
            echecsPhotos = false;
            cadenceRepereLe = default;
            cadenceReperePhotos = 0;
            cadenceSecondes = 0;
            derniereActivite = DateTime.UtcNow;
            blocageSignale = false;
            AlerteBlocage = "";
            arretEnCours = false;
            ReinitialiserFichiers();
        }

        /// <summary>
        /// Appelé par N.I.N.A. à chaque tour de la boucle « répéter N fois ».
        /// (Fil de la séquence, pas celui de l'interface : on ne touche qu'à
        /// des valeurs simples.)
        /// </summary>
        private void QuandProgression(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(LoopCondition.CompletedIterations)) { return; }
            var boucleActuelle = boucle;
            var prise = priseEnCours;
            if (boucleActuelle == null || phase != Phase.EnCours) { return; }

            try {
                int tours = boucleActuelle.CompletedIterations;
                // Remise à zéro par N.I.N.A., ou notification en double : rien à compter
                if (tours <= dernierTourVu) { dernierTourVu = tours; return; }
                dernierTourVu = tours;

                int reelles = prise != null ? prise.ExposureCount : tours;
                bool tourReussi = reelles > photosAuDernierTour;
                photosAuDernierTour = reelles;
                derniereActivite = DateTime.UtcNow;

                if (tourReussi) {
                    echecsConsecutifs = 0;
                    // Le rythme se mesure à partir de la 1re photo terminée
                    // (le centrage de départ ne doit pas le fausser)
                    if (cadenceRepereLe == default) {
                        cadenceRepereLe = DateTime.UtcNow;
                        cadenceReperePhotos = reelles;
                    } else if (reelles > cadenceReperePhotos) {
                        cadenceSecondes = (DateTime.UtcNow - cadenceRepereLe).TotalSeconds / (reelles - cadenceReperePhotos);
                    }
                } else {
                    toursRates++;
                    echecsConsecutifs++;
                    if (echecsConsecutifs >= 3 && !echecsPhotos) {
                        // Trois poses ratées d'affilée : la caméra ne répond
                        // plus. On écourte la boucle — elle s'arrête d'elle-même
                        // au prochain test, et N.I.N.A. enchaîne sur les
                        // instructions de fin (parquer la monture…).
                        echecsPhotos = true;
                        boucleActuelle.Iterations = tours;
                        Logger.Warning("Mode Débutant : 3 poses de suite ont échoué, série écourtée à " + reelles + " photo(s) réelle(s).");
                        EnvoyerAlerte(Langue.T("Serie interrompue - camera muette"),
                            Langue.T("❌ Trois poses de suite ont échoué : caméra déconnectée (câble USB ? alimentation ?) ou refus de la caméra. ")
                            + Langue.T("La série s'arrête avec ") + reelles + " " + (flatsEnCours ? "flat(s)" : darksEnCours ? Langue.T("dark(s)") : Langue.T("photo(s)")) + Langue.T(" réellement pris."), true);
                    } else if (!echecsPhotos && raisonSecurite == "") {
                        // Un raté isolé (téléchargement perdu…) : un tour de
                        // plus, pour avoir quand même le nombre de photos demandé
                        boucleActuelle.Iterations = nbPhotosTotal + toursRates;
                    }
                }

                PhotosFaites = reelles;
                RaisePropertyChanged(nameof(PhotosFaites));
                RaisePropertyChanged(nameof(ProgressionTexte));
                RaisePropertyChanged(nameof(TempsRestantTexte));
            } catch (Exception ex) {
                // Le suivi de l'avancement ne doit jamais gêner la séquence
                Logger.Error(ex);
            }
        }

        // ------------------------------------------------------------------
        // Le chien de garde
        // ------------------------------------------------------------------

        /// <summary>Parcage ou réchauffement commencés : plus aucune photo à attendre.</summary>
        private bool FinCommencee =>
            (finMonture != null && finMonture.Status != SequenceEntityStatus.CREATED)
            || (finRechauffe != null && finRechauffe.Status != SequenceEntityStatus.CREATED);

        /// <summary>
        /// Appelé toutes les 2 secondes pendant une série. Sans nouvelle
        /// depuis trop longtemps : message à l'écran + alerte téléphone, UNE
        /// fois. Dès que la série redonne signe de vie, on le dit aussi.
        /// Le seuil est large (15 min, ou 4 poses + 5 min si les poses sont
        /// longues) : un retournement au méridien ou un recentrage difficile
        /// ne doit pas sonner pour rien.
        /// </summary>
        private void SurveillerBlocage() {
            if (derniereActivite == default || arretEnCours || FinCommencee) { return; }
            double seuilMinutes = Math.Max(15.0, (4 * poseSecondesEnCours + 300) / 60.0);
            double silence = (DateTime.UtcNow - derniereActivite).TotalMinutes;

            if (silence >= seuilMinutes) {
                if (blocageSignale) { return; }
                blocageSignale = true;
                AlerteBlocage = Langue.T("⚠ Aucune nouvelle photo depuis ") + silence.ToString("0") + Langue.T(" minutes. ")
                    + Langue.T("N.I.N.A. attend peut-être quelque chose : retournement au méridien (normal, patience), ")
                    + Langue.T("centrage qui n'aboutit pas (nuages ?), fenêtre de N.I.N.A. en attente d'une réponse, caméra figée. ")
                    + Langue.T("Regardez « Voir le détail dans le séquenceur avancé ».");
                RaisePropertyChanged(nameof(AlerteBlocage));
                EnvoyerAlerte(Langue.T("Serie bloquee ?"),
                    Langue.T("⚠ Aucune nouvelle photo depuis ") + silence.ToString("0") + Langue.T(" min (") + PhotosFaites + "/" + nbPhotosTotal
                    + Langue.T("). Retournement au méridien en cours ? centrage impossible (nuages) ? caméra figée ? À vérifier."), true);
            } else if (blocageSignale) {
                blocageSignale = false;
                AlerteBlocage = "";
                RaisePropertyChanged(nameof(AlerteBlocage));
                EnvoyerAlerte(Langue.T("Serie repartie"),
                    Langue.T("✅ La série a repris (") + PhotosFaites + "/" + nbPhotosTotal + ").");
            }
        }

        // ------------------------------------------------------------------
        // Le vrai dossier des photos
        // ------------------------------------------------------------------

        // Dossier où N.I.N.A. a réellement écrit la dernière PHOTO (LIGHT)
        // de notre série — vide tant qu'aucun fichier n'est sorti
        private string dossierReel = "";

        /// <summary>
        /// Appelé par N.I.N.A. après l'écriture de chaque fichier. On ne
        /// retient que NOS photos (reconnues au titre de la séquence).
        /// </summary>
        private void QuandImageEnregistree(object sender, ImageSavedEventArgs e) {
            try {
                var titre = e?.MetaData?.Sequence?.Title;
                if (titre != TitreSequencePhotos && titre != TitreSequenceDarks && titre != TitreSequenceFlats) { return; }
                derniereActivite = DateTime.UtcNow;
                NoterFichierEcrit();
                if (titre == TitreSequenceFlats) { ControlerFlat(e); }

                if (titre != TitreSequencePhotos) { return; } // le dossier affiché est celui des photos
                var chemin = e.PathToImage?.LocalPath;
                if (string.IsNullOrEmpty(chemin)) { return; }
                var dossier = System.IO.Path.GetDirectoryName(chemin);
                if (!string.IsNullOrEmpty(dossier) && dossier != dossierReel) {
                    dossierReel = dossier;
                    RaisePropertyChanged(nameof(DossierImagesTexte));
                }
            } catch (Exception ex) {
                // Simple confort d'affichage : jamais bloquant
                ErreurIgnoree.Noter("retenir le dossier des photos", ex);
            }
        }

        /// <summary>Le dossier à ouvrir : le vrai s'il est connu, sinon le
        /// dossier d'images réglé dans N.I.N.A.</summary>
        private string DossierImages {
            get {
                if (!string.IsNullOrEmpty(dossierReel)) { return dossierReel; }
                try { return profileService.ActiveProfile.ImageFileSettings.FilePath ?? ""; } catch { return ""; }
            }
        }

        public string DossierImagesTexte {
            get {
                var dossier = DossierImages;
                return string.IsNullOrWhiteSpace(dossier) ? "" : Langue.T("Vos fichiers sont dans : ") + dossier;
            }
        }

        public ICommand OuvrirDossierCommand { get; }

        private void OuvrirDossier() {
            var dossier = DossierImages;
            if (string.IsNullOrWhiteSpace(dossier) || !System.IO.Directory.Exists(dossier)) { return; }
            try {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dossier) { UseShellExecute = true });
            } catch (Exception ex) { ErreurIgnoree.Noter("ouvrir le dossier des photos", ex); }
        }
    }
}
