using System;

namespace ModeDebutant.Sequenceur {

    /// <summary>Changer de profil N.I.N.A., et tout débrancher quand N.I.N.A. se ferme.</summary>
    public partial class SequenceurDockableVM {

        private void QuandLieuChange(object sender, EventArgs e) => _ = ChargerMeteo();

        /// <summary>
        /// Un autre profil : un autre lieu, un autre matériel, d'autres
        /// réglages. On oublie ce qui venait de l'ancien. Une série en cours,
        /// elle, garde sa cible : elle a déjà été lancée avec.
        /// </summary>
        private void QuandProfilChange(object sender, EventArgs e) =>
            FilInterface.Faire("changement de profil (séquenceur)", () => {
                OublierConfirmation();
                bool auRepos = (phase == Phase.Preparation || phase == Phase.Terminee) && !pointageEnCours;
                if (auRepos) {
                    dernierCentrageCible = "";  // centrée avec l'autre monture : à refaire
                    Resultats.Clear();          // calculés pour l'autre ciel
                    CibleChoisie = null;
                    MessageCible = "";
                }
                previsionsNuages = null;
                MeteoTexte = "";
                MeteoFrise = "";
                _ = ChargerMeteo();
                empreinteTableauBord = "";      // le prochain tic vérifiera tout
                derniersTextes.Clear();
                RaisePropertyChanged(string.Empty); // les réglages gardés dans le profil
            });

        /// <summary>N.I.N.A. se ferme : plus de minuteur, plus d'abonnement, plus de travail en cours.</summary>
        public void Fermer() {
            tableauBordMinuteur?.Stop();

            imagingMediator.ImagePrepared -= QuandImagePrete;
            imageSaveMediator.ImageSaved -= QuandImageEnregistree;
            profileService.LocationChanged -= QuandLieuChange;
            profileService.ProfileChanged -= QuandProfilChange;
            if (boucle != null) { boucle.PropertyChanged -= QuandProgression; }

            // Chaque travail libère lui-même son jeton en finissant
            AnnulerRechauffement();
            ArreterRefroidissement();
            Annulation.Arreter(pointageArret);
            Traitement?.Fermer();
        }
    }
}
