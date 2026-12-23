using NINA.Core.Utility;
using System;
using System.Collections.Generic;

namespace ModeDebutant {

    /// <summary>
    /// Certaines erreurs ne doivent jamais déranger la nuit : une vignette
    /// ratée, Internet coupé, un disque illisible… Le plugin continue sans
    /// rien dire à l'écran, mais il en garde une trace dans le journal de
    /// N.I.N.A. : sans elle, impossible de comprendre après coup pourquoi une
    /// information manquait.
    ///
    /// Beaucoup de ces endroits passent chaque seconde : la même erreur n'est
    /// donc écrite qu'une fois par dix minutes, avec le nombre de fois où elle
    /// s'est répétée entre-temps.
    /// </summary>
    public static class ErreurIgnoree {
        public static readonly TimeSpan Silence = TimeSpan.FromMinutes(10);

        private sealed class Suivi {
            public DateTime EcriteLe;
            public int Tues;
        }

        private static readonly Dictionary<string, Suivi> connues = new Dictionary<string, Suivi>();

        /// <summary>Écrit l'erreur dans le journal, sans jamais en lancer une autre.</summary>
        /// <param name="action">Ce que le plugin essayait de faire (« lire l'espace disque »).</param>
        public static void Noter(string action, Exception erreur) {
            string ligne = Ligne(action, erreur, DateTime.UtcNow);
            if (ligne != null) { Logger.Warning(ligne); }
        }

        /// <summary>La ligne à écrire, ou null si cette erreur vient déjà d'être notée.</summary>
        public static string Ligne(string action, Exception erreur, DateTime maintenant) {
            // Une opération annulée exprès n'est pas une erreur ; un délai
            // dépassé (Internet qui ne répond pas) en est une.
            if (erreur is OperationCanceledException && !(erreur.InnerException is TimeoutException)) { return null; }
            string cle = action + "|" + erreur?.GetType().FullName;
            int tues;
            lock (connues) {
                if (connues.TryGetValue(cle, out Suivi suivi)) {
                    if (maintenant - suivi.EcriteLe < Silence) { suivi.Tues++; return null; }
                    tues = suivi.Tues;
                    suivi.EcriteLe = maintenant;
                    suivi.Tues = 0;
                } else {
                    tues = 0;
                    connues[cle] = new Suivi { EcriteLe = maintenant };
                }
            }
            return "Mode Débutant : " + action + " — " + erreur?.GetType().Name + " : " + erreur?.Message
                + (tues > 0 ? " (répétée " + tues + " fois depuis la dernière ligne)" : "");
        }
    }
}
