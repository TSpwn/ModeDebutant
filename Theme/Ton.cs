using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ModeDebutant {

    /// <summary>
    /// Le ton d'un message : « Ok », « Attention », « Danger », « Info » ou « Neutre ».
    ///
    /// Les cerveaux des écrans choisissent une couleur précise (un vert, un
    /// orange…), pensée pour un fond donné. Ici, on n'en garde que le SENS, et
    /// on prend la couleur correspondante dans la palette en cours : la même
    /// information reste donc lisible en sombre, en clair et en vision de nuit.
    ///
    /// Dans un écran :
    ///   &lt;TextBlock md:Ton.Texte="{Binding CouleurVerdict}" … /&gt;    (colore le texte)
    ///   &lt;ContentControl md:Ton.Source="{Binding CouleurVerdict}" … /&gt; (choisit icône et couleurs d'un bandeau)
    /// </summary>
    public static class Ton {

        /// <summary>Le ton lui-même, en toutes lettres. Les bandeaux et pastilles s'habillent d'après lui.</summary>
        public static readonly DependencyProperty CleProperty = DependencyProperty.RegisterAttached(
            "Cle", typeof(string), typeof(Ton), new FrameworkPropertyMetadata("Info", FrameworkPropertyMetadataOptions.Inherits));
        public static string GetCle(DependencyObject o) => (string)o.GetValue(CleProperty);
        public static void SetCle(DependencyObject o, string v) => o.SetValue(CleProperty, v);

        /// <summary>Une couleur de cerveau, d'où le ton est déduit.</summary>
        public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
            "Source", typeof(Brush), typeof(Ton), new PropertyMetadata(null, (d, e) => SetCle(d, Classer(e.NewValue as Brush))));
        public static Brush GetSource(DependencyObject o) => (Brush)o.GetValue(SourceProperty);
        public static void SetSource(DependencyObject o, Brush v) => o.SetValue(SourceProperty, v);

        /// <summary>Colore le texte (ou l'icône) d'après une couleur de cerveau.</summary>
        public static readonly DependencyProperty TexteProperty = DependencyProperty.RegisterAttached(
            "Texte", typeof(Brush), typeof(Ton), new PropertyMetadata(null, (d, e) => {
                string cle = "Md." + Classer(e.NewValue as Brush);
                // SetResourceReference = un {DynamicResource} posé en code : il suit la palette
                if (d is TextBlock texte) { texte.SetResourceReference(TextBlock.ForegroundProperty, cle); }
                else if (d is Icone icone) { icone.SetResourceReference(Icone.CouleurProperty, cle); }
                else if (d is FrameworkElement autre) { autre.SetResourceReference(TextElement.ForegroundProperty, cle); }
            }));
        public static Brush GetTexte(DependencyObject o) => (Brush)o.GetValue(TexteProperty);
        public static void SetTexte(DependencyObject o, Brush v) => o.SetValue(TexteProperty, v);

        /// <summary>De la couleur au sens : la teinte suffit (vert, orange, rouge, autre) ; un gris est neutre.</summary>
        public static string Classer(Brush brosse) {
            if (!(brosse is SolidColorBrush unie)) { return "Neutre"; }
            var c = unie.Color;
            int max = System.Math.Max(c.R, System.Math.Max(c.G, c.B)), min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
            if (max == 0 || (max - min) < 0.28 * max) { return "Neutre"; }
            double ecart = max - min;
            double teinte = max == c.R ? 60 * ((c.G - c.B) / ecart) : max == c.G ? 60 * (2 + (c.B - c.R) / ecart) : 60 * (4 + (c.R - c.G) / ecart);
            if (teinte < 0) { teinte += 360; }
            return teinte < 20 || teinte > 330 ? "Danger" : teinte < 65 ? "Attention" : teinte < 158 ? "Ok" : "Info";
        }
    }

    /// <summary>
    /// Les petits réglages d'habillage que les styles de Theme/Socle.xaml
    /// savent lire (l'icône d'un bouton, l'explication d'un réglage…).
    /// </summary>
    public static class Habillage {

        private static DependencyProperty Attacher(string nom, System.Type type, object defaut) =>
            DependencyProperty.RegisterAttached(nom, type, typeof(Habillage), new FrameworkPropertyMetadata(defaut));

        /// <summary>Le dessin à gauche du texte (bouton, onglet) : {StaticResource Md.I.Camera}…</summary>
        public static readonly DependencyProperty IconeProperty = Attacher("Icone", typeof(Geometry), null);
        public static Geometry GetIcone(DependencyObject o) => (Geometry)o.GetValue(IconeProperty);
        public static void SetIcone(DependencyObject o, Geometry v) => o.SetValue(IconeProperty, v);

        /// <summary>La taille de ce dessin, en pixels.</summary>
        public static readonly DependencyProperty TailleIconeProperty = Attacher("TailleIcone", typeof(double), 20.0);
        public static double GetTailleIcone(DependencyObject o) => (double)o.GetValue(TailleIconeProperty);
        public static void SetTailleIcone(DependencyObject o, double v) => o.SetValue(TailleIconeProperty, v);

        /// <summary>
        /// Le même dessin, choisi par son NOM (« Lancer », « Coche »…) : pour un
        /// bouton dont l'icône change en même temps que le texte.
        /// </summary>
        public static readonly DependencyProperty IconeNomProperty = DependencyProperty.RegisterAttached("IconeNom", typeof(string), typeof(Habillage),
            new PropertyMetadata("", (d, e) => {
                if (d is FrameworkElement element && !string.IsNullOrEmpty(e.NewValue as string)) { element.SetResourceReference(IconeProperty, "Md.I." + e.NewValue); }
            }));
        public static string GetIconeNom(DependencyObject o) => (string)o.GetValue(IconeNomProperty);
        public static void SetIconeNom(DependencyObject o, string v) => o.SetValue(IconeNomProperty, v);

        /// <summary>L'arrondi des coins.</summary>
        public static readonly DependencyProperty RayonProperty = Attacher("Rayon", typeof(CornerRadius), new CornerRadius(12));
        public static CornerRadius GetRayon(DependencyObject o) => (CornerRadius)o.GetValue(RayonProperty);
        public static void SetRayon(DependencyObject o, CornerRadius v) => o.SetValue(RayonProperty, v);

        /// <summary>Une phrase d'explication, en petit, sous le titre d'un réglage.</summary>
        public static readonly DependencyProperty AideProperty = Attacher("Aide", typeof(string), "");
        public static string GetAide(DependencyObject o) => (string)o.GetValue(AideProperty);
        public static void SetAide(DependencyObject o, string v) => o.SetValue(AideProperty, v);

        /// <summary>L'unité affichée dans un champ (« s », « ° », « ′ »).</summary>
        public static readonly DependencyProperty UniteProperty = Attacher("Unite", typeof(string), "");
        public static string GetUnite(DependencyObject o) => (string)o.GetValue(UniteProperty);
        public static void SetUnite(DependencyObject o, string v) => o.SetValue(UniteProperty, v);

        /// <summary>Le texte grisé d'un champ vide.</summary>
        public static readonly DependencyProperty IndiceProperty = Attacher("Indice", typeof(string), "");
        public static string GetIndice(DependencyObject o) => (string)o.GetValue(IndiceProperty);
        public static void SetIndice(DependencyObject o, string v) => o.SetValue(IndiceProperty, v);

        /// <summary>Le bouton « qui répare » d'un bandeau : son texte (vide = pas de bouton)…</summary>
        public static readonly DependencyProperty ActionTexteProperty = Attacher("ActionTexte", typeof(string), "");
        public static string GetActionTexte(DependencyObject o) => (string)o.GetValue(ActionTexteProperty);
        public static void SetActionTexte(DependencyObject o, string v) => o.SetValue(ActionTexteProperty, v);

        /// <summary>… et ce qu'il fait.</summary>
        public static readonly DependencyProperty ActionProperty = Attacher("Action", typeof(System.Windows.Input.ICommand), null);
        public static System.Windows.Input.ICommand GetAction(DependencyObject o) => (System.Windows.Input.ICommand)o.GetValue(ActionProperty);
        public static void SetAction(DependencyObject o, System.Windows.Input.ICommand v) => o.SetValue(ActionProperty, v);

        /// <summary>
        /// Une info-bulle aux couleurs de la palette. (Une ToolTip="…" ordinaire
        /// prendrait celles de N.I.N.A. : un éclair blanc en vision de nuit.)
        /// </summary>
        public static readonly DependencyProperty BulleProperty = DependencyProperty.RegisterAttached("Bulle", typeof(string), typeof(Habillage),
            new PropertyMetadata("", (d, e) => {
                if (!(d is FrameworkElement element)) { return; }
                if (string.IsNullOrEmpty(e.NewValue as string)) { element.ToolTip = null; return; }
                element.ToolTip = new ToolTip { Content = e.NewValue };
                // Une info-bulle vit hors de la fenêtre : on lui passe la palette juste avant qu'elle s'ouvre
                element.ToolTipOpening -= HabillerBulle;
                element.ToolTipOpening += HabillerBulle;
                ToolTipService.SetShowOnDisabled(element, true);
            }));
        private static void HabillerBulle(object sender, ToolTipEventArgs e) {
            if (!(sender is FrameworkElement element) || !(element.ToolTip is ToolTip bulle)) { return; }
            foreach (var cle in new[] { "Md.Surface3", "Md.Texte", "Md.BordChamp" }) { bulle.Resources[cle] = element.TryFindResource(cle); }
            bulle.Style = element.TryFindResource("Md.Bulle") as Style;
        }
        public static string GetBulle(DependencyObject o) => (string)o.GetValue(BulleProperty);
        public static void SetBulle(DependencyObject o, string v) => o.SetValue(BulleProperty, v);
    }
}
