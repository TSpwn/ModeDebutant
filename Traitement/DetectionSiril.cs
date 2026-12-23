using Microsoft.Win32;
using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModeDebutant.Traitement {

    /// <summary>Un Siril trouvé sur l'ordinateur.</summary>
    public sealed class SirilTrouve {
        /// <summary>Le chemin de siril-cli.exe (le Siril sans fenêtre).</summary>
        public string Chemin { get; init; } = "";
        /// <summary>null = il n'a pas su dire sa version.</summary>
        public Version Version { get; init; }
        /// <summary>Version inconnue : on tente (notre recette exige elle-même la 1.4).</summary>
        public bool AssezRecent => Version == null || Version >= DetectionSiril.VersionMinimale;
    }

    /// <summary>
    /// Cherche Siril : le chemin choisi par la personne d'abord, puis les
    /// emplacements habituels, puis le registre de Windows, puis la liste PATH.
    /// Ne télécharge et n'installe rien.
    /// </summary>
    public static class DetectionSiril {

        public static readonly Version VersionMinimale = new Version(1, 4);
        private const string NomProgramme = "siril-cli.exe";

        /// <summary>
        /// On peut nous montrer siril.exe, siril-cli.exe ou le dossier de
        /// Siril : dans tous les cas on retrouve siril-cli.exe ("" sinon).
        /// </summary>
        public static string TrouverProgramme(string choix) {
            if (string.IsNullOrWhiteSpace(choix)) { return ""; }
            try {
                choix = choix.Trim().Trim('"');
                var dossier = Directory.Exists(choix) ? choix : Path.GetDirectoryName(choix);
                if (string.IsNullOrEmpty(dossier) || !Path.IsPathFullyQualified(dossier)) { return ""; }
                return new[] { Path.Combine(dossier, NomProgramme), Path.Combine(dossier, "bin", NomProgramme) }
                    .FirstOrDefault(File.Exists) ?? "";
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : chemin de Siril illisible : " + ex.Message);
                return "";
            }
        }

        /// <summary>« siril 1.4.0-beta3 » -> 1.4.0 (null si on n'y lit pas de version).</summary>
        public static Version LireVersion(string texte) {
            var m = Regex.Match(texte ?? "", @"siril\s+v?(\d{1,4})\.(\d{1,4})(?:\.(\d{1,4}))?", RegexOptions.IgnoreCase);
            if (!m.Success) { return null; }
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        }

        /// <summary>
        /// Le meilleur Siril de l'ordinateur : le premier assez récent, sinon
        /// un trop ancien (pour pouvoir le dire), sinon null. Peut prendre
        /// quelques secondes : on demande sa version à chaque programme trouvé.
        /// </summary>
        public static SirilTrouve Chercher(string cheminChoisi) {
            return Chercher(new[] { cheminChoisi }.Concat(EmplacementsHabituels()).Concat(EmplacementsDuRegistre()).Concat(DossiersDuPath()), DemanderVersion);
        }

        /// <summary>Le même, avec une liste d'endroits et une façon de lire la version (pour les tests).</summary>
        public static SirilTrouve Chercher(IEnumerable<string> endroits, Func<string, Version> version) {
            SirilTrouve tropAncien = null;
            foreach (var programme in endroits.Select(TrouverProgramme).Where(p => p != "").Distinct(StringComparer.OrdinalIgnoreCase)) {
                var trouve = new SirilTrouve { Chemin = programme, Version = version(programme) };
                if (trouve.AssezRecent) { return trouve; }
                tropAncien ??= trouve;
            }
            return tropAncien;
        }

        private static IEnumerable<string> EmplacementsHabituels() {
            foreach (var variable in new[] { "ProgramFiles", "ProgramW6432", "ProgramFiles(x86)" }) {
                var racine = Environment.GetEnvironmentVariable(variable);
                if (!string.IsNullOrEmpty(racine)) { yield return Path.Combine(racine, "Siril"); }
            }
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(local)) { yield return Path.Combine(local, "Programs", "Siril"); }
        }

        /// <summary>Les logiciels installés dont le nom commence par « Siril ».</summary>
        private static List<string> EmplacementsDuRegistre() {
            var trouves = new List<string>();
            foreach (var ruche in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser }) {
                foreach (var vue in new[] { RegistryView.Registry64, RegistryView.Registry32 }) {
                    try {
                        using var racine = RegistryKey.OpenBaseKey(ruche, vue);
                        using var logiciels = racine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                        if (logiciels == null) { continue; }
                        foreach (var nom in logiciels.GetSubKeyNames()) {
                            using var logiciel = logiciels.OpenSubKey(nom);
                            if ((logiciel?.GetValue("DisplayName") as string ?? "").StartsWith("Siril", StringComparison.OrdinalIgnoreCase)
                                && logiciel.GetValue("InstallLocation") is string dossier) {
                                trouves.Add(dossier);
                            }
                        }
                    } catch (Exception ex) {
                        // Une ruche interdite n'empêche pas de regarder les autres
                        Logger.Warning("Mode Debutant : recherche de Siril dans le registre : " + ex.Message);
                    }
                }
            }
            return trouves;
        }

        /// <summary>Les dossiers où Windows cherche les programmes tapés au clavier.</summary>
        private static IEnumerable<string> DossiersDuPath() {
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        }

        /// <summary>
        /// Le Siril de Windows vient d'un monde voisin de Linux, « MSYS2 ». S'il
        /// trouve dans son environnement les variables d'un AUTRE MSYS2 (Git
        /// Bash, outils de développement), il s'y perd et ses scripts Python ne
        /// démarrent pas. De même pour les réglages d'un autre Python. On lui
        /// donne donc un environnement sans rien de tout cela.
        /// </summary>
        internal static void NettoyerEnvironnement(ProcessStartInfo infos) {
            foreach (var nom in infos.Environment.Keys.ToList()) {
                if (nom.StartsWith("MSYS", StringComparison.OrdinalIgnoreCase) || nom.StartsWith("MINGW", StringComparison.OrdinalIgnoreCase)
                    || nom.Equals("PYTHONHOME", StringComparison.OrdinalIgnoreCase) || nom.Equals("PYTHONPATH", StringComparison.OrdinalIgnoreCase)) {
                    infos.Environment.Remove(nom);
                }
            }
        }

        /// <summary>Lance « siril-cli --version » et lit sa réponse (null si elle ne vient pas).</summary>
        private static Version DemanderVersion(string programme) {
            try {
                var infos = new ProcessStartInfo(programme) {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
                };
                infos.ArgumentList.Add("--version");
                NettoyerEnvironnement(infos);
                using var p = Process.Start(infos);
                var reponse = p.StandardOutput.ReadToEndAsync();
                // Large : au premier lancement, un antivirus peut examiner Siril longuement
                if (!p.WaitForExit(60000)) { p.Kill(entireProcessTree: true); return null; }
                return reponse.Wait(10000) ? LireVersion(reponse.Result) : null;
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : version de Siril inconnue : " + ex.Message);
                return null;
            }
        }
    }
}
