using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using System;
using System.Threading.Tasks;

namespace ModeDebutant {

    /// <summary>Ce qu'on sait de la monture après lui avoir demandé de s'arrêter.</summary>
    public enum ApresArret {
        /// <summary>Mesuré : elle ne se déplace plus.</summary>
        Arretee,
        /// <summary>Mesuré : elle se déplace encore malgré l'ordre d'arrêt.</summary>
        BougeEncore,
        /// <summary>Impossible à dire : liaison perdue, ou position illisible.</summary>
        Inconnu
    }

    /// <summary>
    /// Arrête une monture qui se déplace, puis VÉRIFIE qu'elle est arrêtée.
    ///
    /// Pourquoi ? Annuler un pointage ou un parcage dans N.I.N.A. arrête
    /// seulement l'ATTENTE : la monture, elle, finit sa course. Seul
    /// « StopSlew » lui parle. Et si la monture refuse cet ordre, N.I.N.A.
    /// l'écrit dans son journal sans rien nous dire. La seule preuve d'un
    /// arrêt, c'est donc de regarder si la position change encore.
    ///
    /// Un seul ordre d'arrêt, jamais de répétition.
    /// </summary>
    public static class ArretMonture {

        // N.I.N.A. relit la position de la monture toutes les 2 secondes
        // environ. On attend plus longtemps que ça, sinon on comparerait
        // deux fois la même valeur, déjà vieille.
        private const int AvantMesureMs = 3000;
        private const int EntreMesuresMs = 4000;

        // Suivi coupé, le ciel défile tout seul de 0,017° en 4 secondes : ce
        // n'est pas un déplacement. Un vrai déplacement fait au moins 10 fois plus.
        private const double SeuilDegres = 0.06;

        /// <summary>L'attente entre deux mesures (raccourcie dans les tests).</summary>
        public static Func<int, Task> Attendre { get; set; } = ms => Task.Delay(ms);

        /// <summary>Ordre d'arrêt, puis mesure. Compter 7 à 11 secondes.</summary>
        public static async Task<ApresArret> ArreterEtVerifier(ITelescopeMediator monture, string raison) {
            Ordonner(monture, raison);
            return await Verifier(monture, raison);
        }

        /// <summary>L'ordre d'arrêt seul : il part tout de suite, on mesure ensuite.</summary>
        public static void Ordonner(ITelescopeMediator monture, string raison) {
            try {
                Logger.Info("ModeDebutant : ordre d'arret du deplacement (" + raison + ")");
                monture.StopSlew();
            } catch (Exception ex) {
                Logger.Error("ModeDebutant : ordre d'arret refuse (" + raison + ")", ex);
            }
        }

        /// <summary>La monture bouge-t-elle encore ?</summary>
        public static async Task<ApresArret> Verifier(ITelescopeMediator monture, string raison) {
            var resultat = ApresArret.Inconnu;
            try {
                await Attendre(AvantMesureMs);
                // Deux essais : un moteur lancé met parfois quelques secondes à ralentir
                for (int essai = 0; essai < 2; essai++) {
                    // N.I.N.A. rend toujours le MÊME objet, qu'elle met à jour
                    // sur place : on note les valeurs tout de suite. Garder
                    // l'objet reviendrait à le comparer à lui-même.
                    var info = monture.GetInfo();
                    bool reliee = info.Connected;
                    double ascension = info.RightAscension, declinaison = info.Declination;
                    await Attendre(EntreMesuresMs);
                    resultat = Comparer(reliee, ascension, declinaison, monture.GetInfo());
                    if (resultat != ApresArret.BougeEncore) { break; }
                }
            } catch (Exception ex) {
                Logger.Error("ModeDebutant : arret non verifiable (" + raison + ")", ex);
                resultat = ApresArret.Inconnu;
            }
            if (resultat == ApresArret.Arretee) {
                Logger.Info("ModeDebutant : arret verifie (" + raison + ")");
            } else {
                Logger.Warning("ModeDebutant : apres l'ordre d'arret (" + raison + ") : " + resultat);
            }
            return resultat;
        }

        private static ApresArret Comparer(bool etaitReliee, double ascensionAvant, double declinaisonAvant, NINA.Equipment.Equipment.MyTelescope.TelescopeInfo apres) {
            if (!etaitReliee || !apres.Connected) { return ApresArret.Inconnu; }
            if (apres.AtPark && !apres.Slewing) { return ApresArret.Arretee; }
            if (apres.Slewing) { return ApresArret.BougeEncore; }
            // On compare les deux axes séparément : près du pôle, l'axe horaire
            // peut tourner très vite sans que la visée bouge presque.
            double heures = Math.Abs(apres.RightAscension - ascensionAvant);
            if (heures > 12) { heures = 24 - heures; } // de 23 h 59 à 0 h 01
            double ecart = Math.Max(heures * 15.0, Math.Abs(apres.Declination - declinaisonAvant));
            if (double.IsNaN(ecart)) { return ApresArret.Inconnu; } // NaN répond « faux » à toute comparaison
            return ecart > SeuilDegres ? ApresArret.BougeEncore : ApresArret.Arretee;
        }

        /// <summary>La phrase à montrer quand l'arrêt n'est pas prouvé (« » = tout va bien).</summary>
        public static string Avertissement(ApresArret etat) {
            switch (etat) {
                case ApresArret.BougeEncore:
                    return Langue.T("❌ La monture BOUGE ENCORE malgré l'ordre d'arrêt. Coupez son alimentation maintenant.");
                case ApresArret.Inconnu:
                    return Langue.T("⚠ Impossible de vérifier que la monture s'est arrêtée (liaison perdue ?). Allez la regarder : si elle bouge, coupez son alimentation.");
                default:
                    return "";
            }
        }

        /// <summary>La monture se dit-elle parquée ? (Illisible = non.)</summary>
        public static bool EstParquee(ITelescopeMediator monture) {
            try {
                var etat = monture.GetInfo();
                return etat.Connected && etat.AtPark;
            } catch (Exception ex) {
                Logger.Error("ModeDebutant : parcage non verifiable", ex);
                return false;
            }
        }

        /// <summary>Pareil, en lui laissant le temps d'une seconde lecture.</summary>
        public static async Task<bool> ConfirmerParcage(ITelescopeMediator monture) {
            if (EstParquee(monture)) { return true; }
            await Attendre(EntreMesuresMs);
            return EstParquee(monture);
        }

        /// <summary>
        /// Coupe le suivi du ciel. À faire avant de déconnecter une monture :
        /// N.I.N.A. ferme la liaison sans rien couper, et la monture continue
        /// de tourner seule, pendant des heures. Une monture parquée ne suit
        /// plus le ciel : rien à faire.
        /// </summary>
        /// <returns>true = le suivi est coupé (ou l'était déjà).</returns>
        public static bool CouperSuivi(ITelescopeMediator monture, string raison) {
            try {
                var etat = monture.GetInfo();
                if (!etat.Connected) { return false; }
                if (etat.AtPark) { return true; }
                // On donne l'ordre même si le suivi a l'air coupé : cette
                // information a jusqu'à 2 secondes de retard, et un déplacement
                // interrompu peut remettre le suivi en marche.
                // ⚠ N.I.N.A. répond « le suivi est-il en marche ? », pas « l'ordre
                // a-t-il réussi ? » : après une coupure réussie, la réponse est false.
                bool coupe = !monture.SetTrackingEnabled(false);
                if (coupe) {
                    Logger.Info("ModeDebutant : suivi coupe (" + raison + ")");
                } else {
                    Logger.Warning("ModeDebutant : la monture n'a pas coupe le suivi (" + raison + ")");
                }
                return coupe;
            } catch (Exception ex) {
                Logger.Error("ModeDebutant : suivi non coupe (" + raison + ")", ex);
                return false;
            }
        }
    }
}
