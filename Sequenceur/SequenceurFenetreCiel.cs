using NINA.Astrometry;
using System;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // « Ma fenêtre de ciel » — pour ceux qui n'observent pas en rase campagne.
    //
    // Depuis un balcon, une terrasse ou une cour, on ne voit qu'un MORCEAU
    // du ciel : telle plage de directions (azimut), entre telle et telle
    // hauteur (le mur du voisin en bas, l'avancée du toit en haut).
    // Sans ce réglage, le plugin raisonne comme en plein champ :
    //  - « Que photographier ce soir ? » ne propose que des cibles hautes
    //    dans le ciel… donc cachées par le toit ;
    //  - rien ne prévient quand la cible va passer derrière le mur en
    //    pleine série.
    // Avec la fenêtre : suggestions, recherche, pointage et GO en tiennent
    // compte. Désactivée par défaut — rien ne change pour un ciel dégagé.
    //
    // Les calculs purs sont dans Calculs.cs (géométrie) et CalculsNuit.cs
    // (nuit étudiée, passage dans la fenêtre).
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        /// <summary>Interrupteur de la fenêtre de ciel (défaut : non).</summary>
        public bool FenetreCielActive {
            get => reglages.GetValueBoolean(nameof(FenetreCielActive), false);
            set { reglages.SetValueBoolean(nameof(FenetreCielActive), value); FenetreChangee(); }
        }

        /// <summary>Bord GAUCHE de la fenêtre : azimut en degrés (0 = nord,
        /// 90 = est, 180 = sud, 270 = ouest).</summary>
        public string FenetreAzimutDeTexte {
            get => reglages.GetValueString(nameof(FenetreAzimutDeTexte), "0");
            set { reglages.SetValueString(nameof(FenetreAzimutDeTexte), value); FenetreChangee(); }
        }

        /// <summary>Bord DROIT de la fenêtre (en tournant vers l'est).</summary>
        public string FenetreAzimutATexte {
            get => reglages.GetValueString(nameof(FenetreAzimutATexte), "360");
            set { reglages.SetValueString(nameof(FenetreAzimutATexte), value); FenetreChangee(); }
        }

        /// <summary>Hauteur minimale visible, en degrés (défaut 15).</summary>
        public string FenetreHauteurMinTexte {
            get => reglages.GetValueString(nameof(FenetreHauteurMinTexte), "15");
            set { reglages.SetValueString(nameof(FenetreHauteurMinTexte), value); FenetreChangee(); }
        }

        /// <summary>Hauteur maximale visible, en degrés (défaut 90 = zénith).</summary>
        public string FenetreHauteurMaxTexte {
            get => reglages.GetValueString(nameof(FenetreHauteurMaxTexte), "90");
            set { reglages.SetValueString(nameof(FenetreHauteurMaxTexte), value); FenetreChangee(); }
        }

        private void FenetreChangee() {
            RaisePropertyChanged(nameof(FenetreCielActive));
            RaisePropertyChanged(nameof(FenetreAzimutDeTexte));
            RaisePropertyChanged(nameof(FenetreAzimutATexte));
            RaisePropertyChanged(nameof(FenetreHauteurMinTexte));
            RaisePropertyChanged(nameof(FenetreHauteurMaxTexte));
            RaisePropertyChanged(nameof(FenetreCielResume));
            OublierConfirmation();
        }

        /// <summary>La fenêtre redite en clair, pour vérifier d'un coup d'œil
        /// qu'on a tapé ce qu'on voulait dire.</summary>
        public string FenetreCielResume {
            get {
                var f = LireFenetre();
                if (!f.Active) { return Langue.T("Désactivée : le plugin considère que vous voyez tout le ciel."); }
                if (f.HauteurMax <= f.HauteurMin) { return Langue.T("⚠ La hauteur maximale doit être plus grande que la minimale."); }
                string directions = f.ToutLHorizon
                    ? Langue.T("tout le tour d'horizon")
                    : Langue.T("du ") + NomDirection(f.AzimutDe) + " (" + f.AzimutDe.ToString("0") + Langue.T("°) au ")
                        + NomDirection(f.AzimutA) + " (" + f.AzimutA.ToString("0") + Langue.T("°), en tournant vers la droite");
                return Langue.T("✅ Vous voyez : ") + directions + Langue.T(", entre ") + f.HauteurMin.ToString("0") + Langue.T("° et ")
                    + f.HauteurMax.ToString("0") + Langue.T("° de haut.");
            }
        }

        private FenetreCiel LireFenetre() {
            return new FenetreCiel {
                Active = FenetreCielActive,
                AzimutDe = Calculs.Nombre(FenetreAzimutDeTexte, 0),
                AzimutA = Calculs.Nombre(FenetreAzimutATexte, 360),
                HauteurMin = Calculs.Nombre(FenetreHauteurMinTexte, 15),
                HauteurMax = Calculs.Nombre(FenetreHauteurMaxTexte, 90)
            };
        }

        private static string NomDirection(double azimut) => CalculsNuit.NomDirection(azimut);

        // ------------------------------------------------------------------
        // La nuit étudiée et le passage d'un objet dans la fenêtre : les
        // calculs sont dans CalculsNuit.cs, N.I.N.A. fournit ici la position
        // du Soleil et le temps sidéral
        // ------------------------------------------------------------------

        /// <summary>Hauteur du Soleil (degrés) à un instant donné.</summary>
        internal static double AltitudeSoleil(DateTime instant, double lat, double lon, double elevation) {
            var observateur = new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation };
            var soleil = AstroUtil.GetMoonAndSunPosition(instant, AstroUtil.GetJulianDate(instant), observateur).Item2;
            // NOVAS donne l'ascension droite en heures
            Calculs.HauteurAzimut(soleil.RA * 15.0, soleil.Dec, AstroUtil.GetLocalSiderealTime(instant, lon), lat,
                out double hauteur, out _);
            return hauteur;
        }

        private static NuitEtudiee PreparerNuit(DateTime maintenant, double lat, double lon, double elevation, double heuresMax) {
            return CalculsNuit.PreparerNuit(maintenant, lat, heuresMax,
                t => AltitudeSoleil(t, lat, lon, elevation),
                t => AstroUtil.GetLocalSiderealTime(t, lon));
        }

        private static Passage ChercherPassage(NuitEtudiee nuit, double raDeg, double decDeg, FenetreCiel fenetre)
            => CalculsNuit.ChercherPassage(nuit, raDeg, decDeg, fenetre);

        private static string DecrirePassage(Passage passage, NuitEtudiee nuit) => CalculsNuit.DecrirePassage(passage, nuit);

        private static string TexteHeure(DateTime instant) => CalculsNuit.TexteHeure(instant);

        // ------------------------------------------------------------------
        // Les garde-fous : pointage et GO
        // ------------------------------------------------------------------

        /// <summary>Où est la cible en ce moment (hauteur, azimut) ?</summary>
        private void PositionMaintenant(Coordinates cible, out double hauteur, out double azimut) {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            Calculs.HauteurAzimut(cible.RADegrees, cible.Dec, AstroUtil.GetLocalSiderealTime(DateTime.Now, lon), lat,
                out hauteur, out azimut);
        }

        /// <summary>
        /// Avertissement « fenêtre » pour une série qui finirait à finPrevue.
        /// Chaîne vide = rien à signaler (fenêtre désactivée, ou la cible y
        /// reste jusqu'au bout).
        /// </summary>
        private string SouciFenetre(Coordinates cible, DateTime finPrevue, double secondesParPhoto) {
            var fenetre = LireFenetre();
            if (!fenetre.Active || fenetre.HauteurMax <= fenetre.HauteurMin) { return ""; }

            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            var maintenant = DateTime.Now;
            double tsl0 = AstroUtil.GetLocalSiderealTime(maintenant, lon);

            Calculs.HauteurAzimut(cible.RADegrees, cible.Dec, tsl0, lat, out double hauteur, out double azimut);
            if (!fenetre.Contient(azimut, hauteur)) {
                return Langue.T("Fenêtre de ciel : la cible est HORS de votre fenêtre en ce moment (direction ")
                    + NomDirection(azimut) + " " + azimut.ToString("0") + Langue.T("°, hauteur ") + hauteur.ToString("0")
                    + Langue.T("°) — vous photographieriez un mur ou un toit.");
            }

            // Dedans maintenant : jusqu'à quand ?
            int? minutes = Calculs.MinutesAvantSortie(cible.RADegrees, cible.Dec, tsl0, lat,
                CalculsNuit.MinutesEntre(maintenant, finPrevue), fenetre.Contient);
            if (minutes == null) { return ""; }
            int photosPossibles = secondesParPhoto > 0 ? (int)(minutes.Value * 60 / secondesParPhoto) : 0;
            return Langue.T("Fenêtre de ciel : la cible sortira de votre fenêtre vers ") + TexteHeure(CalculsNuit.HeureDans(maintenant, minutes.Value))
                + Langue.T(", avant la fin de la série (") + TexteHeure(finPrevue) + "). "
                + (ArretFenetreActif ? Langue.T("La série s'arrêtera toute seule à ce moment-là") : Langue.T("Les photos suivantes seraient perdues"))
                + (photosPossibles > 0 ? Langue.T(" — il y a le temps pour environ ") + photosPossibles + Langue.T(" photos.") : ".");
        }
    }
}
