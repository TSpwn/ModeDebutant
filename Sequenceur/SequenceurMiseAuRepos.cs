using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Sequencer.SequenceItem;
using System;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Mettre le matériel au repos quand la série ne finit pas normalement.
    ///
    /// La « zone de fin » de la séquence réchauffe la caméra et arrête la
    /// monture. Mais quand on appuie sur ARRÊTER (ou sur une erreur), N.I.N.A.
    /// saute cette zone : la caméra restait froide, et la monture continuait
    /// de tourner. On rattrape donc ici ce qui n'a pas été fait.
    /// </summary>
    public partial class SequenceurDockableVM {

        // Les deux instructions de fin à contrôler (null = rien n'était prévu)
        private SequenceItem finMonture;    // parquer, ou couper le suivi
        private SequenceItem finRechauffe;  // réchauffer la caméra

        // La monture n'a pas fini comme prévu : la vérification lancée aussitôt
        // (null = tout va bien), et si le téléphone a déjà été prévenu
        private Task<(string phrase, bool grave)> reposDeFin;
        private bool reposDejaDit;

        /// <summary>L'avertissement affiché parle de la monture, pas des photos.</summary>
        internal bool MontureAVerifier => reposDejaDit && !blocageSignale && !fichiersSignales;

        // true pendant les quelques secondes où l'on vérifie que la monture est arrêtée
        private bool reposEnCours;
        private bool conclusionEnCours;

        /// <summary>Ce que fait le séquenceur, pour les autres écrans (voir OccupationMateriel).</summary>
        private string OccupationActuelle() {
            if (phase == Phase.EnCours) {
                return darksEnCours ? Langue.T("la prise des darks") : flatsEnCours ? Langue.T("la prise des flats") : Langue.T("la série de photos");
            }
            if (pointageEnCours) { return Langue.T("le pointage du télescope"); }
            if (VerificationBouchon) { return Langue.T("la photo d'essai avant les darks"); }
            if (reposEnCours) { return Langue.T("l'arrêt de la monture (quelques secondes)"); }
            return "";
        }

        /// <summary>
        /// Fin d'une série, d'une prise de darks ou de flats, quelle qu'en
        /// soit la raison. Dans l'ordre : arrêter la monture si besoin,
        /// attendre les derniers fichiers, faire le bilan.
        /// </summary>
        private async Task TerminerSerie(Exception erreur) {
            if (phase != Phase.EnCours || conclusionEnCours) { return; }
            conclusionEnCours = true;
            try {
                if (finRechauffe != null && finRechauffe.Status != SequenceEntityStatus.FINISHED
                    && finRechauffe.Status != SequenceEntityStatus.FAILED) {
                    rechauffementDiffere = true; // fait par RechaufferSiDiffere, au bilan
                }
                bool monturePasFinie = finMonture != null && finMonture.Status != SequenceEntityStatus.FINISHED;
                bool parcageVoulu = finMonture is NINA.Sequencer.SequenceItem.Telescope.ParkScope;
                finRechauffe = null;
                finMonture = null;

                var repos = reposDeFin; // déjà commencé, pendant le réchauffement ?
                reposDeFin = null;
                if (repos == null && monturePasFinie) { repos = MettreMontureAuRepos(arretDemande, parcageVoulu); }
                if (repos != null) { reposEnCours = true; }
                try {
                    await AttendreLesFichiers();
                    ConclureSerie(erreur);
                } finally {
                    if (repos != null) { _ = DireLeRepos(repos); } // le bilan n'attend pas
                }
            } finally {
                conclusionEnCours = false;
            }
        }

        /// <summary>
        /// L'instruction « parquer » (ou « couper le suivi ») vient de finir. On
        /// ne croit pas N.I.N.A. sur parole : si le pilote de la monture refuse
        /// l'ordre, N.I.N.A. l'écrit dans son journal et répond quand même
        /// « réussi ». On regarde donc la monture elle-même.
        ///
        /// Et tout de suite : N.I.N.A. attend que cette méthode soit finie pour
        /// passer à la suite, le réchauffement de la caméra, 5 minutes pendant
        /// lesquelles la monture suivrait le ciel sans personne.
        /// </summary>
        private void QuandMontureDeFin(object instruction, System.ComponentModel.PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(SequenceItem.Status)) { return; }
            var item = (SequenceItem)instruction;
            bool reussi = item.Status == SequenceEntityStatus.FINISHED;
            if (!reussi && item.Status != SequenceEntityStatus.FAILED && item.Status != SequenceEntityStatus.SKIPPED) { return; }
            // N.I.N.A. annonce deux fois « raté » quand la monture est déconnectée : une seule alerte suffit
            if (reposDeFin != null) { return; }

            bool parcage = item is NINA.Sequencer.SequenceItem.Telescope.ParkScope;
            if (parcage && reussi && ArretMonture.EstParquee(telescopeMediator)) { return; }
            if (parcage && !reussi) { ArretMonture.Ordonner(telescopeMediator, "parcage de fin de serie rate"); }
            bool coupe = ArretMonture.CouperSuivi(telescopeMediator, "fin de serie");
            if (!parcage && coupe) { return; }
            reposDeFin = VerifierEtPrevenir(parcage);
        }

        /// <summary>Vérifie la monture et prévient aussitôt, sans attendre que la caméra soit réchauffée.</summary>
        private async Task<(string phrase, bool grave)> VerifierEtPrevenir(bool parcage) {
            var (phrase, grave) = await MettreMontureAuRepos(true, parcage);
            if (phrase == "") { return (phrase, grave); } // parquée, avec un peu de retard
            // On voulait seulement couper le suivi : il l'est, avec un peu de retard. Rien à signaler.
            if (!parcage && !grave) { return (phrase, grave); }
            if (parcage) { phrase = Langue.T("⚠ La monture n'a pas confirmé son parcage. ") + phrase; }
            if (!arretDemande) {
                reposDejaDit = true;
                blocageSignale = false; // plus la peine de parler des photos
                AlerteBlocage = phrase;
                RaisePropertyChanged(nameof(AlerteBlocage));
                EnvoyerAlerte(Langue.T("Monture a verifier"), phrase, true);
            }
            return (phrase, grave);
        }

        /// <summary>Arrête la monture, vérifie, coupe le suivi. Renvoie ce qu'il faut en dire.</summary>
        private async Task<(string phrase, bool grave)> MettreMontureAuRepos(bool ordreDejaDonne, bool parcageVoulu) {
            if (!ordreDejaDonne) { ArretMonture.Ordonner(telescopeMediator, "fin de serie anormale"); }
            var etat = await ArretMonture.Verifier(telescopeMediator, "fin de serie");
            if (etat == ApresArret.BougeEncore) {
                // La séquence a pu donner un dernier ordre de déplacement en
                // s'arrêtant, APRÈS notre ordre d'arrêt. Un second, le dernier.
                etat = await ArretMonture.ArreterEtVerifier(telescopeMediator, "fin de serie, second ordre");
            }
            if (etat != ApresArret.Arretee) {
                ArretMonture.CouperSuivi(telescopeMediator, "fin de serie, arret non prouve");
                return (ArretMonture.Avertissement(etat), true);
            }
            if (telescopeMediator.GetInfo().AtPark) { return ("", false); }
            if (!ArretMonture.CouperSuivi(telescopeMediator, "fin de serie")) {
                return (Langue.T("⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule."), true);
            }
            return (Langue.T("🔭 Monture arrêtée, et suivi du ciel coupé.")
                + (parcageVoulu ? Langue.T(" Elle n'est pas parquée : l'étape « Ranger » de « Ma soirée » peut le faire.") : ""), false);
        }

        /// <summary>Ajoute l'état de la monture à ce qui est affiché en ce moment.</summary>
        private async Task DireLeRepos(Task<(string phrase, bool grave)> repos) {
            try {
                var (phrase, grave) = await repos;
                reposEnCours = false;
                if (phrase == "") { return; }
                switch (phase) {
                    case Phase.Terminee:
                        ResumeBilan += "\n" + phrase;
                        if (grave) { CouleurBilan = BrosseRouge; }
                        break;
                    case Phase.AttenteDarks: AttenteDarksTexte = grave ? phrase + "\n" + AttenteDarksTexte : AttenteDarksTexte + "\n" + phrase; break;
                    case Phase.AttenteFlats: AttenteFlatsTexte = grave ? phrase + "\n" + AttenteFlatsTexte : AttenteFlatsTexte + "\n" + phrase; break;
                    case Phase.EnCours: if (grave) { AlerteBlocage = phrase; } break;
                    default: if (grave) { Avertissement = phrase; } break;
                }
                if (grave && !reposDejaDit) { EnvoyerAlerte(Langue.T("Monture a verifier"), phrase, true); }
            } catch (Exception ex) {
                Logger.Error(ex);
            } finally {
                reposEnCours = false;
                NotifierToutChange();
            }
        }
    }
}
