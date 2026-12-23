using NINA.Astrometry;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les calculs de ciel de N.I.N.A. (hauteur, Soleil…) reposent sur deux
    /// bibliothèques natives, NOVAS et SOFA, livrées avec N.I.N.A. mais PAS
    /// dans son paquet pour développeurs. On les lit donc dans le N.I.N.A.
    /// installé sur ce PC, sans rien copier. La 3.3 appelle SOFA par un autre
    /// nom : si seule la 3.2 est installée, on lui donne celle de la 3.2 (mêmes
    /// fonctions, tables un peu plus anciennes : sans effet sur ces tests).
    /// MODEDEBUTANT_SANS_NINA=1 : fait comme si N.I.N.A. n'était pas installé
    /// (le cas du contrôle GitHub), pour essayer ce cas-là sur ce PC aussi.
    /// </summary>
    internal static class CielDeNina {
        private static readonly string dossier = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "N.I.N.A. - Nighttime Imaging 'N' Astronomy", "External", "x64");

        private static readonly string sofa = Premier("SOFA", "SOFA*.dll");
        private static readonly string novas = Premier("NOVAS", "NOVAS*.dll");

        internal static bool Disponible => sofa != null && novas != null
            && Environment.GetEnvironmentVariable("MODEDEBUTANT_SANS_NINA") != "1";

        private static string Premier(string sousDossier, string motif) {
            var ou = Path.Combine(dossier, sousDossier);
            return Directory.Exists(ou) ? Directory.GetFiles(ou, motif).OrderBy(f => f).LastOrDefault() : null;
        }

        private static bool branche;

        [ModuleInitializer]
        internal static void Brancher() {
            if (!Disponible || branche) { return; }
            branche = true;
            NativeLibrary.SetDllImportResolver(typeof(AstroUtil).Assembly, (nom, _, _) =>
                nom.StartsWith("SOFA", StringComparison.OrdinalIgnoreCase) ? NativeLibrary.Load(sofa)
                : nom.StartsWith("NOVAS", StringComparison.OrdinalIgnoreCase) ? NativeLibrary.Load(novas)
                : IntPtr.Zero); // les autres : recherche habituelle
        }

        internal const string Absent = "N.I.N.A. n'est pas installé sur ce PC : ses calculs de ciel manquent.";
    }

    /// <summary>Un [Fact] passé (et signalé) si N.I.N.A. n'est pas installé.</summary>
    internal sealed class FactAvecNinaAttribute : FactAttribute {
        public FactAvecNinaAttribute() { if (!CielDeNina.Disponible) { Skip = CielDeNina.Absent; } }
    }

    /// <summary>Un [Theory] passé (et signalé) si N.I.N.A. n'est pas installé.</summary>
    internal sealed class TheoryAvecNinaAttribute : TheoryAttribute {
        public TheoryAvecNinaAttribute() { if (!CielDeNina.Disponible) { Skip = CielDeNina.Absent; } }
    }
}
