using NINA.Core.Utility;
using System;
using System.IO;
using System.Threading;

namespace ModeDebutant.Traitement {

    /// <summary>
    /// Le ménage après un traitement interrompu : des dizaines de Go de
    /// fichiers provisoires. OSC Studio le fait lui-même quand il finit
    /// normalement ; ici, c'est quand on a dû l'arrêter net.
    ///
    /// ⚠ C'est le seul endroit du plugin qui efface des fichiers dans le dossier
    /// des photos. Il ne touche donc qu'à une liste FERMÉE de sous-dossiers, dans
    /// &lt;nuit&gt;\_OSC_Studio\&lt;cible&gt;, et refuse tout le reste.
    /// </summary>
    public static class MenageTraitement {

        public const string DossierTravail = "_OSC_Studio";

        // Les mêmes que faire_le_menage dans OSC_Studio.py
        private static readonly string[] Provisoires = { "process", "lights", "darks", "flats", "biases" };

        /// <summary>true si « travail » est bien &lt;nuit&gt;\_OSC_Studio\&lt;un nom&gt;,
        /// et que rien sur ce chemin n'est un raccourci menant ailleurs.</summary>
        public static bool EstNotreDossier(string nuit, string travail) {
            if (string.IsNullOrWhiteSpace(nuit) || string.IsNullOrWhiteSpace(travail)
                || !Path.IsPathFullyQualified(nuit) || !Path.IsPathFullyQualified(travail)) { return false; }
            var attendu = Path.Combine(Path.TrimEndingDirectorySeparator(Path.GetFullPath(nuit)), DossierTravail);
            var complet = Path.TrimEndingDirectorySeparator(Path.GetFullPath(travail));
            return string.Equals(Path.GetDirectoryName(complet), attendu, StringComparison.OrdinalIgnoreCase)
                && EstUnVraiDossier(attendu) && EstUnVraiDossier(complet);
        }

        private static bool EstUnVraiDossier(string chemin) {
            var infos = new DirectoryInfo(chemin);
            return infos.Exists && !infos.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }

        /// <summary>
        /// Efface les fichiers provisoires. Les « photos » qui s'y trouvent sont
        /// des liens : effacer le lien laisse la photo d'origine intacte. (Et
        /// Directory.Delete ne traverse pas les raccourcis de dossier.)
        /// </summary>
        public static void Nettoyer(string nuit, string travail) {
            if (string.IsNullOrEmpty(travail)) { return; }   // arrêté avant d'avoir rien créé
            try {
                if (!EstNotreDossier(nuit, travail)) { return; }
                foreach (var nom in Provisoires) {
                    var dossier = Path.Combine(travail, nom);
                    // Windows met parfois un instant à rendre les fichiers d'un programme arrêté
                    for (int essai = 1; Directory.Exists(dossier); essai++) {
                        try {
                            Directory.Delete(dossier, recursive: true);
                        } catch (Exception ex) when (essai < 10 && (ex is IOException || ex is UnauthorizedAccessException)) {
                            Thread.Sleep(300);
                        }
                    }
                }
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : fichiers provisoires non effaces dans " + travail + " : " + ex.Message);
            }
        }
    }
}
