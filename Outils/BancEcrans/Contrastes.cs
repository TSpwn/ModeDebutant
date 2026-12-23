using ModeDebutant;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace BancEcrans {

    /// <summary>
    /// Mesure les contrastes (règle WCAG) de chaque palette : 4,5 au moins pour
    /// un texte, 3 pour le contour d'un champ. Un couple trop faible est écrit
    /// avec le mot « FAIBLE », et le programme rend un code d'erreur.
    /// </summary>
    internal static class Contrastes {

        private static readonly string[] Fonds = { "Fond", "Fond2", "Surface", "Surface2" };
        private static readonly string[] Textes = { "Texte", "Texte2", "Texte3", "AccentVif", "Info", "Ok", "Attention", "Danger", "Neutre" };

        public static int Verifier(Decor decor) {
            int faibles = 0;
            foreach (var nom in new[] { "PaletteSoiree", "PaletteGalerie", "PaletteAtlas", "PaletteAtlasNoir", "PaletteNuit" }) {
                var palette = Charger(nom);
                faibles += Mesurer(nom, role => Lire(palette, role)) + MesurerDecor(nom, palette);
            }
            // Les panneaux suivent le thème de N.I.N.A. : on les essaie tous
            foreach (var theme in decor.Themes) {
                faibles += Mesurer("N.I.N.A. « " + theme.Name + " »", role => Nuancier.Couleur(role,
                    theme.BackgroundColor, theme.PrimaryColor, theme.ButtonBackgroundColor, theme.ButtonForegroundColor));
            }
            Console.WriteLine("Contraste : " + faibles + " couple(s) trop faible(s)");
            return faibles == 0 ? 0 : 1;
        }

        /// <summary>
        /// Les textes posés directement sur le décor. Le bas du ciel du soir (les
        /// couleurs du coucher de soleil) est laissé de côté : on n'y écrit que
        /// dans des cartes ou des boutons.
        /// </summary>
        private static int MesurerDecor(string nom, ResourceDictionary palette) {
            var fonds = new List<Color> { Lire(palette, "Colline1"), Lire(palette, "Colline2"), Lire(palette, "Colline1Soir"), Lire(palette, "Colline2Soir") };
            foreach (var ciel in new[] { "Ciel", "CielSoir" }) {
                foreach (var etape in ((LinearGradientBrush)palette["Md." + ciel]).GradientStops) { if (etape.Offset <= 0.6 || ciel == "Ciel") { fonds.Add(etape.Color); } }
            }
            int faibles = 0;
            foreach (var fond in fonds) {
                if (fond.A < 255) { continue; }   // une colline transparente ne porte rien
                foreach (var texte in new[] { "Texte", "Texte2" }) {
                    double c = Nuancier.Contraste(Lire(palette, texte), fond);
                    if (c < 4.5) { faibles++; Console.WriteLine($"Contraste FAIBLE | {nom} | {texte} sur le décor {fond} = {c:0.00} (il faut 4,5)"); }
                }
            }
            return faibles;
        }

        private static ResourceDictionary Charger(string nom) =>
            new ResourceDictionary { Source = new Uri("pack://application:,,,/ModeDebutant;component/Theme/" + nom + ".xaml") };

        private static Color Lire(ResourceDictionary palette, string role) => ((SolidColorBrush)palette["Md." + role]).Color;

        private static int Mesurer(string nom, Func<string, Color> couleur) {
            var couples = new List<(string dessus, string dessous, double mini)>();
            foreach (var t in Textes) { foreach (var f in Fonds) { couples.Add((t, f, 4.5)); } }
            foreach (var ton in new[] { "Info", "Ok", "Attention", "Danger", "Neutre" }) {
                // Dans un bandeau : le titre et la phrase, puis l'icône de sa couleur
                couples.Add(("Texte", ton + "Doux", 4.5));
                couples.Add(("Texte2", ton + "Doux", 4.5));
                couples.Add((ton, ton + "Doux", 4.5));
            }
            couples.Add(("AccentTexte", "Accent", 4.5));
            foreach (var f in Fonds) { couples.Add(("BordChamp", f, 3)); }

            int faibles = 0; double pire = 99; string lePire = "";
            foreach (var (dessus, dessous, mini) in couples) {
                double c = Nuancier.Contraste(couleur(dessus), couleur(dessous));
                if (c / mini < pire) { pire = c / mini; lePire = $"{dessus} sur {dessous} = {c:0.00}"; }
                if (c < mini) { faibles++; Console.WriteLine($"Contraste FAIBLE | {nom} | {dessus} sur {dessous} = {c:0.00} (il faut {mini})"); }
            }
            Console.WriteLine($"Contraste | {nom} | {couples.Count} couples, le plus juste : {lePire}");
            return faibles;
        }
    }
}
