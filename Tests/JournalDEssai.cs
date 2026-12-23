using NINA.Core.Utility;
using System.IO;
using System.Runtime.CompilerServices;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les tests utilisent le journal de N.I.N.A., qui s'écrit d'office dans
    /// le dossier du vrai N.I.N.A. de l'utilisateur. Ici on le détourne vers
    /// le dossier temporaire, avant le premier test : les essais ne laissent
    /// ainsi aucune trace dans ses journaux.
    /// </summary>
    internal static class JournalDEssai {
        [ModuleInitializer]
        internal static void Detourner() {
            CoreUtil.APPLICATIONTEMPPATH = Path.Combine(Path.GetTempPath(), "ModeDebutant-tests");
        }
    }
}
