using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Model;
using NINA.Image.ImageAnalysis;
using NINA.WPF.Base.ViewModel;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // La nuit sans surveillance, branchée sur la série :
    //
    //  1. la cible sort de la fenêtre de ciel -> la photo en cours se finit,
    //     puis fin normale (darks, réchauffage, parking) ;
    //  2. les étoiles disparaissent -> alerte, et pause si c'est demandé.
    //
    // Les décisions elles-mêmes sont dans SecuriteNuit.cs (testées à part).
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        /// <summary>Finir la série quand la cible quitte la fenêtre de ciel.
        /// Oui par défaut, mais sans effet tant que la fenêtre n'est pas
        /// activée : au-delà, on photographierait un mur.</summary>
        public bool ArretFenetreActif {
            get => reglages.GetValueBoolean(nameof(ArretFenetreActif), true);
            set { reglages.SetValueBoolean(nameof(ArretFenetreActif), value); RaisePropertyChanged(); OublierConfirmation(); }
        }

        /// <summary>Mettre la série en pause quand les étoiles disparaissent
        /// (non par défaut ; l'alerte, elle, part toujours).</summary>
        public bool PauseCielActive {
            get => reglages.GetValueBoolean(nameof(PauseCielActive), false);
            set { reglages.SetValueBoolean(nameof(PauseCielActive), value); RaisePropertyChanged(); }
        }

        /// <summary>Durée maximale d'une pause, en minutes (défaut 60).</summary>
        public string PauseCielMaxTexte {
            get => reglages.GetValueString(nameof(PauseCielMaxTexte), "60");
            set { reglages.SetValueString(nameof(PauseCielMaxTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Ce que la surveillance a décidé, en clair (vide = rien).</summary>
        public string MessageSecurite { get; private set; } = "";

        private void DireSecurite(string message) {
            if (MessageSecurite == message) { return; }
            MessageSecurite = message;
            RaisePropertyChanged(nameof(MessageSecurite));
        }

        private VeilleEtoiles veilleEtoiles = new VeilleEtoiles();
        private volatile bool pauseCielDemandee;
        private DateTime pauseCielDepuis;      // default = pas en pause (heure universelle)
        private string causeCielPerdu = "";
        private double pauseCielMaxMinutes = 60;
        // Comment on patiente pendant une pause (les tests y mettent une
        // montre rapide)
        private Func<TimeSpan, CancellationToken, Task> patienter = Task.Delay;

        // Pourquoi la surveillance a mis fin à la série (vide = elle n'a rien fait)
        private volatile string raisonSecurite = "";
        private bool cibleVueDansFenetre;      // on n'arrête que si elle y était
        private bool arretParFenetre;          // c'est elle qui a mis fin à la série
        private bool fenetreIgnoree;           // l'utilisateur a rajouté des photos après l'arrêt
        private volatile bool finApresPhoto;   // « Finir après celle-ci » : plus rien à attendre
        private DateTime fenetreVerifieeLe;

        /// <summary>Au départ d'une série : photos, flats ou darks.</summary>
        private void ReinitialiserSecurite() {
            veilleEtoiles = new VeilleEtoiles();
            pauseCielDemandee = false;
            pauseCielDepuis = default;
            pauseCielMaxMinutes = Math.Max(2, Calculs.Nombre(PauseCielMaxTexte, 60));
            raisonSecurite = "";
            cibleVueDansFenetre = false;
            arretParFenetre = false;
            fenetreIgnoree = false;
            finApresPhoto = false;
            fenetreVerifieeLe = default;
            DireSecurite("");
        }

        /// <summary>La photo en cours se termine, puis fin normale. Le nombre
        /// demandé reste affiché : la série est écourtée, pas « complète ».</summary>
        private void FinirParSecurite(string raison) {
            if (phase != Phase.EnCours || CalibrationEnCours || boucle == null || raisonSecurite != "") { return; }
            if (PhotosFaites + 1 >= nbPhotosTotal) { return; } // c'est déjà la dernière
            raisonSecurite = raison;
            boucle.Iterations = PhotosFaites + 1 + toursRates;
            Logger.Info("Mode Débutant : série écourtée par la surveillance — " + raison);
            DireSecurite(Langue.T("🌙 Dernière photo : ") + raison + ".");
        }

        // ------------------------------------------------------------------
        // 1. La fenêtre de ciel
        // ------------------------------------------------------------------

        /// <summary>Appelé par le tic de 2 secondes ; ne calcule que toutes
        /// les 20 secondes.</summary>
        private void SurveillerFenetre() {
            if (CalibrationEnCours || !ArretFenetreActif || fenetreIgnoree || raisonSecurite != "" || CibleChoisie?.Coordonnees == null) { return; }
            if ((DateTime.UtcNow - fenetreVerifieeLe).TotalSeconds < 20) { return; }
            fenetreVerifieeLe = DateTime.UtcNow;

            var fenetre = LireFenetre();
            if (!fenetre.Active || fenetre.HauteurMax <= fenetre.HauteurMin) { return; }
            var position = profileService.ActiveProfile.AstrometrySettings;
            if (Math.Abs(position.Latitude) < 0.001 && Math.Abs(position.Longitude) < 0.001) { return; }

            // Où est-elle en ce moment ? (avec de longues poses, elle peut être
            // encore dedans et ne plus y être à la fin de la première photo)
            var cible = CibleChoisie.Coordonnees;
            Calculs.HauteurAzimut(cible.RADegrees, cible.Dec,
                AstroUtil.GetLocalSiderealTime(DateTime.Now, position.Longitude), position.Latitude, out double hauteur, out double azimut);
            if (fenetre.Contient(azimut, hauteur)) { cibleVueDansFenetre = true; }

            // Et où sera-t-elle à la fin d'une pose ? Celle qui suivrait
            // finirait derrière le mur
            Calculs.HauteurAzimut(cible.RADegrees, cible.Dec,
                AstroUtil.GetLocalSiderealTime(DateTime.Now.AddSeconds(poseSecondesEnCours), position.Longitude), position.Latitude,
                out hauteur, out azimut);

            // N.I.N.A. répond « pas un nombre » quand sa base de données est
            // occupée : on ne sait rien, donc on n'arrête rien (nouvel essai
            // dans 20 secondes)
            if (double.IsNaN(hauteur) || double.IsNaN(azimut)) { return; }

            if (fenetre.Contient(azimut, hauteur)) { cibleVueDansFenetre = true; return; }
            // Déjà dehors au lancement : l'avertissement du bouton GO l'a dit
            // et l'utilisateur a confirmé, on respecte son choix
            if (!cibleVueDansFenetre) { return; }

            FinirParSecurite(Langue.T("la cible sort de votre fenêtre de ciel (direction ") + NomDirection(azimut)
                + Langue.T(", hauteur ") + hauteur.ToString("0") + "°)");
            arretParFenetre = raisonSecurite != "";
        }

        /// <summary>
        /// La série s'arrêtera-t-elle d'elle-même AVANT la fin prévue ? Rend
        /// dans combien de minutes et pourquoi (null = non). Sans ça, l'écran promettait une
        /// fin à 22h alors que la cible quittait la fenêtre à 21h30.
        /// </summary>
        private int? ArretAvant(double minutesPrevues, out string raison) {
            raison = "";
            if (CalibrationEnCours || phase != Phase.EnCours || raisonSecurite != "" || CibleChoisie == null) { return null; }
            try {
                var position = profileService.ActiveProfile.AstrometrySettings;
                if (Math.Abs(position.Latitude) < 0.001 && Math.Abs(position.Longitude) < 0.001) { return null; }
                var maintenant = DateTime.Now;
                var cible = CibleChoisie.Coordonnees;
                PositionMaintenant(cible, out double hauteur, out double azimut);
                int? Sortie(Func<double, double, bool> dedans) => !dedans(azimut, hauteur) ? null
                    : Calculs.MinutesAvantSortie(cible.RADegrees, cible.Dec, AstroUtil.GetLocalSiderealTime(maintenant, position.Longitude),
                        position.Latitude, minutesPrevues, dedans);

                int? minutes = null;
                var fenetre = LireFenetre();
                if (ArretFenetreActif && !fenetreIgnoree && fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin) {
                    minutes = Sortie(fenetre.Contient);
                    raison = Langue.T("quand la cible sortira de votre fenêtre");
                }
                if (ArretBasActif) {
                    double mini = Calculs.Nombre(AltitudeMiniTexte, 30);
                    int? avantTropBas = Sortie((_, h) => h >= mini);
                    if (avantTropBas != null && (minutes == null || avantTropBas < minutes)) {
                        minutes = avantTropBas;
                        raison = Langue.T("quand la cible passera sous ") + mini.ToString("0") + "°";
                    }
                }
                return minutes;
            } catch (Exception ex) {
                ErreurIgnoree.Noter("calculer l'heure d'arrêt de la série", ex);
                return null;
            }
        }

        // ------------------------------------------------------------------
        // 2. Les étoiles
        // ------------------------------------------------------------------

        /// <summary>Appelé après l'analyse de chaque photo de la série.</summary>
        private void SuivreLeCiel(int etoiles) {
            if (CalibrationEnCours || phase != Phase.EnCours || raisonSecurite != "") { return; }
            if (veilleEtoiles.NoterDepart(etoiles)) {
                string causes = Langue.T("aucune étoile depuis le début de la série. Le capuchon est-il retiré ? Y a-t-il des nuages ? La mise au point est-elle faite ?");
                DireSecurite("⚠ " + char.ToUpper(causes[0]) + causes.Substring(1));
                EnvoyerAlerte(Langue.T("Photos noires"), "⚠ " + PhotosFaites + Langue.T(" photos prises : ") + causes, true);
            }
            if (veilleEtoiles.RienDepuisLeDebut) { return; } // le message reste, tant que rien n'apparaît
            if (!veilleEtoiles.Noter(etoiles)) {
                if (!veilleEtoiles.Perdu && !pauseCielDemandee) {
                    // (une pause interrompue par le retournement, et le ciel
                    // est redevenu bon entre-temps)
                    if (pauseCielDepuis != default) { AnnoncerReprise(); }
                    DireSecurite("");
                }
                return;
            }

            causeCielPerdu = veilleEtoiles.BaisseProgressive
                ? Langue.T("les étoiles ont baissé peu à peu puis disparu : sans doute de la buée sur l'objectif")
                : Langue.T("les étoiles ont disparu d'un coup : sans doute des nuages");
            // La pause se prend juste avant la photo suivante, et c'est là qu'on
            // l'annonce : s'il n'y a plus de photo à prendre, il n'y a rien à
            // mettre en pause
            if (PauseCielActive) { pauseCielDemandee = true; return; }

            DireSecurite("⚠ " + char.ToUpper(causeCielPerdu[0]) + causeCielPerdu.Substring(1) + Langue.T(". La série continue."));
            EnvoyerAlerte(Langue.T("Plus d'etoiles"), "⚠ " + VeilleEtoiles.PhotosAvantAlerte
                + Langue.T(" photos de suite presque sans étoiles : ") + causeCielPerdu + ". " + Langue.T("La série continue."), true);
        }

        /// <summary>La pause commence pour de bon (ou continue, après avoir
        /// laissé passer le retournement : dans ce cas, pas de 2e alerte).</summary>
        private void AnnoncerPause() {
            DireSecurite(Langue.T("⏸ Série en pause : ") + causeCielPerdu + ".");
            if (pauseCielDepuis != default) { return; }
            pauseCielDepuis = DateTime.UtcNow;
            EnvoyerAlerte(Langue.T("Serie en pause"), "⏸ " + VeilleEtoiles.PhotosAvantAlerte
                + Langue.T(" photos de suite presque sans étoiles : ") + causeCielPerdu + ". "
                + Langue.T("La série attend et reprendra seule (au plus ") + pauseCielMaxMinutes.ToString("0") + Langue.T(" min)."), true);
        }

        private void AnnoncerReprise() {
            int minutes = (int)Math.Round((DateTime.UtcNow - pauseCielDepuis).TotalMinutes);
            pauseCielDepuis = default;
            DireSecurite("");
            ReveillerMateriel();
            EnvoyerAlerte(Langue.T("Serie repartie"),
                Langue.T("✅ Les étoiles sont revenues après ") + minutes + Langue.T(" min : la série a repris (") + PhotosFaites + "/" + nbPhotosTotal + ").");
        }

        /// <summary>Exécuté dans la séquence, juste avant la photo suivante.</summary>
        private async Task AttendreLeCiel(IProgress<ApplicationStatus> avancement, CancellationToken jeton) {
            var veille = veilleEtoiles;
            var fin = FinDAttente.Interrompue;
            var debutAttente = DateTime.UtcNow;
            AnnoncerPause();
            try {
                await SuspendreGuidagePendantLaPause(jeton); // (rien à faire sans guidage)
                fin = await AttenteDuCiel.Attendre(veille, TimeSpan.FromMinutes(2),
                    () => pauseCielDepuis.AddMinutes(pauseCielMaxMinutes) - DateTime.UtcNow,
                    j => EssayerLeCiel(avancement, j),
                    () => {
                        derniereActivite = DateTime.UtcNow; // une attente voulue n'est pas un blocage
                        return raisonSecurite != "" || finApresPhoto || !PauseCielActive || RetournementImminent();
                    }, jeton, patienter);
            } finally {
                veille.Repartir(fin == FinDAttente.CielRevenu);
                pauseCielDemandee = false;
                derniereActivite = DateTime.UtcNow;
                pauseDepuisDernierTour += (DateTime.UtcNow - debutAttente).TotalSeconds;
            }

            if (fin == FinDAttente.CielRevenu) {
                AnnoncerReprise();
                return;
            }
            if (raisonSecurite == "") { DireSecurite(""); } // la pause est finie, on ne l'affiche plus
            if (fin == FinDAttente.TropLong) {
                MettreMaterielAuRepos();
                FinirParSecurite(Langue.T("les étoiles ne sont pas revenues après ") + pauseCielMaxMinutes.ToString("0") + Langue.T(" min d'attente"));
            } else if (raisonSecurite != "") {
                MettreMaterielAuRepos(); // plus qu'une photo, et toujours pas d'étoiles
            }
        }

        /// <summary>Le retournement au méridien est l'affaire de N.I.N.A., qui
        /// ne peut pas le faire pendant notre attente : on lui rend la main
        /// quelques minutes avant.</summary>
        private bool RetournementImminent() {
            if (!FlipActif) { return false; }
            var monture = telescopeMediator.GetInfo();
            return monture.Connected && monture.TrackingEnabled
                && monture.TimeToMeridianFlip * 60 <= Math.Max(5, 2 * poseSecondesEnCours / 60);
        }

        /// <summary>Une photo d'essai, réglée comme les autres mais jamais
        /// enregistrée : elle ne sert qu'à compter les étoiles.</summary>
        private Task<int?> CompterEtoilesDEssai(IProgress<ApplicationStatus> avancement, CancellationToken jeton) =>
            CompterEtoilesDEssai(poseSecondesEnCours, binningEnCours, gainEnCours, offsetEnCours, avancement, jeton);

        private async Task<int?> CompterEtoilesDEssai(double pose, short binning, int gain, int offset,
            IProgress<ApplicationStatus> avancement, CancellationToken jeton) {
            try {
                var rendu = await PrendrePhotoDEssai(pose, binning, gain, offset, avancement, jeton);
                if (rendu == null) { return null; }
                return (await AideImage.CompterEtoiles(rendu, jeton))?.DetectedStars;
            } catch (OperationCanceledException) {
                throw;
            } catch (Exception ex) {
                Logger.Warning("Mode Débutant : photo d'essai impossible — " + ex.Message);
                return null;
            }
        }

        private Task<NINA.Image.Interfaces.IRenderedImage> PrendrePhotoDEssai(double pose, short binning, int gain, int offset,
            IProgress<ApplicationStatus> avancement, CancellationToken jeton) {
            var essai = new CaptureSequence {
                ExposureTime = pose,
                Binning = new NINA.Core.Model.Equipment.BinningMode(binning, binning),
                Gain = gain,
                Offset = offset,
                ImageType = CaptureSequence.ImageTypes.SNAPSHOT,
                ProgressExposureCount = 0,
                TotalExposureCount = 1
            };
            // Étoiles comptées par N.I.N.A., comme pour les photos de la
            // série : avec un autre réglage de sensibilité, on en trouverait
            // moins et le ciel ne « reviendrait » jamais
            return imagingMediator.CaptureAndPrepareImage(essai, new PrepareImageParameters(true, true), jeton, avancement);
        }
    }
}
