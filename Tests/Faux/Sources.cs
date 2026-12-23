using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ModeDebutant.Tests {

    /// <summary>Le code source du plugin (pas celui des tests), pour les règles
    /// qui se vérifient en le relisant.</summary>
    internal static class Sources {

        internal sealed class Ligne {
            public string Fichier;
            public int Numero;
            public string Texte;
            public override string ToString() => Fichier + ":" + Numero + " " + Texte.Trim();
        }

        public static readonly string Racine = Trouver();

        private static string Trouver([CallerFilePath] string ici = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ici), "..", ".."));

        public static IEnumerable<string> Fichiers(string extension) =>
            Directory.EnumerateFiles(Racine, "*" + extension, SearchOption.AllDirectories).Where(f => {
                var morceaux = Path.GetRelativePath(Racine, f).Split(Path.DirectorySeparatorChar);
                return f.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
                    && !morceaux[0].StartsWith(".") && !new[] { "bin", "obj", "Tests", "Outils" }.Contains(morceaux[0]);
            });

        public static string Nom(string fichier) => Path.GetRelativePath(Racine, fichier).Replace('\\', '/');

        public static IEnumerable<Ligne> Lignes(string extension) =>
            Fichiers(extension).SelectMany(f => File.ReadLines(f)
                .Select((texte, i) => new Ligne { Fichier = Nom(f), Numero = i + 1, Texte = texte }));
    }
}
