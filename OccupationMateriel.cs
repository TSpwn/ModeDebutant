using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Sequencer.Interfaces.Mediator;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace ModeDebutant {

    /// <summary>
    /// Qui se sert de la monture et de la caméra en ce moment ?
    ///
    /// L'alignement, le séquenceur et « Ma soirée » sont trois écrans séparés.
    /// Chacun savait s'il travaillait lui-même, pas si un autre travaillait :
    /// on pouvait lancer un test de la monture en pleine série de photos.
    ///
    /// Chacun déclare donc ici, une fois, comment répondre à « que fais-tu ? ».
    /// Ce n'est PAS un verrou qu'on prend et qu'on rend : la réponse est relue
    /// à chaque fois sur l'état réel de l'écran. Rien ne peut donc rester
    /// bloqué après une erreur.
    ///
    /// [Export] : N.I.N.A. en fabrique un seul et le donne à tous les écrans.
    /// </summary>
    [Export]
    public class OccupationMateriel {

        private readonly ICameraMediator camera;
        private readonly ISequenceMediator sequenceur;
        private readonly object verrou = new object();
        private readonly Dictionary<string, Func<string>> ecrans = new Dictionary<string, Func<string>>();

        [ImportingConstructor]
        public OccupationMateriel(ICameraMediator camera, ISequenceMediator sequenceur) {
            this.camera = camera;
            this.sequenceur = sequenceur;
        }

        /// <summary>Un écran s'inscrit. « occupation » répond ce qu'il fait
        /// (« la série de photos »), ou « » quand il ne fait rien.</summary>
        public void Declarer(string ecran, Func<string> occupation) {
            lock (verrou) { ecrans[ecran] = occupation; }
        }

        /// <summary>Ce que fait un AUTRE écran, ou N.I.N.A. elle-même (« » = le matériel est libre).</summary>
        public string ParUnAutre(string moi) {
            List<Func<string>> autres;
            lock (verrou) { autres = ecrans.Where(x => x.Key != moi).Select(x => x.Value).ToList(); }
            foreach (var autre in autres) {
                string quoi = autre();
                if (!string.IsNullOrEmpty(quoi)) { return quoi; }
            }
            try {
                if (sequenceur.IsAdvancedSequenceRunning()) { return Langue.T("le séquenceur avancé de N.I.N.A."); }
                // N.I.N.A. réserve la caméra pour son séquenceur simple, sa mise
                // au point automatique, ses photos d'essai… On lui demande si la
                // place est libre, comme le font ses propres boutons.
                if (camera.GetInfo().Connected && !camera.IsFreeToCapture(this)) {
                    return Langue.T("une autre fonction de N.I.N.A. qui se sert de la caméra");
                }
            } catch (Exception ex) {
                Logger.Warning("ModeDebutant : occupation du materiel illisible, " + ex.Message);
            }
            return "";
        }

        /// <summary>La phrase de refus à montrer (« » = on peut y aller).</summary>
        public string Refus(string moi) {
            string quoi = ParUnAutre(moi);
            return quoi == "" ? "" : Langue.T("⚠ La monture et la caméra servent déjà à : ") + quoi
                + Langue.T(". Attendez la fin, ou arrêtez d'abord.");
        }
    }
}
