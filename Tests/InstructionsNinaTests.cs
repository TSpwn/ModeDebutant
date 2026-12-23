using ModeDebutant.Sequenceur;
using NINA.Astrometry.Interfaces;
using NINA.Core.Model;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Validations;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using System;
using System.ComponentModel.Composition;
using System.ComponentModel.Composition.Hosting;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
#if NINA33
using NINA.Sequencer.Logic;
#endif

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les VRAIES instructions de N.I.N.A., commandées comme le fait le bouton
    /// GO, avec du faux matériel. Ces tests tournent sur les deux versions
    /// (« dotnet test Tests » et « dotnet test Tests -p:Nina33=true ») : ils
    /// repèrent ce qui compile encore mais ne se comporte plus pareil.
    /// </summary>
    public class InstructionsNinaTests {

        /// <summary>Fabrique un objet en donnant un faux service à chaque
        /// paramètre, quel que soit leur nombre (l'atelier en veut 17 en 3.2
        /// et 19 en 3.3).</summary>
        private static T AvecDuFaux<T>() => (T)typeof(T).GetConstructors().Single().Invoke(FauxPour<T>());

        private static object[] FauxPour<T>() {
            var creer = typeof(Factice).GetMethod(nameof(Factice.Creer));
            return typeof(T).GetConstructors().Single().GetParameters().Select(p => {
#if NINA33
                // Le vrai répertoire d'« expressions » : la cible y écrit son nom
                if (p.ParameterType == typeof(ISymbolBroker)) { return BancSequenceur.ExpressionsDeNina(FauxPour<SymbolBroker>()); }
#endif
                return creer.MakeGenericMethod(p.ParameterType).Invoke(null, null);
            }).ToArray();
        }

        private static FabriqueInstructions Fabrique() => AvecDuFaux<FabriqueInstructions>();

        /// <summary>La séquence complète, rangée comme par le bouton GO.</summary>
        private static SequenceRootContainer Sequence(DeepSkyObjectContainer cible) {
            var racine = new SequenceRootContainer();
            var zoneCibles = new TargetAreaContainer();
            racine.Add(new StartAreaContainer());
            racine.Add(zoneCibles);
            racine.Add(new EndAreaContainer());
            zoneCibles.Add(cible);
            return racine;
        }

        private static Task Lancer(ISequenceContainer sequence) =>
            sequence.Run(new Progress<ApplicationStatus>(), new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token);

        /// <summary>Une fausse photo, glissée à côté de la vraie.</summary>
        private sealed class FaussePhoto : SequenceItem {
            public int Prises;
            public Action Apres;
            public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
                Prises++;
                Apres?.Invoke();
                return Task.CompletedTask;
            }
            public override object Clone() => new FaussePhoto { Apres = Apres };
        }

        [Fact]
        public void Chaque_instruction_se_fabrique() {
            var fabrique = Fabrique();
            Assert.NotNull(fabrique.Cible().Target);
            Assert.NotNull(fabrique.PoseIntelligente().GetTakeExposure());
            Assert.NotNull(fabrique.RetournementMeridien());
            var derive = fabrique.RecentrageSurDerive(12.5, 7);
            Assert.Equal(12.5, derive.DistanceArcMinutes);
            Assert.Equal(7, derive.AfterExposures);
        }

        /// <summary>N.I.N.A. assemble le plugin par type de service (MEF) : si
        /// une seule pièce manque, le séquenceur disparaît sans message.</summary>
        [Fact]
        public void NINA_sait_assembler_l_atelier_et_le_donner_au_sequenceur() {
            var conteneur = new CompositionContainer(new AssemblyCatalog(typeof(FabriqueInstructions).Assembly));
            var fournir = GetType().GetMethod(nameof(Fournir), BindingFlags.NonPublic | BindingFlags.Static);
            foreach (var p in typeof(FabriqueInstructions).GetConstructors().Single().GetParameters()) {
                fournir.MakeGenericMethod(p.ParameterType).Invoke(null, new object[] { conteneur });
            }
            Assert.NotNull(conteneur.GetExportedValue<FabriqueInstructions>());
            var atelier = AttributedModelServices.GetContractName(typeof(FabriqueInstructions));
            Assert.Contains(conteneur.Catalog.Parts, piece => piece.ToString() == typeof(SequenceurDockableVM).FullName
                && piece.ImportDefinitions.Any(i => i.ContractName == atelier));
        }

        private static void Fournir<T>(CompositionContainer conteneur) where T : class =>
            conteneur.ComposeExportedValue(Factice.Creer<T>());

        [TheoryAvecNina]
        [InlineData(20)]
        [InlineData(30)]
        [InlineData(45)]
        public void La_hauteur_minimale_choisie_est_bien_celle_de_NINA(double choisie) {
            var fabrique = Fabrique();
            var condition = fabrique.ArretSousHauteur(choisie);
            var cible = fabrique.Cible();
            PassageUnique.Ajouter(cible, condition); // comme le bouton GO
            var sequence = Sequence(cible);
            // La 3.3 remettait 30 degrés à la mise en place et au contrôle
            sequence.Validate();
            (condition as IValidatable)?.Validate();
            Assert.Equal(choisie, condition.Data.Offset);
            Assert.True(condition.HasDsoParent);
        }

        [Fact]
        public void Le_nombre_de_photos_survit_a_la_mise_en_place() {
            var fabrique = Fabrique();
            var pose = fabrique.PoseIntelligente();
            var boucle = pose.GetLoopCondition();
            boucle.Iterations = 40;
            var cible = fabrique.Cible();
            cible.Add(pose);
            pose.Validate();
            Assert.Equal(40, boucle.Iterations);
        }

        [Theory]
        [InlineData(10, 4)] // écourtée : « dernière photo », la cible sort de la fenêtre
        [InlineData(3, 6)]  // rallongée : « + 3 photos »
        public async Task Changer_le_nombre_de_photos_en_route_est_respecte(int auDepart, int ensuite) {
            var fabrique = Fabrique();
            var pose = fabrique.PoseIntelligente();
            var boucle = pose.GetLoopCondition();
            boucle.Iterations = auDepart;
            var photo = new FaussePhoto();
            pose.Add(photo);
            var cible = fabrique.Cible();
            cible.Add(pose);
            var sequence = Sequence(cible);
            photo.Apres = () => {
                if (photo.Prises == 2) { boucle.Iterations = ensuite; }
                // N.I.N.A. recontrôle toute la séquence pendant qu'elle tourne
                sequence.Validate();
                pose.Validate();
            };
            await Lancer(sequence);
            Assert.Equal(ensuite, photo.Prises);
        }

        [Fact]
        public void Le_dithering_reste_dans_ce_que_NINA_accepte() {
            var dithering = Fabrique().PoseIntelligente().GetDitherAfterExposures();
            dithering.AfterExposures = FabriqueInstructions.FrequenceDithering(50);
            dithering.Validate();
            Assert.DoesNotContain(dithering.Issues, i => i.Contains("50"));
            Assert.Equal(5, FabriqueInstructions.FrequenceDithering(5));
        }
    }
}
