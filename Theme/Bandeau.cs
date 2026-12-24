using System;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ModeDebutant {

    /// <summary>
    /// Un message en couleur (« Suivi coupé », « Photo ratée »…). Il s'habille
    /// avec les styles Md.Bandeau et Md.Bandeau.Etroit de Socle.xaml.
    ///
    /// Pourquoi une classe : un simple ContentControl n'existe pas pour les
    /// lecteurs d'écran (Narrateur, NVDA). Ils ne pouvaient ni le trouver ni
    /// l'entendre changer. Ici, le bandeau se présente comme un texte, et
    /// prévient quand son message change.
    /// </summary>
    public class Bandeau : ContentControl {

        protected override AutomationPeer OnCreateAutomationPeer() => new PourLecteurDEcran(this);

        protected override void OnContentChanged(object ancien, object nouveau) {
            base.OnContentChanged(ancien, nouveau);
            if (!AAnnoncer(ancien as string, nouveau as string)) { return; }
            if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) { return; }
            // Une fois l'écran à jour : le bandeau vient peut-être d'apparaître
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged)));
        }

        /// <summary>
        /// Faut-il lire ce message à voix haute ? Pas si seuls les chiffres ont
        /// changé : « encore 42 s », « encore 41 s »… parlerait sans arrêt.
        /// </summary>
        public static bool AAnnoncer(string ancien, string nouveau) =>
            !string.IsNullOrWhiteSpace(nouveau) && SansChiffres(ancien) != SansChiffres(nouveau);

        private static string SansChiffres(string texte) => new string((texte ?? "").Where(c => !char.IsDigit(c)).ToArray());

        private sealed class PourLecteurDEcran : FrameworkElementAutomationPeer {
            public PourLecteurDEcran(Bandeau bandeau) : base(bandeau) { }
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
            protected override string GetClassNameCore() => nameof(Bandeau);
            /// <summary>Un danger coupe la parole au lecteur d'écran ; le reste attend son tour.</summary>
            protected override AutomationLiveSetting GetLiveSettingCore() =>
                Ton.GetCle(Owner) == "Danger" ? AutomationLiveSetting.Assertive : base.GetLiveSettingCore();
        }
    }
}
