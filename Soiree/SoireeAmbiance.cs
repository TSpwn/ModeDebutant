using ModeDebutant.Sequenceur;
using NINA.Astrometry;
using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Une ambiance : un jeu de couleurs pour toute la fenêtre. La disposition
    /// ne change pas. Pour en ajouter une : une palette de plus dans Theme/,
    /// et une ligne de plus dans SoireeVM.Ambiances.
    /// </summary>
    public class Ambiance : BaseINPC {
        private readonly Func<string> nom, phrase;

        public Ambiance(string palette, Func<string> nom, Func<string> phrase, string fond, string accent) {
            Palette = palette; this.nom = nom; this.phrase = phrase;
            Fond = Brosse(fond); Accent = Brosse(accent);
        }

        /// <summary>Le nom du fichier dans Theme/, sans « .xaml ». C'est lui qu'on garde dans le profil.</summary>
        public string Palette { get; }
        public string Nom => nom();
        public string Phrase => phrase();
        /// <summary>Les deux couleurs de la pastille d'aperçu.</summary>
        public Brush Fond { get; }
        public Brush Accent { get; }

        /// <summary>Le nom de la ligne pour un lecteur d'écran.</summary>
        public override string ToString() => Nom;

        internal void Retraduire() => RaisePropertyChanged(string.Empty);

        private static Brush Brosse(string couleur) {
            var brosse = new SolidColorBrush((Color)ColorConverter.ConvertFromString(couleur));
            brosse.Freeze();
            return brosse;
        }
    }

    // ======================================================================
    // L'ambiance choisie, et la course de la cible dans la nuit.
    // ======================================================================
    public partial class SoireeVM {

        public IReadOnlyList<Ambiance> Ambiances { get; } = new[] {
            new Ambiance("PaletteSoiree", () => Langue.T("Le ciel de l’heure"), () => Langue.T("Coucher de soleil, puis bleu nuit"), "#3152A0", "#FFC85C"),
            new Ambiance("PaletteGalerie", () => Langue.T("Galerie"), () => Langue.T("Bleu ardoise et vert"), "#475E8D", "#9BE15D"),
            new Ambiance("PaletteAtlasNoir", () => Langue.T("Atlas noir"), () => Langue.T("Fond noir, blanc adouci : doux pour les yeux"), "#000000", "#D4401B"),
            new Ambiance("PaletteAtlas", () => Langue.T("Atlas clair"), () => Langue.T("Pour le jour : il éblouit dans le noir"), "#E6EDF7", "#D4401B"),
        };

        /// <summary>L'ambiance choisie. Un nom inconnu dans le profil (version plus récente) : la première.</summary>
        public Ambiance AmbianceChoisie {
            get => ambianceChoisie ??= Ambiances.FirstOrDefault(a => a.Palette == SoireeLien.Ambiance) ?? Ambiances[0];
            set {
                if (value == null || value == AmbianceChoisie) { return; }
                ambianceChoisie = value;
                SoireeLien.Ambiance = value.Palette;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(Palette));
            }
        }
        private Ambiance ambianceChoisie;

        /// <summary>La palette à charger : celle de la vision de nuit passe avant l'ambiance.</summary>
        public string Palette => VisionNuit ? "PaletteNuit" : AmbianceChoisie.Palette;

        // ---- La course de la cible ----

        /// <summary>Hauteur de la cible choisie, un point toutes les 10 minutes depuis DebutBarre (null : pas de cible, ou lieu inconnu).</summary>
        public double[] HauteursCible { get; private set; }

        private (CibleTrouvee cible, DateTime debut, double? latitude, double? longitude) courseCalculee;

        /// <summary>Appelé à chaque rafraîchissement ; ne calcule que si la cible, la nuit ou le lieu a changé.</summary>
        private void SuivreCourseCible(CibleTrouvee cible) {
            var lieu = profil?.ActiveProfile?.AstrometrySettings;
            var demande = (cible, DebutBarre, lieu?.Latitude, lieu?.Longitude);
            if (courseCalculee == demande) { return; }
            courseCalculee = demande;
            double[] course = null;
            bool lieuConnu = lieu != null && (Math.Abs(lieu.Latitude) > 0.001 || Math.Abs(lieu.Longitude) > 0.001);
            if (cible?.Coordonnees != null && DebutBarre != default && lieuConnu) {
                try {
                    double sideral = AstroUtil.GetLocalSiderealTime(DebutBarre, lieu.Longitude);
                    course = CourseDansLaNuit(cible.Coordonnees.RADegrees, cible.Coordonnees.Dec, sideral, lieu.Latitude);
                } catch (Exception ex) { Logger.Warning("Mode Débutant : course de la cible - " + ex.Message); }
            }
            HauteursCible = course;
            RaisePropertyChanged(nameof(HauteursCible));
        }

        /// <summary>144 hauteurs, une toutes les 10 minutes à partir de l'heure sidérale donnée.</summary>
        public static double[] CourseDansLaNuit(double raDegres, double decDegres, double tempsSideralHeures, double latitude) {
            var hauteurs = new double[144];
            for (int i = 0; i < hauteurs.Length; i++) {
                Calculs.HauteurAzimut(raDegres, decDegres, tempsSideralHeures + Calculs.HeuresSideralesParHeure * i / 6.0, latitude, out hauteurs[i], out _);
            }
            return hauteurs;
        }
    }
}
