using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ModeDebutant {

    /// <summary>
    /// Une icône au trait, dessinée dans un carré de 24 × 24 puis mise à la
    /// taille voulue. Elle prend la couleur du texte qui l'entoure.
    /// Les dessins sont dans Theme/Icones.xaml.
    /// </summary>
    public class Icone : FrameworkElement {

        public static readonly DependencyProperty FormeProperty = DependencyProperty.Register(nameof(Forme), typeof(Geometry), typeof(Icone),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(nameof(Couleur), typeof(Brush), typeof(Icone),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>L'icône se redessine quand la couleur du texte autour change.</summary>
        static Icone() {
            TextElement.ForegroundProperty.OverrideMetadata(typeof(Icone),
                new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        }
        public static readonly DependencyProperty EpaisseurProperty = DependencyProperty.Register(nameof(Epaisseur), typeof(double), typeof(Icone),
            new FrameworkPropertyMetadata(1.8, FrameworkPropertyMetadataOptions.AffectsRender));

        public Geometry Forme { get => (Geometry)GetValue(FormeProperty); set => SetValue(FormeProperty, value); }
        /// <summary>Vide = la couleur du texte autour (dans un bouton, l'icône suit donc son texte).</summary>
        public Brush Couleur { get => (Brush)GetValue(CouleurProperty); set => SetValue(CouleurProperty, value); }
        /// <summary>Épaisseur du trait, pour une icône de 24 pixels.</summary>
        public double Epaisseur { get => (double)GetValue(EpaisseurProperty); set => SetValue(EpaisseurProperty, value); }

        protected override Size MeasureOverride(Size disponible) => new Size(double.IsNaN(Width) ? 24 : Width, double.IsNaN(Height) ? 24 : Height);

        protected override void OnRender(DrawingContext dessin) {
            double cote = Math.Min(ActualWidth, ActualHeight);
            if (Forme == null || cote < 2) { return; }
            var stylo = new Pen(Couleur ?? TextElement.GetForeground(this), Epaisseur) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dessin.PushTransform(new TranslateTransform((ActualWidth - cote) / 2, (ActualHeight - cote) / 2));
            dessin.PushTransform(new ScaleTransform(cote / 24, cote / 24));
            dessin.DrawGeometry(null, stylo, Forme);
            dessin.Pop();
            dessin.Pop();
        }
    }

    /// <summary>
    /// Le dessin d'un interrupteur (la partie droite de Md.LigneReglage).
    /// La coche dans le bouton dit « allumé » sans dépendre de la couleur.
    /// </summary>
    public class Interrupteur : FrameworkElement {

        private static DependencyProperty Brosse(string nom) => DependencyProperty.Register(nom, typeof(Brush), typeof(Interrupteur),
            new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty OuvertProperty = DependencyProperty.Register(nameof(Ouvert), typeof(bool), typeof(Interrupteur),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((Interrupteur)d).Glisser((bool)e.NewValue)));
        private static readonly DependencyProperty PositionProperty = DependencyProperty.Register("Position", typeof(double), typeof(Interrupteur),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty AllumeProperty = Brosse(nameof(Allume));
        public static readonly DependencyProperty SurAllumeProperty = Brosse(nameof(SurAllume));
        public static readonly DependencyProperty EteintProperty = Brosse(nameof(Eteint));
        public static readonly DependencyProperty ContourProperty = Brosse(nameof(Contour));

        public bool Ouvert { get => (bool)GetValue(OuvertProperty); set => SetValue(OuvertProperty, value); }
        public Brush Allume { get => (Brush)GetValue(AllumeProperty); set => SetValue(AllumeProperty, value); }
        public Brush SurAllume { get => (Brush)GetValue(SurAllumeProperty); set => SetValue(SurAllumeProperty, value); }
        public Brush Eteint { get => (Brush)GetValue(EteintProperty); set => SetValue(EteintProperty, value); }
        public Brush Contour { get => (Brush)GetValue(ContourProperty); set => SetValue(ContourProperty, value); }

        private static readonly Geometry Coche = Geometry.Parse("M -3.6,0.2 L -1.1,2.8 L 3.8,-2.8");

        private void Glisser(bool ouvert) {
            SetValue(PositionProperty, ouvert ? 1.0 : 0.0);
            if (Mouvement.Actif && IsVisible) { BeginAnimation(PositionProperty, Mouvement.Vers(ouvert ? 0 : 1, ouvert ? 1 : 0, 150)); }
        }

        protected override Size MeasureOverride(Size disponible) => new Size(52, 30);

        protected override void OnRender(DrawingContext dessin) {
            const double l = 52, h = 30, r = h / 2;
            double x = r + (l - 2 * r) * (double)GetValue(PositionProperty);
            if (Ouvert) {
                dessin.DrawRoundedRectangle(Allume, null, new Rect(0, 0, l, h), r, r);
                dessin.DrawEllipse(SurAllume, null, new Point(x, r), r - 4, r - 4);
                dessin.PushTransform(new TranslateTransform(x, r));
                dessin.DrawGeometry(null, new Pen(Allume, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Coche);
                dessin.Pop();
            } else {
                dessin.DrawRoundedRectangle(Eteint, new Pen(Contour, 1.6), new Rect(0.8, 0.8, l - 1.6, h - 1.6), r - 0.8, r - 0.8);
                dessin.DrawEllipse(Contour, null, new Point(x, r), r - 6.5, r - 6.5);
            }
        }
    }

    /// <summary>
    /// Une photo aux coins arrondis, qui passe en rouge en vision de nuit.
    ///
    /// La photo arrive déjà réduite et figée (AideImage.PreparerVignette) ; la
    /// conversion en rouge se fait en arrière-plan : l'écran n'attend jamais.
    /// </summary>
    public class PhotoCiel : FrameworkElement {

        public static readonly DependencyProperty PhotoProperty = DependencyProperty.Register(nameof(Photo), typeof(ImageSource), typeof(PhotoCiel),
            new FrameworkPropertyMetadata(null, (d, e) => ((PhotoCiel)d).Preparer()));
        public static readonly DependencyProperty NuitProperty = DependencyProperty.Register(nameof(Nuit), typeof(bool), typeof(PhotoCiel),
            new FrameworkPropertyMetadata(false, (d, e) => ((PhotoCiel)d).Preparer()));
        public static readonly DependencyProperty RayonProperty = DependencyProperty.Register(nameof(Rayon), typeof(double), typeof(PhotoCiel),
            new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty RemplirProperty = DependencyProperty.Register(nameof(Remplir), typeof(bool), typeof(PhotoCiel),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Prendre toute la place offerte, quitte à couper les bords (sinon : la photo entière).</summary>
        public bool Remplir { get => (bool)GetValue(RemplirProperty); set => SetValue(RemplirProperty, value); }
        public ImageSource Photo { get => (ImageSource)GetValue(PhotoProperty); set => SetValue(PhotoProperty, value); }
        public bool Nuit { get => (bool)GetValue(NuitProperty); set => SetValue(NuitProperty, value); }
        public double Rayon { get => (double)GetValue(RayonProperty); set => SetValue(RayonProperty, value); }

        private ImageSource prete;   // celle qu'on dessine
        private int demande;         // numéro de la dernière demande : une conversion en retard est ignorée

        public PhotoCiel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        private async void Preparer() {
            int moi = ++demande;
            var photo = Photo;
            if (Nuit && photo is BitmapSource image && image.IsFrozen) {
                try { photo = await Task.Run(() => EnRouge(image)); }
                catch (Exception ex) { NINA.Core.Utility.Logger.Warning("Mode Débutant : photo en vision de nuit - " + ex.Message); photo = null; }
            }
            // La suite touche à l'écran : si l'attente nous a laissés sur un autre fil, on revient sur le bon
            if (!Dispatcher.CheckAccess()) { await Dispatcher.InvokeAsync(() => Montrer(moi, photo)); return; }
            Montrer(moi, photo);
        }

        private void Montrer(int moi, ImageSource photo) {
            if (moi != demande) { return; }
            // Une photo de même taille ne demande qu'un nouveau dessin, pas un nouveau calcul de la page
            bool memeTaille = prete != null && photo != null && Math.Abs(prete.Width / prete.Height - photo.Width / photo.Height) < 0.001;
            prete = photo;
            if (!memeTaille) { InvalidateMeasure(); }
            InvalidateVisual();
        }

        /// <summary>La même photo, en nuances de rouge : 256 teintes dans une palette, un octet par pixel.</summary>
        private static BitmapSource EnRouge(BitmapSource image) {
            var gris = image.Format == PixelFormats.Gray8 ? image : new FormatConvertedBitmap(image, PixelFormats.Gray8, null, 0);
            int largeur = gris.PixelWidth, hauteur = gris.PixelHeight, rangee = (largeur + 3) / 4 * 4;
            var pixels = new byte[rangee * hauteur];
            gris.CopyPixels(pixels, rangee, 0);
            var teintes = new Color[256];
            for (int i = 0; i < 256; i++) { teintes[i] = Color.FromRgb((byte)(i * 0.92), (byte)(i * 0.13), (byte)(i * 0.09)); }
            var rouge = BitmapSource.Create(largeur, hauteur, 96, 96, PixelFormats.Indexed8, new BitmapPalette(teintes), pixels, rangee);
            rouge.Freeze();
            return rouge;
        }

        private Size Ajuster(Size place) {
            if (prete == null || prete.Width < 1 || prete.Height < 1) { return new Size(0, 0); }
            if (Remplir && !double.IsInfinity(place.Width) && !double.IsInfinity(place.Height)) { return place; }
            double echelle = Math.Min(double.IsInfinity(place.Width) ? 1e9 : place.Width / prete.Width, double.IsInfinity(place.Height) ? 1e9 : place.Height / prete.Height);
            if (echelle > 1e8) { echelle = 1; }
            return new Size(Math.Floor(prete.Width * echelle), Math.Floor(prete.Height * echelle));
        }

        protected override Size MeasureOverride(Size place) => Ajuster(place);
        protected override Size ArrangeOverride(Size place) => Ajuster(place);

        protected override void OnRender(DrawingContext dessin) {
            if (prete == null || ActualWidth < 2) { return; }
            var cadre = new Rect(0, 0, ActualWidth, ActualHeight);
            var coins = new RectangleGeometry(cadre, Rayon, Rayon);
            coins.Freeze();
            dessin.PushClip(coins);
            if (Remplir) {
                double echelle = Math.Max(cadre.Width / prete.Width, cadre.Height / prete.Height), l = prete.Width * echelle, h = prete.Height * echelle;
                cadre = new Rect((cadre.Width - l) / 2, (cadre.Height - h) / 2, l, h);
            }
            dessin.DrawImage(prete, cadre);
            dessin.Pop();
        }
    }

    /// <summary>
    /// Un semis d'étoiles IMMOBILES, tout petit clin d'œil au ciel derrière la
    /// page. Chaque étoile a sa propre couleur plus ou moins transparente : passer par
    /// PushOpacity créait 90 calques grands comme la fenêtre, soit près d'une seconde
    /// de calcul par dessin sans carte graphique (14 ms maintenant).
    /// </summary>
    public class SemisEtoiles : FrameworkElement {
        public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(nameof(Couleur), typeof(Brush), typeof(SemisEtoiles),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Couleur { get => (Brush)GetValue(CouleurProperty); set => SetValue(CouleurProperty, value); }

        protected override void OnRender(DrawingContext dessin) {
            var couleur = (Couleur as SolidColorBrush)?.Color ?? Colors.White;
            var sort = new Random(12);   // toujours le même tirage : le même ciel chaque soir
            for (int i = 0; i < 90; i++) {
                double x = sort.NextDouble() * ActualWidth, y = Math.Pow(sort.NextDouble(), 1.5) * ActualHeight;
                double taille = 0.5 + Math.Pow(sort.NextDouble(), 4) * 1.0;
                var eclat = new SolidColorBrush(Color.FromArgb((byte)(couleur.A * (0.10 + sort.NextDouble() * 0.30)), couleur.R, couleur.G, couleur.B));
                eclat.Freeze();
                dessin.DrawEllipse(eclat, null, new Point(x, y), taille, taille);
            }
        }
    }
}
