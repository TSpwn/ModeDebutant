using System.Linq;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>Changer de langue pendant que le panneau est ouvert (voir PhrasesGardees.cs).</summary>
    public partial class AlignementPolaireDockableVM : ISuitLaLangue {

        void ISuitLaLangue.LangueChangee() {
            Title = Langue.T("Alignement polaire simplifié");
            PhrasesGardees.Retraduire(this, nameof(VilleTexte));

            // Un contrôle ne change jamais : on le remplace par le même, traduit
            var controles = Controles.Select(c => new Controle(PhrasesGardees.Retraduire(c.Nom), c.Niveau, PhrasesGardees.Retraduire(c.Detail))).ToList();
            Controles.Clear();
            foreach (var controle in controles) { Controles.Add(controle); }

            RaisePropertyChanged(string.Empty); // « tout a changé » : l'écran relit tout
        }
    }
}
