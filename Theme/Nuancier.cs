using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ModeDebutant {

    /// <summary>
    /// Le nuancier : de quoi fabriquer une couleur à partir de celles du
    /// thème N.I.N.A. choisi, en restant TOUJOURS lisible.
    ///
    /// N.I.N.A. propose une dizaine de thèmes (clair, sombre, nuit rouge…).
    /// Plutôt que d'écrire un vert et un orange pour chacun, on part de deux
    /// couleurs du thème (le fond et le texte) et on en déduit le reste :
    ///  - les surfaces : le fond, teinté d'un peu de texte ;
    ///  - les couleurs de sens (vert, orange, rouge) : foncées sur un fond
    ///    clair, claires sur un fond sombre, toutes rouges si le thème est rouge.
    /// </summary>
    public static class Nuancier {

        /// <summary>Luminance d'une couleur, de 0 (noir) à 1 (blanc), selon la norme WCAG.</summary>
        public static double Luminance(Color c) {
            double Canal(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Canal(c.R) + 0.7152 * Canal(c.G) + 0.0722 * Canal(c.B);
        }

        /// <summary>Contraste entre deux couleurs : 1 (identiques) à 21 (noir sur blanc). 4,5 = lisible.</summary>
        public static double Contraste(Color a, Color b) {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>Un mélange : part = 0 donne « a », part = 1 donne « b ».</summary>
        public static Color Melanger(Color a, Color b, double part) {
            byte M(byte x, byte y) => (byte)Math.Round(x + (y - x) * part);
            return Color.FromRgb(M(a.R, b.R), M(a.G, b.G), M(a.B, b.B));
        }

        /// <summary>
        /// Pousse une couleur vers le blanc (fond sombre) ou le noir (fond
        /// clair), juste assez pour qu'elle se lise sur ce fond.
        /// </summary>
        public static Color Lisible(Color couleur, Color fond, double contraste = 4.6) {
            var but = Luminance(fond) < 0.18 ? Colors.White : Colors.Black;
            for (double part = 0; part <= 1; part += 0.04) {
                var essai = Melanger(couleur, but, part);
                if (Contraste(essai, fond) >= contraste) { return essai; }
            }
            return but;
        }

        /// <summary>Le thème n'emploie que du rouge (thème « Night ») : on n'y ajoute ni vert ni bleu.</summary>
        public static bool EstRouge(Color texte) {
            return texte.R > 60 && texte.R > 2.2 * texte.G && texte.R > 2.2 * texte.B;
        }

        /// <summary>La couleur d'un rôle (« Surface », « Texte2 », « Ok »…) pour un thème donné.</summary>
        public static Color Couleur(string role, Color fond, Color texte, Color bouton, Color texteBouton) {
            bool sombre = Luminance(fond) < 0.18, rouge = EstRouge(texte);
            Color surface = Melanger(fond, texte, 0.06);
            Color surface2 = Melanger(fond, texte, 0.11);
            // Un texte se pose sur le fond, sur une carte ou dans un champ : on vise le cas le plus dur
            Color pire = surface2;

            Color Sens(byte r, byte v, byte b, byte rf, byte vf, byte bf) {
                if (rouge) { return Lisible(texte, pire); }
                return Lisible(sombre ? Color.FromRgb(r, v, b) : Color.FromRgb(rf, vf, bf), pire);
            }
            Color ok = Sens(0x74, 0xDB, 0x9B, 0x1B, 0x6E, 0x37), attention = Sens(0xFF, 0xC2, 0x61, 0x8A, 0x4B, 0x00), danger = Sens(0xFF, 0x93, 0x89, 0xB3, 0x26, 0x1E);
            // Le fond teinté d'un bandeau : on allège la teinte tant que son texte ne s'y lit pas bien
            Color Doux(Color ton) {
                double part = 0.14;
                while (part > 0.03 && Contraste(ton, Melanger(fond, ton, part)) < 4.55) { part -= 0.01; }
                return Melanger(fond, ton, part);
            }
            // Le bouton du thème sert d'accent ; en trait ou en texte, il doit rester lisible
            Color accent = rouge ? Lisible(texte, pire) : Lisible(bouton, pire);

            switch (role) {
                case "Texte": return Lisible(texte, pire, 7);
                case "Texte2": return Lisible(Melanger(texte, fond, 0.22), pire, 5);
                case "Texte3": return Lisible(Melanger(texte, fond, 0.34), pire, 4.6);
                case "Fond": return fond;
                case "Fond2": return Melanger(fond, texte, 0.03);
                case "Surface": return surface;
                case "Surface2": return surface2;
                case "Surface3": return Melanger(fond, texte, 0.18);
                case "Bord": return Melanger(fond, texte, 0.20);
                case "BordChamp": return Lisible(Melanger(fond, texte, 0.45), pire, 3.05);
                case "Accent": return Contraste(bouton, fond) >= 1.6 ? bouton : Lisible(Melanger(bouton, texte, 0.35), fond, 3.05);
                case "AccentTexte": {
                    var plein = Couleur("Accent", fond, texte, bouton, texteBouton);
                    if (Contraste(texteBouton, plein) >= 4.5) { return texteBouton; }
                    if (rouge) { return Contraste(Colors.Black, plein) >= 4.5 ? Colors.Black : Lisible(texteBouton, plein); }
                    return Contraste(Colors.Black, plein) > Contraste(Colors.White, plein) ? Colors.Black : Colors.White;
                }
                case "AccentVif": case "Info": return accent;
                case "Ok": return ok;
                case "Attention": return attention;
                case "Danger": return danger;
                case "Neutre": return Couleur("Texte2", fond, texte, bouton, texteBouton);
                case "InfoDoux": return Doux(accent);
                case "OkDoux": return Doux(ok);
                case "AttentionDoux": return Doux(attention);
                case "DangerDoux": return Doux(danger);
                case "NeutreDoux": return surface2;
                default: return texte;
            }
        }
    }

    /// <summary>
    /// Le même service pour le XAML : reçoit les quatre couleurs du thème
    /// N.I.N.A. et rend celle du rôle demandé (paramètre). Voir Theme/PaletteNina.xaml.
    /// </summary>
    public class NuancierNina : IMultiValueConverter {
        public object Convert(object[] v, Type type, object role, CultureInfo culture) {
            if (v.Length < 4 || !(v[0] is Color fond) || !(v[1] is Color texte) || !(v[2] is Color bouton) || !(v[3] is Color texteBouton)) { return Colors.Gray; }
            return Nuancier.Couleur(role as string, fond, texte, bouton, texteBouton);
        }
        public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>« Montrer si » : vrai, ou texte non vide, ou objet présent. Paramètre « non » = l'inverse.</summary>
    public class MontrerSi : IValueConverter {
        public object Convert(object valeur, Type type, object parametre, CultureInfo culture) {
            bool oui = valeur is bool b ? b : valeur is string s ? s.Length > 0 : valeur is int n ? n > 0 : valeur != null;
            if ((parametre as string) == "non") { oui = !oui; }
            return oui ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>
    /// Retire le pictogramme en tête de chaque ligne (« ⚠ », « ✅ »…) : les
    /// bandeaux dessinent déjà leur icône, et certains émojis s'affichent en
    /// carrés vides dans N.I.N.A.
    /// </summary>
    public class TexteNet : IValueConverter {
        public static string Nettoyer(string texte) {
            if (string.IsNullOrEmpty(texte)) { return ""; }
            var lignes = texte.Split('\n');
            for (int l = 0; l < lignes.Length; l++) {
                string ligne = lignes[l].Trim();
                int i = 0;
                while (i < ligne.Length) {
                    var genre = char.GetUnicodeCategory(ligne[i]);
                    bool dessin = genre == UnicodeCategory.OtherSymbol || genre == UnicodeCategory.Surrogate || genre == UnicodeCategory.NonSpacingMark
                        || genre == UnicodeCategory.Format || genre == UnicodeCategory.SpaceSeparator;
                    if (!dessin) { break; }
                    i++;
                }
                lignes[l] = ligne.Substring(i);
            }
            return string.Join("\n", lignes).Trim();
        }
        public object Convert(object valeur, Type type, object parametre, CultureInfo culture) => Nettoyer(valeur as string);
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>
    /// La description d'une cible sans son nom : la liste l'affiche déjà en
    /// grand au-dessus (« magnitude 3,4 · visible maintenant »).
    /// </summary>
    public class DetailSansNom : IValueConverter {
        public object Convert(object valeur, Type type, object parametre, CultureInfo culture) {
            string texte = valeur as string ?? "";
            int coupe = texte.IndexOf("  ·  ", StringComparison.Ordinal);
            return coupe < 0 ? "" : texte.Substring(coupe + 5).Replace("  ·  ", " · ");
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
