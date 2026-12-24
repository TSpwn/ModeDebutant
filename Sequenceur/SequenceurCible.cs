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

    /// <summary>Choisir la cible : recherche, suggestions, cadrage.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Recherche de la cible par son nom
        // ------------------------------------------------------------------

        /// <summary>Ce que l'utilisateur a tapé : « M31 », « NGC 7000 »...</summary>
        public string CibleTexte { get; set; } = "";

        /// <summary>Les objets trouvés dans la base du ciel de N.I.N.A.</summary>
        public ObservableCollection<CibleTrouvee> Resultats { get; } = new ObservableCollection<CibleTrouvee>();

        private CibleTrouvee cibleChoisie;

        /// <summary>L'objet sélectionné dans la liste (null = aucun).</summary>
        public CibleTrouvee CibleChoisie {
            get => cibleChoisie;
            set {
                cibleChoisie = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(CibleEstChoisie));
                RaisePropertyChanged(nameof(PeutPointer));
                OublierConfirmation();
            }
        }

        public bool CibleEstChoisie => CibleChoisie != null;

        /// <summary>Bouton « Pointer » actif : une cible, et aucun pointage déjà en cours.</summary>
        public bool PeutPointer => CibleChoisie != null && !pointageEnCours;

        /// <summary>Petit message sous la zone de recherche (résultat, pointage...).</summary>
        public string MessageCible { get; private set; } = "";

        public ICommand RechercherCommand { get; }

        private async Task Rechercher() {
            var texte = CibleTexte?.Trim();
            if (string.IsNullOrEmpty(texte)) {
                MessageCible = Langue.T("Tapez un nom d'objet : M31, NGC 7000, Orion…");
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }

            MessageCible = Langue.T("Recherche en cours…");
            RaisePropertyChanged(nameof(MessageCible));
            Resultats.Clear();
            CibleChoisie = null;

            try {
                // La base d'objets du ciel installée avec N.I.N.A.
                // (la même que celle de son atlas du ciel)
                var baseCiel = new DatabaseInteraction();
                var criteres = new DatabaseInteraction.DeepSkyObjectSearchParams {
                    ObjectName = texte,
                    Limit = 8,
                    // Les plus brillants d'abord (magnitude petite = brillant)
                    SearchOrder = { Field = "magnitude", Direction = "ASC" }
                };
                var objets = await baseCiel.GetDeepSkyObjects(
                    string.Empty,
                    profileService.ActiveProfile.AstrometrySettings.Horizon,
                    criteres,
                    CancellationToken.None);

                // Où sommes-nous sur Terre ? (pour savoir si l'objet est
                // au-dessus de l'horizon en ce moment)
                var latitude = Angle.ByDegree(profileService.ActiveProfile.AstrometrySettings.Latitude);
                var longitude = Angle.ByDegree(profileService.ActiveProfile.AstrometrySettings.Longitude);
                var altitudeLieu = profileService.ActiveProfile.AstrometrySettings.Elevation;
                var champ = CalculerChampArcmin(); // pour annoter le cadrage

                // Fenêtre de ciel active : on dit pour chaque objet quand il
                // y passe cette nuit (calcul de fond : il cherche l'heure de
                // la nuit noire)
                var fenetre = LireFenetre();
                NuitEtudiee nuit = null;
                if (fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin) {
                    double latDeg = latitude.Degree, lonDeg = longitude.Degree;
                    nuit = await Task.Run(() => PreparerNuit(DateTime.Now, latDeg, lonDeg, altitudeLieu, 16));
                }

                foreach (var objet in objets) {
                    string complement = AnnoterCadre(TailleArcmin(objet), champ);
                    if (nuit != null) {
                        string passage = DecrirePassage(
                            ChercherPassage(nuit, objet.Coordinates.RADegrees, objet.Coordinates.Dec, fenetre), nuit);
                        complement = string.IsNullOrEmpty(complement) ? passage : passage + "  ·  " + complement;
                    }
                    Resultats.Add(new CibleTrouvee(objet, latitude, longitude, altitudeLieu, complement));
                }

                if (Resultats.Count == 0) {
                    MessageCible = Langue.T("Aucun objet trouvé avec ce nom. Essayez « M31 », « NGC 7000 » ou un nom anglais (« Orion Nebula »).");
                } else {
                    MessageCible = Langue.T("Cliquez sur un objet dans la liste, puis sur « Pointer le télescope ».");
                    MessageCible += champ != null
                        ? Langue.T("  (Votre champ : ") + champ.Item1.ToString("0") + "′ × " + champ.Item2.ToString("0") + "′.)"
                        : Langue.T("  💡 Connectez la caméra (et renseignez focale + taille de pixel dans les options N.I.N.A.) pour vérifier le cadrage.");
                    // S'il n'y a qu'un seul résultat, on le sélectionne d'office
                    if (Resultats.Count == 1) { CibleChoisie = Resultats[0]; }
                }
            } catch (Exception ex) {
                MessageCible = Langue.T("⚠ La recherche a échoué : ") + ex.Message;
            }
            RaisePropertyChanged(nameof(MessageCible));
        }

        // ------------------------------------------------------------------
        // « Que photographier ce soir ? » — suggestions automatiques
        //
        // Tout se calcule en local (base d'objets + position du profil) :
        //  1. candidats brillants (magnitude <= 9) et étendus (>= 5')
        //  2. altitude simulée sur la nuit, un instant tous les quarts d'heure
        //     à partir de la nuit noire : il faut être déjà bien placé ET
        //     rester haut un bon moment — ou, si « Ma fenêtre de ciel » est
        //     active, passer au moins 45 minutes d'affilée dans la fenêtre
        //  3. la Lune : si elle est éclairée à plus de 40 %, on écarte tout
        //     ce qui est à moins de 30° d'elle (son halo noie les nébuleuses)
        //  4. note finale = hauteur + brillance + distance à la Lune
        // ------------------------------------------------------------------

        public ICommand ProposerCiblesCommand { get; }

        private async Task ProposerCibles() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            double elevation = profileService.ActiveProfile.AstrometrySettings.Elevation;

            if (Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001) {
                MessageCible = Langue.T("⚠ Réglez d'abord votre lieu (bouton « Me localiser » de « Ma soirée », ou carte 📍 du panneau Alignement) : les suggestions dépendent de l'endroit où vous êtes.");
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }

            MessageCible = Langue.T("🌌 Calcul des meilleures cibles pour ce soir, chez vous… (quelques secondes)");
            RaisePropertyChanged(nameof(MessageCible));
            Resultats.Clear();
            CibleChoisie = null;

            try {
                var horizon = profileService.ActiveProfile.AstrometrySettings.Horizon;
                var champ = CalculerChampArcmin(); // lu ici (thread d'interface),
                                                   // utilisé dans le calcul de fond
                // Le calcul (400 objets × 4 positions) part en tâche de fond
                // pour ne pas figer l'interface
                var fenetre = LireFenetre(); // lue ici aussi (thread d'interface)
                bool avecFenetre = fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin;
                var suggestions = await Task.Run(() => CalculerSuggestions(lat, lon, elevation, horizon, champ, fenetre));

                foreach (var suggestion in suggestions) { Resultats.Add(suggestion); }

                double illumination = AstroUtil.GetMoonIllumination(DateTime.Now,
                    new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation });
                string lune = Langue.T(" (Lune éclairée à ") + (illumination * 100).ToString("0") + " %)";
                if (suggestions.Count == 0) {
                    MessageCible = avecFenetre
                        ? Langue.T("Rien ne passe assez longtemps dans votre fenêtre de ciel cette nuit") + lune + Langue.T(". Vérifiez ses réglages (« 🏠 Ma fenêtre de ciel »), ou réessayez à une autre saison : le ciel tourne !")
                        : Langue.T("Rien d'idéal en ce moment") + lune + Langue.T(" : objets trop bas ou trop près de la Lune. Réessayez à une autre heure.");
                } else {
                    MessageCible = Langue.T("Les ") + suggestions.Count + Langue.T(" meilleures cibles de ce soir")
                        + (avecFenetre ? Langue.T(", dans votre fenêtre de ciel") : "") + lune
                        + Langue.T(". Cliquez-en une, puis « Pointer le télescope ».");
                }
                if (suggestions.Count > 0) {
                    MessageCible += champ != null
                        ? Langue.T("  (Classées aussi selon votre champ : ") + champ.Item1.ToString("0") + "′ × " + champ.Item2.ToString("0") + "′.)"
                        : Langue.T("  💡 Connectez la caméra pour que les suggestions tiennent compte de votre cadrage.");
                }
            } catch (Exception ex) {
                MessageCible = Langue.T("⚠ Le calcul a échoué : ") + ex.Message;
            }
            RaisePropertyChanged(nameof(MessageCible));
        }

        private List<CibleTrouvee> CalculerSuggestions(double lat, double lon, double elevation,
            NINA.Core.Model.CustomHorizon horizon, Tuple<double, double> champ, FenetreCiel fenetre) {
            bool avecFenetre = fenetre != null && fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin;

            // La nuit étudiée, un instant tous les quarts d'heure : dès
            // maintenant s'il fait nuit, sinon à partir de la nuit noire.
            //  - ciel dégagé : les 6 heures qui suivent (une belle soirée) ;
            //  - fenêtre de ciel : toute la nuit (la cible peut n'y entrer
            //    qu'à 2 h du matin).
            var nuit = PreparerNuit(DateTime.Now, lat, lon, elevation, avecFenetre ? 16 : 6);
            var debut = nuit.Instants[0];

            // Où est la Lune, et combien éclaire-t-elle ?
            var observateur = new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation };
            double illumination = AstroUtil.GetMoonIllumination(debut, observateur);
            var lune = AstroUtil.GetMoonPosition(debut, AstroUtil.GetJulianDate(debut), observateur);
            double raLuneDeg = lune.RA * 15.0; // NOVAS donne l'ascension droite en heures
            double decLuneDeg = lune.Dec;

            // Les candidats : brillants, étendus, les plus lumineux d'abord
            var baseCiel = new DatabaseInteraction();
            var criteres = new DatabaseInteraction.DeepSkyObjectSearchParams {
                Limit = 400,
                Magnitude = { Thru = 9.0 },
                Size = { From = TailleMinimaleArcmin * 60 }, // en SECONDES d'arc
                SearchOrder = { Field = "magnitude", Direction = "ASC" }
            };
            var objets = baseCiel.GetDeepSkyObjects(string.Empty, horizon, criteres, CancellationToken.None).Result;

            var latAngle = Angle.ByDegree(lat);
            var lonAngle = Angle.ByDegree(lon);
            var notes = new List<Tuple<double, CibleTrouvee>>();

            foreach (var objet in objets) {
                double raDeg = objet.Coordinates.RADegrees, decDeg = objet.Coordinates.Dec;
                double note;
                string complement;

                if (avecFenetre) {
                    // Il faut passer au moins 45 minutes d'affilée dans la fenêtre
                    var passage = ChercherPassage(nuit, raDeg, decDeg, fenetre);
                    if (!passage.Existe || passage.Minutes < 45) { continue; }

                    note = Math.Min(passage.Minutes, 240) / 4.0     // longtemps visible = bien (plafonné à 4 h)
                        + passage.HauteurMoyenne / 2.0;             // haut dans la fenêtre = moins d'atmosphère
                    if (passage.DesLeDebut) { note += 10; }         // faisable sans attendre
                    complement = DecrirePassage(passage, nuit);
                } else {
                    // L'altitude au fil de la soirée : il faut être déjà bien
                    // placé ET rester haut un bon moment
                    Calculs.HauteurAzimut(raDeg, decDeg, nuit.TempsSideral[0], lat, out double altDebut, out _);
                    if (altDebut < 25) { continue; } // trop bas dès le départ

                    double maxAlt = altDebut;
                    var heureMax = nuit.Instants[0];
                    int instantsBienHaut = 0;
                    for (int i = 0; i < nuit.Instants.Length; i++) {
                        Calculs.HauteurAzimut(raDeg, decDeg, nuit.TempsSideral[i], lat, out double alt, out _);
                        if (alt > maxAlt) { maxAlt = alt; heureMax = nuit.Instants[i]; }
                        if (alt > 30) { instantsBienHaut++; }
                    }
                    // jamais assez haut, ou moins d'1 h 30 au-dessus de 30°
                    if (maxAlt < 35 || instantsBienHaut * nuit.PasMinutes < 90) { continue; }

                    note = maxAlt; // haut = bien
                    complement = Langue.T("🌟 au mieux ") + maxAlt.ToString("0") + Langue.T("° vers ") + heureMax.ToString(Langue.EnAnglais ? "HH\\:00" : "HH\\h");
                }

                // La Lune gêne-t-elle ?
                double distanceLune = Calculs.SeparationDegres(raDeg, decDeg, raLuneDeg, decLuneDeg);
                if (illumination > 0.4 && distanceLune < 30) { continue; }

                double magnitude = objet.Magnitude ?? 9.0;
                note += (10.0 - magnitude) * 5.0                // brillant = bien
                    + Math.Min(distanceLune, 60.0) / 3.0;       // loin de la Lune = bien

                // Le cadrage compte aussi : bonus pour les objets qui font de
                // belles images dans VOTRE champ, malus pour les timbres-poste
                // et ce qui déborde largement
                double? taille = TailleArcmin(objet);
                var conseilCadre = AnnoterCadre(taille, champ);
                if (champ != null && taille.HasValue && taille.Value > 0) {
                    double ratio = taille.Value / Math.Min(champ.Item1, champ.Item2);
                    if (ratio >= 0.15 && ratio <= 1.1) { note += 15; }        // taille idéale
                    else if (ratio < 0.04) { note -= 25; }                    // timbre-poste
                    else if (ratio > 1.1) { note -= 5; }                      // déborde un peu
                }

                if (!string.IsNullOrEmpty(conseilCadre)) { complement += "  ·  " + conseilCadre; }
                notes.Add(Tuple.Create(note, new CibleTrouvee(objet, latAngle, lonAngle, elevation, complement)));
            }

            return notes.OrderByDescending(x => x.Item1).Take(5).Select(x => x.Item2).ToList();
        }

        // ------------------------------------------------------------------
        // Le cadrage : votre champ de vision comparé à la taille de l'objet
        // ------------------------------------------------------------------

        /// <summary>
        /// Champ de vision (largeur, hauteur) en minutes d'arc, calculé avec
        /// la focale du profil et le capteur de la caméra connectée.
        /// null = pas calculable (focale/pixel non renseignés ou caméra
        /// déconnectée) — dans ce cas on n'annote simplement rien.
        /// </summary>
        private Tuple<double, double> CalculerChampArcmin() {
            try {
                double focaleMm = profileService.ActiveProfile.TelescopeSettings.FocalLength;
                double pixelMicrons = profileService.ActiveProfile.CameraSettings.PixelSize;
                var camera = cameraMediator.GetInfo();
                // ⚠ Tester NaN explicitement : une case jamais remplie du profil
                // vaut NaN, et « NaN <= 0 » est FAUX. Sans ce test, le calcul
                // renvoyait un champ « NaN′ × NaN′ » que le tableau de bord
                // affichait fièrement avec une coche verte. Vu en vrai le
                // 2026-08-29 (FocalLength = NaN dans le profil de l'utilisateur).
                if (double.IsNaN(focaleMm) || double.IsNaN(pixelMicrons)
                    || focaleMm <= 0 || pixelMicrons <= 0
                    || !camera.Connected || camera.XSize <= 0 || camera.YSize <= 0) {
                    return null;
                }
                // La formule classique : 206,265 × taille de pixel (µm) /
                // focale (mm) = secondes d'arc par pixel
                double arcsecParPixel = 206.265 * pixelMicrons / focaleMm;
                return Tuple.Create(camera.XSize * arcsecParPixel / 60.0, camera.YSize * arcsecParPixel / 60.0);
            } catch (Exception ex) {
                ErreurIgnoree.Noter("calculer le champ de la caméra", ex);
                return null;
            }
        }

        // En dessous, un objet n'est qu'un point dans un petit télescope : il
        // n'a rien à faire dans les suggestions d'un débutant
        internal const double TailleMinimaleArcmin = 5;

        /// <summary>
        /// La taille d'un objet en minutes d'arc.
        /// ⚠ Piège : la base du ciel de N.I.N.A. compte en SECONDES d'arc (M 51
        /// y mesure 648, soit 11′). Lue telle quelle, la taille était 60 fois
        /// trop grande : M 51 « débordait » d'un cadre de 8°.
        /// </summary>
        public static double? TailleArcmin(DeepSkyObject objet) => objet.Size / 60.0;

        /// <summary>
        /// Traduit « taille de l'objet vs petit côté du cadre » en conseil.
        /// Évite les deux déceptions classiques du débutant : l'objet
        /// gigantesque qui déborde (M31 !) et le timbre-poste invisible.
        /// </summary>
        public static string AnnoterCadre(double? tailleArcmin, Tuple<double, double> champ) {
            if (champ == null || !tailleArcmin.HasValue || tailleArcmin.Value <= 0) { return ""; }
            double petitCote = Math.Min(champ.Item1, champ.Item2);
            if (petitCote <= 0) { return ""; }
            double ratio = tailleArcmin.Value / petitCote;

            if (ratio > 1.1) { return Langue.T("⚠ déborde de votre cadre — visez le cœur"); }
            if (ratio >= 0.5) { return Langue.T("🖼 remplit superbement votre cadre"); }
            if (ratio >= 0.15) { return Langue.T("🖼 belle taille dans votre cadre"); }
            if (ratio >= 0.04) { return Langue.T("assez petit dans votre cadre"); }
            return Langue.T("⚠ minuscule pour votre champ (timbre-poste)");
        }
    }
}
