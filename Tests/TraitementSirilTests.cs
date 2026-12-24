using ModeDebutant.Traitement;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La fabrication de l'image avec un FAUX siril-cli.exe (Tests\FauxSiril) :
    /// un vrai programme, lancé pour de vrai, qui joue la scène demandée.
    /// </summary>
    [Collection(SirilUnParUn.Nom)]
    public sealed class TraitementSirilTests : IDisposable {

        // Un nom de dossier comme les vrais : accents, apostrophe, espaces
        private readonly string racine = Path.Combine(Path.GetTempPath(), "ModeDebutant.Tests", "Photos d'été " + Guid.NewGuid().ToString("N").Substring(0, 8));
        private readonly ConcurrentQueue<ProgressionTraitement> nouvelles = new ConcurrentQueue<ProgressionTraitement>();

        private string Nuit => Path.Combine(racine, "Nuit du 21 décembre");
        private string Service => Path.Combine(racine, "service");
        private string Demandes => Path.Combine(Service, "Traitement");

        static TraitementSirilTests() {
            // Le faux Siril a besoin du même .NET que les tests (celui de la 3.3 n'est pas forcément installé)
            Environment.SetEnvironmentVariable("DOTNET_ROOT", Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..")));
        }

        public TraitementSirilTests() {
            Directory.CreateDirectory(Path.Combine(Nuit, "LIGHT"));
            File.WriteAllText(Path.Combine(Nuit, "LIGHT", "photo 1.fits"), "une photo");
        }

        public void Dispose() { Directory.Delete(racine, true); }

        // Un vrai Siril poli a tout son temps ici : les tests attendent ce qui se passe, jamais une durée
        private static readonly TimeSpan toutLeTemps = TimeSpan.FromMinutes(5);

        private TraitementSiril Siril(TimeSpan? patience = null) => new TraitementSiril(() => AppContext.BaseDirectory, Service) { Patience = patience ?? toutLeTemps };

        private Task<ResultatTraitement> Jouer(string scene, CancellationToken arret = default, TimeSpan? patience = null) {
            File.WriteAllText(Path.Combine(Nuit, "scene.txt"), scene);
            File.WriteAllBytes(Path.Combine(Nuit, "modele.png"), ImagesDeTest.UnPixel);
            return Siril(patience).Lancer(new DemandeTraitement { DossierNuit = Nuit, Cible = "M 81" }, new SurLeChamp(p => {
                nouvelles.Enqueue(p);
                if (p.Pourcent == 40) { File.WriteAllText(Path.Combine(Nuit, "vu.txt"), ""); }
            }), arret);
        }

        private void LaPhotoEstIntacte() => Assert.Equal("une photo", File.ReadAllText(Path.Combine(Nuit, "LIGHT", "photo 1.fits")));

        /// <summary>Dès que Lancer a répondu, tout est fermé : on n'accorde aucun délai.</summary>
        private void PlusAucunProcessus() {
            var numeros = File.ReadAllLines(Path.Combine(Nuit, "processus.txt")).Select(int.Parse).ToArray();
            Assert.Equal(2, numeros.Length);
            Assert.DoesNotContain(numeros, n => Vivant(n));
        }

        private static bool Vivant(int numero) {
            try { using var p = Process.GetProcessById(numero); return p.ProcessName == "siril-cli" && !p.HasExited; } catch (ArgumentException) { return false; }
        }

        [Fact]
        public async Task Reussite() {
            var r = await Jouer("reussite");

            Assert.True(r.Reussi, r.Message + " " + r.Detail);
            Assert.Equal(Path.Combine(Nuit, "M81.png"), r.Image);
            Assert.Equal(new[] { "une remarque" }, r.Avertissements);
            Assert.Contains(nouvelles, n => n.Pourcent == 40 && n.Etape == "Alignement des étoiles");
            LaPhotoEstIntacte();
            // La licence voyage avec le script
            Assert.Contains("MIT", File.ReadAllText(Path.Combine(Directory.GetDirectories(Demandes).Single(), "LICENSE")));
        }

        [Fact]
        public async Task SirilNeVoitPasLesReglagesDUnAutreMsys() {
            Environment.SetEnvironmentVariable("MSYSTEM", "MINGW64");
            Environment.SetEnvironmentVariable("PYTHONHOME", "ailleurs");
            try { Assert.True((await Jouer("reussite")).Reussi); } finally {
                Environment.SetEnvironmentVariable("MSYSTEM", null);
                Environment.SetEnvironmentVariable("PYTHONHOME", null);
            }
            var vues = File.ReadAllLines(Path.Combine(Nuit, "environnement.txt"));
            Assert.Contains("OSC_STUDIO_DEMANDE", vues);
            Assert.DoesNotContain("MSYSTEM", vues);
            Assert.DoesNotContain("PYTHONHOME", vues);
        }

        [Theory]
        [InlineData("place", "détail de la panne")]                 // disque plein : OSC Studio donne les chiffres
        [InlineData("trop_peu", "détail de la panne")]
        [InlineData("aucune_photo", "Aucune photo du ciel")]
        [InlineData("siril", "ne répond plus")]
        [InlineData("traitement", "trop peu d'étoiles")]
        [InlineData("code_inconnu", "en plein travail")]
        [InlineData("pendant", "en plein travail")]
        [InlineData("avant", "avant de commencer")]
        [InlineData("menteur", "en plein travail")]
        [InlineData("bavard", "trop peu d'étoiles")]
        public async Task UnePanneDonneUnePhraseSimple(string scene, string attendu) {
            var r = await Jouer(scene);

            Assert.False(r.Reussi);
            Assert.False(r.Arrete);
            Assert.Contains(attendu, r.Message);
            if (scene == "avant") { Assert.Contains("Impossible de demarrer Python", r.Detail); }
            else { Assert.False(Directory.Exists(Path.Combine(Nuit, "_OSC_Studio", "M81", "process")), "fichiers provisoires oubliés"); }
            LaPhotoEstIntacte();
        }

        [Fact]
        public async Task AnnulerPoliment() {
            using var arret = new CancellationTokenSource();
            var tache = Jouer("poli", arret.Token);
            await AuTravail(tache);
            arret.Cancel();
            var r = await tache;

            Assert.True(r.Arrete);
            // C'est bien lui qui a répondu « arrêté » : on ne l'a pas fermé de force
            Assert.Contains("\"arrete\"", File.ReadAllText(Path.Combine(Directory.GetDirectories(Demandes).Single(), "etat.json")));
            Assert.False(Directory.Exists(Path.Combine(Nuit, "_OSC_Studio", "M81", "process")));
            LaPhotoEstIntacte();
        }

        [Fact]
        public async Task AnnulerUnSirilTetuFermeAussiSesEnfants() {
            using var arret = new CancellationTokenSource();
            var tache = Jouer("tetu", arret.Token, patience: TimeSpan.FromSeconds(1));
            await AuTravail(tache);
            arret.Cancel();
            var r = await tache;

            Assert.True(r.Arrete);
            PlusAucunProcessus();
            Assert.False(Directory.Exists(Path.Combine(Nuit, "_OSC_Studio", "M81", "process")));
            LaPhotoEstIntacte();
        }

        [Fact]
        public async Task UnSirilQuiOublieDeSeFermerEstFerme() {
            Assert.True((await Jouer("muet")).Reussi);
            PlusAucunProcessus();
        }

        [Fact]
        public async Task DossierDesPhotosIntrouvable() {
            var r = await Siril().Lancer(new DemandeTraitement { DossierNuit = Path.Combine(racine, "débranché") }, null, default);
            Assert.False(r.Reussi);
            Assert.Contains("introuvable", r.Message);
        }

        [Fact]
        public async Task DossierDeServiceImpossibleAEcrire() {
            // Comme un disque plein ou interdit : la création du dossier échoue
            Directory.CreateDirectory(racine);
            File.WriteAllText(Service, "un fichier à la place du dossier");
            var r = await Jouer("reussite");
            Assert.False(r.Reussi);
            Assert.Contains("n'a pas pu démarrer", r.Message);
            Assert.NotEqual("", r.Detail);
        }

        [Fact]
        public async Task LesRestesDUnTraitementCoupeNetSontEffaces() {
            // N.I.N.A. fermé en plein travail : la demande dit « en_cours », plus personne ne tient le verrou
            var ancienne = Path.Combine(Demandes, "20261221-230000-abcdef");
            var travail = Path.Combine(Nuit, "_OSC_Studio", "M31");
            Directory.CreateDirectory(ancienne);
            Directory.CreateDirectory(Path.Combine(travail, "process"));
            File.WriteAllText(Path.Combine(travail, "process", "gros.fit"), "x");
            File.WriteAllText(Path.Combine(travail, "journal.txt"), "à garder");
            File.WriteAllText(Path.Combine(ancienne, "demande.json"), EchangeOscStudio.Demande(new DemandeTraitement { DossierNuit = Nuit }, "20261221-230000-abcdef"));
            File.WriteAllText(Path.Combine(ancienne, "etat.json"), "{\"id\":\"20261221-230000-abcdef\",\"statut\":\"en_cours\",\"travail\":" + System.Text.Json.JsonSerializer.Serialize(travail) + "}");

            Assert.True((await Jouer("reussite")).Reussi);

            Assert.False(Directory.Exists(ancienne));
            Assert.False(Directory.Exists(Path.Combine(travail, "process")));
            Assert.True(File.Exists(Path.Combine(travail, "journal.txt")));
            LaPhotoEstIntacte();
        }

        [Fact]
        public async Task DesRestesImpossiblesAEffacerSontGardesPourLaProchaineFois() {
            var ancienne = Path.Combine(Demandes, "20261221-230000-abcdef");
            var travail = Path.Combine(Nuit, "_OSC_Studio", "M31");
            Directory.CreateDirectory(ancienne);
            Directory.CreateDirectory(Path.Combine(travail, "process"));
            var gros = Path.Combine(travail, "process", "gros.fit");
            File.WriteAllText(gros, "x");
            File.WriteAllText(Path.Combine(ancienne, "demande.json"), EchangeOscStudio.Demande(new DemandeTraitement { DossierNuit = Nuit }, "20261221-230000-abcdef"));
            File.WriteAllText(Path.Combine(ancienne, "etat.json"), "{\"id\":\"20261221-230000-abcdef\",\"statut\":\"en_cours\",\"travail\":" + System.Text.Json.JsonSerializer.Serialize(travail) + "}");

            using (new FileStream(gros, FileMode.Open, FileAccess.Read, FileShare.None)) {
                Assert.True((await Jouer("reussite")).Reussi);
                Assert.True(Directory.Exists(ancienne));    // la seule trace de ces fichiers
            }
            Assert.True((await Jouer("reussite")).Reussi);
            Assert.False(Directory.Exists(ancienne));
            Assert.False(File.Exists(gros));
        }

        [Fact]
        public void LeMenageRefuseToutAutreDossier() {
            // « process » ailleurs que dans <nuit>\_OSC_Studio\<cible> : on n'y touche pas
            foreach (var ailleurs in new[] { Nuit, Path.Combine(Nuit, "LIGHT"), Path.Combine(Nuit, "_OSC_Studio"), Path.Combine(Nuit, "_OSC_Studio", "..", "LIGHT") }) {
                var piege = Path.Combine(ailleurs, "process");
                Directory.CreateDirectory(piege);
                MenageTraitement.Nettoyer(Nuit, ailleurs);
                Assert.True(Directory.Exists(piege), ailleurs);
            }
            Assert.False(MenageTraitement.EstNotreDossier("", Nuit));
            Assert.False(MenageTraitement.EstNotreDossier(Nuit, "_OSC_Studio\\M81"));
        }

        [Fact]
        public void ChercherSiril() {
            var bon = Directory.CreateDirectory(Path.Combine(racine, "Siril 1.4", "bin")).FullName;
            var vieux = Directory.CreateDirectory(Path.Combine(racine, "Siril 1.2")).FullName;
            foreach (var dossier in new[] { bon, vieux }) { File.WriteAllText(Path.Combine(dossier, "siril-cli.exe"), ""); }
            Version Version(string chemin) => new Version(1, chemin.Contains("1.4") ? 4 : 2);

            Assert.Null(DetectionSiril.Chercher(new[] { "", null, "C:\\n'existe pas", "relatif" }, Version));
            var trouve = DetectionSiril.Chercher(new[] { vieux, Path.GetDirectoryName(bon) }, Version);
            Assert.Equal(Path.Combine(bon, "siril-cli.exe"), trouve.Chemin);
            Assert.False(DetectionSiril.Chercher(new[] { vieux }, Version).AssezRecent);
            // On nous montre siril.exe : c'est siril-cli.exe, à côté, qui sert
            Assert.Equal(Path.Combine(bon, "siril-cli.exe"), DetectionSiril.TrouverProgramme("\"" + Path.Combine(bon, "siril.exe") + "\""));
        }

        [Fact]
        public void SirilEstTrouveDansLePath() {
            var avant = Environment.GetEnvironmentVariable("PATH");
            Environment.SetEnvironmentVariable("PATH", avant + ";;" + AppContext.BaseDirectory);
            try { Assert.NotNull(DetectionSiril.Chercher("")); } finally { Environment.SetEnvironmentVariable("PATH", avant); }
        }

        [Theory]
        [InlineData("siril 1.4.0-beta3", "1.4.0")]
        [InlineData("log: Siril v1.4.6", "1.4.6")]
        [InlineData("n'importe quoi", null)]
        public void LireLaVersion(string texte, string attendue) => Assert.Equal(attendue, DetectionSiril.LireVersion(texte)?.ToString());

        [Theory]
        [InlineData("")]
        [InlineData("{ coupé")]
        [InlineData("[1, 2]")]
        public void UnEtatAbimeNeFaitRienTomber(string json) => Assert.Null(EtatOscStudio.Interpreter(json));

        [Fact]
        public void UnCheminPiegeEstRefuse() {
            Assert.Equal("\"C:/Photos d'été/x.py\"", EchangeOscStudio.PourSiril("C:\\Photos d'été\\x.py"));
            Assert.Throws<ArgumentException>(() => EchangeOscStudio.PourSiril("x\"\nrm y"));
        }

        /// <summary>Attend que le faux Siril soit en plein travail (ou qu'il ait tout arrêté : le test échoue).</summary>
        private async Task AuTravail(Task<ResultatTraitement> tache) {
            while (!nouvelles.Any(n => n.Pourcent == 40)) {
                Assert.False(tache.IsCompleted, "fini sans avoir travaillé : " + (tache.IsCompletedSuccessfully ? tache.Result.Message + " " + tache.Result.Detail : ""));
                await Task.Delay(50);
            }
        }

        /// <summary>Comme Progress, mais sans passer par un autre fil : l'ordre est sûr.</summary>
        private sealed class SurLeChamp : IProgress<ProgressionTraitement> {
            private readonly Action<ProgressionTraitement> action;
            public SurLeChamp(Action<ProgressionTraitement> action) { this.action = action; }
            public void Report(ProgressionTraitement p) => action(p);
        }
    }

    /// <summary>Les tests qui lancent de vrais programmes : un seul à la fois, et rien d'autre à côté.</summary>
    [CollectionDefinition(Nom, DisableParallelization = true)]
    public sealed class SirilUnParUn { public const string Nom = "Siril, un par un"; }

    internal static class ImagesDeTest {
        /// <summary>La plus petite image PNG possible.</summary>
        public static readonly byte[] UnPixel = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
    }
}
