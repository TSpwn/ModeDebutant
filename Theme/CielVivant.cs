using System;
using System.Windows;
using System.Windows.Media;

namespace ModeDebutant {

    /// <summary>
    /// Le grand décor derrière « Ma soirée » : un ciel et deux collines.
    ///
    /// Le ciel suit la vraie hauteur du Soleil. Au crépuscule, on voit les
    /// couleurs du soir ; quand il fait nuit noire, un bleu nuit ; entre les
    /// deux, un mélange. Il est redessiné quand l'heure change (toutes les
    /// 30 secondes) : il ne coûte donc rien au processeur.
    ///
    /// Les couleurs viennent de la palette. Une palette sans décor donne deux
    /// fois le même ciel uni, et des collines transparentes.
    /// </summary>
    public class CielVivant : FrameworkElement {

        private static DependencyProperty Valeur(string nom, Type type, object defaut = null) =>
            DependencyProperty.Register(nom, type, typeof(CielVivant), new FrameworkPropertyMetadata(defaut, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty NuitProperty = Valeur(nameof(Nuit), typeof(Brush));
        public static readonly DependencyProperty SoirProperty = Valeur(nameof(Soir), typeof(Brush));
        public static readonly DependencyProperty Colline1Property = Valeur(nameof(Colline1), typeof(Brush));
        public static readonly DependencyProperty Colline2Property = Valeur(nameof(Colline2), typeof(Brush));
        public static readonly DependencyProperty Colline1SoirProperty = Valeur(nameof(Colline1Soir), typeof(Brush));
        public static readonly DependencyProperty Colline2SoirProperty = Valeur(nameof(Colline2Soir), typeof(Brush));
        public static readonly DependencyProperty AltitudesProperty = Valeur(nameof(Altitudes), typeof(double[]));
        public static readonly DependencyProperty DebutProperty = Valeur(nameof(Debut), typeof(DateTime), default(DateTime));
        public static readonly DependencyProperty MaintenantProperty = Valeur(nameof(Maintenant), typeof(DateTime), default(DateTime));

        public Brush Nuit { get => (Brush)GetValue(NuitProperty); set => SetValue(NuitProperty, value); }
        public Brush Soir { get => (Brush)GetValue(SoirProperty); set => SetValue(SoirProperty, value); }
        public Brush Colline1 { get => (Brush)GetValue(Colline1Property); set => SetValue(Colline1Property, value); }
        public Brush Colline2 { get => (Brush)GetValue(Colline2Property); set => SetValue(Colline2Property, value); }
        public Brush Colline1Soir { get => (Brush)GetValue(Colline1SoirProperty); set => SetValue(Colline1SoirProperty, value); }
        public Brush Colline2Soir { get => (Brush)GetValue(Colline2SoirProperty); set => SetValue(Colline2SoirProperty, value); }
        /// <summary>Hauteur du Soleil (degrés), un point toutes les 10 minutes pendant 24 h.</summary>
        public double[] Altitudes { get => (double[])GetValue(AltitudesProperty); set => SetValue(AltitudesProperty, value); }
        /// <summary>L'instant du premier point (midi).</summary>
        public DateTime Debut { get => (DateTime)GetValue(DebutProperty); set => SetValue(DebutProperty, value); }
        public DateTime Maintenant { get => (DateTime)GetValue(MaintenantProperty); set => SetValue(MaintenantProperty, value); }

        /// <summary>
        /// La part des couleurs du soir : 1 tant que le Soleil est à moins de 6°
        /// sous l'horizon, 0 à partir de 12° (la nuit), un mélange entre les deux.
        /// Sans rien savoir du Soleil : la nuit, le décor le plus doux.
        /// </summary>
        public static double PartDuSoir(double[] altitudes, DateTime debut, DateTime maintenant) {
            if (altitudes == null || altitudes.Length == 0 || debut == default || maintenant == default) { return 0; }
            int i = (int)Math.Round((maintenant - debut).TotalMinutes / 10);
            if (i < 0 || i >= altitudes.Length) { return 0; }
            return Math.Max(0, Math.Min(1, (altitudes[i] + 12) / 6));
        }

        protected override void OnRender(DrawingContext dessin) {
            double l = ActualWidth, h = ActualHeight;
            if (l < 2 || h < 2) { return; }
            // Les collines gardent la même hauteur en bas, quelle que soit la fenêtre
            var fond = Colline(l, h, h - 178, 26, 0.6);
            var devant = Colline(l, h, h - 118, 20, 2.6);

            double soir = PartDuSoir(Altitudes, Debut, Maintenant);
            if (soir < 1) { Peindre(dessin, Nuit, Colline1, Colline2, fond, devant, 1); }
            if (soir > 0) { Peindre(dessin, Soir, Colline1Soir, Colline2Soir, fond, devant, soir); }
        }

        private void Peindre(DrawingContext dessin, Brush ciel, Brush colline1, Brush colline2, Geometry fond, Geometry devant, double part) {
            if (part < 1) { dessin.PushOpacity(part); }   // un calque de plus : seulement s'il faut mélanger
            dessin.DrawRectangle(ciel, null, new Rect(0, 0, ActualWidth, ActualHeight));
            dessin.DrawGeometry(colline1, null, fond);
            dessin.DrawGeometry(colline2, null, devant);
            if (part < 1) { dessin.Pop(); }
        }

        /// <summary>Une crête ondulée, et tout ce qu'il y a dessous.</summary>
        private static Geometry Colline(double largeur, double hauteur, double crete, double relief, double depart) {
            var forme = new StreamGeometry();
            using (var trait = forme.Open()) {
                trait.BeginFigure(new Point(0, hauteur), true, true);
                for (int i = 0; i <= 60; i++) {
                    double a = depart + i / 60.0 * 5.2;
                    trait.LineTo(new Point(largeur * i / 60.0, crete + relief * (0.7 * Math.Sin(a) + 0.3 * Math.Sin(2.3 * a + 1))), false, true);
                }
                trait.LineTo(new Point(largeur, hauteur), false, false);
            }
            forme.Freeze();
            return forme;
        }
    }
}
