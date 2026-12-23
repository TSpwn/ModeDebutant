using NINA.Image.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Compter les étoiles prend des secondes : jamais sur le fil de l'écran.</summary>
    public class AideImageTests {

        [Fact]
        public void Compter_les_etoiles_ne_fige_pas_l_ecran() {
            var rendu = Faux.De<IRenderedImage>();
            int filDuCalcul = 0, filDeLEcran = 0;
            using var calculFini = new ManualResetEventSlim();
            Faux.Derriere(rendu).Repondre("DetectStars", a => {
                filDuCalcul = Environment.CurrentManagedThreadId;
                calculFini.Set();
                return Task.FromResult(rendu);
            });
            // Un fil à part joue le rôle de l'écran : comme lui, il n'est pas dans la réserve de fils de .NET
            var ecran = new Thread(() => { filDeLEcran = Environment.CurrentManagedThreadId; _ = AideImage.CompterEtoiles(rendu); });
            ecran.Start();
            ecran.Join();
            Assert.True(calculFini.Wait(TimeSpan.FromSeconds(20)));
            Assert.NotEqual(filDeLEcran, filDuCalcul);
        }
    }
}
