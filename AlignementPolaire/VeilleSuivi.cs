using System;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>
    /// Veille du suivi après un alignement polaire.
    ///
    /// TPPA coupe le suivi quand il s'arrête (« Stop tracking when done »).
    /// Près du pôle on ne s'en aperçoit pas, et c'est au premier pointage que
    /// les étoiles filent. Il faut donc le DIRE à l'utilisateur.
    ///
    /// ⚠ Cette classe REGARDE, elle ne commande rien. Une première version
    /// remettait elle-même le suivi toutes les 2 secondes pendant une minute :
    /// elle annulait du même coup un arrêt du suivi VOULU par l'utilisateur
    /// pendant cette minute (remarque du mainteneur de N.I.N.A., déc. 2026).
    /// Le suivi n'est désormais remis que par un geste explicite (le bouton
    /// « ▶ Remettre le suivi ») ou par l'opération d'imagerie suivante (le
    /// centrage et le début de la séquence le demandent eux-mêmes).
    ///
    /// Elle ne reçoit d'ailleurs qu'une fonction de LECTURE : elle n'a
    /// matériellement aucun moyen d'envoyer un ordre à la monture.
    /// </summary>
    public static class VeilleSuivi {

        /// <summary>Ce qu'on a besoin de savoir de la monture, rien de plus.</summary>
        public struct Etat {
            public bool Connectee;
            public bool Parquee;
            public bool SuiviActif;

            /// <summary>Vrai quand le suivi devrait tourner et ne tourne pas.</summary>
            public bool SuiviCoupe => Connectee && !Parquee && !SuiviActif;
        }

        /// <summary>
        /// Observe la monture pendant `duree`, un coup d'œil tous les `pas`.
        /// `signaler(true)` est appelé quand le suivi est trouvé coupé,
        /// `signaler(false)` quand il est revenu — une fois par changement.
        /// Renvoie le dernier état vu (true = suivi coupé).
        /// </summary>
        public static async Task<bool> Observer(Func<Etat> lire, TimeSpan duree, TimeSpan pas,
                Action<bool> signaler, CancellationToken jeton,
                Func<TimeSpan, CancellationToken, Task> attendre = null) {
            attendre = attendre ?? ((d, j) => Task.Delay(d, j));
            bool coupe = false;
            for (var ecoule = TimeSpan.Zero; ecoule < duree; ecoule += pas) {
                await attendre(pas, jeton);
                bool maintenant = lire().SuiviCoupe;
                if (maintenant != coupe) {
                    coupe = maintenant;
                    signaler?.Invoke(coupe);
                }
            }
            return coupe;
        }
    }
}
