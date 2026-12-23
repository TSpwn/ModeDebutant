using System;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Ce que lit l'utilisateur quand N.I.N.A. et le plugin ne sont
    /// plus de la même génération.</summary>
    public class MessageErreurTests {
        [Fact]
        public void Un_plugin_d_une_autre_generation_est_annonce_clairement() {
            var message = MessageErreur.Pour(new MissingMethodException("Method not found: 'Void NINA...ctor'"));
            Assert.DoesNotContain("Method not found", message);
            Assert.Equal(message, MessageErreur.Pour(new TypeLoadException("Could not load type")));
        }

        [Fact]
        public void Une_erreur_ordinaire_garde_son_texte() =>
            Assert.Equal("caméra débranchée", MessageErreur.Pour(new InvalidOperationException("caméra débranchée")));
    }
}
