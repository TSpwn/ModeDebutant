using NINA.Core.Utility;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace ModeDebutant {

    // ----------------------------------------------------------------------
    // Ranger derrière soi.
    //
    // Quand N.I.N.A. se ferme, il prévient chaque plugin (« Teardown »).
    // Un plugin qui laisse un minuteur tourner, ou qui reste abonné aux
    // nouvelles de N.I.N.A., peut être rappelé alors que tout est déjà
    // démonté. Chaque écran a donc une méthode Fermer() ; SoireeLien les
    // appelle toutes, et ModeDebutantPlugin.Teardown() donne le signal.
    // ----------------------------------------------------------------------

    /// <summary>
    /// Le « jeton d'arrêt » (CancellationTokenSource) d'un travail en cours :
    /// l'arrêter, le remplacer, le libérer, sans jamais lever d'erreur s'il
    /// n'existe pas ou s'il a déjà été libéré.
    /// </summary>
    public static class Annulation {

        /// <summary>Demande l'arrêt. Le travail libère lui-même son jeton en finissant.</summary>
        public static void Arreter(CancellationTokenSource source) {
            try {
                source?.Cancel();
            } catch (ObjectDisposedException) {
                // le travail venait de finir : il n'y a plus rien à arrêter
            } catch (Exception ex) {
                // Cancel() prévient ceux qui écoutaient : l'un d'eux s'est plaint
                Logger.Warning("Mode Debutant : annulation - " + ex.Message);
            }
        }

        /// <summary>Arrête et libère l'ancien jeton, et en donne un neuf (qui expire après « delai », s'il est donné).</summary>
        public static CancellationTokenSource Remplacer(CancellationTokenSource ancien, TimeSpan? delai = null) {
            Fermer(ref ancien);
            return delai.HasValue ? new CancellationTokenSource(delai.Value) : new CancellationTokenSource();
        }

        /// <summary>Arrête, libère et oublie.</summary>
        public static void Fermer(ref CancellationTokenSource source) {
            var ancien = source;
            source = null;
            Arreter(ancien);
            ancien?.Dispose();
        }
    }

    /// <summary>
    /// Être prévenu que N.I.N.A. va se fermer, AVANT qu'il débranche le matériel.
    ///
    /// « Teardown » arrive trop tard pour parler à une monture : N.I.N.A. la
    /// déconnecte d'abord. L'événement « Closing » de sa fenêtre aussi : il y est
    /// abonné avant nous. On écoute donc le message que Windows envoie à la
    /// fenêtre (WM_CLOSE) : le dernier arrivé est servi le premier.
    /// </summary>
    public static class AvantFermeture {
        private const int WM_CLOSE = 0x0010;

        /// <returns>false = la fenêtre n'existe pas encore pour Windows : à redemander.</returns>
        public static bool Prevenir(Window fenetre, Action travail) {
            var source = PresentationSource.FromVisual(fenetre) as System.Windows.Interop.HwndSource;
            if (source == null) { return false; }
            source.AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool traite) => {
                if (message == WM_CLOSE) {
                    Logger.Info("ModeDebutant : N.I.N.A. va se fermer");
                    FilInterface.Essayer("avant la fermeture", travail);
                }
                return IntPtr.Zero;     // N.I.N.A. fait ensuite comme d'habitude
            });
            return true;
        }
    }

    /// <summary>Le fil d'interface de N.I.N.A. : le seul qui a le droit de toucher aux écrans.</summary>
    public static class FilInterface {

        /// <summary>
        /// Fait le travail tout de suite si on est déjà sur le bon fil, sinon
        /// le lui confie. Une erreur va au journal, jamais à N.I.N.A.
        /// </summary>
        public static void Faire(string quoi, Action travail) {
            var fil = Application.Current?.Dispatcher;
            if (fil == null || fil.CheckAccess() || fil.HasShutdownStarted) { Essayer(quoi, travail); return; }
            fil.BeginInvoke(new Action(() => Essayer(quoi, travail)));
        }

        /// <summary>
        /// Pareil, en attendant que ce soit fait, mais pas plus de 2 secondes :
        /// à la fermeture, un plugin ne doit jamais retenir N.I.N.A.
        /// </summary>
        public static async Task FaireEtAttendre(string quoi, Action travail) {
            var fil = Application.Current?.Dispatcher;
            if (fil == null || fil.CheckAccess() || fil.HasShutdownStarted) { Essayer(quoi, travail); return; }
            var demande = fil.InvokeAsync(() => Essayer(quoi, travail), DispatcherPriority.Send);
            await Task.WhenAny(demande.Task, Task.Delay(TimeSpan.FromSeconds(2))).ConfigureAwait(false);
        }

        /// <summary>Une étape qui rate n'empêche pas les suivantes.</summary>
        public static void Essayer(string quoi, Action travail) {
            try {
                travail();
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : " + quoi + " - " + ex.Message);
            }
        }
    }
}
