using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>Vérifier l'arrêt de la monture prend une dizaine de secondes
    /// en vrai. Dans les tests, 50 fois moins.</summary>
    internal static class AttentesCourtes {
        [ModuleInitializer]
        internal static void Raccourcir() {
            ArretMonture.Attendre = ms => Task.Delay(ms / 50);
            Soiree.GardeClic.ActiveParDefaut = false; // les tests cliquent plus vite que personne
        }
    }
}
