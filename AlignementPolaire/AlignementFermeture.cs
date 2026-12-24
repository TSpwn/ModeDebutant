using NINA.Core.Enum;
using NINA.Core.Utility;
using System;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>Changer de profil N.I.N.A., et tout débrancher quand N.I.N.A. se ferme.</summary>
    public partial class AlignementPolaireDockableVM {

        private void QuandLieuChange(object sender, EventArgs e) { RafraichirPosition(); ChercherVille(); }

        /// <summary>
        /// Un autre profil : un autre lieu, un autre télescope, d'autres
        /// réglages. Ce qui était affiché ne vaut plus rien ; un formulaire
        /// resté ouvert écrirait les valeurs de l'ancien profil dans le nouveau.
        /// </summary>
        private void QuandProfilChange(object sender, EventArgs e) =>
            FilInterface.Faire("changement de profil (alignement)", () => {
                ModificationPositionOuverte = false;
                ModificationMaterielOuverte = false;
                MessagePosition = "";
                MessageMateriel = "";
                RafraichirPosition();
                ChercherVille();
                empreinteMateriel = "";     // la carte « Votre matériel » sera relue
                RafraichirMaterielSiChange();
                RafraichirMonture();
                NotifierToutChange();       // les réglages gardés dans le profil
            });

        /// <summary>
        /// N.I.N.A. va se fermer et débrancher la monture. Si le test est en
        /// train de la faire tourner, on arrête les deux axes tout de suite :
        /// après, plus personne ne pourra lui parler.
        /// </summary>
        public void ArreterAvantFermeture() {
            if (!TestChargeEnCours || !testQuiBouge) { return; }
            Annulation.Arreter(arretTestCharge);
            Logger.Info("ModeDebutant : N.I.N.A. se ferme pendant le test de la monture, arret des deux axes");
            // Chacun de son côté : un refus sur l'un ne doit pas empêcher l'autre
            FilInterface.Essayer("arrêt de l'axe 1", () => telescopeMediator.MoveAxis(TelescopeAxes.Primary, 0));
            FilInterface.Essayer("arrêt de l'axe 2", () => telescopeMediator.MoveAxis(TelescopeAxes.Secondary, 0));
            ArretMonture.CouperSuivi(telescopeMediator, "fermeture pendant le test");
        }

        /// <summary>N.I.N.A. se ferme : plus de minuteur, plus d'abonnement, plus de travail en cours.</summary>
        public void Fermer() {
            chienDeGarde.Stop();
            chienDeGarde.Elapsed -= VerifierSigneDeVie;
            chienDeGarde.Dispose();
            montureMinuteur?.Stop();

            imagingMediator.ImagePrepared -= QuandImagePrete;
            profileService.LocationChanged -= QuandLieuChange;
            profileService.ProfileChanged -= QuandProfilChange;
            messageBroker.Unsubscribe(CanalErreur, this);
            messageBroker.Unsubscribe(CanalProgression, this);

            // La monture est déjà débranchée : ses axes ont été arrêtés avant,
            // par ArreterAvantFermeture. Chaque travail libère lui-même son jeton.
            Annulation.Arreter(arretTestCharge);
            Annulation.Arreter(reglageAnnulation);
            Annulation.Arreter(surveillanceSuivi);
        }
    }
}
