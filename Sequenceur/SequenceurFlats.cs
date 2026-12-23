using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.FlatDevice;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.WPF.Base.Interfaces.Mediator;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // Les flats : des photos d'une lumière bien unie, pour effacer les coins
    // sombres et les ombres de poussières.
    //
    //  1. escale « posez l'écran lumineux » (on peut passer, ou reporter
    //     après les darks) ;
    //  2. l'instruction officielle AutoExposureFlat de N.I.N.A. cherche le
    //     bon temps de pose, puis prend les flats ;
    //  3. contrôle, puis les darks s'ils sont demandés, ou le bilan.
    //
    // Les règles (ordre, seuils, diagnostic) sont dans PlanMateriel.cs.
    //
    // C'est une séquence À PART, comme les darks : ni surveillance des
    // étoiles, ni fenêtre de ciel, ni hauteur minimale. Rien de ce qui
    // arrête une série de photos ne peut couper les flats.
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        private const string TitreSequenceFlats = "Flats (Mode Débutant)";

        // En dessous, l'obturateur et le scintillement de l'écran laissent
        // des bandes : on conseille de baisser la lumière la prochaine fois
        private const double PoseFlatConfortable = 0.1;

        private bool flatsEnCours;          // la série actuelle, ce sont les flats
        private bool flatsRegles;           // faits, ou refusés
        private bool flatsReportes;         // « plus tard, après les darks »
        private bool darksRegles;           // faits, ou refusés
        private int nbFlatsFaits;           // enregistrés, tous essais compris
        private int nbDarksFaits;
        private int nbPhotosPrevues;        // le nombre de PHOTOS demandé (flats et darks réutilisent nbPhotosTotal)
        private int nbFlatsBrules;          // flats de cet essai avec trop de pixels « pleins »
        private string raisonSerieEcourtee = "";
        private AutoExposureFlat flatAuto;

        // ------------------------------------------------------------------
        // Réglages et textes de l'écran
        // ------------------------------------------------------------------

        /// <summary>« Flats à la fin de la série » (non par défaut).</summary>
        public bool FlatsActif {
            get => reglages.GetValueBoolean(nameof(FlatsActif), false);
            set { reglages.SetValueBoolean(nameof(FlatsActif), value); RaisePropertyChanged(); }
        }

        public string NbFlatsTexte {
            get => reglages.GetValueString(nameof(NbFlatsTexte), "20");
            set { reglages.SetValueString(nameof(NbFlatsTexte), value); RaisePropertyChanged(); }
        }

        public bool EnAttenteFlats => phase == Phase.AttenteFlats;

        /// <summary>true = la série en cours est celle des flats.</summary>
        public bool FlatsEnCours => flatsEnCours;

        /// <summary>Flats ou darks : on ne photographie plus le ciel, ses
        /// surveillances n'ont rien à dire.</summary>
        private bool CalibrationEnCours => darksEnCours || flatsEnCours;

        public string TitreAttenteFlats { get; private set; } = "";
        public string AttenteFlatsTexte { get; private set; } = "";
        public Brush CouleurAttenteFlats => TitreAttenteFlats.StartsWith("⚠") ? BrosseOrange : BrosseVert;

        /// <summary>« Plus tard » n'a de sens que s'il reste des darks à faire.</summary>
        public bool FlatsReportables => EnAttenteFlats && !flatsReportes && DarksActif && !darksRegles;

        public ICommand LancerFlatsCommand { get; private set; }
        public ICommand FlatsApresDarksCommand { get; private set; }
        public ICommand PasserFlatsCommand { get; private set; }

        private void PreparerCommandesFlats() {
            LancerFlatsCommand = new CommandeAsync(LancerFlats);
            FlatsApresDarksCommand = new CommandeSimple(ReporterFlats);
            PasserFlatsCommand = new CommandeSimple(PasserFlats);
        }

        /// <summary>Nouvelle série, nouvelle session : on repart de zéro.</summary>
        private void OublierFlats() {
            EcouterFlat(null);
            flatsEnCours = false;
            flatsRegles = false;
            flatsReportes = false;
            darksRegles = false;
            nbFlatsFaits = 0;
            nbDarksFaits = 0;
            nbPhotosPrevues = 0;
            nbFlatsBrules = 0;
            raisonSerieEcourtee = "";
        }

        // Où poser la lumière : dépend du matériel branché
        private string ConsigneFlats() {
            var panneau = flatDeviceMediator.GetInfo();
            if (panneau.Connected && panneau.SupportsOpenClose) {
                return Langue.T("Votre panneau à flats motorisé est connecté : il se ferme et s'allume tout seul, rien à poser. Lancez.");
            }
            if (panneau.Connected) {
                return Langue.T("Posez votre panneau à flats sur le tube (il s'allumera tout seul), sans toucher à la mise au point ni tourner la caméra, puis lancez.");
            }
            return Langue.T("Posez l'écran lumineux sur le tube, sans toucher à la mise au point ni tourner la caméra, puis lancez.");
        }

        // ------------------------------------------------------------------
        // L'escale
        // ------------------------------------------------------------------

        /// <summary>
        /// Appelé à la fin des photos. true = l'écran des flats est affiché,
        /// il n'y a plus rien à conclure pour l'instant.
        /// </summary>
        private bool ProposerFlats(int faites, bool complete, string raisonArretAuto) {
            if (PlanFlats.EscaleSuivante(FlatsActif, flatsRegles, flatsReportes, DarksActif, darksRegles) != Escale.Flats) { return false; }
            nbLightsFaits = faites;
            nbPhotosPrevues = nbPhotosTotal;
            raisonSerieEcourtee = complete ? "" : arretDemande ? Langue.T("arrêtée à votre demande") : raisonArretAuto;

            // Les flats n'ont pas besoin du froid : sans darks derrière eux,
            // la caméra se réchauffe pendant ce temps-là
            if (!DarksActif) { RechaufferSiDiffere(); }

            TitreAttenteFlats = complete ? Langue.T("✅ Photos terminées !")
                : Langue.T("⏹ Série arrêtée — ") + faites + Langue.T(" photo") + (faites > 1 ? "s" : "") + Langue.T(" dans la boîte");
            AttenteFlatsTexte = (complete ? "" : Langue.T("Série écourtée (") + raisonSerieEcourtee + "). ")
                + Langue.T("Place aux flats, deux ou trois minutes. ") + ConsigneFlats();
            phase = Phase.AttenteFlats;
            NotifierToutChange();
            if (!arretDemande) {
                EnvoyerAlerte(complete ? Langue.T("Photos terminees - place aux flats") : Langue.T("Serie ecourtee - place aux flats"),
                    (complete ? "✅ " + faites + Langue.T(" photos finies ! ") : "⏹ " + faites + Langue.T(" photos sur ") + nbPhotosPrevues + " (" + raisonArretAuto + "). ")
                    + "💡 " + ConsigneFlats(), true);
            }
            return true;
        }

        /// <summary>
        /// Les darks sont finis ou refusés : si les flats les attendaient,
        /// c'est leur tour. false = rien à faire, on peut conclure.
        /// </summary>
        private bool ReprendreFlatsReportes(int darksFaits, bool cameraEnForme) {
            darksRegles = true;
            nbDarksFaits = darksFaits;
            if (!cameraEnForme || nbLightsFaits <= 0
                || PlanFlats.EscaleSuivante(FlatsActif, flatsRegles, flatsReportes, DarksActif, darksRegles) != Escale.Flats) { return false; }
            RetourAuxPhotos();
            RechaufferSiDiffere();
            TitreAttenteFlats = darksFaits > 0 ? Langue.T("✅ Darks terminés — il reste les flats") : Langue.T("Il reste les flats");
            AttenteFlatsTexte = Langue.T("Retirez le bouchon. ") + ConsigneFlats();
            phase = Phase.AttenteFlats;
            NotifierToutChange();
            if (!arretDemande && darksFaits > 0) {
                EnvoyerAlerte(Langue.T("Darks finis - il reste les flats"), "✅ " + darksFaits + Langue.T(" darks faits. ") + AttenteFlatsTexte);
            }
            return true;
        }

        /// <summary>Flats et darks empruntent les compteurs de la série : on
        /// remet ceux des photos, pour le bilan.</summary>
        private void RetourAuxPhotos() {
            flatsEnCours = false;
            darksEnCours = false;
            if (nbPhotosPrevues > 0) { nbPhotosTotal = nbPhotosPrevues; }
            PhotosFaites = nbLightsFaits;
        }

        private void ReporterFlats() {
            if (!FlatsReportables) { return; }
            flatsReportes = true;
            AllerAuxDarks(Langue.T("Les flats attendront la fin des darks."));
        }

        private void PasserFlats() {
            if (phase != Phase.AttenteFlats) { return; }
            flatsRegles = true;
            ContinuerApresFlats(nbFlatsFaits > 0 ? nbFlatsFaits + Langue.T(" flats sont enregistrés.") : Langue.T("Flats sautés."));
        }

        private void ContinuerApresFlats(string phrase) {
            if (PlanFlats.EscaleSuivante(FlatsActif, flatsRegles, flatsReportes, DarksActif, darksRegles) == Escale.Darks) {
                AllerAuxDarks(phrase);
            } else {
                ConclureApresFlats();
            }
        }

        private void AllerAuxDarks(string phrase) {
            TitreAttenteDarks = nbFlatsFaits > 0 ? Langue.T("✅ Flats terminés !") : Langue.T("🌡 Place aux darks");
            AttenteDarksTexte = phrase + Langue.T(" Avant de ranger : les darks ! Couvrez le télescope (bouchon sur le tube), puis lancez.");
            phase = Phase.AttenteDarks;
            NotifierToutChange();
        }

        /// <summary>Photos, flats et darks sont réglés : le bilan.</summary>
        private void ConclureApresFlats() {
            phase = Phase.Terminee;
            RechaufferSiDiffere();
            bool complete = nbLightsFaits >= nbPhotosTotal;
            TitreBilan = complete ? (nbFlatsFaits > 0 ? Langue.T("✅ Série complète !") : Langue.T("✅ Série terminée !")) : Langue.T("⏹ Série arrêtée");
            ResumeBilan = complete
                ? nbLightsFaits + Langue.T(" photos de ") + poseSecondesEnCours.ToString("0.#", Langue.Culture) + Langue.T(" s sont dans la boîte. Bravo !")
                : nbLightsFaits + Langue.T(" photos sur ") + nbPhotosTotal + Langue.T(" prévues sont dans la boîte, toutes enregistrées.")
                    + (raisonSerieEcourtee != "" ? Langue.T("\nPourquoi : ") + raisonSerieEcourtee + "." : "");
            if (nbDarksFaits > 0) { ResumeBilan += "\n+ " + nbDarksFaits + Langue.T(" darks."); }
            CouleurBilan = complete && PhrasePhotosVides == "" ? BrosseVert : BrosseOrange;
            CorrigerBilanSiFichiersPerdus(nbLightsFaits, nbDarksFaits);
            ResumeBilan += PhraseFlatsBilan + PhrasePhotosVides;
            GenererBilanNuit(nbLightsFaits, nbDarksFaits);
            NotifierToutChange();
            if (FichiersPerdus) {
                EnvoyerAlerte(Langue.T("Photos non enregistrees"), PhraseFichiersPerdus, true);
            } else if (!arretDemande) {
                EnvoyerAlerte(Langue.T("Nuit complete"), "✅ " + nbLightsFaits + Langue.T(" photos")
                    + (nbFlatsFaits > 0 ? " + " + nbFlatsFaits + Langue.T(" flats") : "")
                    + (nbDarksFaits > 0 ? " + " + nbDarksFaits + Langue.T(" darks") : "")
                    + Langue.T(". Vous pouvez ranger le matériel, bravo !"));
            }
        }

        /// <summary>À ajouter au résumé final (vide s'il n'y a pas eu de flats).</summary>
        private string PhraseFlatsBilan => nbFlatsFaits > 0 ? "\n+ " + nbFlatsFaits + Langue.T(" flats : les coins sombres et les poussières s'effaceront à l'empilement.") : "";

        // ------------------------------------------------------------------
        // La prise des flats
        // ------------------------------------------------------------------

        private async Task LancerFlats() {
            if (phase != Phase.AttenteFlats) { return; }
            if (!cameraMediator.GetInfo().Connected) {
                AttenteFlatsTexte = Langue.T("⚠ La caméra n'est plus connectée ! Reconnectez-la (onglet Équipement > Caméra) puis relancez les flats.");
                RaisePropertyChanged(nameof(AttenteFlatsTexte));
                return;
            }

            string refus = Occupation.Refus("sequenceur");
            if (refus != "") {
                AttenteFlatsTexte = refus;
                RaisePropertyChanged(nameof(AttenteFlatsTexte));
                return;
            }

            int nbFlats = EntierOuDefaut(NbFlatsTexte, 20);

            var racine = new SequenceRootContainer();
            var zoneDebut = new StartAreaContainer();
            var zoneCibles = new TargetAreaContainer();
            racine.Add(zoneDebut);
            racine.Add(zoneCibles);
            racine.Add(new EndAreaContainer());
            racine.SequenceTitle = TitreSequenceFlats;

            // Le suivi ne sert à rien devant un écran, et plus rien ne
            // surveille le méridien : on l'arrête, une fois (comme pour les
            // darks). Face au ciel de l'aube c'est même mieux : les dernières
            // étoiles bougent d'une image à l'autre et disparaissent.
            var monture = telescopeMediator.GetInfo();
            if (monture.Connected && !monture.AtPark) {
                zoneDebut.Add(new SetTracking(telescopeMediator) { TrackingMode = TrackingMode.Stopped });
            }

            var conteneurCible = fabrique.Cible();
            conteneurCible.Name = "Flats";
            conteneurCible.Target.TargetName = nomCibleEnCours; // rangés avec les photos (le type FLAT les distingue)

            var flat = fabrique.FlatAutomatique(flatDeviceMediator);
            flat.MinExposure = PlanFlats.PoseMin;
            flat.MaxExposure = PlanFlats.PoseMax;
            flat.HistogramTargetPercentage = PlanFlats.Cible;
            flat.HistogramTolerancePercentage = PlanFlats.Tolerance;
            var prise = flat.GetExposureItem();
            prise.Gain = gainEnCours;           // les mêmes réglages que les photos ;
            prise.Offset = offsetEnCours;       // seul le temps de pose change
            prise.Binning = new BinningMode(binningEnCours, binningEnCours);
            flat.GetIterations().Iterations = nbFlats;
            // Le même filtre : chacun a ses propres poussières
            if (filtreEnCours != null && filterWheelMediator.GetInfo().Connected) { flat.GetSwitchFilterItem().Filter = filtreEnCours; }
            var panneau = flatDeviceMediator.GetInfo();
            if (panneau.Connected) {
                flat.GetSetBrightnessItem().Brightness = PlanFlats.LuminositePanneau(panneau.MinBrightness, panneau.MaxBrightness);
            }
            conteneurCible.Add(flat);
            zoneCibles.Add(conteneurCible);

            EcouterFlat(flat);
            boucle = flat.GetIterations();
            priseEnCours = prise;
            flatsEnCours = true;
            nbFlatsBrules = 0;
            nbPhotosTotal = nbFlats;
            PhotosFaites = 0;
            arretDemande = false;
            DerniereImage = null;
            NbEtoilesTexte = "";
            VerdictPhoto = "";
            NotesSerie = nbFlats + Langue.T(" flats, mêmes réglages que les photos · la caméra cherche seule le bon temps de pose");
            ReinitialiserSurveillance();
            ReinitialiserSecurite();
            phase = Phase.EnCours;
            NotifierToutChange();

            try {
                sequenceMediator.SetAdvancedSequence(racine);
                await sequenceMediator.StartAdvancedSequence(false);
                await TerminerSerie(null);
            } catch (Exception ex) {
                await TerminerSerie(ex);
            }
        }

        // Le compteur de l'instruction de prise de vue : les essais de temps
        // de pose, eux, ne comptent pas
        private void EcouterFlat(AutoExposureFlat flat) {
            if (flatAuto != null) { flatAuto.GetExposureItem().PropertyChanged -= QuandFlatPris; }
            flatAuto = flat;
            if (flatAuto != null) { flatAuto.GetExposureItem().PropertyChanged += QuandFlatPris; }
        }

        // (Fil de la séquence, pas celui de l'interface.)
        private void QuandFlatPris(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(TakeExposure.ExposureCount) || !(sender is TakeExposure prise) || !flatsEnCours) { return; }
            try {
                derniereActivite = DateTime.UtcNow;
                PhotosFaites = prise.ExposureCount;
                RaisePropertyChanged(nameof(PhotosFaites));
                RaisePropertyChanged(nameof(ProgressionTexte));
                RaisePropertyChanged(nameof(TempsRestantTexte));
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        /// <summary>« Il reste environ… », version flats.</summary>
        private string TempsRestantFlats {
            get {
                if (PhotosFaites <= 0) { return Langue.T("La caméra cherche le bon temps de pose… (une minute ou deux)"); }
                double pose = priseEnCours?.ExposureTime ?? 1;
                var reste = TimeSpan.FromSeconds(Math.Max(0, nbPhotosTotal - PhotosFaites) * (pose + 3));
                return Langue.T("Temps de pose trouvé : ") + EcrirePose(pose) + Langue.T(" · il reste environ ") + FormatDuree(reste);
            }
        }

        private static string EcrirePose(double secondes) {
            return secondes.ToString(secondes < 1 ? "0.###" : "0.#") + " s";
        }

        /// <summary>Chaque flat ENREGISTRÉ : est-il brûlé par endroits ?</summary>
        private void ControlerFlat(ImageSavedEventArgs e) {
            var stats = e?.Statistics;
            if (stats == null || !flatsEnCours) { return; }
            var camera = cameraMediator.GetInfo();
            long pixels = (long)camera.XSize * camera.YSize / Math.Max(1, binningEnCours * binningEnCours);
            if (PlanFlats.EstSature(stats.Max, stats.MaxOccurrences, stats.BitDepth, pixels)) { nbFlatsBrules++; }
        }

        // ------------------------------------------------------------------
        // La fin des flats
        // ------------------------------------------------------------------

        /// <summary>Réussis : la suite. Sinon : retour à l'escale, avec
        /// l'explication, pour réessayer ou passer. Les photos, elles, ne
        /// risquent rien.</summary>
        private void TerminerFlats(Exception erreur) {
            int demandes = nbPhotosTotal;
            int faits = flatAuto?.GetExposureItem().ExposureCount ?? 0;
            double pose = flatAuto?.GetExposureItem().ExposureTime ?? 0;
            bool mesure = (flatAuto?.DeterminedHistogramADU ?? 0) > 0; // au moins une image d'essai est arrivée
            bool arrete = arretDemande;
            EcouterFlat(null);
            // (Des flats brûlés sont à jeter : le bilan ne les compte pas.)
            bool brules = faits > 0 && nbFlatsBrules * 2 > faits;
            if (!brules) { nbFlatsFaits += faits; }
            RetourAuxPhotos();
            string deja = faits > 0 ? faits + Langue.T(" flats sur ") + demandes + Langue.T(" sont enregistrés. ") : "";

            if (faits >= demandes && !brules) {
                flatsRegles = true;
                string phrase = faits + Langue.T(" flats de ") + EcrirePose(pose) + Langue.T(" sont enregistrés.");
                if (pose < PoseFlatConfortable) {
                    phrase += Langue.T(" 💡 Le temps de pose est très court : la prochaine fois, baissez la lumière ou ajoutez une feuille blanche, ce sera plus régulier.");
                }
                bool resteDarks = DarksActif && !darksRegles;
                ContinuerApresFlats(phrase);
                if (resteDarks) {
                    EnvoyerAlerte(Langue.T("Flats finis - place aux darks"), "✅ " + phrase + Langue.T(" 🌡 Mettez le bouchon sur le tube, puis lancez les darks dans N.I.N.A."));
                }
                return;
            }

            if (faits >= demandes) { // tous pris, mais brûlés
                TitreAttenteFlats = Langue.T("⚠ Flats trop clairs par endroits");
                AttenteFlatsTexte = Langue.T("⚠ La lumière n'est pas assez régulière : une partie de l'image est toute blanche. Étalez-la mieux (feuille ou tee-shirt blanc bien tendu, lampe plus loin) et relancez, ou passez à la suite. Pensez alors à supprimer ces flats avant l'empilement.");
            } else if (erreur != null) {
                TitreAttenteFlats = Langue.T("⚠ Les flats se sont arrêtés sur une erreur");
                AttenteFlatsTexte = "⚠ " + deja + Langue.T("Détail technique : ") + erreur.Message + Langue.T("\nVos photos ne risquent rien. Réessayez, ou passez.");
            } else if (!cameraMediator.GetInfo().Connected) {
                TitreAttenteFlats = Langue.T("⚠ La caméra ne répond plus");
                AttenteFlatsTexte = "⚠ " + deja + Langue.T("Vérifiez son câble et son alimentation, reconnectez-la dans N.I.N.A., puis relancez.");
            } else if (arrete) {
                TitreAttenteFlats = Langue.T("⏹ Flats arrêtés");
                AttenteFlatsTexte = deja + Langue.T("Relancez quand vous voulez, ou passez à la suite.");
            } else if (faits > 0) {
                TitreAttenteFlats = Langue.T("⚠ Il manque des flats");
                AttenteFlatsTexte = "⚠ " + deja + Langue.T("Les autres n'ont pas pu être pris. Relancez pour en refaire, ou passez à la suite.");
            } else if (!mesure) {
                // Aucun essai n'a abouti : la caméra a refusé la pose. La
                // lumière n'y est pour rien, inutile d'accuser l'écran.
                TitreAttenteFlats = Langue.T("⚠ La caméra n'a pas réussi à prendre de flat");
                AttenteFlatsTexte = "⚠ " + Langue.T("Aucune image d'essai n'est arrivée. Vérifiez le câble et l'alimentation de la caméra, puis relancez. ")
                    + Langue.T("Le détail est dans le journal de N.I.N.A.") + Langue.T(" Vos photos ne risquent rien.");
            } else {
                TitreAttenteFlats = Langue.T("⚠ Pas de bon temps de pose trouvé");
                AttenteFlatsTexte = "⚠ " + ExpliquerEchecFlat(PlanFlats.Diagnostiquer(pose)) + Langue.T(" Vos photos ne risquent rien.");
            }
            phase = Phase.AttenteFlats;
            NotifierToutChange();
        }

        private static string ExpliquerEchecFlat(SouciFlat souci) {
            switch (souci) {
                case SouciFlat.TropSombre:
                    return Langue.T("Pas assez de lumière, même en posant dix secondes. Avez-vous retiré le bouchon ? Montez la luminosité de l'écran, ou enlevez une épaisseur de tissu, puis relancez.");
                case SouciFlat.TropClair:
                    return Langue.T("Trop de lumière, même avec la pose la plus courte. Baissez la luminosité de l'écran, ou ajoutez une feuille ou un tee-shirt blanc devant le tube, puis relancez.");
                default:
                    return Langue.T("La lumière change d'une image à l'autre. Coupez la luminosité automatique et la mise en veille de l'écran, calez-le bien contre le tube, puis relancez. Avec le ciel de l'aube, qui s'éclaircit vite, relancez tout de suite.");
            }
        }
    }
}
