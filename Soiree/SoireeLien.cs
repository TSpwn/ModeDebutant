using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Le « standard téléphonique » de la fenêtre « Ma soirée ».
    ///
    /// Les deux panneaux (Alignement, Séquenceur) sont fabriqués par
    /// N.I.N.A., chacun de son côté, et ne se connaissent pas. La fenêtre
    /// « Ma soirée », elle, a besoin des deux. Chaque panneau vient donc
    /// s'inscrire ici à sa naissance ; et quand on demande la fenêtre, on
    /// sait où les trouver.
    /// </summary>
    public static class SoireeLien {

        public static AlignementPolaireDockableVM Alignement { get; private set; }
        public static SequenceurDockableVM Sequenceur { get; private set; }
        public static IApplicationMediator Application_ { get; private set; }
        public static ICameraMediator Camera { get; private set; }
        public static ITelescopeMediator Monture { get; private set; }
        public static IProfileService Profil { get; private set; }

        private static PluginOptionsAccessor reglages;
        private static SoireeVM cerveau;
        private static SoireeFenetre fenetre;

        /// <summary>
        /// N.I.N.A. se ferme (appelé par ModeDebutantPlugin.Teardown, sur le
        /// fil d'interface) : la fenêtre d'abord, puis ce qu'elle regardait.
        /// Chaque étape est tentée même si la précédente a raté.
        /// </summary>
        public static void Fermer() {
            ferme = true;
            FilInterface.Essayer("fermeture de la fenêtre", () => fenetre?.FermerPourDeBon());
            FilInterface.Essayer("fermeture de Ma soirée", () => cerveau?.Fermer());
            FilInterface.Essayer("fermeture du séquenceur", () => Sequenceur?.Fermer());
            FilInterface.Essayer("fermeture de l'alignement", () => Alignement?.Fermer());
            FilInterface.Essayer("fermeture du raccourci", () => {
                ecoute?.Unregister(null);
                ecoute = null;
                sonnette?.Dispose();
                sonnette = null;
            });
            fenetre = null;
            cerveau = null;
        }
        private static bool ferme;      // true = on ne rouvre plus rien

        public static void Enregistrer(AlignementPolaireDockableVM panneau) {
            Alignement = panneau;
        }

        public static void Enregistrer(SequenceurDockableVM panneau, IApplicationMediator application,
            ICameraMediator camera, ITelescopeMediator monture, IProfileService profil) {
            Sequenceur = panneau;
            Application_ = application;
            Camera = camera;
            Monture = monture;
            Profil = profil;
            reglages = new PluginOptionsAccessor(profil, Guid.Parse("3d87e151-d363-4708-bce9-5db3356abccc"));
            EcouterLeRaccourci();
        }

        // ---- Les réglages de la fenêtre (gardés dans le profil) ----

        public static bool OuvrirAuDemarrage {
            get => reglages?.GetValueBoolean("SoireeAuDemarrage", true) ?? true;
            set => reglages?.SetValueBoolean("SoireeAuDemarrage", value);
        }

        public static bool Animations {
            get => reglages?.GetValueBoolean("SoireeAnimations", true) ?? true;
            set => reglages?.SetValueBoolean("SoireeAnimations", value);
        }

        public static bool ToujoursAuDessus {
            get => reglages?.GetValueBoolean("SoireeAuDessus", false) ?? false;
            set => reglages?.SetValueBoolean("SoireeAuDessus", value);
        }

        /// <summary>Tout en rouge sombre : les yeux restent habitués au noir (éteint au départ).</summary>
        public static bool VisionNuit {
            get => reglages?.GetValueBoolean("SoireeVisionNuit", false) ?? false;
            set => reglages?.SetValueBoolean("SoireeVisionNuit", value);
        }

        /// <summary>Les couleurs de la fenêtre : le nom d'une palette (voir SoireeAmbiance.cs).</summary>
        public static string Ambiance {
            get => reglages?.GetValueString("SoireeAmbiance", "") ?? "";
            set => reglages?.SetValueString("SoireeAmbiance", value);
        }

        /// <summary>Place et taille de la fenêtre (« gauche;haut;largeur;hauteur »).</summary>
        public static string Place {
            get => reglages?.GetValueString("SoireePlace", "") ?? "";
            set => reglages?.SetValueString("SoireePlace", value);
        }

        /// <summary>Ouvre la fenêtre (ou la ramène devant si elle existe déjà).</summary>
        public static void Ouvrir() { Ouvrir(false); }

        private static void Ouvrir(bool auDemarrage, bool pleinEcran = false) {
            var fil = Application.Current?.Dispatcher;
            if (fil == null || ferme) { return; }
            if (!fil.CheckAccess()) { fil.BeginInvoke(new Action(() => Ouvrir(auDemarrage, pleinEcran))); return; }

            try {
                if (Alignement == null || Sequenceur == null) {
                    Notification.ShowWarning(Langue.T("Mode Débutant : « Ma soirée » n'est pas encore prête, réessayez dans un instant."));
                    return;
                }
                if (cerveau == null) { cerveau = new SoireeVM(Alignement, Sequenceur, Camera, Monture, Profil); }
                if (fenetre == null) { fenetre = new SoireeFenetre(cerveau); }
                fenetre.Montrer(auDemarrage, pleinEcran);
            } catch (Exception ex) {
                Logger.Error(ex);
                Notification.ShowError(Langue.T("Mode Débutant : impossible d'ouvrir « Ma soirée » — ") + ex.Message);
            }
        }

        // Ouverture automatique : une seule tentative, quand la fenêtre
        // principale de N.I.N.A. est vraiment à l'écran (pas pendant
        // l'écran de démarrage : notre fenêtre deviendrait la sienne).
        private static bool demarrageTraite;
        private static bool fermetureSurveillee;
        private static int ticsFenetrePrete;
        private static string dernierePlaceNina = "";

        /// <summary>Appelé par le minuteur du séquenceur (fil d'interface).</summary>
        public static void OuvrirAuDemarrageSiVoulu() {
            if (demarrageTraite) { return; }
            var principale = Application.Current?.MainWindow;
            if (principale == null || principale.GetType().Name != "MainWindow"
                || !principale.IsLoaded || !principale.IsVisible) { return; }
            if (!fermetureSurveillee) { fermetureSurveillee = AvantFermeture.Prevenir(principale, () => Alignement?.ArreterAvantFermeture()); }
            // On laisse N.I.N.A. finir de s'installer : tant que sa fenêtre
            // change de place ou de taille (elle s'agrandit en démarrant), on attend.
            string place = principale.WindowState + ";" + principale.Left + ";" + principale.Top + ";"
                + principale.ActualWidth + ";" + principale.ActualHeight;
            if (place != dernierePlaceNina) { dernierePlaceNina = place; ticsFenetrePrete = 0; return; }
            if (++ticsFenetrePrete < 2) { return; }
            demarrageTraite = true;
            if (LanceParLeRaccourci || OuvrirAuDemarrage) { Ouvrir(true, LanceParLeRaccourci); }
        }

        // ------------------------------------------------------------------
        // Le raccourci du bureau : « Ma soirée » en plein écran d'un double-clic
        //
        // Un raccourci ne peut pas « appuyer sur un bouton » d'un programme.
        // Il nous parle donc de deux façons, selon que N.I.N.A. tourne ou non :
        //  - N.I.N.A. est fermé : le raccourci le démarre en lui glissant un
        //    petit mot (une « variable d'environnement »), qu'on lit au
        //    démarrage ;
        //  - N.I.N.A. est déjà ouvert : le raccourci tire une sonnette que
        //    Windows tient pour nous (un « événement nommé »). On l'entend
        //    ici, et on ouvre la fenêtre. Pas de deuxième N.I.N.A. !
        // Le raccourci lui-même est décrit dans le README (« Raccourci du bureau »).
        // ------------------------------------------------------------------

        private const string MotDuRaccourci = "MODEDEBUTANT_SOIREE";   // valeur attendue : « plein »
        private const string NomSonnette = "ModeDebutant.MaSoiree";
        private static EventWaitHandle sonnette;
        private static RegisteredWaitHandle ecoute;

        /// <summary>true = N.I.N.A. a été démarré par le raccourci « Ma soirée ».</summary>
        private static bool LanceParLeRaccourci =>
            string.Equals(Environment.GetEnvironmentVariable(MotDuRaccourci), "plein", StringComparison.OrdinalIgnoreCase);

        private static void EcouterLeRaccourci() {
            if (sonnette != null) { return; }
            try {
                // AutoReset : la sonnette se remet en place toute seule après chaque coup
                sonnette = new EventWaitHandle(false, EventResetMode.AutoReset, NomSonnette);
                // Windows nous rappelle sur un fil de travail ; Ouvrir() repasse
                // de lui-même sur le fil d'interface.
                ecoute = ThreadPool.RegisterWaitForSingleObject(sonnette,
                    (etat, delaiDepasse) => Ouvrir(false, true), null, Timeout.Infinite, false);
            } catch (Exception ex) {
                Logger.Debug("Mode Debutant : raccourci du bureau - " + ex.Message);
            }
        }

        // ------------------------------------------------------------------
        // « M'y emmener » : montrer le bon endroit de N.I.N.A.
        // ------------------------------------------------------------------

        /// <summary>Affiche un des grands onglets de N.I.N.A. (Équipement, Acquisition…).</summary>
        public static void VersOnglet(ApplicationTab onglet) {
            try { Application_?.ChangeTab(onglet); } catch (Exception ex) { Logger.Error(ex); }
            MettreNinaDevant();
        }

        /// <summary>Affiche un de nos deux panneaux, dans l'onglet Acquisition.</summary>
        public static void VersPanneau(DockableVM panneau) {
            try {
                Application_?.ChangeTab(ApplicationTab.IMAGING);
                panneau.IsVisible = true;
            } catch (Exception ex) { Logger.Error(ex); }
            MettreNinaDevant();

            // Le panneau peut être rangé derrière un autre, dans le même
            // groupe d'onglets : on demande à la zone d'ancrage de le
            // montrer. Un peu plus tard, le temps que l'onglet s'affiche.
            string identifiant = panneau.ContentId;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => ActiverDansLaZoneAncrage(identifiant)));
        }

        private static void MettreNinaDevant() {
            try {
                var principale = Application.Current?.MainWindow;
                if (principale == null) { return; }
                if (principale.WindowState == WindowState.Minimized) { principale.WindowState = WindowState.Normal; }
                // Départ voulu : « Ma soirée » ne doit pas reprendre la main aussitôt
                SoireeFenetre.LaisserPasser();
                principale.Activate();
            } catch (Exception ex) { Logger.Error(ex); }
        }

        /// <summary>
        /// N.I.N.A. range ses panneaux avec la bibliothèque « AvalonDock ».
        /// Notre plugin ne la référence pas : on la manipule « à tâtons »
        /// (par réflexion), en cherchant le panneau par son identifiant. Si
        /// quoi que ce soit change dans N.I.N.A., ça ne fait simplement rien :
        /// l'onglet Acquisition est déjà affiché, le panneau y est.
        /// </summary>
        private static void ActiverDansLaZoneAncrage(string identifiant) {
            try {
                var principale = Application.Current?.MainWindow;
                if (principale == null) { return; }
                foreach (var zone in Descendants(principale)) {
                    if (zone.GetType().Name != "DockingManager") { continue; }
                    object racine = zone.GetType().GetProperty("Layout")?.GetValue(zone);
                    var panneau = ChercherPanneau(racine, identifiant, 0);
                    if (panneau == null) { continue; }
                    var type = panneau.GetType();
                    type.GetProperty("IsSelected")?.SetValue(panneau, true);
                    type.GetProperty("IsActive")?.SetValue(panneau, true);
                    return;
                }
            } catch (Exception ex) {
                Logger.Debug("Mode Debutant : activation du panneau impossible - " + ex.Message);
            }
        }

        private static object ChercherPanneau(object element, string identifiant, int profondeur) {
            if (element == null || profondeur > 12) { return null; }
            var type = element.GetType();
            if (type.GetProperty("ContentId")?.GetValue(element) as string == identifiant) { return element; }
            if (type.GetProperty("Children")?.GetValue(element) is IEnumerable enfants) {
                foreach (var enfant in enfants) {
                    var trouve = ChercherPanneau(enfant, identifiant, profondeur + 1);
                    if (trouve != null) { return trouve; }
                }
            }
            return null;
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject parent) {
            int n = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < n; i++) {
                var enfant = VisualTreeHelper.GetChild(parent, i);
                yield return enfant;
                foreach (var plusBas in Descendants(enfant)) { yield return plusBas; }
            }
        }
    }
}
