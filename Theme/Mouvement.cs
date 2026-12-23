using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ModeDebutant {

    /// <summary>
    /// Le mouvement, avec retenue : un fondu et un glissement courts quand
    /// quelque chose apparaît, jamais d'animation qui tourne en boucle.
    /// Seules l'opacité et la position bougent : c'est ce que la carte
    /// graphique sait faire sans recalculer la page.
    /// </summary>
    public static class Mouvement {

        /// <summary>Durée normale d'une transition (millisecondes).</summary>
        public const int Duree = 200;

        /// <summary>
        /// Faux si Windows a coupé les effets d'animation, si on regarde
        /// l'écran par le Bureau à distance (chaque image traverserait le
        /// réseau), si la carte graphique ne suit pas, ou si vous avez coupé
        /// « Animations » dans « Ma soirée ».
        /// </summary>
        public static bool Actif =>
            SystemParameters.ClientAreaAnimation && !SystemParameters.IsRemoteSession
            && (RenderCapability.Tier >> 16) > 0 && Soiree.SoireeLien.Animations;

        private static readonly CubicEase Doux = Geler(new CubicEase { EasingMode = EasingMode.EaseOut });
        private static CubicEase Geler(CubicEase e) { e.Freeze(); return e; }

        /// <summary>Fait entrer un élément : fondu, avec un léger glissement depuis (dx, dy).</summary>
        public static void Entrer(FrameworkElement element, double dx = 0, double dy = 12) {
            if (!Actif || !element.IsVisible) { return; }
            // FillBehavior.Stop : à la fin, plus aucune animation ne reste accrochée
            element.BeginAnimation(UIElement.OpacityProperty, Vers(0, 1));
            if (dx == 0 && dy == 0) { return; }
            if (!(element.RenderTransform is TranslateTransform glisse) || glisse.IsFrozen) { element.RenderTransform = glisse = new TranslateTransform(); }
            if (dx != 0) { glisse.BeginAnimation(TranslateTransform.XProperty, Vers(dx, 0)); }
            if (dy != 0) { glisse.BeginAnimation(TranslateTransform.YProperty, Vers(dy, 0)); }
        }

        internal static DoubleAnimation Vers(double depart, double arrivee, int duree = Duree) =>
            new DoubleAnimation(depart, arrivee, TimeSpan.FromMilliseconds(duree)) { EasingFunction = Doux, FillBehavior = FillBehavior.Stop };

        /// <summary>
        /// Dans un écran : md:Mouvement.Entree="Bas" (ou "Droite", "Fondu") —
        /// l'élément entre ainsi chaque fois qu'il devient visible.
        /// </summary>
        public static readonly DependencyProperty EntreeProperty = DependencyProperty.RegisterAttached("Entree", typeof(string), typeof(Mouvement),
            new PropertyMetadata("", (d, e) => {
                if (!(d is FrameworkElement element)) { return; }
                element.IsVisibleChanged -= QuandVisible;
                if (!string.IsNullOrEmpty(e.NewValue as string)) { element.IsVisibleChanged += QuandVisible; }
            }));
        public static string GetEntree(DependencyObject o) => (string)o.GetValue(EntreeProperty);
        public static void SetEntree(DependencyObject o, string v) => o.SetValue(EntreeProperty, v);

        private static void QuandVisible(object sender, DependencyPropertyChangedEventArgs e) {
            if (!(bool)e.NewValue) { return; }
            var element = (FrameworkElement)sender;
            string sens = GetEntree(element);
            Entrer(element, sens == "Droite" ? 24 : 0, sens == "Bas" ? 10 : 0);
        }
    }
}
