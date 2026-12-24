using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// La course de la cible pendant la nuit : plus la courbe est haute, plus
    /// la photo sera belle (moins d'air à traverser). Du coucher au lever du
    /// Soleil, avec un point « maintenant ».
    /// </summary>
    public class CourbeHauteur : Dessin {

        public static readonly DependencyProperty HauteursProperty = Valeur<CourbeHauteur>(nameof(Hauteurs), typeof(double[]), null);
        public static readonly DependencyProperty SoleilProperty = Valeur<CourbeHauteur>(nameof(Soleil), typeof(double[]), null);
        public static readonly DependencyProperty DebutProperty = Valeur<CourbeHauteur>(nameof(Debut), typeof(DateTime), default(DateTime));
        public static readonly DependencyProperty MaintenantProperty = Valeur<CourbeHauteur>(nameof(Maintenant), typeof(DateTime), default(DateTime));
        public static readonly DependencyProperty TraitProperty = Valeur<CourbeHauteur>(nameof(Trait), typeof(Brush), Brushes.SkyBlue);
        public static readonly DependencyProperty RemplissageProperty = Valeur<CourbeHauteur>(nameof(Remplissage), typeof(Brush), Brushes.SteelBlue);
        public static readonly DependencyProperty GrilleProperty = Valeur<CourbeHauteur>(nameof(Grille), typeof(Brush), Brushes.Gray);
        public static readonly DependencyProperty CurseurProperty = Valeur<CourbeHauteur>(nameof(Curseur), typeof(Brush), Brushes.Gold);
        public static readonly DependencyProperty TexteProperty = Valeur<CourbeHauteur>(nameof(Texte), typeof(Brush), Brushes.Gray);

        /// <summary>Hauteur de la cible (degrés), un point toutes les 10 minutes pendant 24 h.</summary>
        public double[] Hauteurs { get => (double[])GetValue(HauteursProperty); set => SetValue(HauteursProperty, value); }
        /// <summary>Hauteur du Soleil, aux mêmes instants : elle dit où commence et finit la nuit.</summary>
        public double[] Soleil { get => (double[])GetValue(SoleilProperty); set => SetValue(SoleilProperty, value); }
        public DateTime Debut { get => (DateTime)GetValue(DebutProperty); set => SetValue(DebutProperty, value); }
        public DateTime Maintenant { get => (DateTime)GetValue(MaintenantProperty); set => SetValue(MaintenantProperty, value); }
        public Brush Trait { get => (Brush)GetValue(TraitProperty); set => SetValue(TraitProperty, value); }
        public Brush Remplissage { get => (Brush)GetValue(RemplissageProperty); set => SetValue(RemplissageProperty, value); }
        public Brush Grille { get => (Brush)GetValue(GrilleProperty); set => SetValue(GrilleProperty, value); }
        public Brush Curseur { get => (Brush)GetValue(CurseurProperty); set => SetValue(CurseurProperty, value); }
        public Brush Texte { get => (Brush)GetValue(TexteProperty); set => SetValue(TexteProperty, value); }

        private const double Gauche = 34, Haut = 10, Bas = 22;
        private static readonly Typeface Police = new Typeface("Segoe UI");

        /// <summary>Le premier et le dernier point où le Soleil est couché (toute la journée s'il ne se couche pas).</summary>
        public static (int premier, int dernier) Nuit(double[] soleil, int points) {
            int premier = -1, dernier = -1;
            for (int i = 0; soleil != null && i < Math.Min(points, soleil.Length); i++) {
                if (soleil[i] < 0) { if (premier < 0) { premier = i; } dernier = i; }
            }
            return dernier - premier < 6 ? (0, points - 1) : (premier, dernier);
        }

        protected override void OnRender(DrawingContext dessin) {
            var hauteurs = Hauteurs;
            double l = ActualWidth - Gauche - 4, h = ActualHeight - Haut - Bas;
            if (hauteurs == null || hauteurs.Length < 12 || l < 60 || h < 24) { return; }

            var (premier, dernier) = Nuit(Soleil, hauteurs.Length);
            double X(double i) => Gauche + l * (i - premier) / (dernier - premier);
            double Y(double degres) => Haut + h * (1 - Math.Max(0, Math.Min(90, degres)) / 90);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            FormattedText Ecrire(string s) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Police, 12.5, Texte, dpi);

            var regle = new Pen(Grille, 1);
            for (int d = 0; d <= 90; d += h > 90 ? 30 : 45) {
                dessin.DrawLine(regle, new Point(Gauche, Y(d)), new Point(Gauche + l, Y(d)));
                var mot = Ecrire(d + "°");
                dessin.DrawText(mot, new Point(Gauche - 8 - mot.Width, Y(d) - mot.Height / 2));
            }

            var courbe = new StreamGeometry();
            var surface = new StreamGeometry();
            using (var c = courbe.Open()) using (var s = surface.Open()) {
                c.BeginFigure(new Point(X(premier), Y(hauteurs[premier])), false, false);
                s.BeginFigure(new Point(X(premier), Y(0)), true, true);
                for (int i = premier; i <= dernier; i++) {
                    c.LineTo(new Point(X(i), Y(hauteurs[i])), true, true);
                    s.LineTo(new Point(X(i), Y(hauteurs[i])), false, true);
                }
                s.LineTo(new Point(X(dernier), Y(0)), false, false);
            }
            courbe.Freeze(); surface.Freeze();
            dessin.PushOpacity(0.35); dessin.DrawGeometry(Remplissage, null, surface); dessin.Pop();
            dessin.DrawGeometry(null, new Pen(Trait, 2.5) { LineJoin = PenLineJoin.Round }, courbe);

            // Les heures rondes, toutes les 3 h
            for (int i = 0; i < hauteurs.Length; i += 18) {
                if (i < premier || i > dernier) { continue; }
                var mot = Ecrire(Debut.AddMinutes(10 * i).Hour + Langue.FinHeurePile);
                dessin.DrawText(mot, new Point(Math.Max(Gauche, Math.Min(Gauche + l - mot.Width, X(i) - mot.Width / 2)), Haut + h + 4));
            }

            double ici = (Maintenant - Debut).TotalMinutes / 10;
            if (Debut != default && ici >= premier && ici <= dernier) {
                int avant = Math.Min((int)ici, hauteurs.Length - 2);
                double degres = hauteurs[avant] + (hauteurs[avant + 1] - hauteurs[avant]) * (ici - avant);
                dessin.DrawLine(new Pen(Curseur, 1.5), new Point(X(ici), Haut), new Point(X(ici), Haut + h));
                dessin.DrawEllipse(Curseur, null, new Point(X(ici), Y(degres)), 5.5, 5.5);
            }
        }

        protected override Size MeasureOverride(Size disponible) => new Size(double.IsInfinity(disponible.Width) ? 200 : disponible.Width, double.IsInfinity(disponible.Height) ? 130 : Math.Min(130, disponible.Height));
    }
}
