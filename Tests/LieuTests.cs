using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Un N.I.N.A. tout neuf est à 0°, 0°, en plein océan : « Ma soirée » ne
    /// doit pas annoncer d'heures de nuit fausses, mais proposer de vous
    /// localiser, et tout remettre d'aplomb dès que le lieu est connu (0.9.11).
    /// </summary>
    [Collection("Écrans")]
    public class LieuTests {

        private const string Quebec = @"{""latitude"":46.8,""longitude"":-71.2,""city"":""Québec""}";

        /// <summary>Un seul N.I.N.A. pour les trois écrans : le lieu écrit par l'un est lu par les autres.</summary>
        private static SoireeVM Ouvrir(BancSequenceur seq, BancAlignement al) {
            void Ecrire(string ordre, Action<double> poser) => al.Profils.Repondre(ordre, a => {
                poser((double)a[0]);
                al.Profils.Declencher("LocationChanged", null, EventArgs.Empty);
                Faux.Derriere(seq.FauxProfils).Declencher("LocationChanged", null, EventArgs.Empty);
                return null;
            });
            Ecrire("ChangeLatitude", v => al.Profil.AstrometrySettings.Latitude = seq.Profil.AstrometrySettings.Latitude = v);
            Ecrire("ChangeLongitude", v => al.Profil.AstrometrySettings.Longitude = seq.Profil.AstrometrySettings.Longitude = v);
            Ecrire("ChangeElevation", v => al.Profil.AstrometrySettings.Elevation = seq.Profil.AstrometrySettings.Elevation = v);
            return new SoireeVM(al.VM, seq.VM, seq.FausseCamera, seq.FausseMonture, seq.FauxProfils);
        }

        /// <summary>Une application WPF le temps du test : sans elle, le calcul de la nuit n'arrive jamais à l'écran.</summary>
        private static async Task AvecEcran(double latitude, double longitude, Func<BancSequenceur, BancAlignement, SoireeVM, Task> essai) {
            using var fil = new FilEcran();
            fil.Faire(EcransTests.OuvrirApplication);
            try {
                using var al = new BancAlignement(fil);
                using var seq = new BancSequenceur(latitude, longitude, ecran: fil);
                al.Profil.AstrometrySettings.Latitude = latitude;
                al.Profil.AstrometrySettings.Longitude = longitude;
                var soiree = fil.Faire(() => Ouvrir(seq, al));
                try { await essai(seq, al, soiree); } finally { fil.Faire(() => { soiree.Fermer(); }); }
            } finally {
                fil.Faire(EcransTests.FermerApplication);
            }
        }

        private static readonly MethodInfo Soleil = typeof(SequenceurDockableVM).GetMethod("AltitudeSoleil", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        private static double AltitudeSoleil(DateTime t, double latitude, double longitude, double altitude) =>
            (double)Soleil.Invoke(null, new object[] { t, latitude, longitude, altitude });

        private static void VerifierNuit(SoireeVM soiree, double latitude, double longitude, double altitude) {
            Assert.False(soiree.LieuNonRegle);
            Assert.StartsWith("Nuit noire de ", soiree.NuitTexte);
            Assert.NotEqual("Lieu non réglé", soiree.NuitEtatTexte);
            var attendues = Enumerable.Range(0, 144).Select(i => AltitudeSoleil(soiree.DebutBarre.AddMinutes(10 * i), latitude, longitude, altitude));
            Assert.Equal(attendues, soiree.AltitudesSoleil);
        }

        [FactAvecCiel]
        public Task Sans_lieu_aucune_heure_de_nuit_puis_les_bonnes_apres_Me_localiser() => AvecEcran(0, 0, async (seq, al, soiree) => {
            // Le calcul de la Lune est revenu : c'est là que les heures fausses arrivaient
            await seq.Ecran.Attendre(() => soiree.LuneTexte != "", "la Lune");
            seq.Ecran.Faire(() => {
                Assert.True(soiree.LieuNonRegle);
                Assert.Equal("Lieu non réglé", soiree.NuitEtatTexte);
                Assert.DoesNotContain(" h ", soiree.NuitTexte);
                Assert.Null(soiree.AltitudesSoleil);
                Assert.Contains(soiree.Soucis, s => s.Texte.Contains("Me localiser"));

                soiree.MeLocaliserCommand.Execute(null);
                soiree.MeLocaliserCommand.Execute(null);   // un double clic ne cherche qu'une fois
                Assert.True(soiree.MaterielOuvert);
                Assert.True(al.VM.LocalisationEnCours);
            });
            Assert.Equal(1, al.Internet.Questions("ipapi.co"));

            al.Internet.Repondre("ipapi.co", Quebec);
            await seq.Ecran.Attendre(() => al.Internet.Questions("elevation") == 1, "la question de l'altitude");
            al.Internet.Repondre("elevation", @"{""elevation"":[98]}");
            await seq.Ecran.Attendre(() => !al.VM.LocalisationEnCours && soiree.AltitudesSoleil != null
                && soiree.NuitTexte.StartsWith("Nuit noire") && seq.Profil.AstrometrySettings.Elevation == 98, "les heures de la nuit");
            await seq.Ecran.Attendre(() => soiree.AltitudesSoleil[0] == AltitudeSoleil(soiree.DebutBarre, 46.8, -71.2, 98), "la nuit de Québec");
            seq.Ecran.Faire(() => {
                VerifierNuit(soiree, 46.8, -71.2, 98);
                Assert.Contains("Québec", al.VM.MessagePosition);
            });
        });

        [Fact]
        public Task Internet_ne_repond_pas_rien_ne_change_et_on_peut_recommencer() => AvecEcran(0, 0, async (seq, al, soiree) => {
            seq.Ecran.Faire(() => soiree.MeLocaliserCommand.Execute(null));
            al.Internet.Repondre("ipapi.co", @"{""error"":true}");
            await seq.Ecran.Attendre(() => !al.VM.LocalisationEnCours, "la fin de la recherche");
            seq.Ecran.Faire(() => {
                Assert.StartsWith("⚠ Localisation impossible", al.VM.MessagePosition);
                Assert.True(soiree.LieuNonRegle);
                Assert.Equal(0, seq.Profil.AstrometrySettings.Latitude);
                soiree.MeLocaliserCommand.Execute(null);
            });
            Assert.Equal(2, al.Internet.Questions("ipapi.co"));
        });

        [FactAvecCiel]
        public Task Un_lieu_deja_regle_s_affiche_comme_avant() => AvecEcran(48.8, 2.3, async (seq, al, soiree) => {
            await seq.Ecran.Attendre(() => soiree.AltitudesSoleil != null, "les heures de la nuit");
            seq.Ecran.Faire(() => VerifierNuit(soiree, 48.8, 2.3, 0));
        });

        [Theory]
        [InlineData(0, 0, true)]
        [InlineData(0, 9.4, false)]     // Libreville : presque sur l'équateur
        [InlineData(51.5, 0, false)]    // Greenwich
        public void Seul_le_zero_zero_veut_dire_oublie(double latitude, double longitude, bool sansLieu) =>
            Assert.Equal(sansLieu, Calculs.SansLieu(latitude, longitude));
    }
}
