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

    /// <summary>GO : les garde-fous, la fabrication de la séquence, son démarrage et sa fin.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // GO : fabrication de la séquence et démarrage
        // ------------------------------------------------------------------

        public ICommand DemarrerCommand { get; }

        /// <summary>Y a-t-il, dans le séquenceur avancé, une cible qui ne vient
        /// pas de nous ? (Nos séquences se reconnaissent à leur titre.)</summary>
        private bool SequencePersonnelleChargee() {
            try {
                var cibles = sequenceMediator.GetAllTargetsInAdvancedSequence();
                if (cibles == null) { return false; }
                foreach (var cible in cibles) {
                    NINA.Sequencer.Container.ISequenceContainer sommet = cible;
                    while (sommet.Parent != null) { sommet = sommet.Parent; }
                    string titre = (sommet as SequenceRootContainer)?.SequenceTitle;
                    if (titre != TitreSequencePhotos && titre != TitreSequenceDarks && titre != TitreSequenceFlats) { return true; }
                }
            } catch (Exception ex) {
                // Onglet Séquenceur jamais ouvert : rien n'y est chargé
                ErreurIgnoree.Noter("regarder la séquence déjà chargée", ex);
            }
            return false;
        }

        /// <summary>
        /// Les garde-fous de la nuit : monture, météo, aube, cible qui se
        /// couche ou sort de la fenêtre, place sur le disque. Chaque souci
        /// porte une clé courte (sa « catégorie ») : c'est la liste des clés
        /// qui dit si l'utilisateur a déjà vu CES avertissements-là.
        /// </summary>
        private List<KeyValuePair<string, string>> ListerSoucis(int nbPhotos, double poseSecondes) {
            var soucis = new List<KeyValuePair<string, string>>();
            void Ajouter(string cle, string texte) { soucis.Add(new KeyValuePair<string, string>(cle, texte)); }

            if (SequencePersonnelleChargee()) {
                Ajouter("sequence", Langue.T("Une séquence que vous avez préparée est ouverte dans le séquenceur avancé : elle va être REMPLACÉE. Enregistrez-la d'abord si vous y tenez."));
            }

            double secondesParPhoto = poseSecondes + MargeParPhotoSecondes;
            var finPrevue = CalculsNuit.HeureDans(DateTime.Now, nbPhotos * secondesParPhoto / 60);
            double latGarde = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lonGarde = profileService.ActiveProfile.AstrometrySettings.Longitude;
            double altitudeLieu = profileService.ActiveProfile.AstrometrySettings.Elevation;
            bool positionConnue = Math.Abs(latGarde) > 0.001 || Math.Abs(lonGarde) > 0.001;
            var cible = CibleChoisie;

            // 0. Une cible choisie, mais pas de monture pour y aller : avant,
            //    la série partait sans un mot, là où regardait le télescope
            if (cible != null && !telescopeMediator.GetInfo().Connected) {
                Ajouter("monture", Langue.T("Monture : elle n'est pas connectée — « ") + cible.Nom
                    + Langue.T(" » ne sera PAS pointé, les photos se prendront là où regarde le télescope en ce moment."));
            }

            // 1. La météo (>= 70 % de nuages avant la fin)
            if (previsionsNuages != null) {
                var mauvaiseHeure = previsionsNuages.FirstOrDefault(
                    p => p.Item1 >= DateTime.Now.AddMinutes(-30) && p.Item1 <= finPrevue && p.Item2 >= 70);
                if (mauvaiseHeure != null) {
                    Ajouter("meteo", Langue.T("Météo : ") + mauvaiseHeure.Item2 + Langue.T(" % de nuages prévus vers ")
                        + mauvaiseHeure.Item1.Hour + Langue.T(" h (fin de série ") + finPrevue.ToString(Langue.FormatHeure) + ").");
                }
            }

            // 2. L'aube : où sera le Soleil à la fin de la série ?
            // (au-dessus de -10°, le ciel est déjà trop clair pour le
            // ciel profond — les dernières photos seraient délavées)
            if (positionConnue) {
                try {
                    if (AltitudeSoleil(finPrevue, latGarde, lonGarde, altitudeLieu) > -10) {
                        Ajouter("aube", Langue.T("Aube : à la fin prévue (") + finPrevue.ToString(Langue.FormatHeure)
                            + Langue.T("), le ciel sera déjà clair — raccourcissez la série pour finir de nuit."));
                    }
                } catch (Exception ex) { /* calcul astro raté = pas d'avertissement */ ErreurIgnoree.Noter("calculer l'heure de l'aube avant la série", ex); }
            }

            // 3. La cible : où est-elle maintenant, où sera-t-elle à la fin ?
            if (positionConnue && cible != null) {
                bool fenetreActive = false;
                try {
                    var fenetre = LireFenetre();
                    fenetreActive = fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin;
                } catch (Exception ex) { ErreurIgnoree.Noter("lire la fenêtre de ciel avant la série", ex); }
                try {
                    PositionMaintenant(cible.Coordonnees, out double hauteurMaintenant, out _);
                    double altitudeFin = cible.Coordonnees
                        .Transform(Angle.ByDegree(latGarde), Angle.ByDegree(lonGarde), altitudeLieu, finPrevue).Altitude.Degree;
                    if (hauteurMaintenant <= 0) {
                        Ajouter("cible-couchee", Langue.T("Cible : « ") + cible.Nom + Langue.T(" » est SOUS L'HORIZON en ce moment — le télescope ne peut pas la viser."));
                    } else if (altitudeFin < 0) {
                        Ajouter("cible-fin", Langue.T("Cible : elle sera COUCHÉE avant la fin de la série (sous l'horizon à ") + finPrevue.ToString(Langue.FormatHeure) + Langue.T(") ! Raccourcissez, ou choisissez une cible plus à l'est."));
                    } else if (altitudeFin < 20 && !fenetreActive) {
                        // (Avec une fenêtre de ciel, c'est elle qui juge : qui
                        // observe d'un balcon sait qu'il vise bas.)
                        Ajouter("cible-basse", Langue.T("Cible : elle ne sera plus qu'à ") + altitudeFin.ToString("0")
                            + Langue.T("° de haut en fin de série — si bas, les photos deviennent molles (atmosphère). Raccourcir la série serait mieux."));
                    }
                } catch (Exception ex) { ErreurIgnoree.Noter("calculer la hauteur de la cible avant la série", ex); }

                // 3 bis. La fenêtre de ciel : la cible y est-elle, y reste-t-elle ?
                try {
                    string souciFenetre = SouciFenetre(cible.Coordonnees, finPrevue, secondesParPhoto);
                    if (!string.IsNullOrEmpty(souciFenetre)) { Ajouter("fenetre", souciFenetre); }
                } catch (Exception ex) { ErreurIgnoree.Noter("vérifier la fenêtre de ciel avant la série", ex); }
            }

            // 4. Le disque : y a-t-il la place pour toutes ces photos ?
            try {
                var dossierImages = profileService.ActiveProfile.ImageFileSettings.FilePath;
                var cameraInfos = cameraMediator.GetInfo();
                if (!string.IsNullOrWhiteSpace(dossierImages) && cameraInfos.XSize > 0 && cameraInfos.YSize > 0) {
                    var disque = new System.IO.DriveInfo(System.IO.Path.GetPathRoot(dossierImages));
                    int nbTotal = nbPhotos + (DarksActif ? EntierOuDefaut(NbDarksTexte, 15) : 0)
                        + (FlatsActif ? EntierOuDefaut(NbFlatsTexte, 20) : 0);
                    // ~2 octets par pixel (FITS 16 bits, marge comprise)
                    double besoinGo = (double)cameraInfos.XSize * cameraInfos.YSize * 2 * nbTotal / 1e9;
                    double libreGo = disque.AvailableFreeSpace / 1e9;
                    if (libreGo < besoinGo + 2) {
                        Ajouter("disque", Langue.T("Disque : la série pèsera environ ") + besoinGo.ToString("0.#", Langue.Culture)
                            + Langue.T(" Go, mais il ne reste que ") + libreGo.ToString("0.#", Langue.Culture)
                            + Langue.T(" Go sur le disque des images. Faites de la place !"));
                    }
                }
            } catch (Exception ex) { ErreurIgnoree.Noter("vérifier la place sur le disque avant la série", ex); }

            return soucis;
        }

        private async Task Demarrer() {
            // Une seule série à la fois : un double-clic sur GO (ou un clic
            // pendant que N.I.N.A. démarre la séquence) reconstruisait tout
            if (phase != Phase.Preparation) { return; }
            if (pointageEnCours) {
                Avertissement = Langue.T("⚠ Un pointage est en cours : attendez sa fin (ou annulez-le) avant de lancer la série.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            // Contrôles avant de lancer quoi que ce soit
            if (!cameraMediator.GetInfo().Connected) {
                Avertissement = Langue.T("⚠ La caméra n'est pas connectée. Allez dans l'onglet Équipement > Caméra, connectez-la, puis revenez.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            var monture = telescopeMediator.GetInfo();
            var camera = cameraMediator.GetInfo();
            // (Une monture parquée n'est plus un blocage : la séquence
            // commence par la déparquer — l'instruction était déjà là, mais
            // ce contrôle empêchait d'arriver jusqu'à elle.)
            string refus = Occupation.Refus("sequenceur");
            if (reposEnCours) { refus = Langue.T("⚠ La monture est en train de s'arrêter. Réessayez dans quelques secondes."); }
            if (refus != "" && !sequenceMediator.IsAdvancedSequenceRunning()) {
                Avertissement = refus;
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            if (sequenceMediator.IsAdvancedSequenceRunning()) {
                Avertissement = Langue.T("⚠ Une séquence est déjà en cours dans le séquenceur de N.I.N.A. Arrêtez-la d'abord (ou attendez sa fin).");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            int nbPhotos = EntierOuDefaut(NbPhotosTexte, 0);
            double poseSecondes = DoubleOuDefaut(PoseSecondesTexte, 0);
            if (nbPhotos <= 0 || poseSecondes <= 0) {
                Avertissement = Langue.T("⚠ Vérifiez le nombre de photos et le temps de pose : il faut des nombres plus grands que zéro.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            // Les garde-fous sont re-vérifiés à CHAQUE clic. Premier clic =
            // la liste des soucis ; second clic sur la MÊME liste (après le
            // temps de la lire) = on y va quand même.
            var soucis = ListerSoucis(nbPhotos, poseSecondes);
            if (soucis.Count > 0) {
                string signature = string.Join("|", soucis.Select(x => x.Key));
                if (signature != soucisAffiches) {
                    soucisAffiches = signature;
                    soucisAffichesLe = DateTime.UtcNow;
                    Avertissement = "⚠ " + string.Join("\n⚠ ", soucis.Select(x => x.Value))
                        + Langue.T("\n→ Corrigez… ou cliquez sur « LANCER QUAND MÊME ».");
                    RaisePropertyChanged(nameof(Avertissement));
                    RaisePropertyChanged(nameof(TexteBoutonGo));
                    return;
                }
                // Même liste, mais affichée il y a un instant : c'est un
                // double-clic, pas une confirmation
                if ((DateTime.UtcNow - soucisAffichesLe).TotalSeconds < 1.5) { return; }
            }

            Avertissement = "";
            var notes = "";

            // Un réchauffement de la séance précédente tourne peut-être
            // encore : il ne doit pas se battre avec le refroidissement
            AnnulerRechauffement();

            // ---- La séquence, telle qu'on l'aurait construite à la main ----

            // Le squelette du séquenceur avancé : zone de début, zone des
            // cibles, zone de fin (structure imposée par N.I.N.A.)
            var racine = new SequenceRootContainer();
            var zoneDebut = new StartAreaContainer();
            var zoneCibles = new TargetAreaContainer();
            var zoneFin = new EndAreaContainer();
            racine.Add(zoneDebut);
            racine.Add(zoneCibles);
            racine.Add(zoneFin);
            racine.SequenceTitle = TitreSequencePhotos;

            // ---- Zone de début : ce qu'on fait AVANT la première photo ----

            // 1. Reposer le mode de lecture de la caméra.
            //    N.I.N.A. ne l'envoie qu'à la connexion de la caméra, jamais
            //    avant une pose : si quelque chose l'a changé entre-temps, la
            //    nuit entière peut partir en 8 bits sans le moindre message.
            //    Cette instruction officielle le repose explicitement.
            var modeVoulu = profileService.ActiveProfile.CameraSettings.ReadoutModeForNormalImages;
            //    ⚠ Seulement si la caméra connaît ce mode : un profil hérité
            //    d'une autre caméra (vu le 23 sept 2026 : mode 2 dans le
            //    profil, la SV405CC n'a que le mode 0) déclenchait l'alerte
            //    « Readout mode not supported » de N.I.N.A. à chaque série.
            int nbModes = camera.ReadoutModes?.Count() ?? 0;
            if (ModeLectureActif && camera.Connected && modeVoulu.HasValue) {
                if (modeVoulu.Value >= 0 && modeVoulu.Value < nbModes) {
                    zoneDebut.Add(new SetReadoutMode(cameraMediator) { Mode = modeVoulu.Value });
                    notes += Langue.T("Mode de lecture reposé · ");
                } else {
                    notes += Langue.T("Mode de lecture n° ") + modeVoulu.Value + Langue.T(" du profil absent de la caméra, ignoré · ");
                }
            }

            // 2. Déparquer la monture : parquée, elle refuse de bouger et tout
            //    le reste échoue. Sans effet si elle ne l'est pas.
            if (monture.Connected) {
                zoneDebut.Add(new UnparkScope(telescopeMediator));
                if (monture.AtPark) { notes += Langue.T("Monture déparquée au départ · "); }
                // Puis FORCER le sidéral : un TPPA lancé juste avant l'a très
                // probablement coupé (« Stop tracking when done »). Sans suivi,
                // étoiles filées, et le centrage qui suit échoue.
                zoneDebut.Add(new SetTracking(telescopeMediator) { TrackingMode = TrackingMode.Sidereal });
            }

            // 3. Refroidir, en descendant progressivement (SVBONY recommande
            //    au moins 3 minutes ; on en met 5). La consigne doit être la
            //    MÊME que celle de vos darks, sinon ils ne correspondent plus.
            //    SANS ATTENDRE (choix de l'utilisateur, 23 sept 2026) : l'instruction
            //    CoolCamera bloquait la série jusqu'à la consigne. Le refroidissement
            //    part maintenant en parallèle (RefroidirEnFond) et les photos
            //    commencent tout de suite ; les premières sont un peu plus chaudes.
            // Une caméra sans refroidissement (ou la caméra simulée) : on ne
            // promet rien et on ne demande rien — sinon l'écran annonçait
            // « Refroidissement à -10 °C » et N.I.N.A. notait une erreur.
            bool refroidissable = camera.Connected && camera.CanSetTemperature;
            double? consigneRefroidissement = null;
            if (RefroidirActif && refroidissable) {
                // (Calculs.Nombre, pas DoubleOuDefaut : ce dernier refuse zéro
                // et les températures négatives)
                consigneRefroidissement = Calculs.Nombre(TemperatureCibleTexte, -10);
                notes += Langue.T("Refroidissement à ") + consigneRefroidissement.Value.ToString("0.#", Langue.Culture) + Langue.T(" °C (sans attendre) · ");
            }

            // La "cible" : porte le nom de l'objet (pour les noms de fichiers
            // et l'affichage) et contient les instructions de prise de vue
            var conteneurCible = fabrique.Cible();
            if (CibleChoisie != null) {
                conteneurCible.Name = CibleChoisie.Nom;
                conteneurCible.Target.TargetName = CibleChoisie.NomCatalogue;
                conteneurCible.Target.InputCoordinates.Coordinates = CibleChoisie.Coordonnees;
            } else {
                // Pas de cible choisie : on photographie là où pointe le
                // télescope (s'il est connecté, on note quand même sa position)
                conteneurCible.Name = Langue.T("Position actuelle");
                conteneurCible.Target.TargetName = Langue.T("Position actuelle");
                if (monture.Connected) {
                    conteneurCible.Target.InputCoordinates.Coordinates = telescopeMediator.GetCurrentPosition();
                }
            }

            // Centrage précis : l'instruction officielle « Center » de
            // N.I.N.A. (photo -> plate-solve -> recalage de la monture,
            // répété jusqu'à la tolérance du profil). Elle lit la cible du
            // conteneur parent. Seulement si une cible est choisie ET que la
            // monture obéit — sinon déplacement simple, sans vérification.
            centrageSerie = null;
            if (CentrageActif && CibleChoisie != null && monture.Connected
                && CentrageEncoreValable(CibleChoisie, out int centreIlYA)) {
                // Le bouton « Pointer » vient de vérifier cette cible et la
                // monture n'a pas bougé : refaire le même centrage ne ferait
                // que retarder la première photo.
                notes += Langue.T("Centrage déjà vérifié par le pointage ")
                    + (centreIlYA <= 0 ? Langue.T("à l'instant") : Langue.T("il y a ") + centreIlYA + Langue.T(" min")) + Langue.T(" (non refait) · ");
            } else if (CentrageActif && CibleChoisie != null && monture.Connected) {
                // Par défaut, N.I.N.A. passe à la suite quand une instruction
                // échoue : un centrage raté = toute la nuit photographiée au
                // mauvais endroit. On saute plutôt directement aux instructions
                // de fin (réchauffer, parquer) et TerminerSerie prévient.
                centrageSerie = new CentrageAssiste(profileService, telescopeMediator, imagingMediator,
                    filterWheelMediator, guiderMediator, domeMediator, domeFollower,
                    plateSolverFactory, windowServiceFactory, 0, etape => {
                        derniereActivite = DateTime.UtcNow; // attendre les nuages n'est pas un blocage
                        DireSecurite(etape == "" ? "" : "🔭 " + etape + "…");
                    }, (duree, jeton) => patienter(duree, jeton)) {
                    ErrorBehavior = InstructionErrorBehavior.SkipToSequenceEndInstructions
                };
                conteneurCible.Add(centrageSerie);
                notes += Langue.T("Centrage précis au départ · ");
            } else if (CibleChoisie != null && monture.Connected && !CentrageEncoreValable(CibleChoisie, out _)) {
                // Centrage décoché : il faut quand même ALLER vers la cible.
                // Avant, la série photographiait là où le tube se trouvait,
                // et rangeait les fichiers sous le nom de la cible.
                conteneurCible.Add(new SlewScopeToRaDec(telescopeMediator, guiderMediator) {
                    Coordinates = new InputCoordinates(CibleChoisie.Coordonnees),
                    ErrorBehavior = InstructionErrorBehavior.SkipToSequenceEndInstructions
                });
                notes += Langue.T("Déplacement vers la cible, sans vérification · ");
            }

            // L'instruction « pose intelligente » de N.I.N.A. : une boucle
            // toute faite [prendre une photo × N] avec dithering intégré
            var poseIntelligente = fabrique.PoseIntelligente();

            var prisePhoto = poseIntelligente.GetTakeExposure();
            prisePhoto.ExposureTime = poseSecondes;
            prisePhoto.ImageType = "LIGHT"; // photo "utile" classique
            // On note ces réglages : d'éventuels darks devront être IDENTIQUES.
            // On note ce qu'on DEMANDE, sans le relire sur l'instruction : en
            // 3.3, « -1 » y ressort transformé en gain par défaut de la caméra.
            gainEnCours = ZeroOuPlus(GainSerieTexte, -1); // -1 = réglage caméra (0 est un vrai gain)
            offsetEnCours = ZeroOuPlus(OffsetSerieTexte, -1); // idem
            prisePhoto.Gain = gainEnCours;
            prisePhoto.Offset = offsetEnCours;
            short binning = (short)EntierOuDefaut(BinningSerieTexte, 1);
            prisePhoto.Binning = new BinningMode(binning, binning);
            binningEnCours = binning;
            nomCibleEnCours = conteneurCible.Target.TargetName;

            // Filtre : seulement s'il est nommé ET reconnu dans le profil
            // (SwitchFilter laissé vide = la roue à filtres ne bouge pas)
            filtreEnCours = null;
            var nomFiltre = FiltreSerieTexte?.Trim();
            if (!string.IsNullOrEmpty(nomFiltre)) {
                FilterInfo filtreTrouve = null;
                foreach (var filtre in profileService.ActiveProfile.FilterWheelSettings.FilterWheelFilters) {
                    if (string.Equals(filtre.Name, nomFiltre, StringComparison.OrdinalIgnoreCase)) {
                        filtreTrouve = filtre;
                        break;
                    }
                }
                if (filtreTrouve != null) {
                    poseIntelligente.GetSwitchFilter().Filter = filtreTrouve;
                    filtreEnCours = filtreTrouve;
                    notes += Langue.T("Filtre « ") + filtreTrouve.Name + " » · ";
                } else {
                    notes += Langue.T("Filtre « ") + nomFiltre + Langue.T(" » introuvable dans le profil, ignoré · ");
                }
            }

            boucle = poseIntelligente.GetLoopCondition();
            boucle.Iterations = nbPhotos;
            boucle.PropertyChanged += QuandProgression;
            SuivrePrise(prisePhoto); // son compteur ne compte que les VRAIES poses

            // Dithering : seulement si demandé ET que le guidage tourne
            var dithering = poseIntelligente.GetDitherAfterExposures();
            if (DitherActif && guiderMediator.GetInfo().Connected) {
                int toutesLes = FabriqueInstructions.FrequenceDithering(EntierOuDefaut(DitherFrequenceTexte, 1));
                dithering.AfterExposures = toutesLes;
                notes += toutesLes <= 1
                    ? Langue.T("Dithering actif (chaque photo) · ")
                    : Langue.T("Dithering actif (toutes les ") + toutesLes + Langue.T(" photos) · ");
            } else {
                dithering.AfterExposures = 0; // 0 = désactivé
                if (DitherActif) { notes += Langue.T("Dithering ignoré (guidage non connecté) · "); }
            }

            // Mise au point automatique et guidage, seulement si le matériel est
            // là : voir SequenceurMateriel.cs
            notes += AjouterDepartMateriel(conteneurCible);

            conteneurCible.Add(poseIntelligente);

            // Arrêt quand la cible descend trop bas : sous ~30°, on photographie
            // à travers beaucoup plus d'atmosphère et les images se dégradent
            // vite. Utile surtout si vous laissez tourner en dormant.
            if (ArretBasActif && CibleChoisie != null) {
                double altMini = Calculs.Nombre(AltitudeMiniTexte, 30);
                // (PassageUnique : sans lui, N.I.N.A. recommençait la série
                // entière jusqu'à ce que la cible soit trop basse)
                PassageUnique.Ajouter(conteneurCible, fabrique.ArretSousHauteur(altMini));
                notes += Langue.T("Arrêt sous ") + altMini.ToString("0") + "° · ";
            }

            // La fenêtre de ciel et les étoiles : voir SequenceurSecurite.cs
            if (ArretFenetreActif && FenetreCielActive && CibleChoisie != null) {
                notes += Langue.T("Arrêt à la sortie de votre fenêtre de ciel · ");
            }
            if (PauseCielActive) {
                conteneurCible.Add(new PauseCielTrigger(() => pauseCielDemandee && raisonSecurite == "" && !finApresPhoto, AttendreLeCiel));
                notes += Langue.T("Pause si les étoiles disparaissent · ");
            }
            AjouterVeillesMateriel(conteneurCible);

            zoneCibles.Add(conteneurCible);

            // Retournement au méridien : seulement si monture connectée
            if (FlipActif && monture.Connected) {
                // Avec la cible, pas avec toute la séquence : sinon il pourrait
                // encore partir pendant la fin de nuit, et remettre le suivi
                // d'une monture qu'on vient d'arrêter.
                conteneurCible.Add(fabrique.RetournementMeridien());
                notes += Langue.T("Retournement au méridien surveillé · ");
            } else if (FlipActif) {
                notes += Langue.T("Retournement au méridien ignoré (monture non connectée) · ");
            }

            // Recentrage automatique sur dérive : sans autoguidage, la cible
            // s'échappe lentement du cadre. Ce déclencheur mesure l'écart par
            // astrométrie et recentre au-delà du seuil. C'est ce qui sauve une
            // longue série non guidée.
            if (declencheurDerive != null) { declencheurDerive.PropertyChanged -= QuandDeriveMesuree; declencheurDerive = null; }
            DeriveMesureeTexte = "";
            deriveAlerteEnvoyee = false;
            if (RecentrageDeriveActif && monture.Connected && CibleChoisie != null) {
                double deriveMax = DoubleOuDefaut(DeriveMaxTexte, 15);
                declencheurDerive = fabrique.RecentrageSurDerive(deriveMax, EntierOuDefaut(DeriveFrequenceTexte, 10));
                declencheurDerive.PropertyChanged += QuandDeriveMesuree;
                conteneurCible.Add(declencheurDerive);
                notes += Langue.T("Contrôle de dérive toutes les ") + EntierOuDefaut(DeriveFrequenceTexte, 10)
                    + Langue.T(" photos, recentrage au-delà de ") + deriveMax.ToString("0.#", Langue.Culture) + "′ · ";
            }

            // ---- Zone de fin : ce qu'on fait APRÈS la dernière photo ----

            AjouterFinMateriel(conteneurCible, zoneFin); // le guidage : repris en cours de route, arrêté ici

            // Rien ne surveille plus la monture après la dernière photo : le
            // retournement au méridien fait partie de la série, et vous dormez
            // peut-être. Si vous n'avez pas demandé de la parquer, on coupe au
            // moins son suivi, sinon elle tournerait seule jusqu'au matin, vers
            // le trépied. Parquer ou couper le suivi vient donc TOUJOURS en
            // premier : le réchauffement, lui, dure 5 minutes.
            // Un arrêt à la main ne passe pas par ici : SequenceurMiseAuRepos.cs
            // fait alors le même travail.
            // La prochaine série et « Pointer » remettent eux-mêmes le suivi.
            finMonture = null;   // voir SequenceurMiseAuRepos.cs
            finRechauffe = null;
            reposDeFin = null;
            reposDejaDit = false;
            cameraFroideDite = false;
            if (ParkFinActif && monture.Connected && monture.CanPark) {
                // Parquer : elle se remet en position repos, à l'abri. (Une
                // monture qui ne sait pas le faire serait envoyée vers le pôle
                // par N.I.N.A. : on préfère l'arrêter là où elle est.)
                finMonture = new ParkScope(telescopeMediator, guiderMediator);
                zoneFin.Add(finMonture);
                notes += Langue.T("Monture parquée à la fin · ");
            } else if (monture.Connected) {
                finMonture = new SetTracking(telescopeMediator) { TrackingMode = TrackingMode.Stopped };
                zoneFin.Add(finMonture);
                notes += Langue.T("Suivi de la monture coupé à la fin · ");
            }
            if (finMonture != null) { finMonture.PropertyChanged += QuandMontureDeFin; }

            // Réchauffer doucement : éviter le choc thermique et la condensation.
            // Sauf si des darks (ou des flats) suivent : WarmCamera coupe le refroidissement,
            // et des darks pris à température ambiante ne correspondraient plus
            // aux photos. Le réchauffement se fait alors en toute fin de séance
            // (RechaufferSiDiffere).
            rechauffementDiffere = false;
            if (RefroidirActif && refroidissable) {
                if (DarksActif || FlatsActif) {
                    rechauffementDiffere = true;
                } else {
                    // N.I.N.A. n'arrête pas de lui-même la descente en
                    // température : sur une série très courte, froid et chaud se
                    // disputeraient la caméra. Le réchauffement qui commence
                    // coupe donc le refroidissement.
                    var rechauffe = new WarmCamera(cameraMediator) { Duration = 5 };
                    rechauffe.PropertyChanged += (s, e) => {
                        if (e.PropertyName == nameof(WarmCamera.Status) && rechauffe.Status == SequenceEntityStatus.RUNNING) {
                            ArreterRefroidissement();
                        }
                        if (e.PropertyName == nameof(WarmCamera.Status) && rechauffe.Status == SequenceEntityStatus.FAILED) { SignalerCameraFroide(); }
                    };
                    zoneFin.Add(rechauffe);
                    finRechauffe = rechauffe;
                }
            }

            NotesSerie = notes.TrimEnd(' ', '·');
            nbPhotosTotal = nbPhotos;
            poseSecondesEnCours = poseSecondes;
            PhotosFaites = 0;
            arretDemande = false;
            DerniereImage = null;
            NbEtoilesTexte = "";
            VerdictPhoto = "";
            CouleurVerdict = BrosseVert;
            niveauVerdictPrecedent = 0; // le téléphone repart de "tout va bien"
            soucisAffiches = "";        // la prochaine série re-vérifiera tout
            darksEnCours = false;
            nbLightsFaits = 0;
            OublierFlats();
            serieDebut = DateTime.Now;
            lock (verrouCarnet) {
                carnetNuit.Clear();
                hfrSerie.Clear();       // les repères de qualité repartent
                etoilesSerie.Clear();   // de zéro à chaque série
            }
            dossierReel = "";
            BilanFichier = "";
            photosPerdues = darksPerdus = 0;
            ReinitialiserSurveillance();
            ReinitialiserSecurite();
            phase = Phase.EnCours;
            NotifierToutChange();

            var dureePrevu = TimeSpan.FromSeconds(nbPhotos * (poseSecondes + MargeParPhotoSecondes));
            if (AlerteTelActive) {
                // Envoi en parallèle (la série démarre sans attendre), puis
                // confirmation visible : « alerte envoyée ✔ » — pour partir
                // se coucher l'esprit tranquille
                _ = ConfirmerAlerteLancement(
                    "▶ " + conteneurCible.Target.TargetName + " : " + nbPhotos + Langue.T(" photos de ") + poseSecondes.ToString("0.#", Langue.Culture)
                    + Langue.T(" s. Fin prévue vers ") + CalculsNuit.HeureDans(DateTime.Now, dureePrevu.TotalMinutes).ToString(Langue.FormatHeure) + ".");
            }

            try {
                // On remplace la séquence de l'onglet « séquenceur avancé »
                // par la nôtre, puis on la démarre. L'attente dure toute la
                // série : la ligne suivante ne rend la main qu'à la fin.
                sequenceMediator.SetAdvancedSequence(racine);
                if (consigneRefroidissement.HasValue) { RefroidirEnFond(consigneRefroidissement.Value); }
                await sequenceMediator.StartAdvancedSequence(false);
                await TerminerSerie(null);
            } catch (Exception ex) {
                await TerminerSerie(ex);
            }
        }

        private CancellationTokenSource refroidissementArret;

        private void ArreterRefroidissement() => Annulation.Arreter(refroidissementArret);

        /// <summary>
        /// Refroidit la caméra en parallèle de la série : descente progressive
        /// sur 5 min (SVBONY recommande au moins 3), puis N.I.N.A. maintient la
        /// consigne. S'il ne l'atteint pas (nuit chaude, Peltier non alimenté),
        /// N.I.N.A. abandonne seul après ~2 min sans progrès : la série, elle,
        /// n'est jamais bloquée.
        /// </summary>
        private async void RefroidirEnFond(double consigne) {
            ArreterRefroidissement();
            var arret = new CancellationTokenSource();
            refroidissementArret = arret;
            try {
                await cameraMediator.CoolCamera(consigne, TimeSpan.FromMinutes(5),
                    new Progress<NINA.Core.Model.ApplicationStatus>(), arret.Token);
            } catch (Exception ex) {
                // async void : rien ne doit remonter jusqu'à N.I.N.A.
                Logger.Error(ex);
            } finally {
                if (ReferenceEquals(refroidissementArret, arret)) { refroidissementArret = null; }
                arret.Dispose();
            }
        }

        /// <summary>Fin de série (normale, interrompue ou en erreur) : le bilan
        /// — ou, si les darks sont demandés, l'escale « couvrez le télescope ».
        /// Appelé par TerminerSerie (SequenceurMiseAuRepos.cs).</summary>
        private void ConclureSerie(Exception erreur) {
            if (phase != Phase.EnCours) { return; }
            if (boucle != null) { boucle.PropertyChanged -= QuandProgression; }
            arretEnCours = false;
            if (flatsEnCours) { TerminerFlats(erreur); return; } // voir SequenceurFlats.cs
            TerminerMateriel();

            // Le VRAI nombre de photos : le compteur de l'instruction de prise
            // de vue, qui n'avance que si la pose a eu lieu (la boucle, elle,
            // compte aussi les tours ratés — voir SequenceurSurveillance.cs)
            if (priseEnCours != null) { PhotosFaites = priseEnCours.ExposureCount; }
            int faites = PhotosFaites;
            bool complete = faites >= nbPhotosTotal && !echecsPhotos;

            // Le centrage de départ a échoué : N.I.N.A. a sauté aux
            // instructions de fin (voir Demarrer). À dire clairement — ce
            // n'est ni un arrêt demandé, ni une série « presque » réussie.
            bool centrageRate = !darksEnCours && centrageSerie != null
                && centrageSerie.Status == SequenceEntityStatus.FAILED;

            // Pourquoi une série incomplète s'est-elle arrêtée toute seule ?
            // (ni bouton ARRÊTER, ni erreur) — le plus souvent : la cible est
            // descendue sous la hauteur minimale demandée.
            string raisonArretAuto = "";
            if (!complete && !arretDemande && erreur == null && !centrageRate && !echecsPhotos && !darksEnCours) {
                raisonArretAuto = raisonSecurite != "" ? raisonSecurite : Langue.T("la série s'est arrêtée avant la fin");
                try {
                    if (raisonSecurite == "" && ArretBasActif && CibleChoisie != null) {
                        PositionMaintenant(CibleChoisie.Coordonnees, out double hauteurCible, out _);
                        double altMini = Calculs.Nombre(AltitudeMiniTexte, 30);
                        if (hauteurCible < altMini + 1) {
                            raisonArretAuto = Langue.T("la cible est descendue sous ") + altMini.ToString("0") + Langue.T("° : la série s'est arrêtée comme demandé");
                        }
                    }
                } catch (Exception ex) { ErreurIgnoree.Noter("chercher pourquoi la série s'est arrêtée", ex); }
            }

            // Les flats d'abord, si demandés : rien n'a bougé, et vous êtes
            // attendu une seule fois (voir SequenceurFlats.cs)
            if (!darksEnCours && FlatsActif && erreur == null && !centrageRate && !echecsPhotos && faites > 0
                && ProposerFlats(faites, complete, raisonArretAuto)) { return; }

            // Des photos sont dans la boîte et les darks sont demandés : on
            // fait escale au lieu de conclure. Vrai aussi pour une série
            // ARRÊTÉE (à la main, ou par la hauteur minimale) : ses photos ont
            // autant besoin de darks que les autres. Avant, seule une série
            // allée au bout y avait droit — et la caméra se réchauffait
            // aussitôt, rendant les darks impossibles à rattraper.
            // Pas d'escale après une erreur, ni si la caméra ne répond plus.
            if (!darksEnCours && DarksActif && erreur == null && !centrageRate && !echecsPhotos && faites > 0) {
                nbLightsFaits = faites;
                nbPhotosPrevues = nbPhotosTotal;
                phase = Phase.AttenteDarks;
                if (complete) {
                    TitreAttenteDarks = Langue.T("✅ Photos terminées !");
                    AttenteDarksTexte = Langue.T("Vos ") + faites + Langue.T(" photos de « ") + nomCibleEnCours + Langue.T(" » sont dans la boîte. ");
                } else {
                    TitreAttenteDarks = Langue.T("⏹ Série arrêtée — ") + faites + Langue.T(" photo") + (faites > 1 ? "s" : "") + Langue.T(" dans la boîte");
                    AttenteDarksTexte = (arretDemande ? Langue.T("Série arrêtée à votre demande") : Langue.T("Série écourtée (") + raisonArretAuto + ")")
                        + " : " + faites + Langue.T(" photo") + (faites > 1 ? "s" : "") + Langue.T(" de « ") + nomCibleEnCours + Langue.T(" » sur ") + nbPhotosTotal
                        + Langue.T(" prévues, toutes enregistrées. ");
                }
                if (FichiersPerdus) {
                    TitreAttenteDarks = Langue.T("❌ Des photos manquent sur le disque");
                    AttenteDarksTexte = PhraseFichiersPerdus + "\n";
                }
                AttenteDarksTexte += Langue.T("Avant de ranger : les darks ! Couvrez le télescope (bouchon sur le tube), puis lancez.");
                NotifierToutChange();
                // Le téléphone ne sonne que si vous n'êtes pas devant l'écran
                // (un arrêt à la main, c'est que vous y êtes)
                if (FichiersPerdus) {
                    EnvoyerAlerte(Langue.T("Photos non enregistrees"), PhraseFichiersPerdus, true);
                } else if (!arretDemande) {
                    EnvoyerAlerte(complete ? Langue.T("Photos terminees - place aux darks") : Langue.T("Serie ecourtee - place aux darks"),
                        (complete ? "✅ " + faites + Langue.T(" photos finies ! ") : "⏹ " + faites + Langue.T(" photos sur ") + nbPhotosTotal + " (" + raisonArretAuto + "). ")
                        + Langue.T("🌡 Allez COUVRIR le télescope (bouchon sur le tube), puis validez « Lancer les darks » dans N.I.N.A."), true);
                }
                return;
            }

            // Darks finis, mais les flats avaient été remis à plus tard
            if (darksEnCours && ReprendreFlatsReportes(faites, erreur == null && !echecsPhotos)) { return; }

            phase = Phase.Terminee;
            RechaufferSiDiffere();
            string quoi = darksEnCours ? Langue.T("dark(s)") : Langue.T("photo(s)");

            if (centrageRate) {
                TitreBilan = Langue.T("❌ Série arrêtée : le centrage a échoué");
                ResumeBilan = Langue.T("Le télescope n'a pas pu être calé sur « ") + nomCibleEnCours + " ». "
                    + Langue.T("Plutôt que de photographier au mauvais endroit toute la nuit, la série a été arrêtée.\n")
                    + ConseilCentrage(centrageSerie, null);
                CouleurBilan = BrosseRouge;
            } else if (erreur != null) {
                TitreBilan = Langue.T("⚠ La série s'est arrêtée sur une erreur");
                ResumeBilan = faites + " " + quoi + Langue.T(" sur ") + nbPhotosTotal + Langue.T(".\nDétail technique : ") + erreur.Message;
                CouleurBilan = BrosseOrange;
            } else if (echecsPhotos) {
                // La caméra ne prenait plus de photos : sans la surveillance,
                // la boucle aurait « compté » toutes les photos restantes en
                // quelques secondes et annoncé une série réussie.
                TitreBilan = Langue.T("❌ Série interrompue : la caméra ne prenait plus de photos");
                ResumeBilan = faites + " " + quoi + Langue.T(" réellement pris sur ") + nbPhotosTotal + Langue.T(" prévus — ceux-là sont bien enregistrés.\n")
                    + Langue.T("Trois poses de suite ont échoué : caméra déconnectée (câble USB ? alimentation ?), ou refus de la caméra. ")
                    + Langue.T("Le détail est dans le journal de N.I.N.A.");
                CouleurBilan = BrosseRouge;
            } else if (!complete) {
                TitreBilan = darksEnCours ? Langue.T("⏹ Darks arrêtés") : Langue.T("⏹ Série arrêtée");
                ResumeBilan = faites > 0
                    ? faites + " " + quoi + Langue.T(" sur ") + nbPhotosTotal + Langue.T(" prévus. Tout est enregistré.")
                    : Langue.T("Aucune photo n'a été prise (") + nbPhotosTotal + Langue.T(" prévues).");
                if (!string.IsNullOrEmpty(raisonArretAuto)) { ResumeBilan += Langue.T("\nPourquoi : ") + raisonArretAuto + "."; }
                CouleurBilan = BrosseOrange;
            } else if (darksEnCours && nbLightsFaits < nbPhotosPrevues) {
                // Les darks sont tous là, mais il manque des photos : pas de
                // « nuit complète » (même phrase que sans darks)
                TitreBilan = Langue.T("⏹ Série arrêtée");
                ResumeBilan = nbLightsFaits + Langue.T(" photos sur ") + nbPhotosPrevues + Langue.T(" prévues sont dans la boîte, toutes enregistrées.")
                    + "\n+ " + faites + Langue.T(" darks.");
                CouleurBilan = BrosseOrange;
            } else if (darksEnCours) {
                TitreBilan = Langue.T("✅ Série complète !");
                ResumeBilan = nbLightsFaits + Langue.T(" photos de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + " s + "
                    + faites + Langue.T(" darks : la nuit est complète, l'empilement n'attend plus que vous. Bravo !");
                CouleurBilan = BrosseVert;
            } else {
                TitreBilan = Langue.T("✅ Série terminée !");
                ResumeBilan = faites + Langue.T(" photos de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + Langue.T(" s sont dans la boîte. Bravo !");
                CouleurBilan = BrosseVert;
            }

            CorrigerBilanSiFichiersPerdus(darksEnCours ? nbLightsFaits : faites, darksEnCours ? faites : 0);

            // Rappel pour les darks passés : lights + darks au bilan
            if (darksEnCours && nbLightsFaits > 0 && photosPerdues == 0 && (!complete || erreur != null)) {
                ResumeBilan += Langue.T("\n(Les ") + nbLightsFaits + Langue.T(" photos, elles, sont bien enregistrées.)");
            }
            ResumeBilan += PhraseFlatsBilan + PhrasePhotosVides;
            if (PhrasePhotosVides != "" && CouleurBilan == BrosseVert) { CouleurBilan = BrosseOrange; }

            // Le rapport de la nuit, enregistré à côté des photos
            GenererBilanNuit(darksEnCours ? nbLightsFaits : faites, darksEnCours ? faites : 0);
            NotifierToutChange();

            // Le téléphone est prévenu du dénouement (urgent si erreur)
            if (centrageRate) {
                EnvoyerAlerte(Langue.T("Serie arretee - centrage rate"),
                    Langue.T("❌ Centrage impossible sur « ") + nomCibleEnCours + Langue.T(" » : série arrêtée plutôt que de photographier au mauvais endroit. Suivi ? nuages ? buée ?"), true);
            } else if (erreur != null) {
                EnvoyerAlerte(Langue.T("Serie arretee sur une erreur"),
                    "⚠ " + faites + " " + quoi + Langue.T(" sur ") + nbPhotosTotal + Langue.T(". Erreur : ") + erreur.Message, true);
            } else if (echecsPhotos) {
                // (l'alerte urgente est déjà partie au moment de la détection)
                EnvoyerAlerte(Langue.T("Serie interrompue"),
                    Langue.T("❌ Bilan : ") + faites + " " + quoi + Langue.T(" réellement pris sur ") + nbPhotosTotal + Langue.T(". La caméra ne répondait plus."));
            } else if (FichiersPerdus) {
                EnvoyerAlerte(Langue.T("Photos non enregistrees"), PhraseFichiersPerdus, true);
            } else if (!complete) {
                EnvoyerAlerte(darksEnCours ? Langue.T("Darks arretes") : Langue.T("Serie arretee"),
                    "⏹ " + faites + " " + quoi + Langue.T(" sur ") + nbPhotosTotal + Langue.T(" prévus.")
                    + (string.IsNullOrEmpty(raisonArretAuto) ? "" : " (" + raisonArretAuto + ")"));
            } else if (darksEnCours) {
                EnvoyerAlerte(Langue.T("Nuit complete"),
                    "✅ " + nbLightsFaits + Langue.T(" photos + ") + faites + Langue.T(" darks. Vous pouvez ranger le matériel, bravo !"));
            } else {
                EnvoyerAlerte(Langue.T("Serie terminee"),
                    "✅ " + faites + Langue.T(" photos de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + Langue.T(" s dans la boîte. Bravo !"));
            }
        }
    }
}
