using NINA.Astrometry;
using System;
using System.Globalization;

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
    // Les calculs purs (géométrie) sont dans Calculs.cs.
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

        /// <summary>Les quatre chiffres de la fenêtre, lus une fois (sur le
        /// fil d'interface) puis transportables dans un calcul de fond.</summary>
        private sealed class FenetreCiel {
            public bool Active;
            public double AzimutDe, AzimutA, HauteurMin, HauteurMax;

            public bool ToutLHorizon {
                get {
                    double tour = Math.Abs(AzimutA - AzimutDe);
                    return tour < 0.001 || Math.Abs(tour - 360.0) < 0.001;
                }
            }

            public bool Contient(double azimut, double hauteur) {
                return Calculs.DansFenetre(azimut, hauteur, AzimutDe, AzimutA, HauteurMin, HauteurMax);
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

        private static string NomDirection(double azimut) {
            string[] noms = { Langue.T("nord"), Langue.T("nord-est"), Langue.T("est"), Langue.T("sud-est"), Langue.T("sud"), Langue.T("sud-ouest"), Langue.T("ouest"), Langue.T("nord-ouest") };
            int index = (int)Math.Round(Calculs.Normaliser360(azimut) / 45.0) % 8;
            return noms[index];
        }

        // ------------------------------------------------------------------
        // La nuit étudiée : une suite d'instants, du début de la nuit noire
        // jusqu'à l'aube (ou une durée maximale)
        // ------------------------------------------------------------------

        // Une heure d'horloge = un peu plus d'une heure de rotation du ciel
        private const double HeuresSideralesParHeure = 1.00273790935;

        // Soleil plus bas que −12° : la nuit est assez noire pour photographier
        private const double SoleilNuitNoire = -12.0;

        private sealed class NuitEtudiee {
            public DateTime[] Instants;
            public double[] TempsSideral; // temps sidéral local à chaque instant, en heures
            public double Latitude;
            public int PasMinutes;
            public bool CommenceMaintenant; // false = il fait encore jour, la nuit débute plus tard
            public bool FinitALAube;        // false = coupée par la durée maximale étudiée
        }

        /// <summary>Hauteur du Soleil (degrés) à un instant donné.</summary>
        internal static double AltitudeSoleil(DateTime instant, double lat, double lon, double elevation) {
            var observateur = new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation };
            var soleil = AstroUtil.GetMoonAndSunPosition(instant, AstroUtil.GetJulianDate(instant), observateur).Item2;
            // NOVAS donne l'ascension droite en heures
            Calculs.HauteurAzimut(soleil.RA * 15.0, soleil.Dec, AstroUtil.GetLocalSiderealTime(instant, lon), lat,
                out double hauteur, out _);
            return hauteur;
        }

        /// <summary>
        /// Prépare la nuit à étudier : dès maintenant s'il fait déjà nuit,
        /// sinon à partir de la tombée de la nuit — jusqu'à l'aube, sans
        /// dépasser heuresMax. Remplace l'ancien « 21 h en dur », faux en
        /// décembre (nuit à 17 h) comme en juin (jour jusqu'à 22 h).
        /// </summary>
        private static NuitEtudiee PreparerNuit(DateTime maintenant, double lat, double lon, double elevation, double heuresMax) {
            const int pas = 15;

            // 1. Le début : premier instant de nuit noire dans les 24 h
            DateTime debut = maintenant;
            bool nuitTrouvee = false;
            for (int i = 0; i <= 24 * 6; i++) {
                var t = maintenant.AddMinutes(10 * i);
                if (AltitudeSoleil(t, lat, lon, elevation) < SoleilNuitNoire) { debut = t; nuitTrouvee = true; break; }
            }

            // 2. La fin : l'aube, ou la durée maximale. (Sans nuit noire du
            //    tout — été des hautes latitudes — on étudie les heures qui
            //    viennent, faute de mieux.)
            DateTime fin = debut.AddHours(heuresMax);
            bool aube = false;
            if (nuitTrouvee) {
                for (int i = 1; i * 10 <= heuresMax * 60; i++) {
                    var t = debut.AddMinutes(10 * i);
                    if (AltitudeSoleil(t, lat, lon, elevation) >= SoleilNuitNoire) { fin = t; aube = true; break; }
                }
            }

            int nb = Math.Max(2, (int)((fin - debut).TotalMinutes / pas) + 1);
            var nuit = new NuitEtudiee {
                Instants = new DateTime[nb],
                TempsSideral = new double[nb],
                Latitude = lat,
                PasMinutes = pas,
                CommenceMaintenant = (debut - maintenant).TotalMinutes < 5,
                FinitALAube = aube
            };
            // Le temps sidéral avance à vitesse constante : un seul appel
            // à N.I.N.A., le reste se déduit
            double tsl0 = AstroUtil.GetLocalSiderealTime(debut, lon);
            for (int i = 0; i < nb; i++) {
                nuit.Instants[i] = debut.AddMinutes(i * pas);
                nuit.TempsSideral[i] = tsl0 + HeuresSideralesParHeure * (i * pas / 60.0);
            }
            return nuit;
        }

        // ------------------------------------------------------------------
        // Le passage d'un objet dans la fenêtre au cours de la nuit
        // ------------------------------------------------------------------

        private sealed class Passage {
            public bool Existe;
            public DateTime Entree, Sortie;
            public int Minutes;
            public bool DesLeDebut;     // déjà dans la fenêtre au premier instant étudié
            public bool JusquALaFin;    // encore dedans au dernier instant étudié
            public double HauteurMoyenne;
        }

        /// <summary>Cherche le plus long séjour continu de l'objet dans la
        /// fenêtre pendant la nuit étudiée.</summary>
        private static Passage ChercherPassage(NuitEtudiee nuit, double raDeg, double decDeg, FenetreCiel fenetre) {
            int meilleurDebut = -1, meilleureLongueur = 0, debutCourant = -1, longueurCourante = 0;
            var hauteurs = new double[nuit.Instants.Length];

            for (int i = 0; i < nuit.Instants.Length; i++) {
                Calculs.HauteurAzimut(raDeg, decDeg, nuit.TempsSideral[i], nuit.Latitude, out double hauteur, out double azimut);
                hauteurs[i] = hauteur;
                if (fenetre.Contient(azimut, hauteur)) {
                    if (debutCourant < 0) { debutCourant = i; longueurCourante = 0; }
                    longueurCourante++;
                    if (longueurCourante > meilleureLongueur) { meilleureLongueur = longueurCourante; meilleurDebut = debutCourant; }
                } else {
                    debutCourant = -1;
                }
            }

            if (meilleureLongueur == 0) { return new Passage { Existe = false }; }

            int dernier = meilleurDebut + meilleureLongueur - 1;
            double somme = 0;
            for (int i = meilleurDebut; i <= dernier; i++) { somme += hauteurs[i]; }
            return new Passage {
                Existe = true,
                Entree = nuit.Instants[meilleurDebut],
                Sortie = nuit.Instants[dernier],
                Minutes = (meilleureLongueur - 1) * nuit.PasMinutes,
                DesLeDebut = meilleurDebut == 0,
                JusquALaFin = dernier == nuit.Instants.Length - 1,
                HauteurMoyenne = somme / meilleureLongueur
            };
        }

        /// <summary>« 🏠 dans votre fenêtre de 22h30 à 0h45 (2 h 15) ».</summary>
        private static string DecrirePassage(Passage passage, NuitEtudiee nuit) {
            if (!passage.Existe || passage.Minutes < nuit.PasMinutes) {
                return Langue.T("🚫 ne passe pas dans votre fenêtre de ciel cette nuit");
            }
            string depuis = passage.DesLeDebut
                ? (nuit.CommenceMaintenant ? Langue.T("dès maintenant") : Langue.T("dès la nuit tombée (") + TexteHeure(passage.Entree) + ")")
                : Langue.T("à partir de ") + TexteHeure(passage.Entree);
            string jusqua = passage.JusquALaFin && nuit.FinitALAube ? Langue.T("jusqu'à l'aube") : Langue.T("jusqu'à ") + TexteHeure(passage.Sortie);
            return Langue.T("🏠 dans votre fenêtre ") + depuis + ", " + jusqua
                + " (" + FormatDuree(TimeSpan.FromMinutes(passage.Minutes)) + ")";
        }

        private static string TexteHeure(DateTime instant) {
            return instant.ToString("H\\hmm", CultureInfo.InvariantCulture);
        }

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

            // Dedans maintenant : jusqu'à quand ? (pas de 5 minutes, 24 h au plus)
            double totalMinutes = Math.Min((finPrevue - maintenant).TotalMinutes, 24 * 60);
            for (double m = 5; m <= totalMinutes; m += 5) {
                Calculs.HauteurAzimut(cible.RADegrees, cible.Dec, tsl0 + HeuresSideralesParHeure * m / 60.0, lat,
                    out hauteur, out azimut);
                if (!fenetre.Contient(azimut, hauteur)) {
                    var sortie = maintenant.AddMinutes(m - 5); // dernier instant encore dedans
                    int photosPossibles = secondesParPhoto > 0 ? (int)((m - 5) * 60 / secondesParPhoto) : 0;
                    return Langue.T("Fenêtre de ciel : la cible sortira de votre fenêtre vers ") + TexteHeure(sortie)
                        + Langue.T(", avant la fin de la série (") + TexteHeure(finPrevue) + Langue.T("). Les photos suivantes seraient perdues")
                        + (photosPossibles > 0 ? Langue.T(" — il y a le temps pour environ ") + photosPossibles + Langue.T(" photos.") : ".");
                }
            }
            return "";
        }
    }
}
