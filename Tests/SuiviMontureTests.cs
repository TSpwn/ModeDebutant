using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using System;
using System.Linq;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Remettre le suivi après un déparcage : une fois, et seulement
    /// si la monture peut suivre.</summary>
    public class SuiviMontureTests {

        private static (ITelescopeMediator monture, Factice envers) Monture(bool connectee, bool parquee, bool accepte = true) {
            var monture = Factice.Creer<ITelescopeMediator>();
            var envers = Factice.De(monture)
                .Repondre("GetInfo", _ => new TelescopeInfo { Connected = connectee, AtPark = parquee })
                .Repondre("SetTrackingMode", _ => accepte)
                .Repondre("SetTrackingEnabled", _ => accepte);
            return (monture, envers);
        }

        private static string[] Ordres(Factice envers) => envers.Appels.Where(a => a != "GetInfo").ToArray();

        [Fact]
        public void Suivi_remis_une_seule_fois_a_la_vitesse_des_etoiles() {
            var (monture, envers) = Monture(connectee: true, parquee: false);
            TrackingMode? vitesse = null;
            bool? marche = null;
            envers.Repondre("SetTrackingMode", a => { vitesse = (TrackingMode)a[0]; return true; });
            envers.Repondre("SetTrackingEnabled", a => { marche = (bool)a[0]; return true; });

            Assert.True(SuiviMonture.Remettre(monture, "essai"));

            Assert.Equal(TrackingMode.Sidereal, vitesse);
            Assert.True(marche);
            Assert.Equal(new[] { "SetTrackingMode", "SetTrackingEnabled" }, Ordres(envers));
        }

        [Theory]
        [InlineData(false, false)] // débranchée
        [InlineData(true, true)]   // encore parquée
        public void Aucun_ordre_a_une_monture_debranchee_ou_parquee(bool connectee, bool parquee) {
            var (monture, envers) = Monture(connectee, parquee);
            Assert.False(SuiviMonture.Remettre(monture, "essai"));
            Assert.Empty(Ordres(envers));
        }

        [Fact]
        public void Un_refus_est_dit_et_jamais_insiste() {
            var (monture, envers) = Monture(connectee: true, parquee: false, accepte: false);
            Assert.False(SuiviMonture.Remettre(monture, "essai"));
            Assert.Equal(2, Ordres(envers).Length);
        }

        [Fact]
        public void Une_panne_de_la_monture_n_arrete_pas_le_plugin() {
            var (monture, envers) = Monture(connectee: true, parquee: false);
            envers.Repondre("SetTrackingMode", _ => throw new InvalidOperationException("pilote en panne"));
            Assert.False(SuiviMonture.Remettre(monture, "essai"));
        }
    }
}
