using ModeDebutant.Soiree;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Un appareil jamais connecté : N.I.N.A. ne donne que son identifiant.</summary>
    public class NomsAppareilsTests {

        [Theory]
        [InlineData("SVBony_SV405CC", true, "SVBony SV405CC")]
        [InlineData("ASCOM.ExploreScientific.Telescope", false, "ASCOM.ExploreScientific.Telescope")]
        [InlineData("7f3c1a52-9d1e-4c0b-8a77-1f2e3d4c5b6a", true, "Caméra réseau (Alpaca) · 5b6a")]
        [InlineData("7f3c1a529d1e4c0b8a77", false, "Monture réseau (Alpaca) · 8a77")]
        public void Un_nom_lisible_meme_sans_connexion(string id, bool camera, string attendu) =>
            Assert.Equal(attendu, SoireeVM.NomDeSecours(id, camera));
    }
}
