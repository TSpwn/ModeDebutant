using ModeDebutant.Sequenceur;
using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Core.Utility;
using NINA.Core.Utility.WindowService;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Autofocus;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.Utility.AutoFocus;
using Nito.AsyncEx;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le VRAI panneau « Séquenceur simplifié », branché sur un faux N.I.N.A.
    /// Quand on clique sur LANCER, la vraie séquence est fabriquée, puis
    /// exécutée par le vrai moteur de N.I.N.A. ; seuls la caméra, la monture et
    /// le ciel sont faux. Une série de dix photos dure quelques millisecondes.
    /// </summary>
    public sealed class BancSequenceur : IDisposable {

        public readonly FilEcran Ecran;
        private readonly bool ecranPrete;   // l'écran est à un autre : ce n'est pas à nous de l'éteindre
        public readonly Profile Profil = new Profile();
        public readonly SequenceurDockableVM VM;

        public readonly string DossierPhotos;
        public readonly CameraInfo Camera = new CameraInfo {
            Connected = true, CanSetTemperature = true, XSize = 100, YSize = 100, ReadoutModes = new[] { "Normal" },
            CanSetGain = true, GainMin = 0, GainMax = 500, CanSetOffset = true, OffsetMin = 0, OffsetMax = 500, BitDepth = 16
        };
        public readonly TelescopeInfo Monture = new TelescopeInfo {
            Connected = false, CanPark = true, TimeToMeridianFlip = 10, TrackingModes = new[] { TrackingMode.Sidereal, TrackingMode.Stopped },
            Coordinates = new Coordinates(10, 41, Epoch.J2000, Coordinates.RAType.Degrees)
        };
        public readonly GuiderInfo Guidage = new GuiderInfo();

        public readonly ICameraMediator FausseCamera = Faux.De<ICameraMediator>();
        public readonly ITelescopeMediator FausseMonture = Faux.De<ITelescopeMediator>();
        public readonly IImagingMediator FausseImagerie = Faux.De<IImagingMediator>();
        public readonly IImageSaveMediator FauxDisque = Faux.De<IImageSaveMediator>();
        public readonly ISequenceMediator FauxSequenceur = Faux.De<ISequenceMediator>();
        public readonly IPlateSolverFactory FauxCentrages = Faux.De<IPlateSolverFactory>();

        /// <summary>Tout ce qui a été demandé au matériel, dans l'ordre.</summary>
        public readonly ConcurrentQueue<string> Ordres = new ConcurrentQueue<string>();
        public string[] OrdresRecus => Ordres.ToArray();

        /// <summary>Les séquences fabriquées (photos, puis darks).</summary>
        public readonly List<SequenceRootContainer> Racines = new List<SequenceRootContainer>();
        public SequenceRootContainer Racine => Racines.Last();

        /// <summary>Chaque pose demandée à la caméra.</summary>
        public readonly ConcurrentQueue<CaptureSequence> Poses = new ConcurrentQueue<CaptureSequence>();

        /// <summary>Le type de chaque photo ENREGISTRÉE (LIGHT, FLAT, DARK) : les
        /// essais de temps de pose des flats n'y sont pas.</summary>
        public readonly ConcurrentQueue<string> Gardees = new ConcurrentQueue<string>();

        // ---- Ce que le test peut changer ----

        /// <summary>Appelé pendant chaque pose (1, 2, 3…), comme si on
        /// agissait pendant que la caméra travaille.</summary>
        public Func<int, Task> PendantLaPose = n => Task.CompletedTask;
        /// <summary>La caméra réussit-elle la pose n° n ?</summary>
        public Func<int, bool> PoseReussie = n => true;
        /// <summary>Nombre d'étoiles de la n-ième photo.</summary>
        public Func<int, int> Etoiles = n => 100;
        /// <summary>Nombre d'étoiles d'une photo d'essai (pendant une pause),
        /// comptées avec la sensibilité réglée dans N.I.N.A.</summary>
        public Func<int, int> EtoilesDEssai = n => 100;
        public int PhotosDEssai;
        /// <summary>« Étoiles » de la photo d'essai d'avant les darks : quelques
        /// pixels chauds quand le tube est couvert.</summary>
        public Func<int> EtoilesSousLeBouchon = () => 3;
        /// <summary>La reconnaissance du ciel réussit-elle ?</summary>
        public bool CentrageReussi = true;
        public FilterWheelInfo Roue = new FilterWheelInfo();
        public FocuserInfo Moteur = new FocuserInfo();
        public readonly IFlatDeviceMediator FauxPanneauFlats = Faux.De<IFlatDeviceMediator>();
        public NINA.Equipment.Equipment.MyFlatDevice.FlatDeviceInfo PanneauFlats = new NINA.Equipment.Equipment.MyFlatDevice.FlatDeviceInfo();
        /// <summary>La mise au point automatique réussit-elle ?</summary>
        public Func<bool> MiseAuPointReussie = () => true;
        /// <summary>PHD2 trouve-t-il une étoile guide ?</summary>
        public Func<bool> GuidageReussi = () => true;
        /// <summary>Clarté d'un flat selon son temps de pose (0 = noir, 65535 =
        /// tout blanc) : c'est l'écran lumineux posé devant le tube. Au
        /// départ, 1 seconde donne une image à moitié claire.</summary>
        public Func<double, double> Lumiere = secondes => 30000 * secondes;
        /// <summary>Part des pixels tout blancs dans chaque flat (0,2 = 20 %).</summary>
        public double PartBrulee;
        /// <summary>Temps passé en pause : l'attente ne dure rien, elle compte.</summary>
        public TimeSpan TempsDePause;
        /// <summary>Appelé à chaque pas de l'attente.</summary>
        public Action<TimeSpan> PendantLaPause = t => { };

        private CancellationTokenSource arretSequence;
        private int sequencesEnRoute;
        private int numeroPose;

        /// <param name="latitude">0 = position inconnue : aucun calcul du ciel.</param>
        /// <summary>Partagé avec les autres écrans, comme dans N.I.N.A.</summary>
        public OccupationMateriel Occupation { get; }

        public readonly IProfileService FauxProfils = Faux.De<IProfileService>();
        private IProfile autreProfil;

        /// <summary>L'utilisateur choisit un autre profil dans N.I.N.A.</summary>
        public void ChangerDeProfil(IProfile nouveau) => Ecran.Faire(() => {
            autreProfil = nouveau;
            Faux.Derriere(FauxProfils).Declencher("ProfileChanged", FauxProfils, EventArgs.Empty);
        });

        /// <summary>false = une autre fonction de N.I.N.A. se sert de la caméra.</summary>
        public bool CameraLibre { get; set; } = true;

        public BancSequenceur(double latitude = 0, double longitude = 0, Action<BancSequenceur> avant = null, FilEcran ecran = null) {
            Occupation = new OccupationMateriel(FausseCamera, FauxSequenceur);
            Ecran = ecran ?? new FilEcran();
            ecranPrete = ecran != null;
            DossierPhotos = Path.Combine(Environnement.Dossier, "photos", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DossierPhotos);
            Profil.ImageFileSettings.FilePath = DossierPhotos;
            Profil.AstrometrySettings.Latitude = latitude;
            Profil.AstrometrySettings.Longitude = longitude;

            var profils = FauxProfils;
            Faux.Derriere(profils).Repondre("get_ActiveProfile", _ => autreProfil ?? Profil);

            BrancherCamera();
            BrancherMonture();
            BrancherImagerie();
            BrancherSequenceur();
            BrancherCentrages();
            NePasEcouterLeRaccourciDuBureau();

            var guidage = Faux.De<IGuiderMediator>();
            Faux.Derriere(guidage).Repondre("GetInfo", _ => Guidage)
                .Repondre("StartGuiding", _ => {
                    bool trouve = GuidageReussi();
                    Ordres.Enqueue(trouve ? "guider" : "guidage raté");
                    return Task.FromResult(trouve);
                })
                .Repondre("StopGuiding", _ => {
                    // (N.I.N.A. le demande d'elle-même avant de pointer, guideur ou pas)
                    if (Guidage.Connected) { Ordres.Enqueue("arrêter le guidage"); }
                    return Task.FromResult(Guidage.Connected);     // « oui, je guidais » : N.I.N.A. le relancera
                });
            var filtres = Faux.De<IFilterWheelMediator>();
            Faux.Derriere(filtres).Repondre("GetInfo", _ => Roue);
            var focuseur = Faux.De<IFocuserMediator>();
            Faux.Derriere(focuseur).Repondre("GetInfo", _ => Moteur);
            var historique = Faux.De<IImageHistoryVM>();
            Faux.Derriere(historique).Repondre("get_ImageHistory", new List<NINA.WPF.Base.Model.ImageHistoryPoint>());
            var fenetres = Faux.De<IWindowServiceFactory>();
            Faux.Derriere(fenetres).Repondre("Create", _ => Faux.De<IWindowService>());
            var dome = Faux.De<IDomeMediator>();
            Faux.Derriere(dome).Repondre("GetInfo", new DomeInfo());

            avant?.Invoke(this);
            var statut = Faux.De<IApplicationStatusMediator>();
            var retournement = Faux.De<IMeridianFlipVMFactory>();
            var nuit = Faux.De<INighttimeCalculator>();
            var cadrage = Faux.De<IFramingAssistantVM>();
            var application = Faux.De<IApplicationMediator>();
            var planetarium = Faux.De<IPlanetariumFactory>();
            var suiveur = Faux.De<IDomeFollower>();
            Faux.Derriere(FauxPanneauFlats).Repondre("GetInfo", _ => PanneauFlats);
            VM = Ecran.Faire(() => new SequenceurDockableVM(profils, FauxSequenceur, FausseCamera, FausseMonture, guidage,
                FausseImagerie, FauxDisque, historique, filtres, focuseur, statut, retournement, nuit, cadrage,
                application, planetarium, dome, suiveur, FauxCentrages, fenetres,
                new FabriqueInstructions(profils, FausseCamera, FausseMonture, guidage, FausseImagerie, FauxDisque,
                    historique, filtres, focuseur, statut, retournement, nuit, cadrage, application, planetarium,
                    dome, suiveur
#if NINA33
                    , Faux.De<ISafetyMonitorMediator>(),
                    // Le vrai : N.I.N.A. 3.3 y passe par une interface interne, impossible à imiter
                    ExpressionsDeNina(profils, Faux.De<ISwitchMediator>(), Faux.De<IWeatherDataMediator>(),
                        FausseCamera, dome, Faux.De<IFlatDeviceMediator>(), filtres, Faux.De<IRotatorMediator>(),
                        Faux.De<ISafetyMonitorMediator>(), focuseur, FausseMonture, guidage,
                        Faux.De<IImagingMediator>()) // la sienne : il s'abonne aussi, et on compte nos abonnés
#endif
                    ), FausseMiseAuPoint(), FauxPanneauFlats, Occupation));

            Mettre("delaiDerniersFichiers", TimeSpan.FromMilliseconds(500));

            // Pendant une pause, deux secondes passent en un clin d'œil
            Mettre("patienter", (Func<TimeSpan, CancellationToken, Task>)((duree, jeton) => {
                jeton.ThrowIfCancellationRequested();
                TempsDePause += duree;
                // (l'heure du début de la pause recule d'autant)
                var debut = typeof(SequenceurDockableVM).GetField("pauseCielDepuis", Prive);
                if ((DateTime)debut.GetValue(VM) != default) { debut.SetValue(VM, ((DateTime)debut.GetValue(VM)) - duree); }
                PendantLaPause(TempsDePause);
                return Task.CompletedTask;
            }));
        }

#if NINA33
        // À sa naissance, le répertoire d'expressions de N.I.N.A. 3.3 calcule en
        // dernier la hauteur du Soleil. Sans N.I.N.A. installé, ce calcul est
        // impossible : on garde le répertoire, complet à ces heures-là près.
        internal static NINA.Sequencer.Logic.SymbolBroker ExpressionsDeNina(params object[] morceaux) {
            var genre = typeof(NINA.Sequencer.Logic.SymbolBroker);
            var repertoire = (NINA.Sequencer.Logic.SymbolBroker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(genre);
            try {
                genre.GetConstructors().Single().Invoke(repertoire, morceaux);
            } catch (TargetInvocationException ex) when (ex.InnerException is DllNotFoundException && !Environnement.CielDisponible) { }
            return repertoire;
        }
#endif

        // N.I.N.A. prend une dizaine de photos floues, puis rend un compte
        // rendu. Pas de compte rendu : la mise au point est ratée.
        private IAutoFocusVMFactory FausseMiseAuPoint() {
            var reglage = Faux.De<IAutoFocusVM>();
            Faux.Derriere(reglage).Repondre("StartAutoFocus", _ => {
                bool nette = MiseAuPointReussie();
                Ordres.Enqueue(nette ? "mise au point" : "mise au point ratée");
                return Task.FromResult(nette ? new AutoFocusReport() : null);
            });
            var fabrique = Faux.De<IAutoFocusVMFactory>();
            Faux.Derriere(fabrique).Repondre("Create", reglage);
            return fabrique;
        }

        // La mise au point de N.I.N.A. ouvre une petite fenêtre avec sa
        // courbe : pas ici, il n'y a pas d'écran.
        private static void SansFenetre(ISequenceContainer bloc) {
            var toutes = new[] { bloc }.Concat(Instructions(bloc).OfType<ISequenceContainer>()).ToList();
            var declencheurs = toutes.OfType<ITriggerable>().SelectMany(b => b.GetTriggersSnapshot()).OfType<SequenceTrigger>();
            foreach (var mise in Instructions(bloc).Concat(declencheurs.SelectMany(d => Instructions(d.TriggerRunner))).OfType<RunAutofocus>()) {
                var fenetres = Faux.De<IWindowServiceFactory>();
                Faux.Derriere(fenetres).Repondre("Create", _ => Faux.De<IWindowService>());
                mise.WindowServiceFactory = fenetres;
            }
        }

        private void BrancherCamera() {
            Faux.Derriere(FausseCamera)
                .Repondre("GetInfo", _ => Camera)
                .Repondre("IsFreeToCapture", _ => CameraLibre)
                .Repondre("SetReadoutModeForNormalImages", a => { Ordres.Enqueue("mode de lecture " + a[0]); return null; })
                .Repondre("CoolCamera", a => {
                    Ordres.Enqueue("refroidir " + a[0]);
                    // Il faut 5 minutes à une vraie caméra : ici, jusqu'à ce qu'on l'arrête
                    var fin = new TaskCompletionSource<bool>();
                    ((CancellationToken)a[3]).Register(() => { Ordres.Enqueue("refroidissement arrêté"); fin.TrySetCanceled(); });
                    return fin.Task;
                })
                .Repondre("WarmCamera", a => { Ordres.Enqueue("réchauffer"); return Task.FromResult(true); });
        }

        private void BrancherMonture() {
            Faux.Derriere(FausseMonture)
                .Repondre("GetInfo", _ => Monture)
                .Repondre("GetCurrentPosition", _ => new Coordinates(10, 41, Epoch.J2000, Coordinates.RAType.Degrees))
                .Repondre("UnparkTelescope", _ => { Ordres.Enqueue("déparquer"); Monture.AtPark = false; return Task.FromResult(true); })
                .Repondre("ParkTelescope", _ => { Ordres.Enqueue("parquer"); Monture.AtPark = true; return Task.FromResult(true); })
                .Repondre("SetTrackingMode", a => { Ordres.Enqueue("suivi " + a[0]); return true; })
                .Repondre("SlewToCoordinatesAsync", _ => { Ordres.Enqueue("pointer"); return Task.FromResult(true); });
        }

        private void BrancherImagerie() {
            Faux.Derriere(FausseImagerie)
                .Repondre("CaptureImage", a => Poser((CaptureSequence)a[0], (CancellationToken)a[1]))
                .Repondre("PrepareImage", a => Preparer((IImageData)a[0]))
                .Repondre("CaptureAndPrepareImage", a => PhotoDEssai((CaptureSequence)a[0], (PrepareImageParameters)a[1], (CancellationToken)a[2]));
            Faux.Derriere(FauxDisque).Repondre("Enqueue", a => Enregistrer((IImageData)a[0]));
        }

        private async Task<IExposureData> Poser(CaptureSequence demande, CancellationToken jeton) {
            await Task.Yield();
            int n = Interlocked.Increment(ref numeroPose);
            await PendantLaPose(n);
            jeton.ThrowIfCancellationRequested();
            if (!PoseReussie(n)) { throw new InvalidOperationException("la fausse caméra ne répond pas"); }
            Poses.Enqueue(demande);
            Ordres.Enqueue("photo " + demande.ImageType);

            var details = new ImageMetaData();
            details.Image.Id = n;
            details.Image.ImageType = demande.ImageType;
            var image = FausseImage(details, demande.ImageType == "LIGHT" ? Etoiles(n) : 0,
                demande.ImageType == "FLAT" ? Clarte(demande.ExposureTime) : null);
            var brute = Faux.De<IExposureData>();
            Faux.Derriere(brute).Repondre("get_MetaData", details).Repondre("get_BitDepth", 16).Repondre("ToImageData", _ => Task.FromResult(image));
            return brute;
        }

        /// <summary>Ce que N.I.N.A. mesure sur un flat : sa clarté moyenne et
        /// ses pixels tout blancs.</summary>
        private IImageStatistics Clarte(double secondes) {
            const double blanc = 65535;
            double moyenne = Math.Min(blanc, Lumiere(secondes));
            var mesure = Faux.De<IImageStatistics>();
            Faux.Derriere(mesure).Repondre("get_BitDepth", 16).Repondre("get_Mean", moyenne).Repondre("get_Median", moyenne)
                .Repondre("get_Max", (int)(PartBrulee > 0 ? blanc : Math.Min(blanc, moyenne * 1.2)))
                .Repondre("get_MaxOccurrences", (long)(PartBrulee * Camera.XSize * Camera.YSize));
            return mesure;
        }

        private static IImageData FausseImage(ImageMetaData details, int etoiles, IImageStatistics mesures = null) {
            var image = Faux.De<IImageData>();
            Faux.Derriere(image)
                .Repondre("get_MetaData", details)
                .Repondre("get_Properties", new ImageProperties(1000, 1000, 16, false, 0, 0))
                .Repondre("get_Statistics", new AsyncLazy<IImageStatistics>(() => Task.FromResult(mesures)))
                .Repondre("get_StarDetectionAnalysis", new StarDetectionAnalysis { DetectedStars = etoiles, HFR = 2.0 });
            return image;
        }

        // etoilesSiRecompte : ce que donnerait un nouveau comptage. Avec une
        // autre sensibilité que celle de N.I.N.A., on trouve bien moins d'étoiles.
        private IRenderedImage Developper(IImageData image, int etoilesSiRecompte) {
            var rendu = Faux.De<IRenderedImage>();
            Faux.Derriere(rendu).Repondre("get_RawImageData", image).Repondre("DetectStars", a => {
                bool commeNina = Equals(a[1], Profil.ImageSettings.StarSensitivity) && Equals(a[2], Profil.ImageSettings.NoiseReduction);
                image.StarDetectionAnalysis.DetectedStars = commeNina ? etoilesSiRecompte : etoilesSiRecompte / 4;
                return Task.FromResult(rendu);
            });
            return rendu;
        }

        // Comme N.I.N.A. : l'image est développée, puis annoncée à tout le monde
        private Task<IRenderedImage> Preparer(IImageData image, int? etoilesSiRecompte = null) {
            var rendu = Developper(image, etoilesSiRecompte ?? image.StarDetectionAnalysis.DetectedStars);
            Faux.Derriere(FausseImagerie).Declencher("ImagePrepared", FausseImagerie, new ImagePreparedEventArgs { RenderedImage = rendu });
            return Task.FromResult(rendu);
        }

        private async Task Enregistrer(IImageData image) {
            var mesures = await image.Statistics;
            Gardees.Enqueue(image.MetaData.Image.ImageType);
            Faux.Derriere(FauxDisque).Declencher("ImageSaved", FauxDisque, new ImageSavedEventArgs {
                MetaData = image.MetaData,
                Statistics = mesures,
                PathToImage = new Uri(Path.Combine(DossierPhotos, image.MetaData.Image.ImageType, image.MetaData.Image.Id + ".fits"))
            });
            Interlocked.Increment(ref photosEnregistrees);
        }

        // Une vraie pose dure des minutes : la photo précédente a toujours le
        // temps d'être enregistrée et analysée. Ici, la série attend que ce
        // soit fait avant de passer à la suite, sinon le résultat dépendrait
        // de la vitesse du PC.
        private void LaisserLeTempsDAnalyser(object photo, PropertyChangedEventArgs e) {
            // (Le compteur ne compte que les photos à garder : les flats
            // d'essai, eux, ne sont pas enregistrés. Il est aussi remis à zéro.)
            if (e.PropertyName != "ExposureCount" || ((TakeExposure)photo).ExposureCount == 0) { return; }
            int aGarder = Interlocked.Increment(ref photosComptees);
            var montre = System.Diagnostics.Stopwatch.StartNew();
            int calme = 0;
            while (calme < 3 && montre.Elapsed.TotalSeconds < 5) {
                bool fini = Volatile.Read(ref photosEnregistrees) >= aGarder && !Occupe("vignetteEnCours") && !Occupe("analyseEnCours");
                calme = fini ? calme + 1 : 0;
                Thread.Sleep(1);
            }
        }

        private int photosEnregistrees, photosComptees;

        private bool Occupe(string temoin) => (bool)typeof(SequenceurDockableVM).GetField(temoin, Prive).GetValue(VM);

        private async Task<IRenderedImage> PhotoDEssai(CaptureSequence demande, PrepareImageParameters reglages, CancellationToken jeton) {
            await Task.Yield();
            jeton.ThrowIfCancellationRequested();
            int n = Interlocked.Increment(ref PhotosDEssai);
            var details = new ImageMetaData();
            details.Image.ImageType = demande.ImageType;
            Ordres.Enqueue("photo d'essai");
            // N.I.N.A. ne compte les étoiles que si on le lui demande
            int etoiles = VM.EnAttenteDarks ? EtoilesSousLeBouchon() : EtoilesDEssai(n);
            return await Preparer(FausseImage(details, reglages.DetectStars == true ? etoiles : 0), etoiles);
        }

        private void BrancherCentrages() {
            var centreur = Faux.De<ICenteringSolver>();
            Faux.Derriere(centreur).Repondre("Center", a => {
                Ordres.Enqueue(CentrageReussi ? "centrer" : "centrage raté");
                return Task.FromResult(new PlateSolveResult { Success = CentrageReussi, Coordinates = ((CenterSolveParameter)a[1]).Coordinates });
            });
            Faux.Derriere(FauxCentrages).Repondre("GetCenteringSolver", centreur);
        }

        private void BrancherSequenceur() {
            Faux.Derriere(FauxSequenceur)
                .Repondre("SetAdvancedSequence", a => { Racines.Add((SequenceRootContainer)a[0]); return null; })
                .Repondre("IsAdvancedSequenceRunning", _ => Volatile.Read(ref sequencesEnRoute) > 0)
                .Repondre("CancelAdvancedSequence", _ => { arretSequence?.Cancel(); return null; })
                .Repondre("StartAdvancedSequence", _ => Executer(Racine));
        }

        /// <summary>Le vrai moteur de N.I.N.A. (sans sa boîte de dialogue
        /// « votre séquence a des soucis » : le test les vérifie lui-même).</summary>
        private async Task Executer(SequenceRootContainer racine) {
            arretSequence = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            Interlocked.Increment(ref sequencesEnRoute);
            foreach (var photo in Instructions(racine).OfType<TakeExposure>()) { photo.PropertyChanged += LaisserLeTempsDAnalyser; }
            SansFenetre(racine);
            try {
                await new NINA.Sequencer.Sequencer(racine).Start(new Progress<ApplicationStatus>(), arretSequence.Token, true);
            } finally {
                Interlocked.Decrement(ref sequencesEnRoute);
            }
        }

        // Le raccourci du bureau sonne une cloche commune à tout Windows : les
        // tests ne doivent pas la prendre à un N.I.N.A. ouvert à côté.
        internal static void NePasEcouterLeRaccourciDuBureau() {
            typeof(ModeDebutant.Soiree.SoireeLien).GetField("sonnette", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, new EventWaitHandle(false, EventResetMode.AutoReset));
        }

        // ------------------------------------------------------------------
        // Pour écrire des tests courts
        // ------------------------------------------------------------------

        public void Regler(Action<SequenceurDockableVM> reglage) => Ecran.Faire(() => reglage(VM));
        public T Lire<T>(Func<SequenceurDockableVM, T> lecture) => Ecran.Faire(() => lecture(VM));

        public void Cliquer(Func<SequenceurDockableVM, System.Windows.Input.ICommand> bouton) =>
            Ecran.Faire(() => bouton(VM).Execute(null));

        public void Lancer() => Cliquer(v => v.DemarrerCommand);

        /// <summary>Lance (avec confirmation des soucis s'il y en a) et attend
        /// la fin de la série, ou l'escale des flats ou des darks.</summary>
        public async Task LancerEtFinir() {
            Lancer();
            if (Lire(v => v.EnPreparation)) { LaisserLeTempsDeLire(); Lancer(); }
            await AttendreLaFin();
        }

        public Task AttendreLaFin() => Ecran.Attendre(() => VM.EstTerminee || VM.EnAttenteFlats || (VM.EnAttenteDarks && !VM.VerificationBouchon), "la fin de la série");

        /// <summary>Fait comme si les avertissements étaient affichés depuis un moment.</summary>
        public void LaisserLeTempsDeLire() => Mettre("soucisAffichesLe", DateTime.UtcNow.AddSeconds(-10));

        private const BindingFlags Prive = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public void Mettre(string champ, object valeur) =>
            Ecran.Faire(() => typeof(SequenceurDockableVM).GetField(champ, Prive).SetValue(VM, valeur));
        public T Champ<T>(string champ) =>
            Ecran.Faire(() => (T)typeof(SequenceurDockableVM).GetField(champ, Prive).GetValue(VM));
        public void Appeler(string methode, params object[] arguments) =>
            Ecran.Faire(() => typeof(SequenceurDockableVM).GetMethod(methode, Prive).Invoke(VM, arguments));

        /// <summary>Choisit une cible, comme la recherche le ferait.</summary>
        public CibleTrouvee Viser(string nom, double adDegres, double declinaison) {
            var objet = new DeepSkyObject(nom, new Coordinates(adDegres, declinaison, Epoch.J2000, Coordinates.RAType.Degrees),
                Profil.AstrometrySettings.Horizon);
            var cible = new CibleTrouvee(objet, Angle.ByDegree(Profil.AstrometrySettings.Latitude),
                Angle.ByDegree(Profil.AstrometrySettings.Longitude), 0);
            Regler(v => v.CibleChoisie = cible);
            return cible;
        }

        /// <summary>Un banc où il est minuit, avec une cible bien haute dans le
        /// ciel, à deux heures de son passage au plus haut : aucun
        /// avertissement, quelle que soit l'heure à laquelle tournent les tests.</summary>
        public static BancSequenceur DeNuit(bool avecMonture = true) {
            double longitude = AstroUtil.EuclidianModulus(-DateTime.UtcNow.TimeOfDay.TotalHours * 15 + 180, 360) - 180;
            var banc = new BancSequenceur(35, longitude);
            banc.Monture.Connected = avecMonture;
            banc.Monture.TrackingEnabled = true;
            banc.Viser("NGC 7000", AstroUtil.GetLocalSiderealTime(DateTime.Now, longitude) * 15 + 30, 40);
            return banc;
        }

        /// <summary>Toutes les instructions de la séquence, à plat, dans l'ordre.</summary>
        public static IEnumerable<ISequenceItem> Instructions(ISequenceContainer bloc) {
            foreach (var item in bloc.GetItemsSnapshot()) {
                yield return item;
                if (item is ISequenceContainer sous) {
                    foreach (var i in Instructions(sous)) { yield return i; }
                }
            }
        }

        public TakeExposure PriseDeVue => Instructions(Racine).OfType<TakeExposure>().Single();

        public void Dispose() {
            arretSequence?.Cancel();
            if (!ecranPrete) { Ecran.Dispose(); }
        }
    }
}
