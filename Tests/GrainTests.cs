using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Trouvé dans le vrai N.I.N.A. : bouchon en place, son détecteur « voit »
    /// des étoiles dans le grain de la photo. Le plugin ne doit pas le croire.
    /// </summary>
    public class GrainTests {
        private const int Largeur = 2400, Hauteur = 1800;

        [Fact]
        public async Task BouchonEnPlaceLesFaussesEtoilesDisparaissent() {
            // Plusieurs photos noires : le détecteur se trompe au moins une fois
            int avant = 0;
            for (int graine = 1; graine <= 4; graine++) {
                var pixels = PhotoNoire(graine);
                var vu = await Detecter(pixels);
                avant += vu.DetectedStars;
                Assert.Equal(0, AideImage.SansLeGrain(vu, pixels, Largeur, true).DetectedStars);
            }
            Assert.True(avant > 0, "le détecteur de N.I.N.A. ne se trompe plus : ce test ne prouve plus rien");
        }

        [Fact]
        public async Task LesVraiesEtoilesRestentToutes() {
            var pixels = PhotoNoire(7);
            var hasard = new Random(3);
            for (int n = 0; n < 60; n++) { Etoile(pixels, hasard.Next(60, Largeur - 60), hasard.Next(60, Hauteur - 60), 150 + 40 * n, 1.8); }
            var vu = await Detecter(pixels);
            Assert.True(vu.DetectedStars > 40);
            var garde = AideImage.SansLeGrain(vu, pixels, Largeur, true);
            Assert.InRange(garde.DetectedStars, 45, 60);
            Assert.InRange(garde.HFR, vu.HFR - 0.3, vu.HFR + 0.3);
        }

        [Fact]
        public void LeGrainIgnoreUnCielEclaireDUnCote() {
            var pixels = PhotoNoire(5);
            for (int i = 0; i < pixels.Length; i++) { pixels[i] += (ushort)(i % Largeur + (i % 2 == 0 ? 0 : 900)); }
            Assert.InRange(AideImage.Grain(pixels, Largeur), 11, 13);
        }

        [Fact]
        public void UneEtoileTresFloueEstGardee() {
            var vu = Analyse(new DetectedStar { HFR = 9, MaxBrightness = 520, Background = 500 }, new DetectedStar { HFR = 1.7, MaxBrightness = 515, Background = 500 });
            var garde = AideImage.SansLeGrain(vu, PhotoNoire(2), Largeur, true);
            Assert.Equal(1, garde.DetectedStars);
            Assert.Equal(9, garde.HFR);
        }

        [Fact]
        public void UnDetecteurSansDetailEstCruSurParole() {
            var vu = Analyse(new DetectedStar { HFR = 2 }, new DetectedStar { HFR = 2 });
            Assert.Same(vu, AideImage.SansLeGrain(vu, PhotoNoire(2), Largeur, true));
            Assert.Same(vu, AideImage.SansLeGrain(vu, null, 0, true));
        }

        private static StarDetectionAnalysis Analyse(params DetectedStar[] etoiles) =>
            new StarDetectionAnalysis { DetectedStars = etoiles.Length, HFR = etoiles.Average(e => e.HFR), StarList = etoiles.ToList() };

        /// <summary>Un dark : un niveau de base et du grain, rien d'autre.</summary>
        private static ushort[] PhotoNoire(int graine) {
            var hasard = new Random(graine);
            var pixels = new ushort[Largeur * Hauteur];
            for (int i = 0; i < pixels.Length; i++) {
                double g = Math.Sqrt(-2 * Math.Log(1 - hasard.NextDouble())) * Math.Cos(2 * Math.PI * hasard.NextDouble());
                pixels[i] = (ushort)(500 + 12 * g);
            }
            return pixels;
        }

        private static void Etoile(ushort[] pixels, int x, int y, double eclat, double taille) {
            for (int dy = -8; dy <= 8; dy++) {
                for (int dx = -8; dx <= 8; dx++) {
                    pixels[(y + dy) * Largeur + x + dx] += (ushort)(eclat * Math.Exp(-(dx * dx + dy * dy) / (2 * taille * taille)));
                }
            }
        }

        /// <summary>Le vrai détecteur, dans les réglages d'usine de N.I.N.A.</summary>
        private static async Task<StarDetectionAnalysis> Detecter(ushort[] pixels) {
            var image = new BaseImageData((ushort[])pixels.Clone(), Largeur, Hauteur, 16, true, new ImageMetaData(),
                Faux.De<IProfileService>(), new StarDetection(), new StarAnnotator());
            IRenderedImage rendu = image.RenderImage();
            rendu = await rendu.Debayer(true, true, SensorType.RGGB).Stretch(0.2, -2.8, true);
            var vu = await new StarDetection().Detect(rendu, rendu.Image.Format,
                new StarDetectionParams { Sensitivity = StarSensitivityEnum.High, NoiseReduction = NoiseReductionEnum.None }, null, CancellationToken.None);
            return new StarDetectionAnalysis { DetectedStars = vu.DetectedStars, HFR = vu.AverageHFR, StarList = vu.StarList };
        }
    }
}
