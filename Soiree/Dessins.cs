using ModeDebutant.Sequenceur;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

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
    //
    // Leurs couleurs viennent de la palette ({DynamicResource Md.…}) : ils
    // passent donc en rouge avec le reste en vision de nuit. Et rien ne
    // bouge en permanence : un dessin immobile ne coûte rien au processeur.
    // ======================================================================

    /// <summary>
    /// Le raccourci commun aux trois dessins : déclarer une valeur dont le
    /// changement redessine l'élément.
    /// </summary>
    public abstract class Dessin : FrameworkElement {
        protected static DependencyProperty Valeur<TProprietaire>(string nom, Type type, object defaut) =>
            DependencyProperty.Register(nom, type, typeof(TProprietaire), new FrameworkPropertyMetadata(defaut, FrameworkPropertyMetadataOptions.AffectsRender));
    }

    /// <summary>
    /// L'anneau de progression de la série : un cercle qui se remplit. La
    /// part faite est posée d'un coup, ou glisse doucement (un quart de
    /// seconde) si les animations sont permises.
    /// </summary>
    public class AnneauProgression : Dessin {

        /// <summary>La part réellement dessinée (0 à 1).</summary>
        private static readonly DependencyProperty PartProperty = Valeur<AnneauProgression>("Part", typeof(double), 0.0);
        public static readonly DependencyProperty CibleProperty = DependencyProperty.Register(nameof(Cible), typeof(double), typeof(AnneauProgression),
            new PropertyMetadata(0.0, QuandCibleChange));
        public static readonly DependencyProperty CouleurProperty = Valeur<AnneauProgression>(nameof(Couleur), typeof(Brush), Brushes.Gray);
        public static readonly DependencyProperty PisteProperty = Valeur<AnneauProgression>(nameof(Piste), typeof(Brush), Brushes.DimGray);

        /// <summary>La part à montrer, de 0 à 1.</summary>
        public double Cible { get => (double)GetValue(CibleProperty); set => SetValue(CibleProperty, value); }
        public Brush Couleur { get => (Brush)GetValue(CouleurProperty); set => SetValue(CouleurProperty, value); }
        /// <summary>Le cercle vide, derrière.</summary>
        public Brush Piste { get => (Brush)GetValue(PisteProperty); set => SetValue(PisteProperty, value); }

        private static void QuandCibleChange(DependencyObject d, DependencyPropertyChangedEventArgs e) {
            var anneau = (AnneauProgression)d;
            double depart = (double)anneau.GetValue(PartProperty), arrivee = Math.Max(0, Math.Min(1, (double)e.NewValue));
            anneau.SetValue(PartProperty, arrivee);
            if (Mouvement.Actif && anneau.IsVisible) { anneau.BeginAnimation(PartProperty, Mouvement.Vers(depart, arrivee, 250)); }
        }

        protected override void OnRender(DrawingContext dessin) {
            double cote = Math.Min(ActualWidth, ActualHeight);
            double epaisseur = Math.Max(5, cote * 0.065);
            double rayon = (cote - epaisseur) / 2;
            if (rayon <= 4) { return; }
            var centre = new Point(ActualWidth / 2, ActualHeight / 2);
            dessin.DrawEllipse(null, new Pen(Piste, epaisseur), centre, rayon, rayon);

            // La part faite : un arc qui part du haut, dans le sens des aiguilles
            double part = (double)GetValue(PartProperty);
            var stylo = new Pen(Couleur, epaisseur) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            if (part >= 0.999) {
                dessin.DrawEllipse(null, stylo, centre, rayon, rayon);
            } else if (part > 0.001) {
                double angle = part * 2 * Math.PI;
                var trace = new StreamGeometry();
                using (var c = trace.Open()) {
                    c.BeginFigure(new Point(centre.X, centre.Y - rayon), false, false);
                    c.ArcTo(new Point(centre.X + rayon * Math.Sin(angle), centre.Y - rayon * Math.Cos(angle)),
                        new Size(rayon, rayon), 0, part > 0.5, SweepDirection.Clockwise, true, false);
                }
                trace.Freeze();
                dessin.DrawGeometry(null, stylo, trace);
            }
        }
    }

    /// <summary>
    /// La frise de la nuit : de midi à midi, le jour, les crépuscules et la
    /// nuit noire en couleurs, les nuages prévus en dessous, et un curseur
    /// « maintenant ».
    /// </summary>
    public class BarreNuit : Dessin {

        public static readonly DependencyProperty AltitudesProperty = Valeur<BarreNuit>(nameof(Altitudes), typeof(double[]), null);
        public static readonly DependencyProperty DebutProperty = Valeur<BarreNuit>(nameof(Debut), typeof(DateTime), default(DateTime));
        public static readonly DependencyProperty MaintenantProperty = Valeur<BarreNuit>(nameof(Maintenant), typeof(DateTime), default(DateTime));
        public static readonly DependencyProperty NuagesProperty = Valeur<BarreNuit>(nameof(Nuages), typeof(IList<Tuple<DateTime, int>>), null);
        public static readonly DependencyProperty JourProperty = Valeur<BarreNuit>(nameof(Jour), typeof(Brush), Brushes.SteelBlue);
        public static readonly DependencyProperty CivilProperty = Valeur<BarreNuit>(nameof(Civil), typeof(Brush), Brushes.Peru);
        public static readonly DependencyProperty NautiqueProperty = Valeur<BarreNuit>(nameof(Nautique), typeof(Brush), Brushes.SlateBlue);
        public static readonly DependencyProperty NuitProperty = Valeur<BarreNuit>(nameof(Nuit), typeof(Brush), Brushes.Black);
        public static readonly DependencyProperty NuageProperty = Valeur<BarreNuit>(nameof(Nuage), typeof(Brush), Brushes.White);
        public static readonly DependencyProperty CurseurProperty = Valeur<BarreNuit>(nameof(Curseur), typeof(Brush), Brushes.Gold);
        public static readonly DependencyProperty TexteProperty = Valeur<BarreNuit>(nameof(Texte), typeof(Brush), Brushes.Gray);
        public static readonly DependencyProperty ContourProperty = Valeur<BarreNuit>(nameof(Contour), typeof(Brush), Brushes.Gray);

        /// <summary>Hauteur du Soleil (degrés), un point toutes les 10 minutes pendant 24 h.</summary>
        public double[] Altitudes { get => (double[])GetValue(AltitudesProperty); set => SetValue(AltitudesProperty, value); }
        /// <summary>L'instant du premier point (midi).</summary>
        public DateTime Debut { get => (DateTime)GetValue(DebutProperty); set => SetValue(DebutProperty, value); }
        public DateTime Maintenant { get => (DateTime)GetValue(MaintenantProperty); set => SetValue(MaintenantProperty, value); }
        public IList<Tuple<DateTime, int>> Nuages { get => (IList<Tuple<DateTime, int>>)GetValue(NuagesProperty); set => SetValue(NuagesProperty, value); }
        public Brush Jour { get => (Brush)GetValue(JourProperty); set => SetValue(JourProperty, value); }
        public Brush Civil { get => (Brush)GetValue(CivilProperty); set => SetValue(CivilProperty, value); }
        public Brush Nautique { get => (Brush)GetValue(NautiqueProperty); set => SetValue(NautiqueProperty, value); }
        public Brush Nuit { get => (Brush)GetValue(NuitProperty); set => SetValue(NuitProperty, value); }
        public Brush Nuage { get => (Brush)GetValue(NuageProperty); set => SetValue(NuageProperty, value); }
        public Brush Curseur { get => (Brush)GetValue(CurseurProperty); set => SetValue(CurseurProperty, value); }
        public Brush Texte { get => (Brush)GetValue(TexteProperty); set => SetValue(TexteProperty, value); }
        public Brush Contour { get => (Brush)GetValue(ContourProperty); set => SetValue(ContourProperty, value); }

        private const double Marge = 5, HauteurCiel = 22, HauteurNuages = 6, Ecart = 3;
        private static readonly Typeface Police = new Typeface("Segoe UI");

        protected override void OnRender(DrawingContext dessin) {
            var altitudes = Altitudes;
            double largeur = ActualWidth;
            if (altitudes == null || altitudes.Length < 2 || largeur < 20) { return; }

            var zone = new Rect(0, Marge, largeur, HauteurCiel);
            dessin.PushClip(new RectangleGeometry(zone, 8, 8));
            // Une bande par changement de couleur (six ou sept), pas une par point
            double pas = largeur / altitudes.Length;
            int debutBande = 0;
            for (int i = 1; i <= altitudes.Length; i++) {
                if (i < altitudes.Length && ReferenceEquals(Teinte(altitudes[i]), Teinte(altitudes[debutBande]))) { continue; }
                dessin.DrawRectangle(Teinte(altitudes[debutBande]), null, new Rect(debutBande * pas, Marge, (i - debutBande) * pas + 0.6, HauteurCiel));
                debutBande = i;
            }
            dessin.Pop();
            dessin.DrawRoundedRectangle(null, new Pen(Contour, 1), zone, 8, 8);

            // Les nuages : plus c'est clair, plus c'est couvert
            double yNuages = Marge + HauteurCiel + Ecart;
            if (Nuages != null && Debut != default) {
                double parHeure = largeur / 24.0;
                foreach (var n in Nuages) {
                    double heures = CalculsNuit.MinutesEntre(Debut, n.Item1) / 60;
                    if (heures < 0 || heures >= 24) { continue; }
                    dessin.PushOpacity(0.10 + Math.Max(0, Math.Min(100, n.Item2)) * 0.0085);
                    dessin.DrawRoundedRectangle(Nuage, null, new Rect(heures * parHeure + 0.5, yNuages, Math.Max(1, parHeure - 1), HauteurNuages), 2, 2);
                    dessin.Pop();
                }
            }

            // Les heures, toutes les 3 h
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double yTexte = yNuages + (Nuages != null ? HauteurNuages + 2 : 0);
            for (int h = 3; h < 24; h += 3) {
                var texte = new FormattedText(CalculsNuit.HeureDans(Debut, 60 * h).Hour + Langue.FinHeurePile, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Police, 12.5, Texte, dpi);
                dessin.DrawText(texte, new Point(largeur * h / 24.0 - texte.Width / 2, yTexte));
            }

            // Le curseur « maintenant »
            if (Debut != default && Maintenant != default) {
                double heures = CalculsNuit.MinutesEntre(Debut, Maintenant) / 60;
                if (heures >= 0 && heures <= 24) {
                    double x = Math.Max(5, Math.Min(largeur - 5, largeur * heures / 24.0));
                    dessin.DrawLine(new Pen(Curseur, 2.5), new Point(x, Marge), new Point(x, Marge + HauteurCiel + 2));
                    dessin.DrawEllipse(Curseur, null, new Point(x, Marge), 4.5, 4.5);
                }
            }
        }

        private Brush Teinte(double hauteurSoleil) => hauteurSoleil > 0 ? Jour : hauteurSoleil > -6 ? Civil : hauteurSoleil > -12 ? Nautique : hauteurSoleil > -18 ? Sombre : Nuit;

        // Entre 12 et 18° sous l'horizon : à mi-chemin des deux couleurs voisines
        private Brush Sombre {
            get {
                if (sombre == null || !ReferenceEquals(sombreDe.a, Nautique) || !ReferenceEquals(sombreDe.b, Nuit)) {
                    sombreDe = (Nautique, Nuit);
                    sombre = Nautique is SolidColorBrush a && Nuit is SolidColorBrush b
                        ? new SolidColorBrush(Color.FromRgb((byte)((a.Color.R + b.Color.R) / 2), (byte)((a.Color.G + b.Color.G) / 2), (byte)((a.Color.B + b.Color.B) / 2)))
                        : Nautique;
                    if (sombre.CanFreeze) { sombre.Freeze(); }
                }
                return sombre;
            }
        }
        private Brush sombre;
        private (Brush a, Brush b) sombreDe;

        protected override Size MeasureOverride(Size disponible) => new Size(double.IsInfinity(disponible.Width) ? 200 : disponible.Width, 54);
    }

    /// <summary>La Lune de ce soir, avec sa vraie phase.</summary>
    public class DessinLune : Dessin {

        public static readonly DependencyProperty IlluminationProperty = Valeur<DessinLune>(nameof(Illumination), typeof(double), 0.0);
        public static readonly DependencyProperty CroissanteProperty = Valeur<DessinLune>(nameof(Croissante), typeof(bool), true);
        public static readonly DependencyProperty ClaireProperty = Valeur<DessinLune>(nameof(Claire), typeof(Brush), Brushes.Beige);
        public static readonly DependencyProperty SombreProperty = Valeur<DessinLune>(nameof(Sombre), typeof(Brush), Brushes.DarkSlateGray);

        /// <summary>Part éclairée, de 0 (nouvelle lune) à 1 (pleine lune).</summary>
        public double Illumination { get => (double)GetValue(IlluminationProperty); set => SetValue(IlluminationProperty, value); }
        /// <summary>true = elle grossit de soir en soir (éclairée à droite, vue du Nord).</summary>
        public bool Croissante { get => (bool)GetValue(CroissanteProperty); set => SetValue(CroissanteProperty, value); }
        public Brush Claire { get => (Brush)GetValue(ClaireProperty); set => SetValue(ClaireProperty, value); }
        public Brush Sombre { get => (Brush)GetValue(SombreProperty); set => SetValue(SombreProperty, value); }

        protected override void OnRender(DrawingContext dessin) {
            double r = Math.Min(ActualWidth, ActualHeight) / 2 - 1;
            if (r < 3) { return; }
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            double k = Math.Max(0, Math.Min(1, Illumination));
            dessin.DrawEllipse(Sombre, null, c, r, r);

            // La part éclairée = un demi-disque, auquel on retire (croissant)
            // ou on ajoute (gibbeuse) une ellipse : c'est le « terminateur ».
            var moitie = new RectangleGeometry(Croissante ? new Rect(c.X, c.Y - r, r, 2 * r) : new Rect(c.X - r, c.Y - r, r, 2 * r));
            Geometry eclairee = new CombinedGeometry(GeometryCombineMode.Intersect, new EllipseGeometry(c, r, r), moitie);
            var ellipse = new EllipseGeometry(c, r * Math.Abs(1 - 2 * k), r);
            eclairee = new CombinedGeometry(k < 0.5 ? GeometryCombineMode.Exclude : GeometryCombineMode.Union, eclairee, ellipse);
            dessin.DrawGeometry(Claire, null, eclairee);
        }
    }
}
