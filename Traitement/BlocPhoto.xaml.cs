using NINA.Core.Utility;
using System;
using System.Windows;
using System.Windows.Controls;

namespace ModeDebutant.Traitement {

    /// <summary>Le bloc « Obtenir ma photo » : voir BlocPhoto.xaml.</summary>
    public partial class BlocPhoto : UserControl {

        public static readonly DependencyProperty NuitProperty = DependencyProperty.Register(nameof(Nuit), typeof(bool), typeof(BlocPhoto), new PropertyMetadata(false));
        /// <summary>Vision de nuit : l'image finie s'affiche en rouge sombre, pour ne pas éblouir.</summary>
        public bool Nuit { get => (bool)GetValue(NuitProperty); set => SetValue(NuitProperty, value); }

        public BlocPhoto() {
            InitializeComponent();
            Loaded += (s, e) => PrendreLesCouleurs();
        }

        /// <summary>
        /// Dans « Ma soirée », la fenêtre fournit déjà les couleurs (et les change
        /// la nuit) : on les garde. Dans un panneau de N.I.N.A., personne ne les
        /// fournit : on prend celles déduites du thème de N.I.N.A.
        /// </summary>
        private void PrendreLesCouleurs() {
            if (TryFindResource("Md.Accent") != null) { return; }
            try {
                Resources.MergedDictionaries.Add(Palette("PaletteNina"));
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : couleurs de N.I.N.A. illisibles, on prend celles de Ma soiree : " + ex.Message);
                Resources.MergedDictionaries.Add(Palette("PaletteSoiree"));
            }
        }

        private static ResourceDictionary Palette(string nom) =>
            new ResourceDictionary { Source = new Uri("pack://application:,,,/ModeDebutant;component/Theme/" + nom + ".xaml") };
    }
}
