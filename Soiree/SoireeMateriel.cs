using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    /// <summary>Un appareil proposé dans la liste de l'étape 1.</summary>
    public class AppareilPropose {
        public IDevice Appareil { get; }
        /// <summary>Le nom lisible (« SVBONY SV405CC »).</summary>
        public string Nom { get; }
        /// <summary>La famille du pilote (« ASCOM », « ZWOptical »…).</summary>
        public string Famille { get; }

        public AppareilPropose(IDevice appareil) {
            Appareil = appareil;
            Nom = string.IsNullOrWhiteSpace(appareil.DisplayName) ? appareil.Name : appareil.DisplayName;
            Famille = appareil.Category ?? "";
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
        // N.I.N.A. ne donne pas aux plugins la liste des appareils : seulement
        // « connecter l'appareil choisi ». La liste vit dans le « sélecteur »
        // de l'onglet Équipement (celui du menu déroulant). On va le chercher
        // par réflexion — c'est-à-dire en demandant à .NET « donne-moi le
        // champ qui s'appelle handler », même s'il n'est pas public.
        //
        // C'est fragile par nature : une future version de N.I.N.A. peut
        // renommer ce champ. Dans ce cas les sélecteurs valent null, les
        // liens « Changer » disparaissent, et tout le reste marche comme
        // avant (le lien vers l'onglet Équipement est toujours là).

        private IDeviceChooserVM selecteurCamera, selecteurMonture;
        private bool selecteursCherches;

        /// <summary>L'identifiant du faux appareil « aucun » de N.I.N.A.</summary>
        private const string AucunAppareil = "No_Device";

        private static IDeviceChooserVM TrouverSelecteur(object mediateur) {
            try {
                // Le champ est déclaré dans une classe parente : on remonte
                for (var type = mediateur.GetType(); type != null; type = type.BaseType) {
                    var champ = type.GetField("handler", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    if (champ == null) { continue; }
                    var vm = champ.GetValue(mediateur);
                    return vm?.GetType().GetProperty("DeviceChooserVM")?.GetValue(vm) as IDeviceChooserVM;
                }
            } catch (Exception ex) {
                Logger.Error(ex);
            }
            return null;
        }

        private void ChercherSelecteurs() {
            if (selecteursCherches) { return; }
            selecteursCherches = true;
            selecteurCamera = TrouverSelecteur(camera);
            selecteurMonture = TrouverSelecteur(monture);
            if (selecteurCamera == null || selecteurMonture == null) {
                Logger.Warning("Mode Debutant : selecteurs d'appareils introuvables, le choix se fera dans l'onglet Equipement");
            }
        }

        /// <summary>Le nom de l'appareil choisi dans un sélecteur (« » = aucun).</summary>
        private static string NomChoisi(IDeviceChooserVM selecteur) {
            try {
                var choisi = selecteur?.SelectedDevice;
                if (choisi == null || choisi.Id == AucunAppareil) { return ""; }
                return string.IsNullOrWhiteSpace(choisi.DisplayName) ? (choisi.Name ?? "") : choisi.DisplayName;
            } catch {
                return "";
            }
        }

        /// <summary>true = quelque chose tourne : on ne change pas de matériel maintenant.</summary>
        private bool Occupe => Sequenceur.EnCours || Sequenceur.PointageEnCours || !Alignement.EnAttente
            || connexionEnCours || rangementEnCours || changementEnCours;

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

        /// <summary>La ligne surlignée ; cliquer sur une autre = choisir cet appareil.</summary>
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
            ActualiserAppareilsCommand = new CommandeSimple(() => { _ = ChercherAppareils(); });
            FermerListeAppareilsCommand = new CommandeSimple(() => { choixOuvert = ""; Rafraichir(); });
            RangerCommand = new CommandeSimple(() => { _ = Ranger(false); });
            ReparquerCommand = new CommandeSimple(() => { _ = Ranger(true); });
        }

        private IDeviceChooserVM SelecteurOuvert => choixOuvert == "camera" ? selecteurCamera : choixOuvert == "monture" ? selecteurMonture : null;

        private void OuvrirListe(string lequel) {
            if (Occupe) { return; }
            // Un second clic sur le même lien referme la liste
            choixOuvert = choixOuvert == lequel ? "" : lequel;
            ListeAppareilsInfo = "";
            RaisePropertyChanged(nameof(ListeAppareilsInfo));
            if (choixOuvert != "") {
                RemplirListe();
                // N.I.N.A. n'a pas encore cherché (ou n'a rien trouvé) : on cherche
                if (Appareils.Count == 0) { _ = ChercherAppareils(); }
            }
            Rafraichir();
        }

        /// <summary>Recopie la liste du sélecteur de N.I.N.A., sans son faux appareil « aucun ».</summary>
        private void RemplirListe() {
            chargementListe = true;
            try {
                Appareils.Clear();
                var selecteur = SelecteurOuvert;
                var liste = selecteur?.Devices;
                if (liste != null) {
                    foreach (var appareil in liste.Where(a => a != null && a.Id != AucunAppareil).ToList()) {
                        Appareils.Add(new AppareilPropose(appareil));
                    }
                }
                string idChoisi = selecteur?.SelectedDevice?.Id;
                appareilChoisi = Appareils.FirstOrDefault(a => a.Appareil.Id == idChoisi);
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
        /// </summary>
        private async Task ChercherAppareils() {
            if (rechercheEnCours || choixOuvert == "") { return; }
            rechercheEnCours = true;
            string pour = choixOuvert;
            ListeAppareilsInfo = Langue.T("Recherche des appareils branchés… (quelques secondes)");
            RaisePropertyChanged(nameof(ListeAppareilsInfo));
            string info = "";
            try {
                if (pour == "camera") { await camera.Rescan(); } else { await monture.Rescan(); }
            } catch (Exception ex) {
                Logger.Error(ex);
                info = Langue.T("⚠ La recherche a échoué. Vérifiez le câble, puis réessayez.");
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
        /// déconnecte d'abord. N.I.N.A. retient le choix dans le profil à
        /// la première connexion réussie, comme depuis l'onglet Équipement.
        /// </summary>
        private async Task ChoisirAppareil(AppareilPropose choix) {
            var selecteur = SelecteurOuvert;
            if (selecteur == null || changementEnCours) { return; }
            if (selecteur.SelectedDevice?.Id == choix.Appareil.Id) { choixOuvert = ""; Rafraichir(); return; }
            if (Occupe) { RemplirListe(); return; }

            bool cestLaCamera = choixOuvert == "camera";
            changementEnCours = true;
            try {
                bool connecte = cestLaCamera ? camera.GetInfo().Connected : monture.GetInfo().Connected;
                if (connecte) {
                    ListeAppareilsInfo = Langue.T("Déconnexion de l'appareil précédent…");
                    RaisePropertyChanged(nameof(ListeAppareilsInfo));
                    if (cestLaCamera) { await camera.Disconnect(); } else { await monture.Disconnect(); }
                }
                selecteur.SelectedDevice = choix.Appareil;
                echecConnexion = "";
                choixOuvert = "";
            } catch (Exception ex) {
                Logger.Error(ex);
                ListeAppareilsInfo = Langue.T("⚠ Le changement n'a pas abouti : ") + ex.Message;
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
            // Pendant le parcage, le même bouton sert à l'annuler
            if (rangementEnCours) { if (parcageEnCours) { try { rangementArret?.Cancel(); } catch { } } return; }
            if (Occupe) { return; }

            bool sansParquer = parcageRate && !reessayerParcage;
            rangementEnCours = true;
            parcageRate = false;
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
                        rangementArret = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                        parquee = await monture.ParkTelescope(new Progress<NINA.Core.Model.ApplicationStatus>(), rangementArret.Token);
                    } catch (OperationCanceledException) {
                        // annulé par vous, ou trop long : traité comme un parcage raté
                    } catch (Exception ex) {
                        Logger.Error(ex);
                    } finally {
                        parcageEnCours = false;
                    }
                    if (!parquee) { parcageRate = true; return; }
                }

                Rafraichir();
                // Une exception sur un appareil ne doit pas empêcher de déconnecter l'autre
                try { if (camera.GetInfo().Connected) { await camera.Disconnect(); } } catch (Exception ex) { Logger.Error(ex); }
                try { if (monture.GetInfo().Connected) { await monture.Disconnect(); } } catch (Exception ex) { Logger.Error(ex); }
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
            ChercherSelecteurs();
            bool choixPossible = selecteurCamera != null && selecteurMonture != null;

            // ---- Les deux tuiles de l'étape 1 ----
            string camChoisie = NomChoisi(selecteurCamera), montChoisie = NomChoisi(selecteurMonture);
            Poser(nameof(CameraOk), CameraOk, cam.Connected, v => CameraOk = v);
            Poser(nameof(CameraNom), CameraNom,
                cam.Connected ? (string.IsNullOrWhiteSpace(cam.Name) ? Langue.T("Caméra") : cam.Name)
                    : camChoisie != "" ? camChoisie : choixPossible ? Langue.T("Aucune caméra choisie") : Langue.T("Caméra du profil"),
                v => CameraNom = v);
            Poser(nameof(CameraTexte), CameraTexte, cam.Connected ? Langue.T("connectée") : Langue.T("non connectée"), v => CameraTexte = v);
            Poser(nameof(MontureOk), MontureOk, mont.Connected, v => MontureOk = v);
            Poser(nameof(MontureNom), MontureNom,
                mont.Connected ? (string.IsNullOrWhiteSpace(mont.Name) ? Langue.T("Monture") : mont.Name)
                    : montChoisie != "" ? montChoisie : choixPossible ? Langue.T("Aucune monture choisie") : Langue.T("Monture du profil"),
                v => MontureNom = v);
            Poser(nameof(MontureTexte), MontureTexte,
                !mont.Connected ? Langue.T("non connectée") : mont.AtPark ? Langue.T("connectée — parquée") : mont.TrackingEnabled ? Langue.T("connectée — suivi actif") : Langue.T("connectée — suivi coupé"),
                v => MontureTexte = v);

            // ---- La liste des appareils ----
            if (affichee != 1 || !choixPossible || (Occupe && !changementEnCours && !rechercheEnCours)) { choixOuvert = ""; }
            Poser(nameof(ChangerVisible), ChangerVisible, affichee == 1 && choixPossible && !Occupe, v => ChangerVisible = v);
            Poser(nameof(ListeAppareilsVisible), ListeAppareilsVisible, choixOuvert != "", v => ListeAppareilsVisible = v);
            Poser(nameof(ListeAppareilsTitre), ListeAppareilsTitre,
                choixOuvert == "camera" ? Langue.T("QUELLE CAMÉRA UTILISER ?") : choixOuvert == "monture" ? Langue.T("QUELLE MONTURE UTILISER ?") : "",
                v => ListeAppareilsTitre = v);

            // ---- Le rangement (étape 6) ----
            var seq = Sequenceur;
            bool libre = !seq.EnCours && !seq.EnAttenteDarks && !seq.PointageEnCours && Alignement.EnAttente && !connexionEnCours && !changementEnCours;
            bool branche = cam.Connected || mont.Connected;
            // Quelque chose a été rebranché depuis : le « c'est rangé » n'est plus vrai
            if (branche && !rangementEnCours) { rangementFait = false; }
            if (!mont.Connected || mont.AtPark) { parcageRate = false; }

            string texte, bouton = "";
            Brush couleur = Gris;
            bool reparquer = false;
            if (rangementEnCours) {
                couleur = Turquoise;
                if (parcageEnCours) {
                    texte = Langue.T("La monture rejoint sa position de repos… Ne la touchez pas.");
                    bouton = Langue.T("Annuler le parcage");
                } else {
                    texte = Langue.T("Déconnexion de la caméra et de la monture…");
                }
            } else if (rangementFait) {
                couleur = Vert;
                texte = Langue.T("✓ Matériel déconnecté. Remettez le bouchon, puis coupez les alimentations. Bonne nuit !");
            } else if (parcageRate) {
                couleur = Orange;
                texte = Langue.T("⚠ La monture n'est pas arrivée à sa position de repos (parcage annulé, refusé ou trop long). ")
                    + Langue.T("Rien n'a été déconnecté. Vous pouvez réessayer, ou déconnecter quand même et la remettre en place à la main.");
                bouton = Langue.T("Déconnecter sans parquer");
                reparquer = true;
            } else {
                bool aParquer = mont.Connected && mont.CanPark && !mont.AtPark;
                texte = aParquer
                    ? Langue.T("Fini pour ce soir ? Un clic : la monture rejoint sa position de repos (elle est « parquée »), puis la caméra et la monture sont déconnectées.")
                    : mont.Connected && mont.AtPark ? Langue.T("La monture est déjà parquée : il ne reste qu'à déconnecter.")
                    : mont.Connected ? Langue.T("Votre monture ne sait pas se parquer toute seule : après la déconnexion, remettez-la à la main en position de départ.")
                    : Langue.T("Il ne reste qu'à déconnecter la caméra.");
                // Couper d'un coup une caméra encore froide la brusque : mieux vaut attendre la fin du réchauffement
                if (cam.Connected && cam.CoolerOn) {
                    couleur = Orange;
                    texte += Langue.T(" ⚠ Le refroidissement de la caméra est encore en marche : attendez qu'elle soit revenue à température (quelques minutes) avant de ranger.");
                }
                bouton = aParquer ? Langue.T("Parquer la monture et déconnecter") : Langue.T("Déconnecter le matériel");
            }

            Poser(nameof(MontrerRangement), MontrerRangement,
                affichee == 6 && (rangementEnCours || rangementFait || (libre && branche)), v => MontrerRangement = v);
            Poser(nameof(RangementTexte), RangementTexte, texte, v => RangementTexte = v);
            Poser(nameof(CouleurRangement), CouleurRangement, couleur, v => CouleurRangement = v);
            if (RangementBouton != bouton) { RangementBouton = bouton; RaisePropertyChanged(nameof(RangementBouton)); RaisePropertyChanged(nameof(RangementBoutonVisible)); }
            Poser(nameof(ReparquerVisible), ReparquerVisible, reparquer, v => ReparquerVisible = v);
        }
    }
}
