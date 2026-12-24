using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.Autofocus;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Guider;
using NINA.Sequencer.Trigger.Autofocus;
using NINA.Sequencer.Trigger.Guider;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // Le moteur de mise au point et la caméra de guidage, branchés sur la
    // série. Uniquement des instructions OFFICIELLES de N.I.N.A. :
    //
    //  départ  : centrage -> filtre -> mise au point -> guidage -> photos
    //  pendant : N.I.N.A. refait la netteté et relance le guidage s'il tombe
    //  fin     : on lâche l'étoile guide avant de parquer
    //
    // Quoi ajouter, et dans quel ordre : PlanMateriel.cs (testé à part).
    // Sans moteur ni guidage le plan est vide, et rien de ce fichier ne
    // touche à la nuit.
    // ----------------------------------------------------------------------
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Les réglages
        // ------------------------------------------------------------------

        /// <summary>« Refaire la mise au point toute seule » (non par défaut).</summary>
        public bool MiseAuPointAutoActif {
            get => reglages.GetValueBoolean(nameof(MiseAuPointAutoActif), false);
            set { reglages.SetValueBoolean(nameof(MiseAuPointAutoActif), value); RaisePropertyChanged(); RaisePropertyChanged(nameof(MiseAuPointVisible)); }
        }

        /// <summary>… au moins toutes les X minutes.</summary>
        public string MiseAuPointMinutesTexte {
            get => reglages.GetValueString(nameof(MiseAuPointMinutesTexte), "120");
            set { reglages.SetValueString(nameof(MiseAuPointMinutesTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>… ou quand la température a changé de X degrés.</summary>
        public string MiseAuPointDegresTexte {
            get => reglages.GetValueString(nameof(MiseAuPointDegresTexte), "2");
            set { reglages.SetValueString(nameof(MiseAuPointDegresTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>… ou quand les étoiles ont grossi de X %.</summary>
        public string MiseAuPointNetteteTexte {
            get => reglages.GetValueString(nameof(MiseAuPointNetteteTexte), "15");
            set { reglages.SetValueString(nameof(MiseAuPointNetteteTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>L'interrupteur n'est montré qu'à ceux qui ont un moteur.</summary>
        public bool MiseAuPointVisible => MiseAuPointAutoActif || focuserMediator.GetInfo().Connected;

        // ------------------------------------------------------------------
        // Le plan de la nuit
        // ------------------------------------------------------------------

        // Après une mise au point ratée : la série continue avec la netteté
        // d'avant (N.I.N.A. remet le moteur où il était), et on réessaie une
        // demi-heure plus tard. Trois échecs de suite : on n'insiste plus.
        private const int ReposMiseAuPointMinutes = 30;

        // Guidage perdu : trois essais, puis dix minutes de photos sans
        // guidage avant de réessayer. On n'abandonne jamais tout à fait : un
        // nuage finit par passer.
        private const int ReposGuidageMinutes = 10;

        private PlanMateriel planMateriel = PlanMateriel.Etablir(null);
        private GardienDeclencheurs gardienMiseAuPoint;
        private GardienDeclencheurs gardienGuidage;
        private FilterInfo filtreEnCours;          // le filtre de la série (null = on n'y touche pas)
        private StopGuiding arretGuidageFin;       // l'arrêt prévu dans la zone de fin
        private bool guidageAArreter;              // nous l'avons démarré : à nous de l'arrêter
        private AutofocusAfterTimeTrigger miseAuPointTemps;
        private double miseAuPointMinutes;
        private string messageMiseAuPoint = "";
        private string messageGuidage = "";
        private bool alerteGuidageEnvoyee;

        /// <summary>Ce que fait le matériel, en clair (vide = rien à dire).</summary>
        public string MessageMateriel {
            get {
                var lignes = new List<string>();
                if (gardienMiseAuPoint?.EnTravail == true) {
                    lignes.Add(Langue.T("🔍 Mise au point en cours : N.I.N.A. prend quelques photos floues exprès, c'est normal."));
                } else if (messageMiseAuPoint != "") { lignes.Add(messageMiseAuPoint); }
                if (messageGuidage != "") { lignes.Add(messageGuidage); }
                return string.Join("\n", lignes);
            }
        }

        /// <summary>Le guideur branché : aucun, dithering seul, ou un vrai.</summary>
        private TypeGuideur LireGuideur() {
            var infos = guiderMediator.GetInfo();
            return PlanMateriel.ReconnaitreGuideur(infos.Connected, infos.DeviceId);
        }

        /// <summary>
        /// À appeler juste avant d'ajouter la boucle des photos : filtre, mise
        /// au point, guidage. Renvoie ce qu'il faut ajouter aux notes.
        /// </summary>
        private string AjouterDepartMateriel(SequenceContainer conteneurCible) {
            OublierMateriel();
            bool focuser = focuserMediator.GetInfo().Connected;
            planMateriel = PlanMateriel.Etablir(new SituationMateriel {
                FocuserConnecte = focuser,
                MiseAuPointVoulue = MiseAuPointAutoActif,
                RoueConnectee = filterWheelMediator.GetInfo().Connected,
                FiltreChoisi = filtreEnCours != null,
                Guideur = LireGuideur()
            });

            var notes = "";
            if (planMateriel.AvecMiseAuPoint) {
                gardienMiseAuPoint = new GardienDeclencheurs(
                    new GardeFou(1, TimeSpan.FromMinutes(ReposMiseAuPointMinutes), 3),
                    ApresMiseAuPointRatee, ApresMiseAuPointReussie, DonnerSigneDeVie);
                notes += Langue.T("Mise au point automatique · ");
            } else if (MiseAuPointAutoActif && !focuser) {
                notes += Langue.T("Mise au point automatique ignorée (moteur non connecté) · ");
            }
            if (planMateriel.AvecGuidage) {
                gardienGuidage = new GardienDeclencheurs(
                    new GardeFou(3, TimeSpan.FromMinutes(ReposGuidageMinutes), 0),
                    ApresGuidageRate, ApresGuidageReussi, DonnerSigneDeVie);
                guidageAArreter = true;
                notes += Langue.T("Guidage démarré tout seul · ");
            }

            foreach (var etape in planMateriel.AvantLesPhotos) {
                switch (etape) {
                    case EtapeMateriel.PoserFiltre:
                        conteneurCible.Add(new SwitchFilter(profileService, filterWheelMediator) { Filter = filtreEnCours });
                        break;
                    case EtapeMateriel.MiseAuPoint:
                        var miseAuPoint = new RunAutofocus(profileService, imageHistoryVM, cameraMediator,
                            filterWheelMediator, focuserMediator, autoFocusVMFactory);
                        gardienMiseAuPoint.Surveiller(miseAuPoint, endormable: false);
                        conteneurCible.Add(miseAuPoint);
                        break;
                    case EtapeMateriel.DemarrerGuidage:
                        var depart = new StartGuiding(guiderMediator);
                        gardienGuidage.Surveiller(depart, endormable: false);
                        conteneurCible.Add(depart);
                        break;
                }
            }
            return notes;
        }

        /// <summary>
        /// Les surveillances de la mise au point. L'ORDRE d'ajout compte :
        /// N.I.N.A. les consulte dans cet ordre avant chaque photo. Après la
        /// pause « plus d'étoiles » (une mise au point sans étoiles échoue) et
        /// avant le contrôle de dérive (qui a besoin d'étoiles nettes).
        /// </summary>
        private void AjouterVeillesMateriel(SequenceContainer conteneurCible) {
            foreach (var veille in planMateriel.PendantLesPhotos) {
                switch (veille) {
                    case VeilleMateriel.MiseAuPointTemps:
                        miseAuPointMinutes = Math.Max(10, DoubleOuDefaut(MiseAuPointMinutesTexte, 120));
                        miseAuPointTemps = fabrique.MiseAuPointApresTemps(autoFocusVMFactory, miseAuPointMinutes);
                        gardienMiseAuPoint.Surveiller(miseAuPointTemps, endormable: true);
                        conteneurCible.Add(miseAuPointTemps);
                        break;
                    case VeilleMateriel.MiseAuPointTemperature:
                        var temperature = fabrique.MiseAuPointApresTemperature(autoFocusVMFactory,
                            Math.Max(0.5, DoubleOuDefaut(MiseAuPointDegresTexte, 2)));
                        gardienMiseAuPoint.Surveiller(temperature, endormable: true);
                        conteneurCible.Add(temperature);
                        break;
                    case VeilleMateriel.MiseAuPointNettete:
                        var nettete = fabrique.MiseAuPointApresNettete(autoFocusVMFactory,
                            Math.Max(5, DoubleOuDefaut(MiseAuPointNetteteTexte, 15)), 10);
                        gardienMiseAuPoint.Surveiller(nettete, endormable: true);
                        conteneurCible.Add(nettete);
                        break;
                    case VeilleMateriel.MiseAuPointFiltre:
                        var filtre = fabrique.MiseAuPointApresFiltre(autoFocusVMFactory);
                        gardienMiseAuPoint.Surveiller(filtre, endormable: true);
                        conteneurCible.Add(filtre);
                        break;
                    case VeilleMateriel.ReprendreGuidage:
                        break; // en tout dernier : voir AjouterFinMateriel
                }
            }
        }

        /// <summary>
        /// À appeler une fois toutes les autres surveillances ajoutées : la
        /// reprise du guidage (en dernier, juste avant la photo, quand plus
        /// rien ne bouge) et son arrêt en tête de la zone de fin.
        /// </summary>
        private void AjouterFinMateriel(SequenceContainer conteneurCible, SequenceContainer zoneFin) {
            arretGuidageFin = null;
            if (!planMateriel.AvecGuidage) { return; }
            var reprise = fabrique.RepriseGuidage();
            gardienGuidage.Surveiller(reprise, endormable: true);
            conteneurCible.Add(reprise);
            arretGuidageFin = new StopGuiding(guiderMediator);
            zoneFin.Add(arretGuidageFin);
        }

        /// <summary>Avant de construire une série : on oublie la précédente.</summary>
        private void OublierMateriel() {
            gardienMiseAuPoint?.Liberer();
            gardienGuidage?.Liberer();
            gardienMiseAuPoint = null;
            gardienGuidage = null;
            miseAuPointTemps = null;
            planMateriel = PlanMateriel.Etablir(null);
            guidageAArreter = false;
            messageMiseAuPoint = "";
            messageGuidage = "";
            alerteGuidageEnvoyee = false;
        }

        /// <summary>
        /// Fin des photos, quelle qu'en soit la raison. Une série ARRÊTÉE ne
        /// passe pas par la zone de fin de N.I.N.A. : sans cet arrêt, la
        /// caméra de guidage piloterait encore la monture pendant les flats
        /// et les darks.
        /// </summary>
        private void TerminerMateriel() {
            bool aArreter = guidageAArreter && arretGuidageFin?.Status != SequenceEntityStatus.FINISHED;
            OublierMateriel();
            if (aArreter) { _ = LacherLeGuidage(CancellationToken.None); }
        }

        private void DonnerSigneDeVie() {
            derniereActivite = DateTime.UtcNow;
        }

        /// <summary>Toutes les 2 secondes : une pause est-elle finie ?</summary>
        private void ReveillerMaterielSiPret() {
            gardienMiseAuPoint?.ReveillerSiPret();
            gardienGuidage?.ReveillerSiPret();
            RafraichirSiChange(nameof(MessageMateriel), MessageMateriel);
        }

        // ------------------------------------------------------------------
        // Quand ça rate (fil de la séquence, pas celui de l'écran)
        // ------------------------------------------------------------------

        private void ApresMiseAuPointRatee(DecisionGarde decision) {
            if (decision == DecisionGarde.Abandon) {
                messageMiseAuPoint = Langue.T("⚠ Mise au point automatique : trois échecs, je n'insiste plus cette nuit. La série continue avec la netteté actuelle.");
                Logger.Warning("Mode Débutant : trois mises au point ratées de suite, abandon pour cette série.");
                EnvoyerAlerte(Langue.T("Mise au point abandonnee"),
                    Langue.T("⚠ La mise au point automatique a échoué trois fois : je n'insiste plus. La série continue avec la netteté actuelle ; un coup d'œil aux photos serait utile."));
                return;
            }
            // Sans cela, une mise au point ratée AU DÉPART ne serait retentée
            // qu'au bout du délai normal (deux heures) : on veut la refaire
            // dès la fin du repos.
            if (miseAuPointTemps != null) { miseAuPointTemps.Amount = Math.Min(miseAuPointMinutes, ReposMiseAuPointMinutes); }
            bool premiere = messageMiseAuPoint == "";
            messageMiseAuPoint = Langue.T("⚠ Mise au point automatique ratée à ") + DateTime.Now.ToString(Langue.FormatHeure)
                + Langue.T(" (nuages ? trop peu d'étoiles ?). Le moteur est revenu où il était, la série continue ; nouvel essai dans ")
                + ReposMiseAuPointMinutes + Langue.T(" min.");
            Logger.Warning("Mode Débutant : mise au point automatique ratée, nouvel essai dans " + ReposMiseAuPointMinutes + " min.");
            if (premiere) { EnvoyerAlerte(Langue.T("Mise au point ratee"), messageMiseAuPoint); }
        }

        private void ApresMiseAuPointReussie() {
            messageMiseAuPoint = "";
            if (miseAuPointTemps != null) { miseAuPointTemps.Amount = miseAuPointMinutes; }
        }

        private void ApresGuidageRate(DecisionGarde decision) {
            if (decision == DecisionGarde.Continuer) {
                messageGuidage = Langue.T("⚠ Le guidage n'a pas démarré : nouvel essai avant la photo suivante.");
                return;
            }
            messageGuidage = Langue.T("⚠ Guidage impossible pour l'instant (étoile perdue ? nuages ? PHD2 fermé ?). La série continue sans guidage ; nouvel essai dans ")
                + ReposGuidageMinutes + Langue.T(" min.");
            Logger.Warning("Mode Débutant : guidage impossible, la série continue sans ; nouvel essai dans " + ReposGuidageMinutes + " min.");
            if (!alerteGuidageEnvoyee) {
                alerteGuidageEnvoyee = true;
                EnvoyerAlerte(Langue.T("Guidage perdu"),
                    messageGuidage + Langue.T(" Avec de longues poses, les étoiles risquent d'être allongées."), true);
            }
        }

        // (Appelé avant CHAQUE photo tant que le guidage va bien.)
        private void ApresGuidageReussi() {
            messageGuidage = "";
        }

        // ------------------------------------------------------------------
        // La pause « plus d'étoiles » (voir AttendreLeCiel)
        // ------------------------------------------------------------------

        // Démarrer le guidage pour une photo d'essai ne doit pas durer
        private const int EssaiGuidageMaxMinutes = 3;

        /// <summary>
        /// Lâche l'étoile guide. Sous les nuages, une caméra de guidage peut
        /// s'accrocher à un pixel chaud et promener la monture : pendant la
        /// pause, plus personne ne la pilote. Sans effet si nous n'avons pas
        /// démarré le guidage.
        /// </summary>
        private async Task LacherLeGuidage(CancellationToken jeton) {
            using (var limite = CancellationTokenSource.CreateLinkedTokenSource(jeton)) {
                limite.CancelAfter(TimeSpan.FromSeconds(30));
                try {
                    if (guiderMediator.GetInfo().Connected) { await guiderMediator.StopGuiding(limite.Token); }
                } catch (Exception ex) {
                    jeton.ThrowIfCancellationRequested();
                    Logger.Warning("Mode Débutant : arrêt du guidage impossible — " + ex.Message);
                }
            }
        }

        private Task SuspendreGuidagePendantLaPause(CancellationToken jeton) {
            return planMateriel.AvecGuidage ? LacherLeGuidage(jeton) : Task.CompletedTask;
        }

        /// <summary>
        /// La photo d'essai de la pause. Avec un guidage, on tente d'abord de
        /// le relancer : en longue pose, des étoiles filées ne seraient pas
        /// reconnues et la série ne repartirait jamais. S'il ne démarre pas,
        /// l'essai se fait quand même. Ciel toujours couvert : on le relâche.
        /// </summary>
        private async Task<int?> EssayerLeCiel(IProgress<ApplicationStatus> avancement, CancellationToken jeton) {
            if (!planMateriel.AvecGuidage) { return await CompterEtoilesDEssai(avancement, jeton); }

            using (var limite = CancellationTokenSource.CreateLinkedTokenSource(jeton)) {
                limite.CancelAfter(TimeSpan.FromMinutes(EssaiGuidageMaxMinutes));
                try {
                    if (guiderMediator.GetInfo().Connected) { await guiderMediator.StartGuiding(false, avancement, limite.Token); }
                } catch (Exception ex) {
                    jeton.ThrowIfCancellationRequested();
                    Logger.Info("Mode Débutant : photo d'essai sans guidage — " + ex.Message);
                }
            }
            derniereActivite = DateTime.UtcNow;

            var etoiles = await CompterEtoilesDEssai(avancement, jeton);
            if (!etoiles.HasValue || !veilleEtoiles.CielRevenu(etoiles.Value)) { await LacherLeGuidage(jeton); }
            return etoiles;
        }

        /// <summary>Les étoiles sont revenues, ou l'utilisateur prolonge la
        /// série : la mise au point et le guidage reprennent leur service.</summary>
        private void ReveillerMateriel() {
            gardienMiseAuPoint?.Reveiller();
            gardienGuidage?.Reveiller();
            messageGuidage = "";
            if (gardienMiseAuPoint?.ARenonce != true) { messageMiseAuPoint = ""; }
        }

        /// <summary>Plus qu'une photo, sous un ciel sans étoiles : ni mise au
        /// point ni guidage ne peuvent réussir, on ne les tente pas.</summary>
        private void MettreMaterielAuRepos() {
            gardienMiseAuPoint?.MettreAuRepos();
            gardienGuidage?.MettreAuRepos();
        }
    }
}
