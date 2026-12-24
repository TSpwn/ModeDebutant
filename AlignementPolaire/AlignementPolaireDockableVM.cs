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

    /// <summary>
    /// Le "cerveau" du panneau « Alignement polaire simplifié ».
    ///
    /// Principe de fonctionnement :
    /// 1. Ce panneau s'abonne à la "radio interne" de N.I.N.A. sur le canal
    ///    où TPPA publie son erreur d'alignement en continu (toutes les
    ///    quelques secondes pendant la phase d'ajustement des vis).
    /// 2. À chaque message reçu, on traduit les degrés techniques en consignes
    ///    simples : quelle vis, quel sens, quelle ampleur, quelle couleur.
    /// 3. L'écran (le fichier .xaml associé) se contente d'afficher ces
    ///    propriétés — c'est le fonctionnement standard de WPF : le "cerveau"
    ///    expose des valeurs, l'écran s'y "branche" (binding).
    ///
    /// [Export(typeof(IDockableVM))] = la "prise" qui dit à N.I.N.A. :
    /// « j'apporte un panneau pour l'onglet imagerie ».
    /// </summary>
    [Export(typeof(IDockableVM))]
    public partial class AlignementPolaireDockableVM : DockableVM, ISubscriber {

        // Les canaux radio de TPPA (noms exacts relevés dans son code)
        private const string CanalErreur = "PolarAlignmentPlugin_PolarAlignment_AlignmentError";
        private const string CanalProgression = "PolarAlignmentPlugin_PolarAlignment_Progress";

        private readonly IMessageBroker messageBroker;
        private readonly ICameraMediator cameraMediator;
        private readonly ITelescopeMediator telescopeMediator;
        private readonly IImagingMediator imagingMediator;

        // Chien de garde : vérifie régulièrement que TPPA donne signe de vie
        // après un démarrage (sinon on prévient au lieu d'attendre en silence)
        private readonly System.Timers.Timer chienDeGarde;
        private DateTime demarreLe;
        private bool tppaADonneSigneDeVie;

        // Dernier message reçu de TPPA (avancement OU mesure), dernière MESURE
        // reçue, et sa valeur. TPPA ne prévient pas quand il s'arrête : c'est
        // son silence qui nous l'apprend. Et pendant qu'on tourne les vis, il
        // faut savoir si les chiffres affichés sont frais.
        private DateTime dernierSigneTppa = DateTime.MinValue;
        private DateTime derniereMesureLe = DateTime.MinValue;
        private double derniereErreurArcmin = double.NaN;
        private static readonly TimeSpan SilenceMesure = TimeSpan.FromSeconds(120);
        private const double SilenceAjustementSecondes = 90;

        // Échecs de résolution annoncés par TPPA, à la suite. Remis à zéro dès
        // qu'une mesure d'erreur arrive (seul signal fiable de réussite).
        private int echecsConsecutifs;
        private const int SeuilAlerteEchecs = 3;

        // Coffre à réglages fourni par N.I.N.A. : mémorise nos options
        // dans le profil actif, d'une session à l'autre
        private readonly PluginOptionsAccessor reglages;

        // Les trois phases possibles de notre écran
        private enum Phase { Attente, Mesure, Ajustement }
        private Phase phase = Phase.Attente;

        // ---- Ce que la fenêtre « Ma soirée » a besoin de savoir ----

        public ICommand OuvrirSoireeCommand { get; }

        /// <summary>Onglet affiché (0 Préparer, 1 Mise au point, 2 Aligner…) :
        /// « Ma soirée » s'en sert pour vous amener au bon endroit.</summary>
        public int OngletIndex {
            get => ongletIndex;
            set { ongletIndex = value; RaisePropertyChanged(); }
        }
        private int ongletIndex;

        /// <summary>Fin de la dernière aide à la mise au point (null = jamais).</summary>
        public DateTime? MiseAuPointFaiteLe { get; private set; }
        /// <summary>Meilleure netteté (HFR) obtenue pendant ce réglage.</summary>
        public double MeilleurHfrMiseAuPoint { get; private set; } = double.NaN;

        /// <summary>Fin du dernier alignement mené jusqu'aux vis (null = jamais).</summary>
        public DateTime? AlignementTermineLe { get; private set; }
        /// <summary>Erreur restante à ce moment-là, en minutes d'arc.</summary>
        public double ErreurFinaleAlignement { get; private set; } = double.NaN;
        public bool AlignementReussi => !double.IsNaN(ErreurFinaleAlignement) && ErreurFinaleAlignement <= ToleranceArcmin;

        private readonly OccupationMateriel occupation;

        /// <summary>Ce que fait ce panneau, pour les autres écrans (voir OccupationMateriel).</summary>
        private string OccupationActuelle() =>
            AlignementOccupe ? Langue.T("l'alignement polaire")
            : TestChargeEnCours ? Langue.T("le test de la monture")
            : VerificationEnCours ? Langue.T("la vérification générale")
            : modeReglage ? Langue.T("la mise au point")
            : deparquageEnCours ? Langue.T("le déparquage de la monture")
            : "";

        [ImportingConstructor]
        public AlignementPolaireDockableVM(IProfileService profileService, IMessageBroker messageBroker, IImagingMediator imagingMediator, ICameraMediator cameraMediator, ITelescopeMediator telescopeMediator,
            OccupationMateriel occupation) : base(profileService) {
            this.occupation = occupation;
            occupation.Declarer("alignement", OccupationActuelle);
            this.messageBroker = messageBroker;
            this.cameraMediator = cameraMediator;
            this.telescopeMediator = telescopeMediator;
            this.imagingMediator = imagingMediator;

            // Toutes les 5 secondes, le chien de garde vérifie si TPPA répond
            chienDeGarde = new System.Timers.Timer(5000) { AutoReset = true };
            chienDeGarde.Elapsed += VerifierSigneDeVie;
            chienDeGarde.Start();

            // À chaque image capturée puis traitée par N.I.N.A. (dont celles
            // de TPPA), on reçoit une version affichable : on la garde pour
            // la montrer dans notre panneau
            imagingMediator.ImagePrepared += QuandImagePrete;

            // Le coffre à réglages est identifié par le GUID de notre plugin
            reglages = new PluginOptionsAccessor(profileService, Guid.Parse("3d87e151-d363-4708-bce9-5db3356abccc"));

            // Titre affiché dans l'en-tête du panneau et dans la liste des panneaux
            Title = Langue.T("Alignement polaire simplifié");
            Langue.Suivre(this);

            // Icône de l'en-tête : une simple cible (deux cercles + croix),
            // dessinée en "chemins" vectoriels
            var icone = new GeometryGroup();
            icone.Children.Add(Geometry.Parse("M 50,10 A 40,40 0 1 0 50,90 A 40,40 0 1 0 50,10 Z M 50,30 A 20,20 0 1 0 50,70 A 20,20 0 1 0 50,30 Z"));
            icone.Children.Add(Geometry.Parse("M 47,0 L 53,0 L 53,20 L 47,20 Z M 47,80 L 53,80 L 53,100 L 47,100 Z M 0,47 L 20,47 L 20,53 L 0,53 Z M 80,47 L 100,47 L 100,53 L 80,53 Z"));
            icone.Freeze();
            ImageGeometry = icone;

            // On se branche sur la radio : erreurs d'alignement + avancement
            messageBroker.Subscribe(CanalErreur, this);
            messageBroker.Subscribe(CanalProgression, this);

            // Toutes les commandes passent par Commandes.cs : une exception
            // dans un clic part au journal et en notification, au lieu de
            // faire tomber N.I.N.A.
            DemarrerCommand = new CommandeAsync(Demarrer);
            ArreterCommand = new CommandeAsync(Arreter);
            OuvrirModificationPositionCommand = new CommandeSimple(OuvrirModificationPosition);
            EnregistrerPositionCommand = new CommandeSimple(EnregistrerPosition);
            LocaliserParInternetCommand = new CommandeSimple(LocaliserParInternet);
            OuvrirModificationMaterielCommand = new CommandeSimple(OuvrirModificationMateriel);
            EnregistrerMaterielCommand = new CommandeSimple(EnregistrerMateriel);
            CommencerReglageCommand = new CommandeAsync(CommencerReglage);
            ArreterReglageCommand = new CommandeSimple(ArreterReglage);
            TestChargeCommand = new CommandeAsync(() => LancerTestCharge(TestCharge.Normal()));
            TestChargeDurCommand = new CommandeAsync(() => LancerTestCharge(TestCharge.Dur()));
            VerifierSuiviCommand = new CommandeAsync(() => LancerTestCharge(TestCharge.VerificationSuivi()));
            VerificationGeneraleCommand = new CommandeAsync(LancerVerificationGenerale);
            AllerSequenceurCommand = new CommandeSimple(AllerSequenceur);
            ArreterTestChargeCommand = new CommandeSimple(ArreterTestCharge);
            DeparquerCommand = new CommandeAsync(Deparquer);
            RemettreSuiviCommand = new CommandeSimple(RemettreSuivi);
            RafraichirMateriel();
            SurveillerMonture();

            // La fenêtre « Ma soirée » lit l'état des deux panneaux
            OuvrirSoireeCommand = new CommandeSimple(() => ModeDebutant.Soiree.SoireeLien.Ouvrir());
            ModeDebutant.Soiree.SoireeLien.Enregistrer(this);

            // La position du lieu d'observation : affichée en clair, car tout
            // en dépend (consignes nord/sud, calculs de TPPA). Si elle change
            // (ici ou dans les options de N.I.N.A.), on se met à jour.
            // Pareil si l'on change de profil (voir AlignementFermeture.cs).
            profileService.LocationChanged += QuandLieuChange;
            profileService.ProfileChanged += QuandProfilChange;
            RafraichirPosition();
            ChercherVille();

            // Petit contrôle de confort : TPPA est-il installé ?
            // (on regarde simplement si son dossier existe)
            var dossierTppa = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NINA", "Plugins", "3.0.0", "Three Point Polar Alignment");
            TppaAbsent = !Directory.Exists(dossierTppa);
        }

        // Panneau rangé du côté "outils" de l'onglet imagerie (comme TPPA)
        public override bool IsTool => true;

        // ------------------------------------------------------------------
        // Réglages choisis avant le démarrage (mémorisés dans le profil)
        // ------------------------------------------------------------------

        /// <summary>
        /// true (par défaut) = la monture a un GoTo et bouge toute seule.
        /// false = mode manuel : vous tournez la monture entre les photos.
        /// </summary>
        public bool MontureGoto {
            get => reglages.GetValueBoolean(nameof(MontureGoto), true);
            set { reglages.SetValueBoolean(nameof(MontureGoto), value); RaisePropertyChanged(); }
        }

        /// <summary>
        /// true = les mesures commencent là où pointe le télescope.
        /// false (par défaut) = TPPA amène d'abord le télescope à son point de départ.
        /// </summary>
        public bool DemarrerSurPlace {
            get => reglages.GetValueBoolean(nameof(DemarrerSurPlace), false);
            set { reglages.SetValueBoolean(nameof(DemarrerSurPlace), value); RaisePropertyChanged(); }
        }

        /// <summary>
        /// Précision visée, en minutes d'arc. Quand l'erreur totale passe
        /// dessous, TPPA considère l'alignement terminé et s'arrête seul.
        /// </summary>
        public double ToleranceArcmin {
            // 20′ par défaut : à courte focale, c'est invisible sur les poses
            // (voir MettreAJourDerive). 1′ faisait perdre 30 min par séance.
            get => reglages.GetValueDouble(nameof(ToleranceArcmin), 20.0);
            set {
                reglages.SetValueDouble(nameof(ToleranceArcmin), value);
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(ToleranceEffetTexte));
                RaisePropertyChanged(nameof(CouleurToleranceEffet));
            }
        }

        /// <summary>
        /// Durée de la pose que vous ferez réellement cette nuit (s). Sert
        /// uniquement à traduire l'erreur d'alignement en pixels de filé —
        /// le seul chiffre qui dise si c'est « assez bon ».
        /// Tant que vous n'avez rien saisi ici, c'est la pose réglée dans le
        /// Séquenceur simplifié qui sert (même coffre à réglages) : une chose
        /// de moins à recopier. À défaut, 60 s.
        /// </summary>
        public double PoseReferenceSecondes {
            get {
                double memorisee = reglages.GetValueDouble(nameof(PoseReferenceSecondes), double.NaN);
                if (!double.IsNaN(memorisee) && memorisee > 0) { return memorisee; }
                if (VersDouble(reglages.GetValueString("PoseSecondesTexte", "")) is double duSequenceur && duSequenceur > 0) {
                    return duSequenceur;
                }
                return 60.0;
            }
            set {
                reglages.SetValueDouble(nameof(PoseReferenceSecondes), value);
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(ToleranceEffetTexte));
                RaisePropertyChanged(nameof(CouleurToleranceEffet));
            }
        }

        public string PoseReferenceTexte {
            get => PoseReferenceSecondes.ToString("0", CultureInfo.InvariantCulture);
            set {
                var t = value?.Trim().Replace(',', '.');
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 0) {
                    PoseReferenceSecondes = d;
                }
                RaisePropertyChanged();
            }
        }

        // ------------------------------------------------------------------
        // Réglages avancés (section repliée « Tous les réglages »)
        // Saisis en texte libre : un champ vide = TPPA garde son réglage
        // habituel. Tous mémorisés dans le profil, comme les options simples.
        // ------------------------------------------------------------------

        // Deux petits raccourcis pour lire/écrire un champ texte mémorisé
        private string LireTexte(string nom) => reglages.GetValueString(nom, "");
        private void EcrireTexte(string nom, string valeur) { reglages.SetValueString(nom, valeur); RaisePropertyChanged(nom); }

        public string PoseTexte { get => LireTexte(nameof(PoseTexte)); set => EcrireTexte(nameof(PoseTexte), value); }
        public string GainTexte { get => LireTexte(nameof(GainTexte)); set => EcrireTexte(nameof(GainTexte), value); }
        public string OffsetTexte { get => LireTexte(nameof(OffsetTexte)); set => EcrireTexte(nameof(OffsetTexte), value); }
        public string BinningTexte { get => LireTexte(nameof(BinningTexte)); set => EcrireTexte(nameof(BinningTexte), value); }
        public string FiltreTexte { get => LireTexte(nameof(FiltreTexte)); set => EcrireTexte(nameof(FiltreTexte), value); }
        public string RayonRechercheTexte { get => LireTexte(nameof(RayonRechercheTexte)); set => EcrireTexte(nameof(RayonRechercheTexte), value); }
        public string DistanceTexte { get => LireTexte(nameof(DistanceTexte)); set => EcrireTexte(nameof(DistanceTexte), value); }
        public string VitesseTexte { get => LireTexte(nameof(VitesseTexte)); set => EcrireTexte(nameof(VitesseTexte), value); }

        /// <summary>Sens de rotation entre les photos : 0 = réglage TPPA, 1 = Est, 2 = Ouest.</summary>
        public int SensDeplacementIndex {
            get => reglages.GetValueInt32(nameof(SensDeplacementIndex), 0);
            set { reglages.SetValueInt32(nameof(SensDeplacementIndex), value); RaisePropertyChanged(); }
        }

        // Conversions texte -> nombre. Résultat null = champ vide ou illisible
        // = "ne rien transmettre, TPPA garde son réglage".
        // La virgule française est acceptée ("2,5" vaut "2.5").
        private static object VersDouble(string texte) {
            texte = texte?.Trim().Replace(',', '.');
            if (string.IsNullOrEmpty(texte)) { return null; }
            return double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (object)d : null;
        }

        private static object VersEntier(string texte) {
            texte = texte?.Trim();
            if (string.IsNullOrEmpty(texte)) { return null; }
            return int.TryParse(texte, out var i) ? (object)i : null;
        }

        private static object VersPetitEntier(string texte) {
            texte = texte?.Trim();
            if (string.IsNullOrEmpty(texte)) { return null; }
            return short.TryParse(texte, out var s) ? (object)s : null;
        }

        // ------------------------------------------------------------------
        // Boutons
        // ------------------------------------------------------------------

        public ICommand DemarrerCommand { get; }
        public ICommand ArreterCommand { get; }

        // Un seul démarrage à la fois (le déparquage prend quelques secondes :
        // un second clic pendant ce temps ne doit rien relancer)
        private bool demarrageEnCours;

        private async Task Demarrer() {
            if (AlignementOccupe || modeReglage) { return; }

            // Un test de la monture la fait déjà bouger : pas deux pilotes à la fois
            if (TestChargeEnCours || VerificationEnCours) {
                Avertissement = Langue.T("⚠ Un test de la monture est en cours. Attendez qu'il se termine (ou arrêtez-le dans son onglet) avant de démarrer l'alignement.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            string refus = occupation.Refus("alignement");
            if (refus != "") {
                Avertissement = refus;
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            // Contrôles avant de lancer quoi que ce soit : c'est plus clair
            // qu'un blocage silencieux ou une bulle d'erreur discrète
            if (!cameraMediator.GetInfo().Connected) {
                Avertissement = Langue.T("⚠ La caméra n'est pas connectée. Allez dans l'onglet Équipement > Caméra, connectez-la, puis revenez.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            var monture = telescopeMediator.GetInfo();
            if (MontureGoto && !monture.Connected) {
                Avertissement = Langue.T("⚠ La monture n'est pas connectée. Allez dans l'onglet Équipement > Monture, connectez-la, puis revenez. (Ou décochez « GoTo » si vous tournez la monture à la main.)");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            // (La monture parquée est traitée plus bas, une fois tous les
            // contrôles passés : on ne la déparque pas pour rien.)

            // TPPA résout chaque photo par astrométrie. N.I.N.A. calcule la
            // taille du champ à partir de la focale ET de la taille de pixel :
            // si l'une des deux manque, le solveur cherche à la mauvaise
            // échelle et échoue photo après photo, sans message compréhensible.
            // Mieux vaut le dire ici, une fois, en clair.
            double focaleControle = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            if (double.IsNaN(focaleControle) || focaleControle <= 0) {
                Avertissement = Langue.T("⚠ La focale de votre instrument n'est pas renseignée. Sans elle, l'astrométrie cherche à la mauvaise échelle et échoue. Remplissez-la dans la carte « 🔭 Votre matériel », juste au-dessus.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }
            double pixelControle = profileService.ActiveProfile.CameraSettings.PixelSize;
            if (double.IsNaN(pixelControle) || pixelControle <= 0) {
                Avertissement = Langue.T("⚠ La taille des pixels de la caméra n'est pas renseignée. Sans elle, l'astrométrie cherche à la mauvaise échelle et échoue. Remplissez-la dans la carte « 🔭 Votre matériel », juste au-dessus.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            // Une monture « parquée » est verrouillée en position repos : elle
            // refuserait de bouger et TPPA échouerait sans photo. Avant, il
            // fallait aller la déparquer dans l'onglet Équipement ; on le fait
            // maintenant ici — vous venez de demander qu'elle travaille.
            demarrageEnCours = true;
            try {
                if (monture.Connected && monture.AtPark) {
                    Avertissement = Langue.T("⏳ La monture était parquée : déparquage en cours…");
                    RaisePropertyChanged(nameof(Avertissement));
                    if (!await DeparquerMonture()) {
                        Avertissement = Langue.T("⚠ La monture est parquée (position repos) et n'a pas pu être déparquée automatiquement. Déparquez-la : onglet Équipement > Monture, bouton « Unpark », puis revenez cliquer sur Démarrer.");
                        RaisePropertyChanged(nameof(Avertissement));
                        return;
                    }
                }

                Avertissement = "";
                DetailTechnique = "";
                tppaADonneSigneDeVie = false;
                echecsConsecutifs = 0;
                veilleLanceeCetteFois = false;
                SuiviCoupeTexte = "";
                derniereMesureLe = DateTime.MinValue;
                derniereErreurArcmin = double.NaN;
                // Nouvel alignement : la veille de l'alignement précédent s'arrête
                Annulation.Arreter(surveillanceSuivi);
                demarreLe = DateTime.UtcNow;
                dernierSigneTppa = demarreLe;
                lanceParNous = true;
                phase = Phase.Mesure;
                NotifierToutChange();

                // Le "bon de commande" pour TPPA : les 3 options principales
                // toujours transmises, les réglages avancés seulement s'ils
                // ont été remplis (null = TPPA garde son réglage habituel)
                var contenu = new ContenuDemarrage {
                    ManualMode = !MontureGoto,
                    StopTrackingWhenDone = false,
                    StartFromCurrentPosition = DemarrerSurPlace,
                    AlignmentTolerance = ToleranceArcmin,
                    ExposureTime = VersDouble(PoseTexte),
                    Gain = VersEntier(GainTexte),
                    Offset = VersEntier(OffsetTexte),
                    Binning = VersPetitEntier(BinningTexte),
                    Filter = string.IsNullOrWhiteSpace(FiltreTexte) ? null : FiltreTexte.Trim(),
                    SearchRadius = VersDouble(RayonRechercheTexte),
                    TargetDistance = VersEntier(DistanceTexte),
                    MoveRate = VersEntier(VitesseTexte),
                    EastDirection = SensDeplacementIndex == 0 ? null : (object)(SensDeplacementIndex == 1)
                };

                try {
                    // TPPA lance sa routine en tâche de fond et rend la main
                    // aussitôt (vérifié dans son code) : ce « await » ne dure
                    // qu'un instant, et une erreur ici veut dire que la
                    // commande n'est PAS partie.
                    await messageBroker.Publish(new MessageDemarrerAlignement(contenu));
                } catch (Exception ex) {
                    Logger.Error(ex);
                    phase = Phase.Attente;
                    Avertissement = Langue.T("⚠ Impossible de lancer TPPA : ") + ex.Message;
                    NotifierToutChange();
                }
            } finally {
                demarrageEnCours = false;
            }
        }

        // TPPA finit ce qu'il faisait quand on l'arrête : son dernier message
        // arrive après, et l'écran repartait en « Mesure en cours… »
        private DateTime arretDemandeLe;
        private bool VientDEtreArrete => phase == Phase.Attente && (DateTime.UtcNow - arretDemandeLe).TotalSeconds < 15;

        // L'ordre d'arrêt est parti, on regarde si la monture l'a suivi : d'ici
        // là, rien d'autre ne doit la faire bouger (voir AlignementOccupe).
        private bool arretMontureEnCours;

        /// <summary>
        /// Pendant la mesure, TPPA déplace la monture. L'arrêter lui ne suffit
        /// pas : un pointage déjà parti va jusqu'au bout. Pendant le réglage
        /// des vis, au contraire, la monture ne fait que suivre le ciel : on
        /// n'y touche pas.
        /// </summary>
        private bool TppaFaitBougerLaMonture() {
            if (!MontureGoto || (phase != Phase.Mesure && !demarrageEnCours)) { return false; }
            var monture = telescopeMediator.GetInfo();
            return monture.Connected && !monture.AtPark;
        }

        private async Task Arreter() {
            if (arretMontureEnCours) { return; }
            bool enMouvement;
            try { enMouvement = TppaFaitBougerLaMonture(); } catch (Exception ex) {
                Logger.Error(ex);
                enMouvement = true;     // dans le doute, on demande l'arrêt
            }
            // On note où on en était (pour « Ma soirée ») : un alignement n'est
            // « terminé » que s'il a été mesuré au moins une fois
            if (phase == Phase.Ajustement && !double.IsNaN(derniereErreurArcmin)) {
                AlignementTermineLe = DateTime.Now;
                ErreurFinaleAlignement = derniereErreurArcmin;
            }
            phase = Phase.Attente;
            arretDemandeLe = DateTime.UtcNow;
            arretMontureEnCours = enMouvement;
            Avertissement = enMouvement ? Langue.T("⏳ Arrêt de la monture, puis vérification qu'elle ne bouge plus…") : "";
            DetailTechnique = "";
            NotifierToutChange();
            try {
                await messageBroker.Publish(new MessageArreterAlignement());
            } catch (Exception ex) {
                Logger.Error(ex);
                Avertissement = Langue.T("⚠ Impossible de prévenir TPPA : ") + ex.Message;
                NotifierToutChange();
            }
            // TPPA coupe le suivi quand il s'arrête : on le guette pour prévenir
            // l'utilisateur. TOUJOURS, même si « objectif atteint » a déjà lancé
            // une veille : le message d'arrêt peut faire couper le suivi plus tard.
            SurveillerSuivi(Langue.T("fin de l'alignement"));

            if (!enMouvement) { return; }
            try {
                Avertissement = ArretMonture.Avertissement(await ArretMonture.ArreterEtVerifier(telescopeMediator, "alignement annule"));
            } finally {
                arretMontureEnCours = false;
                NotifierToutChange();
            }
        }

        // ------------------------------------------------------------------
        // Filet de sécurité : prévenir quand TPPA a coupé le suivi
        // ------------------------------------------------------------------

        private bool veilleLanceeCetteFois;
        private CancellationTokenSource surveillanceSuivi;

        // Durée de la veille après chaque déclenchement
        private static readonly TimeSpan DureeSurveillanceSuivi = TimeSpan.FromSeconds(60);

        /// <summary>Avertissement « le suivi est coupé » après TPPA (vide = rien à dire).</summary>
        public string SuiviCoupeTexte { get; private set; } = "";

        /// <summary>
        /// TPPA a une option « Stop tracking when done », activée par défaut,
        /// qui coupe le suivi à la fin de l'alignement. Invisible sur le
        /// moment — près du pôle une monture arrêtée ne dérive presque pas —
        /// elle ruinait tout le reste de la nuit dès le premier pointage.
        /// TPPA 2.2.6.7 IGNORE notre demande StopTrackingWhenDone = false
        /// (vu le 23 sept 2026 : journal « Stop tracking when done: True »).
        ///
        /// Jusqu'à la version 0.9.1, on remettait nous-mêmes le sidéral,
        /// toutes les 2 s pendant 60 s. Défaut : pendant cette minute, un
        /// arrêt du suivi VOULU par l'utilisateur était annulé lui aussi.
        /// Depuis la 0.9.2 on se contente de REGARDER (voir VeilleSuivi) et
        /// de prévenir. Le suivi revient par un geste explicite — le bouton
        /// « ▶ Remettre le suivi » du bandeau — ou par l'opération d'imagerie
        /// suivante : le centrage et le début de la séquence le demandent.
        /// </summary>
        private async void SurveillerSuivi(string raison) {
            Annulation.Arreter(surveillanceSuivi);
            var jeton = new CancellationTokenSource();
            surveillanceSuivi = jeton;      // libéré en bas, quand cette veille s'efface
            Logger.Info("ModeDebutant : veille du suivi apres TPPA, sans aucun ordre a la monture (" + raison + ")");

            try {
                await VeilleSuivi.Observer(
                    () => {
                        var m = telescopeMediator.GetInfo();
                        return new VeilleSuivi.Etat { Connectee = m.Connected, Parquee = m.AtPark, SuiviActif = m.TrackingEnabled };
                    },
                    DureeSurveillanceSuivi, TimeSpan.FromSeconds(2),
                    coupe => {
                        if (coupe) { Logger.Info("ModeDebutant : suivi coupe apres TPPA (" + raison + ") - utilisateur prevenu"); }
                        SuiviCoupeTexte = coupe
                            ? Langue.T("⚠ Le suivi de la monture est coupé — TPPA le coupe à la fin de l'alignement. Cliquez sur « ▶ Remettre le suivi » ; sinon il sera remis au prochain centrage ou au lancement de la séquence.")
                            : "";
                        NotifierToutChange();
                    },
                    jeton.Token);
            } catch (OperationCanceledException) {
                // nouvelle veille ou nouvel alignement : on s'efface
            } catch (Exception ex) {
                Logger.Error(ex);
            } finally {
                if (ReferenceEquals(surveillanceSuivi, jeton)) { surveillanceSuivi = null; }
                jeton.Dispose();
            }
        }

        // ------------------------------------------------------------------
        // Propriétés affichées par l'écran (le .xaml s'y "branche")
        // ------------------------------------------------------------------

        public bool EnAttente => phase == Phase.Attente && !modeReglage;
        public bool EnMesure => phase == Phase.Mesure;
        public bool EnAjustement => phase == Phase.Ajustement;

        public bool TppaAbsent { get; }

        /// <summary>Message d'alerte affiché en orange (vide = pas d'alerte).</summary>
        public string Avertissement { get; private set; } = "";

        /// <summary>Ce que TPPA fait en ce moment, en clair (EtapesTppa).</summary>
        public string DetailTechnique { get; private set; } = "";

        public string ErreurTotaleTexte { get; private set; } = "—";
        public string NiveauTexte { get; private set; } = "";
        public Brush CouleurEtat { get; private set; } = BrosseGris;

        public bool AzimutActif { get; private set; }
        public bool AltitudeActif { get; private set; }

        /// <summary>Axe dont l'erreur domine : à corriger en premier (les deux restent affichés).</summary>
        public bool AzimutPrioritaire { get; private set; }
        public bool AltitudePrioritaire { get; private set; }

        /// <summary>« 0,7 pixel de filé sur une pose de 60 s — sans conséquence ».</summary>
        public string DeriveTexte { get; private set; } = "";
        public bool DeriveVisible { get; private set; }
        public Brush CouleurDerive { get; private set; } = BrosseGris;
        public string FlecheAzimut { get; private set; } = "";
        public string FlecheAltitude { get; private set; } = "";
        public string ConsigneAzimut { get; private set; } = "";
        public string ConsigneAltitude { get; private set; } = "";
        public string AzimutTexte { get; private set; } = "";
        public string AltitudeTexte { get; private set; } = "";

    }
}
