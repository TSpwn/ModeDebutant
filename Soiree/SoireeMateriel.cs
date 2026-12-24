using Microsoft.Win32;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    /// <summary>Un appareil proposé dans la liste de l'étape 1.</summary>
    public class AppareilPropose {
        /// <summary>L'identifiant que N.I.N.A. range dans le profil (« ASCOM.Simulator.Telescope »…).</summary>
        public string Id { get; }
        /// <summary>Le nom lisible (« SVBONY SV405CC »).</summary>
        public string Nom { get; }
        /// <summary>La famille du pilote (« ASCOM », « N.I.N.A. »…), vide si inconnue.</summary>
        public string Famille { get; }

        public AppareilPropose(string id, string nom, string famille) {
            Id = id;
            Nom = nom;
            Famille = famille ?? "";
        }
    }

    /// <summary>
    /// La partie « matériel » de la fenêtre « Ma soirée » : choisir sa
    /// caméra et sa monture (étape 1), et tout ranger en fin de nuit
    /// (étape 6). Ainsi l'onglet Équipement de N.I.N.A. ne sert plus que
    /// pour les autres appareils (focuseur, roue à filtres…).
    ///
    /// « partial » : c'est la MÊME classe que dans SoireeVM.cs, simplement
    /// rangée dans deux fichiers pour que chacun reste lisible.
    /// </summary>
    public partial class SoireeVM {

        // ------------------------------------------------------------------
        // Étape 1 : choisir la caméra et la monture
        // ------------------------------------------------------------------
        //
        // N.I.N.A. ne donne pas aux plugins sa liste détaillée des appareils.
        // Jusqu'à la 0.9.2, on allait la lire dans un champ PRIVÉ de N.I.N.A.
        // (par « réflexion ») : ça marchait, mais une mise à jour de N.I.N.A.
        // pouvait le casser du jour au lendemain. Le mainteneur de N.I.N.A.
        // a demandé de passer par l'API publique. Depuis la 0.9.3, on
        // n'utilise plus que ce que N.I.N.A. offre officiellement :
        //   - Rescan() du médiateur : refait le tour des appareils branchés et
        //     renvoie leurs IDENTIFIANTS (pas leurs noms) ;
        //   - le profil (CameraSettings.Id, TelescopeSettings.Id) : l'appareil
        //     choisi. Après un Rescan(), N.I.N.A. sélectionne de lui-même
        //     l'appareil du profil — exactement ce qu'il fait à son démarrage ;
        //   - Connect(), Disconnect() et GetDevice() du médiateur.
        // Les noms lisibles viennent du profil, de notre mémoire des appareils
        // déjà vus connectés, et du registre ASCOM (le nom de chaque pilote).

        /// <summary>L'identifiant du faux appareil « aucun » de N.I.N.A.</summary>
        private const string AucunAppareil = "No_Device";

        /// <summary>Le résultat du dernier Rescan() (null = pas encore cherché).</summary>
        private IList<string> idsCameras, idsMontures;

        /// <summary>Les appareils intégrés à N.I.N.A. ont un identifiant fixe.</summary>
        private static readonly Dictionary<string, (string nom, string famille)> AppareilsIntegres =
            new Dictionary<string, (string nom, string famille)> {
                ["4C0BBF74-0D95-41F6-AAD8-D6D58668CF2C"] = ("N.I.N.A. Simulator Camera", "N.I.N.A."),
                ["209D6981-1E09-438C-A1B6-7452F5C34A59"] = ("N.I.N.A. File Camera", "N.I.N.A."),
                ["Nikon"] = ("Nikon", "Nikon"),
            };

        /// <summary>Les appareils déjà vus connectés, gardés d'une soirée à l'autre.</summary>
        private Dictionary<string, (string nom, string famille)> appareilsVus;

        private static string FichierAppareils => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NINA", "ModeDebutant.appareils");

        private Dictionary<string, (string nom, string famille)> AppareilsVus {
            get {
                if (appareilsVus != null) { return appareilsVus; }
                appareilsVus = new Dictionary<string, (string nom, string famille)>(StringComparer.Ordinal);
                try {
                    if (File.Exists(FichierAppareils)) {
                        // Une ligne par appareil : identifiant, nom, famille (séparés par une tabulation)
                        foreach (var ligne in File.ReadAllLines(FichierAppareils)) {
                            var morceaux = ligne.Split('\t');
                            if (morceaux.Length >= 2 && morceaux[0] != "" && morceaux[1] != "") {
                                appareilsVus[morceaux[0]] = (morceaux[1], morceaux.Length > 2 ? morceaux[2] : "");
                            }
                        }
                    }
                } catch (Exception ex) {
                    Logger.Error(ex);
                }
                return appareilsVus;
            }
        }

        private static string SansTabulation(string s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

        /// <summary>Note le vrai nom d'un appareil connecté (on ne réécrit le fichier que s'il change).</summary>
        private void RetenirAppareil(IDevice appareil) {
            try {
                if (appareil == null || string.IsNullOrWhiteSpace(appareil.Id) || appareil.Id == AucunAppareil) { return; }
                string nom = SansTabulation(string.IsNullOrWhiteSpace(appareil.DisplayName) ? appareil.Name : appareil.DisplayName);
                if (nom == "") { return; }
                string famille = SansTabulation(appareil.Category);
                AppareilsVus.TryGetValue(appareil.Id, out var deja);
                if (deja.nom == nom && deja.famille == famille) { return; }
                AppareilsVus[appareil.Id] = (nom, famille);
                File.WriteAllLines(FichierAppareils,
                    AppareilsVus.Select(a => SansTabulation(a.Key) + "\t" + a.Value.nom + "\t" + a.Value.famille));
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        /// <summary>
        /// Le nom d'un pilote ASCOM, tel qu'il est inscrit dans le registre
        /// de Windows (lecture seule). C'est là qu'ASCOM range ses pilotes
        /// depuis toujours : « ASCOM.Simulator.Telescope » → « Telescope
        /// Simulator for .NET ». null = ce n'est pas un pilote ASCOM.
        /// </summary>
        private static string NomAscom(string id, bool camera) {
            // L'écran le redemande chaque seconde : le registre n'est lu qu'une fois par pilote
            string cleCache = (camera ? "C:" : "M:") + id;
            if (!nomsAscom.TryGetValue(cleCache, out var connu)) { nomsAscom[cleCache] = connu = LireNomAscom(id, camera); }
            return connu;
        }
        private static readonly Dictionary<string, string> nomsAscom = new Dictionary<string, string>(StringComparer.Ordinal);

        private static string LireNomAscom(string id, bool camera) {
            if (string.IsNullOrWhiteSpace(id) || id.Contains("\\")) { return null; }
            string type = camera ? "Camera" : "Telescope";
            foreach (var racine in new[] { @"SOFTWARE\WOW6432Node\ASCOM\", @"SOFTWARE\ASCOM\" }) {
                try {
                    using (var cle = Registry.LocalMachine.OpenSubKey(racine + type + " Drivers\\" + id)) {
                        if (cle?.GetValue("") is string nom && !string.IsNullOrWhiteSpace(nom)) { return nom.Trim(); }
                    }
                } catch (Exception ex) {
                    // registre illisible : on essaie l'autre emplacement
                    ErreurIgnoree.Noter("lire le nom d'un pilote ASCOM", ex);
                }
            }
            return null;
        }

        /// <summary>L'appareil choisi dans le profil N.I.N.A. (« » = aucun).</summary>
        private string IdChoisi(bool camera) {
            try {
                string id = camera ? profil.ActiveProfile.CameraSettings.Id : profil.ActiveProfile.TelescopeSettings.Id;
                return string.IsNullOrWhiteSpace(id) || id == AucunAppareil ? "" : id;
            } catch (Exception ex) {
                ErreurIgnoree.Noter("lire l'appareil choisi dans le profil", ex);
                return "";
            }
        }

        /// <summary>Nom et famille d'un appareil à partir de son seul identifiant.</summary>
        private (string nom, string famille) Decrire(string id, bool camera) {
            // 1. Déjà vu connecté : c'est le nom exact donné par son pilote
            if (AppareilsVus.TryGetValue(id, out var vu)) { return vu; }
            string ascom = NomAscom(id, camera);
            // 2. L'appareil du profil : N.I.N.A. y a noté son nom
            try {
                string nomProfil = camera ? profil.ActiveProfile.CameraSettings.LastDeviceName : profil.ActiveProfile.TelescopeSettings.LastDeviceName;
                if (id == IdChoisi(camera) && !string.IsNullOrWhiteSpace(nomProfil)) {
                    return (nomProfil, ascom != null ? "ASCOM" : "");
                }
            } catch (Exception ex) { ErreurIgnoree.Noter("lire le nom de l'appareil dans le profil", ex); }
            // 3. Les appareils intégrés à N.I.N.A., puis les pilotes ASCOM
            if (AppareilsIntegres.TryGetValue(id, out var integre)) { return integre; }
            if (ascom != null) { return (ascom, "ASCOM"); }
            // 4. Faute de mieux, l'identifiant lui-même, un peu nettoyé
            return (NomDeSecours(id, camera), "");
        }

        /// <summary>Un appareil réseau (Alpaca) n'a pour identifiant qu'une
        /// suite de chiffres et de lettres, illisible : on dit au moins ce que
        /// c'est, avec les derniers signes pour en distinguer deux. Son vrai
        /// nom arrive dès la première connexion.</summary>
        public static string NomDeSecours(string id, bool camera) {
            string net = id.Replace('_', ' ').Trim();
            string code = net.Replace("-", "").Trim('{', '}');
            bool illisible = code.Length >= 12 && code.All(Uri.IsHexDigit);
            if (!illisible) { return net; }
            return (camera ? Langue.T("Caméra réseau (Alpaca)") : Langue.T("Monture réseau (Alpaca)")) + " · " + code.Substring(code.Length - 4);
        }

        /// <summary>Le nom de l'appareil choisi dans le profil (« » = aucun).</summary>
        private string NomChoisi(bool camera) {
            string id = IdChoisi(camera);
            return id == "" ? "" : Decrire(id, camera).nom;
        }

        /// <summary>true = quelque chose tourne : on ne change pas de matériel maintenant.</summary>
        private bool Occupe => Sequenceur.EnCours || Sequenceur.PointageEnCours || !Alignement.EnAttente
            || connexionEnCours || rangementEnCours || changementEnCours || rechercheEnCours
            || Sequenceur.Occupation.ParUnAutre("soiree") != "";

        /// <summary>Ce que fait cette fenêtre, pour les autres écrans.</summary>
        private string OccupationActuelle() =>
            rangementEnCours ? Langue.T("le rangement du matériel")
            : changementEnCours || rechercheEnCours ? Langue.T("le changement de matériel")
            : "";

        // Les deux tuiles de l'étape 1
        public string CameraNom { get; private set; } = "";
        public string MontureNom { get; private set; } = "";
        /// <summary>false = pas de lien « Changer » (travail en cours, ou sélecteur introuvable).</summary>
        public bool ChangerVisible { get; private set; }

        // La liste, ouverte par « Changer »
        private string choixOuvert = "";      // "", "camera" ou "monture"
        private bool chargementListe, changementEnCours, rechercheEnCours;

        public bool ListeAppareilsVisible { get; private set; }
        public string ListeAppareilsTitre { get; private set; } = "";
        public string ListeAppareilsInfo { get; private set; } = "";
        public ObservableCollection<AppareilPropose> Appareils { get; } = new ObservableCollection<AppareilPropose>();

        /// <summary>L'appareil retenu. L'écrire = le choisir : la fenêtre ne le fait qu'au clic, à Entrée ou à Espace.</summary>
        public AppareilPropose AppareilChoisi {
            get => appareilChoisi;
            set {
                if (chargementListe || ReferenceEquals(value, appareilChoisi)) { return; }
                appareilChoisi = value;
                RaisePropertyChanged();
                if (value != null) { _ = ChoisirAppareil(value); }
            }
        }
        private AppareilPropose appareilChoisi;

        public ICommand ChangerCameraCommand { get; private set; }
        public ICommand ChangerMontureCommand { get; private set; }
        public ICommand ActualiserAppareilsCommand { get; private set; }
        public ICommand FermerListeAppareilsCommand { get; private set; }
        public ICommand RangerCommand { get; private set; }
        public ICommand ReparquerCommand { get; private set; }

        private void InitialiserMateriel() {
            ChangerCameraCommand = new CommandeSimple(() => OuvrirListe("camera"));
            ChangerMontureCommand = new CommandeSimple(() => OuvrirListe("monture"));
            ActualiserAppareilsCommand = new CommandeSimple(() => { _ = ChercherAppareils(true); });
            FermerListeAppareilsCommand = new CommandeSimple(() => { choixOuvert = ""; Rafraichir(); });
            RangerCommand = new CommandeSimple(() => { if (Clics.Voulu("ranger")) { _ = Ranger(false); } });
            ReparquerCommand = new CommandeSimple(() => { if (Clics.Voulu("reparquer")) { _ = Ranger(true); } });
        }

        private void OuvrirListe(string lequel) {
            if (Occupe) { return; }
            // Un second clic sur le même lien referme la liste
            choixOuvert = choixOuvert == lequel ? "" : lequel;
            ListeAppareilsInfo = "";
            cameraFroideVue = false;
            RaisePropertyChanged(nameof(ListeAppareilsInfo));
            if (choixOuvert != "") {
                RemplirListe();
                // Pas encore cherché (ou rien trouvé) : on demande à N.I.N.A. de chercher
                if (Appareils.Count == 0) { _ = ChercherAppareils(false); }
            }
            Rafraichir();
        }

        private bool cameraFroideVue;

        /// <summary>Changer de caméra débranche l'ancienne : si elle est froide, on prévient, et il faut un second clic.</summary>
        private bool CameraEncoreFroide() {
            if (choixOuvert != "camera" || cameraFroideVue || !Sequenceur.CameraARechauffer) { return false; }
            cameraFroideVue = true;
            ListeAppareilsInfo = Langue.T("⚠ La caméra connectée est encore froide : la débrancher d'un coup la brusquerait. Cliquez encore une fois pour le faire quand même.");
            RaisePropertyChanged(nameof(ListeAppareilsInfo));
            return true;
        }

        /// <summary>Remplit la liste à partir du dernier Rescan(), sans le faux appareil « aucun ».</summary>
        private void RemplirListe() {
            chargementListe = true;
            try {
                Appareils.Clear();
                bool cam = choixOuvert == "camera";
                var ids = cam ? idsCameras : idsMontures;
                if (ids != null && choixOuvert != "") {
                    foreach (var id in ids.Where(i => !string.IsNullOrWhiteSpace(i) && i != AucunAppareil).Distinct().ToList()) {
                        var (nom, famille) = Decrire(id, cam);
                        Appareils.Add(new AppareilPropose(id, nom, famille));
                    }
                }
                string idChoisi = IdChoisi(cam);
                appareilChoisi = Appareils.FirstOrDefault(a => a.Id == idChoisi);
            } catch (Exception ex) {
                Logger.Error(ex);
            } finally {
                chargementListe = false;
            }
            RaisePropertyChanged(nameof(AppareilChoisi));
        }

        /// <summary>
        /// Demande à N.I.N.A. de refaire le tour des appareils branchés
        /// (le bouton « rafraîchir » de l'onglet Équipement).
        /// N.I.N.A. grise ce bouton tant que l'appareil est connecté : on suit
        /// la même règle. À l'ouverture de la liste (demandeExplicite = false),
        /// on montre alors seulement l'appareil connecté ; un clic sur
        /// « Chercher à nouveau » (true) le déconnecte d'abord.
        /// </summary>
        private async Task ChercherAppareils(bool demandeExplicite) {
            if (rechercheEnCours || choixOuvert == "") { return; }
            if (demandeExplicite && CameraEncoreFroide()) { return; }
            rechercheEnCours = true;
            string pour = choixOuvert;
            bool cestLaCamera = pour == "camera";
            string info = "";
            try {
                bool connecte = cestLaCamera ? camera.GetInfo().Connected : monture.GetInfo().Connected;
                if (connecte && !demandeExplicite) {
                    // Pas de recherche : seulement l'appareil en place
                    var actuel = cestLaCamera ? camera.GetDevice() : monture.GetDevice();
                    var seul = new List<string>();
                    if (actuel != null && !string.IsNullOrWhiteSpace(actuel.Id)) { seul.Add(actuel.Id); }
                    if (cestLaCamera) { idsCameras = seul; } else { idsMontures = seul; }
                    info = cestLaCamera
                        ? Langue.T("La caméra est connectée : N.I.N.A. ne cherche pas d'autres appareils pendant ce temps. « Chercher à nouveau » la déconnecte d'abord.")
                        : Langue.T("La monture est connectée : N.I.N.A. ne cherche pas d'autres appareils pendant ce temps. « Chercher à nouveau » la déconnecte d'abord.");
                } else {
                    if (connecte) {
                        ListeAppareilsInfo = Langue.T("Déconnexion de l'appareil précédent…");
                        RaisePropertyChanged(nameof(ListeAppareilsInfo));
                        if (cestLaCamera) { await DeconnecterCamera(); } else { await DeconnecterMonture("autre recherche"); }
                        if (!cestLaCamera && suiviPasCoupe) { info = Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule."); }
                    }
                    ListeAppareilsInfo = Langue.T("Recherche des appareils branchés… (quelques secondes)");
                    RaisePropertyChanged(nameof(ListeAppareilsInfo));
                    if (cestLaCamera) { idsCameras = await camera.Rescan(); } else { idsMontures = await monture.Rescan(); }
                }
            } catch (Exception ex) {
                Logger.Error(ex);
                info = (info == "" ? "" : info + "\n") + Langue.T("⚠ La recherche a échoué. Vérifiez le câble, puis réessayez.");
            } finally {
                rechercheEnCours = false;
            }
            // La liste a pu être fermée, ou changée de côté, pendant la recherche
            if (choixOuvert == pour) {
                RemplirListe();
                if (info == "" && Appareils.Count == 0) {
                    info = Langue.T("Aucun appareil trouvé. Vérifiez le câble USB et l'alimentation, puis cherchez à nouveau.");
                }
            }
            ListeAppareilsInfo = info;
            RaisePropertyChanged(nameof(ListeAppareilsInfo));
            Rafraichir();
        }

        /// <summary>
        /// Un clic sur une ligne : cet appareil devient celui que le bouton
        /// « Connecter » utilisera. Si l'ancien est encore connecté, on le
        /// déconnecte d'abord. Le choix est écrit dans le profil N.I.N.A.,
        /// puis Rescan() : N.I.N.A. resélectionne alors l'appareil du profil,
        /// comme à son démarrage — et son onglet Équipement le montre aussi.
        /// </summary>
        private async Task ChoisirAppareil(AppareilPropose choix) {
            if (choixOuvert == "" || changementEnCours) { return; }
            bool cestLaCamera = choixOuvert == "camera";
            if (IdChoisi(cestLaCamera) == choix.Id) { choixOuvert = ""; Rafraichir(); return; }
            if (Occupe || CameraEncoreFroide()) { RemplirListe(); return; }

            changementEnCours = true;
            string alerteSuivi = "";
            try {
                bool connecte = cestLaCamera ? camera.GetInfo().Connected : monture.GetInfo().Connected;
                if (connecte) {
                    ListeAppareilsInfo = Langue.T("Déconnexion de l'appareil précédent…");
                    RaisePropertyChanged(nameof(ListeAppareilsInfo));
                    if (cestLaCamera) { await DeconnecterCamera(); } else { await DeconnecterMonture("autre monture"); }
                    if (!cestLaCamera && suiviPasCoupe) { alerteSuivi = Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule."); }
                }
                ListeAppareilsInfo = Langue.T("Sélection de l'appareil…");
                RaisePropertyChanged(nameof(ListeAppareilsInfo));
                if (cestLaCamera) {
                    profil.ActiveProfile.CameraSettings.Id = choix.Id;
                    profil.ActiveProfile.CameraSettings.LastDeviceName = choix.Nom;
                    idsCameras = await camera.Rescan();
                } else {
                    profil.ActiveProfile.TelescopeSettings.Id = choix.Id;
                    profil.ActiveProfile.TelescopeSettings.LastDeviceName = choix.Nom;
                    idsMontures = await monture.Rescan();
                }
                Logger.Info("Mode Debutant : " + (cestLaCamera ? "camera" : "monture") + " choisie depuis Ma soiree : " + choix.Id);
                echecConnexion = alerteSuivi; // la liste se ferme : l'avertissement passe au-dessus des boutons
                choixOuvert = "";
                ListeAppareilsInfo = "";
                RaisePropertyChanged(nameof(ListeAppareilsInfo));
            } catch (Exception ex) {
                Logger.Error(ex);
                ListeAppareilsInfo = (alerteSuivi == "" ? "" : alerteSuivi + "\n") + Langue.T("⚠ Le changement n'a pas abouti : ") + ex.Message;
                RaisePropertyChanged(nameof(ListeAppareilsInfo));
            } finally {
                changementEnCours = false;
                Rafraichir();
            }
        }

        // ------------------------------------------------------------------
        // Étape 6 : ranger (parquer la monture, puis tout déconnecter)
        // ------------------------------------------------------------------

        public bool MontrerRangement { get; private set; }
        public string RangementTexte { get; private set; } = "";
        public Brush CouleurRangement { get; private set; } = Gris;
        public string RangementBouton { get; private set; } = "";
        public bool RangementBoutonVisible => !string.IsNullOrEmpty(RangementBouton);
        /// <summary>Après un parcage raté : le petit lien « Réessayer de parquer ».</summary>
        public bool ReparquerVisible { get; private set; }

        private bool rangementEnCours, parcageEnCours, parcageRate, rangementFait;
        // Après un parcage interrompu : on regarde si la monture est bien arrêtée
        private bool verificationArret;
        private string alerteArret = ""; // « » = arrêt vérifié
        private bool suiviPasCoupe;      // la monture n'a pas confirmé la fin du suivi
        private bool parcageAnnule;      // c'est vous qui avez cliqué « Annuler le parcage »

        /// <summary>
        /// Coupe le suivi, PUIS déconnecte. N.I.N.A. ferme la liaison sans rien
        /// couper : la monture continuerait de tourner seule, tube contre le
        /// trépied au matin.
        /// </summary>
        private async Task DeconnecterMonture(string raison) {
            suiviPasCoupe = !ArretMonture.CouperSuivi(monture, raison);
            await monture.Disconnect();
        }

        /// <summary>Arrête le réchauffement en cours, PUIS déconnecte : il
        /// parlerait sinon à une caméra qui n'est plus là.</summary>
        private async Task DeconnecterCamera() {
            await Sequenceur.RechaufferAvantDeconnexion(new CancellationToken(true));
            await camera.Disconnect();
        }

        // La caméra finit de se réchauffer : le bouton permet de ne pas attendre
        private bool rechauffementAttendu;
        private bool rechauffementSaute; // vous avez cliqué « Déconnecter sans attendre »
        private bool rechauffementRate;  // la caméra refroidit encore : on ne l'a pas débranchée

        /// <returns>true = la caméra peut être débranchée.</returns>
        private async Task<bool> AttendreRechauffement() {
            if (!Sequenceur.CameraARechauffer) { return true; }
            rechauffementSaute = false;
            rechauffementAttendu = true;
            Rafraichir();
            try {
                // N.I.N.A. réchauffe en 5 minutes, et abandonne de lui-même au
                // bout de 20. On attend un peu plus que lui, jamais moins.
                rangementArret = Annulation.Remplacer(rangementArret, TimeSpan.FromMinutes(22));
                await Sequenceur.RechaufferAvantDeconnexion(rangementArret.Token);
            } catch (Exception ex) {
                Logger.Error(ex);
            } finally {
                rechauffementAttendu = false;
            }
            if (rechauffementSaute || !await Sequenceur.ResteFroide()) { return true; }
            Sequenceur.SignalerCameraFroide();
            return false;
        }

        /// <summary>Ce qu'on sait de la monture après un parcage raté : l'écran et le téléphone disent la même chose.</summary>
        private string TexteParcageRate() =>
            (alerteArret == "" ? "" : alerteArret + " ")
            + Langue.T("⚠ La monture n'est pas arrivée à sa position de repos (parcage annulé, refusé ou trop long). ")
            + (suiviPasCoupe
                ? Langue.T("Elle n'a pas confirmé la fin du suivi du ciel : coupez son alimentation avant de la laisser seule. ")
                : Langue.T("Son suivi du ciel est coupé. "));

        /// <summary>true = l'étape 6 montre le rangement (en cours ou fini) : on y reste.</summary>
        private bool RangementAffiche => rangementEnCours || rangementFait;
        private CancellationTokenSource rangementArret;

        /// <summary>
        /// « Parquer » = envoyer la monture à sa position de repos, où elle
        /// cesse de suivre le ciel. On ne déconnecte qu'ensuite : une monture
        /// déconnectée en plein suivi continuerait parfois de tourner.
        /// </summary>
        /// <param name="reessayerParcage">true = on retente le parcage après un échec.</param>
        private async Task Ranger(bool reessayerParcage) {
            // Pendant le parcage, le même bouton sert à l'annuler ; pendant le
            // réchauffement de la caméra, à ne pas attendre
            if (rangementEnCours) {
                if (parcageEnCours) { parcageAnnule = true; }
                if (rechauffementAttendu) { rechauffementSaute = true; }
                if (parcageEnCours || rechauffementAttendu) { Annulation.Arreter(rangementArret); }
                return;
            }
            if (Occupe) { return; }

            bool sansParquer = parcageRate && !reessayerParcage;
            rangementEnCours = true;
            parcageRate = false;
            alerteArret = "";
            bool sansRechauffer = rechauffementRate; // déjà essayé : ce clic-ci est « sans attendre »
            if (!sansRechauffer) { suiviPasCoupe = false; }  // sinon la monture est déjà débranchée : on garde l'avertissement
            parcageAnnule = false;
            rechauffementRate = false;
            rangementFait = false;
            etapeChoisie = 6;
            try {
                var mont = monture.GetInfo();
                if (mont.Connected && mont.CanPark && !mont.AtPark && !sansParquer) {
                    parcageEnCours = true;
                    Rafraichir();
                    bool parquee = false;
                    try {
                        // 5 minutes : largement le temps d'un demi-tour de monture
                        rangementArret = Annulation.Remplacer(rangementArret, TimeSpan.FromMinutes(5));
                        parquee = await monture.ParkTelescope(new Progress<NINA.Core.Model.ApplicationStatus>(), rangementArret.Token)
                            // N.I.N.A. répond « réussi » même quand le pilote refuse : on regarde la monture
                            && await ArretMonture.ConfirmerParcage(monture);
                    } catch (OperationCanceledException) {
                        // annulé par vous, ou trop long : traité comme un parcage raté
                    } catch (Exception ex) {
                        Logger.Error(ex);
                    } finally {
                        parcageEnCours = false;
                    }
                    if (!parquee) {
                        // Annuler n'arrête que l'attente : sans cet ordre, la
                        // monture finirait sa course toute seule. Et sans couper
                        // le suivi, elle tournerait jusqu'au matin.
                        parcageRate = true;
                        ArretMonture.Ordonner(monture, "parcage interrompu");
                        ArretMonture.CouperSuivi(monture, "parcage interrompu");
                        verificationArret = true;
                        Rafraichir();
                        try {
                            alerteArret = ArretMonture.Avertissement(await ArretMonture.Verifier(monture, "parcage interrompu"));
                            // Une seconde fois : l'arrêt a pu remettre le suivi en marche
                            suiviPasCoupe = !ArretMonture.CouperSuivi(monture, "parcage interrompu, controle");
                        } finally {
                            verificationArret = false;
                        }
                        // Vous étiez peut-être déjà parti vous coucher
                        if (!parcageAnnule) { Sequenceur.EnvoyerAlerte(Langue.T("Monture a verifier"), TexteParcageRate(), true); }
                        return;
                    }
                }

                Rafraichir();
                // La monture d'abord : elle ne doit pas attendre, en suivant le
                // ciel toute seule, que la caméra ait fini de se réchauffer.
                // Une exception sur un appareil ne doit pas empêcher de déconnecter l'autre
                try { if (monture.GetInfo().Connected) { await DeconnecterMonture("rangement"); } } catch (Exception ex) { Logger.Error(ex); }
                if (suiviPasCoupe && !sansRechauffer) {
                    Sequenceur.EnvoyerAlerte(Langue.T("Monture a verifier"), Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule."), true);
                }
                if (!sansRechauffer && !await AttendreRechauffement()) { rechauffementRate = true; return; }
                Rafraichir();
                try { if (camera.GetInfo().Connected) { await DeconnecterCamera(); } } catch (Exception ex) { Logger.Error(ex); }
                rangementFait = true;
            } finally {
                rangementEnCours = false;
                Rafraichir();
            }
        }

        // ------------------------------------------------------------------
        // Le tic : ce que l'écran affiche du matériel
        // ------------------------------------------------------------------

        private void RafraichirMateriel(CameraInfo cam, TelescopeInfo mont, int affichee) {
            // On note le vrai nom des appareils connectés : il servira dans la liste
            if (cam.Connected) { try { RetenirAppareil(camera.GetDevice()); } catch (Exception ex) { ErreurIgnoree.Noter("retenir le nom de la caméra", ex); } }
            if (mont.Connected) { try { RetenirAppareil(monture.GetDevice()); } catch (Exception ex) { ErreurIgnoree.Noter("retenir le nom de la monture", ex); } }

            // ---- Les deux tuiles de l'étape 1 ----
            string camChoisie = NomChoisi(true), montChoisie = NomChoisi(false);
            Poser(nameof(CameraOk), CameraOk, cam.Connected, v => CameraOk = v);
            Poser(nameof(CameraNom), CameraNom,
                cam.Connected ? (string.IsNullOrWhiteSpace(cam.Name) ? Langue.T("Caméra") : cam.Name)
                    : camChoisie != "" ? camChoisie : Langue.T("Aucune caméra choisie"),
                v => CameraNom = v);
            Poser(nameof(CameraTexte), CameraTexte, cam.Connected ? Langue.T("connectée") : Langue.T("non connectée"), v => CameraTexte = v);
            Poser(nameof(MontureOk), MontureOk, mont.Connected, v => MontureOk = v);
            Poser(nameof(MontureNom), MontureNom,
                mont.Connected ? (string.IsNullOrWhiteSpace(mont.Name) ? Langue.T("Monture") : mont.Name)
                    : montChoisie != "" ? montChoisie : Langue.T("Aucune monture choisie"),
                v => MontureNom = v);
            Poser(nameof(MontureTexte), MontureTexte,
                !mont.Connected ? Langue.T("non connectée") : mont.AtPark ? Langue.T("connectée — parquée") : mont.TrackingEnabled ? Langue.T("connectée — suivi actif") : Langue.T("connectée — suivi coupé"),
                v => MontureTexte = v);

            // ---- La liste des appareils ----
            if (affichee != 1 || (Occupe && !changementEnCours && !rechercheEnCours)) { choixOuvert = ""; }
            Poser(nameof(ChangerVisible), ChangerVisible, affichee == 1 && !Occupe, v => ChangerVisible = v);
            Poser(nameof(ListeAppareilsVisible), ListeAppareilsVisible, choixOuvert != "", v => ListeAppareilsVisible = v);
            Poser(nameof(ListeAppareilsTitre), ListeAppareilsTitre,
                choixOuvert == "camera" ? Langue.T("Quelle caméra utiliser ?") : choixOuvert == "monture" ? Langue.T("Quelle monture utiliser ?") : "",
                v => ListeAppareilsTitre = v);

            // ---- Le rangement (étape 6) ----
            var seq = Sequenceur;
            bool libre = !seq.EnCours && !seq.EnAttenteDarks && !seq.EnAttenteFlats && !seq.PointageEnCours && Alignement.EnAttente && !connexionEnCours && !changementEnCours && !rechercheEnCours
                && (rangementEnCours || seq.Occupation.ParUnAutre("soiree") == "");
            bool branche = cam.Connected || mont.Connected;
            // Quelque chose a été rebranché depuis : le « c'est rangé » n'est plus vrai
            if (branche && !rangementEnCours) { rangementFait = false; }
            if (!mont.Connected || mont.AtPark) { parcageRate = false; }
            if (!cam.Connected || !cam.CoolerOn) { rechauffementRate = false; }

            string texte, bouton = "";
            Brush couleur = Gris;
            bool reparquer = false;
            if (rangementEnCours) {
                couleur = Turquoise;
                if (verificationArret) {
                    texte = Langue.T("⏹ Arrêt de la monture, puis vérification qu'elle ne bouge plus…");
                } else if (parcageEnCours) {
                    texte = Langue.T("La monture rejoint sa position de repos… Ne la touchez pas.");
                    bouton = Langue.T("Annuler le parcage");
                } else if (rechauffementAttendu) {
                    texte = suiviPasCoupe
                        ? Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : coupez son alimentation maintenant. La caméra, elle, se réchauffe doucement (environ 5 minutes) avant d'être déconnectée.")
                        : Langue.T("La monture est arrêtée. La caméra se réchauffe doucement avant d'être déconnectée (environ 5 minutes) : vous pouvez laisser faire.");
                    if (suiviPasCoupe) { couleur = Orange; }
                    bouton = Langue.T("Déconnecter sans attendre");
                } else {
                    texte = Langue.T("Déconnexion de la caméra et de la monture…");
                }
            } else if (rangementFait) {
                couleur = suiviPasCoupe ? Orange : Vert;
                texte = suiviPasCoupe
                    ? Langue.T("⚠ Matériel déconnecté, mais la monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation, puis remettez le bouchon.")
                    : Langue.T("✓ Matériel déconnecté. Remettez le bouchon, puis coupez les alimentations. Bonne nuit !");
            } else if (parcageRate) {
                couleur = Orange;
                texte = TexteParcageRate()
                    + Langue.T("Rien n'a été déconnecté. Vous pouvez réessayer, ou déconnecter quand même et la remettre en place à la main.");
                bouton = Langue.T("Déconnecter sans parquer");
                reparquer = true;
            } else if (rechauffementRate) {
                couleur = Orange;
                texte = Sequenceur.TexteCameraFroide + (suiviPasCoupe ? " " + Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule.") : "");
                bouton = Langue.T("Déconnecter sans attendre");
            } else {
                bool aParquer = mont.Connected && mont.CanPark && !mont.AtPark;
                texte = aParquer
                    ? Langue.T("Fini pour ce soir ? Un clic : la monture rejoint sa position de repos (elle est « parquée »), puis la caméra et la monture sont déconnectées.")
                    : mont.Connected && mont.AtPark ? Langue.T("La monture est déjà parquée : il ne reste qu'à déconnecter.")
                    : mont.Connected ? Langue.T("Votre monture ne sait pas se parquer toute seule : après la déconnexion, remettez-la à la main en position de départ.")
                    : Langue.T("Il ne reste qu'à déconnecter la caméra.");
                // Couper d'un coup une caméra encore froide la brusque : on la réchauffe d'abord
                if (seq.CameraARechauffer) {
                    texte += Langue.T(" La caméra est encore froide : elle se réchauffera doucement (environ 5 minutes) avant d'être déconnectée.");
                }
                bouton = aParquer ? Langue.T("Parquer la monture et déconnecter") : Langue.T("Déconnecter le matériel");
            }

            Poser(nameof(MontrerRangement), MontrerRangement,
                affichee == 6 && (rangementEnCours || rangementFait || (libre && branche)), v => MontrerRangement = v);
            Poser(nameof(RangementTexte), RangementTexte, texte, v => RangementTexte = v);
            Poser(nameof(CouleurRangement), CouleurRangement, couleur, v => CouleurRangement = v);
            if (RangementBouton != bouton) { RangementBouton = bouton; Clics.Change("ranger"); RaisePropertyChanged(nameof(RangementBouton)); RaisePropertyChanged(nameof(RangementBoutonVisible)); }
            Poser(nameof(ReparquerVisible), ReparquerVisible, reparquer, v => ReparquerVisible = v);
        }
    }
}
