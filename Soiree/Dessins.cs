using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ModeDebutant.Soiree {

    // ======================================================================
    // Les trois petits dessins « faits main » de la fenêtre « Ma soirée ».
    //
    // WPF sait dessiner des boutons et du texte, mais pas un anneau de
    // progression, une Lune ou une frise de la nuit. On fabrique donc trois
    // éléments qui se dessinent eux-mêmes (méthode OnRender) à partir de
    // quelques valeurs. Chaque valeur est une « propriété de dépendance » :
    // le mot barbare de WPF pour « une valeur qu'on peut brancher sur un
    // {Binding}, animer, et qui redessine l'élément quand elle change ».
    // ======================================================================

    /// <summary>
    /// L'anneau de progression de la série : un cercle qui se remplit, et un
    /// petit point lumineux qui tourne tant que la série travaille.
    /// </summary>
    public class AnneauProgression : FrameworkElement {

        /// <summary>La part réellement dessinée (0 à 1) — animée en douceur.</summary>
        public static readonly DependencyProperty ValeurProperty = DependencyProperty.Register(
            nameof(Valeur), typeof(double), typeof(AnneauProgression),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>La part visée (0 à 1) : quand elle change, Valeur y glisse.</summary>
        public static readonly DependencyProperty CibleProperty = DependencyProperty.Register(
            nameof(Cible), typeof(double), typeof(AnneauProgression),
            new PropertyMetadata(0.0, QuandCibleChange));

        /// <summary>Angle du point qui tourne (degrés).</summary>
        public static readonly DependencyProperty AngleProperty = DependencyProperty.Register(
            nameof(Angle), typeof(double), typeof(AnneauProgression),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>true = la série travaille : le point tourne.</summary>
        public static readonly DependencyProperty ActifProperty = DependencyProperty.Register(
            nameof(Actif), typeof(bool), typeof(AnneauProgression),
            new PropertyMetadata(false, (d, e) => ((AnneauProgression)d).RafraichirRotation()));

        public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(
            nameof(Couleur), typeof(Color), typeof(AnneauProgression),
            new FrameworkPropertyMetadata(Color.FromRgb(0x2D, 0xD4, 0xBF), FrameworkPropertyMetadataOptions.AffectsRender));

        public double Valeur { get => (double)GetValue(ValeurProperty); set => SetValue(ValeurProperty, value); }
        public double Cible { get => (double)GetValue(CibleProperty); set => SetValue(CibleProperty, value); }
        public double Angle { get => (double)GetValue(AngleProperty); set => SetValue(AngleProperty, value); }
        public bool Actif { get => (bool)GetValue(ActifProperty); set => SetValue(ActifProperty, value); }
        public Color Couleur { get => (Color)GetValue(CouleurProperty); set => SetValue(CouleurProperty, value); }

        /// <summary>false = pas d'animation (réglage de la fenêtre).</summary>
        public bool Animations { get; set; } = true;

        public AnneauProgression() {
            IsVisibleChanged += (s, e) => RafraichirRotation();
        }

        private static void QuandCibleChange(DependencyObject d, DependencyPropertyChangedEventArgs e) {
            var anneau = (AnneauProgression)d;
            double cible = Math.Max(0, Math.Min(1, (double)e.NewValue));
            if (!anneau.Animations || !anneau.IsVisible) {
                anneau.BeginAnimation(ValeurProperty, null);
                anneau.Valeur = cible;
                return;
            }
            var glisse = new DoubleAnimation(cible, TimeSpan.FromMilliseconds(900)) {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            anneau.BeginAnimation(ValeurProperty, glisse);
        }

        public void RafraichirRotation() {
            if (Actif && Animations && IsVisible) {
                var tour = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(6)) { RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(tour, 24);
                BeginAnimation(AngleProperty, tour);
            } else {
                BeginAnimation(AngleProperty, null);
            }
        }

        protected override void OnRender(DrawingContext dessin) {
            double epaisseur = Math.Max(6, Math.Min(ActualWidth, ActualHeight) * 0.075);
            double rayon = Math.Min(ActualWidth, ActualHeight) / 2 - epaisseur;
            if (rayon <= 4) { return; }
            var centre = new Point(ActualWidth / 2, ActualHeight / 2);

            // La piste (le cercle vide)
            dessin.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)), epaisseur), centre, rayon, rayon);

            // La part faite : un arc qui part du haut, dans le sens des aiguilles
            double part = Math.Max(0, Math.Min(1, Valeur));
            var stylo = new Pen(new SolidColorBrush(Couleur), epaisseur) {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            if (part >= 0.999) {
                dessin.DrawEllipse(null, stylo, centre, rayon, rayon);
            } else if (part > 0.001) {
                double angle = part * 2 * Math.PI;
                var depart = new Point(centre.X, centre.Y - rayon);
                var arrivee = new Point(centre.X + rayon * Math.Sin(angle), centre.Y - rayon * Math.Cos(angle));
                var trace = new StreamGeometry();
                using (var c = trace.Open()) {
                    c.BeginFigure(depart, false, false);
                    c.ArcTo(arrivee, new Size(rayon, rayon), 0, part > 0.5, SweepDirection.Clockwise, true, false);
                }
                trace.Freeze();
                dessin.DrawGeometry(null, stylo, trace);
            }

            // Le point qui tourne : « ça travaille »
            if (Actif) {
                double a = Angle * Math.PI / 180.0;
                var p = new Point(centre.X + rayon * Math.Sin(a), centre.Y - rayon * Math.Cos(a));
                dessin.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)), null, p, epaisseur * 0.95, epaisseur * 0.95);
                dessin.DrawEllipse(Brushes.White, null, p, epaisseur * 0.38, epaisseur * 0.38);
            }
        }
    }

    /// <summary>
    /// La frise de la nuit : de midi à midi, le jour, les crépuscules et la
    /// nuit noire en couleurs, les nuages prévus en dessous, et un curseur
    /// « maintenant ».
    /// </summary>
    public class BarreNuit : FrameworkElement {

        public static readonly DependencyProperty AltitudesProperty = DependencyProperty.Register(
            nameof(Altitudes), typeof(double[]), typeof(BarreNuit),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty DebutProperty = DependencyProperty.Register(
            nameof(Debut), typeof(DateTime), typeof(BarreNuit),
            new FrameworkPropertyMetadata(default(DateTime), FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty MaintenantProperty = DependencyProperty.Register(
            nameof(Maintenant), typeof(DateTime), typeof(BarreNuit),
            new FrameworkPropertyMetadata(default(DateTime), FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty NuagesProperty = DependencyProperty.Register(
            nameof(Nuages), typeof(IList<Tuple<DateTime, int>>), typeof(BarreNuit),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Hauteur du Soleil (degrés), un point toutes les 10 minutes pendant 24 h.</summary>
        public double[] Altitudes { get => (double[])GetValue(AltitudesProperty); set => SetValue(AltitudesProperty, value); }
        /// <summary>L'instant du premier point (midi).</summary>
        public DateTime Debut { get => (DateTime)GetValue(DebutProperty); set => SetValue(DebutProperty, value); }
        public DateTime Maintenant { get => (DateTime)GetValue(MaintenantProperty); set => SetValue(MaintenantProperty, value); }
        public IList<Tuple<DateTime, int>> Nuages { get => (IList<Tuple<DateTime, int>>)GetValue(NuagesProperty); set => SetValue(NuagesProperty, value); }

        private static readonly Brush Jour = Gele(Color.FromRgb(0x4F, 0x8F, 0xD9));
        private static readonly Brush Civil = Gele(Color.FromRgb(0xD9, 0x82, 0x4A));
        private static readonly Brush Nautique = Gele(Color.FromRgb(0x6B, 0x4F, 0xA8));
        private static readonly Brush NuitNoire = Gele(Color.FromRgb(0x0A, 0x10, 0x28));
        private static readonly Brush Texte = Gele(Color.FromArgb(0xB0, 0xE6, 0xEA, 0xF5));
        private static readonly Brush Curseur = Gele(Color.FromRgb(0xFF, 0xD1, 0x66));

        private static Brush Gele(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        protected override void OnRender(DrawingContext dessin) {
            var altitudes = Altitudes;
            double largeur = ActualWidth;
            if (altitudes == null || altitudes.Length < 2 || largeur < 20) { return; }

            const double hauteurCiel = 26, hauteurNuages = 7, ecart = 3;
            var zone = new Rect(0, 0, largeur, hauteurCiel);
            dessin.PushClip(new RectangleGeometry(zone, 8, 8));
            double pas = largeur / altitudes.Length;
            for (int i = 0; i < altitudes.Length; i++) {
                double h = altitudes[i];
                Brush couleur = h > 0 ? Jour : h > -6 ? Civil : h > -12 ? Nautique : NuitNoire;
                dessin.DrawRectangle(couleur, null, new Rect(i * pas, 0, pas + 0.6, hauteurCiel));
            }
            dessin.Pop();
            dessin.DrawRoundedRectangle(null, new Pen(Gele(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), 1), zone, 8, 8);

            // Les nuages : plus c'est blanc, plus c'est couvert
            var nuages = Nuages;
            double yNuages = hauteurCiel + ecart;
            if (nuages != null && Debut != default) {
                double parHeure = largeur / 24.0;
                foreach (var n in nuages) {
                    double heures = (n.Item1 - Debut).TotalHours;
                    if (heures < 0 || heures >= 24) { continue; }
                    byte alpha = (byte)(20 + Math.Max(0, Math.Min(100, n.Item2)) * 2.1);
                    dessin.DrawRoundedRectangle(Gele(Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF)), null,
                        new Rect(heures * parHeure + 0.5, yNuages, Math.Max(1, parHeure - 1), hauteurNuages), 2, 2);
                }
            }

            // Les heures, toutes les 3 h
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var police = new Typeface(Langue.T("Segoe UI"));
            double yTexte = yNuages + hauteurNuages + 3;
            for (int h = 3; h < 24; h += 3) {
                var instant = Debut.AddHours(h);
                var texte = new FormattedText(instant.Hour + "h", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    police, 10.5, Texte, dpi);
                double x = largeur * h / 24.0;
                dessin.DrawLine(new Pen(Gele(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1), new Point(x, hauteurCiel - 5), new Point(x, hauteurCiel));
                dessin.DrawText(texte, new Point(x - texte.Width / 2, yTexte));
            }

            // Le curseur « maintenant »
            if (Debut != default && Maintenant != default) {
                double heures = (Maintenant - Debut).TotalHours;
                if (heures >= 0 && heures <= 24) {
                    double x = Math.Max(1, Math.Min(largeur - 1, largeur * heures / 24.0));
                    dessin.DrawLine(new Pen(Curseur, 2), new Point(x, -3), new Point(x, hauteurCiel + 3));
                    dessin.DrawEllipse(Curseur, null, new Point(x, -3), 3.5, 3.5);
                }
            }
        }

        protected override Size MeasureOverride(Size disponible) {
            return new Size(double.IsInfinity(disponible.Width) ? 200 : disponible.Width, 56);
        }
    }

    /// <summary>La Lune de ce soir, avec sa vraie phase.</summary>
    public class DessinLune : FrameworkElement {

        public static readonly DependencyProperty IlluminationProperty = DependencyProperty.Register(
            nameof(Illumination), typeof(double), typeof(DessinLune),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CroissanteProperty = DependencyProperty.Register(
            nameof(Croissante), typeof(bool), typeof(DessinLune),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Part éclairée, de 0 (nouvelle lune) à 1 (pleine lune).</summary>
        public double Illumination { get => (double)GetValue(IlluminationProperty); set => SetValue(IlluminationProperty, value); }
        /// <summary>true = elle grossit de soir en soir (éclairée à droite, vue du Nord).</summary>
        public bool Croissante { get => (bool)GetValue(CroissanteProperty); set => SetValue(CroissanteProperty, value); }

        protected override void OnRender(DrawingContext dessin) {
            double r = Math.Min(ActualWidth, ActualHeight) / 2 - 1;
            if (r < 3) { return; }
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            double k = Math.Max(0, Math.Min(1, Illumination));

            // Le disque sombre
            dessin.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x1C, 0x24, 0x3D)), null, c, r, r);

            // La part éclairée = un demi-disque, auquel on retire (croissant)
            // ou on ajoute (gibbeuse) une ellipse : c'est le « terminateur ».
            var disque = new EllipseGeometry(c, r, r);
            var moitie = new RectangleGeometry(Croissante ? new Rect(c.X, c.Y - r, r, 2 * r) : new Rect(c.X - r, c.Y - r, r, 2 * r));
            Geometry eclairee = new CombinedGeometry(GeometryCombineMode.Intersect, disque, moitie);
            var ellipse = new EllipseGeometry(c, r * Math.Abs(1 - 2 * k), r);
            eclairee = new CombinedGeometry(k < 0.5 ? GeometryCombineMode.Exclude : GeometryCombineMode.Union, eclairee, ellipse);
            dessin.DrawGeometry(new SolidColorBrush(Color.FromRgb(0xF2, 0xE9, 0xC9)), null, eclairee);

            dessin.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)), 1), c, r, r);
        }
    }
}
