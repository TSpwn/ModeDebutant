using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Soiree {

    /// <summary>Une des six étapes de la soirée, telle qu'affichée à gauche.</summary>
    public class EtapeSoiree : BaseINPC {
        public int Numero { get; }
        public string Titre { get; }
        public bool EstDerniere => Numero == 6;

        public EtapeSoiree(int numero, string titre) { Numero = numero; Titre = titre; }

        /// <summary>« afaire », « courante », « faite » ou « passee ».</summary>
        public string Etat { get => etat; set { if (etat != value) { etat = value; RaisePropertyChanged(); } } }
        private string etat = "afaire";

        /// <summary>La petite ligne sous le titre (« netteté 2,41 », « 12 / 60 photos »…).</summary>
        public string Detail { get => detail; set { if (detail != value) { detail = value; RaisePropertyChanged(); } } }
        private string detail = "";

        /// <summary>true = c'est celle dont le détail est affiché au centre.</summary>
        public bool Affichee { get => affichee; set { if (affichee != value) { affichee = value; RaisePropertyChanged(); } } }
        private bool affichee;
    }

    /// <summary>
    /// Le « cerveau » de la fenêtre « Ma soirée ».
    ///
    /// Il ne pilote RIEN lui-même : il regarde, une fois par seconde, où en
    /// sont le matériel et les deux panneaux, et en déduit l'étape du
    /// moment. Les vrais boutons (lancer l'alignement, lancer la série)
    /// restent dans les panneaux, avec tous leurs garde-fous ; ici on vous
    /// y emmène.
    /// </summary>
    public class SoireeVM : BaseINPC {

        private readonly ICameraMediator camera;
        private readonly ITelescopeMediator monture;
        private readonly IProfileService profil;

        public AlignementPolaireDockableVM Alignement { get; }
        public SequenceurDockableVM Sequenceur { get; }

        public ObservableCollection<EtapeSoiree> Etapes { get; } = new ObservableCollection<EtapeSoiree> {
            new EtapeSoiree(1, "Brancher et connecter"),
            new EtapeSoiree(2, "Faire la mise au point"),
            new EtapeSoiree(3, "Aligner sur le pôle"),
            new EtapeSoiree(4, "Choisir la cible"),
            new EtapeSoiree(5, "Lancer la série de photos"),
            new EtapeSoiree(6, "Darks, puis ranger")
        };

        // Étapes que vous avez choisi de sauter ce soir (2, 3 ou 4)
        private readonly HashSet<int> passees = new HashSet<int>();

        // Étape regardée à la main (0 = on suit l'étape du moment)
        private int etapeChoisie;

        private readonly System.Windows.Threading.DispatcherTimer minuteur;

        public SoireeVM(AlignementPolaireDockableVM alignement, SequenceurDockableVM sequenceur,
            ICameraMediator camera, ITelescopeMediator monture, IProfileService profil) {
            Alignement = alignement;
            Sequenceur = sequenceur;
            this.camera = camera;
            this.monture = monture;
            this.profil = profil;

            Action1Command = new CommandeAsync(Action1);
            Action2Command = new CommandeSimple(Action2);
            PasserCommand = new CommandeSimple(Passer);
            ChoisirEtapeCommand = new CommandeParametre(ChoisirEtape);
            SuivreCommand = new CommandeSimple(() => { etapeChoisie = 0; Rafraichir(); });
            NouvelleSoireeCommand = new CommandeSimple(() => { passees.Clear(); etapeChoisie = 0; Rafraichir(); });

            animations = SoireeLien.Animations;
            toujoursAuDessus = SoireeLien.ToujoursAuDessus;

            Rafraichir();
            minuteur = MinuteurEcran.Demarrer("Ma soiree", TimeSpan.FromSeconds(1), Rafraichir);
        }

        // ------------------------------------------------------------------
        // Ce que l'écran affiche
        // ------------------------------------------------------------------

        /// <summary>1 à 6 ; 7 = la soirée est finie.</summary>
        public int EtapeDuMoment { get; private set; }
        /// <summary>L'étape dont le détail est au centre (1 à 6).</summary>
        public int EtapeAffichee { get; private set; }
        /// <summary>false = vous regardez une autre étape que celle du moment.</summary>
        public bool SuiviAuto { get; private set; } = true;
        public bool RetourVisible => !SuiviAuto;

        public string HeroNumero { get; private set; } = "";
        public string HeroChiffre { get; private set; } = "";
        public string HeroTitre { get; private set; } = "";
        public string HeroTexte { get; private set; } = "";
        public string HeroEtat { get; private set; } = "";
        public Brush CouleurHeroEtat { get; private set; } = Gris;
        public string Bouton1Texte { get; private set; } = "";
        public bool Bouton1Visible => !string.IsNullOrEmpty(Bouton1Texte);
        public string Bouton2Texte { get; private set; } = "";
        public bool Bouton2Visible => !string.IsNullOrEmpty(Bouton2Texte);
        public string PasserTexte { get; private set; } = "";
        public bool PasserVisible => !string.IsNullOrEmpty(PasserTexte);

        public bool MontrerConnexion { get; private set; }
        public bool MontrerNettete { get; private set; }
        public bool MontrerAlignement { get; private set; }
        public bool MontrerSerie { get; private set; }
        public bool MontrerBilan { get; private set; }

        public string CameraTexte { get; private set; } = "";
        public bool CameraOk { get; private set; }
        public string MontureTexte { get; private set; } = "";
        public bool MontureOk { get; private set; }

        public double Progression { get; private set; }
        public bool SerieTravaille { get; private set; }
        public string CompteurTexte { get; private set; } = "";
        public string CompteurLegende { get; private set; } = "";

        public string HeureTexte { get; private set; } = "";
        public string DateTexte { get; private set; } = "";
        /// <summary>Deux lignes pour la pastille : « Étape 3 sur 6 » / « Aligner sur le pôle ».</summary>
        public string ResumeTexte { get; private set; } = "";
        public string ResumeDetail { get; private set; } = "";
        public Brush CouleurResume { get; private set; } = Turquoise;

        // Le ciel
        public double[] AltitudesSoleil { get; private set; }
        public DateTime DebutBarre { get; private set; }
        public DateTime Maintenant { get; private set; }
        public string NuitTexte { get; private set; } = "Calcul de la nuit…";
        public string NuitEtatTexte { get; private set; } = "";
        public double LuneIllumination { get; private set; }
        public bool LuneCroissante { get; private set; } = true;
        public string LuneTexte { get; private set; } = "";
        public IList<Tuple<DateTime, int>> Nuages { get; private set; }

        // Le matériel : seulement ce qui demande votre attention
        public string PretTitre { get; private set; } = "";
        public string MontureResume { get; private set; } = "";
        public ObservableCollection<LigneEtat> Soucis { get; } = new ObservableCollection<LigneEtat>();
        private string cleSoucis = "";

        public ICommand Action1Command { get; }
        public ICommand Action2Command { get; }
        public ICommand PasserCommand { get; }
        public ICommand ChoisirEtapeCommand { get; }
        public ICommand SuivreCommand { get; }
        public ICommand NouvelleSoireeCommand { get; }

        // ---- Réglages de la fenêtre ----

        public bool Animations {
            get => animations;
            set { animations = value; SoireeLien.Animations = value; RaisePropertyChanged(); }
        }
        private bool animations;

        public bool ToujoursAuDessus {
            get => toujoursAuDessus;
            set { toujoursAuDessus = value; SoireeLien.ToujoursAuDessus = value; RaisePropertyChanged(); }
        }
        private bool toujoursAuDessus;

        public bool OuvrirAuDemarrage {
            get => SoireeLien.OuvrirAuDemarrage;
            set { SoireeLien.OuvrirAuDemarrage = value; RaisePropertyChanged(); }
        }

        // ------------------------------------------------------------------
        // Le tic : où en est-on ?
        // ------------------------------------------------------------------

        private string derniereErreur = "";

        private void Rafraichir() {
            try {
                RafraichirEtapes();
                RafraichirHorloge();
                RafraichirCielSiBesoin();
            } catch (Exception ex) {
                // Un minuteur d'écran ne doit jamais faire tomber N.I.N.A.
                if (derniereErreur != ex.Message) { derniereErreur = ex.Message; Logger.Error(ex); }
            }
        }

        /// <summary>« Ce soir » = dans les 14 dernières heures.</summary>
        private static bool CeSoir(DateTime? instant) {
            return instant.HasValue && (DateTime.Now - instant.Value).TotalHours < 14;
        }

        private void RafraichirEtapes() {
            var cam = camera.GetInfo();
            var mont = monture.GetInfo();
            var al = Alignement;
            var seq = Sequenceur;

            bool serie = seq.EnCours && !seq.DarksEnCours;
            bool darks = seq.EnCours && seq.DarksEnCours;

            // Ce qui est FAIT, d'après l'état réel
            var fait = new bool[8];
            fait[1] = cam.Connected && mont.Connected;
            fait[2] = CeSoir(al.MiseAuPointFaiteLe);
            fait[3] = CeSoir(al.AlignementTermineLe) && al.AlignementReussi;
            fait[4] = seq.CibleEstChoisie;
            fait[5] = darks || seq.EnAttenteDarks || seq.EstTerminee;
            fait[6] = seq.EstTerminee;

            // L'étape du moment. Une série qui tourne a toujours raison :
            // inutile de réclamer une mise au point pendant les photos.
            int moment;
            if (seq.EstTerminee) { moment = 7; }
            else if (darks || seq.EnAttenteDarks) { moment = 6; }
            else if (serie) { moment = 5; }
            else {
                moment = 5;
                for (int i = 1; i <= 4; i++) {
                    if (!fait[i] && !passees.Contains(i)) { moment = i; break; }
                }
            }

            // Si l'étape du moment change, on y revient : c'est là que ça se passe
            if (moment != EtapeDuMoment) { etapeChoisie = 0; }
            int affichee = etapeChoisie != 0 ? etapeChoisie : Math.Min(moment, 6);
            bool suivi = etapeChoisie == 0 || etapeChoisie == Math.Min(moment, 6);

            // ---- La liste de gauche ----
            var details = new string[8];
            details[1] = fait[1] ? "caméra et monture connectées"
                : cam.Connected ? "il manque la monture"
                : mont.Connected ? "il manque la caméra" : "rien n'est connecté";
            details[2] = al.EnReglage ? "réglage en cours…"
                : fait[2] ? "netteté " + Nombre(al.MeilleurHfrMiseAuPoint, "0.00") + " (petit = net)"
                : passees.Contains(2) ? "passée ce soir" : "des étoiles nettes avant tout";
            details[3] = (al.EnMesure || al.EnAjustement) ? "en cours — erreur " + al.ErreurTotaleTexte
                : fait[3] ? "réussi — erreur " + Nombre(al.ErreurFinaleAlignement, "0") + "′"
                : CeSoir(al.AlignementTermineLe) ? "à reprendre — erreur " + Nombre(al.ErreurFinaleAlignement, "0") + "′"
                : passees.Contains(3) ? "passé ce soir" : "pour des étoiles rondes";
            details[4] = fait[4] ? seq.CibleChoisie.Nom
                : passees.Contains(4) ? "là où pointe déjà le télescope" : "facultatif";
            details[5] = serie ? seq.PhotosFaites + " / " + seq.NbPhotosTotal + " photos"
                : fait[5] ? "photos terminées"
                : seq.NbPhotosTexte + " photos de " + seq.PoseSecondesTexte + " s prévues";
            details[6] = darks ? seq.PhotosFaites + " / " + seq.NbPhotosTotal + " darks"
                : seq.EnAttenteDarks ? "couvrez le télescope"
                : fait[6] ? "soirée terminée" : "en fin de soirée";

            foreach (var etape in Etapes) {
                int n = etape.Numero;
                etape.Etat = n == moment ? "courante"
                    : fait[n] ? "faite"
                    : n < moment ? "passee" : "afaire";
                etape.Detail = details[n];
                etape.Affichee = n == affichee;
            }

            // ---- Le matériel (tuiles de l'étape 1) ----
            Poser(nameof(CameraOk), CameraOk, cam.Connected, v => CameraOk = v);
            Poser(nameof(CameraTexte), CameraTexte, cam.Connected ? (cam.Name ?? "connectée") : "non connectée", v => CameraTexte = v);
            Poser(nameof(MontureOk), MontureOk, mont.Connected, v => MontureOk = v);
            Poser(nameof(MontureTexte), MontureTexte,
                !mont.Connected ? "non connectée" : mont.AtPark ? "connectée — parquée" : mont.TrackingEnabled ? "connectée — suivi actif" : "connectée — suivi coupé",
                v => MontureTexte = v);

            // ---- « Tout est prêt ? » : le tableau de bord du séquenceur, sans
            // les lignes vertes (ici on ne garde que ce qui reste à régler) ----
            Poser(nameof(PretTitre), PretTitre, SansPicto(seq.TableauBordTitre), v => PretTitre = v);
            string etatMonture = SansPicto(al.MontureEtatTexte);
            Poser(nameof(MontureResume), MontureResume, mont.Connected && etatMonture != "" ? "Monture : " + etatMonture : "", v => MontureResume = v);
            // \u00ab \u2705 \u00bb = tout va bien, \u00ab \u00b7 \u00bb = sans objet : on ne garde que le reste
            var soucis = seq.EtatsMateriel.Where(l => !l.Texte.StartsWith("\u2705") && !l.Texte.StartsWith("\u00b7")).ToList();
            string cle = string.Join("|", soucis.Select(l => l.Texte));
            if (cle != cleSoucis) {
                cleSoucis = cle;
                Soucis.Clear();
                foreach (var ligne in soucis) { Soucis.Add(ligne); }
            }

            // ---- La série ----
            double part = seq.NbPhotosTotal > 0 ? Math.Min(1.0, (double)seq.PhotosFaites / seq.NbPhotosTotal) : 0;
            Poser(nameof(Progression), Progression, seq.EnCours ? part : 0, v => Progression = v);
            Poser(nameof(SerieTravaille), SerieTravaille, seq.EnCours, v => SerieTravaille = v);
            Poser(nameof(CompteurTexte), CompteurTexte, seq.PhotosFaites + " / " + seq.NbPhotosTotal, v => CompteurTexte = v);
            Poser(nameof(CompteurLegende), CompteurLegende, darks ? "darks pris" : "photos prises", v => CompteurLegende = v);

            // ---- Le centre ----
            ConstruireHero(affichee, moment, fait, serie, darks);

            Poser(nameof(MontrerConnexion), MontrerConnexion, affichee == 1, v => MontrerConnexion = v);
            Poser(nameof(MontrerNettete), MontrerNettete, affichee == 2 && al.EnReglage, v => MontrerNettete = v);
            Poser(nameof(MontrerAlignement), MontrerAlignement, affichee == 3 && (al.EnMesure || al.EnAjustement), v => MontrerAlignement = v);
            Poser(nameof(MontrerSerie), MontrerSerie, (affichee == 5 && serie) || (affichee == 6 && darks), v => MontrerSerie = v);
            Poser(nameof(MontrerBilan), MontrerBilan, affichee == 6 && seq.EstTerminee, v => MontrerBilan = v);

            if (SuiviAuto != suivi) { SuiviAuto = suivi; RaisePropertyChanged(nameof(SuiviAuto)); RaisePropertyChanged(nameof(RetourVisible)); }
            Poser(nameof(EtapeDuMoment), EtapeDuMoment, moment, v => EtapeDuMoment = v);
            // En dernier : c'est ce changement-là qui déclenche l'animation du centre
            Poser(nameof(EtapeAffichee), EtapeAffichee, affichee, v => EtapeAffichee = v);

            // ---- La pastille ----
            string resume, resumeDetail;
            Brush couleur = Turquoise;
            if (moment == 7) { resume = "Soirée terminée"; resumeDetail = "le bilan est prêt"; couleur = Vert; }
            else if (serie || darks) {
                resume = seq.ProgressionTexte;
                resumeDetail = seq.TempsRestantTexte;
                if (!string.IsNullOrEmpty(seq.AlerteBlocage)) { resumeDetail = "aucune photo récente — à vérifier"; couleur = Orange; }
            } else {
                resume = "Étape " + moment + " sur 6";
                resumeDetail = Etapes[moment - 1].Titre;
            }
            Poser(nameof(ResumeTexte), ResumeTexte, resume ?? "", v => ResumeTexte = v);
            Poser(nameof(ResumeDetail), ResumeDetail, resumeDetail ?? "", v => ResumeDetail = v);
            Poser(nameof(CouleurResume), CouleurResume, couleur, v => CouleurResume = v);
        }

        /// <summary>Le grand panneau central : titre, explication, boutons.</summary>
        private void ConstruireHero(int n, int moment, bool[] fait, bool serie, bool darks) {
            var al = Alignement;
            var seq = Sequenceur;
            string titre = Etapes[n - 1].Titre, texte = "", etat = "", b1 = "", b2 = "", passer = "";
            Brush couleur = Gris;

            switch (n) {
                case 1:
                    if (fait[1]) {
                        texte = "La caméra et la monture répondent. Rien d'autre à faire ici.";
                        etat = "✓ Tout est connecté"; couleur = Vert;
                    } else {
                        texte = "Branchez la caméra et la monture (câbles USB et alimentations), puis connectez-les à N.I.N.A. "
                            + "Le bouton ci-dessous connecte le matériel enregistré dans votre profil.";
                        etat = "À faire maintenant"; couleur = Turquoise;
                        b1 = "Connecter ma caméra et ma monture";
                    }
                    b2 = "Ouvrir l'onglet Équipement";
                    break;

                case 2:
                    texte = "Sans étoiles nettes, ni l'alignement ni les photos ne fonctionnent. Visez une étoile bien visible, "
                        + "lancez le réglage, puis tournez doucement la bague de mise au point : le chiffre doit descendre le plus bas possible.";
                    if (al.EnReglage) { etat = "Réglage en cours — tournez la bague entre deux photos"; couleur = Turquoise; b1 = "Voir le réglage dans N.I.N.A."; }
                    else if (fait[2]) { etat = "✓ Faite ce soir — meilleure netteté " + Nombre(al.MeilleurHfrMiseAuPoint, "0.00"); couleur = Vert; b1 = "Refaire la mise au point"; }
                    else { etat = moment == 2 ? "À faire maintenant" : "Pas encore faite ce soir"; couleur = moment == 2 ? Turquoise : Gris; b1 = "Ouvrir la mise au point"; }
                    if (!fait[2] && !al.EnReglage && !passees.Contains(2)) { passer = "Les étoiles sont déjà nettes — passer cette étape"; }
                    break;

                case 3:
                    texte = "La monture doit tourner exactement autour du même axe que la Terre : sinon les étoiles s'étirent en traits. "
                        + "Le panneau mesure l'erreur en trois photos, puis vous dit quelle vis tourner, et dans quel sens.";
                    if (al.EnMesure) { etat = "Mesure en cours — ne touchez à rien"; couleur = Turquoise; b1 = "Voir l'alignement dans N.I.N.A."; }
                    else if (al.EnAjustement) { etat = "À vous : tournez les vis en suivant les flèches"; couleur = Turquoise; b1 = "Voir l'alignement dans N.I.N.A."; }
                    else if (fait[3]) { etat = "✓ Réussi ce soir — erreur restante " + Nombre(al.ErreurFinaleAlignement, "0") + "′"; couleur = Vert; b1 = "Refaire l'alignement"; }
                    else if (CeSoir(al.AlignementTermineLe)) { etat = "⚠ Arrêté à " + Nombre(al.ErreurFinaleAlignement, "0") + "′ — au-dessus de la précision visée"; couleur = Orange; b1 = "Reprendre l'alignement"; }
                    else { etat = moment == 3 ? "À faire maintenant — comptez 5 à 10 minutes" : "Pas encore fait ce soir"; couleur = moment == 3 ? Turquoise : Gris; b1 = "Ouvrir l'alignement"; }
                    if (!fait[3] && !al.EnMesure && !al.EnAjustement && !passees.Contains(3)) { passer = "La monture n'a pas bougé depuis le dernier alignement — passer"; }
                    break;

                case 4:
                    texte = "Tapez un nom (M31, M42…) ou demandez des idées : le séquenceur propose les cibles visibles ce soir depuis chez vous, "
                        + "puis pointe le télescope dessus et vérifie par une photo qu'il vise juste.";
                    if (seq.PointageEnCours) { etat = "Pointage en cours — le télescope bouge"; couleur = Turquoise; b1 = "Voir le pointage dans N.I.N.A."; }
                    else if (fait[4]) { etat = "✓ Cible choisie : " + seq.CibleChoisie.Nom; couleur = Vert; b1 = "Changer de cible"; }
                    else { etat = moment == 4 ? "À faire maintenant" : "Aucune cible choisie"; couleur = moment == 4 ? Turquoise : Gris; b1 = "Choisir ma cible"; }
                    if (!fait[4] && !passees.Contains(4)) { passer = "Photographier là où pointe déjà le télescope — passer"; }
                    break;

                case 5:
                    if (serie) {
                        titre = "La série est en cours";
                        texte = "Tout est automatique : vous pouvez rentrer au chaud. Si quelque chose cloche, c'est écrit ici "
                            + "(et sur votre téléphone si l'alerte est activée).";
                        etat = seq.TempsRestantTexte; couleur = Turquoise;
                        b1 = "Voir la série dans N.I.N.A.";
                    } else if (fait[5]) {
                        texte = "Les photos de cette série sont sur le disque.";
                        etat = "✓ Photos terminées"; couleur = Vert;
                        b1 = "Voir dans N.I.N.A.";
                    } else {
                        texte = "Dernière vérification du nombre de photos et du temps de pose, puis le gros bouton vert du séquenceur. "
                            + "Prévu pour l'instant : " + seq.NbPhotosTexte + " photos de " + seq.PoseSecondesTexte + " s. " + seq.DureeEstimeeTexte;
                        etat = moment == 5 ? "Tout est prêt : c'est le moment" : "Après les étapes précédentes";
                        couleur = moment == 5 ? Turquoise : Gris;
                        b1 = "Aller lancer la série";
                    }
                    break;

                default:
                    if (seq.EstTerminee) {
                        titre = "Soirée terminée";
                        texte = "Pour ranger : parquez la monture, déconnectez le matériel dans l'onglet Équipement, remettez le bouchon, "
                            + "puis coupez les alimentations. Le bilan résume la nuit et explique comment assembler les photos.";
                        etat = SansPicto(seq.TitreBilan); couleur = seq.CouleurBilan ?? Vert;
                        b1 = seq.BilanDisponible ? "Ouvrir le bilan de la nuit" : "Voir dans N.I.N.A.";
                        b2 = "Ouvrir le dossier des photos";
                        passer = "Il reste du temps ? Préparer une autre série ce soir";
                    } else if (darks) {
                        titre = "Les darks sont en cours";
                        texte = "Le télescope est couvert : la caméra enregistre son propre « bruit », que le logiciel d'assemblage "
                            + "retirera de vos photos. Ne touchez à rien, c'est automatique.";
                        etat = seq.TempsRestantTexte; couleur = Turquoise;
                        b1 = "Voir les darks dans N.I.N.A.";
                    } else if (seq.EnAttenteDarks) {
                        texte = "Les photos sont faites. Avant de ranger : mettez le bouchon sur le télescope, puis lancez les darks "
                            + "(des photos dans le noir, avec les mêmes réglages). Ils rendent l'image finale bien plus propre.";
                        etat = "À vous : couvrez le télescope"; couleur = Turquoise;
                        b1 = "Aller lancer les darks";
                    } else {
                        texte = "Après la dernière photo : les darks (télescope couvert), puis le rangement. "
                            + "Cette étape s'ouvrira toute seule à la fin de la série.";
                        etat = "Après la série"; couleur = Gris;
                    }
                    break;
            }

            Poser(nameof(HeroNumero), HeroNumero, "ÉTAPE " + n + " SUR 6", v => HeroNumero = v);
            Poser(nameof(HeroChiffre), HeroChiffre, n.ToString(), v => HeroChiffre = v);
            Poser(nameof(HeroTitre), HeroTitre, titre, v => HeroTitre = v);
            Poser(nameof(HeroTexte), HeroTexte, texte, v => HeroTexte = v);
            Poser(nameof(HeroEtat), HeroEtat, etat ?? "", v => HeroEtat = v);
            Poser(nameof(CouleurHeroEtat), CouleurHeroEtat, couleur, v => CouleurHeroEtat = v);
            if (Bouton1Texte != b1) { Bouton1Texte = b1; RaisePropertyChanged(nameof(Bouton1Texte)); RaisePropertyChanged(nameof(Bouton1Visible)); }
            if (Bouton2Texte != b2) { Bouton2Texte = b2; RaisePropertyChanged(nameof(Bouton2Texte)); RaisePropertyChanged(nameof(Bouton2Visible)); }
            if (PasserTexte != passer) { PasserTexte = passer; RaisePropertyChanged(nameof(PasserTexte)); RaisePropertyChanged(nameof(PasserVisible)); }
        }

        /// <summary>Ne réveille l'écran que si la valeur a vraiment changé.</summary>
        private void Poser<T>(string nom, T avant, T apres, Action<T> ecrire) {
            if (EqualityComparer<T>.Default.Equals(avant, apres)) { return; }
            ecrire(apres);
            RaisePropertyChanged(nom);
        }

        /// <summary>
        /// Retire le pictogramme en tête d'un texte des panneaux (« ✅ Caméra… ») :
        /// certains émojis s'affichent mal dans cette fenêtre.
        /// </summary>
        private static string SansPicto(string texte) {
            if (string.IsNullOrEmpty(texte)) { return ""; }
            int i = 0;
            while (i < texte.Length && !char.IsLetterOrDigit(texte[i])) { i++; }
            return texte.Substring(i);
        }

        private static string Nombre(double valeur, string format) {
            return double.IsNaN(valeur) ? "—" : valeur.ToString(format, Francais);
        }

        // ------------------------------------------------------------------
        // Les boutons
        // ------------------------------------------------------------------

        private bool connexionEnCours;

        private async Task Action1() {
            var al = Alignement;
            var seq = Sequenceur;
            switch (EtapeAffichee) {
                case 1:
                    // On montre l'onglet Équipement : si N.I.N.A. pose une
                    // question (synchroniser la position ?), elle se voit.
                    SoireeLien.VersOnglet(ApplicationTab.EQUIPMENT);
                    if (connexionEnCours) { return; }
                    connexionEnCours = true;
                    try {
                        if (!camera.GetInfo().Connected) { await camera.Connect(); }
                        if (!monture.GetInfo().Connected) { await monture.Connect(); }
                    } finally { connexionEnCours = false; }
                    break;
                case 2: al.OngletIndex = 1; SoireeLien.VersPanneau(al); break;
                case 3: al.OngletIndex = 2; SoireeLien.VersPanneau(al); break;
                case 4:
                case 5: SoireeLien.VersPanneau(seq); break;
                default:
                    if (seq.EstTerminee && seq.BilanDisponible) { seq.OuvrirBilanCommand.Execute(null); }
                    else { SoireeLien.VersPanneau(seq); }
                    break;
            }
        }

        private void Action2() {
            if (EtapeAffichee == 1) { SoireeLien.VersOnglet(ApplicationTab.EQUIPMENT); }
            else if (EtapeAffichee == 6) { Sequenceur.OuvrirDossierCommand.Execute(null); }
        }

        private void Passer() {
            int n = EtapeAffichee;
            if (n >= 2 && n <= 4) { passees.Add(n); etapeChoisie = 0; Rafraichir(); }
            // Soirée terminée : le même lien sert à repartir pour une autre série
            else if (n == 6 && Sequenceur.EstTerminee) { Sequenceur.NouvelleSerieCommand.Execute(null); etapeChoisie = 0; Rafraichir(); }
        }

        private void ChoisirEtape(object numero) {
            if (numero is int n && n >= 1 && n <= 6) { etapeChoisie = n; Rafraichir(); }
        }

        // ------------------------------------------------------------------
        // L'horloge et le ciel
        // ------------------------------------------------------------------

        private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-CA");

        private void RafraichirHorloge() {
            var maintenant = DateTime.Now;
            Poser(nameof(HeureTexte), HeureTexte, maintenant.ToString("HH:mm"), v => HeureTexte = v);
            Poser(nameof(DateTexte), DateTexte, maintenant.ToString("dddd d MMMM", Francais), v => DateTexte = v);
            // Le curseur de la frise n'a pas besoin de bouger chaque seconde
            if ((maintenant - Maintenant).TotalSeconds >= 30) { Maintenant = maintenant; RaisePropertyChanged(nameof(Maintenant)); }
            if (!ReferenceEquals(Nuages, Sequenceur.PrevisionsNuages)) { Nuages = Sequenceur.PrevisionsNuages; RaisePropertyChanged(nameof(Nuages)); }
            RafraichirTexteNuit(maintenant);
        }

        private DateTime cielCalculeLe;
        private bool cielEnCalcul;
        private DateTime? debutNuit, finNuit;

        /// <summary>
        /// La course du Soleil sur 24 h (de midi à midi) et la Lune : calculés
        /// en arrière-plan, puis toutes les 10 minutes.
        /// </summary>
        private void RafraichirCielSiBesoin() {
            if (cielEnCalcul || (DateTime.Now - cielCalculeLe).TotalMinutes < 10) { return; }
            cielEnCalcul = true;
            cielCalculeLe = DateTime.Now;

            var astro = profil.ActiveProfile.AstrometrySettings;
            double lat = astro.Latitude, lon = astro.Longitude, elevation = astro.Elevation;

            Task.Run(() => {
                try {
                    var maintenant = DateTime.Now;
                    var midi = maintenant.Date.AddHours(12);
                    if (maintenant.Hour < 12) { midi = midi.AddDays(-1); }

                    const int points = 144; // un toutes les 10 minutes
                    var altitudes = new double[points];
                    DateTime? debut = null, fin = null;
                    for (int i = 0; i < points; i++) {
                        var t = midi.AddMinutes(10 * i);
                        altitudes[i] = SequenceurDockableVM.AltitudeSoleil(t, lat, lon, elevation);
                        if (debut == null && altitudes[i] < -12) { debut = t; }
                        else if (debut != null && fin == null && altitudes[i] >= -12) { fin = t; }
                    }

                    var observateur = new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation };
                    double lune = AstroUtil.GetMoonIllumination(maintenant, observateur);
                    double luneDemain = AstroUtil.GetMoonIllumination(maintenant.AddHours(12), observateur);

                    // Retour sur le fil d'interface pour toucher l'écran
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => {
                        AltitudesSoleil = altitudes;
                        DebutBarre = midi;
                        debutNuit = debut;
                        finNuit = fin;
                        LuneIllumination = lune;
                        LuneCroissante = luneDemain >= lune;
                        LuneTexte = "Lune éclairée à " + (lune * 100).ToString("0") + " % ("
                            + (LuneCroissante ? "croissante" : "décroissante") + ")"
                            + (lune > 0.6 ? " — elle éclaircit le ciel, visez loin d'elle" : lune < 0.25 ? " — ciel bien noir" : "");
                        NuitTexte = debut == null ? "Pas de nuit noire cette nuit : le Soleil reste trop près de l'horizon"
                            : "Nuit noire de " + Heure(debut.Value) + " à " + (fin.HasValue ? Heure(fin.Value) : "midi");
                        RaisePropertyChanged(nameof(AltitudesSoleil));
                        RaisePropertyChanged(nameof(DebutBarre));
                        RaisePropertyChanged(nameof(LuneIllumination));
                        RaisePropertyChanged(nameof(LuneCroissante));
                        RaisePropertyChanged(nameof(LuneTexte));
                        RaisePropertyChanged(nameof(NuitTexte));
                    }));
                } catch (Exception ex) {
                    Logger.Error(ex);
                } finally {
                    cielEnCalcul = false;
                }
            });
        }

        private void RafraichirTexteNuit(DateTime maintenant) {
            string texte = "";
            if (debutNuit.HasValue) {
                if (maintenant < debutNuit.Value) {
                    texte = "Nuit noire dans " + Duree(debutNuit.Value - maintenant);
                } else if (!finNuit.HasValue || maintenant < finNuit.Value) {
                    texte = finNuit.HasValue ? "Il fait nuit noire — encore " + Duree(finNuit.Value - maintenant) : "Il fait nuit noire";
                } else {
                    texte = "Le jour se lève";
                }
            }
            Poser(nameof(NuitEtatTexte), NuitEtatTexte, texte, v => NuitEtatTexte = v);
        }

        private static string Heure(DateTime instant) => instant.Hour + " h " + instant.Minute.ToString("00");

        private static string Duree(TimeSpan duree) {
            if (duree.TotalMinutes < 1) { return "moins d'une minute"; }
            if (duree.TotalHours < 1) { return duree.Minutes + " min"; }
            return (int)duree.TotalHours + " h " + duree.Minutes.ToString("00");
        }

        // ---- Couleurs (gelées : utilisables depuis n'importe quel fil) ----
        internal static readonly Brush Turquoise = Gele(0x2D, 0xD4, 0xBF);
        internal static readonly Brush Vert = Gele(0x5C, 0xD6, 0x8A);
        internal static readonly Brush Orange = Gele(0xFF, 0xB7, 0x4D);
        internal static readonly Brush Gris = Gele(0x8E, 0x99, 0xB3);

        private static Brush Gele(byte r, byte v, byte b) {
            var brosse = new SolidColorBrush(Color.FromRgb(r, v, b));
            brosse.Freeze();
            return brosse;
        }
    }

    /// <summary>Une commande qui reçoit un paramètre (ici : le numéro de l'étape cliquée).</summary>
    public class CommandeParametre : ICommand {
        private readonly Action<object> action;
        public CommandeParametre(Action<object> action) { this.action = action; }
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) {
            try { action(parameter); } catch (Exception ex) { Logger.Error(ex); }
        }
    }
}
