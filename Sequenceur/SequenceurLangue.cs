using System.Linq;

namespace ModeDebutant.Sequenceur {

    /// <summary>Changer de langue pendant que le panneau est ouvert (voir PhrasesGardees.cs).</summary>
    public partial class SequenceurDockableVM : ISuitLaLangue {

        void ISuitLaLangue.LangueChangee() {
            Title = Langue.T("Séquenceur simplifié");
            PhrasesGardees.Retraduire(this, nameof(BilanFichier));

            // Les phrases gardées de côté, qui ressortiront plus tard
            messageMiseAuPoint = PhrasesGardees.Retraduire(messageMiseAuPoint);
            messageGuidage = PhrasesGardees.Retraduire(messageGuidage);
            causeCielPerdu = PhrasesGardees.Retraduire(causeCielPerdu);
            raisonSecurite = PhrasesGardees.Retraduire(raisonSecurite);
            raisonSerieEcourtee = PhrasesGardees.Retraduire(raisonSerieEcourtee);

            foreach (var cible in Resultats) { cible.Retraduire(); }
            var etats = EtatsMateriel.Select(e => new LigneEtat(PhrasesGardees.Retraduire(e.Texte), e.Couleur)).ToList();
            EtatsMateriel.Clear();
            foreach (var etat in etats) { EtatsMateriel.Add(etat); }
            empreinteTableauBord = "";   // le prochain tic vérifiera tout
            derniersTextes.Clear();

            Traitement?.Retraduire();
            RaisePropertyChanged(string.Empty); // « tout a changé » : l'écran relit tout
        }
    }
}
