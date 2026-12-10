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
    public class AlignementPolaireDockableVM : DockableVM, ISubscriber {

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

        [ImportingConstructor]
        public AlignementPolaireDockableVM(IProfileService profileService, IMessageBroker messageBroker, IImagingMediator imagingMediator, ICameraMediator cameraMediator, ITelescopeMediator telescopeMediator) : base(profileService) {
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
            profileService.LocationChanged += (s, e) => { RafraichirPosition(); ChercherVille(); };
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
        // Position du lieu d'observation
        // C'est LA donnée dont tout dépend (hémisphère -> sens des consignes,
        // calculs de TPPA). N.I.N.A. la cache dans Options > Général : ici,
        // elle est affichée en clair, modifiable, et réglable par Internet.
        // ------------------------------------------------------------------

        // Un seul client web pour tout le panneau (règle .NET : on ne crée
        // pas un client par requête). Délai court : c'est un bonus, pas vital.
        private static readonly HttpClient clientWeb = CreerClientWeb();

        private static HttpClient CreerClientWeb() {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ModeDebutant-NINA-Plugin/0.6");
            return client;
        }

        /// <summary>« 48,857° N · 2,351° E — hémisphère Nord »</summary>
        public string PositionTexte { get; private set; } = "";

        /// <summary>La ville correspondante, trouvée par Internet (vide sinon).</summary>
        public string VilleTexte { get; private set; } = "";

        /// <summary>true = latitude ET longitude à zéro : réglage oublié.</summary>
        public bool PositionNonReglee { get; private set; }

        /// <summary>true = le petit formulaire de saisie manuelle est ouvert.</summary>
        public bool ModificationPositionOuverte { get; private set; }

        public string LatitudeSaisie { get; set; } = "";
        public string LongitudeSaisie { get; set; } = "";
        public string AltitudeSaisie { get; set; } = "";

        /// <summary>Petit message sous la carte position (résultat, erreur...).</summary>
        public string MessagePosition { get; private set; } = "";

        public ICommand OuvrirModificationPositionCommand { get; }
        public ICommand EnregistrerPositionCommand { get; }
        public ICommand LocaliserParInternetCommand { get; }

        private void RafraichirPosition() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            double altitude = profileService.ActiveProfile.AstrometrySettings.Elevation;

            PositionNonReglee = Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001;

            PositionTexte = Math.Abs(lat).ToString("0.###") + "° " + (lat >= 0 ? "N" : "S")
                + "  ·  " + Math.Abs(lon).ToString("0.###") + "° " + (lon >= 0 ? "E" : "O")
                + "  ·  " + altitude.ToString("0") + " m"
                + Langue.T("  —  hémisphère ") + (lat >= 0 ? Langue.T("Nord") : Langue.T("Sud"));

            RaisePropertyChanged(nameof(PositionTexte));
            RaisePropertyChanged(nameof(PositionNonReglee));
        }

        /// <summary>
        /// Retrouve le nom de la ville depuis les coordonnées (service gratuit
        /// BigDataCloud, sans clé). Échec silencieux : la ville est un confort,
        /// jamais un blocage (pas d'Internet au fond du jardin = pas grave).
        /// </summary>
        private async void ChercherVille() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            if (Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001) {
                VilleTexte = "";
                RaisePropertyChanged(nameof(VilleTexte));
                return;
            }
            try {
                var url = "https://api.bigdatacloud.net/data/reverse-geocode-client?latitude="
                    + lat.ToString(CultureInfo.InvariantCulture)
                    + "&longitude=" + lon.ToString(CultureInfo.InvariantCulture)
                    + "&localityLanguage=" + (Langue.EnAnglais ? "en" : "fr");
                var json = await clientWeb.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                string ville = LireChampJson(doc, "city");
                if (string.IsNullOrWhiteSpace(ville)) { ville = LireChampJson(doc, "locality"); }
                string pays = LireChampJson(doc, "countryName");

                VilleTexte = string.IsNullOrWhiteSpace(ville)
                    ? ""
                    : "📍 " + ville + (string.IsNullOrWhiteSpace(pays) ? "" : " (" + pays + ")");
                RaisePropertyChanged(nameof(VilleTexte));
            } catch {
                // Pas d'Internet ou service indisponible : on n'affiche rien
            }
        }

        private static string LireChampJson(JsonDocument doc, string nom) {
            return doc.RootElement.TryGetProperty(nom, out var element) && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;
        }

        /// <summary>
        /// Altitude du terrain à une position donnée (service gratuit
        /// open-meteo, sans clé). null = pas de réponse exploitable.
        /// </summary>
        private static async Task<double?> ChercherAltitude(double lat, double lon) {
            try {
                var url = "https://api.open-meteo.com/v1/elevation?latitude="
                    + lat.ToString(CultureInfo.InvariantCulture)
                    + "&longitude=" + lon.ToString(CultureInfo.InvariantCulture);
                var json = await clientWeb.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                // Réponse : { "elevation": [123.0] }
                if (doc.RootElement.TryGetProperty("elevation", out var tableau)
                    && tableau.ValueKind == JsonValueKind.Array && tableau.GetArrayLength() > 0
                    && tableau[0].ValueKind == JsonValueKind.Number) {
                    return tableau[0].GetDouble();
                }
            } catch {
                // Sans Internet ou service en panne : tant pis, pas d'altitude
            }
            return null;
        }

        /// <summary>Ouvre/ferme la saisie manuelle, préremplie avec les valeurs actuelles.</summary>
        private void OuvrirModificationPosition() {
            ModificationPositionOuverte = !ModificationPositionOuverte;
            if (ModificationPositionOuverte) {
                LatitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
                LongitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
                AltitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Elevation.ToString("0", CultureInfo.InvariantCulture);
                MessagePosition = Langue.T("Latitude : positif = Nord. Longitude : positif = Est, négatif = Ouest. Trouvez vos valeurs sur Google Maps (clic droit sur votre maison). Altitude : à ±100 m près, c'est très bien.");
            } else {
                MessagePosition = "";
            }
            RaisePropertyChanged(nameof(ModificationPositionOuverte));
            RaisePropertyChanged(nameof(LatitudeSaisie));
            RaisePropertyChanged(nameof(LongitudeSaisie));
            RaisePropertyChanged(nameof(AltitudeSaisie));
            RaisePropertyChanged(nameof(MessagePosition));
        }

        /// <summary>Enregistre la saisie manuelle dans le profil N.I.N.A.
        /// (API officielle : TPPA et tout N.I.N.A. voient le changement).</summary>
        private void EnregistrerPosition() {
            var latTexte = LatitudeSaisie?.Trim().Replace(',', '.');
            var lonTexte = LongitudeSaisie?.Trim().Replace(',', '.');
            var altTexte = AltitudeSaisie?.Trim().Replace(',', '.');

            if (!double.TryParse(latTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !double.TryParse(lonTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
                || Math.Abs(lat) > 90 || Math.Abs(lon) > 180) {
                MessagePosition = Langue.T("⚠ Valeurs illisibles. Attendu : des degrés décimaux, ex. 48,8566 et 2,3522 (latitude entre -90 et 90, longitude entre -180 et 180).");
                RaisePropertyChanged(nameof(MessagePosition));
                return;
            }

            // Altitude : champ facultatif — vide ou illisible = inchangée
            // (bornes larges : mer Morte -430 m, observatoires ~5000 m)
            bool altValide = double.TryParse(altTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var alt)
                && alt >= -450 && alt <= 9000;

            profileService.ChangeLatitude(lat);
            profileService.ChangeLongitude(lon);
            if (altValide) { profileService.ChangeElevation(alt); }
            ModificationPositionOuverte = false;
            MessagePosition = Langue.T("✅ Position enregistrée dans le profil N.I.N.A.");
            RaisePropertyChanged(nameof(ModificationPositionOuverte));
            RaisePropertyChanged(nameof(MessagePosition));
            // L'affichage et la ville se rafraîchissent via LocationChanged
        }

        /// <summary>
        /// Localisation par Internet (adresse IP, service gratuit ipapi.co) :
        /// précision « à la ville près », largement suffisante pour
        /// l'alignement polaire. Rien n'est enregistré si la requête échoue.
        /// </summary>
        private async void LocaliserParInternet() {
            MessagePosition = Langue.T("🌍 Recherche de votre position par Internet…");
            RaisePropertyChanged(nameof(MessagePosition));
            try {
                var json = await clientWeb.GetStringAsync("https://ipapi.co/json/");
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("latitude", out var latElement)
                    || !doc.RootElement.TryGetProperty("longitude", out var lonElement)
                    || latElement.ValueKind != JsonValueKind.Number
                    || lonElement.ValueKind != JsonValueKind.Number) {
                    throw new Exception(Langue.T("réponse sans coordonnées"));
                }

                double lat = latElement.GetDouble();
                double lon = lonElement.GetDouble();
                profileService.ChangeLatitude(lat);
                profileService.ChangeLongitude(lon);

                // L'adresse IP ne donne pas l'altitude : on la déduit du
                // relief à cet endroit (service gratuit open-meteo).
                // Bonus silencieux : sans réponse, l'altitude reste inchangée.
                double? altitude = await ChercherAltitude(lat, lon);
                if (altitude.HasValue) { profileService.ChangeElevation(altitude.Value); }

                string ville = LireChampJson(doc, "city");
                MessagePosition = Langue.T("✅ Position réglée") + (string.IsNullOrWhiteSpace(ville) ? "" : Langue.T(" près de ") + ville)
                    + (altitude.HasValue ? Langue.T(", altitude ") + altitude.Value.ToString("0") + " m" : "")
                    + Langue.T(" (précision : la ville — suffisant pour l'alignement).");
                ModificationPositionOuverte = false;
                RaisePropertyChanged(nameof(ModificationPositionOuverte));
            } catch {
                MessagePosition = Langue.T("⚠ Localisation impossible (pas d'Internet ? service indisponible ?). Utilisez « Modifier à la main ».");
            }
            RaisePropertyChanged(nameof(MessagePosition));
        }

        // ------------------------------------------------------------------
        // Votre matériel : focale, diamètre, pixels de la caméra
        // Ces trois chiffres conditionnent le cadrage (champ de vision) et
        // les suggestions de cibles du séquenceur. N.I.N.A. les cache dans
        // ses options : ici, ils sont lisibles et modifiables directement.
        // (N.I.N.A. stocke focale + rapport F/D ; le diamètre s'en déduit.)
        // ------------------------------------------------------------------

        /// <summary>« Focale 400 mm · Diamètre 72 mm · F/5,6 · pixels 3,76 µm »</summary>
        public string MaterielTexte { get; private set; } = "";

        /// <summary>« → 1,9″ par pixel · champ 132′ × 88′ » (si calculable).</summary>
        public string CadrageTexte { get; private set; } = "";

        /// <summary>true = focale absente : cadrage et suggestions aveugles.</summary>
        public bool MaterielNonRegle { get; private set; }

        public bool ModificationMaterielOuverte { get; private set; }

        public string FocaleSaisie { get; set; } = "";
        public string DiametreSaisie { get; set; } = "";
        public string PixelSaisie { get; set; } = "";

        public string MessageMateriel { get; private set; } = "";

        public ICommand OuvrirModificationMaterielCommand { get; }
        public ICommand EnregistrerMaterielCommand { get; }

        private void RafraichirMateriel() {
            double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            double rapportFD = profileService.ActiveProfile.TelescopeSettings.FocalRatio;
            double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;

            // ⚠ Attention aux comparaisons quand la valeur est « NaN »
            // (Not a Number = case jamais remplie). En informatique, NaN
            // répond FAUX à tout : « NaN <= 0 » est faux, « NaN > 0 » aussi.
            // Un simple « focale <= 0 » laisserait donc passer une focale
            // vide sans lever l'alerte. Le cas s'est produit pour de vrai.
            bool focaleValide = !double.IsNaN(focale) && focale > 0;
            MaterielNonRegle = !focaleValide;

            if (focaleValide) {
                MaterielTexte = Langue.T("Focale ") + focale.ToString("0") + Langue.T(" mm");
                if (rapportFD > 0) {
                    MaterielTexte += Langue.T("  ·  Diamètre ") + (focale / rapportFD).ToString("0") + Langue.T(" mm")
                        + "  ·  F/" + rapportFD.ToString("0.#");
                }
                if (pixel > 0) { MaterielTexte += Langue.T("  ·  pixels ") + pixel.ToString("0.##") + " µm"; }
            } else {
                MaterielTexte = Langue.T("Focale non renseignée");
            }

            // L'échantillonnage et le champ, si tout est connu
            CadrageTexte = "";
            if (focale > 0 && pixel > 0) {
                double arcsecParPixel = 206.265 * pixel / focale;
                CadrageTexte = "→ " + arcsecParPixel.ToString("0.0") + Langue.T("″ par pixel");
                var camera = cameraMediator.GetInfo();
                if (camera.Connected && camera.XSize > 0 && camera.YSize > 0) {
                    CadrageTexte += Langue.T("  ·  champ ") + (camera.XSize * arcsecParPixel / 60.0).ToString("0")
                        + "′ × " + (camera.YSize * arcsecParPixel / 60.0).ToString("0") + "′";
                } else {
                    CadrageTexte += Langue.T("  ·  connectez la caméra pour voir votre champ");
                }
            }

            RaisePropertyChanged(nameof(MaterielTexte));
            RaisePropertyChanged(nameof(CadrageTexte));
            RaisePropertyChanged(nameof(MaterielNonRegle));
            // La focale et les pixels changent aussi ce que vaut la précision visée
            RaisePropertyChanged(nameof(ToleranceEffetTexte));
            RaisePropertyChanged(nameof(CouleurToleranceEffet));
        }

        // Ce que la carte affichait la dernière fois (focale, F/D, pixels, capteur)
        private string empreinteMateriel = "";

        /// <summary>
        /// La carte « Votre matériel » dépend de la caméra (taille du capteur)
        /// et du profil. Si l'un des deux change après l'ouverture du panneau
        /// — caméra connectée ensuite, focale modifiée dans les options de
        /// N.I.N.A. — on la redessine. Sans ça elle restait figée sur
        /// « connectez la caméra pour voir votre champ » toute la soirée.
        /// </summary>
        private void RafraichirMaterielSiChange() {
            var camera = cameraMediator.GetInfo();
            var profil = profileService.ActiveProfile;
            string empreinte = profil.TelescopeSettings.FocalLength.ToString(CultureInfo.InvariantCulture)
                + "|" + profil.TelescopeSettings.FocalRatio.ToString(CultureInfo.InvariantCulture)
                + "|" + profil.CameraSettings.PixelSize.ToString(CultureInfo.InvariantCulture)
                + "|" + (camera.Connected ? camera.XSize + "x" + camera.YSize : "-");
            if (empreinte == empreinteMateriel) { return; }
            empreinteMateriel = empreinte;
            RafraichirMateriel();
        }

        /// <summary>Ouvre/ferme la saisie, préremplie avec les valeurs actuelles.</summary>
        private void OuvrirModificationMateriel() {
            ModificationMaterielOuverte = !ModificationMaterielOuverte;
            if (ModificationMaterielOuverte) {
                double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
                double rapportFD = profileService.ActiveProfile.TelescopeSettings.FocalRatio;
                double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;
                FocaleSaisie = focale > 0 ? focale.ToString("0", CultureInfo.InvariantCulture) : "";
                // Préremplie en « f/5.6 » : sans ambiguïté (le « f/ » est
                // compris à l'enregistrement, et modifiable en mm si on veut)
                DiametreSaisie = rapportFD > 0 ? "f/" + rapportFD.ToString("0.##", CultureInfo.InvariantCulture) : "";
                PixelSaisie = pixel > 0 ? pixel.ToString("0.##", CultureInfo.InvariantCulture) : "";
                MessageMateriel = Langue.T("Ouverture : tapez au choix le rapport f/ de votre objectif (ex : 2,8) OU le diamètre en mm de votre tube (ex : 72 — souvent gravé « 72/400 »). La taille de pixel est dans la fiche technique de la caméra (souvent remplie automatiquement à la connexion).");
            } else {
                MessageMateriel = "";
            }
            RaisePropertyChanged(nameof(ModificationMaterielOuverte));
            RaisePropertyChanged(nameof(FocaleSaisie));
            RaisePropertyChanged(nameof(DiametreSaisie));
            RaisePropertyChanged(nameof(PixelSaisie));
            RaisePropertyChanged(nameof(MessageMateriel));
        }

        /// <summary>Enregistre dans le profil N.I.N.A. (champ vide = inchangé).</summary>
        private void EnregistrerMateriel() {
            var focaleTexte = FocaleSaisie?.Trim().Replace(',', '.');
            // L'ouverture accepte les deux écritures : « f/2.8 » ou « 2.8 »
            // (rapport, comme sur un objectif photo) ou « 72 » (diamètre en
            // mm, comme sur un tube astro)
            var ouvertureTexte = DiametreSaisie?.Trim().Replace(',', '.')
                .Replace("f/", "").Replace("F/", "").Replace("f", "").Replace("F", "").Trim();
            var pixelTexte = PixelSaisie?.Trim().Replace(',', '.');

            bool focaleOk = double.TryParse(focaleTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var focale) && focale > 0 && focale < 20000;
            bool ouvertureOk = double.TryParse(ouvertureTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var ouverture) && ouverture > 0 && ouverture < 2000;
            bool pixelOk = double.TryParse(pixelTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var pixel) && pixel > 0 && pixel < 100;

            if (!focaleOk && !ouvertureOk && !pixelOk) {
                MessageMateriel = Langue.T("⚠ Aucune valeur lisible. Attendu : des nombres — focale 400, ouverture 2,8 (rapport f/) ou 72 (mm), pixels 3,76.");
                RaisePropertyChanged(nameof(MessageMateriel));
                return;
            }

            if (focaleOk) { profileService.ActiveProfile.TelescopeSettings.FocalLength = focale; }

            // N.I.N.A. stocke le rapport F/D. Deux cas selon ce qui est tapé :
            //  - petite valeur (<= 20)  -> c'est déjà un rapport f/ (objectif
            //    photo : f/1.4 à f/16, ou Maksutov jusqu'à f/15 environ)
            //  - grande valeur (> 20)   -> c'est un diamètre en mm,
            //    on convertit : F/D = focale ÷ diamètre
            double focaleFinale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            if (ouvertureOk) {
                if (ouverture <= 20) {
                    profileService.ActiveProfile.TelescopeSettings.FocalRatio = ouverture;
                } else if (focaleFinale > 0) {
                    profileService.ActiveProfile.TelescopeSettings.FocalRatio = focaleFinale / ouverture;
                }
            }

            if (pixelOk) { profileService.ActiveProfile.CameraSettings.PixelSize = pixel; }

            ModificationMaterielOuverte = false;
            MessageMateriel = Langue.T("✅ Matériel enregistré dans le profil N.I.N.A. (le cadrage et les suggestions du séquenceur en profitent).");
            RaisePropertyChanged(nameof(ModificationMaterielOuverte));
            RaisePropertyChanged(nameof(MessageMateriel));
            RafraichirMateriel();
        }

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
            return apres.Connected && !apres.AtPark;
        }

        /// <summary>Remet le suivi sidéral (bouton du bandeau).</summary>
        private void RemettreSuivi() {
            var m = telescopeMediator.GetInfo();
            if (!m.Connected || m.AtPark) { return; }
            telescopeMediator.SetTrackingMode(TrackingMode.Sidereal);
            telescopeMediator.SetTrackingEnabled(true);
            Logger.Info("ModeDebutant : suivi sideral remis depuis le bandeau monture");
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
            MonturePositionTexte = Langue.T("Az ") + azimut.ToString("0.0") + Langue.T("°  ·  Haut ") + hauteur.ToString("0.0") + "°";

            // Bouge-t-elle VRAIMENT ? Le suivi normal dérive d'au plus
            // ~0,004°/s (rotation de la Terre) : au-delà de 0,02° en une
            // seconde, c'est un vrai déplacement.
            bool bougeVraiment = false;
            if (!double.IsNaN(dernierAzimutMonture)) {
                double ecart = Math.Abs(azimut - dernierAzimutMonture) + Math.Abs(hauteur - derniereHauteurMonture);
                bougeVraiment = ecart > 0.02;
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
            if (phase != Phase.Attente || modeReglage) { return; }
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
                var analyse = rendu.RawImageData?.StarDetectionAnalysis;
                if (analyse == null || analyse.DetectedStars <= 0) {
                    var renduAnalyse = await rendu.DetectStars(false, StarSensitivityEnum.Normal, NoiseReductionEnum.None);
                    analyse = renduAnalyse?.RawImageData?.StarDetectionAnalysis;
                }

                int etoiles = analyse?.DetectedStars ?? 0;
                double hfr = analyse?.HFR ?? double.NaN;

                if (etoiles <= 0 || double.IsNaN(hfr) || hfr <= 0) {
                    HfrGeantTexte = "—";
                    TendanceFleche = "❓";
                    TendanceTexte = Langue.T("Aucune étoile détectée : visez une étoile bien visible, ou allongez un peu la pose.");
                    CouleurTendance = BrosseOrange;
                    ReglageInfoTexte = "";
                } else {
                    HfrGeantTexte = hfr.ToString("0.00");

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
                        + Langue.T("   ·   record de la session : ") + meilleurHfrReglage.ToString("0.00") + Langue.T(" (petit = net)");
                    if (historiqueHfr.Count > 1) {
                        ReglageInfoTexte += Environment.NewLine + Langue.T("Dernières photos : ")
                            + string.Join("  →  ", historiqueHfr.ConvertAll(h => h.ToString("0.00")));
                    }
                }

                RaisePropertyChanged(nameof(HfrGeantTexte));
                RaisePropertyChanged(nameof(TendanceFleche));
                RaisePropertyChanged(nameof(TendanceTexte));
                RaisePropertyChanged(nameof(CouleurTendance));
                RaisePropertyChanged(nameof(ReglageInfoTexte));
            } catch {
                // L'analyse d'une photo de réglage peut échouer sans gravité :
                // la suivante arrive dans quelques secondes
            }
        }

        private void ArreterReglage() {
            try { reglageAnnulation?.Cancel(); } catch { }
        }

        // ------------------------------------------------------------------
        // Vignette de la dernière photo prise
        //
        // ⚠ PIÈGE DE N.I.N.A. — c'est ce qui rendait la vignette toute noire.
        //
        // Une photo d'astronomie brute est presque entièrement noire : les
        // étoiles n'occupent qu'une minuscule partie de l'échelle de
        // luminosité. Pour qu'elle devienne regardable, il faut l'« étirer »
        // (redistribuer les niveaux). N.I.N.A. le fait pour son propre écran.
        //
        // Mais son code (ImageControlVM.ProcessAndUpdateImage, vérifié par
        // décompilation) fait ceci :
        //
        //     var etiree = await ProcessImage(brute, ...);      // version étirée
        //     ImagePrepared?.Invoke(..., RenderedImage = brute) // ← il nous
        //                                                       //   donne la BRUTE
        //     RenderedImage = etiree;                           // et garde
        //                                                       // l'étirée pour lui
        //
        // Autrement dit : l'événement auquel nous sommes abonnés transmet
        // l'image AVANT étirement, quels que soient les réglages. Ce n'est pas
        // une erreur de notre côté, et aucun réglage de N.I.N.A. n'y change
        // quoi que ce soit. La seule solution est de refaire l'étirement
        // nous-mêmes — avec exactement les mêmes réglages, pour obtenir la
        // même image que celle qu'affiche N.I.N.A.
        // ------------------------------------------------------------------

        /// <summary>La dernière image capturée, étirée et prête à afficher.</summary>
        public ImageSource DerniereImage { get; private set; }

        // Garde-fou : une seule préparation de vignette à la fois. Étirer une
        // image de 12 mégapixels prend un moment ; si les photos arrivent plus
        // vite, on saute simplement celles de trop.
        private bool vignetteEnCours;

        private async void QuandImagePrete(object sender, ImagePreparedEventArgs e) {
            var rendu = e?.RenderedImage;
            if (rendu == null) { return; }

            // Note : ne PAS filtrer sur DockableVM.IsVisible. Ce drapeau ne dit
            // pas « le panneau est à l'écran » — N.I.N.A. le met à true au
            // chargement de la disposition pour tous les panneaux enregistrés
            // (y compris masqués) et ne le repasse à false qu'à la fermeture
            // explicite du panneau. Un panneau activé en cours de session peut
            // rester à false. Le test ci-dessous suffit de toute façon : ces
            // deux modes ne se lancent que depuis ce panneau.

            // On ne prépare la vignette que quand le panneau l'affiche :
            // pendant le réglage de la mise au point, ou pendant l'alignement.
            // Le reste du temps, ce serait du calcul pour rien.
            if (!modeReglage && phase == Phase.Attente) { return; }

            if (!vignetteEnCours) {
                vignetteEnCours = true;
                try {
                    var affichable = await AideImage.PreparerVignette(rendu, profileService);
                    if (affichable != null) {
                        DerniereImage = affichable;
                        RaisePropertyChanged(nameof(DerniereImage));
                    }
                } catch {
                    // La vignette est un confort : si elle échoue, elle ne doit
                    // jamais perturber l'alignement lui-même
                } finally {
                    vignetteEnCours = false;
                }
            }

            // Et on compte les étoiles sur cette photo (en tâche de fond)
            CompterEtoiles(rendu);
        }


        // ------------------------------------------------------------------
        // Comptage des étoiles : un bon indicateur de qualité
        // (mise au point, nuages, buée...)
        // ------------------------------------------------------------------

        // Garde-fou : une seule analyse à la fois (si les photos arrivent
        // plus vite que l'analyse, on saute simplement celles de trop)
        private bool comptageEnCours;

        // Quand a-t-on lancé la dernière détection d'étoiles COMPLÈTE ?
        //
        // Pourquoi la limiter : TPPA capture ses photos avec « detectStars:
        // false », donc N.I.N.A. ne calcule jamais l'analyse pour elles, et
        // nous devons la faire nous-mêmes — sur 11,7 millions de pixels. Or
        // au même instant, TPPA envoie exactement la même image au solveur
        // astrométrique, qui y cherche lui aussi les étoiles. On dupliquerait
        // le travail le plus lourd de la soirée, à chaque photo, en x64 émulé
        // sur ARM, pendant que le solveur en a besoin.
        //
        // Une fois toutes les 25 secondes suffit largement : cette information
        // sert à voir que les étoiles sont toujours là, pas à suivre chaque
        // cliché. En mode réglage de la mise au point, c'est une autre méthode
        // qui s'en charge (AnalyserPhotoReglage), sur chaque photo — là, c'est
        // tout l'intérêt.
        private DateTime dernierComptageComplet = DateTime.MinValue;
        private static readonly TimeSpan IntervalleComptageComplet = TimeSpan.FromSeconds(25);

        private async void CompterEtoiles(IRenderedImage rendu) {
            if (comptageEnCours || phase == Phase.Attente) { return; }
            comptageEnCours = true;
            try {
                // Si N.I.N.A. a déjà analysé cette image, on réutilise le
                // résultat : c'est gratuit, donc jamais limité
                var analyse = rendu.RawImageData?.StarDetectionAnalysis;

                if (analyse == null || analyse.DetectedStars <= 0) {
                    // Sinon il faut lancer le détecteur officiel nous-mêmes.
                    // C'est l'opération coûteuse : on l'espace.
                    if (DateTime.UtcNow - dernierComptageComplet < IntervalleComptageComplet) { return; }
                    dernierComptageComplet = DateTime.UtcNow;

                    // (sensibilité normale, sans réduction de bruit)
                    var renduAnalyse = await rendu.DetectStars(false, StarSensitivityEnum.Normal, NoiseReductionEnum.None);
                    analyse = renduAnalyse?.RawImageData?.StarDetectionAnalysis;
                }

                if (analyse != null) {
                    int n = analyse.DetectedStars;
                    if (n > 0) {
                        NbEtoilesTexte = "⭐ " + n + (n > 1 ? Langue.T(" étoiles") : Langue.T(" étoile"));

                        // La netteté (HFR) : taille moyenne des étoiles sur la
                        // photo. Plus le chiffre est PETIT, plus c'est net.
                        // (La bonne valeur dépend de votre matériel : ce qui
                        // compte, c'est qu'elle ne grimpe pas.)
                        double hfr = analyse.HFR;
                        if (!double.IsNaN(hfr) && hfr > 0) {
                            NbEtoilesTexte += Langue.T("   ·   Netteté (HFR) : ") + hfr.ToString("0.0") + Langue.T(" (petit = net)");
                        }
                    } else {
                        NbEtoilesTexte = Langue.T("⚠ Aucune étoile détectée — mise au point ? nuages ?");
                    }
                    RaisePropertyChanged(nameof(NbEtoilesTexte));
                }
            } catch {
                // Le comptage est un bonus : s'il échoue, il ne doit
                // jamais perturber l'alignement lui-même
            } finally {
                comptageEnCours = false;
            }
        }

        /// <summary>Résumé du comptage d'étoiles de la dernière photo.</summary>
        public string NbEtoilesTexte { get; private set; } = "";

        // ------------------------------------------------------------------
        // Réception des messages de TPPA
        // ------------------------------------------------------------------

        /// <summary>
        /// Appelé par N.I.N.A. chaque fois qu'un message arrive sur un canal
        /// auquel nous sommes abonnés.
        /// </summary>
        public Task OnMessageReceived(IMessage message) {
            if (message.Topic == CanalErreur) {
                // TPPA vit : on annule toute alerte du chien de garde
                tppaADonneSigneDeVie = true;
                dernierSigneTppa = DateTime.UtcNow;
                Avertissement = "";

                // Une mesure d'erreur n'arrive QUE si une résolution vient de
                // réussir : c'est notre seul signal fiable de succès
                echecsConsecutifs = 0;

                // TPPA envoie trois nombres en DEGRÉS ; on les lit par leur nom
                if (LireDouble(message.Content, "AzimuthError", out var azimutDeg)
                    && LireDouble(message.Content, "AltitudeError", out var altitudeDeg)
                    && LireDouble(message.Content, "TotalError", out var totalDeg)) {
                    phase = Phase.Ajustement;
                    derniereMesureLe = DateTime.UtcNow;
                    MettreAJourConsignes(azimutDeg, altitudeDeg, totalDeg);
                    NotifierToutChange();
                }
            } else if (message.Topic == CanalProgression) {
                // TPPA diffuse son avancement : il est bien vivant
                tppaADonneSigneDeVie = true;
                dernierSigneTppa = DateTime.UtcNow;

                // On affiche le détail technique tel quel (texte anglais de
                // TPPA : Capture, Solving, Slewing…) — c'est un petit plus
                // pour comprendre ce qui se passe
                string texteEtat = null;
                if (message.Content is NINA.Core.Model.ApplicationStatus statut && !string.IsNullOrWhiteSpace(statut.Status)) {
                    texteEtat = statut.Status;
                    DetailTechnique = texteEtat;
                }

                // ⚠ Piège de TPPA : quand une résolution échoue, il élargit le
                // rayon de recherche et RECOMMENCE, indéfiniment — avec les
                // notifications désactivées (DisableNotifications = true dans
                // son code). Rien n'apparaît à l'écran. Notre chien de garde ne
                // le rattrape pas non plus : il ne se déclenche que si TPPA est
                // muet, or ici TPPA parle, il dit juste qu'il échoue.
                //
                // Pour un débutant, ça ressemble à « ça travaille » pendant
                // vingt minutes. On compte donc les échecs et on le dit.
                bool estUnEchec = texteEtat != null
                    && (texteEtat.StartsWith("Plate solve failed", StringComparison.OrdinalIgnoreCase)
                     || texteEtat.StartsWith("Image capture failed", StringComparison.OrdinalIgnoreCase));

                if (estUnEchec) {
                    echecsConsecutifs++;
                    if (echecsConsecutifs >= SeuilAlerteEchecs) {
                        Avertissement = Langue.T("⚠ L'astrométrie échoue en boucle (") + echecsConsecutifs
                            + Langue.T(" essais de suite). TPPA continue d'essayer sans le dire. Causes les plus ")
                            + Langue.T("fréquentes, dans l'ordre : mise au point à refaire, objectif encore bouché, ")
                            + Langue.T("nuages ou buée, pose trop courte. Cliquez sur Annuler, vérifiez avec le ")
                            + Langue.T("réglage de la mise au point, puis relancez.");
                    }
                } else if (echecsConsecutifs == 0) {
                    // Pas d'échec en cours : on peut effacer une alerte périmée
                    Avertissement = "";
                }

                if (phase == Phase.Attente) {
                    // Une routine TPPA tourne (peut-être lancée depuis
                    // l'interface TPPA elle-même) : on suit le mouvement
                    phase = Phase.Mesure;
                }
                NotifierToutChange();
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Le chien de garde de la phase de mesure. Deux cas :
        ///  * 20 secondes après notre demande, TPPA n'a émis ni avancement ni
        ///    mesure : quelque chose l'a bloqué d'entrée (son message d'erreur
        ///    apparaît alors en bulle, en bas de N.I.N.A.) ;
        ///  * il a démarré, puis plus rien pendant 2 minutes : il s'est arrêté
        ///    en route (fenêtre TPPA fermée, erreur…). TPPA ne nous prévient
        ///    pas quand il s'arrête : sans ce contrôle, l'écran restait sur
        ///    « Mesure en cours… » indéfiniment.
        /// (La phase d'ajustement a son propre suivi : RafraichirFraicheur.)
        /// </summary>
        private void VerifierSigneDeVie(object sender, System.Timers.ElapsedEventArgs e) {
            try {
                if (phase != Phase.Mesure) { return; }
                var maintenant = DateTime.UtcNow;

                if (!tppaADonneSigneDeVie) {
                    if (maintenant - demarreLe > TimeSpan.FromSeconds(20)) {
                        Avertissement = Langue.T("⚠ TPPA ne répond pas. Regardez les messages d'erreur en bas de l'écran N.I.N.A. (matériel déconnecté ? plugin TPPA absent ?), puis cliquez sur Annuler pour réessayer.");
                        RaisePropertyChanged(nameof(Avertissement));
                    }
                } else if (MontureGoto && echecsConsecutifs < SeuilAlerteEchecs
                        && maintenant - dernierSigneTppa > SilenceMesure) {
                    // (En mode manuel, TPPA attend que VOUS tourniez la monture :
                    // son silence est normal, on ne dit rien.)
                    Avertissement = Langue.T("⚠ TPPA ne donne plus de nouvelles depuis plus de 2 minutes : il s'est probablement arrêté (fenêtre TPPA fermée ? erreur affichée en bas de N.I.N.A. ?). Cliquez sur Annuler, puis relancez l'alignement.");
                    RaisePropertyChanged(nameof(Avertissement));
                }
            } catch {
                // Un chien de garde ne doit jamais faire tomber la maison
            }
        }

        // ------------------------------------------------------------------
        // Pendant l'ajustement des vis : les chiffres sont-ils frais ?
        // ------------------------------------------------------------------

        /// <summary>« Mesure reçue il y a 4 s » — ou l'annonce que TPPA a fini.</summary>
        public string FraicheurTexte { get; private set; } = "";
        public Brush CouleurFraicheur { get; private set; } = BrosseGrisClair;

        /// <summary>Le bouton de fin : il change de texte quand TPPA a confirmé.</summary>
        public string TexteBoutonTerminer { get; private set; } = Langue.T("■  TERMINER");

        /// <summary>
        /// Appelé chaque seconde. Quand on tourne une vis, on veut savoir si le
        /// chiffre affiché tient compte du dernier quart de tour : on affiche
        /// donc l'âge de la dernière mesure. Et comme TPPA s'arrête sans rien
        /// dire (objectif confirmé, ou panne), c'est son silence qu'on lit :
        ///  * objectif atteint + silence = il a confirmé et terminé ;
        ///  * silence prolongé sans objectif = il s'est arrêté en route.
        /// </summary>
        private void RafraichirFraicheur() {
            string texte = "";
            Brush couleur = BrosseGrisClair;
            string bouton = Langue.T("■  TERMINER");

            if (phase == Phase.Ajustement && derniereMesureLe != DateTime.MinValue) {
                var maintenant = DateTime.UtcNow;
                double ageMesure = Math.Max(0, (maintenant - derniereMesureLe).TotalSeconds);
                double silence = Math.Max(0, (maintenant - dernierSigneTppa).TotalSeconds);
                bool objectifAtteint = !double.IsNaN(derniereErreurArcmin) && derniereErreurArcmin <= ToleranceArcmin;

                if (objectifAtteint && silence > 30) {
                    texte = Langue.T("✅ TPPA a confirmé l'alignement et s'est arrêté. Ne touchez plus aux vis — cliquez sur TERMINER.");
                    couleur = BrosseVertClair;
                    bouton = Langue.T("✓  TERMINER — ALIGNEMENT RÉUSSI");
                } else if (silence > SilenceAjustementSecondes) {
                    texte = Langue.T("⚠ TPPA ne donne plus de nouvelles depuis ") + silence.ToString("0")
                        + Langue.T(" s : il s'est arrêté (fenêtre TPPA fermée ? erreur en bas de N.I.N.A. ?). ")
                        + Langue.T("Les chiffres ci-dessus ne bougent plus. Cliquez sur TERMINER, puis relancez l'alignement.");
                    couleur = BrosseOrangeClair;
                } else if (ageMesure > 30) {
                    texte = Langue.T("⏳ Pas de nouvelle mesure depuis ") + ageMesure.ToString("0")
                        + Langue.T(" s — attendez le prochain chiffre avant de retoucher les vis.");
                    couleur = BrosseOrangeClair;
                } else {
                    texte = Langue.T("Mesure reçue il y a ") + ageMesure.ToString("0") + " s";
                }
            }

            if (texte != FraicheurTexte) { FraicheurTexte = texte; RaisePropertyChanged(nameof(FraicheurTexte)); }
            if (!ReferenceEquals(couleur, CouleurFraicheur)) { CouleurFraicheur = couleur; RaisePropertyChanged(nameof(CouleurFraicheur)); }
            if (bouton != TexteBoutonTerminer) { TexteBoutonTerminer = bouton; RaisePropertyChanged(nameof(TexteBoutonTerminer)); }
        }

        /// <summary>
        /// Lit une propriété numérique par son nom dans le contenu du message.
        /// (TPPA envoie un objet "anonyme" : on le lit par introspection,
        /// exactement comme TPPA le fait lui-même dans l'autre sens.)
        /// </summary>
        private static bool LireDouble(object contenu, string nom, out double valeur) {
            valeur = 0;
            var prop = contenu?.GetType().GetProperty(nom, BindingFlags.Instance | BindingFlags.Public);
            if (prop == null || !prop.CanRead) { return false; }
            if (prop.GetValue(contenu) is double d) { valeur = d; return true; }
            return false;
        }

        // ------------------------------------------------------------------
        // Traduction degrés -> consignes simples
        // ------------------------------------------------------------------

        // Seuils de l'échelle qualitative, en minutes d'arc (′)
        private const double SeuilParfait = 1.0;
        private const double SeuilPresque = 3.0;
        private const double SeuilUnPeu = 10.0;
        private const double SeuilBeaucoup = 30.0;

        private void MettreAJourConsignes(double azimutDeg, double altitudeDeg, double totalDeg) {
            // Conversion : 1 degré = 60 minutes d'arc
            double azimut = azimutDeg * 60.0;
            double altitude = altitudeDeg * 60.0;
            double total = Math.Abs(totalDeg * 60.0);
            derniereErreurArcmin = total;

            // Hémisphère : au sud de l'équateur, la consigne haut/bas s'inverse
            // (même logique exacte que dans le code de TPPA)
            bool hemisphereNord = profileService.ActiveProfile.AstrometrySettings.Latitude > 0;

            // Le chiffre principal : erreur totale, 1 décimale max
            ErreurTotaleTexte = total.ToString("0.0") + "′";

            // L'échelle qualitative et la couleur.
            // Priorité à la précision visée : dès qu'on passe dessous,
            // c'est vert et terminé (TPPA s'arrête de lui-même).
            if (total < SeuilParfait) {
                NiveauTexte = Langue.T("Parfait");
                CouleurEtat = BrosseVert;
            } else if (total <= ToleranceArcmin) {
                NiveauTexte = Langue.T("Objectif atteint");
                CouleurEtat = BrosseVert;
            } else if (total < SeuilPresque) {
                NiveauTexte = Langue.T("Presque");
                CouleurEtat = BrosseVert;
            } else if (total < SeuilUnPeu) {
                NiveauTexte = Langue.T("Un peu");
                CouleurEtat = BrosseOrange;
            } else if (total < SeuilBeaucoup) {
                NiveauTexte = Langue.T("Beaucoup");
                CouleurEtat = BrosseRouge;
            } else {
                NiveauTexte = Langue.T("Énormément");
                CouleurEtat = BrosseRouge;
            }

            // Terminé = précision visée atteinte (ou mieux que « Parfait »)
            bool termine = total < SeuilParfait || total <= ToleranceArcmin;

            // Objectif atteint : TPPA va s'arrêter tout seul… et couper le suivi.
            // ⚠ Pas tout de suite : il attend une 2e résolution de confirmation
            // (~10 s). D'où une VEILLE d'une minute, qui prévient l'utilisateur
            // (elle ne touche pas à la monture).
            if (termine && !veilleLanceeCetteFois) {
                veilleLanceeCetteFois = true;
                SurveillerSuivi(Langue.T("objectif atteint"));
            }

            // Les DEUX axes restent lisibles en permanence : on veut voir les
            // deux chiffres et les deux consignes, toujours. Un seul est mis en
            // avant comme « à corriger en premier » (celui dont l'erreur
            // domine) — mais l'autre n'est plus estompé.
            AzimutActif = !termine;
            AltitudeActif = !termine;
            AzimutPrioritaire = !termine && Math.Abs(azimut) >= Math.Abs(altitude);
            AltitudePrioritaire = !termine && !AzimutPrioritaire;

            // Sens des flèches — conventions relevées dans le code de TPPA :
            //  * azimut positif  -> pousser vers la GAUCHE (les deux hémisphères)
            //  * altitude positive -> l'axe pointe trop HAUT -> descendre
            //    (au nord ; inversé au sud)
            if (termine) {
                FlecheAzimut = "✓";
                FlecheAltitude = "✓";
                ConsigneAzimut = Langue.T("C'est bon !");
                ConsigneAltitude = Langue.T("C'est bon !");
            } else {
                FlecheAzimut = azimut > 0 ? "⬅" : "➡";
                ConsigneAzimut = azimut > 0 ? Langue.T("Tournez vers la GAUCHE") : Langue.T("Tournez vers la DROITE");

                bool descendre = hemisphereNord ? altitudeDeg > 0 : altitudeDeg < 0;
                FlecheAltitude = descendre ? "⬇" : "⬆";
                ConsigneAltitude = descendre ? Langue.T("Faites DESCENDRE l'axe") : Langue.T("Faites MONTER l'axe");
            }

            // Détail par vis (même format lisible : 1 décimale)
            AzimutTexte = Math.Abs(azimut).ToString("0.0") + "′";
            AltitudeTexte = Math.Abs(altitude).ToString("0.0") + "′";

            // Et surtout : ce que cette erreur donne VRAIMENT sur une pose
            MettreAJourDerive(total);
        }

        // ------------------------------------------------------------------
        // Traduction de l'erreur en filé réel sur une pose
        // ------------------------------------------------------------------

        /// <summary>
        /// Une erreur d'alignement polaire ne se juge pas en minutes d'arc dans
        /// l'absolu : elle se juge en PIXELS de filé sur la pose qu'on fait
        /// réellement. Les mêmes 10′ sont invisibles à 135 mm et rédhibitoires
        /// à 1500 mm. C'est ce chiffre-là, et lui seul, qui dit quand on peut
        /// arrêter de tourner les vis.
        ///
        /// Dérive (″) = 0,0043752 × erreur(′) × durée(s)
        ///   (rotation terrestre 7,2921e-5 rad/s, projetée sur l'écart d'axe,
        ///    convertie en secondes d'arc — 206265″ par radian)
        /// </summary>
        private void MettreAJourDerive(double erreurArcmin) {
            if (!CalculerFile(erreurArcmin, out double derivePixels, out double pose, out _)) {
                DeriveTexte = "";
                DeriveVisible = false;
                return;
            }

            string verdict;
            if (derivePixels < 0.5) {
                verdict = Langue.T("invisible — c'est déjà bon"); CouleurDerive = BrosseVert;
            } else if (derivePixels < SeuilFileInvisible) {
                verdict = Langue.T("sans conséquence — vous pouvez arrêter"); CouleurDerive = BrosseVert;
            } else if (derivePixels < SeuilFileVisible) {
                verdict = Langue.T("léger filé, encore acceptable"); CouleurDerive = BrosseOrange;
            } else {
                verdict = Langue.T("filé visible, continuez à régler"); CouleurDerive = BrosseRouge;
            }

            DeriveTexte = derivePixels.ToString("0.0", CultureInfo.InvariantCulture)
                + (derivePixels >= 2 ? Langue.T(" pixels") : Langue.T(" pixel")) + Langue.T(" de filé sur une pose de ")
                + pose.ToString("0", CultureInfo.InvariantCulture) + " s"
                + Environment.NewLine + verdict;
            DeriveVisible = true;
        }

        // En dessous de 1,5 pixel le filé ne se voit pas ; au-delà de 3, il se voit.
        private const double SeuilFileInvisible = 1.5;
        private const double SeuilFileVisible = 3.0;

        // Dérive (″) = 0,0043752 × erreur(′) × durée(s) — voir plus haut
        private const double DeriveParArcminSeconde = 0.0043752;

        /// <summary>
        /// Le filé (en pixels) que donne une erreur d'alignement sur la pose
        /// de référence. Faux si la focale ou la taille des pixels manquent.
        /// </summary>
        private bool CalculerFile(double erreurArcmin, out double pixels, out double pose, out double arcsecParPixel) {
            pixels = 0; arcsecParPixel = 0;
            pose = PoseReferenceSecondes;
            if (double.IsNaN(pose) || pose <= 0) { pose = 60.0; }

            double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;   // mm
            double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;         // µm

            // Rappel : NaN répond FAUX à toute comparaison, on le teste à part
            if (double.IsNaN(focale) || focale <= 0 || double.IsNaN(pixel) || pixel <= 0) { return false; }

            arcsecParPixel = 206.265 * pixel / focale;                              // ″ par pixel
            pixels = DeriveParArcminSeconde * erreurArcmin * pose / arcsecParPixel; // pixels sur la pose
            return true;
        }

        /// <summary>
        /// Sous le curseur « Précision visée » : ce que ce choix donne en
        /// pixels de filé avec VOTRE matériel et VOTRE pose — et, si c'est
        /// trop, la valeur à viser. La minute d'arc ne parle à personne ;
        /// le pixel, si. (Vide tant que focale et pixels ne sont pas connus.)
        /// </summary>
        public string ToleranceEffetTexte {
            get {
                if (!CalculerFile(ToleranceArcmin, out double pixels, out double pose, out double echelle)) { return ""; }

                string debut = Langue.T("→ Avec votre matériel, ") + ToleranceArcmin.ToString("0.#") + Langue.T("′ d'erreur = ")
                    + pixels.ToString("0.0") + (pixels >= 2 ? Langue.T(" pixels") : Langue.T(" pixel")) + Langue.T(" de filé sur une pose de ")
                    + pose.ToString("0") + " s : ";
                if (pixels < SeuilFileInvisible) { return debut + Langue.T("invisible ✔"); }

                // La plus grande erreur qui reste sous le seuil invisible
                // (le curseur ne descend pas sous 0,5′)
                double viser = Math.Max(0.5, Math.Floor(SeuilFileInvisible * echelle / (DeriveParArcminSeconde * pose) * 2) / 2);
                return debut + (pixels < SeuilFileVisible ? Langue.T("léger filé.") : Langue.T("filé visible ⚠"))
                    + Langue.T(" Pour qu'il disparaisse, visez ") + viser.ToString("0.#") + Langue.T("′ ou moins (ou des poses plus courtes).");
            }
        }

        public Brush CouleurToleranceEffet {
            get {
                if (!CalculerFile(ToleranceArcmin, out double pixels, out _, out _)) { return BrosseGrisClair; }
                return pixels < SeuilFileInvisible ? BrosseVertClair : BrosseOrangeClair;
            }
        }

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
            if (phase != Phase.Attente || modeReglage || demarrageEnCours) { return; }

            // Un test de la monture la fait déjà bouger : pas deux pilotes à la fois
            if (TestChargeEnCours || VerificationEnCours) {
                Avertissement = Langue.T("⚠ Un test de la monture est en cours. Attendez qu'il se termine (ou arrêtez-le dans son onglet) avant de démarrer l'alignement.");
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
                try { surveillanceSuivi?.Cancel(); } catch { }
                demarreLe = DateTime.UtcNow;
                dernierSigneTppa = demarreLe;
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

        private async Task Arreter() {
            // On note où on en était (pour « Ma soirée ») : un alignement n'est
            // « terminé » que s'il a été mesuré au moins une fois
            if (phase == Phase.Ajustement && !double.IsNaN(derniereErreurArcmin)) {
                AlignementTermineLe = DateTime.Now;
                ErreurFinaleAlignement = derniereErreurArcmin;
            }
            phase = Phase.Attente;
            Avertissement = "";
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
            try { surveillanceSuivi?.Cancel(); } catch { }
            var jeton = new CancellationTokenSource();
            surveillanceSuivi = jeton;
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

        /// <summary>Ce que TPPA fait en ce moment (texte technique, en anglais).</summary>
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

        // ------------------------------------------------------------------
        // Test de charge de la monture (diagnostic d'alimentation)
        // ------------------------------------------------------------------

        public ICommand TestChargeCommand { get; }
        public ICommand TestChargeDurCommand { get; }
        public ICommand VerifierSuiviCommand { get; }
        public ICommand ArreterTestChargeCommand { get; }

        private CancellationTokenSource arretTestCharge;

        public bool TestChargeEnCours { get; private set; }
        public bool TestChargePasEnCours => !TestChargeEnCours;
        public string TestChargeEtape { get; private set; } = "";
        public string TestChargeVerdict { get; private set; } = "";
        public bool TestChargeVerdictVisible { get; private set; }
        public Brush CouleurTestCharge { get; private set; } = BrosseGris;

        private void ArreterTestCharge() {
            arretTestCharge?.Cancel();
        }

        /// <summary>
        /// Fait travailler les deux moteurs et regarde si la liaison tient.
        /// Une monture correctement alimentée obéit et s'arrête ; une monture
        /// sous-alimentée rate des ordres — en particulier l'ordre d'ARRÊT,
        /// ce qui la laisse partir en roue libre.
        /// </summary>
        private async Task LancerTestCharge(TestCharge.Options options) {
            // Le test et la vérification générale partagent le même jeton
            // d'arrêt : jamais les deux en même temps.
            if (TestChargeEnCours || VerificationEnCours) { return; }

            var monture = telescopeMediator.GetInfo();
            if (!monture.Connected) {
                TestChargeVerdict = Langue.T("⚠ La monture n'est pas connectée. Onglet Équipement > Monture, puis revenez.");
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
                NotifierToutChange();
                return;
            }

            TestChargeEnCours = true;
            TestChargeVerdictVisible = false;
            TestChargeEtape = Langue.T("Démarrage…");
            NotifierToutChange();

            arretTestCharge = new CancellationTokenSource();
            try {
                // On fournit au test une façon de prendre une photo, sans qu'il
                // ait à connaître la caméra. null si elle n'est pas branchée.
                Func<double, System.Threading.CancellationToken, Task> photo = null;
                if (options.AvecCamera && cameraMediator.GetInfo().Connected) {
                    photo = async (pose, jeton) => {
                        var capture = new CaptureSequence(pose, CaptureSequence.ImageTypes.SNAPSHOT,
                            null, new NINA.Core.Model.Equipment.BinningMode(1, 1), 1);
                        await imagingMediator.CaptureAndPrepareImage(capture,
                            new PrepareImageParameters(false, false), jeton, null);
                    };
                }
                var test = new TestCharge(telescopeMediator, photo);
                var r = await test.Lancer(options, etape => {
                    TestChargeEtape = etape;
                    NotifierToutChange();
                }, arretTestCharge.Token);

                // --- Le verdict, en clair ---
                string v;
                if (options.SuiviSeulement) {
                    // Le sidéral vaut 15,04″/s. Une monture qui suit garde ses
                    // coordonnées : la dérive tombe à zéro. Une monture à
                    // l'arrêt voit sa position rapportée filer au sidéral.
                    double dsec = r.DeriveReposDegParSec * 3600;
                    if (dsec < 3.0) {
                        v = Langue.T("✅ LE SUIVI FONCTIONNE") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s : la monture tient sa position, elle accompagne bien le ciel.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vous pouvez lancer votre séance.");
                        CouleurTestCharge = BrosseVert;
                    } else if (dsec > 10.0) {
                        v = Langue.T("⛔ LE SUIVI N'EST PAS ACTIF") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s, soit la vitesse sidérale : la monture est mécaniquement immobile ")
                          + Langue.T("pendant que le ciel tourne.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vos étoiles seront des traits et le plate solve échouera. ")
                          + Langue.T("Allez dans Équipement > Monture : déparquez-la (Unpark), mettez Tracking sur ")
                          + Langue.T("Sidereal, cliquez sur « Set tracking rate », puis relancez cette vérification.");
                        CouleurTestCharge = BrosseRouge;
                    } else {
                        v = Langue.T("⚠ SUIVI PARTIEL") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s : la monture bouge, mais pas à la bonne vitesse.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vérifiez que le mode de suivi est bien « Sidereal » et non lunaire ou solaire.");
                        CouleurTestCharge = BrosseOrange;
                    }
                } else if (r.ArretsRefuses > 0) {
                    v = Langue.T("⛔ TEST INTERROMPU : LA MONTURE A REFUSÉ L'ORDRE D'ARRÊT") + Environment.NewLine
                      + r.Abandon
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Le test s'est arrêté aussitôt et a redemandé l'arrêt des deux axes. Regardez la monture : ")
                      + Langue.T("si elle bouge encore, coupez son alimentation. Pistes : liaison série ou USB, pilote ASCOM, alimentation.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.Mesures == 0) {
                    v = Langue.T("Test non réalisé.");
                    CouleurTestCharge = BrosseGris;
                } else if (r.PasArrete > 0) {
                    v = Langue.T("⛔ PROBLÈME CONFIRMÉ") + Environment.NewLine
                      + Langue.T("Un axe a continué de bouger APRÈS l'ordre d'arrêt (") + r.Abandon + ")."
                      + Environment.NewLine
                      + Langue.T("Le test s'est interrompu aussitôt, par sécurité, et a redemandé l'arrêt des deux axes.")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("C'est exactement ce qui fait partir la monture n'importe où en pleine séance : l'ordre d'arrêt ")
                      + Langue.T("part, la monture l'accepte sans erreur, mais l'axe ne s'immobilise pas. ")
                      + Langue.T("Pistes, dans l'ordre : tension qui chute quand les moteurs tirent du courant, ")
                      + Langue.T("puis firmware de la monture, puis liaison série.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.PasBouge > 0) {
                    v = Langue.T("⛔ La monture n'a pas obéi") + Environment.NewLine
                      + r.PasBouge + Langue.T(" fois sur ") + r.Mesures + Langue.T(", rien n'a bougé alors qu'un déplacement était commandé.")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Regardez d'abord la mécanique : freins (clutches) desserrés, courroie détendue, vis de poulie. ")
                      + Langue.T("Puis l'alimentation.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.Deconnexions > 0 || r.Erreurs > 0) {
                    v = Langue.T("⚠ La liaison est instable") + Environment.NewLine
                      + r.Deconnexions + Langue.T(" coupure(s) et ") + r.Erreurs + Langue.T(" erreur(s) pendant le test.")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Les axes obéissent, mais la communication décroche. Pistes : câble USB, ")
                      + Langue.T("Latency Timer du port série, alimentation.");
                    CouleurTestCharge = BrosseOrange;
                } else {
                    v = Langue.T("✅ La monture tient la charge") + Environment.NewLine
                      + r.Mesures + Langue.T(" mesures : les deux axes ont bougé quand il le fallait, ")
                      + Langue.T("se sont arrêtés quand il le fallait, sans aucune coupure.")
                      + (r.PhotosPrises > 0 ? Langue.T("  Et ce, avec la caméra qui tournait en même temps (")
                            + r.PhotosPrises + Langue.T(" photos).") : "")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("L'alimentation et la liaison ne sont pas en cause dans ces conditions.");
                    CouleurTestCharge = BrosseVert;
                }

                v += Environment.NewLine + Environment.NewLine
                   + Langue.T("Dérive au repos (référence) : ")
                   + (r.DeriveReposDegParSec * 3600).ToString("0.0", CultureInfo.InvariantCulture) + "″/s";
                if (r.Interrompu) { v += Environment.NewLine + Langue.T("(test interrompu avant la fin)"); }

                // Journal sur le Bureau, pour pouvoir l'envoyer et le relire
                try {
                    var chemin = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "test-monture-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                    File.WriteAllLines(chemin, r.Journal);
                    v += Environment.NewLine + Langue.T("Journal : ") + Path.GetFileName(chemin) + Langue.T(" (sur le Bureau)");
                } catch { /* pas de journal : ce n'est pas bloquant */ }

                TestChargeVerdict = v;
                TestChargeVerdictVisible = true;
            } catch (Exception ex) {
                TestChargeVerdict = Langue.T("⚠ Le test a échoué : ") + ex.Message;
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
            } finally {
                arretTestCharge?.Dispose();
                arretTestCharge = null;
                TestChargeEnCours = false;
                TestChargeEtape = "";
                NotifierToutChange();
            }
        }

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
                + Langue.T("dans l'onglet Imagerie, choisissez votre cible et lancez la série.");
            NotifierToutChange();
        }

        /// <summary>
        /// Passe en revue tout ce qui doit être vrai avant de lancer une série,
        /// et le dit en clair. L'idée est de découvrir les problèmes ici, au
        /// chaud et en une minute, plutôt qu'à 23 h après une heure de montage.
        /// </summary>
        private async Task LancerVerificationGenerale() {
            if (VerificationEnCours || TestChargeEnCours) { return; }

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
                    Ajouter("ASTAP", NiveauControle.Probleme,
                        Langue.T("Introuvable. Options > Plate Solving > chemin de astap.exe."));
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
                } catch { /* chemin exotique : on n'en fait pas un drame */ }

                // ---- 8. Le suivi (mesuré) ---------------------------------
                if (monture.Connected && !monture.AtPark) {
                    VerificationEtape = Langue.T("Mesure du suivi (20 s)…"); NotifierToutChange();
                    var test = new TestCharge(telescopeMediator);
                    var mesure = await test.Lancer(TestCharge.VerificationSuivi(), e => { }, arretTestCharge.Token);
                    double dsec = mesure.DeriveReposDegParSec * 3600;
                    if (dsec < 3.0) {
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

                        var analyse = rendu?.RawImageData?.StarDetectionAnalysis;
                        if (rendu != null && (analyse == null || analyse.DetectedStars <= 0)) {
                            var bis = await rendu.DetectStars(false, StarSensitivityEnum.Normal, NoiseReductionEnum.None);
                            analyse = bis?.RawImageData?.StarDetectionAnalysis;
                        }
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
                if (!string.IsNullOrWhiteSpace(ErreurTotaleTexte) && ErreurTotaleTexte != "—") {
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
