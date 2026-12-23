using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Les ambiances (couleurs de la fenêtre), le ciel du décor et la course de la cible.</summary>
    [Collection("Écrans")]
    public class AmbiancesTests {

        private static readonly DateTime Midi = new DateTime(2026, 10, 14, 12, 0, 0);

        [Theory]
        [InlineData(20, 1)]      // plein jour
        [InlineData(-6, 1)]      // le Soleil vient de se coucher
        [InlineData(-9, 0.5)]    // entre les deux : un mélange
        [InlineData(-12, 0)]
        [InlineData(-40, 0)]     // pleine nuit
        public void Le_ciel_passe_du_soir_a_la_nuit(double soleil, double part) =>
            Assert.Equal(part, CielVivant.PartDuSoir(Enumerable.Repeat(soleil, 144).ToArray(), Midi, Midi.AddHours(7)), 6);

        [Fact]
        public void Sans_rien_savoir_du_Soleil_le_decor_est_celui_de_la_nuit() {
            Assert.Equal(0, CielVivant.PartDuSoir(null, Midi, Midi));
            Assert.Equal(0, CielVivant.PartDuSoir(new double[144], default, Midi));
            Assert.Equal(0, CielVivant.PartDuSoir(new double[144], Midi, Midi.AddDays(2)));   // hors de la journée connue
        }

        [Fact]
        public void La_course_culmine_quand_la_cible_passe_au_meridien() {
            // Ascension droite 10,7° = 0,713 h ; on part 6 h (sidérales) avant
            var h = SoireeVM.CourseDansLaNuit(10.7, 41.3, 10.7 / 15 - 6, 45);
            Assert.Equal(144, h.Length);
            Assert.InRange(Array.IndexOf(h, h.Max()), 35, 37);      // 6 h plus tard : le 36e point
            Assert.InRange(h.Max(), 86, 86.4);                      // 90 - 45 + 41,3
        }

        [Fact]
        public void La_courbe_va_du_coucher_au_lever_du_Soleil() {
            var soleil = Enumerable.Range(0, 144).Select(i => i >= 40 && i <= 110 ? -10.0 : 10.0).ToArray();
            var (premier, dernier) = CourbeHauteur.Nuit(soleil, 144);
            Assert.InRange(premier, 38, 41);
            Assert.InRange(dernier, 109, 112);
            Assert.Equal((0, 143), CourbeHauteur.Nuit(null, 144));  // lieu inconnu : toute la journée
        }

        [Theory]
        [InlineData("GALXY", ApercuCible.Genre.Galaxie)]
        [InlineData("BRTNB", ApercuCible.Genre.Nebuleuse)]
        [InlineData("OPNCL", ApercuCible.Genre.Amas)]
        public void Le_catalogue_donne_le_genre(string code, ApercuCible.Genre genre) => Assert.Equal(genre, ApercuCible.Lire(code));

        [Fact]
        public void Un_code_inconnu_ne_plante_pas_et_a_un_dessin() {
            foreach (var code in new[] { null, "", "XXXXX" }) {
                var dessin = ApercuCible.Pour("Essai", ApercuCible.Lire(code));
                Assert.True(dessin.IsFrozen);     // dessiné à l'arrière-plan : il doit être figé
            }
        }

        [Fact]
        public void Toutes_les_palettes_ont_les_memes_couleurs() {
            using var fil = new FilEcran();
            fil.Faire(() => {
                var palettes = new[] { "PaletteSoiree", "PaletteGalerie", "PaletteAtlas", "PaletteAtlasNoir", "PaletteNuit" }.ToDictionary(n => n, n =>
                    new HashSet<string>(new ResourceDictionary { Source = new Uri("pack://application:,,,/ModeDebutant;component/Theme/" + n + ".xaml") }.Keys.Cast<object>().Select(c => c.ToString())));
                foreach (var p in palettes) {
                    Assert.Empty(palettes["PaletteSoiree"].Except(p.Value));
                    Assert.Empty(p.Value.Except(palettes["PaletteSoiree"]));
                }
            });
        }
    }
}
