using System;
using System.Globalization;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // Les calculs « purs » de la fenêtre de ciel et de la nuit étudiée.
    //
    // Ils étaient enfermés dans l'écran du séquenceur ; les voici à part :
    // aucun matériel, aucun écran, aucun appel à N.I.N.A. La position du
    // Soleil et le temps sidéral sont FOURNIS par l'appelant (N.I.N.A. en
    // vrai, une formule simple dans les tests).
    // ----------------------------------------------------------------------

    /// <summary>Les quatre chiffres de la fenêtre, lus une fois (sur le
    /// fil d'interface) puis transportables dans un calcul de fond.</summary>
    public sealed class FenetreCiel {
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

    /// <summary>La nuit étudiée : une suite d'instants, du début de la nuit
    /// noire jusqu'à l'aube (ou une durée maximale).</summary>
    public sealed class NuitEtudiee {
        public DateTime[] Instants;
        public double[] TempsSideral; // temps sidéral local à chaque instant, en heures
        public double Latitude;
        public int PasMinutes;
        public bool CommenceMaintenant; // false = il fait encore jour, la nuit débute plus tard
        public bool FinitALAube;        // false = coupée par la durée maximale étudiée
    }

    /// <summary>Le passage d'un objet dans la fenêtre au cours de la nuit.</summary>
    public sealed class Passage {
        public bool Existe;
        public DateTime Entree, Sortie;
        public int Minutes;
        public bool DesLeDebut;     // déjà dans la fenêtre au premier instant étudié
        public bool JusquALaFin;    // encore dedans au dernier instant étudié
        public double HauteurMoyenne;
    }

    public static class CalculsNuit {

        // Une heure d'horloge = un peu plus d'une heure de rotation du ciel
        public const double HeuresSideralesParHeure = 1.00273790935;

        // Soleil plus bas que −12° : la nuit est assez noire pour photographier
        public const double SoleilNuitNoire = -12.0;

        // ------------------------------------------------------------------
        // Les nuits de changement d'heure : à 2 h, il est 3 h (ou l'inverse).
        // On compte donc le temps en heure universelle, et on ne revient à
        // l'heure de la pendule que pour l'afficher. « fuseau » ne sert
        // qu'aux tests : sans lui, c'est celui de l'ordinateur.
        // ------------------------------------------------------------------

        /// <summary>L'heure qu'il sera à la pendule dans tant de minutes.</summary>
        public static DateTime HeureDans(DateTime depart, double minutes, TimeZoneInfo fuseau = null) {
            return HeurePendule(HeureUniverselle(depart, fuseau).AddMinutes(minutes), fuseau);
        }

        /// <summary>Le temps qui passe vraiment entre deux heures de pendule.</summary>
        public static double MinutesEntre(DateTime de, DateTime a, TimeZoneInfo fuseau = null) {
            return (HeureUniverselle(a, fuseau) - HeureUniverselle(de, fuseau)).TotalMinutes;
        }

        private static DateTime HeureUniverselle(DateTime t, TimeZoneInfo fuseau) {
            return fuseau == null || t.Kind == DateTimeKind.Utc ? t.ToUniversalTime() : TimeZoneInfo.ConvertTimeToUtc(t, fuseau);
        }

        private static DateTime HeurePendule(DateTime utc, TimeZoneInfo fuseau) {
            return fuseau == null ? utc.ToLocalTime() : TimeZoneInfo.ConvertTimeFromUtc(utc, fuseau);
        }

        /// <summary>
        /// Prépare la nuit à étudier : dès maintenant s'il fait déjà nuit,
        /// sinon à partir de la tombée de la nuit — jusqu'à l'aube, sans
        /// dépasser heuresMax. Les deux fonctions du ciel reçoivent des heures
        /// UNIVERSELLES. Remplace l'ancien « 21 h en dur », faux en
        /// décembre (nuit à 17 h) comme en juin (jour jusqu'à 22 h).
        /// </summary>
        public static NuitEtudiee PreparerNuit(DateTime maintenant, double lat, double heuresMax,
            Func<DateTime, double> altitudeSoleil, Func<DateTime, double> tempsSideral, TimeZoneInfo fuseau = null) {
            const int pas = 15;

            // Tout le calcul se fait en heure universelle (voir plus haut)
            DateTime depart = HeureUniverselle(maintenant, fuseau);

            // 1. Le début : premier instant de nuit noire dans les 24 h
            DateTime debut = depart;
            bool nuitTrouvee = false;
            for (int i = 0; i <= 24 * 6; i++) {
                var t = depart.AddMinutes(10 * i);
                if (altitudeSoleil(t) < SoleilNuitNoire) { debut = t; nuitTrouvee = true; break; }
            }

            // 2. La fin : l'aube, ou la durée maximale. (Sans nuit noire du
            //    tout — été des hautes latitudes — on étudie les heures qui
            //    viennent, faute de mieux.)
            DateTime fin = debut.AddHours(heuresMax);
            bool aube = false;
            if (nuitTrouvee) {
                for (int i = 1; i * 10 <= heuresMax * 60; i++) {
                    var t = debut.AddMinutes(10 * i);
                    if (altitudeSoleil(t) >= SoleilNuitNoire) { fin = t; aube = true; break; }
                }
            }

            int nb = Math.Max(2, (int)((fin - debut).TotalMinutes / pas) + 1);
            var nuit = new NuitEtudiee {
                Instants = new DateTime[nb],
                TempsSideral = new double[nb],
                Latitude = lat,
                PasMinutes = pas,
                CommenceMaintenant = (debut - depart).TotalMinutes < 5,
                FinitALAube = aube
            };
            // Le temps sidéral avance à vitesse constante : un seul appel
            // à N.I.N.A., le reste se déduit
            double tsl0 = tempsSideral(debut);
            for (int i = 0; i < nb; i++) {
                nuit.Instants[i] = HeurePendule(debut.AddMinutes(i * pas), fuseau);
                nuit.TempsSideral[i] = tsl0 + HeuresSideralesParHeure * (i * pas / 60.0);
            }
            return nuit;
        }

        /// <summary>Cherche le plus long séjour continu de l'objet dans la
        /// fenêtre pendant la nuit étudiée.</summary>
        public static Passage ChercherPassage(NuitEtudiee nuit, double raDeg, double decDeg, FenetreCiel fenetre) {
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

        /// <summary>
        /// Combien de minutes l'objet reste-t-il encore dans la fenêtre ?
        /// (Pas de 5 minutes : le résultat est le dernier instant encore
        /// dedans.) null = il y reste pendant toute la durée demandée.
        /// À n'appeler que si l'objet est dans la fenêtre au départ.
        /// </summary>
        public static double? MinutesAvantSortie(double raDeg, double decDeg, double tempsSideralDepart, double lat,
            FenetreCiel fenetre, double dureeMinutes) {
            double totalMinutes = Math.Min(dureeMinutes, 24 * 60); // au-delà d'un tour, on a tout vu
            for (double m = 5; m <= totalMinutes; m += 5) {
                Calculs.HauteurAzimut(raDeg, decDeg, tempsSideralDepart + HeuresSideralesParHeure * m / 60.0, lat,
                    out double hauteur, out double azimut);
                if (!fenetre.Contient(azimut, hauteur)) { return m - 5; }
            }
            return null;
        }

        /// <summary>« 🏠 dans votre fenêtre de 22h30 à 0h45 (2 h 15) ».</summary>
        public static string DecrirePassage(Passage passage, NuitEtudiee nuit) {
            if (!passage.Existe || passage.Minutes < nuit.PasMinutes) {
                return Langue.T("🚫 ne passe pas dans votre fenêtre de ciel cette nuit");
            }
            string depuis = passage.DesLeDebut
                ? (nuit.CommenceMaintenant ? Langue.T("dès maintenant") : Langue.T("dès la nuit tombée (") + TexteHeure(passage.Entree) + ")")
                : Langue.T("à partir de ") + TexteHeure(passage.Entree);
            string jusqua = passage.JusquALaFin && nuit.FinitALAube ? Langue.T("jusqu'à l'aube") : Langue.T("jusqu'à ") + TexteHeure(passage.Sortie);
            return Langue.T("🏠 dans votre fenêtre ") + depuis + ", " + jusqua
                + " (" + TexteDuree(TimeSpan.FromMinutes(passage.Minutes)) + ")";
        }

        public static string TexteHeure(DateTime instant) {
            return instant.ToString(Langue.FormatHeureCourte);
        }

        public static string TexteDuree(TimeSpan duree) {
            if (duree.TotalMinutes < 1) { return duree.Seconds + " s"; }
            if (duree.TotalHours < 1) { return duree.Minutes + Langue.T(" min"); }
            return (int)duree.TotalHours + " h " + duree.Minutes.ToString("00") + (Langue.EnAnglais ? " min" : "");
        }

        public static string NomDirection(double azimut) {
            string[] noms = { Langue.T("nord"), Langue.T("nord-est"), Langue.T("est"), Langue.T("sud-est"), Langue.T("sud"), Langue.T("sud-ouest"), Langue.T("ouest"), Langue.T("nord-ouest") };
            int index = (int)Math.Round(Calculs.Normaliser360(azimut) / 45.0) % 8;
            return noms[index];
        }
    }
}
