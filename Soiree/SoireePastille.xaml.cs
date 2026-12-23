using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// La pastille : voir SoireePastille.xaml. Elle « appartient » à la
    /// fenêtre de N.I.N.A. (propriété Owner, posée par SoireeFenetre) :
    /// Windows la garde ainsi juste au-dessus de N.I.N.A. — et seulement de
    /// N.I.N.A. —, la réduit et la ferme avec lui.
    /// </summary>
    public partial class SoireePastille : Window {

        private readonly Action renvoyer;
        private bool deplacee;

        public SoireePastille(SoireeVM cerveau, Action renvoyer) {
            this.renvoyer = renvoyer;
            InitializeComponent();
            DataContext = cerveau;
            MouseLeftButtonDown += QuandOnAppuie;

            // Les couleurs suivent la vision de nuit, comme la grande fenêtre
            Resources.MergedDictionaries[0] = SoireeFenetre.Palette(cerveau.Palette);
            PropertyChangedEventHandler quandCaChange = (s, e) => {
                if (e.PropertyName == nameof(SoireeVM.Palette)) { Resources.MergedDictionaries[0] = SoireeFenetre.Palette(cerveau.Palette); }
            };
            cerveau.PropertyChanged += quandCaChange;
            Closed += (s, e) => cerveau.PropertyChanged -= quandCaChange;
        }

        /// <summary>Affiche la pastille dans le coin bas-droit de N.I.N.A., en fondu.</summary>
        public void MontrerPres(Window nina) {
            if (!deplacee) { PlacerDansLeCoin(nina); }
            Opacity = 0;
            Show();
            if (!deplacee) { PlacerDansLeCoin(nina); }   // la taille réelle n'est connue qu'une fois affichée
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        }

        /// <summary>Reste dans le coin de N.I.N.A. quand on le déplace ou l'agrandit.</summary>
        public void Suivre(Window nina) {
            if (!deplacee) { PlacerDansLeCoin(nina); }
        }

        private void PlacerDansLeCoin(Window nina) {
            try {
                // GetWindowRect répond en pixels ; WPF compte en « points »
                // (1 point = 1 pixel à 100 %, 1,5 pixel à 150 %…) : on convertit.
                if (!SoireeFenetre.GetWindowRect(new WindowInteropHelper(nina).Handle, out SoireeFenetre.RECT r)) { return; }
                var source = PresentationSource.FromVisual(nina);
                Matrix versPoints = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                Point coin = versPoints.Transform(new Point(r.Right, r.Bottom));
                double largeur = ActualWidth > 0 ? ActualWidth : 290, hauteur = ActualHeight > 0 ? ActualHeight : 84;
                double gauche = coin.X - largeur - 18, haut = coin.Y - hauteur - 46;
                if (double.IsNaN(Left) || Math.Abs(Left - gauche) > 0.5) { Left = gauche; }
                if (double.IsNaN(Top) || Math.Abs(Top - haut) > 0.5) { Top = haut; }
            } catch (Exception ex) { /* tant pis : Windows choisira la place */ ErreurIgnoree.Noter("placer la pastille à l'écran", ex); }
        }

        /// <summary>
        /// Un appui sert à deux choses : déplacer (si la souris bouge) ou
        /// cliquer (si elle ne bouge pas). DragMove rend la main au
        /// relâchement : il suffit de comparer la place avant et après.
        /// </summary>
        private void QuandOnAppuie(object sender, MouseButtonEventArgs e) {
            if (Croix.IsMouseOver) {
                renvoyer();
                Hide();
                return;
            }
            double gauche = Left, haut = Top;
            try { DragMove(); } catch (InvalidOperationException) { }
            if (Math.Abs(Left - gauche) > 3 || Math.Abs(Top - haut) > 3) {
                deplacee = true;
            } else {
                SoireeLien.Ouvrir();
            }
        }
    }
}
