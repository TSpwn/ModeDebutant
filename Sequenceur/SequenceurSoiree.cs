using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Ce que la fenêtre « Ma soirée » (dossier Soiree\) a besoin de lire
    /// dans le séquenceur, et qui n'était pas encore visible de l'extérieur.
    /// Rien de nouveau n'est calculé ici : on ouvre seulement des fenêtres
    /// sur l'état existant.
    /// </summary>
    public partial class SequenceurDockableVM {

        public ICommand OuvrirSoireeCommand { get; } = new CommandeSimple(() => ModeDebutant.Soiree.SoireeLien.Ouvrir());

        /// <summary>true = la série en cours est celle des darks.</summary>
        public bool DarksEnCours => darksEnCours;

        /// <summary>Les prévisions de nuages heure par heure (null = pas encore lues).</summary>
        public IList<Tuple<DateTime, int>> PrevisionsNuages => previsionsNuages;
    }
}
