using ModeDebutant.Sequenceur;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Autofocus;
using NINA.Sequencer.SequenceItem.Guider;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger.Autofocus;
using NINA.Sequencer.Trigger.Guider;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.Utility.AutoFocus;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les VRAIES instructions de N.I.N.A. (mise au point, guidage, boucle de
    /// photos), jouées par son vrai moteur de séquence, avec des doublures à
    /// la place du matériel. On vérifie qu'un échec ne gâche jamais la série.
    /// </summary>
    public class MaterielDansNinaTests {

        private static RestoreGuiding Reprise(IGuiderMediator guidage) => new RestoreGuiding(guidage
#if NINA33
            , Faux.De<ISafetyMonitorMediator>()
#endif
            );

        /// <summary>Tout ce qui se passe, dans l'ordre.</summary>
        private readonly List<string> journal = new List<string>();
        private bool guidageMarche = true, netteteMarche = true;
        private DateTime heure = new DateTime(2026, 12, 22, 22, 0, 0);

        /// <summary>Une photo de N.I.N.A., sans caméra : elle se note, c'est tout.
        /// (TakeExposure, car les surveillances regardent le type de la suite.)</summary>
        private sealed class FaussePose : TakeExposure, NINA.Sequencer.Validations.IValidatable {
            private readonly Action prendre;
            public FaussePose(Action prendre) : base(Doublure.De<IProfileService>(), Camera(), Doublure.De<IImagingMediator>(),
                Doublure.De<IImageSaveMediator>(), Doublure.De<IImageHistoryVM>()) {
                this.prendre = prendre;
                ImageType = "LIGHT";
            }
            public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) { prendre(); return Task.CompletedTask; }
            bool NINA.Sequencer.Validations.IValidatable.Validate() => true;
        }

        private static ICameraMediator Camera() =>
            Doublure.De<ICameraMediator>(("GetInfo", _ => new CameraInfo { Connected = true }));

        private IGuiderMediator Guideur() => Doublure.De<IGuiderMediator>(
            ("GetInfo", _ => new GuiderInfo { Connected = true, DeviceId = "PHD2_Single" }),
            ("StartGuiding", _ => { journal.Add(guidageMarche ? "guide" : "guide raté"); return Task.FromResult(guidageMarche); }),
            ("StopGuiding", _ => { journal.Add("guide arrêté"); return Task.FromResult(true); }));

        private readonly IProfileService profil = Doublure.De<IProfileService>();
        private readonly IImageHistoryVM historique = Doublure.De<IImageHistoryVM>();
        private readonly IFilterWheelMediator roue = Doublure.De<IFilterWheelMediator>();
        private readonly IFocuserMediator moteur = Doublure.De<IFocuserMediator>(("GetInfo", _ => new FocuserInfo { Connected = true }));

        private IAutoFocusVMFactory Nettete() {
            var vm = Doublure.De<IAutoFocusVM>(("StartAutoFocus", _ => {
                journal.Add(netteteMarche ? "netteté" : "netteté ratée");
                return Task.FromResult(netteteMarche ? new AutoFocusReport() : null);
            }));
            return Doublure.De<IAutoFocusVMFactory>(("Create", _ => vm));
        }

        private RunAutofocus Autofocus() => new RunAutofocus(profil, historique, Camera(), roue, moteur, Nettete()) {
            WindowServiceFactory = Doublure.De<NINA.Core.Utility.WindowService.IWindowServiceFactory>()
        };

        /// <summary>La surveillance officielle « toutes les X minutes », réglée
        /// sur zéro : elle veut donc une mise au point avant CHAQUE photo.</summary>
        private AutofocusAfterTimeTrigger AvantChaquePhoto() {
            var veille = new AutofocusAfterTimeTrigger(profil, historique, Camera(), roue, moteur, Nettete()
#if NINA33
                , Faux.De<ISafetyMonitorMediator>()
#endif
                ) { Amount = 0 };
            foreach (var auto in veille.TriggerRunner.GetItemsSnapshot().OfType<RunAutofocus>()) {
                auto.WindowServiceFactory = Doublure.De<NINA.Core.Utility.WindowService.IWindowServiceFactory>();
            }
            return veille;
        }

        private GardienDeclencheurs Gardien(int avantPause, int minutes, int avantAbandon, List<DecisionGarde> decisions = null) =>
            new GardienDeclencheurs(new GardeFou(avantPause, TimeSpan.FromMinutes(minutes), avantAbandon),
                d => decisions?.Add(d), null, null, () => heure);

        /// <summary>La même forme que la vraie série : cible > boucle de photos.</summary>
        private (SequentialContainer cible, SequentialContainer boucle) Serie(int photos, Action<int> apresPhoto = null) {
            int n = 0;
            var boucle = new SequentialContainer();
            boucle.Add(new FaussePose(() => { n++; journal.Add("photo"); apresPhoto?.Invoke(n); }));
            boucle.Add(new LoopCondition { Iterations = photos });
            return (new SequentialContainer(), boucle);
        }

        private static Task Lancer(SequentialContainer cible) =>
            cible.Run(new Progress<ApplicationStatus>(), new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token);

        private int Nombre(string quoi) => journal.Count(j => j == quoi);
        private string Recit => string.Join(", ", journal);

        // ---- La mise au point ----

        [Fact]
        public async Task Sans_gardien_une_mise_au_point_ratee_reviendrait_avant_chaque_photo() {
            // Rappel : c'est le comportement de N.I.N.A. que le gardien évite
            netteteMarche = false;
            var (cible, boucle) = Serie(4);
            cible.Add(boucle);
            cible.Add(AvantChaquePhoto());
            await Lancer(cible);
            Assert.True(Nombre("netteté ratée") == 4 && Nombre("photo") == 4, Recit);
        }

        [Fact]
        public async Task Mise_au_point_ratee_toutes_les_photos_sont_prises_quand_meme() {
            netteteMarche = false;
            var decisions = new List<DecisionGarde>();
            var gardien = Gardien(1, 30, 3, decisions);
            // Après chaque photo, l'horloge avance de 10 minutes et l'écran se rafraîchit
            var (cible, boucle) = Serie(20, n => { heure = heure.AddMinutes(10); gardien.ReveillerSiPret(); });
            var depart = Autofocus();
            gardien.Surveiller(depart, false);
            cible.Add(depart);
            cible.Add(boucle);
            var veille = AvantChaquePhoto();
            gardien.Surveiller(veille, true);
            cible.Add(veille);
            await Lancer(cible);
            Assert.Equal(20, Nombre("photo"));
            Assert.Equal("netteté ratée, photo, photo, photo, netteté ratée, photo, photo, photo, netteté ratée, photo",
                string.Join(", ", journal.Take(10)));
            Assert.Equal(3, Nombre("netteté ratée"));     // trois échecs : on n'insiste plus
            Assert.Equal(new[] { DecisionGarde.Pause, DecisionGarde.Pause, DecisionGarde.Abandon }, decisions);
            Assert.True(gardien.ARenonce);
        }

        [Fact]
        public async Task Mise_au_point_qui_remarche_apres_le_repos() {
            netteteMarche = false;
            var gardien = Gardien(1, 30, 3);
            var (cible, boucle) = Serie(6, n => {
                heure = heure.AddMinutes(10);
                if (n == 2) { netteteMarche = true; }      // les nuages sont partis
                gardien.ReveillerSiPret();
            });
            cible.Add(boucle);
            var veille = AvantChaquePhoto();
            gardien.Surveiller(veille, true);
            cible.Add(veille);
            await Lancer(cible);
            Assert.Equal("netteté ratée, photo, photo, photo, netteté, photo, netteté, photo, netteté, photo", Recit);
            Assert.False(gardien.ARenonce);
        }

        // ---- Le guidage ----

        [Fact]
        public async Task Guidage_demarre_avant_les_photos_et_s_arrete_a_la_fin() {
            var guideur = Guideur();
            var gardien = Gardien(3, 10, 0);
            var (cible, boucle) = Serie(2);
            var depart = Autofocus();
            var guidage = new StartGuiding(guideur);
            gardien.Surveiller(guidage, false);
            cible.Add(depart); cible.Add(guidage); cible.Add(boucle);
            var reprise = Reprise(guideur);
            gardien.Surveiller(reprise, true);
            cible.Add(reprise);
            await Lancer(cible);
            var fin = new SequentialContainer();
            fin.Add(new StopGuiding(guideur));
            await Lancer(fin);
            // (« Reprendre le guidage » est demandé avant chaque photo : si PHD2 guide
            // déjà, N.I.N.A. ne fait rien de plus.)
            Assert.Equal("netteté, guide, guide, photo, guide, photo, guide arrêté", Recit);
        }

        [Fact]
        public async Task Guidage_impossible_la_serie_continue_sans_lui_puis_reessaie() {
            guidageMarche = false;
            var guideur = Guideur();
            var decisions = new List<DecisionGarde>();
            var gardien = Gardien(3, 10, 0, decisions);
            var (cible, boucle) = Serie(12, n => {
                heure = heure.AddMinutes(2);
                if (n == 9) { guidageMarche = true; }      // l'étoile est retrouvée
                gardien.ReveillerSiPret();
            });
            var depart = new StartGuiding(guideur);
            gardien.Surveiller(depart, false);
            cible.Add(depart); cible.Add(boucle);
            var reprise = Reprise(guideur);
            gardien.Surveiller(reprise, true);
            cible.Add(reprise);
            await Lancer(cible);
            Assert.Equal(12, Nombre("photo"));
            // Départ + 2 reprises, repos de 10 min (5 photos), un essai, repos, puis ça remarche
            Assert.Equal(new[] { DecisionGarde.Continuer, DecisionGarde.Continuer, DecisionGarde.Pause, DecisionGarde.Pause }, decisions);
            Assert.True(Nombre("guide raté") == 4 && journal.Last() == "photo" && Nombre("guide") >= 1, Recit);
        }

        // ---- Avec la pause « plus d'étoiles » et le passage unique ----

        [Fact]
        public async Task Pause_du_ciel_d_abord_puis_nettete_puis_guidage_puis_photo() {
            var guideur = Guideur();
            var gardienNettete = Gardien(1, 30, 3);
            var gardienGuidage = Gardien(3, 10, 0);
            bool pause = false;
            var (cible, boucle) = Serie(3, n => pause = n == 1);
            cible.Add(boucle);
            PassageUnique.Ajouter(cible, new ToujoursVrai());
            cible.Add(new PauseCielTrigger(() => pause, async (p, j) => {
                journal.Add("pause");
                await guideur.StopGuiding(j);
                pause = false;
                gardienNettete.Reveiller(); gardienGuidage.Reveiller();
            }));
            var veille = AvantChaquePhoto();
            gardienNettete.Surveiller(veille, true); cible.Add(veille);
            var reprise = Reprise(guideur);
            gardienGuidage.Surveiller(reprise, true); cible.Add(reprise);
            await Lancer(cible);
            Assert.Equal("netteté, guide, photo, pause, guide arrêté, netteté, guide, photo, netteté, guide, photo", Recit);
        }

        [Fact]
        public async Task Les_etoiles_reviennent_un_guidage_au_repos_reprend_tout_de_suite() {
            guidageMarche = false;
            var guideur = Guideur();
            var gardien = Gardien(3, 10, 0);
            bool pause = false;
            var (cible, boucle) = Serie(6, n => pause = n == 5);
            cible.Add(boucle);
            cible.Add(new PauseCielTrigger(() => pause, (p, j) => {
                pause = false; guidageMarche = true; gardien.Reveiller();
                return Task.CompletedTask;
            }));
            var reprise = Reprise(guideur);
            gardien.Surveiller(reprise, true); cible.Add(reprise);
            await Lancer(cible);
            Assert.Equal("guide raté, photo, guide raté, photo, guide raté, photo, photo, photo, guide, photo", Recit);
        }

        [Fact]
        public async Task Ciel_bouche_jusqu_a_la_fin_ni_nettete_ni_guidage_avant_la_derniere_photo() {
            var guideur = Guideur();
            var gardien = Gardien(3, 10, 0);
            bool pause = false;
            var (cible, boucle) = Serie(2, n => pause = n == 1);
            cible.Add(boucle);
            cible.Add(new PauseCielTrigger(() => pause, (p, j) => { pause = false; gardien.MettreAuRepos(); return Task.CompletedTask; }));
            var veille = AvantChaquePhoto();
            gardien.Surveiller(veille, true); cible.Add(veille);
            var reprise = Reprise(guideur);
            gardien.Surveiller(reprise, true); cible.Add(reprise);
            await Lancer(cible);
            Assert.Equal("netteté, guide, photo, photo", Recit);
            heure = heure.AddHours(5);
            Assert.False(gardien.ReveillerSiPret());     // un repos voulu ne finit pas tout seul
        }

        [Fact]
        public async Task Fin_de_serie_un_gardien_libere_n_ecoute_plus_rien() {
            guidageMarche = false;
            var decisions = new List<DecisionGarde>();
            var gardien = Gardien(1, 10, 0, decisions);
            var depart = new StartGuiding(Guideur());
            gardien.Surveiller(depart, false);
            gardien.Liberer();
            var cible = new SequentialContainer();
            cible.Add(depart);
            await Lancer(cible);
            Assert.Equal(SequenceEntityStatus.FAILED, depart.Status);
            Assert.Empty(decisions);
        }

        private sealed class ToujoursVrai : SequenceCondition {
            public override bool Check(ISequenceItem previousItem, ISequenceItem nextItem) => true;
            public override object Clone() => new ToujoursVrai();
        }
    }
}
