using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Tout texte affiché existe aussi en anglais. On relit le code
    /// comme il est écrit : une phrase ajoutée ou modifiée sans sa traduction
    /// se voit tout de suite, sans lancer N.I.N.A. en anglais.</summary>
    public class TraductionTests {

        // Un texte entre guillemets, ou un commentaire. Cherchés ensemble :
        // « // » dans une adresse web n'est pas un commentaire, et un
        // guillemet dans un commentaire n'ouvre pas un texte.
        private const string Texte = "\"(?:[^\"\\\\\\n]|\\\\.)*\"";
        private static readonly Regex TexteOuCommentaire = new Regex(
            "@\"(?:[^\"]|\"\")*\"|" + Texte + "|'(?:[^'\\\\\\n]|\\\\.)+'|//[^\\n]*|/\\*.*?\\*/", RegexOptions.Singleline);
        private static readonly Regex DansLeCode = new Regex(@"\bLangue\.T\(\s*(" + Texte + @")\s*\)");
        private static readonly Regex TousLesAppels = new Regex(@"\bLangue\.T\(");
        private static readonly Regex DansUnEcran = new Regex(@"\{md:Tr\s+(?:Texte\s*=\s*)?'((?:[^'\\]|\\.)*)'");
        private static readonly Regex TousLesTr = new Regex(@"\{md:Tr\b");

        internal static string SansCommentaires(string code) =>
            TexteOuCommentaire.Replace(code, m => m.Value.StartsWith("//") || m.Value.StartsWith("/*") ? " " : m.Value);

        private static string EcranSansCommentaires(string xaml) => Regex.Replace(xaml, "<!--.*?-->", " ", RegexOptions.Singleline);

        /// <summary>« \n » devient un vrai saut de ligne, comme à la compilation.</summary>
        private static string Decoder(string ecrit) {
            string interieur = ecrit.Substring(1, ecrit.Length - 2);
            return Regex.Replace(interieur, @"\\(u[0-9A-Fa-f]{4}|U[0-9A-Fa-f]{8}|.)", m => {
                string code = m.Groups[1].Value;
                if (code.Length > 1) { return char.ConvertFromUtf32(int.Parse(code.Substring(1), System.Globalization.NumberStyles.HexNumber)); }
                return code switch { "n" => "\n", "r" => "\r", "t" => "\t", "0" => "\0", _ => code };
            });
        }

        private static IEnumerable<(string Texte, string Fichier)> TextesAffiches() {
            foreach (string fichier in Sources.Fichiers(".cs")) {
                foreach (Match m in DansLeCode.Matches(SansCommentaires(File.ReadAllText(fichier)))) {
                    yield return (Decoder(m.Groups[1].Value), Sources.Nom(fichier));
                }
            }
            foreach (string fichier in Sources.Fichiers(".xaml")) {
                foreach (Match m in DansUnEcran.Matches(EcranSansCommentaires(File.ReadAllText(fichier)))) {
                    yield return (Regex.Replace(WebUtility.HtmlDecode(m.Groups[1].Value), @"\\(.)", "$1"), Sources.Nom(fichier));
                }
            }
        }

        [Fact]
        public void Tout_texte_affiche_existe_en_anglais() {
            var textes = TextesAffiches().ToList();
            Assert.True(textes.Count > 1000, "seulement " + textes.Count + " textes trouvés : la recherche ne marche plus");
            var oublies = textes.Where(t => !Anglais.Mots.ContainsKey(t.Texte)).Select(t => t.Fichier + " : « " + t.Texte + " »").Distinct().ToList();
            Assert.True(oublies.Count == 0, oublies.Count + " texte(s) sans traduction anglaise :\n" + string.Join("\n", oublies));
        }

        [Fact]
        public void Aucun_texte_n_echappe_a_la_recherche() {
            // Langue.T(variable) ou Langue.T("a" + "b") : introuvable en lisant
            // le code, donc jamais vérifié. (Langue.cs est le service lui-même.)
            var muets = new List<string>();
            foreach (string fichier in Sources.Fichiers(".cs").Where(f => Path.GetFileName(f) != "Langue.cs")) {
                string code = SansCommentaires(File.ReadAllText(fichier));
                if (TousLesAppels.Matches(code).Count != DansLeCode.Matches(code).Count) { muets.Add(Sources.Nom(fichier)); }
            }
            foreach (string fichier in Sources.Fichiers(".xaml")) {
                string ecran = EcranSansCommentaires(File.ReadAllText(fichier));
                if (TousLesTr.Matches(ecran).Count != DansUnEcran.Matches(ecran).Count) { muets.Add(Sources.Nom(fichier)); }
            }
            Assert.True(muets.Count == 0, "Textes à traduire impossibles à vérifier dans : " + string.Join(", ", muets));
        }

        [Fact]
        public void Les_traductions_se_collent_comme_le_francais() {
            // Les phrases sont faites de morceaux : une espace perdue au bord
            // d'une traduction colle deux mots à l'écran. (Seulement entre deux
            // mots : « : » et les guillemets n'ont pas les mêmes espaces en anglais.)
            static bool Colle(string francais, string anglais) =>
                char.IsLetterOrDigit(francais.Trim()[0]) && char.IsLetterOrDigit(anglais.Trim()[0]) && francais.StartsWith(" ") != anglais.StartsWith(" ")
                || char.IsLetterOrDigit(francais.Trim()[^1]) && char.IsLetterOrDigit(anglais.Trim()[^1]) && francais.EndsWith(" ") != anglais.EndsWith(" ");
            var affiches = TextesAffiches().Select(t => t.Texte).ToHashSet();
            var fautives = Anglais.Mots.Where(m => affiches.Contains(m.Key) && (string.IsNullOrWhiteSpace(m.Value) || Colle(m.Key, m.Value)))
                .Select(m => "« " + m.Key + " » → « " + m.Value + " »").ToList();
            Assert.True(fautives.Count == 0, fautives.Count + " traduction(s) mal bordée(s) :\n" + string.Join("\n", fautives));
        }
    }
}
