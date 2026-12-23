using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Camera;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.Sequencer.Utility;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    /// <summary>Pointer le télescope sur la cible (GoTo et centrage).</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Pointage du télescope (GoTo)
        // ------------------------------------------------------------------

        public ICommand PointerCommand { get; }
        public ICommand AnnulerPointageCommand { get; }

        // Un double-clic lançait deux centrages en parallèle, qui se
        // disputaient la caméra et la monture
        private bool pointageEnCours;

        /// <summary>Vrai pendant un pointage : affiche le bouton « Annuler ».</summary>
        public bool PointageEnCours => pointageEnCours;

        // De quoi interrompre le pointage en cours : bouton « Annuler », ou
        // borne de sécurité de 5 minutes
        private CancellationTokenSource pointageArret;
        private bool pointageAnnule; // true = c'est l'utilisateur qui a annulé

        // Le dernier centrage RÉUSSI : sur quelle cible, quand, et où la
        // monture disait être juste après. Permet de ne pas refaire le même
        // centrage au lancement de la série (voir CentrageEncoreValable).
        private string dernierCentrageCible = "";
        private DateTime dernierCentrageLe;
        private Coordinates dernierCentragePosition;

        /// <summary>Ce que fait le pointage en ce moment, en clair (« Photo du
        /// ciel pour vérifier (essai 1 sur 3…) »). Vide quand rien ne pointe.</summary>
        public string EtapePointage { get; private set; } = "";

        private void DireEtapePointage(string etape) {
            EtapePointage = etape;
            RaisePropertyChanged(nameof(EtapePointage));
        }

        private void ChangerPointageEnCours(bool valeur) {
            pointageEnCours = valeur;
            if (!valeur) { DireEtapePointage(""); }
            RaisePropertyChanged(nameof(PeutPointer));
            RaisePropertyChanged(nameof(PointageEnCours));
        }

        /// <summary>Bouton « Annuler le pointage » : mauvaise cible choisie,
        /// câble qui s'enroule, centrage qui tourne en rond…</summary>
        private void AnnulerPointage() {
            if (!pointageEnCours) { return; }
            pointageAnnule = true;
            try { pointageArret?.Cancel(); } catch { }
            // Le télescope est peut-être en plein déplacement : on l'arrête net.
            // La vérification (« est-il vraiment arrêté ? ») se fait à la fin
            // de Pointer, avant d'écrire quoi que ce soit de rassurant.
            ArretMonture.Ordonner(telescopeMediator, "pointage annule");
            MessageCible = Langue.T("⏹ Annulation du pointage… Vérification que la monture s'arrête bien.");
            RaisePropertyChanged(nameof(MessageCible));
        }

        /// <summary>
        /// Le bouton « Pointer » vient-il de vérifier CETTE cible, et la
        /// monture n'a-t-elle pas bougé depuis ? Si oui, inutile de refaire
        /// le même centrage au lancement de la série (30 à 60 s gagnées).
        /// Conditions, toutes requises : même cible, moins de 10 minutes,
        /// suivi actif, et position annoncée par la monture identique à 3′
        /// près (un suivi coupé la fait glisser de 3′ en 12 secondes : on
        /// le verrait).
        /// </summary>
        private bool CentrageEncoreValable(CibleTrouvee cible, out int minutes) {
            minutes = 0;
            if (cible == null || dernierCentragePosition == null) { return false; }
            if (!string.Equals(dernierCentrageCible, cible.NomCatalogue, StringComparison.Ordinal)) { return false; }
            double age = (DateTime.UtcNow - dernierCentrageLe).TotalMinutes;
            if (age < 0 || age > 10) { return false; }
            try {
                var monture = telescopeMediator.GetInfo();
                if (!monture.Connected || monture.AtPark || !monture.TrackingEnabled) { return false; }
                var ici = telescopeMediator.GetCurrentPosition();
                double ecartArcmin = Calculs.SeparationDegres(ici.RADegrees, ici.Dec,
                    dernierCentragePosition.RADegrees, dernierCentragePosition.Dec) * 60.0;
                if (ecartArcmin > 3.0) { return false; }
            } catch (Exception ex) {
                ErreurIgnoree.Noter("comparer la position avec le dernier centrage", ex);
                return false; // dans le doute, on recentre
            }
            minutes = (int)Math.Round(age);
            return true;
        }

        /// <summary>
        /// Que faire après un centrage raté ? « etoiles » = le nombre d'étoiles
        /// vues sur une dernière photo (null = on ne sait pas).
        /// </summary>
        private string ConseilCentrage(CentrageAssiste centrage, int? etoiles) {
            switch (centrage.Echec) {
                case EchecCentrage.MontureRefuse:
                    return Langue.T("La monture n'est pas allée vers la cible. Vérifiez qu'elle est déparquée, que rien ne la bloque et que son câble est bien branché.");
                case EchecCentrage.CibleJamaisAtteinte:
                    return Langue.T("Le ciel est bien reconnu, mais la monture ne tombe jamais juste malgré plusieurs corrections. Vérifiez les freins des deux axes et l'alignement polaire, puis recommencez.");
            }
            if (etoiles < CentrageAssiste.EtoilesPourReconnaitre) {
                return Langue.T("La photo de contrôle ne montre presque aucune étoile. Dans l'ordre : le capuchon est-il retiré ? Y a-t-il des nuages ? Les étoiles sont-elles nettes (étape de mise au point) ?");
            }
            var profil = profileService.ActiveProfile;
            string reglages = Langue.T("la focale (") + profil.TelescopeSettings.FocalLength.ToString("0", Langue.Culture)
                + Langue.T(" mm) et la taille des pixels (") + profil.CameraSettings.PixelSize.ToString("0.##", Langue.Culture) + " µm)";
            return etoiles != null
                ? Langue.T("La photo montre pourtant ") + etoiles + Langue.T(" étoiles. Si ce sont des traits, le suivi est arrêté ; si ce sont de grosses boules, refaites la mise au point. Sinon, vérifiez dans N.I.N.A. ") + reglages + "."
                : Langue.T("Regardez la dernière photo : des traits = le suivi est arrêté ; de grosses boules = mise au point ; un gris uni = nuages, buée ou capuchon. Si tout paraît normal, vérifiez dans N.I.N.A. ") + reglages + ".";
        }

        private async Task Pointer() {
            // La cible est figée ICI : pendant le pointage (qui dure), on peut
            // cliquer ailleurs dans la liste ou relancer une recherche
            var cible = CibleChoisie;
            if (cible == null || pointageEnCours || phase != Phase.Preparation) { return; }

            var monture = telescopeMediator.GetInfo();
            if (!monture.Connected) {
                MessageCible = Langue.T("⚠ La monture n'est pas connectée. Allez dans l'onglet Équipement > Monture, connectez-la, puis revenez.");
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }

            string refus = reposEnCours ? Langue.T("⚠ La monture est en train de s'arrêter. Réessayez dans quelques secondes.") : Occupation.Refus("sequenceur");
            if (refus != "") {
                MessageCible = refus;
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }

            // Où est la cible MAINTENANT ? (Avant : on se fiait à la hauteur
            // calculée au moment de la recherche — une liste vieille de deux
            // heures refusait une cible levée depuis, ou acceptait une cible
            // couchée entre-temps.)
            PositionMaintenant(cible.Coordonnees, out double hauteur, out double azimut);
            if (hauteur <= 0) {
                MessageCible = "⚠ « " + cible.Nom + Langue.T(" » est sous l'horizon en ce moment : le télescope ne peut pas le viser. Choisissez un autre objet (ou réessayez plus tard dans la nuit).");
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }
            var fenetre = LireFenetre();
            if (fenetre.Active && fenetre.HauteurMax > fenetre.HauteurMin && !fenetre.Contient(azimut, hauteur)) {
                MessageCible = "⚠ « " + cible.Nom + Langue.T(" » est hors de votre fenêtre de ciel en ce moment (direction ")
                    + NomDirection(azimut) + " " + azimut.ToString("0") + Langue.T("°, hauteur ") + hauteur.ToString("0")
                    + Langue.T("°) : le télescope viserait un mur ou un toit. Choisissez une cible marquée 🏠 — ou décochez « Ma fenêtre de ciel » si elle est mal réglée.");
                RaisePropertyChanged(nameof(MessageCible));
                return;
            }

            // Un GoTo seul se fie au modèle de pointage interne de la monture.
            // Quand ce modèle est faux — monture allumée hors position de repos,
            // pas manqués, vis d'alignement retouchées depuis — on atterrit à
            // plusieurs degrés de la cible SANS que rien ne le signale.
            // Dès que la caméra est là, on fait donc le vrai centrage :
            // photo -> reconnaissance du ciel -> correction, jusqu'à la
            // tolérance du profil. Même instruction que dans la série.
            bool centrageDispo = cameraMediator.GetInfo().Connected;

            // Borne de sécurité : un centrage qui n'aboutit pas ne doit pas
            // bloquer le panneau indéfiniment. Le même « interrupteur » sert
            // au bouton Annuler.
            var arret = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            pointageArret = arret;
            pointageAnnule = false;
            ChangerPointageEnCours(true);
            bool suiviRemis = false;
            try {
                // Monture parquée : on la déparque nous-mêmes (avant, il
                // fallait aller cliquer « Unpark » dans un autre onglet)
                if (monture.AtPark) {
                    MessageCible = Langue.T("🔓 La monture est parquée : déparquage…");
                    RaisePropertyChanged(nameof(MessageCible));
                    DireEtapePointage(Langue.T("Déparquage de la monture"));
                    bool deparquee = await telescopeMediator.UnparkTelescope(new Progress<NINA.Core.Model.ApplicationStatus>(), arret.Token);
                    if (!deparquee) {
                        MessageCible = Langue.T("⚠ La monture est parquée et n'a pas voulu se déparquer. Essayez à la main : onglet Équipement > Monture, bouton « Unpark ».");
                        return;
                    }
                    // « Annuler » cliqué pendant le déparcage : on ne relance rien
                    arret.Token.ThrowIfCancellationRequested();
                    // N.I.N.A. 3.3 coupe le suivi en déparquant : on le remet
                    suiviRemis = SuiviMonture.Remettre(telescopeMediator, "deparcage avant pointage");
                }

                MessageCible = centrageDispo
                    ? Langue.T("🔭 Pointage et centrage précis vers « ") + cible.Nom + Langue.T(" »… (photo, reconnaissance du ciel, correction — comptez quelques dizaines de secondes)")
                    : Langue.T("🔭 Pointage en cours vers « ") + cible.Nom + Langue.T(" »… (le télescope se déplace)");
                RaisePropertyChanged(nameof(MessageCible));

                if (centrageDispo) {
                    // « Center » lit sa cible dans le conteneur parent :
                    // on lui en fabrique un, identique à celui de la série.
                    var conteneur = fabrique.Cible();
                    conteneur.Name = cible.Nom;
                    conteneur.Target.TargetName = cible.NomCatalogue;
                    conteneur.Target.InputCoordinates.Coordinates = cible.Coordonnees;

                    // Le centrage photographie le ciel : sans suivi les étoiles
                    // filent et la reconnaissance échoue. On force le sidéral
                    // (sauf si le déparcage juste au-dessus vient de le faire).
                    if (!suiviRemis) { SuiviMonture.Remettre(telescopeMediator, "avant le centrage"); }

                    var centrage = new CentrageAssiste(profileService, telescopeMediator, imagingMediator,
                        filterWheelMediator, guiderMediator, domeMediator, domeFollower,
                        plateSolverFactory, windowServiceFactory, CentrageAssiste.EssaisDuBouton, etape => {
                            if (pointageAnnule || etape == "") { return; } // « Annulation… » reste affiché
                            DireEtapePointage(etape);
                            MessageCible = "🔭 « " + cible.Nom + " » : " + etape + "…";
                            RaisePropertyChanged(nameof(MessageCible));
                        });
                    conteneur.Add(centrage); // c'est l'ajout qui rattache le parent

                    await centrage.Run(new Progress<NINA.Core.Model.ApplicationStatus>(), arret.Token);
                    arret.Token.ThrowIfCancellationRequested(); // annulé, ou 5 minutes dépassées

                    // ⚠ Run() ne lève PAS d'exception quand le centrage échoue :
                    // par défaut N.I.N.A. note l'échec dans Status et continue
                    // (ErrorBehavior = ContinueOnError). Sans ce test, on
                    // affichait « VÉRIFIÉ » après un centrage raté.
                    if (centrage.Status == SequenceEntityStatus.FINISHED) {
                        dernierCentrageCible = cible.NomCatalogue;
                        dernierCentrageLe = DateTime.UtcNow;
                        try { dernierCentragePosition = telescopeMediator.GetCurrentPosition(); } catch { dernierCentragePosition = null; }
                        MessageCible = "✅ « " + cible.Nom + Langue.T(" » est centré, et c'est VÉRIFIÉ : le ciel a été photographié et reconnu. Vous pouvez lancer la série.");
                    } else {
                        // Une dernière photo, pour chercher la cause : montre-t-elle des étoiles ?
                        int? etoiles = null;
                        if (centrage.Echec == EchecCentrage.CielNonReconnu) {
                            DireEtapePointage(Langue.T("Recherche de la cause"));
                            var reglages = profileService.ActiveProfile.PlateSolveSettings;
                            etoiles = await CompterEtoilesDEssai(centrage.DernierePose, reglages.Binning, reglages.Gain, -1,
                                new Progress<NINA.Core.Model.ApplicationStatus>(), arret.Token);
                        }
                        MessageCible = Langue.T("❌ Le centrage a ÉCHOUÉ : le télescope n'est PAS vérifié sur « ") + cible.Nom + " ». "
                            + ConseilCentrage(centrage, etoiles);
                    }
                } else {
                    DireEtapePointage(Langue.T("Le télescope se déplace vers la cible"));
                    var reussi = await telescopeMediator.SlewToCoordinatesAsync(cible.Coordonnees, arret.Token);
                    arret.Token.ThrowIfCancellationRequested(); // annulé, ou 5 minutes dépassées
                    MessageCible = reussi
                        ? Langue.T("⚠ Télescope pointé sur « ") + cible.Nom + Langue.T(" » — mais SANS vérification : la caméra n'est pas connectée, donc aucun contrôle n'a pu être fait. Si la monture se trompe, rien ne le dira. Connectez la caméra et recommencez.")
                        : Langue.T("⚠ Le pointage a été refusé par la monture. Vérifiez qu'elle est déparquée et que le suivi est actif.");
                }
            } catch (Exception ex) when (ex is OperationCanceledException || arret.IsCancellationRequested) {
                // Délai de 5 minutes dépassé : personne n'a encore dit à la
                // monture de s'arrêter (l'interrupteur n'arrête que l'attente)
                if (!pointageAnnule) {
                    MessageCible = Langue.T("⏹ Trop long : arrêt de la monture, puis vérification…");
                    RaisePropertyChanged(nameof(MessageCible));
                    ArretMonture.Ordonner(telescopeMediator, "pointage trop long");
                }
                DireEtapePointage(Langue.T("Vérification que la monture est arrêtée"));
                string pasArretee = ArretMonture.Avertissement(await ArretMonture.Verifier(telescopeMediator, "pointage"));
                MessageCible = pasArretee != "" ? pasArretee
                    : pointageAnnule
                    ? Langue.T("⏹ Pointage annulé : le télescope s'est arrêté là où il était. Rien n'est vérifié — relancez un pointage avant la série.")
                    : Langue.T("⚠ Le centrage a dépassé 5 minutes et a été interrompu. Causes habituelles : étoiles filées (le suivi ne fonctionne pas), pose de plate-solve trop courte, ou ciel voilé.");
            } catch (Exception ex) {
                MessageCible = Langue.T("⚠ Le pointage a échoué : ") + MessageErreur.Pour(ex)
                    + (centrageDispo ? Langue.T(" — si c'est la reconnaissance du ciel qui échoue, vérifiez que les étoiles sont des points et non des traits.") : "");
            } finally {
                pointageArret = null;
                arret.Dispose();
                ChangerPointageEnCours(false);
                RaisePropertyChanged(nameof(MessageCible));
            }
        }
    }
}
