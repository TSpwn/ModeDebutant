using NINA.Core.Utility;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using System;

namespace ModeDebutant {

    /// <summary>
    /// Remet le suivi du ciel (la monture tourne à la vitesse des étoiles).
    ///
    /// Pourquoi l'écrire nous-mêmes après un déparcage ? Jusqu'à N.I.N.A. 3.2,
    /// beaucoup de montures repartaient toutes seules. Depuis la 3.3, N.I.N.A.
    /// COUPE le suivi juste après avoir déparqué : sans cet ordre, les étoiles
    /// filent et l'alignement comme le centrage échouent.
    ///
    /// Un seul ordre, jamais de répétition : si la monture refuse, on le note
    /// au journal et on le dit à l'appelant, c'est tout. À n'appeler qu'après
    /// un geste de l'utilisateur (déparquer, pointer, « remettre le suivi »),
    /// jamais après un arrêt de sécurité.
    /// </summary>
    public static class SuiviMonture {

        /// <summary>true = la monture confirme qu'elle suit le ciel.</summary>
        public static bool Remettre(ITelescopeMediator monture, string raison) {
            try {
                var etat = monture.GetInfo();
                if (!etat.Connected || etat.AtPark) {
                    Logger.Warning("ModeDebutant : suivi non remis (" + raison + ") : monture "
                        + (etat.Connected ? "parquee" : "non connectee"));
                    return false;
                }
                // Deux ordres différents : la vitesse (celle des étoiles), puis
                // « marche ». Certaines montures n'acceptent que le second.
                bool vitesse = monture.SetTrackingMode(TrackingMode.Sidereal);
                bool marche = monture.SetTrackingEnabled(true);
                if (marche) {
                    Logger.Info("ModeDebutant : suivi sideral remis (" + raison + ")"
                        + (vitesse ? "" : ", vitesse siderale non confirmee par la monture"));
                } else {
                    // N.I.N.A. relit parfois la monture trop tôt : l'ordre est
                    // parti, l'écran se corrigera de lui-même à la lecture suivante.
                    Logger.Warning("ModeDebutant : suivi demande, pas encore confirme par la monture (" + raison + ")");
                }
                return marche;
            } catch (Exception ex) {
                Logger.Error("ModeDebutant : suivi non remis (" + raison + ")", ex);
                return false;
            }
        }
    }
}
