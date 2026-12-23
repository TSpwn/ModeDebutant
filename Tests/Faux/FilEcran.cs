using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Un vrai fil d'écran, comme celui de N.I.N.A., mais sans fenêtre.
    /// Les panneaux du plugin y sont construits et cliqués : les retours
    /// d'attente (« await ») et les minuteurs y reviennent tout seuls, pendant
    /// que la série tourne sur un autre fil. C'est ce qui permet de voir les
    /// ennuis entre les deux.
    /// </summary>
    public sealed class FilEcran : IDisposable {
        private readonly Thread fil;
        private Dispatcher ecran;

        public FilEcran() {
            using var pret = new ManualResetEventSlim();
            fil = new Thread(() => {
                ecran = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(ecran));
                pret.Set();
                Dispatcher.Run();
            }) { IsBackground = true, Name = "Fil d'écran de test" };
            fil.SetApartmentState(ApartmentState.STA);
            fil.Start();
            pret.Wait();
        }

        public void Faire(Action action) => ecran.Invoke(action);
        public T Faire<T>(Func<T> action) => ecran.Invoke(action);

        /// <summary>Attend qu'une chose devienne vraie, sans bloquer l'écran.</summary>
        public async Task Attendre(Func<bool> condition, string quoi, int secondes = 15) {
            var montre = Stopwatch.StartNew();
            while (!Faire(condition)) {
                if (montre.Elapsed.TotalSeconds > secondes) {
                    throw new TimeoutException("Attendu en vain pendant " + secondes + " s : " + quoi);
                }
                await Task.Delay(5).ConfigureAwait(false);
            }
        }

        public void Dispose() {
            ecran.InvokeShutdown();
            fil.Join(2000);
        }
    }
}
