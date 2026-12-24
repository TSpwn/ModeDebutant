using ModeDebutant.Sequenceur;
using NINA.Core.Utility;
using System;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    // ======================================================================
    // Ce qui ne concerne QUE l'affichage de « Ma soirée » : la vision de
    // nuit, le volet de droite, l'heure de fin en grand, l'état de santé de
    // la série. Aucune décision sur le matériel ici (voir SoireeVM.cs).
    // ======================================================================
    public partial class SoireeVM {

        // ---- La vision de nuit : toute la fenêtre passe en rouge sombre ----

        public bool VisionNuit {
            get => visionNuit;
            set {
                if (visionNuit == value) { return; }
                visionNuit = value;
                SoireeLien.VisionNuit = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(Palette));
            }
        }
        private bool visionNuit = SoireeLien.VisionNuit;

        // ---- Le volet de droite ----
        //
        // Un seul volet pour tout ce qui n'est pas l'action du moment : les
        // réglages de l'étape, ceux de la fenêtre, l'état du ciel et du
        // matériel. L'écran principal reste ainsi simple, et ne bouge pas
        // quand on ouvre un réglage.

        /// <summary>Les réglages de l'étape affichée (alignement, fenêtre de ciel, série).</summary>
        public bool ReglagesOuverts {
            get => reglagesOuverts;
            set { if (value) { FermerVolets(); } reglagesOuverts = value; Rafraichir(); PrevenirVolet(); }
        }
        /// <summary>Les réglages de la fenêtre elle-même (langue, animations…).</summary>
        public bool ReglagesFenetreOuverts {
            get => reglagesFenetreOuverts;
            set { if (value) { FermerVolets(); } reglagesFenetreOuverts = value; PrevenirVolet(); }
        }
        private bool reglagesFenetreOuverts;
        /// <summary>« Tout est prêt ? » : le ciel de cette nuit et ce qui reste à régler.</summary>
        public bool MaterielOuvert {
            get => materielOuvert;
            set { if (value) { FermerVolets(); } materielOuvert = value; PrevenirVolet(); }
        }
        private bool materielOuvert;

        public bool VoletOuvert => reglagesOuverts || reglagesFenetreOuverts || materielOuvert;
        public string VoletTitre { get; private set; } = "";

        public ICommand OuvrirReglagesFenetreCommand { get; private set; }
        public ICommand OuvrirMaterielCommand { get; private set; }
        public ICommand FermerVoletCommand { get; private set; }

        private void InitialiserEcran() {
            OuvrirReglagesFenetreCommand = new CommandeSimple(() => ReglagesFenetreOuverts = true);
            OuvrirMaterielCommand = new CommandeSimple(() => MaterielOuvert = true);
            FermerVoletCommand = new CommandeSimple(() => { FermerVolets(); Rafraichir(); PrevenirVolet(); });
        }

        private void FermerVolets() { reglagesOuverts = reglagesFenetreOuverts = materielOuvert = false; }

        private bool voletAnnonce;
        private void PrevenirVolet() {
            string titre = reglagesOuverts ? ReglagesLienTexte : reglagesFenetreOuverts ? Langue.T("Réglages de la fenêtre")
                : materielOuvert ? Langue.T("Le ciel et le matériel") : VoletTitre; // en se fermant, le volet garde son titre
            Poser(nameof(VoletTitre), VoletTitre, titre, v => VoletTitre = v);
            RaisePropertyChanged(nameof(ReglagesOuverts));
            RaisePropertyChanged(nameof(ReglagesFenetreOuverts));
            RaisePropertyChanged(nameof(MaterielOuvert));
            voletAnnonce = VoletOuvert;
            RaisePropertyChanged(nameof(VoletOuvert));
        }

        // ---- Le grand bouton, et ce qui l'explique ----

        /// <summary>Le nom du dessin du bouton principal (voir Theme/Icones.xaml).</summary>
        public string Bouton1Icone { get; private set; } = "Lancer";
        /// <summary>true = le second bouton arrête ou annule : il change d'habit.</summary>
        public bool Bouton2Arret { get; private set; }
        /// <summary>« Attention » ou « Ok » : le ton du message posé juste au-dessus des boutons.</summary>
        public string HeroAlerteTon { get; private set; } = "Attention";
        /// <summary>La phrase complète derrière un bouton court (info-bulle).</summary>
        public string PasserBulle { get; private set; } = "";
        public string LienNinaBulle { get; private set; } = "";

        // ---- « Tout est prêt ? », en trois mots, toujours visible en bas ----

        public string PretCourt { get; private set; } = "";
        public string PretTon { get; private set; } = "Neutre";

        // ---- La série : l'heure de fin en grand ----

        /// <summary>« 23:16 » (vide = on ne sait pas encore).</summary>
        public string HeureFinTexte { get; private set; } = "";
        /// <summary>« 14 min » : la durée qui reste, ou la durée totale avant de lancer.</summary>
        public string DureeTexte { get; private set; } = "";
        /// <summary>« Il reste environ 14 min ».</summary>
        public string ResteTexte { get; private set; } = "";
        /// <summary>Pourquoi la série finira plus tôt : « quand la cible sortira de votre fenêtre » (vide = elle ira au bout).</summary>
        public string FinRaison { get; private set; } = "";
        /// <summary>La même raison en une phrase : « Elle s'arrêtera quand la cible sortira de votre fenêtre ».</summary>
        public string FinRaisonPhrase { get; private set; } = "";

        /// <summary>
        /// Les panneaux donnent une phrase : « Il reste environ 14 min (fin
        /// vers 23h16, quand la cible sortira de votre fenêtre) ». On la coupe
        /// en trois pour écrire l'heure en grand et la raison dessous.
        /// </summary>
        private static (string duree, string heure, string raison) Couper(string phrase) {
            phrase = phrase ?? "";
            string repere = Langue.T(" (fin vers ");
            int i = phrase.IndexOf(repere, StringComparison.Ordinal);
            if (i < 0) { return (phrase, "", ""); }
            string suite = phrase.Substring(i + repere.Length).TrimEnd(')');
            int virgule = suite.IndexOf(", ", StringComparison.Ordinal);
            string heure = virgule < 0 ? suite : suite.Substring(0, virgule);
            return (phrase.Substring(0, i), heure.Replace('h', ':'), virgule < 0 ? "" : suite.Substring(virgule + 2));
        }

        /// <summary>Appelé à chaque tic, après l'étape (voir SoireeVM.RafraichirEtapes).</summary>
        private void RafraichirEcran(int affichee, bool serie, bool darks) {
            var seq = Sequenceur;

            // Le volet des réglages de l'étape se ferme tout seul quand ils ne servent plus
            if (VoletOuvert != voletAnnonce) { PrevenirVolet(); }

            var (duree, heure, raison) = serie || darks ? Couper(seq.TempsRestantTexte)
                : affichee == 5 ? Couper(seq.DureeEstimeeTexte) : ("", "", "");
            Poser(nameof(ResteTexte), ResteTexte, duree, v => ResteTexte = v);
            Poser(nameof(DureeTexte), DureeTexte, duree.Replace(Langue.T("Durée totale : environ "), "").Replace(Langue.T("Il reste environ "), ""), v => DureeTexte = v);
            Poser(nameof(HeureFinTexte), HeureFinTexte, heure, v => HeureFinTexte = v);
            Poser(nameof(FinRaison), FinRaison, raison, v => FinRaison = v);
            Poser(nameof(FinRaisonPhrase), FinRaisonPhrase, raison == "" ? "" : Langue.T("La série s'arrêtera ") + raison, v => FinRaisonPhrase = v);

            Poser(nameof(PretCourt), PretCourt, Soucis.Count == 0 ? (seq.EnCours ? Langue.T("Tout va bien") : Langue.T("Tout est prêt"))
                : Soucis.Count == 1 ? Langue.T("1 point à voir") : Soucis.Count + Langue.T(" points à voir"), v => PretCourt = v);
            Poser(nameof(PretTon), PretTon, Soucis.Count == 0 ? "Ok" : "Attention", v => PretTon = v);
        }

        // ---- La série va-t-elle bien ? ----

        /// <summary>
        /// La surveillance parle par un seul texte (Sequenceur.MessageSecurite),
        /// dont le premier signe dit la gravité : 🔭 la cible se recentre,
        /// 🌙 dernière photo, ⏸ en pause, ⚠ quelque chose ne va pas.
        /// </summary>
        private bool SecuriteInquiete => (Sequenceur.MessageSecurite ?? "").StartsWith("\u26a0") || (Sequenceur.MessageSecurite ?? "").StartsWith("\u23f8");

        /// <summary>Ce que la surveillance a à dire, posé juste au-dessus des boutons (vide = rien).</summary>
        private (string texte, string ton) MessageSerie() {
            var seq = Sequenceur;
            string blocage = Nettoyer(seq.AlerteBlocage), direct = Nettoyer(seq.AlerteEnDirect), securite = Nettoyer(seq.MessageSecurite);
            if (blocage != "" || direct != "") { return (string.Join("\n", new[] { blocage, direct, securite }.Where(t => t != "")), "Attention"); }
            return (securite, SecuriteInquiete ? "Attention" : "Info");
        }

        /// <summary>
        /// La réponse en une phrase et une couleur, pour la lire en passant
        /// devant l'ordinateur. « Vous pouvez rentrer au chaud » ne s'écrit
        /// que si RIEN ne cloche : ni message, ni photo douteuse.
        /// </summary>
        private (string texte, Brush couleur) Sante() {
            var seq = Sequenceur;
            string securite = seq.MessageSecurite ?? "";
            if (!string.IsNullOrEmpty(seq.AlerteBlocage) && seq.MontureAVerifier) { return (Langue.T("À vérifier : le message est ci-dessous"), Orange); }
            if (!string.IsNullOrEmpty(seq.AlerteBlocage)) { return (Langue.T("Aucune photo récente : à vérifier"), Orange); }
            if (securite.StartsWith("\u23f8")) { return (Langue.T("En pause : la série repartira toute seule"), Orange); }
            if (SecuriteInquiete) { return (Langue.T("À vérifier : le message est ci-dessous"), Orange); }
            if (!string.IsNullOrEmpty(seq.AlerteEnDirect)) { return (Langue.T("À vérifier : le message est ci-dessous"), Orange); }
            if (seq.DarksEnCours) { return (Langue.T("Automatique : ne touchez à rien"), Turquoise); }
            if (seq.PhotosFaites == 0) { return (securite != "" ? Langue.T("Le télescope vise d'abord la cible") : Langue.T("C'est parti : la première photo arrive"), Turquoise); }
            if (PhotoDouteuse) { return (Langue.T("Jetez un œil à la dernière photo"), Orange); }
            if (securite != "") { return (Langue.T("La série se termine"), Turquoise); }
            return (Langue.T("Tout va bien : vous pouvez rentrer au chaud"), Vert);
        }

        /// <summary>La dernière photo est jugée moyenne ou ratée.</summary>
        private bool PhotoDouteuse {
            get {
                string ton = Ton.Classer(Sequenceur.CouleurVerdict);
                return !string.IsNullOrEmpty(Sequenceur.VerdictPhoto) && (ton == "Attention" || ton == "Danger");
            }
        }
    }
}
