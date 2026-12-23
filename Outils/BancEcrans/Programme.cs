using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace BancEcrans {

    /// <summary>
    /// Banc de rendu des écrans du plugin.
    ///
    ///   BancEcrans.exe &lt;dossier&gt; [options]
    ///     --langue fr|en     une seule langue (défaut : les deux)
    ///     --filtre mot       seulement les vues dont le nom contient « mot »
    ///     --bascule          change la langue écran ouvert, juste avant la photo, et dit
    ///                        quels textes sont restés dans l'ancienne
    ///     --echelle 2        des images deux fois plus fines (vitrine, vidéos)
    ///     --mesures          chronomètre au lieu de photographier
    ///     --contrastes       calcule les contrastes de texte (WCAG) de chaque thème
    ///
    /// ⚠ Le banc ne doit JAMAIS toucher au vrai N.I.N.A. (journaux, réglages,
    /// langue du plugin). Il se relance donc lui-même avec un faux dossier
    /// personnel, rangé à côté du programme : tout ce que les briques de
    /// N.I.N.A. écrivent y atterrit.
    /// </summary>
    internal static class Programme {

        [STAThread]
        private static int Main(string[] arguments) {
            if (arguments.Length == 0) { Console.WriteLine("Il manque le dossier de sortie des PNG."); return 2; }
            if (Environment.GetEnvironmentVariable("BANC_ENFANT") != "1") { return Relancer(arguments); }

            string Option(string nom) {
                int i = Array.IndexOf(arguments, nom);
                return i >= 0 && i + 1 < arguments.Length ? arguments[i + 1] : null;
            }

            // Dernière vérification avant de charger quoi que ce soit de N.I.N.A.
            string donnees = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!donnees.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase)) {
                Console.WriteLine("Refus : le dossier personnel n'est pas le faux (" + donnees + ").");
                return 3;
            }

            Console.OutputEncoding = System.Text.Encoding.UTF8;
            NINA.Core.Utility.Logger.SetLogLevel(arguments.Contains("--journal") ? NINA.Core.Enum.LogLevelEnum.INFO : NINA.Core.Enum.LogLevelEnum.ERROR);
            var sortie = Directory.CreateDirectory(Path.GetFullPath(arguments[0])).FullName;
            string langue = Environment.GetEnvironmentVariable("BANC_LANGUE");
            var decor = new Decor();
            if (arguments.Contains("--contrastes")) { return Contrastes.Verifier(decor); }
            if (arguments.Contains("--mesures")) { return Mesures.Lancer(decor); }
            return new Scenes(decor, sortie, langue, Option("--filtre"), arguments.Contains("--bascule")).Photographier();
        }

        /// <summary>
        /// Les calculs du Soleil et de la Lune ont besoin de petites bibliothèques
        /// livrées avec N.I.N.A. : on les recopie une fois à côté du banc (N.I.N.A.
        /// n'est ni lancé ni modifié).
        /// </summary>
        private static void CopierAstronomie() {
            string nina = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "N.I.N.A. - Nighttime Imaging 'N' Astronomy", "External");
            string ici = Path.Combine(AppContext.BaseDirectory, "External");
            if (!Directory.Exists(nina) || Directory.Exists(Path.Combine(AppContext.BaseDirectory, "Database"))) { return; }
            foreach (var dossier in new[] { Path.Combine("x64", "NOVAS"), Path.Combine("x64", "SOFA") }) {
                foreach (var fichier in Directory.GetFiles(Path.Combine(nina, dossier), "*", SearchOption.AllDirectories)) {
                    string cible = Path.Combine(ici, Path.GetRelativePath(nina, fichier));
                    Directory.CreateDirectory(Path.GetDirectoryName(cible));
                    File.Copy(fichier, cible, true);
                }
            }
            File.Copy(Path.Combine(nina, "JPLEPH"), Path.Combine(ici, "JPLEPH"), true);
            // N.I.N.A. y range les plans de sa petite base (dates, objets du ciel)
            string plans = Path.Combine(Path.GetDirectoryName(nina), "Database");
            foreach (var fichier in Directory.GetFiles(plans, "*.sql", SearchOption.AllDirectories)) {
                string cible = Path.Combine(AppContext.BaseDirectory, "Database", Path.GetRelativePath(plans, fichier));
                Directory.CreateDirectory(Path.GetDirectoryName(cible));
                File.Copy(fichier, cible, true);
            }
        }

        private static int Relancer(string[] arguments) {
            int i = Array.IndexOf(arguments, "--langue");
            var langues = i >= 0 ? new[] { arguments[i + 1] }
                : arguments.Contains("--mesures") || arguments.Contains("--contrastes") ? new[] { "fr" } : new[] { "fr", "en" };
            CopierAstronomie();
            // Plusieurs programmes en même temps, chacun avec son faux profil et sa part des images.
            // La moitié du processeur au plus : l'ordinateur reste utilisable
            int parts = arguments.Contains("--mesures") || arguments.Contains("--contrastes") ? 1 : Math.Clamp(Environment.ProcessorCount / 2 / langues.Length, 1, 3);
            var enfants = new List<Process>();
            foreach (var (langue, part) in langues.SelectMany(l => Enumerable.Range(0, parts).Select(p => (l, p)))) {
                string faux = Path.Combine(AppContext.BaseDirectory, "faux-profil-" + langue + (part == 0 ? "" : "-" + part));
                string nina = Path.Combine(faux, "AppData", "Local", "NINA");
                Directory.CreateDirectory(Path.Combine(nina, "Plugins", "3.0.0", "Three Point Polar Alignment"));
                Directory.CreateDirectory(Path.Combine(faux, "Photos"));
                File.WriteAllText(Path.Combine(nina, "ModeDebutant.langue"), langue);

                var depart = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
                foreach (var a in arguments) { depart.ArgumentList.Add(a); }
                depart.Environment["USERPROFILE"] = faux;
                depart.Environment["BANC_ENFANT"] = "1";
                depart.Environment["BANC_LANGUE"] = langue;
                depart.Environment["BANC_PART"] = part + "/" + parts;
                enfants.Add(Process.Start(depart));
            }
            int code = 0;
            foreach (var enfant in enfants) { enfant.WaitForExit(); if (enfant.ExitCode != 0) { code = 1; } enfant.Dispose(); }
            return code;
        }
    }
}
