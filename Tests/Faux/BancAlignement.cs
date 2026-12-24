using ModeDebutant.AlignementPolaire;
using NINA.Core.Model;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le vrai panneau d'alignement, posé sur un faux N.I.N.A. : on joue TPPA
    /// (le plugin qui mesure l'alignement), la monture, la caméra et internet.
    /// Rien ne bouge, rien ne sort de l'ordinateur.
    /// </summary>
    internal sealed class BancAlignement : IDisposable {
        private const BindingFlags Prive = BindingFlags.Instance | BindingFlags.NonPublic;

        public readonly FilEcran Ecran;
        private readonly bool ecranPrete;   // l'écran est à un autre : ce n'est pas à nous de l'éteindre
        public readonly IProfile Profil = new Profile("Test");
        public readonly TelescopeInfo Monture = new TelescopeInfo { CanMovePrimaryAxis = true, CanMoveSecondaryAxis = true };
        public readonly CameraInfo Camera = new CameraInfo { Connected = true };
        public readonly FauxInternet Internet = new FauxInternet();
        public readonly AlignementPolaireDockableVM VM;

        /// <summary>Appelé à chaque lecture de la monture (peut lever une exception : liaison coupée).</summary>
        public Action PendantLaLecture = () => { };

        private readonly IProfileService profils = Faux.De<IProfileService>();
        private readonly IMessageBroker radio = Faux.De<IMessageBroker>();
        public readonly ITelescopeMediator FausseMonture = Faux.De<ITelescopeMediator>();
        public readonly IImagingMediator FausseImagerie = Faux.De<IImagingMediator>();
        public Faux Profils => Faux.Derriere(profils);
        public Faux Radio => Faux.Derriere(radio);
        private IProfile autreProfil;

        /// <summary>L'utilisateur choisit un autre profil dans N.I.N.A.</summary>
        public void ChangerDeProfil(IProfile nouveau) => Ecran.Faire(() => {
            autreProfil = nouveau;
            Profils.Declencher("ProfileChanged", profils, EventArgs.Empty);
        });

        public BancAlignement(FilEcran ecran = null, OccupationMateriel occupation = null) {
            Ecran = ecran ?? new FilEcran();
            ecranPrete = ecran != null;
            Profil.TelescopeSettings.FocalLength = 480;
            Profil.CameraSettings.PixelSize = 3.76;
            Faux.Derriere(profils).Repondre("get_ActiveProfile", _ => autreProfil ?? Profil);
            var camera = Faux.De<ICameraMediator>();
            Faux.Derriere(camera).Repondre("GetInfo", _ => Camera).Repondre("IsFreeToCapture", _ => true);
            Faux.Derriere(FausseMonture).Repondre("GetInfo", _ => { PendantLaLecture(); return Monture; });

            BancSequenceur.NePasEcouterLeRaccourciDuBureau();
            Internet.Brancher(Ecran);
            VM = Ecran.Faire(() => new AlignementPolaireDockableVM(profils, radio, FausseImagerie, camera, FausseMonture,
                occupation ?? new OccupationMateriel(camera, Faux.De<NINA.Sequencer.Interfaces.Mediator.ISequenceMediator>())));
        }

        public void Cliquer(Func<AlignementPolaireDockableVM, System.Windows.Input.ICommand> bouton) =>
            Ecran.Faire(() => bouton(VM).Execute(null));

        public T Lire<T>(Func<AlignementPolaireDockableVM, T> lecture) => Ecran.Faire(() => lecture(VM));

        /// <summary>Démarre un alignement en tournant la monture à la main (monture non connectée).</summary>
        public void DemarrerALaMain() {
            Ecran.Faire(() => VM.MontureGoto = false);
            Cliquer(v => v.DemarrerCommand);
        }

        /// <summary>Nombre d'ordres envoyés à TPPA depuis le début.</summary>
        public int OrdresATppa => Faux.Derriere(radio).Appels("Publish").Count;

        /// <summary>TPPA annonce une erreur d'alignement, en degrés.</summary>
        public void TppaMesure(double azimut, double altitude) => TppaDit(Canal("CanalErreur"), new {
            AzimuthError = azimut, AltitudeError = altitude, TotalError = Math.Sqrt(azimut * azimut + altitude * altitude)
        });

        /// <summary>TPPA dit ce qu'il fait (« Solving », « Slewing »…).</summary>
        public void TppaAvance(string texte) => TppaDit(Canal("CanalProgression"), new ApplicationStatus { Status = texte });

        private void TppaDit(string canal, object contenu) {
            var message = Faux.De<IMessage>();
            Faux.Derriere(message).Repondre("get_Topic", _ => canal).Repondre("get_Content", _ => contenu);
            Ecran.Faire(() => VM.OnMessageReceived(message));
        }

        private static string Canal(string nom) => (string)typeof(AlignementPolaireDockableVM)
            .GetField(nom, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        /// <summary>L'utilisateur change de lieu d'observation (dans le plugin ou dans N.I.N.A.).</summary>
        public void Demenager(double latitude, double longitude) => Ecran.Faire(() => {
            Profil.AstrometrySettings.Latitude = latitude;
            Profil.AstrometrySettings.Longitude = longitude;
            Faux.Derriere(profils).Declencher("LocationChanged", profils, EventArgs.Empty);
        });

        public void Dispose() {
            T Champ<T>(string nom) => (T)typeof(AlignementPolaireDockableVM).GetField(nom, Prive).GetValue(VM);
            Champ<System.Timers.Timer>("chienDeGarde").Dispose();
            Champ<CancellationTokenSource>("surveillanceSuivi")?.Cancel();
            if (!ecranPrete) { Ecran.Dispose(); }
        }
    }

    /// <summary>
    /// Un faux internet pour le panneau d'alignement : il garde chaque question
    /// en suspens jusqu'à ce que le test décide d'y répondre, dans l'ordre voulu.
    /// </summary>
    internal sealed class FauxInternet {
        private static readonly HttpClient Client = (HttpClient)typeof(AlignementPolaireDockableVM)
            .GetField("clientWeb", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        private static readonly FieldInfo Prise = typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly ConcurrentQueue<(string adresse, TaskCompletionSource<HttpResponseMessage> reponse)> questions = new();

        // Le vrai plugin n'a qu'un seul accès à Internet, mais plusieurs tests
        // tournent en même temps : chaque question va au banc dont l'écran la pose.
        [ThreadStatic] private static FauxInternet duFil;

        private sealed class Standard : HttpMessageHandler {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage demande, CancellationToken jeton) =>
                duFil?.Noter(demande) ?? Task.FromException<HttpResponseMessage>(new HttpRequestException("Pas d'Internet pendant les tests"));
        }
        private static readonly Standard LeStandard = new Standard();

        public void Brancher(FilEcran ecran) {
            Prise.SetValue(Client, LeStandard);
            ecran.Faire(() => duFil = this);
        }

        public int Questions(string morceau) => questions.Count(q => q.adresse.Contains(morceau));

        /// <summary>Répond à la (première) question dont l'adresse contient ce morceau.</summary>
        public void Repondre(string morceau, string json) =>
            questions.First(q => q.adresse.Contains(morceau)).reponse
                .SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });

        private Task<HttpResponseMessage> Noter(HttpRequestMessage demande) {
            var reponse = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            questions.Enqueue((demande.RequestUri.ToString(), reponse));
            return reponse.Task;
        }
    }
}
