using ModeDebutant.Sequenceur;
using ModeDebutant.Traitement;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le cerveau du bloc « Obtenir ma photo » : la caméra passe toujours avant,
    /// et une panne du traitement ne touche jamais la série.
    /// </summary>
    public sealed class TraitementNuitTests : IDisposable {

        private sealed class FauxHote : IHoteTraitement {
            public string DossierNuit => "C:\\nuit";
            public string Cible => "M 81";
            public string Occupation { get; set; } = "";
            public bool TraitementAutomatique { get; set; }
            public string CheminSiril { get; set; } = "";
            public readonly List<string> Annonces = new List<string>();
            public void Prevenir(string message, bool reussi) => Annonces.Add((reussi ? "+" : "-") + message);
        }

        private sealed class FauxTraitement : ITraitement {
            public string Manque = "";
            public int Lancements;
            public DemandeTraitement Demande;
            /// <summary>Reste au travail jusqu'à ce qu'on l'arrête ou qu'on lui donne sa réponse.</summary>
            public TaskCompletionSource<ResultatTraitement> Reponse = new TaskCompletionSource<ResultatTraitement>();

            public Disponibilite Verifier() => new Disponibilite { Disponible = Manque == "", Message = Manque };

            public async Task<ResultatTraitement> Lancer(DemandeTraitement demande, IProgress<ProgressionTraitement> progression, CancellationToken arret) {
                Lancements++;
                Demande = demande;
                progression.Report(new ProgressionTraitement { Etape = "Alignement", Pourcent = 40 });
                using (arret.Register(() => Reponse.TrySetResult(new ResultatTraitement { Arrete = true, Message = "arrêté" }))) {
                    return await Reponse.Task;
                }
            }
        }

        private readonly FilEcran ecran = new FilEcran();
        private readonly FauxHote hote = new FauxHote();
        private readonly FauxTraitement siril = new FauxTraitement();
        private readonly TraitementNuit nuit;
        private readonly string image = Path.Combine(Path.GetTempPath(), "ModeDebutant.Tests", Guid.NewGuid().ToString("N") + ".png");

        public TraitementNuitTests() {
            nuit = ecran.Faire(() => new TraitementNuit(hote, siril));
            File.WriteAllBytes(image, ImagesDeTest.UnPixel);
        }

        public void Dispose() { ecran.Dispose(); File.Delete(image); }

        private ResultatTraitement Reussite => new ResultatTraitement { Reussi = true, Image = image, Message = "prête", Avertissements = new[] { "remarque" } };
        private Task Fini() => ecran.Attendre(() => !nuit.EnCours, "la fin du traitement");

        [Fact]
        public async Task UnClicPuisLImage() {
            Assert.True(nuit.PeutObtenir);
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => nuit.Pourcent == 40, "l'avancement");
            Assert.True(nuit.EnCours);
            Assert.Equal("Alignement", nuit.Etape);
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));       // un double clic ne lance pas deux Siril

            siril.Reponse.SetResult(Reussite);
            await Fini();
            Assert.Equal(1, siril.Lancements);
            Assert.Equal("M 81", siril.Demande.Cible);
            Assert.True(nuit.ImagePrete);
            Assert.False(nuit.PeutObtenir);
            Assert.NotNull(nuit.Image);
            Assert.Equal("Ok", nuit.Ton);
            Assert.Equal("remarque", nuit.Detail);
            Assert.Equal(new[] { "+prête" }, hote.Annonces);
        }

        [Fact]
        public async Task Annuler() {
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => nuit.Pourcent == 40, "l'avancement");
            ecran.Faire(() => nuit.AnnulerCommand.Execute(null));
            await Fini();
            Assert.Equal("arrêté", nuit.Message);
            Assert.True(nuit.PeutObtenir);
            Assert.Empty(hote.Annonces);        // la personne vient de cliquer : inutile de la prévenir
        }

        [Fact]
        public async Task SirilManque() {
            siril.Manque = "Il manque Siril";
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => nuit.SirilManque && !nuit.EnCours, "le message");
            Assert.Equal("Il manque Siril", nuit.Message);
            Assert.Equal(0, siril.Lancements);

            // La personne montre un mauvais programme, puis le bon
            await ecran.Faire(() => nuit.ChoisirSiril("C:\\Windows\\notepad.exe"));
            Assert.Equal("", hote.CheminSiril);
            Assert.Contains("siril-cli.exe", nuit.Message);
            siril.Manque = "";
            siril.Reponse.SetResult(Reussite);
            await ecran.Faire(() => nuit.ChoisirSiril(Path.Combine(AppContext.BaseDirectory, "siril.exe")));
            Assert.Contains("siril.exe", hote.CheminSiril);
            Assert.True(nuit.ImagePrete);
        }

        [Fact]
        public void PasDeTraitementPendantUneSerie() {
            hote.Occupation = "une série est en cours";
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            Assert.Equal(0, siril.Lancements);
            Assert.False(nuit.EnCours);
            Assert.Equal("une série est en cours", nuit.Message);
        }

        [Fact]
        public async Task UneSerieQuiDemarreArreteLeTraitement() {
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => nuit.Pourcent == 40, "l'avancement");
            ecran.Faire(nuit.DebutDeSerie);
            await Fini();
            Assert.Contains("Une série de photos a commencé", nuit.Message);
        }

        [Fact]
        public async Task UnePoseArreteLeTraitement() {
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => nuit.Pourcent == 40, "l'avancement");
            hote.Occupation = "pose";
            ecran.Faire(nuit.Surveiller);
            await Fini();
            Assert.Contains("La caméra est au travail", nuit.Message);
        }

        [Fact]
        public async Task AutomatiqueSeulementSiDemandeEtQuandToutEstLibre() {
            ecran.Faire(() => { nuit.FinDeSerie(50); nuit.Surveiller(); });
            Assert.False(nuit.EnCours);                                 // désactivé par défaut

            hote.TraitementAutomatique = true;
            ecran.Faire(() => { nuit.FinDeSerie(2); nuit.Surveiller(); });
            Assert.False(nuit.EnCours);                                 // trop peu de photos

            hote.Occupation = "la monture se range";
            ecran.Faire(() => { nuit.FinDeSerie(50); nuit.Surveiller(); });
            Assert.False(nuit.EnCours);
            Assert.Contains("commencera toute seule", nuit.Message);

            hote.Occupation = "";
            siril.Reponse.SetResult(Reussite);
            ecran.Faire(nuit.Surveiller);
            await ecran.Attendre(() => nuit.ImagePrete, "l'image");
            ecran.Faire(nuit.Surveiller);
            Assert.Equal(1, siril.Lancements);                          // une seule fois par série
        }

        [Fact]
        public async Task UnePanneImprevueLibereLEcran() {
            siril.Reponse.SetException(new InvalidOperationException("panne"));
            ecran.Faire(() => nuit.ObtenirCommand.Execute(null));
            await ecran.Attendre(() => siril.Lancements == 1 && !nuit.EnCours, "la fin");
            Assert.True(nuit.PeutObtenir);
        }

        // ---- Dans le vrai panneau ----

        [FactAvecCiel]
        public async Task LaPhotoSeFaitToutSeuleApresLaSerieEtJamaisPendant() {
            using var banc = BancSequenceur.DeNuit();
            var traitement = Brancher(banc);
            bool commencePendant = false;
            banc.PendantLaPose = n => {
                banc.Cliquer(v => v.Traitement.ObtenirCommand);         // un clic en pleine série : refusé
                commencePendant |= traitement.Lancements > 0;
                return Task.CompletedTask;
            };
            banc.Regler(v => { v.TraitementAutomatique = true; v.NbPhotosTexte = "5"; });
            traitement.Reponse.SetResult(Reussite);
            await banc.LancerEtFinir();
            Assert.False(commencePendant);
            Assert.Equal(5, banc.Lire(v => v.PhotosFaites));

            await banc.Ecran.Attendre(() => banc.VM.Traitement.ImagePrete, "l'image finie");
            Assert.Equal(1, traitement.Lancements);
            Assert.Equal(banc.DossierPhotos, traitement.Demande.DossierNuit);   // le dossier qui CONTIENT « LIGHT »
            Assert.Contains("NGC 7000", traitement.Demande.Cible);
        }

        [FactAvecCiel]
        public async Task UneSerieEntiereSurvitAUnTraitementEnPanne() {
            using var banc = BancSequenceur.DeNuit();
            var traitement = Brancher(banc);
            traitement.Reponse.SetException(new IOException("disque plein"));
            banc.Regler(v => { v.TraitementAutomatique = true; v.NbPhotosTexte = "3"; });
            await banc.LancerEtFinir();
            await banc.Ecran.Attendre(() => traitement.Lancements == 1 && !banc.VM.Traitement.EnCours, "la panne");
            Assert.True(banc.Lire(v => v.EstTerminee));

            banc.Cliquer(v => v.NouvelleSerieCommand);
            await banc.LancerEtFinir();
            Assert.Equal(3, banc.Lire(v => v.PhotosFaites));
        }

        [Fact]
        public void ParDefautRienNEstAutomatique() {
            using var banc = new BancSequenceur();
            Assert.False(banc.Lire(v => v.TraitementAutomatique));
            Assert.False(banc.Lire(v => v.Traitement.Automatique));
        }

        /// <summary>Met un faux traitement dans le vrai panneau.</summary>
        private static FauxTraitement Brancher(BancSequenceur banc) {
            var traitement = new FauxTraitement();
            banc.Regler(v => typeof(SequenceurDockableVM).GetProperty(nameof(v.Traitement)).SetValue(v, new TraitementNuit(v, traitement)));
            return traitement;
        }
    }
}
