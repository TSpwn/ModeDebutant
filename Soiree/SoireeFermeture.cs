using System;

namespace ModeDebutant.Soiree {

    /// <summary>Changer de profil N.I.N.A., et tout débrancher quand N.I.N.A. se ferme.</summary>
    public partial class SoireeVM {

        /// <summary>
        /// Un autre profil : ses réglages de fenêtre (vision de nuit,
        /// ambiance…), son lieu et ses appareils. Les deux panneaux se sont
        /// abonnés avant nous : ils sont déjà à jour quand on les relit.
        /// </summary>
        private void QuandProfilChange(object sender, EventArgs e) =>
            FilInterface.Faire("changement de profil (Ma soirée)", () => {
                animations = SoireeLien.Animations;
                toujoursAuDessus = SoireeLien.ToujoursAuDessus;
                visionNuit = SoireeLien.VisionNuit;
                ambianceChoisie = null;             // relue à la prochaine demande
                cielCalculeLe = DateTime.MinValue;  // la nuit et la Lune de l'autre lieu
                if (!changementEnCours && !rechercheEnCours) { choixOuvert = ""; }
                idsCameras = null;
                idsMontures = null;
                echecConnexion = "";
                Rafraichir();
                RaisePropertyChanged(string.Empty); // « tout a changé » : l'écran relit tout
                RaisePropertyChanged(nameof(Palette)); // la fenêtre attend ce nom-là pour changer ses couleurs
            });

        /// <summary>N.I.N.A. se ferme : plus de minuteur, plus d'abonnement, plus d'attente.</summary>
        public void Fermer() {
            minuteur.Stop();
            profil.ProfileChanged -= QuandProfilChange;
            profil.LocationChanged -= QuandLieuChange;
            Annulation.Fermer(ref rangementArret);
        }
    }
}
