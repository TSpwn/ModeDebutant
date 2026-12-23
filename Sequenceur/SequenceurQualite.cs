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

    /// <summary>La dernière photo : vignette, étoiles, netteté et verdict.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Vignette + qualité de mise au point (mêmes recettes que le panneau
        // « Alignement polaire simplifié »)
        // ------------------------------------------------------------------

        /// <summary>La dernière photo prise, prête à afficher.</summary>
        public ImageSource DerniereImage { get; private set; }

        // Une seule préparation de vignette à la fois : étirer une image de
        // 12 mégapixels prend un moment, et les photos peuvent s'enchaîner
        private bool vignetteEnCours;

        private async void QuandImagePrete(object sender, ImagePreparedEventArgs e) {
            if (phase != Phase.EnCours) { return; }
            var rendu = e?.RenderedImage;
            if (rendu == null) { return; }

            // Une image arrive (même de centrage) : la série est bien vivante
            derniereActivite = DateTime.UtcNow;

            // Les photos de centrage (Center, recentrage sur dérive, retournement
            // au méridien) passent AUSSI par ici, en type SNAPSHOT : 5 s de pose,
            // donc bien moins d'étoiles. Jugées comme des photos de la série,
            // elles déclenchaient « nuages ou buée ? » sur le téléphone en
            // pleine nuit et faussaient le bilan. On ne garde que les vraies.
            var typeImage = rendu.RawImageData?.MetaData?.Image?.ImageType;
            if (typeImage != null && typeImage != (flatsEnCours ? "FLAT" : darksEnCours ? "DARK" : "LIGHT")) { return; }

            // ⚠ L'événement transmet l'image AVANT étirement : affichée telle
            // quelle, elle est presque noire. Voir AideImage pour le détail —
            // c'est un comportement de N.I.N.A., pas un réglage.
            if (!vignetteEnCours) {
                vignetteEnCours = true;
                try {
                    var affichable = await AideImage.PreparerVignette(rendu, profileService);
                    if (affichable != null) {
                        DerniereImage = affichable;
                        RaisePropertyChanged(nameof(DerniereImage));
                    }
                } catch (Exception ex) {
                    // La vignette est un confort : jamais bloquant pour la séquence
                    ErreurIgnoree.Noter("préparer la vignette de la photo", ex);
                } finally {
                    vignetteEnCours = false;
                }
            }

            // Un dark est tout noir (un flat, tout gris) : compter ses étoiles
            // n'aurait aucun sens (le verdict hurlerait « aucune étoile ! »)
            if (!CalibrationEnCours) {
                AnalyserQualite(rendu);
            }
        }

        // Garde-fou : une seule analyse à la fois
        private bool analyseEnCours;

        // Les "repères" de la série en cours, pour juger chaque photo par
        // rapport aux meilleures DE CETTE série (pas de seuil absolu : la
        // bonne valeur d'HFR dépend du matériel de chacun)
        // Toutes les mesures de la série ; les repères en sont tirés par
        // Calculs.ReferenceBasse / ReferenceHaute (médiane des 5 meilleures :
        // une mesure folle ne fausse plus toute la nuit)
        private readonly List<double> hfrSerie = new List<double>();
        private readonly List<int> etoilesSerie = new List<int>();

        // Niveau du dernier verdict envoyé au téléphone (0 = tout va bien,
        // 1 = à surveiller, 2 = problème) : on n'alerte qu'aux CHANGEMENTS,
        // jamais à chaque photo (sinon le téléphone vibre toute la nuit)
        private int niveauVerdictPrecedent;

        private async void AnalyserQualite(IRenderedImage rendu) {
            if (analyseEnCours) { return; }
            analyseEnCours = true;
            try {
                var analyse = await AideImage.CompterEtoiles(rendu);

                if (analyse != null) {
                    int n = analyse.DetectedStars;
                    double hfr = analyse.HFR;
                    bool hfrValide = !double.IsNaN(hfr) && hfr > 0;

                    if (n > 0) {
                        NbEtoilesTexte = "⭐ " + n + (n > 1 ? Langue.T(" étoiles") : Langue.T(" étoile"));

                        // La netteté (HFR) : taille moyenne des étoiles.
                        // Plus le chiffre est PETIT, plus la mise au point est
                        // bonne. S'il grimpe au fil de la nuit : refaites-la !
                        if (hfrValide) {
                            NbEtoilesTexte += Langue.T("   ·   Mise au point (HFR) : ") + hfr.ToString("0.0", Langue.Culture) + Langue.T(" (petit = net)");
                        }
                    } else {
                        NbEtoilesTexte = Langue.T("⚠ Aucune étoile détectée — bouchon resté en place ? mise au point ? nuages ? pose trop courte ?");
                    }
                    RaisePropertyChanged(nameof(NbEtoilesTexte));

                    JugerPhoto(n, hfrValide ? hfr : double.NaN);
                }
            } catch (Exception ex) {
                // L'analyse est un bonus : si elle échoue, elle ne doit
                // jamais perturber la série elle-même
                ErreurIgnoree.Noter("analyser la photo reçue", ex);
            } finally {
                analyseEnCours = false;
            }
        }

        /// <summary>
        /// Le verdict « photo validée / à vérifier », en comparant chaque
        /// photo aux MEILLEURES de la série en cours (auto-calibré, aucun
        /// seuil dépendant du matériel). Le « repère » = médiane des 5
        /// meilleures mesures (voir Calculs.cs) :
        ///  - zéro étoile                        -> alerte (nuages ? buée ? mise au point ?)
        ///  - HFR à plus de +30 % du repère      -> mise au point à revoir
        ///  - moins de la moitié des étoiles     -> ciel dégradé probable
        ///  - sinon                              -> ✅ photo validée
        /// Les toutes premières photos servent de référence : elles sont
        /// validées et fixent les repères.
        /// </summary>
        private void JugerPhoto(int etoiles, double hfr) {
            int niveau; // 0 = validée, 1 = à surveiller, 2 = problème
            if (etoiles <= 0) {
                VerdictPhoto = Langue.T("❌ Photo à vérifier : aucune étoile détectée");
                CouleurVerdict = BrosseRouge;
                niveau = 2;
            } else {
                // Mise à jour des repères de la série
                double repereHfr;
                int repereEtoiles;
                lock (verrouCarnet) {
                    etoilesSerie.Add(etoiles);
                    if (!double.IsNaN(hfr)) { hfrSerie.Add(hfr); }
                    repereHfr = Calculs.ReferenceBasse(hfrSerie);
                    repereEtoiles = Calculs.ReferenceHaute(etoilesSerie);
                }

                bool netteteEnBaisse = !double.IsNaN(hfr) && !double.IsNaN(repereHfr) && hfr > repereHfr * 1.3;
                bool etoilesEnChute = etoiles < repereEtoiles / 2;

                if (netteteEnBaisse) {
                    VerdictPhoto = Langue.T("⚠ Mise au point à revoir : la netteté baisse (HFR ") + hfr.ToString("0.0", Langue.Culture)
                        + Langue.T(" contre ") + repereHfr.ToString("0.0", Langue.Culture) + Langue.T(" pour vos meilleures photos)");
                    CouleurVerdict = BrosseOrange;
                    niveau = 1;
                } else if (etoilesEnChute) {
                    VerdictPhoto = Langue.T("⚠ Beaucoup moins d'étoiles que tout à l'heure — nuages ou buée ?");
                    CouleurVerdict = BrosseOrange;
                    niveau = 1;
                } else {
                    VerdictPhoto = Langue.T("✅ Photo validée");
                    CouleurVerdict = BrosseVert;
                    niveau = 0;
                }
            }
            RaisePropertyChanged(nameof(VerdictPhoto));
            RaisePropertyChanged(nameof(CouleurVerdict));

            SuivreLeCiel(etoiles);

            // Une ligne de plus au carnet de la nuit (photos seulement)
            if (phase == Phase.EnCours && !CalibrationEnCours) {
                lock (verrouCarnet) {
                    carnetNuit.Add(new NotePhoto {
                        Heure = DateTime.Now,
                        Etoiles = etoiles,
                        Hfr = hfr,
                        Niveau = niveau
                    });
                }
            }

            // Téléphone : uniquement quand la situation CHANGE (pas de spam)
            if (niveau != niveauVerdictPrecedent) {
                string progression = Langue.T("photo ") + Math.Max(1, PhotosFaites) + "/" + nbPhotosTotal;
                if (niveau > niveauVerdictPrecedent) {
                    // Ça se dégrade : alerte (urgente si plus d'étoiles du tout)
                    EnvoyerAlerte(niveau == 2 ? Langue.T("Probleme sur la serie") : Langue.T("A surveiller"),
                        VerdictPhoto + " (" + progression + ")", niveau == 2);
                } else if (niveau == 0) {
                    // Retour au vert : on rassure
                    EnvoyerAlerte(Langue.T("Retour a la normale"),
                        Langue.T("✅ Les photos sont de nouveau bonnes (") + progression + ").");
                }
                niveauVerdictPrecedent = niveau;
            }
        }

        /// <summary>Le verdict affiché sous la vignette.</summary>
        public string VerdictPhoto { get; private set; } = "";

        /// <summary>Vert (validée), orange (à surveiller), rouge (problème).</summary>
        public Brush CouleurVerdict { get; private set; } = BrosseVert;

        /// <summary>Qualité de la dernière photo : étoiles + netteté (HFR).</summary>
        public string NbEtoilesTexte { get; private set; } = "";
    }
}
