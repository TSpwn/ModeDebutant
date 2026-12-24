using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Camera;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.Sequencer.Utility;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    /// <summary>Les alertes sur le téléphone (ntfy).</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Alertes sur le téléphone (service gratuit ntfy.sh, sans compte)
        //
        // Principe : l'utilisateur installe l'application « ntfy » sur son
        // téléphone et s'abonne à un canal (un simple nom). Le plugin envoie
        // alors ses alertes par une requête web sur ce canal : série lancée,
        // photo douteuse, série terminée, erreur. Tout échec est silencieux :
        // les alertes sont un bonus, jamais un blocage.
        // ------------------------------------------------------------------

        private static readonly HttpClient clientWeb = CreerClientWeb();

        private static HttpClient CreerClientWeb() {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CarteDeVisite.PourInternet);
            return client;
        }

        /// <summary>Interrupteur principal des alertes téléphone.</summary>
        public bool AlerteTelActive {
            get => reglages.GetValueBoolean(nameof(AlerteTelActive), false);
            set { reglages.SetValueBoolean(nameof(AlerteTelActive), value); RaisePropertyChanged(); }
        }

        /// <summary>
        /// Le nom du canal ntfy. Généré une fois avec un suffixe aléatoire
        /// (les canaux ntfy sont publics : un nom devinable = des curieux).
        /// </summary>
        public string CanalNtfy {
            get {
                var canal = reglages.GetValueString(nameof(CanalNtfy), "");
                if (string.IsNullOrWhiteSpace(canal)) {
                    canal = "nina-debutant-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    reglages.SetValueString(nameof(CanalNtfy), canal);
                }
                return canal;
            }
            set { reglages.SetValueString(nameof(CanalNtfy), value); RaisePropertyChanged(); }
        }

        /// <summary>Petit retour sous le bouton « Tester » (envoyée / échec).</summary>
        public string MessageAlerteTel { get; private set; } = "";

        public ICommand TesterAlerteCommand { get; }

        private async Task TesterAlerte() {
            MessageAlerteTel = Langue.T("Envoi de la notification d'essai…");
            RaisePropertyChanged(nameof(MessageAlerteTel));
            bool reussi = await EnvoyerVersNtfy(Langue.T("Essai reussi"),
                Langue.T("🎉 Les alertes du Mode Débutant fonctionnent ! Vous recevrez ici les nouvelles de vos séries de photos."), false);
            MessageAlerteTel = reussi
                ? Langue.T("✅ Notification envoyée — elle doit apparaître sur votre téléphone dans les secondes qui viennent.")
                : Langue.T("⚠ Échec de l'envoi. Vérifiez votre connexion Internet et le nom du canal (lettres, chiffres et tirets uniquement).");
            RaisePropertyChanged(nameof(MessageAlerteTel));
        }

        /// <summary>Le titre de la dernière alerte demandée, même téléphone éteint (pour les tests).</summary>
        internal string DerniereAlerte { get; private set; } = "";

        /// <summary>Envoie une alerte si l'interrupteur est activé (échec silencieux).</summary>
        internal async void EnvoyerAlerte(string titre, string texte, bool urgente = false) {
            DerniereAlerte = titre;
            if (!AlerteTelActive) { return; }
            // async void : sans ce filet, une coupure réseau (fréquente sur un
            // site d'observation) remonterait jusqu'à N.I.N.A. et le ferait tomber.
            try { await EnvoyerVersNtfy(titre, texte, urgente); } catch (Exception ex) { ErreurIgnoree.Noter("envoyer une alerte sur le téléphone", ex); }
        }

        /// <summary>
        /// L'alerte de lancement, avec accusé de réception affiché dans la
        /// ligne d'infos de la série : « 📱 alerte envoyée ✔ » = la chaîne
        /// téléphone fonctionne, vous pouvez quitter le poste tranquille.
        /// </summary>
        private async Task ConfirmerAlerteLancement(string texte) {
            bool envoyee = await EnvoyerVersNtfy(Langue.T("Serie lancee"), texte, false);
            NotesSerie += envoyee
                ? Langue.T(" · 📱 alerte envoyée ✔")
                : Langue.T(" · ⚠ alerte téléphone NON partie (Internet ? canal ?)");
            RaisePropertyChanged(nameof(NotesSerie));
        }

        /// <summary>
        /// L'appel web vers ntfy.sh. Le titre reste sans accents ni emoji
        /// (il voyage dans un en-tête HTTP, qui n'aime que l'ASCII) ; tout le
        /// français et les emojis vont dans le corps du message.
        /// </summary>
        private async Task<bool> EnvoyerVersNtfy(string titre, string texte, bool urgente) {
            var canal = CanalNtfy?.Trim();
            if (string.IsNullOrEmpty(canal)) { return false; }
            try {
                using var demande = new HttpRequestMessage(HttpMethod.Post, "https://ntfy.sh/" + Uri.EscapeDataString(canal)) {
                    Content = new StringContent(texte, System.Text.Encoding.UTF8)
                };
                demande.Headers.TryAddWithoutValidation("Title", titre);
                demande.Headers.TryAddWithoutValidation("Priority", urgente ? "high" : "default");
                demande.Headers.TryAddWithoutValidation("Tags", urgente ? "warning" : "telescope");
                var reponse = await clientWeb.SendAsync(demande);
                if (!reponse.IsSuccessStatusCode) {
                    Logger.Warning("Mode Débutant : le service d'alertes a refusé le message (code " + (int)reponse.StatusCode + ")");
                }
                return reponse.IsSuccessStatusCode;
            } catch (Exception ex) {
                ErreurIgnoree.Noter("joindre le service d'alertes du téléphone", ex);
                return false; // pas d'Internet, service en panne... tant pis
            }
        }

        // Panneau rangé du côté "outils" de l'onglet imagerie
        public override bool IsTool => true;
    }
}
