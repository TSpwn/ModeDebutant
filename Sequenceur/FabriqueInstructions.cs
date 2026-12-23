using NINA.Astrometry.Interfaces;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.Sequencer.SequenceItem.Autofocus;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.FlatDevice;
using NINA.Sequencer.SequenceItem.Guider;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.Autofocus;
using NINA.Sequencer.Trigger.Guider;
using System;
using System.ComponentModel.Composition;
#if NINA33
using NINA.Sequencer.Logic;
#endif

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// L'atelier où naissent les instructions de N.I.N.A. dont le « bon de
    /// commande » n'est pas le même d'une version à l'autre.
    ///
    /// N.I.N.A. 3.3 réclame deux pièces de plus que la 3.2 : le moniteur de
    /// sécurité (pour ne rien déclencher sous la pluie) et le répertoire des
    /// « expressions » du séquenceur. Toute la différence entre les deux
    /// versions tient dans CE fichier : le reste du séquenceur demande une
    /// instruction toute faite, sans savoir quelle version de N.I.N.A. tourne.
    ///
    /// NINA33 n'est défini que si l'on compile avec « -p:Nina33=true »
    /// (voir Directory.Build.props).
    ///
    /// [Export] tout court : N.I.N.A. fabrique cet atelier une fois et le
    /// donne au panneau du séquenceur, comme il lui donne la caméra ou la
    /// monture.
    /// </summary>
    [Export]
    public class FabriqueInstructions {

        private readonly IProfileService profileService;
        private readonly ICameraMediator cameraMediator;
        private readonly ITelescopeMediator telescopeMediator;
        private readonly IGuiderMediator guiderMediator;
        private readonly IImagingMediator imagingMediator;
        private readonly IImageSaveMediator imageSaveMediator;
        private readonly IImageHistoryVM imageHistoryVM;
        private readonly IFilterWheelMediator filterWheelMediator;
        private readonly IFocuserMediator focuserMediator;
        private readonly IApplicationStatusMediator applicationStatusMediator;
        private readonly IMeridianFlipVMFactory meridianFlipVMFactory;
        private readonly INighttimeCalculator nighttimeCalculator;
        private readonly IFramingAssistantVM framingAssistantVM;
        private readonly IApplicationMediator applicationMediator;
        private readonly IPlanetariumFactory planetariumFactory;
        private readonly IDomeMediator domeMediator;
        private readonly IDomeFollower domeFollower;
#if NINA33
        private readonly ISafetyMonitorMediator safetyMonitorMediator;
        private readonly ISymbolBroker symbolBroker;
#endif

        [ImportingConstructor]
        public FabriqueInstructions(
            IProfileService profileService,
            ICameraMediator cameraMediator,
            ITelescopeMediator telescopeMediator,
            IGuiderMediator guiderMediator,
            IImagingMediator imagingMediator,
            IImageSaveMediator imageSaveMediator,
            IImageHistoryVM imageHistoryVM,
            IFilterWheelMediator filterWheelMediator,
            IFocuserMediator focuserMediator,
            IApplicationStatusMediator applicationStatusMediator,
            IMeridianFlipVMFactory meridianFlipVMFactory,
            INighttimeCalculator nighttimeCalculator,
            IFramingAssistantVM framingAssistantVM,
            IApplicationMediator applicationMediator,
            IPlanetariumFactory planetariumFactory,
            IDomeMediator domeMediator,
            IDomeFollower domeFollower
#if NINA33
            , ISafetyMonitorMediator safetyMonitorMediator
            , ISymbolBroker symbolBroker
#endif
            ) {
            this.profileService = profileService;
            this.cameraMediator = cameraMediator;
            this.telescopeMediator = telescopeMediator;
            this.guiderMediator = guiderMediator;
            this.imagingMediator = imagingMediator;
            this.imageSaveMediator = imageSaveMediator;
            this.imageHistoryVM = imageHistoryVM;
            this.filterWheelMediator = filterWheelMediator;
            this.focuserMediator = focuserMediator;
            this.applicationStatusMediator = applicationStatusMediator;
            this.meridianFlipVMFactory = meridianFlipVMFactory;
            this.nighttimeCalculator = nighttimeCalculator;
            this.framingAssistantVM = framingAssistantVM;
            this.applicationMediator = applicationMediator;
            this.planetariumFactory = planetariumFactory;
            this.domeMediator = domeMediator;
            this.domeFollower = domeFollower;
#if NINA33
            this.safetyMonitorMediator = safetyMonitorMediator;
            this.symbolBroker = symbolBroker;
#endif
        }

        /// <summary>La boîte « cible » : le nom de l'objet, ses coordonnées,
        /// et dedans les instructions de prise de vue.</summary>
        public DeepSkyObjectContainer Cible() {
            return new DeepSkyObjectContainer(profileService, nighttimeCalculator, framingAssistantVM,
                applicationMediator, planetariumFactory, cameraMediator, filterWheelMediator
#if NINA33
                , symbolBroker
#endif
                );
        }

        /// <summary>La « pose intelligente » : une boucle toute faite
        /// [prendre une photo × N], dithering compris.</summary>
        public SmartExposure PoseIntelligente() {
            return new SmartExposure(profileService, cameraMediator, imagingMediator,
                imageSaveMediator, imageHistoryVM, filterWheelMediator, guiderMediator
#if NINA33
                , safetyMonitorMediator
#endif
                );
        }

        /// <summary>Relance le guidage avant une photo s'il s'est arrêté.</summary>
        public RestoreGuiding RepriseGuidage() {
            return new RestoreGuiding(guiderMediator
#if NINA33
                , safetyMonitorMediator
#endif
                );
        }

        /// <summary>Refait la mise au point toutes les tant de minutes.</summary>
        public AutofocusAfterTimeTrigger MiseAuPointApresTemps(IAutoFocusVMFactory autoFocusVMFactory, double minutes) {
            return new AutofocusAfterTimeTrigger(profileService, imageHistoryVM, cameraMediator,
                filterWheelMediator, focuserMediator, autoFocusVMFactory
#if NINA33
                , safetyMonitorMediator
#endif
                ) { Amount = minutes };
        }

        /// <summary>Refait la mise au point quand la température a bougé de tant de degrés.</summary>
        public AutofocusAfterTemperatureChangeTrigger MiseAuPointApresTemperature(IAutoFocusVMFactory autoFocusVMFactory, double degres) {
            return new AutofocusAfterTemperatureChangeTrigger(profileService, imageHistoryVM, cameraMediator,
                filterWheelMediator, focuserMediator, autoFocusVMFactory
#if NINA33
                , safetyMonitorMediator
#endif
                ) { Amount = degres };
        }

        /// <summary>Refait la mise au point quand les étoiles grossissent de tant de %.</summary>
        public AutofocusAfterHFRIncreaseTrigger MiseAuPointApresNettete(IAutoFocusVMFactory autoFocusVMFactory, double pourcent, int photosComparees) {
            return new AutofocusAfterHFRIncreaseTrigger(profileService, imageHistoryVM, cameraMediator,
                filterWheelMediator, focuserMediator, autoFocusVMFactory
#if NINA33
                , safetyMonitorMediator
#endif
                ) { Amount = pourcent, SampleSize = photosComparees };
        }

        /// <summary>Refait la mise au point après un changement de filtre.</summary>
        public AutofocusAfterFilterChange MiseAuPointApresFiltre(IAutoFocusVMFactory autoFocusVMFactory) {
            return new AutofocusAfterFilterChange(profileService, imageHistoryVM, cameraMediator,
                filterWheelMediator, focuserMediator, autoFocusVMFactory
#if NINA33
                , safetyMonitorMediator
#endif
                );
        }

        /// <summary>Un flat dont N.I.N.A. trouve lui-même le temps de pose.</summary>
        public AutoExposureFlat FlatAutomatique(IFlatDeviceMediator flatDeviceMediator) {
            return new AutoExposureFlat(profileService, cameraMediator, imagingMediator, imageSaveMediator,
                imageHistoryVM, filterWheelMediator, flatDeviceMediator);
        }

        /// <summary>Le déclencheur qui retourne la monture au méridien.</summary>
        public MeridianFlipTrigger RetournementMeridien() {
            return new MeridianFlipTrigger(profileService, cameraMediator, telescopeMediator,
                focuserMediator, applicationStatusMediator, meridianFlipVMFactory
#if NINA33
                , safetyMonitorMediator
#endif
                );
        }

        /// <summary>Le déclencheur qui recentre la cible quand elle s'échappe
        /// du cadre : écart toléré (minutes d'arc) et nombre de photos entre
        /// deux contrôles.</summary>
        public CenterAfterDriftTrigger RecentrageSurDerive(double ecartMaxArcmin, int toutesLesPhotos) {
            return new CenterAfterDriftTrigger(profileService, telescopeMediator,
                filterWheelMediator, guiderMediator, imagingMediator, cameraMediator,
                domeMediator, domeFollower, imageSaveMediator, applicationStatusMediator
#if NINA33
                , safetyMonitorMediator
#endif
                ) {
                DistanceArcMinutes = ecartMaxArcmin,
                AfterExposures = toutesLesPhotos
            };
        }

        /// <summary>La condition « on s'arrête quand la cible descend sous
        /// telle hauteur ».
        ///
        /// ⚠ En 3.3, la hauteur s'écrit sur la condition elle-même. L'écrire
        /// dans « Data », comme en 3.2, compilerait encore, mais N.I.N.A. la
        /// remplacerait en silence par son réglage d'usine (30°).</summary>
        public AltitudeCondition ArretSousHauteur(double hauteurMini) {
            var condition = new AltitudeCondition(profileService) { HasDsoParent = true };
#if NINA33
            condition.Offset = hauteurMini;
#else
            condition.Data.Offset = hauteurMini;
#endif
            return condition;
        }

        /// <summary>
        /// « Un dithering toutes les N photos » : N.I.N.A. 3.3 refuse de lancer
        /// la série au-delà de 32. On ramène à ce maximum plutôt que de perdre
        /// la nuit. En 3.2, rien ne change.
        /// </summary>
        public static int FrequenceDithering(int toutesLes) {
#if NINA33
            return Math.Min(toutesLes, 32);
#else
            return toutesLes;
#endif
        }
    }
}
