using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ModeDebutant {

    /// <summary>
    /// Les champs de nombre avec de gros boutons « − » et « + » (style
    /// Md.Compteur) : réglables avec des gants, sans clavier.
    ///
    /// C'est un TextBox ordinaire : on peut toujours y taper. Les boutons
    /// (et les flèches haut / bas du clavier) ajoutent ou retirent un « pas ».
    ///   &lt;TextBox Style="{StaticResource Md.Compteur}" md:Champ.Pas="5" md:Champ.Min="1" … /&gt;
    /// </summary>
    public static class Champ {

        public static readonly DependencyProperty PasProperty = DependencyProperty.RegisterAttached("Pas", typeof(double), typeof(Champ), new PropertyMetadata(1.0));
        public static double GetPas(DependencyObject o) => (double)o.GetValue(PasProperty);
        public static void SetPas(DependencyObject o, double v) => o.SetValue(PasProperty, v);

        public static readonly DependencyProperty MinProperty = DependencyProperty.RegisterAttached("Min", typeof(double), typeof(Champ), new PropertyMetadata(0.0));
        public static double GetMin(DependencyObject o) => (double)o.GetValue(MinProperty);
        public static void SetMin(DependencyObject o, double v) => o.SetValue(MinProperty, v);

        public static readonly DependencyProperty MaxProperty = DependencyProperty.RegisterAttached("Max", typeof(double), typeof(Champ), new PropertyMetadata(9999.0));
        public static double GetMax(DependencyObject o) => (double)o.GetValue(MaxProperty);
        public static void SetMax(DependencyObject o, double v) => o.SetValue(MaxProperty, v);

        /// <summary>Posé par le style sur ses deux boutons : −1 ou +1.</summary>
        public static readonly DependencyProperty SensProperty = DependencyProperty.RegisterAttached("Sens", typeof(int), typeof(Champ), new PropertyMetadata(0, (d, e) => {
            if (!(d is ButtonBase bouton)) { return; }
            bouton.Click -= QuandOnClique;
            if ((int)e.NewValue != 0) { bouton.Click += QuandOnClique; }
        }));
        public static int GetSens(DependencyObject o) => (int)o.GetValue(SensProperty);
        public static void SetSens(DependencyObject o, int v) => o.SetValue(SensProperty, v);

        /// <summary>Posé par le style sur le champ : les flèches haut / bas du clavier comptent aussi.</summary>
        public static readonly DependencyProperty ClavierProperty = DependencyProperty.RegisterAttached("Clavier", typeof(bool), typeof(Champ), new PropertyMetadata(false, (d, e) => {
            if (!(d is TextBox champ)) { return; }
            champ.PreviewKeyDown -= QuandOnTape;
            if ((bool)e.NewValue) { champ.PreviewKeyDown += QuandOnTape; }
        }));
        public static bool GetClavier(DependencyObject o) => (bool)o.GetValue(ClavierProperty);
        public static void SetClavier(DependencyObject o, bool v) => o.SetValue(ClavierProperty, v);

        private static void QuandOnClique(object sender, RoutedEventArgs e) {
            var bouton = (ButtonBase)sender;
            if (bouton.TemplatedParent is TextBox champ) { Compter(champ, GetSens(bouton)); }
        }

        private static void QuandOnTape(object sender, KeyEventArgs e) {
            int sens = e.Key == Key.Up ? 1 : e.Key == Key.Down ? -1 : 0;
            if (sens == 0) { return; }
            Compter((TextBox)sender, sens);
            e.Handled = true;
        }

        private static void Compter(TextBox champ, int sens) {
            if (champ.IsReadOnly || !champ.IsEnabled) { return; }
            champ.Text = Suivant(champ.Text, sens, GetPas(champ), GetMin(champ), GetMax(champ));
            champ.CaretIndex = champ.Text.Length;
            // Certains champs n'écrivent leur valeur qu'en les quittant : ici, tout de suite
            champ.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }

        /// <summary>
        /// La valeur suivante, calée sur un multiple du pas (« 37 » devient
        /// « 40 » avec un pas de 5), sans jamais sortir des bornes.
        /// </summary>
        public static string Suivant(string texte, int sens, double pas, double min, double max) {
            string propre = (texte ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(propre, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) { v = min - (sens > 0 ? pas : 0); }
            double rang = v / pas;
            double suivant = sens > 0 ? Math.Floor(rang + 1e-6) + 1 : Math.Ceiling(rang - 1e-6) - 1;
            double resultat = Math.Max(min, Math.Min(max, Math.Round(suivant * pas, 4)));
            return resultat.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
