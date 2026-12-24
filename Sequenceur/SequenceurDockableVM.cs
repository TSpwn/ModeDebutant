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

    /// <summary>
    /// Le "cerveau" du panneau « Séquenceur simplifié ».
    ///
    /// Principe de fonctionnement :
    /// 1. L'utilisateur choisit (au besoin) une cible par son nom : on la
    ///    cherche dans la base d'objets du ciel livrée avec N.I.N.A., puis
    ///    un bouton pointe le télescope dessus (GoTo).
    /// 2. Il règle trois chiffres : nombre de photos, temps de pose, gain.
    /// 3. Le bouton GO fabrique une vraie séquence pour le séquenceur avancé
    ///    de N.I.N.A. (via son interface publique ISequenceMediator) et la
    ///    lance. N.I.N.A. fait ensuite tout le travail : c'est exactement
    ///    comme si la séquence avait été construite à la main dans l'onglet
    ///    séquenceur, mais sans le labyrinthe de réglages.
    /// 4. Pendant la série : avancement (photo x sur N), vignette de la
    ///    dernière photo et qualité de mise au point (nombre d'étoiles + HFR).
    /// </summary>
    [Export(typeof(IDockableVM))]
    public partial class SequenceurDockableVM : DockableVM {

        // (profileService : hérité de la classe de base de N.I.N.A.)
        private readonly ISequenceMediator sequenceMediator;
        private readonly ICameraMediator cameraMediator;
        private readonly ITelescopeMediator telescopeMediator;
        private readonly IGuiderMediator guiderMediator;
        private readonly IImagingMediator imagingMediator;
        private readonly IImageSaveMediator imageSaveMediator;
        private readonly IImageHistoryVM imageHistoryVM;
        private readonly IFilterWheelMediator filterWheelMediator;
        private readonly IFocuserMediator focuserMediator;
        private readonly IApplicationStatusMediator applicationStatusMediator;
        private readonly IMeridianFlipVMFactory meridianFlipVMFactory;
        private readonly INighttimeCalculator nighttimeCalculator;
        private readonly IFramingAssistantVM framingAssistantVM;
        private readonly IApplicationMediator applicationMediator;
        private readonly IPlanetariumFactory planetariumFactory;
        private readonly IDomeMediator domeMediator;
        private readonly IDomeFollower domeFollower;
        private readonly IPlateSolverFactory plateSolverFactory;
        private readonly IWindowServiceFactory windowServiceFactory;
        private readonly FabriqueInstructions fabrique; // 3.2 et 3.3 : voir FabriqueInstructions.cs
        private readonly IAutoFocusVMFactory autoFocusVMFactory;
        private readonly IFlatDeviceMediator flatDeviceMediator;

        // Coffre à réglages fourni par N.I.N.A. : mémorise nos options
        // dans le profil actif, d'une session à l'autre
        private readonly PluginOptionsAccessor reglages;

        // Les phases possibles de notre écran. AttenteDarks = les photos
        // sont finies, on attend que l'utilisateur couvre le télescope
        // avant d'enchaîner les darks (AttenteFlats : pose l'écran lumineux).
        private enum Phase { Preparation, EnCours, AttenteDarks, AttenteFlats, Terminee }
        private Phase phase = Phase.Preparation;

        // La boucle « répéter N fois » de la séquence en cours : on la garde
        // sous la main pour afficher l'avancement (elle compte elle-même)
        private LoopCondition boucle;
        private int nbPhotosTotal;
        private double poseSecondesEnCours;
        private bool arretDemande;

        // Mémoire de la série en cours, pour fabriquer des darks IDENTIQUES
        // (même pose, même gain...) et pour le bilan final
        private int gainEnCours;
        private int offsetEnCours;
        private short binningEnCours;
        private string nomCibleEnCours = "";
        private bool darksEnCours; // true = la série actuelle, ce sont les darks
        private int nbLightsFaits; // photos "utiles" prises avant les darks
        private DateTime serieDebut; // pour la durée totale au bilan

        // Les titres de nos deux séquences : N.I.N.A. les recopie dans chaque
        // fichier enregistré, ce qui permet de reconnaître NOS photos
        private const string TitreSequencePhotos = "Série simplifiée (Mode Débutant)";
        private const string TitreSequenceDarks = "Darks (Mode Débutant)";

        // Le centrage de la série : gardé pour savoir, à la fin, si c'est
        // LUI qui a arrêté la série (null = pas de centrage dans la série)
        private CentrageAssiste centrageSerie;

        // Refroidissement + darks : on ne réchauffe la caméra qu'APRÈS les
        // darks (ils doivent être pris à la même température que les photos).
        // true = un réchauffement est dû à la fin de la séance.
        private bool rechauffementDiffere;
        private CancellationTokenSource rechauffementArret;
        private Task rechauffement = Task.CompletedTask; // celui qui tourne en arrière-plan

        // Le carnet de notes de la nuit : une ligne par photo analysée
        // (étoiles, netteté, verdict) — la matière du bilan de fin de nuit
        private sealed class NotePhoto {
            public DateTime Heure;
            public int Etoiles;
            public double Hfr;
            public int Niveau; // 0 = validée, 1 = à surveiller, 2 = problème
        }
        private readonly List<NotePhoto> carnetNuit = new List<NotePhoto>();

        // Le carnet est écrit depuis le fil d'analyse des images et lu depuis
        // l'interface (bilan) : ce verrou évite qu'ils se marchent dessus
        private readonly object verrouCarnet = new object();

        // Marge par photo pour estimer la durée (téléchargement, dithering...)
        private const double MargeParPhotoSecondes = 5.0;

        /// <summary>Qui se sert du matériel en ce moment (partagé avec l'alignement et « Ma soirée »).</summary>
        public OccupationMateriel Occupation { get; }

        [ImportingConstructor]
        public SequenceurDockableVM(
            IProfileService profileService,
            ISequenceMediator sequenceMediator,
            ICameraMediator cameraMediator,
            ITelescopeMediator telescopeMediator,
            IGuiderMediator guiderMediator,
            IImagingMediator imagingMediator,
            IImageSaveMediator imageSaveMediator,
            IImageHistoryVM imageHistoryVM,
            IFilterWheelMediator filterWheelMediator,
            IFocuserMediator focuserMediator,
            IApplicationStatusMediator applicationStatusMediator,
            IMeridianFlipVMFactory meridianFlipVMFactory,
            INighttimeCalculator nighttimeCalculator,
            IFramingAssistantVM framingAssistantVM,
            IApplicationMediator applicationMediator,
            IPlanetariumFactory planetariumFactory,
            IDomeMediator domeMediator,
            IDomeFollower domeFollower,
            IPlateSolverFactory plateSolverFactory,
            IWindowServiceFactory windowServiceFactory,
            FabriqueInstructions fabrique,
            IAutoFocusVMFactory autoFocusVMFactory,
            IFlatDeviceMediator flatDeviceMediator,
            OccupationMateriel occupation) : base(profileService) {
            Occupation = occupation;
            occupation.Declarer("sequenceur", OccupationActuelle);
            this.sequenceMediator = sequenceMediator;
            this.cameraMediator = cameraMediator;
            this.telescopeMediator = telescopeMediator;
            this.guiderMediator = guiderMediator;
            this.imagingMediator = imagingMediator;
            this.imageSaveMediator = imageSaveMediator;
            this.imageHistoryVM = imageHistoryVM;
            this.filterWheelMediator = filterWheelMediator;
            this.focuserMediator = focuserMediator;
            this.applicationStatusMediator = applicationStatusMediator;
            this.meridianFlipVMFactory = meridianFlipVMFactory;
            this.nighttimeCalculator = nighttimeCalculator;
            this.framingAssistantVM = framingAssistantVM;
            this.applicationMediator = applicationMediator;
            this.planetariumFactory = planetariumFactory;
            this.domeMediator = domeMediator;
            this.domeFollower = domeFollower;
            this.plateSolverFactory = plateSolverFactory;
            this.windowServiceFactory = windowServiceFactory;
            this.fabrique = fabrique;
            this.autoFocusVMFactory = autoFocusVMFactory;
            this.flatDeviceMediator = flatDeviceMediator;

            reglages = new PluginOptionsAccessor(profileService, Guid.Parse("3d87e151-d363-4708-bce9-5db3356abccc"));

            // À chaque image capturée puis traitée par N.I.N.A., on reçoit une
            // version affichable : vignette + qualité de mise au point
            imagingMediator.ImagePrepared += QuandImagePrete;

            // Et à chaque fichier réellement ÉCRIT sur le disque : le vrai
            // dossier des photos, et un signe de vie pour la surveillance
            imageSaveMediator.ImageSaved += QuandImageEnregistree;

            Title = Langue.T("Séquenceur simplifié");
            Langue.Suivre(this);

            // Icône de l'en-tête : un appareil photo stylisé (boîtier +
            // objectif + déclencheur), dessiné en "chemins" vectoriels
            var icone = new GeometryGroup();
            icone.Children.Add(Geometry.Parse("M 10,30 L 30,30 L 38,18 L 62,18 L 70,30 L 90,30 L 90,85 L 10,85 Z"));
            icone.Children.Add(Geometry.Parse("M 50,38 A 18,18 0 1 0 50,74 A 18,18 0 1 0 50,38 Z M 50,46 A 10,10 0 1 1 50,66 A 10,10 0 1 1 50,46 Z"));
            icone.Children.Add(Geometry.Parse("M 74,36 L 84,36 L 84,44 L 74,44 Z"));
            icone.Freeze();
            ImageGeometry = icone;

            RechercherCommand = new CommandeAsync(Rechercher);
            PointerCommand = new CommandeAsync(Pointer);
            DemarrerCommand = new CommandeAsync(Demarrer);
            AnnulerPointageCommand = new CommandeSimple(AnnulerPointage);
            OuvrirDossierCommand = new CommandeSimple(OuvrirDossier);
            ArreterCommand = new CommandeSimple(Arreter);
            NouvelleSerieCommand = new CommandeSimple(NouvelleSerie);
            MoinsDixCommand = new CommandeSimple(() => AjusterPhotos(-10));
            MoinsUnCommand = new CommandeSimple(() => AjusterPhotos(-1));
            PlusUnCommand = new CommandeSimple(() => AjusterPhotos(+1));
            PlusDixCommand = new CommandeSimple(() => AjusterPhotos(+10));
            FinirApresCommand = new CommandeSimple(() => AjusterPhotos(0, finirApres: true));
            VoirSequenceurCommand = new CommandeSimple(VoirSequenceur);
            LancerDarksCommand = new CommandeAsync(LancerDarks);
            PasserDarksCommand = new CommandeSimple(PasserDarks);
            PreparerCommandesFlats();
            OuvrirBilanCommand = new CommandeSimple(OuvrirBilan);
            GenererBilanCommand = new CommandeSimple(GenererBilanMaintenant);
            NouvelleSessionCommand = new CommandeSimple(NouvelleSession);
            TesterAlerteCommand = new CommandeAsync(TesterAlerte);
            ProposerCiblesCommand = new CommandeAsync(ProposerCibles);
            ActualiserMeteoCommand = new CommandeAsync(ChargerMeteo);

            // La météo de la nuit se charge au démarrage (en tâche de fond,
            // échec silencieux) et se recharge si la position change, ou si
            // l'on change de profil (voir SequenceurFermeture.cs)
            _ = ChargerMeteo();
            profileService.LocationChanged += QuandLieuChange;
            profileService.ProfileChanged += QuandProfilChange;

            // « Obtenir ma photo », une fois la série finie (SequenceurTraitement.cs)
            PreparerTraitement();

            // Le tableau de bord « tout est prêt ? » se rafraîchit en continu
            DemarrerTableauBord();

            // La fenêtre « Ma soirée » lit l'état des deux panneaux
            ModeDebutant.Soiree.SoireeLien.Enregistrer(this, applicationMediator, cameraMediator, telescopeMediator, profileService);
        }

        // ------------------------------------------------------------------
        // Pendant la série : avancement
        // ------------------------------------------------------------------

        /// <summary>Nombre de photos RÉELLEMENT prises (compteur de
        /// l'instruction de prise de vue, pas celui de la boucle).</summary>
        public int PhotosFaites { get; private set; }

        public int NbPhotosTotal => nbPhotosTotal;

        /// <summary>
        /// Le grand chiffre de l'écran. Pendant les darks ou les flats, il les compte ; une fois
        /// tout terminé, il revient aux PHOTOS (sinon « 3 / 3 photos » après 60 photos et 3 darks).
        /// </summary>
        public string CompteurTexte => !EnCours && nbLightsFaits > 0 && nbPhotosPrevues > 0
            ? nbLightsFaits + " / " + nbPhotosPrevues
            : PhotosFaites + " / " + nbPhotosTotal;

        public string ProgressionTexte => (flatsEnCours ? Langue.T("Flat ") : darksEnCours ? Langue.T("Dark ") : Langue.T("Photo ")) + Math.Min(PhotosFaites + 1, nbPhotosTotal)
            + Langue.T(" sur ") + nbPhotosTotal + "  (" + PhotosFaites + Langue.T(" déjà ") + (Langue.EnAnglais ? "taken" : PhotosFaites > 1 ? "pris" + (CalibrationEnCours ? "" : "es") : "pris" + (CalibrationEnCours ? "" : "e")) + ")";

        public string TempsRestantTexte {
            get {
                if (flatsEnCours) { return TempsRestantFlats; }
                // Dès que deux photos sont faites, on se fie au rythme RÉEL
                // (téléchargement, dithering, recentrages compris) plutôt
                // qu'à l'estimation « pose + 5 s »
                double parPhoto = cadenceSecondes > 0
                    ? Math.Max(cadenceSecondes, poseSecondesEnCours)
                    : poseSecondesEnCours + MargeParPhotoSecondes;
                int restantes = raisonSecurite != "" ? 1 : nbPhotosTotal - PhotosFaites; // écourtée : la photo en cours, c'est tout
                double resteSecondes = Math.Max(0, restantes * parPhoto);
                var reste = TimeSpan.FromSeconds(resteSecondes);
                // La surveillance peut arrêter la série avant : on annonce la vraie fin
                int? arret = ArretAvant(reste.TotalMinutes, out string raison);
                if (arret != null) { reste = TimeSpan.FromMinutes(arret.Value); }
                return Langue.T("Il reste environ ") + FormatDuree(reste < TimeSpan.Zero ? TimeSpan.Zero : reste)
                    + Langue.T(" (fin vers ") + CalculsNuit.HeureDans(DateTime.Now, reste.TotalMinutes).ToString(Langue.FormatHeure) + (arret != null ? ", " + raison : "") + ")";
            }
        }

        /// <summary>Ce qui est actif pendant la série (dithering, méridien...).</summary>
        public string NotesSerie { get; private set; } = "";

        // (QuandProgression, qui tient ce compteur à jour, est dans
        // SequenceurSurveillance.cs avec le reste de la surveillance.)

        // ------------------------------------------------------------------
        // Boutons Arrêter / Nouvelle série / Voir le séquenceur
        // ------------------------------------------------------------------

        public ICommand ArreterCommand { get; }
        public ICommand NouvelleSerieCommand { get; }
        public ICommand VoirSequenceurCommand { get; }

        // Entre le clic sur ARRÊTER et l'arrêt réel, N.I.N.A. peut mettre
        // quelques secondes (téléchargement de la photo en cours) : sans
        // retour visuel, on recliquait en se demandant si ça avait marché
        private bool arretEnCours;

        public string TexteBoutonArret => arretEnCours
            ? Langue.T("⏳  Arrêt en cours…")
            : (flatsEnCours ? Langue.T("■  ARRÊTER LES FLATS") : darksEnCours ? Langue.T("■  ARRÊTER LES DARKS") : Langue.T("■  ARRÊTER LA SÉRIE"));

        private void Arreter() {
            if (phase != Phase.EnCours) { return; }
            arretDemande = true;
            arretEnCours = true;
            RaisePropertyChanged(nameof(TexteBoutonArret));
            try {
                sequenceMediator.CancelAdvancedSequence();
                // La fin réelle est signalée par le retour de
                // StartAdvancedSequence (dans Demarrer), qui fait le bilan.
                ArreterLaMontureAussi();
            } catch (Exception ex) {
                ArreterLaMontureAussi();
                _ = TerminerSerie(ex);
            }
        }

        /// <summary>
        /// Annuler la séquence n'arrête que l'attente de N.I.N.A. : un
        /// déplacement ou un parcage commencé irait jusqu'au bout. On le dit
        /// donc à la monture elle-même. (Pendant les darks et les flats elle
        /// ne bouge pas : rien à arrêter.)
        /// </summary>
        private void ArreterLaMontureAussi() {
            if (darksEnCours || flatsEnCours) { return; }
            var monture = telescopeMediator.GetInfo();
            if (monture.Connected && !monture.AtPark) { ArretMonture.Ordonner(telescopeMediator, "bouton ARRETER"); }
        }

        private CenterAfterDriftTrigger declencheurDerive;
        private bool deriveAlerteEnvoyee;

        /// <summary>
        /// À chaque contrôle, N.I.N.A. publie la dérive mesurée
        /// (LastDistanceArcMinutes). On l'affiche, et au-delà du seuil
        /// d'alerte on prévient le téléphone (une fois par série) : une dérive
        /// pareille, c'est un suivi arrêté ou une monture qui a bougé.
        /// </summary>
        private void QuandDeriveMesuree(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(CenterAfterDriftTrigger.LastDistanceArcMinutes) || declencheurDerive == null) { return; }
            try {
                double d = declencheurDerive.LastDistanceArcMinutes;
                if (double.IsNaN(d) || d < 0) { return; }
                derniereActivite = DateTime.UtcNow;
                double seuil = DoubleOuDefaut(DeriveMaxTexte, 15);
                double alerte = DoubleOuDefaut(DeriveAlerteTexte, 60);

                DeriveMesureeTexte = Langue.T("🎯 Dérive mesurée : ") + d.ToString("0.0", Langue.Culture) + Langue.T("′ à ") + DateTime.Now.ToString(Langue.FormatHeure)
                    + (d >= alerte ? Langue.T("  ❌ ANORMAL (suivi arrêté ? monture qui a bougé ?)")
                       : d >= seuil ? Langue.T("  → recentrage") : "  ✅");
                RaisePropertyChanged(nameof(DeriveMesureeTexte));

                if (d >= alerte && !deriveAlerteEnvoyee) {
                    deriveAlerteEnvoyee = true;
                    EnvoyerAlerte(Langue.T("Derive anormale"),
                        Langue.T("❌ La cible a dérivé de ") + d.ToString("0") + Langue.T("′ (seuil d'alerte ") + alerte.ToString("0")
                        + Langue.T("′). Ce n'est pas une dérive normale : suivi arrêté, monture qui a glissé, câble accroché ? N.I.N.A. tente de recentrer."), true);
                }
            } catch (Exception ex) { /* l'affichage de la dérive est un bonus */ ErreurIgnoree.Noter("afficher la dérive mesurée", ex); }
        }

        public ICommand MoinsDixCommand { get; }
        public ICommand MoinsUnCommand { get; }
        public ICommand PlusUnCommand { get; }
        public ICommand PlusDixCommand { get; }
        public ICommand FinirApresCommand { get; }

        /// <summary>
        /// Change le nombre de photos EN COURS de série : la boucle de
        /// N.I.N.A. relit Iterations avant chaque photo. Plancher = la photo
        /// en cours (jamais interrompue). Réduire au plancher = « finir après
        /// celle-ci » : la série se termine proprement, darks compris.
        /// </summary>
        private void AjusterPhotos(int delta, bool finirApres = false) {
            if (phase != Phase.EnCours || boucle == null) { return; }
            // Trois échecs de suite, ou dernière photo déjà faite : la boucle
            // est finie (monture en route vers le parking…), rien ne la
            // rallongera. Mieux vaut ne rien changer que promettre des photos.
            if (echecsPhotos || PhotosFaites >= nbPhotosTotal || boucle.CompletedIterations >= boucle.Iterations) { return; }
            int plancher = PhotosFaites + 1;
            if (raisonSecurite != "") {
                // La surveillance finissait la série : c'est l'utilisateur
                // qui décide, on ne la recoupe pas derrière lui
                if (finirApres || delta < 0) { return; }
                raisonSecurite = "";
                // (arrêtée faute d'étoiles, la série garde sa fenêtre de ciel)
                if (arretParFenetre) { fenetreIgnoree = true; }
                pauseCielDepuis = default;
                DireSecurite("");
                ReveillerMateriel();
            }
            int nouveau = finirApres ? plancher : Math.Max(plancher, nbPhotosTotal + delta);
            // La boucle de N.I.N.A. compte en TOURS, tours ratés compris :
            // on les ajoute pour viser le bon nombre de photos réelles
            boucle.Iterations = nouveau + toursRates;
            nbPhotosTotal = nouveau;
            finApresPhoto = nouveau == plancher; // une pause en cours n'a plus de raison d'être
            RaisePropertyChanged(nameof(NbPhotosTotal));
            RaisePropertyChanged(nameof(ProgressionTexte));
            RaisePropertyChanged(nameof(TempsRestantTexte));
        }

        private void NouvelleSerie() {
            phase = Phase.Preparation;
            Avertissement = "";
            soucisAffiches = "";
            _ = ChargerMeteo(); // prévisions toutes fraîches pour la suite
            NotifierToutChange();
        }

        /// <summary>Ouvre l'onglet du séquenceur avancé : la séquence générée
        /// s'y affiche en entier — une bonne façon d'apprendre !</summary>
        private void VoirSequenceur() {
            try { sequenceMediator.SwitchToAdvancedView(); } catch (Exception ex) { ErreurIgnoree.Noter("ouvrir le séquenceur avancé", ex); }
        }

        // ------------------------------------------------------------------
        // Propriétés affichées par l'écran
        // ------------------------------------------------------------------

        public bool EnPreparation => phase == Phase.Preparation;
        public bool EnCours => phase == Phase.EnCours;
        public bool EnAttenteDarks => phase == Phase.AttenteDarks;
        public bool EstTerminee => phase == Phase.Terminee;

        /// <summary>Le pied de panneau (LANCER / ARRÊTER) n'existe que
        /// dans les phases qui ont un gros bouton.</summary>
        public bool PiedVisible => phase == Phase.Preparation || phase == Phase.EnCours;

        /// <summary>Titre de la phase active : photos, flats ou darks.</summary>
        public string TitreEnCours => flatsEnCours ? Langue.T("💡  Flats en cours… (écran lumineux sur le tube)") : darksEnCours ? Langue.T("🌡️  Darks en cours… (télescope couvert)") : Langue.T("📷  Série en cours…");

        /// <summary>Message d'alerte affiché en orange (vide = pas d'alerte).</summary>
        public string Avertissement { get; private set; } = "";

        public string TitreBilan { get; private set; } = "";
        public string ResumeBilan { get; private set; } = "";
        public Brush CouleurBilan { get; private set; } = BrosseVert;

        /// <summary>Prévient l'écran que les valeurs ont changé.</summary>
        private void NotifierToutChange() {
            PrevenirTraitement();
            RaisePropertyChanged(string.Empty); // chaîne vide = "tout a changé"
        }

        private static readonly Brush BrosseVert = CreerBrosse(46, 125, 50);
        private static readonly Brush BrosseOrange = CreerBrosse(230, 145, 10);
        private static readonly Brush BrosseRouge = CreerBrosse(198, 40, 40);

        // Teintes claires pour du TEXTE sur le fond sombre de N.I.N.A.
        private static readonly Brush BrosseVertClair = CreerBrosse(129, 199, 132);
        private static readonly Brush BrosseOrangeClair = CreerBrosse(255, 183, 77);
        private static readonly Brush BrosseRougeClair = CreerBrosse(229, 115, 115);
        private static readonly Brush BrosseGriseClair = CreerBrosse(160, 160, 160);

        private static Brush CreerBrosse(byte r, byte g, byte b) {
            var brosse = new SolidColorBrush(Color.FromRgb(r, g, b));
            brosse.Freeze();
            return brosse;
        }
    }

    /// <summary>
    /// Un objet du ciel trouvé par la recherche, avec tout ce qu'il faut
    /// pour l'afficher joliment et pointer le télescope dessus.
    /// </summary>
    public class CibleTrouvee : BaseINPC {

        public CibleTrouvee(DeepSkyObject objet, Angle latitude, Angle longitude, double altitudeMetres, string complement = null) {
            // Le nom principal + le premier surnom connu (ex : M 31 possède
            // aussi le nom « Andromeda Galaxy »)
            Nom = objet.Name;
            NomCatalogue = objet.Name;
            var surnoms = objet.AlsoKnownAs;
            if (surnoms != null) {
                foreach (var surnom in surnoms) {
                    if (!string.Equals(surnom, Nom, StringComparison.OrdinalIgnoreCase)) {
                        Nom += " — " + surnom;
                        break;
                    }
                }
            }

            Coordonnees = objet.Coordinates;
            Genre = ApercuCible.Lire(objet.DSOType);

            // L'objet est-il au-dessus de l'horizon en ce moment ?
            var topo = objet.Coordinates.Transform(latitude, longitude, altitudeMetres);
            double hauteur = topo.Altitude.Degree;
            EstVisible = hauteur > 0;

            Description = Nom;
            if (objet.Magnitude.HasValue) {
                Description += Langue.T("  ·  magnitude ") + objet.Magnitude.Value.ToString("0.0", Langue.Culture);
            }
            Description += EstVisible
                ? Langue.T("  ·  ✅ visible (à ") + hauteur.ToString("0") + Langue.T("° de haut)")
                : Langue.T("  ·  🚫 sous l'horizon en ce moment");

            // Ligne enrichie pour les suggestions (« au mieux 62° vers 23h »)
            if (!string.IsNullOrEmpty(complement)) {
                Description += "  ·  " + complement;
            }

            Resume = Resumer(hauteur, complement);
        }

        /// <summary>
        /// Une seule ligne courte : « 63° de haut · au mieux 70° vers 02h ».
        /// Le complément peut contenir plusieurs morceaux séparés par « · » ;
        /// seul le premier dit QUAND photographier, c'est lui qu'on garde.
        /// </summary>
        private static string Resumer(double hauteur, string complement) {
            string resume = hauteur > 0 ? hauteur.ToString("0") + Langue.T("° de haut") : Langue.T("sous l'horizon pour l'instant");

            string quand = (complement ?? "").Split(new[] { "  ·  " }, StringSplitOptions.None)[0].Trim();
            if (!quand.StartsWith("🌟") && !quand.StartsWith("🏠") && !quand.StartsWith("🚫")) { return resume; }

            quand = quand.Substring(2).Trim();                       // ces signes occupent deux caractères
            if (quand.EndsWith(")")) { quand = quand.Substring(0, quand.LastIndexOf('(')).Trim(); } // la durée : un détail
            return resume + " · " + quand;
        }

        /// <summary>Nom lisible : « M 31 — Andromeda Galaxy ».</summary>
        public string Nom { get; }

        /// <summary>
        /// Nom de catalogue seul : « M 31 ». C'est lui qui part dans les
        /// fichiers (mot-clé FITS OBJECT, lu par OSC Studio sous Siril) : le
        /// tiret de « M 81 — Bode's Galaxy » y devenait « ? » (FITS = ASCII).
        /// </summary>
        public string NomCatalogue { get; }

        /// <summary>La ligne affichée dans la liste des résultats.</summary>
        public string Description { get; private set; }

        /// <summary>La même chose en quelques mots, pour l'écran « Ma soirée ».</summary>
        public string Resume { get; private set; }

        /// <summary>Galaxie, nébuleuse, amas…</summary>
        public ApercuCible.Genre Genre { get; }

        /// <summary>Un dessin de ce genre d'objet (voir ApercuCible.cs).</summary>
        public System.Windows.Media.ImageSource Apercu => ApercuCible.Pour(NomCatalogue, Genre);

        /// <summary>La langue vient de changer (voir PhrasesGardees.cs). Le nom de l'objet, lui, reste.</summary>
        internal void Retraduire() {
            Description = Nom + PhrasesGardees.Retraduire(Description.Substring(Nom.Length));
            Resume = PhrasesGardees.Retraduire(Resume);
            RaisePropertyChanged(string.Empty);
        }

        /// <summary>Position dans le ciel (J2000), prête pour le GoTo.</summary>
        public Coordinates Coordonnees { get; }

        /// <summary>Au-dessus de l'horizon en ce moment ?</summary>
        public bool EstVisible { get; }
    }

    /// <summary>Une ligne du tableau de bord « Tout est prêt ? ».</summary>
    public class LigneEtat {

        public LigneEtat(string texte, Brush couleur) {
            Texte = texte;
            Couleur = couleur;
        }

        /// <summary>Le nom de la ligne pour un lecteur d'écran.</summary>
        public override string ToString() => Texte;

        public string Texte { get; }
        public Brush Couleur { get; }
    }
}
