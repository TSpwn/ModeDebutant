using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace ModeDebutant {

    // ----------------------------------------------------------------------
    // Les « commandes » : ce que WPF appelle quand on clique sur un bouton.
    // Communes aux deux panneaux (alignement polaire et séquenceur).
    //
    // Règle d'or : une exception qui s'échappe d'un clic fait tomber
    // N.I.N.A. tout entier — en pleine nuit, série en cours comprise.
    // Les deux commandes ci-dessous l'attrapent donc TOUJOURS : elle part
    // dans le journal de N.I.N.A. et s'affiche en notification.
    // ----------------------------------------------------------------------

    /// <summary>Commande WPF minimale pour une action instantanée.</summary>
    public class CommandeSimple : ICommand {
        private readonly Action action;

        public CommandeSimple(Action action) {
            this.action = action;
        }

        public event EventHandler CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object parameter) => true;

        public void Execute(object parameter) {
            try {
                action();
            } catch (Exception ex) {
                Logger.Error(ex);
                Notification.ShowError("Mode Débutant : " + ex.Message);
            }
        }
    }

    /// <summary>Commande WPF minimale pour une action qui prend du temps
    /// (recherche, pointage, série de photos...).</summary>
    public class CommandeAsync : ICommand {
        private readonly Func<Task> action;

        public CommandeAsync(Func<Task> action) {
            this.action = action;
        }

        public event EventHandler CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object parameter) => true;

        // async void : c'est ici qu'une exception non rattrapée ferait
        // tomber N.I.N.A. — d'où le filet.
        public async void Execute(object parameter) {
            try {
                await action();
            } catch (Exception ex) {
                Logger.Error(ex);
                Notification.ShowError("Mode Débutant : " + ex.Message);
            }
        }
    }
}
