using System;
using System.Linq;

namespace ModeDebutant.Soiree {

    /// <summary>La langue de la fenêtre « Ma soirée » : elle change au clic, sans rien relancer.</summary>
    public partial class SoireeVM : ISuitLaLangue {

        public System.Windows.Input.ICommand ChangerLangueCommand { get; } = new CommandeSimple(Langue.Basculer);

        /// <summary>Le bouton montre la langue vers laquelle on peut passer.</summary>
        public string LangueBoutonTexte => Langue.AutreLangue;

        // Les deux panneaux se sont présentés avant cette fenêtre : quand vient
        // son tour, leurs phrases sont déjà traduites et elle peut les relire.
        void ISuitLaLangue.LangueChangee() {
            PhrasesGardees.Retraduire(this, nameof(Bouton1Icone), nameof(HeroAlerteTon), nameof(PretTon), nameof(CameraNom), nameof(MontureNom), nameof(Palette));
            pointageRate = PhrasesGardees.Retraduire(pointageRate);
            echecConnexion = PhrasesGardees.Retraduire(echecConnexion);
            alerteArret = PhrasesGardees.Retraduire(alerteArret);
            foreach (var etape in Etapes) { etape.Retraduire(); }
            foreach (var ambiance in Ambiances) { ambiance.Retraduire(); }

            var appareils = Appareils.Select(a => new AppareilPropose(a.Id, a.Nom, PhrasesGardees.Retraduire(a.Famille))).ToList();
            Appareils.Clear();
            foreach (var appareil in appareils) { Appareils.Add(appareil); }

            cielCalculeLe = DateTime.MinValue;  // la nuit et la Lune seront recalculées tout de suite
            Rafraichir();
            RaisePropertyChanged(string.Empty); // « tout a changé » : l'écran relit tout
        }
    }
}
