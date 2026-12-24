using System;
using System.Collections.Generic;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Le double clic de trop.
    ///
    /// Dans « Ma soirée », le même bouton change d'action selon le moment :
    /// « Connecter » devient « Continuer », « Parquer » devient « Annuler le
    /// parcage ». Quelqu'un qui double-clique par habitude (ou qui garde
    /// Entrée enfoncée) déclencherait donc l'action suivante sans l'avoir lue.
    ///
    /// Un clic compte seulement s'il n'arrive ni juste après un autre, ni
    /// juste après un changement de texte du bouton.
    /// </summary>
    public class GardeClic {

        /// <summary>Le temps qu'il faut au moins pour lire un bouton et cliquer exprès.</summary>
        public const int DelaiMs = 700;

        /// <summary>Un arrêt doit rester facile à obtenir : délai plus court, jamais prolongé.</summary>
        public const int DelaiArretMs = 400;

        /// <summary>Coupé dans les tests, qui cliquent plus vite que personne.</summary>
        public static bool ActiveParDefaut { get; set; } = true;

        public bool Active { get; set; } = ActiveParDefaut;

        /// <summary>Millisecondes depuis le démarrage : ne recule jamais, même si l'heure du PC est corrigée.</summary>
        public Func<long> Horloge { get; set; } = () => Environment.TickCount64;

        private long dernierClic = long.MinValue / 2;
        private readonly Dictionary<string, long> changements = new Dictionary<string, long>();

        /// <summary>Le bouton vient de changer de texte, donc d'action.</summary>
        public void Change(string bouton) => changements[bouton] = Horloge();

        /// <summary>true = ce clic est voulu : on fait l'action.</summary>
        public bool Voulu(string bouton) {
            long maintenant = Horloge();
            // Même un clic ignoré compte : Entrée maintenue envoie des dizaines d'appuis
            long ecart = maintenant - dernierClic;
            dernierClic = maintenant;
            if (!Active) { return true; }
            return ecart >= DelaiMs
                && (!changements.TryGetValue(bouton, out var change) || maintenant - change >= DelaiMs);
        }

        /// <summary>Pour « Arrêter » : seul le second clic d'un double clic est ignoré.</summary>
        public bool ArretVoulu() => !Active || Horloge() - dernierClic >= DelaiArretMs;
    }
}
