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
        }

        // ---- Les trois réglages de la fenêtre (gardés dans le profil) ----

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

        /// <summary>Place et taille de la fenêtre (« gauche;haut;largeur;hauteur »).</summary>
        public static string Place {
            get => reglages?.GetValueString("SoireePlace", "") ?? "";
            set => reglages?.SetValueString("SoireePlace", value);
        }

        /// <summary>Ouvre la fenêtre (ou la ramène devant si elle existe déjà).</summary>
        public static void Ouvrir() { Ouvrir(false); }

        private static void Ouvrir(bool auDemarrage) {
            var fil = Application.Current?.Dispatcher;
            if (fil == null) { return; }
            if (!fil.CheckAccess()) { fil.BeginInvoke(new Action(() => Ouvrir(auDemarrage))); return; }

            try {
                if (Alignement == null || Sequenceur == null) {
                    Notification.ShowWarning("Mode Débutant : « Ma soirée » n'est pas encore prête, réessayez dans un instant.");
                    return;
                }
                if (cerveau == null) { cerveau = new SoireeVM(Alignement, Sequenceur, Camera, Monture, Profil); }
                if (fenetre == null) { fenetre = new SoireeFenetre(cerveau); }
                fenetre.Montrer(auDemarrage);
            } catch (Exception ex) {
                Logger.Error(ex);
                Notification.ShowError("Mode Débutant : impossible d'ouvrir « Ma soirée » — " + ex.Message);
            }
        }

        // Ouverture automatique : une seule tentative, quand la fenêtre
        // principale de N.I.N.A. est vraiment à l'écran (pas pendant
        // l'écran de démarrage : notre fenêtre deviendrait la sienne).
        private static bool demarrageTraite;
        private static int ticsFenetrePrete;
        private static string dernierePlaceNina = "";

        /// <summary>Appelé par le minuteur du séquenceur (fil d'interface).</summary>
        public static void OuvrirAuDemarrageSiVoulu() {
            if (demarrageTraite) { return; }
            var principale = Application.Current?.MainWindow;
            if (principale == null || principale.GetType().Name != "MainWindow"
                || !principale.IsLoaded || !principale.IsVisible) { return; }
            // On laisse N.I.N.A. finir de s'installer : tant que sa fenêtre
            // change de place ou de taille (elle s'agrandit en démarrant), on attend.
            string place = principale.WindowState + ";" + principale.Left + ";" + principale.Top + ";"
                + principale.ActualWidth + ";" + principale.ActualHeight;
            if (place != dernierePlaceNina) { dernierePlaceNina = place; ticsFenetrePrete = 0; return; }
            if (++ticsFenetrePrete < 2) { return; }
            demarrageTraite = true;
            if (OuvrirAuDemarrage) { Ouvrir(true); }
        }

        // ------------------------------------------------------------------
        // « M'y emmener » : montrer le bon endroit de N.I.N.A.
        // ------------------------------------------------------------------

        /// <summary>Affiche un des grands onglets de N.I.N.A. (Équipement, Imagerie…).</summary>
        public static void VersOnglet(ApplicationTab onglet) {
            try { Application_?.ChangeTab(onglet); } catch (Exception ex) { Logger.Error(ex); }
            MettreNinaDevant();
        }

        /// <summary>Affiche un de nos deux panneaux, dans l'onglet Imagerie.</summary>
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
        /// l'onglet Imagerie est déjà affiché, le panneau y est.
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
