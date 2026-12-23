using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace ModeDebutant {

    /// <summary>
    /// Changer de langue sans relancer N.I.N.A.
    ///
    /// Le plus souvent, un texte est refabriqué chaque seconde et change de
    /// langue tout seul. Mais certains restent en mémoire : le bilan d'une
    /// série, le résultat d'un test, un avertissement… On ne peut pas les
    /// refabriquer (la photo est faite, le test est fini) : on les retraduit.
    ///
    /// Une phrase est un assemblage de morceaux connus du dictionnaire et de
    /// valeurs (« Refroidissement à » + « -10 » + « °C »). On relit donc le
    /// texte de gauche à droite en remplaçant chaque morceau connu, et on
    /// laisse le reste (chiffres, noms d'objets, chemins) comme il est.
    /// </summary>
    public static class PhrasesGardees {

        // Pour chaque première lettre, les morceaux qui commencent ainsi, du plus
        // long au plus court : « Photo d'essai » doit être reconnu avant « Photo ».
        private static readonly Lazy<Dictionary<char, KeyValuePair<string, string>[]>> versAnglais = Preparer(m => (m.Key, m.Value));
        private static readonly Lazy<Dictionary<char, KeyValuePair<string, string>[]>> versFrancais = Preparer(m => (m.Value, m.Key));

        private static Lazy<Dictionary<char, KeyValuePair<string, string>[]>> Preparer(Func<KeyValuePair<string, string>, (string De, string Vers)> sens) {
            return new Lazy<Dictionary<char, KeyValuePair<string, string>[]>>(() => {
                var morceaux = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var (de, vers) in Anglais.Mots.Select(sens)) {
                    if (de.Any(char.IsLetter)) { morceaux.TryAdd(de, vers); }
                }
                // Certains écrans retirent le pictogramme du début (« 🌟 au mieux » → « au mieux »)
                foreach (var (de, vers) in morceaux.Select(m => (SansDessin(m.Key), SansDessin(m.Value))).ToList()) {
                    if (de != "") { morceaux.TryAdd(de, vers); }
                }
                return morceaux.GroupBy(m => m.Key[0]).ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.Key.Length).ToArray());
            });
        }

        private static string SansDessin(string texte) {
            int i = 0;
            while (i < texte.Length && !char.IsLetterOrDigit(texte[i])) { i++; }
            return i > 0 && texte[0] > '\u2000' ? texte.Substring(i) : texte;
        }

        /// <summary>Le même texte dans la langue du moment (il était dans l'autre).</summary>
        public static string Retraduire(string texte) {
            if (string.IsNullOrEmpty(texte)) { return texte; }
            var morceaux = (Langue.EnAnglais ? versAnglais : versFrancais).Value;
            var resultat = new StringBuilder(texte.Length + 16);
            int i = 0;
            while (i < texte.Length) {
                var trouve = morceaux.TryGetValue(texte[i], out var liste) ? liste.FirstOrDefault(m => EstLa(texte, i, m.Key)) : default;
                if (trouve.Key == null) { resultat.Append(texte[i]); i++; } else { resultat.Append(trouve.Value); i += trouve.Key.Length; }
            }
            return resultat.ToString();
        }

        /// <summary>Ce morceau est-il écrit ici, en mots entiers ? (« Nord » n'est pas dans « Nordique ».)</summary>
        private static bool EstLa(string texte, int debut, string morceau) {
            if (string.CompareOrdinal(texte, debut, morceau, 0, morceau.Length) != 0) { return false; }
            int fin = debut + morceau.Length;
            if (debut > 0 && char.IsLetter(texte[debut - 1]) && char.IsLetter(morceau[0])) { return false; }
            if (fin == texte.Length || !char.IsLetter(texte[fin]) || !char.IsLetter(morceau[morceau.Length - 1])) { return true; }
            return texte[fin] == 's' && (fin + 1 == texte.Length || !char.IsLetter(texte[fin + 1]));   // le pluriel est ajouté à part
        }

        /// <summary>
        /// Retraduit toutes les phrases qu'un cerveau montre à l'écran : ses
        /// textes publics que lui seul remplit (« private set »). Ceux que
        /// VOUS tapez se remplissent de l'extérieur : on n'y touche jamais.
        /// </summary>
        /// <param name="saufCeuxLa">Les textes qui ne sont pas des phrases (chemin, nom d'appareil…).</param>
        public static void Retraduire(object cerveau, params string[] saufCeuxLa) {
            foreach (var texte in TextesMontres(cerveau.GetType())) {
                if (saufCeuxLa.Contains(texte.Name)) { continue; }
                texte.SetValue(cerveau, Retraduire((string)texte.GetValue(cerveau)));
            }
        }

        public static IEnumerable<PropertyInfo> TextesMontres(Type cerveau) =>
            cerveau.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(p => p.PropertyType == typeof(string) && p.SetMethod?.IsPrivate == true);
    }
}
