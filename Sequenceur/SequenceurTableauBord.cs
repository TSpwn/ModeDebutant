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

    /// <summary>Le tableau de bord « Tout est prêt ? » et le tic de 2 secondes.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Le tableau de bord « Tout est prêt ? »
        // L'état du matériel et des réglages en un coup d'œil, rafraîchi en
        // continu : plus besoin de découvrir les oublis un par un au clic.
        // ------------------------------------------------------------------

        private System.Windows.Threading.DispatcherTimer tableauBordMinuteur;

        /// <summary>Les lignes d'état (une par élément vérifié).</summary>
        public ObservableCollection<LigneEtat> EtatsMateriel { get; } = new ObservableCollection<LigneEtat>();

        /// <summary>« 🚦 Tout est prêt ! » / « Il manque l'essentiel »…</summary>
        public string TableauBordTitre { get; private set; } = "";

        public Brush CouleurTableauBord { get; private set; } = BrosseVert;

        private void DemarrerTableauBord() {
            // Minuteur qui "tique" sur le fil d'interface : on peut toucher
            // les listes affichées sans précaution. MinuteurEcran (Commandes.cs)
            // et non « new DispatcherTimer() » : créé ici, pendant le
            // démarrage de N.I.N.A., il ne tiquerait jamais
            tableauBordMinuteur = MinuteurEcran.Demarrer("Sequenceur", TimeSpan.FromSeconds(2), TicMinuteur);
            RafraichirTableauBord();
        }

        /// <summary>
        /// Le « tic » de 2 secondes. En préparation : tableau de bord, heure
        /// de fin estimée, météo rafraîchie de temps en temps. Pendant la
        /// série : surveillance (voir SequenceurSurveillance.cs).
        /// </summary>
        private void TicMinuteur() {
            // Une exception dans un minuteur d'interface ferait tomber
            // N.I.N.A. : on ne laisse rien remonter
            try {
                ModeDebutant.Soiree.SoireeLien.OuvrirAuDemarrageSiVoulu();
                SurveillerTraitement();
                if (phase == Phase.Preparation) {
                    RafraichirTableauBord();
                    RafraichirSiChange(nameof(DureeEstimeeTexte), DureeEstimeeTexte);
                    RafraichirSiChange(nameof(MiseAuPointVisible), MiseAuPointVisible.ToString());
                    // La météo vieillit : nouvelle lecture toutes les 30 minutes
                    if (meteoChargeeLe != default && (DateTime.UtcNow - meteoChargeeLe).TotalMinutes >= 30) {
                        meteoChargeeLe = DateTime.UtcNow; // pas de rafale si le service est en panne
                        _ = ChargerMeteo();
                    }
                } else if (phase == Phase.EnCours) {
                    SurveillerBlocage();
                    SurveillerEnDirect();
                    SurveillerFichiers();
                    SurveillerFenetre();
                    ReveillerMaterielSiPret();
                    RafraichirSiChange(nameof(TempsRestantTexte), TempsRestantTexte);
                }
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        // Dernière valeur affichée de chaque texte « vivant » : on ne
        // réveille l'écran que si le texte a réellement changé
        private readonly Dictionary<string, string> derniersTextes = new Dictionary<string, string>();

        private void RafraichirSiChange(string nom, string valeur) {
            if (derniersTextes.TryGetValue(nom, out var avant) && avant == valeur) { return; }
            derniersTextes[nom] = valeur;
            RaisePropertyChanged(nom);
        }

        // Empreinte du dernier tableau de bord affiché (voir RafraichirTableauBord)
        private string empreinteTableauBord = "";

        private void RafraichirTableauBord() {
            var lignes = new List<LigneEtat>();
            bool bloquant = false;   // rouge : la série ne peut pas partir
            bool remarque = false;   // orange : ça partira, mais en mode dégradé

            // 1. La caméra — indispensable
            if (cameraMediator.GetInfo().Connected) {
                lignes.Add(new LigneEtat(Langue.T("✅ Caméra connectée"), BrosseVertClair));
            } else {
                lignes.Add(new LigneEtat(Langue.T("❌ Caméra non connectée — onglet Équipement > Caméra"), BrosseRougeClair));
                bloquant = true;
            }

            // 2. La monture — GoTo, centrage et méridien en dépendent
            var monture = telescopeMediator.GetInfo();
            if (monture.Connected && monture.AtPark) {
                // Plus bloquant : la série (et le bouton « Pointer ») la
                // déparquent eux-mêmes. On le dit, pour que personne ne soit
                // surpris de la voir bouger.
                lignes.Add(new LigneEtat(Langue.T("✅ Monture connectée — parquée : elle sera déparquée toute seule au lancement"), BrosseVertClair));
            } else if (monture.Connected) {
                lignes.Add(new LigneEtat(Langue.T("✅ Monture connectée"), BrosseVertClair));
            } else {
                lignes.Add(new LigneEtat(Langue.T("⚠ Monture non connectée — pointage, centrage et méridien indisponibles"), BrosseOrangeClair));
                remarque = true;
            }

            // 3. Le guidage : un vrai guideur sera démarré par la série,
            // « Direct Guider » ne sert qu'au dithering
            if (LireGuideur() == TypeGuideur.Vrai) {
                lignes.Add(new LigneEtat(Langue.T("✅ Guidage connecté — il démarrera tout seul avant les photos"), BrosseVertClair));
            } else if (guiderMediator.GetInfo().Connected) {
                lignes.Add(new LigneEtat(Langue.T("✅ Guidage connecté — dithering possible"), BrosseVertClair));
            } else if (DitherActif) {
                lignes.Add(new LigneEtat(Langue.T("⚠ Pas de guideur : le dithering sera ignoré — astuce : connectez « Direct Guider » (Équipement > Guideur)"), BrosseOrangeClair));
                remarque = true;
            } else {
                lignes.Add(new LigneEtat(Langue.T("· Guidage non connecté (dithering désactivé, rien à faire)"), BrosseGriseClair));
            }

            // 3 bis. Le moteur de mise au point — seulement s'il y a à en dire
            if (focuserMediator.GetInfo().Connected) {
                lignes.Add(new LigneEtat(MiseAuPointAutoActif
                    ? Langue.T("✅ Moteur de mise au point connecté — la netteté sera refaite toute seule")
                    : Langue.T("✅ Moteur de mise au point connecté"), BrosseVertClair));
            } else if (MiseAuPointAutoActif) {
                lignes.Add(new LigneEtat(Langue.T("⚠ Moteur de mise au point non connecté — elle ne sera pas refaite toute seule (Équipement > Focuseur)"), BrosseOrangeClair));
                remarque = true;
            }

            // 4. La position — les suggestions et les calculs en dépendent
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            if (Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001) {
                lignes.Add(new LigneEtat(Langue.T("❌ Lieu non réglé — bouton « Me localiser » de « Ma soirée », ou carte 📍 du panneau Alignement"), BrosseRougeClair));
                bloquant = true;
            } else {
                lignes.Add(new LigneEtat(Langue.T("✅ Position réglée (") + Math.Abs(lat).ToString("0.#", Langue.Culture) + "° " + (lat >= 0 ? "N" : "S") + ")", BrosseVertClair));
            }

            // 5. Le matériel — le cadrage en dépend
            var champ = CalculerChampArcmin();
            double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            if (champ != null) {
                lignes.Add(new LigneEtat(Langue.T("✅ Matériel renseigné — champ ") + champ.Item1.ToString("0") + "′ × " + champ.Item2.ToString("0") + "′", BrosseVertClair));
            } else if (focale > 0) {
                lignes.Add(new LigneEtat(Langue.T("⚠ Focale connue (") + focale.ToString("0") + Langue.T(" mm) mais champ incalculable — caméra déconnectée ou taille de pixel absente"), BrosseOrangeClair));
                remarque = true;
            } else {
                lignes.Add(new LigneEtat(Langue.T("⚠ Focale non renseignée — carte 🔭 du panneau Alignement (cadrage aveugle sinon)"), BrosseOrangeClair));
                remarque = true;
            }

            // 6. Le disque des images
            try {
                var dossier = profileService.ActiveProfile.ImageFileSettings.FilePath;
                if (!string.IsNullOrWhiteSpace(dossier)) {
                    double libreGo = LireEspaceLibreGo(dossier);
                    if (double.IsNaN(libreGo)) {
                        // pas encore lu, ou lecteur illisible : on n'affiche rien
                    } else if (libreGo < 5) {
                        lignes.Add(new LigneEtat(Langue.T("⚠ Disque des images presque plein : ") + libreGo.ToString("0.#", Langue.Culture) + Langue.T(" Go libres"), BrosseOrangeClair));
                        remarque = true;
                    } else {
                        lignes.Add(new LigneEtat("✅ " + libreGo.ToString("0") + Langue.T(" Go libres pour les images"), BrosseVertClair));
                    }
                }
            } catch (Exception ex) { /* chemin invalide : on n'affiche rien */ ErreurIgnoree.Noter("afficher la place sur le disque", ex); }

            // Le verdict global, façon feu tricolore
            if (bloquant) {
                TableauBordTitre = Langue.T("🚦 Pas encore prêt — réglez les lignes rouges");
                CouleurTableauBord = BrosseRouge;
            } else if (remarque) {
                TableauBordTitre = Langue.T("🚦 Prêt à lancer (avec les remarques ci-dessous)");
                CouleurTableauBord = BrosseOrange;
            } else {
                TableauBordTitre = Langue.T("🚦 Tout est prêt — bonne nuit d'étoiles !");
                CouleurTableauBord = BrosseVert;
            }

            // On ne touche à l'écran que si quelque chose a changé : reconstruire
            // la liste toutes les 2 secondes la faisait clignoter et empêchait
            // de sélectionner son texte
            string empreinte = TableauBordTitre + "\n" + string.Join("\n", lignes.Select(l => l.Texte));
            if (empreinte == empreinteTableauBord) { return; }
            empreinteTableauBord = empreinte;

            EtatsMateriel.Clear();
            foreach (var ligne in lignes) { EtatsMateriel.Add(ligne); }
            RaisePropertyChanged(nameof(TableauBordTitre));
            RaisePropertyChanged(nameof(CouleurTableauBord));
        }

        // Place libre sur le disque des images, en Go (NaN = pas encore lue).
        // Lue en arrière-plan, au plus toutes les 30 secondes : un lecteur
        // réseau débranché peut mettre plusieurs secondes à répondre, et
        // lu directement dans le tic d'écran il figerait N.I.N.A. à chaque fois.
        private double espaceLibreGo = double.NaN;
        private string espaceLibreDossier = "";
        private DateTime espaceLibreLuLe;
        private bool espaceLibreEnLecture;

        private double LireEspaceLibreGo(string dossier) {
            if (dossier != espaceLibreDossier) {
                // Autre dossier d'images : l'ancienne valeur ne vaut plus rien
                espaceLibreDossier = dossier;
                espaceLibreGo = double.NaN;
                espaceLibreLuLe = default;
            }
            if (!espaceLibreEnLecture && (DateTime.UtcNow - espaceLibreLuLe).TotalSeconds >= 30) {
                espaceLibreEnLecture = true;
                espaceLibreLuLe = DateTime.UtcNow;
                Task.Run(() => {
                    double valeur = double.NaN;
                    try {
                        valeur = new System.IO.DriveInfo(System.IO.Path.GetPathRoot(dossier)).AvailableFreeSpace / 1e9;
                    } catch (Exception ex) { /* lecteur réseau exotique ou débranché */ ErreurIgnoree.Noter("lire la place sur le disque", ex); }
                    if (dossier == espaceLibreDossier) { espaceLibreGo = valeur; }
                    espaceLibreEnLecture = false;
                });
            }
            return espaceLibreGo;
        }
    }
}
