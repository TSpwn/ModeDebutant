using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using NINA.Astrometry;
using System;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La taille des objets dans le cadre. Champ de référence : SV405CC et
    /// 135 mm, soit environ 490′ × 330′. Tailles de la base de N.I.N.A., en
    /// secondes d'arc.
    /// </summary>
    public class CadrageTests {

        private static readonly Tuple<double, double> Champ = Tuple.Create(488.0, 333.0);

        private static DeepSkyObject Objet(double secondes) =>
            new DeepSkyObject("X", new Coordinates(10, 40, Epoch.J2000, Coordinates.RAType.Degrees), null) { Size = secondes };

        [FactAvecNina]
        public void Les_tailles_de_nina_sont_en_secondes_d_arc() =>
            Assert.Equal(10.8, SequenceurDockableVM.TailleArcmin(Objet(648)).Value, 3);

        [FactAvecNina]
        public void Une_taille_inconnue_reste_inconnue() =>
            Assert.Null(SequenceurDockableVM.TailleArcmin(new DeepSkyObject("X", new Coordinates(10, 40, Epoch.J2000, Coordinates.RAType.Degrees), null)));

        [TheoryAvecNina]
        [InlineData(648, "minuscule")]      // M 51
        [InlineData(5700, "belle taille")]  // M 44
        [InlineData(11340, "remplit")]      // M 31
        [InlineData(24000, "déborde")]
        public void Le_conseil_correspond_a_la_vraie_taille(double secondes, string attendu) =>
            Assert.Contains(attendu, SequenceurDockableVM.AnnoterCadre(SequenceurDockableVM.TailleArcmin(Objet(secondes)), Champ));

        [Theory]
        [InlineData("Settling 0 s / 1 s", "On laisse la monture se stabiliser…")]
        [InlineData("Capturing new image to solve...", "Photo du ciel…")]
        [InlineData("Solving image...", "Lecture des étoiles…")]
        [InlineData("Plate solve failed. Retrying...", "Ciel non reconnu : nouvel essai")]
        [InlineData("Something new", "Something new")]
        [InlineData("  ", "")]
        public void Les_etapes_de_TPPA_sont_dites_en_clair(string phrase, string attendu) =>
            Assert.Equal(attendu, EtapesTppa.EnClair(phrase));
    }
}
