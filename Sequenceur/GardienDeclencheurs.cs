using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Sequencer;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Écoute des instructions et des déclencheurs de N.I.N.A., et les met au
    /// repos quand ils échouent (la règle est dans GardeFou). « Au repos » =
    /// l'état DISABLED de N.I.N.A., celui du bouton « désactiver » du
    /// séquenceur avancé : le déclencheur est sauté, la série continue.
    /// </summary>
    public sealed class GardienDeclencheurs {

        private readonly GardeFou garde;
        private readonly Func<DateTime> horloge;
        private readonly Action<DecisionGarde> apresEchec;
        private readonly Action apresReussite;
        private readonly Action signeDeVie;
        private readonly List<ISequenceEntity> endormables = new List<ISequenceEntity>();
        private readonly List<INotifyPropertyChanged> ecoutes = new List<INotifyPropertyChanged>();
        private readonly object verrou = new object();
        private bool auRepos;
        private bool reposDemande;   // mis au repos exprès : la fin d'une pause ne le réveille pas

        /// <summary>true dès qu'une des instructions a commencé à travailler.</summary>
        public bool ADejaTravaille { get; private set; }

        /// <summary>On n'essaie plus de la nuit.</summary>
        public bool ARenonce => garde.Abandonne;

        /// <summary>true pendant qu'une des instructions travaille (pour l'écran).</summary>
        public bool EnTravail { get; private set; }

        public GardienDeclencheurs(GardeFou garde, Action<DecisionGarde> apresEchec, Action apresReussite, Action signeDeVie, Func<DateTime> horloge = null) {
            this.garde = garde;
            this.apresEchec = apresEchec;
            this.apresReussite = apresReussite;
            this.signeDeVie = signeDeVie;
            this.horloge = horloge ?? (() => DateTime.UtcNow);
        }

        /// <param name="endormable">true pour un déclencheur (il peut se
        /// répéter), false pour l'instruction du départ (elle ne sert qu'une fois).</param>
        public void Surveiller(ISequenceEntity element, bool endormable) {
            if (endormable) { endormables.Add(element); }
            if (element is INotifyPropertyChanged bavard) {
                bavard.PropertyChanged += QuandEtatChange;
                ecoutes.Add(bavard);
            }
        }

        /// <summary>Fin de la série : on n'écoute plus rien.</summary>
        public void Liberer() {
            foreach (var bavard in ecoutes) { bavard.PropertyChanged -= QuandEtatChange; }
            ecoutes.Clear();
            EnTravail = false;
            lock (verrou) { endormables.Clear(); auRepos = false; reposDemande = false; }
        }

        // (Fil de la séquence, pas celui de l'écran.)
        private void QuandEtatChange(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(ISequenceEntity.Status) || !(sender is ISequenceEntity element)) { return; }
            try {
                EnTravail = element.Status == SequenceEntityStatus.RUNNING;
                switch (element.Status) {
                    case SequenceEntityStatus.RUNNING:
                        ADejaTravaille = true;
                        signeDeVie?.Invoke();
                        break;
                    case SequenceEntityStatus.FINISHED:
                        signeDeVie?.Invoke();
                        garde.Reussite();
                        apresReussite?.Invoke();
                        break;
                    case SequenceEntityStatus.FAILED:
                        signeDeVie?.Invoke();
                        var decision = garde.Echec(horloge());
                        if (decision != DecisionGarde.Continuer) { Endormir(); }
                        apresEchec?.Invoke(decision);
                        break;
                    case SequenceEntityStatus.CREATED:
                        // N.I.N.A. remet parfois tout à neuf : un déclencheur
                        // mis au repos doit y rester jusqu'à la fin de la pause
                        lock (verrou) {
                            if (auRepos && endormables.Contains(element)) { element.Status = SequenceEntityStatus.DISABLED; }
                        }
                        break;
                }
            } catch (Exception ex) {
                Logger.Error(ex);   // surveiller ne doit jamais gêner la série
            }
        }

        private void Endormir() {
            lock (verrou) {
                auRepos = true;
                foreach (var element in endormables) { element.Status = SequenceEntityStatus.DISABLED; }
            }
        }

        /// <summary>Appelé toutes les 2 secondes : la pause est-elle finie ?</summary>
        public bool ReveillerSiPret() {
            if (reposDemande || !garde.PauseFinie(horloge())) { return false; }
            Lever();
            return true;
        }

        /// <summary>La série se termine : plus rien à lancer avant la dernière
        /// photo (une mise au point ferait perdre dix minutes pour rien).</summary>
        public void MettreAuRepos() {
            reposDemande = true;
            Endormir();
        }

        /// <summary>
        /// Réveil immédiat, sans attendre la fin de la pause : les étoiles
        /// sont revenues, ou l'utilisateur a rajouté des photos. Sans effet
        /// si on avait renoncé pour la nuit.
        /// </summary>
        public void Reveiller() {
            reposDemande = false;
            garde.Pardonner();
            if (!garde.Abandonne) { Lever(); }
        }

        private void Lever() {
            lock (verrou) {
                auRepos = false;
                foreach (var element in endormables) {
                    if (element.Status == SequenceEntityStatus.DISABLED) { element.Status = SequenceEntityStatus.CREATED; }
                }
            }
        }
    }
}
