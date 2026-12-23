using NINA.Core.Utility;
using System.IO;
using System.Runtime.CompilerServices;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les tests se servent de vrais morceaux de N.I.N.A., qui tiennent un
    /// journal. Sans ce détour, chaque lancement des tests en déposerait un
    /// dans le dossier du vrai N.I.N.A., au milieu des journaux des nuits.
    /// Joué tout seul par .NET, avant le premier test.
    /// </summary>
    internal static class JournauxDeTest {
        [ModuleInitializer]
        internal static void Detourner() {
            var dossier = Path.Combine(Path.GetTempPath(), "ModeDebutant.Tests");
            Directory.CreateDirectory(dossier);
            CoreUtil.APPLICATIONTEMPPATH = dossier;
        }
    }
}
