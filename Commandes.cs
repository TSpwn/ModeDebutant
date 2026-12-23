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
                Notification.ShowError(Langue.T("Mode Débutant : ") + MessageErreur.Pour(ex));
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
                Notification.ShowError(Langue.T("Mode Débutant : ") + MessageErreur.Pour(ex));
            }
        }
    }

    /// <summary>
    /// Fabrique un minuteur d'écran : il « tique » sur le fil d'interface
    /// de N.I.N.A., ce qui permet de toucher l'affichage sans précaution.
    ///
    /// ⚠ Pourquoi ne pas écrire simplement « new DispatcherTimer() » ?
    /// Parce qu'un DispatcherTimer s'attache au fil qui le CRÉE. Or
    /// N.I.N.A. construit les panneaux des plugins pendant son écran de
    /// démarrage, sur un fil de travail qui n'affiche rien : un minuteur
    /// créé là ne tique JAMAIS, sans aucune erreur. Le panneau restait
    /// alors figé sur son état d'ouverture (caméra « non connectée »,
    /// monture jamais mise à jour, surveillance de la série muette).
    /// On le rattache donc explicitement au fil d'interface.
    /// </summary>
    public static class MinuteurEcran {

        public static System.Windows.Threading.DispatcherTimer Demarrer(string nom, TimeSpan intervalle, Action tic) {
            var filInterface = System.Windows.Application.Current?.Dispatcher
                ?? System.Windows.Threading.Dispatcher.CurrentDispatcher;

            var minuteur = new System.Windows.Threading.DispatcherTimer(
                System.Windows.Threading.DispatcherPriority.Background, filInterface) {
                Interval = intervalle
            };

            // Une ligne au journal au premier tic : la preuve qu'il tourne
            bool premierTic = true;
            minuteur.Tick += (s, e) => {
                if (premierTic) {
                    premierTic = false;
                    Logger.Info("Mode Debutant : minuteur d'ecran '" + nom + "' actif");
                }
                tic();
            };
            minuteur.Start();

            Logger.Info("Mode Debutant : minuteur d'ecran '" + nom + "' cree "
                + (filInterface.CheckAccess() ? Langue.T("sur le fil d'interface") : Langue.T("hors du fil d'interface, rattache a celui-ci")));
            return minuteur;
        }
    }
}
