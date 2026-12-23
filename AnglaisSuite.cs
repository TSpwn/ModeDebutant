using System.Collections.Generic;

namespace ModeDebutant {

    /// <summary>
    /// La suite du dictionnaire, rangée par fonction : chaque nouvelle partie
    /// du plugin apporte ses traductions dans SON fichier (AnglaisXxx.cs) au
    /// lieu d'allonger Anglais.cs. Une clé déjà connue n'est pas écrasée.
    /// </summary>
    public static partial class Anglais {
        static Anglais() {
            AjouterNuit();
            AjouterMateriel();
            AjouterTraitement();
            AjouterDesign();
            AjouterSurete();
        }

        private static void Ajouter(Dictionary<string, string> mots) {
            foreach (var mot in mots) { Mots.TryAdd(mot.Key, mot.Value); }
        }
    }
}
