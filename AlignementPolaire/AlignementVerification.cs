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

    /// <summary>La vérification générale avant la séance.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Vérification générale : « est-ce que je peux lancer ma séance ? »
        // ------------------------------------------------------------------

        public ICommand VerificationGeneraleCommand { get; }

        public ObservableCollection<Controle> Controles { get; } = new ObservableCollection<Controle>();

        public bool VerificationEnCours { get; private set; }
        public bool VerificationPasEnCours => !VerificationEnCours;
        public string VerificationEtape { get; private set; } = "";
        public string VerificationBilan { get; private set; } = "";
        public bool VerificationBilanVisible { get; private set; }
        public Brush CouleurVerification { get; private set; } = BrosseGris;

        /// <summary>
        /// Le verrou : tant qu'un contrôle est bloquant, on ne passe pas à la
        /// suite. Les simples points d'attention, eux, ne bloquent pas —
        /// sinon le bouton ne se déverrouillerait jamais (il y a presque
        /// toujours un détail à signaler).
        /// </summary>
        public bool PretPourSequenceur { get; private set; }

        public string TexteBoutonSequenceur { get; private set; } = Langue.T("▶  PASSER AU SÉQUENCEUR");
        public string MessageSequenceur { get; private set; } = "";
        public ICommand AllerSequenceurCommand { get; }

        private void AllerSequenceur() {
            if (!PretPourSequenceur) { return; }
            MessageSequenceur = Langue.T("C'est parti. Ouvrez le panneau « Séquenceur » (Mode Débutant) ")
                + Langue.T("dans l'onglet Acquisition, choisissez votre cible et lancez la série.");
            NotifierToutChange();
        }

        /// <summary>
        /// Passe en revue tout ce qui doit être vrai avant de lancer une série,
        /// et le dit en clair. L'idée est de découvrir les problèmes ici, au
        /// chaud et en une minute, plutôt qu'à 23 h après une heure de montage.
        /// </summary>
        private async Task LancerVerificationGenerale() {
            if (VerificationEnCours || TestChargeEnCours) { return; }
            string refus = RefusDeTester();
            if (refus != "") {
                VerificationBilan = refus;
                CouleurVerification = BrosseOrange;
                VerificationBilanVisible = true;
                NotifierToutChange();
                return;
            }

            VerificationEnCours = true;
            VerificationBilanVisible = false;
            PretPourSequenceur = false;
            MessageSequenceur = "";
            Controles.Clear();
            NotifierToutChange();

            void Ajouter(string nom, NiveauControle niveau, string detail) {
                Controles.Add(new Controle(nom, niveau, detail));
                NotifierToutChange();
            }

            arretTestCharge = new CancellationTokenSource();
            try {
                var monture = telescopeMediator.GetInfo();
                var camera = cameraMediator.GetInfo();

                // ---- 1. La monture ----------------------------------------
                VerificationEtape = Langue.T("Monture…"); NotifierToutChange();
                if (!monture.Connected) {
                    Ajouter(Langue.T("Monture"), NiveauControle.Probleme,
                        Langue.T("Non connectée. Onglet Équipement > Monture."));
                } else if (monture.AtPark) {
                    Ajouter(Langue.T("Monture"), NiveauControle.Probleme,
                        Langue.T("Connectée mais PARQUÉE — le suivi ne peut pas s'activer. Cliquez sur Unpark."));
                } else {
                    Ajouter(Langue.T("Monture"), NiveauControle.Ok, Langue.T("Connectée et déparquée."));
                }

                // ---- 2. La caméra -----------------------------------------
                VerificationEtape = Langue.T("Caméra…"); NotifierToutChange();
                if (!camera.Connected) {
                    Ajouter(Langue.T("Caméra"), NiveauControle.Probleme,
                        Langue.T("Non connectée. Onglet Équipement > Caméra."));
                } else {
                    Ajouter(Langue.T("Caméra"), NiveauControle.Ok, camera.Name);
                }

                // ---- 3. Le refroidissement --------------------------------
                // On ne réclame PAS que la consigne soit atteinte : la descente
                // prend plusieurs minutes et ce n'est pas bloquant. Ce qui
                // compte, c'est que le refroidissement soit en marche.
                if (camera.Connected && camera.CanSetTemperature) {
                    string ou = camera.Temperature.ToString("0.0", CultureInfo.InvariantCulture) + " °C"
                        + Langue.T(" (objectif ") + camera.TemperatureSetPoint.ToString("0", CultureInfo.InvariantCulture) + " °C)";
                    if (camera.CoolerOn) {
                        Ajouter(Langue.T("Refroidissement"), NiveauControle.Ok, Langue.T("En marche — ") + ou);
                    } else {
                        Ajouter(Langue.T("Refroidissement"), NiveauControle.Attention, Langue.T("Éteint — ") + ou);
                    }
                }

                // ---- 4. Le lieu -------------------------------------------
                double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
                double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
                if (Math.Abs(lat) < 0.01 && Math.Abs(lon) < 0.01) {
                    Ajouter(Langue.T("Lieu d'observation"), NiveauControle.Probleme,
                        Langue.T("Latitude et longitude à zéro : la monture pointera n'importe où."));
                } else {
                    Ajouter(Langue.T("Lieu d'observation"), NiveauControle.Ok,
                        lat.ToString("0.00", CultureInfo.InvariantCulture) + " / "
                        + lon.ToString("0.00", CultureInfo.InvariantCulture));
                }

                // ---- 5. L'optique -----------------------------------------
                double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
                double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;
                if (double.IsNaN(focale) || focale <= 0 || double.IsNaN(pixel) || pixel <= 0) {
                    Ajouter(Langue.T("Optique"), NiveauControle.Probleme,
                        Langue.T("Focale ou taille de pixel manquante : le plate solve ne peut pas fonctionner."));
                } else {
                    double echelle = 206.265 * pixel / focale;
                    Ajouter(Langue.T("Optique"), NiveauControle.Ok,
                        focale.ToString("0", CultureInfo.InvariantCulture) + Langue.T(" mm · ")
                        + pixel.ToString("0.00", CultureInfo.InvariantCulture) + " µm · "
                        + echelle.ToString("0.00", CultureInfo.InvariantCulture) + Langue.T("″/pixel"));
                }

                // ---- 6. ASTAP ---------------------------------------------
                string astap = profileService.ActiveProfile.PlateSolveSettings.ASTAPLocation;
                if (string.IsNullOrWhiteSpace(astap) || !File.Exists(astap)) {
                    // Un autre solveur est peut-être réglé dans N.I.N.A. :
                    // l'absence d'ASTAP n'empêche alors rien
                    bool choisi = profileService.ActiveProfile.PlateSolveSettings.PlateSolverType == NINA.Core.Enum.PlateSolverEnum.ASTAP;
                    Ajouter("ASTAP", choisi ? NiveauControle.Probleme : NiveauControle.Attention,
                        choisi ? Langue.T("Introuvable. Options > Plate Solving > chemin de astap.exe.")
                               : Langue.T("Absent, mais N.I.N.A. est réglé sur un autre solveur : c'est lui qui servira."));
                } else {
                    Ajouter("ASTAP", NiveauControle.Ok, Path.GetFileName(astap) + Langue.T(" trouvé."));
                }

                // ---- 7. L'espace disque -----------------------------------
                try {
                    string dossier = profileService.ActiveProfile.ImageFileSettings.FilePath;
                    if (!string.IsNullOrWhiteSpace(dossier)) {
                        var disque = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dossier)));
                        double go = disque.AvailableFreeSpace / 1073741824.0;
                        Ajouter(Langue.T("Espace disque"),
                            go < 5 ? NiveauControle.Probleme : go < 20 ? NiveauControle.Attention : NiveauControle.Ok,
                            go.ToString("0", CultureInfo.InvariantCulture) + Langue.T(" Go libres dans ") + dossier);
                    }
                } catch (Exception ex) { /* chemin exotique : on n'en fait pas un drame */ ErreurIgnoree.Noter("lire l'espace disque pendant la vérification", ex); }

                // ---- 8. Le suivi (mesuré) ---------------------------------
                if (monture.Connected && !monture.AtPark) {
                    VerificationEtape = Langue.T("Mesure du suivi (20 s)…"); NotifierToutChange();
                    var test = new TestCharge(telescopeMediator);
                    var mesure = await test.Lancer(TestCharge.VerificationSuivi(), e => { }, arretTestCharge.Token);
                    arretTestCharge.Token.ThrowIfCancellationRequested(); // coupée : 0 n'est pas une mesure
                    double dsec = mesure.DeriveReposDegParSec * 3600;
                    if (!mesure.DeriveFiable) {
                        Ajouter(Langue.T("Suivi sidéral"), NiveauControle.Attention,
                            Langue.T("Non mesuré : la liaison avec la monture a décroché. Relancez la vérification."));
                    } else if (dsec < 3.0) {
                        Ajouter(Langue.T("Suivi sidéral"), NiveauControle.Ok,
                            Langue.T("Actif — dérive ") + dsec.ToString("0.0", CultureInfo.InvariantCulture) + "″/s");
                    } else if (dsec > 10.0) {
                        Ajouter(Langue.T("Suivi sidéral"), NiveauControle.Probleme,
                            Langue.T("INACTIF — dérive ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                            + Langue.T("″/s, soit la vitesse du ciel. Vos étoiles seront des traits."));
                    } else {
                        Ajouter(Langue.T("Suivi sidéral"), NiveauControle.Attention,
                            Langue.T("Vitesse inhabituelle — ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                            + Langue.T("″/s. Mode lunaire ou solaire au lieu de sidéral ?"));
                    }
                }

                // ---- 9. La photo d'essai ----------------------------------
                // Une seule pose prouve d'un coup : la caméra répond, la mise au
                // point est bonne, et les étoiles sont des POINTS (donc le suivi
                // fonctionne réellement, pas seulement en théorie).
                double hfrEssai = double.NaN;
                if (camera.Connected) {
                    VerificationEtape = Langue.T("Photo d'essai…"); NotifierToutChange();
                    try {
                        double pose = VersDouble(PoseReglageTexte) is double pp && pp > 0 ? pp : 3.0;
                        var capture = new CaptureSequence(pose, CaptureSequence.ImageTypes.SNAPSHOT,
                            null, new NINA.Core.Model.Equipment.BinningMode(1, 1), 1);
                        var rendu = await imagingMediator.CaptureAndPrepareImage(capture,
                            new PrepareImageParameters(true, false), arretTestCharge.Token, null);

                        var analyse = await AideImage.CompterEtoiles(rendu);
                        int etoiles = analyse?.DetectedStars ?? 0;
                        double hfr = analyse?.HFR ?? double.NaN;

                        hfrEssai = hfr;

                        if (etoiles >= 20 && hfr > 0) {
                            Ajouter(Langue.T("Photo d'essai"), NiveauControle.Ok,
                                etoiles + Langue.T(" étoiles détectées — la caméra répond et les étoiles sont des points, ")
                                + Langue.T("donc le suivi fonctionne réellement."));
                        } else if (etoiles > 0) {
                            Ajouter(Langue.T("Photo d'essai"), NiveauControle.Attention,
                                Langue.T("Seulement ") + etoiles + Langue.T(" étoile(s) détectée(s). Mise au point à revoir, ")
                                + Langue.T("pose trop courte, ou ciel voilé."));
                        } else {
                            Ajouter(Langue.T("Photo d'essai"), NiveauControle.NonTeste,
                                Langue.T("Aucune étoile — normal en plein jour ou objectif bouché. ")
                                + Langue.T("À refaire sous le ciel pour que ce contrôle ait un sens."));
                        }
                    } catch (OperationCanceledException) {
                        throw;
                    } catch (Exception ex) {
                        Ajouter(Langue.T("Photo d'essai"), NiveauControle.Probleme, ex.Message);
                    }
                }

                // ---- 9 bis. La netteté --------------------------------------
                // Il n'existe pas de « bon HFR » universel : le plancher dépend
                // de la focale et de la taille des pixels. La seule référence
                // qui ait du sens est VOTRE meilleur HFR de la séance, trouvé
                // dans l'onglet Mise au point. On compare à ça.
                if (!double.IsNaN(hfrEssai) && hfrEssai > 0) {
                    string mesure = Langue.T("HFR ") + hfrEssai.ToString("0.00", CultureInfo.InvariantCulture);
                    if (!double.IsNaN(meilleurHfrReglage) && meilleurHfrReglage > 0) {
                        double ecart = (hfrEssai - meilleurHfrReglage) / meilleurHfrReglage * 100.0;
                        string reference = Langue.T(" (votre meilleur de la séance : ")
                            + meilleurHfrReglage.ToString("0.00", CultureInfo.InvariantCulture) + ")";
                        if (ecart <= 15) {
                            Ajouter(Langue.T("Netteté"), NiveauControle.Ok,
                                mesure + Langue.T(" — au niveau de votre meilleur") + reference);
                        } else if (ecart <= 35) {
                            Ajouter(Langue.T("Netteté"), NiveauControle.Attention,
                                mesure + Langue.T(", soit ") + ecart.ToString("0", CultureInfo.InvariantCulture)
                                + Langue.T(" % au-dessus") + reference
                                + Langue.T(". Dérive thermique : prévoyez un refocus."));
                        } else {
                            Ajouter(Langue.T("Netteté"), NiveauControle.Probleme,
                                mesure + Langue.T(", soit ") + ecart.ToString("0", CultureInfo.InvariantCulture)
                                + Langue.T(" % au-dessus") + reference
                                + Langue.T(". Refaites la mise au point avant de lancer."));
                        }
                    } else {
                        Ajouter(Langue.T("Netteté"), NiveauControle.Attention,
                            mesure + Langue.T(" — aucune référence : passez par l'onglet « Mise au point » ")
                            + Langue.T("pour trouver le minimum, le plugin s'en souviendra."));
                    }
                }

                // ---- 10. L'alignement polaire de la séance -----------------
                if (!string.IsNullOrWhiteSpace(ErreurTotaleTexte) && ErreurTotaleTexte != "—"
                    && !(derniereErreurArcmin <= ToleranceArcmin)) { // écrit ainsi, un « NaN » compte comme un échec
                    Ajouter(Langue.T("Alignement polaire"), NiveauControle.Attention,
                        Langue.T("Dernière mesure de la séance : ") + ErreurTotaleTexte
                        + Langue.T(", alors que l'objectif est de ") + ToleranceArcmin.ToString("0.#", Langue.Culture)
                        + Langue.T("′. Reprenez l'alignement avant de lancer."));
                } else if (!string.IsNullOrWhiteSpace(ErreurTotaleTexte) && ErreurTotaleTexte != "—") {
                    Ajouter(Langue.T("Alignement polaire"), NiveauControle.Ok,
                        Langue.T("Dernière mesure de la séance : ") + ErreurTotaleTexte);
                } else {
                    Ajouter(Langue.T("Alignement polaire"), NiveauControle.Attention,
                        Langue.T("Aucun alignement mesuré depuis le démarrage de N.I.N.A."));
                }

                // ---- Le bilan ---------------------------------------------
                int problemes = 0, attentions = 0;
                foreach (var c in Controles) {
                    if (c.Niveau == NiveauControle.Probleme) { problemes++; }
                    if (c.Niveau == NiveauControle.Attention) { attentions++; }
                }

                MessageSequenceur = "";
                PretPourSequenceur = problemes == 0;

                if (problemes > 0) {
                    VerificationBilan = "⛔ " + problemes + Langue.T(" point(s) bloquant(s) — corrigez avant de lancer la séance");
                    CouleurVerification = BrosseRouge;
                    TexteBoutonSequenceur = "🔒  " + problemes + Langue.T(" point(s) à corriger");
                } else if (attentions > 0) {
                    VerificationBilan = Langue.T("⚠ Jouable, avec ") + attentions + Langue.T(" point(s) d'attention");
                    CouleurVerification = BrosseOrange;
                    TexteBoutonSequenceur = Langue.T("▶  PASSER AU SÉQUENCEUR  (") + attentions + Langue.T(" point(s) d'attention)");
                } else {
                    VerificationBilan = Langue.T("✅ TOUT EST PRÊT — vous pouvez lancer votre séance");
                    CouleurVerification = BrosseVert;
                    TexteBoutonSequenceur = Langue.T("▶  PASSER AU SÉQUENCEUR");
                }
                VerificationBilanVisible = true;
            } catch (OperationCanceledException) {
                VerificationBilan = Langue.T("Vérification interrompue.");
                CouleurVerification = BrosseGris;
                VerificationBilanVisible = true;
            } catch (Exception ex) {
                VerificationBilan = Langue.T("⚠ La vérification s'est interrompue : ") + ex.Message;
                CouleurVerification = BrosseOrange;
                VerificationBilanVisible = true;
            } finally {
                arretTestCharge?.Dispose();
                arretTestCharge = null;
                VerificationEnCours = false;
                VerificationEtape = "";
                NotifierToutChange();
            }
        }

        /// <summary>Prévient l'écran que les valeurs ont changé, pour qu'il se redessine.</summary>
        private void NotifierToutChange() {
            RaisePropertyChanged(string.Empty); // chaîne vide = "tout a changé"
        }

        // Couleurs de l'état ("Freeze" = optimisation standard WPF pour
        // les objets graphiques qui ne changeront plus)
        private static readonly Brush BrosseVert = CreerBrosse(46, 125, 50);
        private static readonly Brush BrosseOrange = CreerBrosse(230, 145, 10);
        private static readonly Brush BrosseRouge = CreerBrosse(198, 40, 40);
        private static readonly Brush BrosseGris = CreerBrosse(85, 85, 85);

        // Teintes claires pour du TEXTE sur le fond sombre de N.I.N.A.
        private static readonly Brush BrosseVertClair = CreerBrosse(129, 199, 132);
        private static readonly Brush BrosseOrangeClair = CreerBrosse(255, 183, 77);
        private static readonly Brush BrosseGrisClair = CreerBrosse(170, 170, 170);

        private static Brush CreerBrosse(byte r, byte g, byte b) {
            var brosse = new SolidColorBrush(Color.FromRgb(r, g, b));
            brosse.Freeze();
            return brosse;
        }
    }
}
