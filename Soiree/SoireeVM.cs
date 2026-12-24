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

    /// <summary>Une des six étapes de la soirée, telle qu'affichée en haut.</summary>
    public class EtapeSoiree : BaseINPC {
        public int Numero { get; }
        public string Titre { get; private set; }
        /// <summary>Le mot affiché sous le rond de l'étape (« Netteté »).</summary>
        public string Court { get; private set; }
        public bool EstPremiere => Numero == 1;
        public bool EstDerniere => Numero == 6;
        /// <summary>Ce que lit un lecteur d'écran, et l'info-bulle : l'étape et où elle en est.</summary>
        public string Bulle => Langue.T("Étape ") + Numero + " : " + Titre + (detail == "" ? "" : " — " + detail);

        /// <summary>Le nom de la ligne pour un lecteur d'écran (sinon il lirait le nom de la classe).</summary>
        public override string ToString() => Titre;

        public EtapeSoiree(int numero, string titre, string court) { Numero = numero; Titre = titre; Court = court; }

        /// <summary>La langue vient de changer (voir PhrasesGardees.cs).</summary>
        internal void Retraduire() {
            PhrasesGardees.Retraduire(this);
            detail = PhrasesGardees.Retraduire(detail);
            RaisePropertyChanged(string.Empty);
        }

        /// <summary>« afaire », « courante », « faite » ou « passee ».</summary>
        public string Etat { get => etat; set { if (etat != value) { etat = value; RaisePropertyChanged(); } } }
        private string etat = "afaire";

        /// <summary>La petite ligne sous le titre (« netteté 2,41 », « 12 / 60 photos »…).</summary>
        public string Detail { get => detail; set { if (detail != value) { detail = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(Bulle)); } } }
        private string detail = "";

        /// <summary>true = c'est celle dont le détail est affiché au centre.</summary>
        public bool Affichee { get => affichee; set { if (affichee != value) { affichee = value; RaisePropertyChanged(); } } }
        private bool affichee;
    }

    /// <summary>
    /// Le « cerveau » de la fenêtre « Ma soirée ».
    ///
    /// Il regarde, une fois par seconde, où en sont le matériel et les deux
    /// panneaux, et en déduit l'étape du moment.
    ///
    /// Il ne contient AUCUNE mécanique d'astronomie : ses boutons appuient
    /// simplement sur ceux des deux panneaux (leurs commandes), qui gardent
    /// tous leurs garde-fous. On peut donc tout faire d'ici sans quitter
    /// la fenêtre ; les panneaux de N.I.N.A. restent là pour les réglages
    /// avancés (un lien y mène à chaque étape).
    /// </summary>
    public partial class SoireeVM : BaseINPC {

        private readonly ICameraMediator camera;
        private readonly ITelescopeMediator monture;
        private readonly IProfileService profil;

        public AlignementPolaireDockableVM Alignement { get; }
        public SequenceurDockableVM Sequenceur { get; }

        public ObservableCollection<EtapeSoiree> Etapes { get; } = new ObservableCollection<EtapeSoiree> {
            new EtapeSoiree(1, Langue.T("Brancher et connecter"), Langue.T("Connecter")),
            new EtapeSoiree(2, Langue.T("Faire la mise au point"), Langue.T("Netteté")),
            new EtapeSoiree(3, Langue.T("Aligner sur le pôle"), Langue.T("Alignement")),
            new EtapeSoiree(4, Langue.T("Choisir la cible"), Langue.T("Cible")),
            new EtapeSoiree(5, Langue.T("Lancer la série de photos"), Langue.T("Photos")),
            new EtapeSoiree(6, Langue.T("Darks, puis ranger"), Langue.T("Ranger"))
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
            sequenceur.Occupation.Declarer("soiree", OccupationActuelle);
            this.camera = camera;
            this.monture = monture;
            this.profil = profil;

            Action1Command = new CommandeSimple(() => { if (Clics.Voulu("1")) { Appuyer(action1); } });
            Action2Command = new CommandeSimple(() => { if (Bouton2Arret ? Clics.ArretVoulu() : Clics.Voulu("2")) { Appuyer(action2); } });
            LienNinaCommand = new CommandeSimple(() => actionLien?.Invoke());
            PasserCommand = new CommandeSimple(() => { if (Clics.Voulu("passer")) { Passer(); } });
            ChoisirEtapeCommand = new CommandeParametre(ChoisirEtape);
            SuivreCommand = new CommandeSimple(() => { etapeChoisie = 0; Rafraichir(); });
            NouvelleSoireeCommand = new CommandeSimple(NouvelleSoiree);
            BasculerReglagesCommand = new CommandeSimple(() => ReglagesOuverts = !ReglagesOuverts);
            ToleranceMoinsCommand = new CommandeSimple(() => ChangerTolerance(-1));
            TolerancePlusCommand = new CommandeSimple(() => ChangerTolerance(+1));
            InitialiserMateriel();
            InitialiserEcran();
            InitialiserLieu();                              // voir SoireeLieu.cs

            animations = SoireeLien.Animations;
            toujoursAuDessus = SoireeLien.ToujoursAuDessus;

            Langue.Suivre(this);
            profil.ProfileChanged += QuandProfilChange;     // voir SoireeFermeture.cs
            Rafraichir();
            minuteur = MinuteurEcran.Demarrer(Langue.T("Ma soiree"), TimeSpan.FromSeconds(1), Rafraichir);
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
        /// <summary>Le petit lien « voir / régler dans N.I.N.A. » de l'étape.</summary>
        public string LienNinaTexte { get; private set; } = "";
        public bool LienNinaVisible => !string.IsNullOrEmpty(LienNinaTexte);
        /// <summary>Ce qui bloque, en orange (vide = rien).</summary>
        /// <summary>Le bandeau « suivi coupé », en haut de toutes les étapes (vide = pas de bandeau).</summary>
        public string SuiviAlerte { get; private set; } = "";
        public string HeroAlerte { get; private set; } = "";
        public bool HeroAlerteVisible => !string.IsNullOrEmpty(HeroAlerte);

        // Une seule de ces zones est visible à la fois, au centre
        public bool MontrerConnexion { get; private set; }
        /// <summary>Étape 2, avant de commencer : la durée des photos de réglage.</summary>
        public bool MontrerPoseReglage { get; private set; }
        public bool MontrerNettete { get; private set; }
        public bool MontrerAlignement { get; private set; }
        /// <summary>L'erreur et les vis à tourner : seulement une fois la mesure faite.</summary>
        public bool MontrerConsignes { get; private set; }
        /// <summary>L'erreur est passée sous la précision visée : il n'y a plus de vis à tourner.</summary>
        public bool AlignementReussi { get; private set; }
        /// <summary>Étape 4 : chercher une cible, la choisir, pointer.</summary>
        public bool MontrerCible { get; private set; }
        /// <summary>Étape 4, pendant que le télescope cherche la cible.</summary>
        public bool MontrerPointage { get; private set; }
        /// <summary>Étape 5, avant de lancer : nombre de photos et temps de pose.</summary>
        public bool MontrerReglagesSerie { get; private set; }
        public bool MontrerSerie { get; private set; }
        public bool MontrerBilan { get; private set; }

        // Textes des panneaux, débarrassés de leurs émojis
        public string ReglageInfo { get; private set; } = "";
        public string FraicheurAlignement { get; private set; } = "";
        public string EtoilesAlignement { get; private set; } = "";
        public string MessageCibleTexte { get; private set; } = "";
        public Brush CouleurMessageCible { get; private set; } = Gris;
        public string DureeSerieTexte { get; private set; } = "";

        // Les réglages qu'on change rarement : dans le volet de droite, à chaque étape
        private bool reglagesOuverts;
        public string ReglagesLienTexte { get; private set; } = "";
        public bool ReglagesLienVisible => !string.IsNullOrEmpty(ReglagesLienTexte);
        /// <summary>Étape 3 : monture GoTo, démarrer sur place, précision visée.</summary>
        public bool MontrerOptionsAlignement { get; private set; }
        /// <summary>Étape 4 : le morceau de ciel visible de chez vous.</summary>
        public bool MontrerFenetreCiel { get; private set; }
        /// <summary>Étape 5 : gain, darks, dithering, fin de série.</summary>
        public bool MontrerPlusReglages { get; private set; }
        public string ToleranceTexte { get; private set; } = "";
        public string ToleranceEffet { get; private set; } = "";
        public string FenetreResume { get; private set; } = "";

        public string CameraTexte { get; private set; } = "";
        public bool CameraOk { get; private set; }
        public string MontureTexte { get; private set; } = "";
        public bool MontureOk { get; private set; }

        public double Progression { get; private set; }
        public bool SerieTravaille { get; private set; }
        public string CompteurTexte { get; private set; } = "";
        public string CompteurLegende { get; private set; } = "";
        /// <summary>Mise au point et guidage : ce qui se passe, s'il y a quelque chose à dire.</summary>
        public string MaterielTexte { get; private set; } = "";
        public bool MaterielVisible { get; private set; }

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
        public string NuitTexte { get; private set; } = Langue.T("Calcul de la nuit…");
        public string NuitEtatTexte { get; private set; } = "";
        public double LuneIllumination { get; private set; }
        public bool LuneCroissante { get; private set; } = true;
        public string LuneTexte { get; private set; } = "";
        public IList<Tuple<DateTime, int>> Nuages { get; private set; }

        // Le matériel : seulement ce qui demande votre attention
        public string PretTitre { get; private set; } = "";
        public string MontureResume { get; private set; } = "";
        public ObservableCollection<LigneEtat> Soucis { get; } = new ObservableCollection<LigneEtat>();

        public ICommand Action1Command { get; }
        public ICommand Action2Command { get; }
        public ICommand LienNinaCommand { get; }
        public ICommand PasserCommand { get; }
        public ICommand ChoisirEtapeCommand { get; }
        public ICommand SuivreCommand { get; }
        public ICommand NouvelleSoireeCommand { get; }
        public ICommand BasculerReglagesCommand { get; }
        public ICommand ToleranceMoinsCommand { get; }
        public ICommand TolerancePlusCommand { get; }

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
                RafraichirLieu();
                RafraichirHorloge();
                RafraichirCielSiBesoin();
            } catch (Exception ex) {
                // Un minuteur d'écran ne doit jamais faire tomber N.I.N.A.
                if (derniereErreur != ex.Message) { derniereErreur = ex.Message; Logger.Error(ex); }
            }
        }

        /// <summary>« Ce soir » = dans les 14 dernières heures.</summary>
        private static bool CeSoir(DateTime? instant) {
            return instant.HasValue && CalculsNuit.MinutesEntre(instant.Value, DateTime.Now) < 14 * 60;
        }

        private void RafraichirEtapes() {
            var cam = camera.GetInfo();
            var mont = monture.GetInfo();
            var al = Alignement;
            var seq = Sequenceur;

            bool serie = seq.EnCours && !seq.DarksEnCours && !seq.FlatsEnCours;
            bool darks = seq.EnCours && seq.DarksEnCours;
            bool flats = seq.EnCours && seq.FlatsEnCours;

            // Un pointage vient-il de se terminer ? S'il a réussi (message
            // qui commence par ✅), on retient sur QUELLE cible.
            if (seq.PointageEnCours) { pointageVu = true; }
            else if (pointageVu) {
                pointageVu = false;
                bool juste = (seq.MessageCible ?? "").StartsWith("\u2705");
                ciblePointee = juste ? seq.CibleChoisie : null;
                pointageRate = juste ? "" : seq.MessageCible ?? "";
            }
            var cible = seq.CibleChoisie;
            if (cible == null) { cibleValidee = null; ciblePointee = null; }
            SuivreCourseCible(cible);

            // Ce qui est FAIT, d'après l'état réel
            var fait = new bool[8];
            fait[1] = cam.Connected && mont.Connected;
            fait[2] = CeSoir(al.MiseAuPointFaiteLe);
            fait[3] = CeSoir(al.AlignementTermineLe) && al.AlignementReussi;
            // Choisir une ligne dans la liste ne suffit pas : l'étape n'est
            // faite que quand vous cliquez sur « Continuer » (sinon la fenêtre
            // filerait à l'étape 5 avant que vous ayez pu pointer). Une série
            // lancée avec une cible vaut confirmation.
            if (cible != null && !seq.EnPreparation) { cibleValidee = cible; }
            fait[4] = cible != null && ReferenceEquals(cible, cibleValidee);
            fait[5] = darks || flats || seq.EnAttenteDarks || seq.EnAttenteFlats || seq.EstTerminee;
            fait[6] = seq.EstTerminee;

            // L'étape du moment. Une série qui tourne a toujours raison :
            // inutile de réclamer une mise au point pendant les photos.
            int moment;
            if (seq.EstTerminee) { moment = 7; }
            else if (darks || flats || seq.EnAttenteDarks || seq.EnAttenteFlats) { moment = 6; }
            else if (serie) { moment = 5; }
            else {
                moment = 5;
                for (int i = 1; i <= 4; i++) {
                    if (!fait[i] && !passees.Contains(i)) { moment = i; break; }
                }
            }

            // Si l'étape du moment change, on y revient : c'est là que ça se passe.
            // Sauf pendant le rangement : déconnecter ramène « le moment » à
            // l'étape 1, alors que vous lisez « c'est rangé » à l'étape 6.
            if (moment != EtapeDuMoment && !(etapeChoisie == 6 && RangementAffiche)) { etapeChoisie = 0; }
            int affichee = etapeChoisie != 0 ? etapeChoisie : Math.Min(moment, 6);
            bool suivi = etapeChoisie == 0 || etapeChoisie == Math.Min(moment, 6);

            // ---- Les étapes, en haut ----
            var details = new string[8];
            details[1] = fait[1] ? Langue.T("caméra et monture connectées")
                : cam.Connected ? Langue.T("il manque la monture")
                : mont.Connected ? Langue.T("il manque la caméra") : Langue.T("rien n'est connecté");
            details[2] = al.EnReglage ? Langue.T("réglage en cours…")
                : fait[2] ? Langue.T("netteté ") + Nombre(al.MeilleurHfrMiseAuPoint, "0.00") + Langue.T(" (petit = net)")
                : passees.Contains(2) ? Langue.T("passée ce soir") : Langue.T("des étoiles nettes avant tout");
            details[3] = (al.EnMesure || al.EnAjustement) ? Langue.T("en cours — erreur ") + al.ErreurTotaleTexte
                : fait[3] ? Langue.T("réussi — erreur ") + Nombre(al.ErreurFinaleAlignement, "0") + "′"
                : CeSoir(al.AlignementTermineLe) ? Langue.T("à reprendre — erreur ") + Nombre(al.ErreurFinaleAlignement, "0") + "′"
                : passees.Contains(3) ? Langue.T("passé ce soir") : Langue.T("pour des étoiles rondes");
            details[4] = seq.PointageEnCours ? Langue.T("pointage en cours…")
                : fait[4] ? cible.Nom
                : cible != null ? cible.Nom + Langue.T(" — à confirmer")
                : passees.Contains(4) ? Langue.T("là où pointe déjà le télescope") : Langue.T("facultatif");
            details[5] = serie ? seq.PhotosFaites + " / " + seq.NbPhotosTotal + Langue.T(" photos")
                : fait[5] ? Langue.T("photos terminées")
                : seq.NbPhotosTexte + Langue.T(" photos de ") + seq.PoseSecondesTexte + Langue.T(" s prévues");
            details[6] = darks ? seq.PhotosFaites + " / " + seq.NbPhotosTotal + Langue.T(" darks")
                : flats ? seq.PhotosFaites + " / " + seq.NbPhotosTotal + Langue.T(" flats")
                : seq.EnAttenteDarks ? Langue.T("couvrez le télescope")
                : seq.EnAttenteFlats ? Langue.T("mettez la lumière en place")
                : fait[6] ? Langue.T("soirée terminée") : Langue.T("en fin de soirée");

            foreach (var etape in Etapes) {
                int n = etape.Numero;
                etape.Etat = n == moment ? "courante"
                    : fait[n] ? "faite"
                    : n < moment ? "passee" : "afaire";
                etape.Detail = details[n];
                etape.Affichee = n == affichee;
            }

            // ---- Le matériel : tuiles de l'étape 1, rangement de l'étape 6
            // (voir SoireeMateriel.cs) ----
            if (affichee != EtapeAffichee) { reglagesOuverts = false; }
            RafraichirMateriel(cam, mont, affichee);

            // ---- Les réglages repliés de l'étape (seulement tant qu'on peut encore les changer) ----
            string lienReglages = affichee == 3 && al.EnAttente ? Langue.T("Options de l'alignement")
                : affichee == 4 && seq.EnPreparation ? Langue.T("Ma fenêtre de ciel")
                : affichee == 5 && seq.EnPreparation ? Langue.T("Plus de réglages") : "";
            if (lienReglages == "") { reglagesOuverts = false; }
            if (ReglagesLienTexte != lienReglages) { ReglagesLienTexte = lienReglages; RaisePropertyChanged(nameof(ReglagesLienTexte)); RaisePropertyChanged(nameof(ReglagesLienVisible)); }
            Poser(nameof(MontrerOptionsAlignement), MontrerOptionsAlignement, reglagesOuverts && affichee == 3, v => MontrerOptionsAlignement = v);
            Poser(nameof(MontrerFenetreCiel), MontrerFenetreCiel, reglagesOuverts && affichee == 4, v => MontrerFenetreCiel = v);
            Poser(nameof(MontrerPlusReglages), MontrerPlusReglages, reglagesOuverts && affichee == 5, v => MontrerPlusReglages = v);
            Poser(nameof(ToleranceTexte), ToleranceTexte, al.ToleranceArcmin.ToString("0.#", Langue.Culture) + "′", v => ToleranceTexte = v);
            Poser(nameof(ToleranceEffet), ToleranceEffet, Nettoyer(al.ToleranceEffetTexte), v => ToleranceEffet = v);
            Poser(nameof(FenetreResume), FenetreResume, Nettoyer(seq.FenetreCielResume), v => FenetreResume = v);

            // ---- « Tout est prêt ? » : le tableau de bord du séquenceur, sans
            // les lignes vertes (ici on ne garde que ce qui reste à régler) ----
            // Pendant la série, « Prêt à lancer » n'a plus de sens
            Poser(nameof(PretTitre), PretTitre, seq.EnCours ? Langue.T("La série tourne") : SansPicto(seq.TableauBordTitre), v => PretTitre = v);
            string etatMonture = SansPicto(al.MontureEtatTexte);
            Poser(nameof(MontureResume), MontureResume, mont.Connected && etatMonture != "" ? Langue.T("Monture : ") + etatMonture : "", v => MontureResume = v);
            // \u00ab \u2705 \u00bb = tout va bien, \u00ab \u00b7 \u00bb = sans objet : on ne garde que le reste
            int garde = 0;
            bool pareil = true;
            foreach (var ligne in seq.EtatsMateriel) {
                if (ligne.Texte.StartsWith("\u2705", StringComparison.Ordinal) || ligne.Texte.StartsWith("\u00b7", StringComparison.Ordinal)) { continue; }
                if (garde >= Soucis.Count || Soucis[garde].Texte != ligne.Texte) { pareil = false; break; }
                garde++;
            }
            // On ne refait la liste que si elle a changé (presque jamais, d'une seconde à l'autre)
            if (!pareil || garde != Soucis.Count) {
                Soucis.Clear();
                foreach (var ligne in seq.EtatsMateriel.Where(l => !l.Texte.StartsWith("\u2705") && !l.Texte.StartsWith("\u00b7"))) { Soucis.Add(ligne); }
            }

            // ---- La série ----
            double part = seq.NbPhotosTotal > 0 ? Math.Min(1.0, (double)seq.PhotosFaites / seq.NbPhotosTotal) : 0;
            Poser(nameof(Progression), Progression, seq.EnCours ? part : 0, v => Progression = v);
            Poser(nameof(SerieTravaille), SerieTravaille, seq.EnCours, v => SerieTravaille = v);
            Poser(nameof(CompteurTexte), CompteurTexte, seq.CompteurTexte, v => CompteurTexte = v);
            Poser(nameof(CompteurLegende), CompteurLegende, darks ? Langue.T("darks pris") : flats ? Langue.T("flats pris") : Langue.T("photos prises"), v => CompteurLegende = v);

            string materiel = seq.EnCours ? Nettoyer(seq.MessageMateriel) : "";
            Poser(nameof(MaterielVisible), MaterielVisible, materiel != "", v => MaterielVisible = v);
            Poser(nameof(MaterielTexte), MaterielTexte, materiel, v => MaterielTexte = v);

            // ---- Les textes des panneaux, sans leurs émojis ----
            Poser(nameof(ReglageInfo), ReglageInfo, Nettoyer(al.ReglageInfoTexte), v => ReglageInfo = v);
            Poser(nameof(FraicheurAlignement), FraicheurAlignement, Nettoyer(al.FraicheurTexte), v => FraicheurAlignement = v);
            Poser(nameof(EtoilesAlignement), EtoilesAlignement, Nettoyer(al.NbEtoilesTexte), v => EtoilesAlignement = v);
            string message = seq.MessageCible ?? "";
            // Un pointage raté s'explique au-dessus du bouton « Pointer », pas près de la recherche (voir ConstruireHero)
            Poser(nameof(MessageCibleTexte), MessageCibleTexte, message == pointageRate || message == Langue.T("Cliquez sur un objet dans la liste, puis sur « Pointer le télescope ».") ? "" : Nettoyer(message), v => MessageCibleTexte = v);
            Poser(nameof(CouleurMessageCible), CouleurMessageCible,
                message.StartsWith("\u2705") ? Vert : (message.StartsWith("\u274c") || message.StartsWith("\u26a0")) ? Orange : Gris,
                v => CouleurMessageCible = v);
            Poser(nameof(DureeSerieTexte), DureeSerieTexte, seq.DureeEstimeeTexte ?? "", v => DureeSerieTexte = v);

            // ---- Le centre ----
            // Les deux coches du panneau, ou son bouton qui passe au vert : la précision visée est atteinte
            Poser(nameof(AlignementReussi), AlignementReussi, al.EnAjustement
                && ((al.FlecheAzimut == "✓" && al.FlecheAltitude == "✓") || (al.TexteBoutonTerminer ?? "").Contains(Langue.T("RÉUSSI"))), v => AlignementReussi = v);
            ConstruireHero(affichee, moment, fait, serie, darks);
            RafraichirEcran(affichee, serie, darks);

            Poser(nameof(MontrerConnexion), MontrerConnexion, affichee == 1 && !ListeAppareilsVisible, v => MontrerConnexion = v);
            Poser(nameof(MontrerPoseReglage), MontrerPoseReglage, affichee == 2 && al.EnAttente, v => MontrerPoseReglage = v);
            Poser(nameof(MontrerNettete), MontrerNettete, affichee == 2 && al.EnReglage, v => MontrerNettete = v);
            Poser(nameof(MontrerAlignement), MontrerAlignement, affichee == 3 && (al.EnMesure || al.EnAjustement), v => MontrerAlignement = v);
            Poser(nameof(MontrerConsignes), MontrerConsignes, al.EnAjustement, v => MontrerConsignes = v);
            Poser(nameof(MontrerCible), MontrerCible, affichee == 4 && seq.EnPreparation && !seq.PointageEnCours, v => MontrerCible = v);
            Poser(nameof(MontrerPointage), MontrerPointage, affichee == 4 && seq.PointageEnCours, v => MontrerPointage = v);
            Poser(nameof(MontrerReglagesSerie), MontrerReglagesSerie, affichee == 5 && seq.EnPreparation, v => MontrerReglagesSerie = v);
            Poser(nameof(MontrerSerie), MontrerSerie, (affichee == 5 && serie) || (affichee == 6 && (darks || flats)), v => MontrerSerie = v);
            Poser(nameof(MontrerBilan), MontrerBilan, affichee == 6 && seq.EstTerminee, v => MontrerBilan = v);
            Poser(nameof(SuiviAlerte), SuiviAlerte, TexteSuiviCoupe(), v => SuiviAlerte = v);

            if (SuiviAuto != suivi) { SuiviAuto = suivi; RaisePropertyChanged(nameof(SuiviAuto)); RaisePropertyChanged(nameof(RetourVisible)); }
            Poser(nameof(EtapeDuMoment), EtapeDuMoment, moment, v => EtapeDuMoment = v);
            // En dernier : c'est ce changement-là qui déclenche l'animation du centre
            Poser(nameof(EtapeAffichee), EtapeAffichee, affichee, v => EtapeAffichee = v);

            // ---- La pastille ----
            string resume, resumeDetail;
            Brush couleur = Turquoise;
            if (moment == 7) { resume = Langue.T("Soirée terminée"); resumeDetail = Langue.T("le bilan est prêt"); couleur = Vert; }
            else if (serie || darks || flats) {
                resume = seq.ProgressionTexte;
                resumeDetail = seq.TempsRestantTexte;
                if (!string.IsNullOrEmpty(seq.AlerteBlocage)) { resumeDetail = seq.MontureAVerifier ? SansPicto(seq.AlerteBlocage) : Langue.T("aucune photo récente — à vérifier"); couleur = Orange; }
                else if (!string.IsNullOrEmpty(seq.AlerteEnDirect)) { resumeDetail = SansPicto(seq.AlerteEnDirect); couleur = Orange; }
                else if (SecuriteInquiete) { resumeDetail = SansPicto(seq.MessageSecurite); couleur = Orange; }
                else if (PhotoDouteuse) { resumeDetail = Langue.T("dernière photo à vérifier"); couleur = Orange; }
            } else {
                resume = Langue.T("Étape ") + moment + Langue.T(" sur 6");
                resumeDetail = Etapes[moment - 1].Titre;
            }
            Poser(nameof(ResumeTexte), ResumeTexte, resume ?? "", v => ResumeTexte = v);
            Poser(nameof(ResumeDetail), ResumeDetail, resumeDetail ?? "", v => ResumeDetail = v);
            Poser(nameof(CouleurResume), CouleurResume, couleur, v => CouleurResume = v);
        }

        /// <summary>
        /// Le grand panneau central : titre, explication, boutons.
        ///
        /// Chaque bouton reçoit ici son texte ET son action, ensemble : ainsi
        /// un clic fait toujours ce qui est écrit dessus, même si l'état a
        /// changé une demi-seconde avant.
        /// </summary>
        private void ConstruireHero(int n, int moment, bool[] fait, bool serie, bool darks) {
            var al = Alignement;
            var seq = Sequenceur;
            string titre = Etapes[n - 1].Titre, texte = "", etat = "", b1 = "", b2 = "", passer = "", passerLong = "", lien = "", alerte = "", icone = "Lancer", tonAlerte = "Attention";
            bool arret = false;   // le second bouton arrête ou annule quelque chose
            Action a1 = null, a2 = null, aLien = null;
            Brush couleur = Gris;

            switch (n) {
                case 1:
                    if (choixOuvert != "") {
                        // La liste des appareils prend la place des deux tuiles (voir SoireeMateriel.cs)
                        texte = Langue.T("Cliquez sur l'appareil à utiliser. Si l'ancien est encore connecté, il est d'abord déconnecté.");
                        etat = choixOuvert == "camera" ? Langue.T("Choix de la caméra") : Langue.T("Choix de la monture"); couleur = Turquoise;
                    } else if (fait[1]) {
                        texte = Langue.T("La caméra et la monture répondent. Rien d'autre à faire ici.");
                        etat = Langue.T("✓ Tout est connecté"); couleur = Vert;
                        echecConnexion = "";
                    } else if (connexionEnCours) {
                        texte = Langue.T("N.I.N.A. interroge les deux appareils. Comptez quelques secondes pour chacun.");
                        etat = Langue.T("Connexion en cours…"); couleur = Turquoise;
                    } else if (rechercheEnCours) {
                        // Liste refermée avant la fin : N.I.N.A. interroge encore les
                        // appareils, une connexion en même temps se mélangerait avec
                        texte = Langue.T("N.I.N.A. finit de chercher les appareils branchés. Encore quelques secondes.");
                        etat = Langue.T("Recherche en cours…"); couleur = Turquoise;
                    } else {
                        texte = Langue.T("Branchez la caméra et la monture (USB et alimentation), puis appuyez sur « Tout connecter ».");
                        etat = Langue.T("À faire maintenant"); couleur = Turquoise;
                        b1 = CameraOk ? Langue.T("Connecter ma monture") : MontureOk ? Langue.T("Connecter ma caméra") : Langue.T("Tout connecter");
                        icone = "Prise";
                        a1 = () => { _ = Connecter(); };
                        alerte = echecConnexion;
                    }
                    lien = Langue.T("Autres appareils (focuseur, roue à filtres…) : onglet Équipement de N.I.N.A.");
                    aLien = () => SoireeLien.VersOnglet(ApplicationTab.EQUIPMENT);
                    break;

                case 2:
                    texte = Langue.T("Visez une étoile bien visible. À chaque photo, un chiffre dit si c'est net : plus il est petit, mieux c'est.");
                    if (al.EnReglage) {
                        texte = Langue.T("Tournez la bague un tout petit peu, puis attendez la photo suivante.");
                        etat = Langue.T("Réglage en cours"); couleur = Turquoise;
                        b1 = Langue.T("C'est net : j'ai fini"); icone = "Coche";
                        a1 = () => al.ArreterReglageCommand.Execute(null);
                    } else if (!al.EnAttente) {
                        etat = Langue.T("L'alignement (étape 3) est en cours : terminez-le d'abord"); couleur = Gris;
                    } else {
                        if (fait[2]) { etat = Langue.T("✓ Faite ce soir — meilleure netteté ") + Nombre(al.MeilleurHfrMiseAuPoint, "0.00"); couleur = Vert; b1 = Langue.T("Refaire la mise au point"); }
                        else { etat = moment == 2 ? Langue.T("À faire maintenant") : Langue.T("Pas encore faite ce soir"); couleur = moment == 2 ? Turquoise : Gris; b1 = Langue.T("Commencer le réglage"); }
                        // OngletIndex : le panneau de N.I.N.A. montre le même onglet, si vous y jetez un œil
                        a1 = () => { al.OngletIndex = 1; al.CommencerReglageCommand.Execute(null); };
                    }
                    if (!fait[2] && al.EnAttente && !passees.Contains(2)) { passer = Langue.T("Déjà net : passer"); passerLong = Langue.T("Les étoiles sont déjà nettes — passer cette étape"); }
                    lien = Langue.T("Voir ce réglage dans le panneau de N.I.N.A.");
                    aLien = () => { al.OngletIndex = 1; SoireeLien.VersPanneau(al); };
                    alerte = Nettoyer(al.Avertissement);
                    break;

                case 3:
                    texte = Langue.T("La monture doit tourner autour du même axe que la Terre, sinon les étoiles s'étirent en traits.");
                    if (al.EnMesure) {
                        texte = al.MontureGoto
                            ? Langue.T("Trois photos, à trois endroits du ciel : la monture se déplace toute seule entre chacune. Le résultat s'affiche ici.")
                            : Langue.T("Trois photos, à trois endroits du ciel. Entre chacune, tournez la monture quand N.I.N.A. vous le demande.");
                        etat = al.MontureGoto ? Langue.T("Mesure en cours — ne touchez à rien") : Langue.T("Mesure en cours"); couleur = Turquoise;
                        // « Annuler » : le même mot que dans les messages du panneau
                        b2 = Langue.T("Annuler l'alignement");
                        a2 = () => al.ArreterCommand.Execute(null);
                        arret = true;
                    } else if (al.EnAjustement) {
                        texte = Langue.T("Une vis à la fois, un petit peu, puis attendez le chiffre suivant : il doit descendre.");
                        etat = Langue.T("À vous : suivez les flèches"); couleur = Turquoise; icone = "Coche";
                        b1 = Langue.T("M'arrêter là");
                        if (AlignementReussi) {
                            titre = Langue.T("C'est aligné");
                            texte = Langue.T("Ne touchez plus aux vis.");
                            etat = Langue.T("✓ Précision atteinte"); couleur = Vert;
                            b1 = Langue.T("Terminer");
                        }
                        a1 = () => al.ArreterCommand.Execute(null);
                    } else if (al.EnReglage) {
                        etat = Langue.T("La mise au point (étape 2) est en cours : terminez-la d'abord"); couleur = Gris;
                    } else {
                        if (fait[3]) { etat = Langue.T("✓ Réussi ce soir — erreur restante ") + Nombre(al.ErreurFinaleAlignement, "0") + "′"; couleur = Vert; b1 = Langue.T("Refaire l'alignement"); }
                        else if (CeSoir(al.AlignementTermineLe)) { etat = Langue.T("⚠ Arrêté à ") + Nombre(al.ErreurFinaleAlignement, "0") + Langue.T("′ — au-dessus de la précision visée"); couleur = Orange; b1 = Langue.T("Reprendre l'alignement"); icone = "Refaire"; }
                        else { etat = moment == 3 ? Langue.T("À faire maintenant : 5 à 10 minutes") : Langue.T("Pas encore fait ce soir"); couleur = moment == 3 ? Turquoise : Gris; b1 = Langue.T("Démarrer l'alignement"); }
                        a1 = () => { al.OngletIndex = 2; al.DemarrerCommand.Execute(null); };
                    }
                    if (!fait[3] && al.EnAttente && !passees.Contains(3)) { passer = Langue.T("Déjà aligné : passer"); passerLong = Langue.T("La monture n'a pas bougé depuis le dernier alignement — passer"); }
                    lien = Langue.T("Voir le panneau complet dans N.I.N.A.");
                    aLien = () => { al.OngletIndex = 2; SoireeLien.VersPanneau(al); };
                    string avis = al.TppaAbsent
                        ? Langue.T("Le plugin « Three Point Polar Alignment » n'est pas installé dans N.I.N.A. : l'alignement ne peut pas démarrer. Le panneau de N.I.N.A. explique comment l'installer.")
                        : Nettoyer(al.Avertissement);
                    // Réussi : les plaintes de TPPA (qui s'arrête à ce moment-là) n'ont plus d'intérêt
                    if (avis != "" && !AlignementReussi) { alerte = avis; tonAlerte = (al.Avertissement ?? "").StartsWith("⏳") ? "Info" : "Attention"; }
                    break;

                case 4: {
                    var cible = seq.CibleChoisie;
                    texte = seq.Resultats.Count > 0 ? Langue.T("Choisissez dans la liste, puis pointez le télescope dessus.")
                        : Langue.T("Tapez un nom (M31, M42…), ou laissez-vous guider : le plugin sait ce qui se voit bien ce soir.");
                    Action valider = () => { cibleValidee = Sequenceur.CibleChoisie; etapeChoisie = 0; };
                    if (!seq.EnPreparation) {
                        texte = Langue.T("La cible se choisit avant de lancer la série.");
                        etat = cible != null ? Langue.T("✓ Cible de la série : ") + cible.Nom : Langue.T("Série lancée là où pointait le télescope");
                        couleur = cible != null ? Vert : Gris;
                    } else if (seq.PointageEnCours) {
                        // L'étape réelle, dite par le séquenceur : « Photo du ciel pour vérifier (essai 1 sur 3) »…
                        etat = seq.EtapePointage != "" ? seq.EtapePointage : Langue.T("Pointage en cours"); couleur = Turquoise;
                        texte = Langue.T("Le télescope se déplace, puis vérifie par une photo qu'il vise juste.");
                        b2 = Langue.T("Annuler le pointage");
                        a2 = () => seq.AnnulerPointageCommand.Execute(null);
                        arret = true;
                    } else if (cible == null) {
                        etat = moment == 4 ? Langue.T("À faire maintenant") : Langue.T("Aucune cible choisie"); couleur = moment == 4 ? Turquoise : Gris;
                        if (seq.Resultats.Count == 0) { b1 = Langue.T("Me proposer des cibles"); icone = "Idee"; a1 = () => seq.ProposerCiblesCommand.Execute(null); }
                    } else if (ReferenceEquals(cible, ciblePointee)) {
                        etat = Langue.T("✓ Télescope pointé sur ") + cible.Nom; couleur = Vert;
                        if (!fait[4]) { b1 = Langue.T("Continuer vers la série"); icone = "VersDroite"; a1 = valider; }
                        b2 = Langue.T("Pointer à nouveau");
                        a2 = () => seq.PointerCommand.Execute(null);
                    } else {
                        etat = (fait[4] ? Langue.T("✓ Cible retenue : ") : Langue.T("Cible choisie : ")) + cible.Nom; couleur = fait[4] ? Vert : Turquoise;
                        b1 = Langue.T("Pointer le télescope"); icone = "Cible";
                        a1 = () => seq.PointerCommand.Execute(null);
                        // Sans pointage maintenant, la série centrera elle-même la cible à son départ
                        if (!fait[4]) { b2 = Langue.T("Continuer sans pointer"); a2 = valider; }
                    }
                    if (seq.EnPreparation && !seq.PointageEnCours) {
                        if (pointageRate != "" && pointageRate == seq.MessageCible) { alerte = SansPicto(Nettoyer(pointageRate)); }
                        if (cible != null) { passer = Langue.T("Sans cible"); passerLong = Langue.T("Finalement, pas de cible : photographier là où pointe déjà le télescope"); }
                        else if (!passees.Contains(4)) { passer = Langue.T("Sans cible"); passerLong = Langue.T("Photographier là où pointe déjà le télescope — passer"); }
                    }
                    lien = Langue.T("Voir le panneau complet dans N.I.N.A.");
                    aLien = () => SoireeLien.VersPanneau(seq);
                    break;
                }

                case 5:
                    if (serie) {
                        titre = Langue.T("La série est en cours");
                        if (seq.CibleChoisie != null) { titre = seq.CibleChoisie.Nom; }
                        (etat, couleur) = Sante();
                        (alerte, tonAlerte) = MessageSerie();
                        arret = true;
                        b2 = TexteArret(seq, Langue.T("Arrêter la série"));
                        a2 = () => seq.ArreterCommand.Execute(null);
                        lien = Langue.T("Ajouter des photos, voir le détail : panneau dans N.I.N.A.");
                    } else if (fait[5]) {
                        texte = Langue.T("Les photos de cette série sont sur le disque.");
                        etat = Langue.T("✓ Photos terminées"); couleur = Vert;
                        lien = Langue.T("Voir le panneau dans N.I.N.A.");
                    } else {
                        texte = (seq.CibleChoisie != null ? Langue.T("Cible : ") + seq.CibleChoisie.Nom + "." : Langue.T("Sans cible choisie : là où pointe déjà le télescope."))
                            + " " + Langue.T("Une fois lancée, la série se déroule toute seule.");
                        etat = moment == 5 ? Langue.T("C'est le moment") : Langue.T("Après les étapes précédentes");
                        couleur = moment == 5 ? Turquoise : Gris;
                        // Des avertissements attendent ? Le panneau demande un second clic pour confirmer
                        // (la raison s'affiche juste au-dessus) ; l'autre bouton permet de faire marche arrière.
                        b1 = Langue.T("Lancer la série");
                        if ((seq.TexteBoutonGo ?? "").Contains(Langue.T("QUAND MÊME"))) {
                            b1 = Langue.T("Lancer quand même");
                            b2 = Langue.T("Pas encore");
                            // Reposer un réglage à la même valeur suffit : le séquenceur oublie sa
                            // demande de confirmation et revérifiera tout au prochain clic
                            a2 = () => seq.NbPhotosTexte = seq.NbPhotosTexte;
                        }
                        a1 = () => seq.DemarrerCommand.Execute(null);
                        // Le panneau cite son propre bouton, en capitales : ici il s'appelle autrement
                        alerte = Nettoyer(seq.Avertissement).Replace(Langue.T("LANCER QUAND MÊME"), Langue.T("Lancer quand même"));
                        lien = Langue.T("Le reste (refroidissement, filtre…) : panneau dans N.I.N.A.");
                    }
                    aLien = () => SoireeLien.VersPanneau(seq);
                    break;

                default:
                    if (seq.EstTerminee) {
                        titre = Langue.T("Soirée terminée");
                        texte = Langue.T("Le bilan résume la nuit et explique comment assembler les photos.");
                        icone = "Bilan";
                        etat = SansPicto(seq.TitreBilan); couleur = seq.CouleurBilan ?? Vert;
                        if (seq.BilanDisponible) { b1 = Langue.T("Ouvrir le bilan de la nuit"); a1 = () => seq.OuvrirBilanCommand.Execute(null); }
                        b2 = Langue.T("Ouvrir le dossier des photos");
                        a2 = () => seq.OuvrirDossierCommand.Execute(null);
                        passer = Langue.T("Une autre série"); passerLong = Langue.T("Il reste du temps ? Préparer une autre série ce soir");
                    } else if (darks) {
                        titre = Langue.T("Les darks sont en cours");
                        texte = Langue.T("La caméra enregistre son propre « bruit » dans le noir : le logiciel d'assemblage le retirera de vos photos.");
                        (etat, couleur) = Sante();
                        (alerte, tonAlerte) = MessageSerie();
                        arret = true;
                        b2 = TexteArret(seq, Langue.T("Arrêter les darks"));
                        a2 = () => seq.ArreterCommand.Execute(null);
                    } else if (seq.EnCours && seq.FlatsEnCours) {
                        titre = Langue.T("Les flats sont en cours");
                        texte = Langue.T("La caméra photographie votre lumière bien unie : quelques essais pour trouver le bon temps de pose, puis les flats. Laissez tout en place, c'est automatique.");
                        etat = seq.TempsRestantTexte; couleur = Turquoise;
                        b2 = TexteArret(seq, Langue.T("Arrêter les flats"));
                        a2 = () => seq.ArreterCommand.Execute(null);
                    } else if (seq.EnAttenteFlats) {
                        string consigne = seq.AttenteFlatsTexte ?? "";
                        bool souci = consigne.StartsWith("\u26a0");
                        if (souci) { alerte = Nettoyer(consigne); }
                        texte = Langue.T("Les flats, des photos d'une lumière bien unie, effacent les coins sombres et les ombres de poussières. ")
                            + (souci ? "" : Nettoyer(consigne) + " ")
                            + Langue.T("Pas d'écran lumineux ? Une tablette toute blanche, ou un tee-shirt blanc bien tendu et éclairé de loin, fait l'affaire.");
                        etat = Langue.T("À vous : mettez la lumière en place"); couleur = Turquoise;
                        b1 = Langue.T("Lumière en place : lancer les flats");
                        a1 = () => seq.LancerFlatsCommand.Execute(null);
                        b2 = Langue.T("Continuer sans flats");
                        a2 = () => seq.PasserFlatsCommand.Execute(null);
                        if (seq.FlatsReportables) { passer = Langue.T("Faire les flats plus tard, après les darks"); }
                    } else if (seq.EnAttenteDarks) {
                        titre = Langue.T("Mettez le bouchon");
                        texte = Langue.T("Les photos sont faites. Il reste les darks : des photos dans le noir, qui rendent l'image finale bien plus propre.");
                        etat = Langue.T("À vous : couvrez le télescope"); couleur = Turquoise;
                        b1 = Langue.T("C'est couvert : lancer les darks");
                        a1 = () => seq.LancerDarksCommand.Execute(null);
                        b2 = Langue.T("Terminer sans darks");
                        a2 = () => seq.PasserDarksCommand.Execute(null);
                        // Le panneau écrit là son refus (« la caméra n'est plus connectée »)
                        if (seq.VerificationBouchon) {
                            texte = Langue.T("Un instant : une courte photo d'essai vérifie que le bouchon est bien en place.");
                            etat = Langue.T("Vérification du bouchon…"); couleur = Gris;
                            b1 = ""; a1 = null;
                        } else if ((seq.AttenteDarksTexte ?? "").StartsWith("\u26a0")) { alerte = Nettoyer(seq.AttenteDarksTexte); }
                    } else {
                        texte = Langue.T("Après la dernière photo : les darks (télescope couvert), puis le rangement. ")
                            + Langue.T("Cette étape s'ouvrira toute seule à la fin de la série.");
                        etat = Langue.T("Après la série"); couleur = Gris;
                    }
                    lien = Langue.T("Voir le panneau dans N.I.N.A.");
                    aLien = () => SoireeLien.VersPanneau(seq);
                    break;
            }

            action1 = a1;
            action2 = a2;
            actionLien = aLien;

            Poser(nameof(HeroNumero), HeroNumero, Langue.T("ÉTAPE ") + n + Langue.T(" SUR 6"), v => HeroNumero = v);
            Poser(nameof(HeroChiffre), HeroChiffre, n.ToString(), v => HeroChiffre = v);
            Poser(nameof(HeroTitre), HeroTitre, titre, v => HeroTitre = v);
            Poser(nameof(HeroTexte), HeroTexte, texte, v => HeroTexte = v);
            Poser(nameof(HeroEtat), HeroEtat, etat ?? "", v => HeroEtat = v);
            Poser(nameof(CouleurHeroEtat), CouleurHeroEtat, couleur, v => CouleurHeroEtat = v);
            if (Bouton1Texte != b1) { Bouton1Texte = b1; Clics.Change("1"); RaisePropertyChanged(nameof(Bouton1Texte)); RaisePropertyChanged(nameof(Bouton1Visible)); }
            if (Bouton2Texte != b2) { Bouton2Texte = b2; Clics.Change("2"); RaisePropertyChanged(nameof(Bouton2Texte)); RaisePropertyChanged(nameof(Bouton2Visible)); }
            Poser(nameof(Bouton1Icone), Bouton1Icone, icone, v => Bouton1Icone = v);
            Poser(nameof(Bouton2Arret), Bouton2Arret, arret, v => Bouton2Arret = v);
            Poser(nameof(PasserBulle), PasserBulle, passerLong, v => PasserBulle = v);
            Poser(nameof(HeroAlerteTon), HeroAlerteTon, tonAlerte, v => HeroAlerteTon = v);
            // Un mot sur le bouton, la phrase entière dans son info-bulle
            Poser(nameof(LienNinaBulle), LienNinaBulle, lien, v => LienNinaBulle = v);
            if (lien != "") { lien = Langue.T("Voir dans N.I.N.A."); }
            if (PasserTexte != passer) { PasserTexte = passer; Clics.Change("passer"); RaisePropertyChanged(nameof(PasserTexte)); RaisePropertyChanged(nameof(PasserVisible)); }
            if (LienNinaTexte != lien) { LienNinaTexte = lien; RaisePropertyChanged(nameof(LienNinaTexte)); RaisePropertyChanged(nameof(LienNinaVisible)); }
            alerte = alerte ?? "";
            if (HeroAlerte != alerte) { HeroAlerte = alerte; RaisePropertyChanged(nameof(HeroAlerte)); RaisePropertyChanged(nameof(HeroAlerteVisible)); }
        }

        /// <summary>
        /// Le suivi coupé gâche toutes les photos : dit à chaque étape. TPPA
        /// l'a coupé : on explique pourquoi. Sinon (monture tout juste
        /// connectée, coupé à la main), une phrase simple. Une fois la soirée
        /// terminée, un suivi coupé est normal : c'est nous qui l'arrêtons.
        /// </summary>
        private string TexteSuiviCoupe() {
            if (!Alignement.BoutonSuiviVisible || MontrerBilan) { return ""; }
            return Alignement.SuiviCoupeTexte != ""
                ? Alignement.SuiviCoupeTexte
                : Langue.T("La monture ne suit pas le ciel. Le suivi se remettra en marche au lancement de la série, ou tout de suite avec ce bouton.");
        }

        /// <summary>Le bouton d'arrêt : « Arrêt en cours… » une fois cliqué (le panneau le sait).</summary>
        private static string TexteArret(SequenceurDockableVM seq, string normal) {
            return (seq.TexteBoutonArret ?? "").Contains(Langue.T("Arrêt en cours")) ? Langue.T("Arrêt en cours…") : normal;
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

        /// <summary>
        /// Retire TOUS les émojis d'un texte des panneaux (ils s'affichent en
        /// carrés vides ici), en gardant ⚠ et les flèches ; ✅ devient ✓.
        /// </summary>
        private static string Nettoyer(string texte) {
            if (string.IsNullOrEmpty(texte)) { return ""; }
            var propre = new System.Text.StringBuilder(texte.Length);
            foreach (char c in texte) {
                if (c == '\u2705') { propre.Append('\u2713'); continue; }
                if (c == '\u274c') { propre.Append('\u2717'); continue; }
                if (c == '\u2714') { propre.Append('\u2713'); continue; }
                if (c == '\u26a0' || c == '\u2713' || c == '\u2717') { propre.Append(c); continue; }
                if (char.IsSurrogate(c) || c == '\ufe0f' || c == '\u200d') { continue; }       // émojis récents
                if ((c >= '\u2300' && c <= '\u23ff') || (c >= '\u2600' && c <= '\u27bf')      // sabliers, pictos
                    || (c >= '\u2b00' && c <= '\u2bff')) { continue; }                         // étoile jaune
                propre.Append(c);
            }
            // Un émoji retiré en tête de ligne laisse une espace : on la retire aussi
            return string.Join("\n", propre.ToString().Split('\n').Select(l => l.Trim())).Trim();
        }

        private static string Nombre(double valeur, string format) {
            return double.IsNaN(valeur) ? "—" : valeur.ToString(format, Langue.Culture);
        }

        // ------------------------------------------------------------------
        // Les boutons
        // ------------------------------------------------------------------

        // Ce que font les deux boutons et le lien de l'étape affichée
        // (posés par ConstruireHero, en même temps que leur texte)
        private Action action1, action2, actionLien;

        // La cible confirmée par « Continuer », et celle sur laquelle le
        // dernier pointage a réussi
        private CibleTrouvee cibleValidee, ciblePointee;
        private bool pointageVu;
        private string pointageRate = "";   // le message du dernier pointage raté (il monte au-dessus des boutons)

        private bool connexionEnCours;
        private string echecConnexion = "";

        /// <summary>Écarte le second clic d'un double clic (voir GardeClic.cs).</summary>
        public GardeClic Clics { get; } = new GardeClic();

        /// <summary>Un clic sur un bouton : l'action, puis l'écran tout de suite à jour.</summary>
        private void Appuyer(Action action) {
            if (action == null) { return; }
            action();
            Rafraichir();
        }

        /// <summary>
        /// Connecte la caméra puis la monture du profil, sans quitter la
        /// fenêtre. Si N.I.N.A. pose une question (synchroniser la position
        /// de la monture ?), sa boîte s'ouvre par-dessus, comme d'habitude.
        /// </summary>
        private async Task Connecter() {
            if (connexionEnCours || rechercheEnCours || changementEnCours) { return; }
            connexionEnCours = true;
            echecConnexion = "";
            var rates = new List<string>();
            try {
                // Une exception sur un appareil ne doit pas empêcher d'essayer l'autre
                try { if (!camera.GetInfo().Connected && !await camera.Connect()) { rates.Add(Langue.T("la caméra")); } }
                catch (Exception ex) { Logger.Error(ex); rates.Add(Langue.T("la caméra")); }
                Rafraichir();
                try { if (!monture.GetInfo().Connected && !await monture.Connect()) { rates.Add(Langue.T("la monture")); } }
                catch (Exception ex) { Logger.Error(ex); rates.Add(Langue.T("la monture")); }
            } finally {
                connexionEnCours = false;
                if (rates.Count > 0) {
                    echecConnexion = Langue.T("Pas de réponse de ") + string.Join(Langue.T(" ni de "), rates) + Langue.T(". Vérifiez le câble USB et l'alimentation, puis recliquez. ")
                        + Langue.T("Si ce n'est pas le bon appareil qui est affiché, cliquez sur « Changer » dans sa tuile.");
                }
                Rafraichir();
            }
        }

        /// <summary>« Recommencer une nouvelle soirée » : on repart de la première
        /// étape à faire. Une série finie retenait l'écran sur « Soirée
        /// terminée » : on la referme aussi (photos et bilan restent sur le disque).</summary>
        private void NouvelleSoiree() {
            if (Sequenceur.EstTerminee) { Sequenceur.NouvelleSerieCommand.Execute(null); cibleValidee = null; }
            passees.Clear();
            etapeChoisie = 0;
            FermerVolets();
            Rafraichir();
            PrevenirVolet();
        }

        private void Passer() {
            int n = EtapeAffichee;
            if (n >= 2 && n <= 4) {
                // Étape 4 : « pas de cible » efface aussi celle qui était choisie
                if (n == 4 && Sequenceur.EnPreparation) { Sequenceur.CibleChoisie = null; }
                passees.Add(n); etapeChoisie = 0; Rafraichir();
            }
            // Escale des flats : le même lien les remet après les darks
            else if (n == 6 && Sequenceur.FlatsReportables) { Sequenceur.FlatsApresDarksCommand.Execute(null); Rafraichir(); }
            // Soirée terminée : le même lien sert à repartir pour une autre série
            else if (n == 6 && Sequenceur.EstTerminee) { Sequenceur.NouvelleSerieCommand.Execute(null); etapeChoisie = 0; Rafraichir(); }
        }

        /// <summary>
        /// La précision visée de l'alignement, par pas d'une demi-minute
        /// d'arc (mêmes bornes que la réglette du panneau : 0,5 à 30).
        /// </summary>
        private void ChangerTolerance(int sens) {
            double valeur = Math.Round(Alignement.ToleranceArcmin * 2) / 2 + 0.5 * sens;
            Alignement.ToleranceArcmin = Math.Max(0.5, Math.Min(30, valeur));
            Rafraichir();
        }

        private void ChoisirEtape(object numero) {
            if (numero is int n && n >= 1 && n <= 6) { etapeChoisie = n; Rafraichir(); }
        }

        // ------------------------------------------------------------------
        // L'horloge et le ciel
        // ------------------------------------------------------------------

        private void RafraichirHorloge() {
            var maintenant = DateTime.Now;
            Poser(nameof(HeureTexte), HeureTexte, maintenant.ToString("HH:mm"), v => HeureTexte = v);
            Poser(nameof(DateTexte), DateTexte, maintenant.ToString("dddd d MMMM", Langue.Culture), v => DateTexte = v);
            // Le curseur de la frise n'a pas besoin de bouger chaque seconde
            if ((maintenant - Maintenant).TotalSeconds >= 30) { Maintenant = maintenant; RaisePropertyChanged(nameof(Maintenant)); }
            if (!ReferenceEquals(Nuages, Sequenceur.PrevisionsNuages)) { Nuages = Sequenceur.PrevisionsNuages; RaisePropertyChanged(nameof(Nuages)); }
            RafraichirTexteNuit(maintenant);
        }

        private DateTime cielCalculeLe;
        private bool cielEnCalcul;
        private DateTime? debutNuit, finNuit;
        private bool nuitVraimentNoire = true;

        /// <summary>
        /// La nuit annoncée à l'écran, en numéros de points (un toutes les 10
        /// minutes). Nuit noire = Soleil à plus de 18° sous l'horizon, la
        /// définition des astronomes. L'été, sous nos latitudes, il ne descend
        /// parfois pas si bas : on donne alors les heures où le ciel est assez
        /// sombre pour photographier (12°, comme le séquenceur), sans parler
        /// de nuit noire.
        /// </summary>
        public static (bool noire, (int debut, int? fin)? heures) NuitDe(double[] altitudes) {
            foreach (double seuil in new[] { -18.0, CalculsNuit.SoleilNuitNoire }) {
                int debut = Array.FindIndex(altitudes, a => a < seuil);
                if (debut < 0) { continue; }
                int fin = Array.FindIndex(altitudes, debut, a => a >= seuil);
                return (seuil == -18.0, (debut, fin < 0 ? (int?)null : fin));
            }
            return (false, null);
        }

        /// <summary>
        /// La course du Soleil sur 24 h (de midi à midi) et la Lune : calculés
        /// en arrière-plan, puis toutes les 10 minutes.
        /// </summary>
        private void RafraichirCielSiBesoin() {
            if (cielEnCalcul || (DateTime.UtcNow - cielCalculeLe).TotalMinutes < 10) { return; }
            cielEnCalcul = true;
            cielCalculeLe = DateTime.UtcNow;

            var lieu = LieuDuProfil();
            var (lat, lon, elevation) = lieu;

            Task.Run(() => {
                try {
                    var maintenant = DateTime.Now;
                    var midi = maintenant.Date.AddHours(12);
                    if (maintenant.Hour < 12) { midi = midi.AddDays(-1); }

                    const int points = 144; // un toutes les 10 minutes
                    var altitudes = new double[points];
                    // Des minutes vraies, pas des minutes de pendule : la nuit
                    // du changement d'heure, la pendule saute d'une heure
                    for (int i = 0; i < points; i++) {
                        altitudes[i] = SequenceurDockableVM.AltitudeSoleil(CalculsNuit.HeureDans(midi, 10 * i), lat, lon, elevation);
                    }
                    var (noir, sousLeSeuil) = NuitDe(altitudes);
                    DateTime? debut = sousLeSeuil == null ? null : CalculsNuit.HeureDans(midi, 10 * sousLeSeuil.Value.debut);
                    DateTime? fin = sousLeSeuil?.fin == null ? null : CalculsNuit.HeureDans(midi, 10 * sousLeSeuil.Value.fin.Value);

                    var observateur = new ObserverInfo { Latitude = lat, Longitude = lon, Elevation = elevation };
                    double lune = AstroUtil.GetMoonIllumination(maintenant, observateur);
                    double luneDemain = AstroUtil.GetMoonIllumination(maintenant.AddHours(12), observateur);

                    // Retour sur le fil d'interface pour toucher l'écran
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => {
                        // Le lieu a changé pendant le calcul : ces heures-là ne valent plus rien
                        if (lieu != LieuDuProfil()) { cielCalculeLe = DateTime.MinValue; return; }
                        DebutBarre = midi;
                        LuneIllumination = lune;
                        LuneCroissante = luneDemain >= lune;
                        LuneTexte = Langue.T("Lune éclairée à ") + (lune * 100).ToString("0") + " % ("
                            + (LuneCroissante ? Langue.T("croissante") : Langue.T("décroissante")) + ")"
                            + (lune > 0.6 ? Langue.T(" — elle éclaircit le ciel, visez loin d'elle") : lune < 0.25 ? Langue.T(" — ciel bien noir") : "");
                        RaisePropertyChanged(nameof(DebutBarre));
                        RaisePropertyChanged(nameof(LuneIllumination));
                        RaisePropertyChanged(nameof(LuneCroissante));
                        RaisePropertyChanged(nameof(LuneTexte));
                        // La Lune est la même pour tous ; la nuit, elle, dépend du lieu
                        if (Calculs.SansLieu(lat, lon)) { return; }

                        AltitudesSoleil = altitudes;
                        debutNuit = debut;
                        finNuit = fin;
                        nuitVraimentNoire = noir;
                        NuitTexte = debut == null ? Langue.T("Pas de nuit noire cette nuit : le Soleil reste trop près de l'horizon")
                            : (noir ? Langue.T("Nuit noire de ") : Langue.T("Ciel sombre de ")) + Heure(debut.Value) + Langue.T(" à ") + (fin.HasValue ? Heure(fin.Value) : Langue.T("midi"))
                                + (noir ? "" : Langue.T(", sans devenir tout à fait noir en cette saison"));
                        RaisePropertyChanged(nameof(AltitudesSoleil));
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
            string texte = LieuNonRegle ? Langue.T("Lieu non réglé") : "";
            if (debutNuit.HasValue) {
                double avant = CalculsNuit.MinutesEntre(maintenant, debutNuit.Value);
                double reste = finNuit.HasValue ? CalculsNuit.MinutesEntre(maintenant, finNuit.Value) : double.PositiveInfinity;
                if (avant > 0) {
                    texte = (nuitVraimentNoire ? Langue.T("Nuit noire dans ") : Langue.T("Ciel sombre dans ")) + Duree(TimeSpan.FromMinutes(avant));
                } else if (reste > 0) {
                    texte = double.IsInfinity(reste)
                        ? (nuitVraimentNoire ? Langue.T("Il fait nuit noire") : Langue.T("Le ciel est sombre"))
                        : (nuitVraimentNoire ? Langue.T("Il fait nuit noire — encore ") : Langue.T("Le ciel est sombre — encore ")) + Duree(TimeSpan.FromMinutes(reste));
                } else {
                    texte = Langue.T("Le jour se lève");
                }
            }
            Poser(nameof(NuitEtatTexte), NuitEtatTexte, texte, v => NuitEtatTexte = v);
        }

        private static string Heure(DateTime instant) => Langue.EnAnglais ? instant.ToString(Langue.FormatHeure) : instant.Hour + " h " + instant.Minute.ToString("00");

        private static string Duree(TimeSpan duree) {
            if (duree.TotalMinutes < 1) { return Langue.T("moins d'une minute"); }
            if (duree.TotalHours < 1) { return duree.Minutes + Langue.T(" min"); }
            return (int)duree.TotalHours + " h " + duree.Minutes.ToString("00") + (Langue.EnAnglais ? " min" : "");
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
