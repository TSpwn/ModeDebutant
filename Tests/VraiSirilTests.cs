using ModeDebutant.Traitement;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Le même chemin que le bouton « Obtenir ma photo », avec le VRAI Siril et
    /// une vraie nuit. Long (des minutes) et demande Siril : ignoré, sauf si l'on
    /// donne ESSAI_SIRIL (dossier de Siril) et ESSAI_NUIT (dossier d'une nuit).
    /// </summary>
    [Collection(SirilUnParUn.Nom)]
    public sealed class VraiSirilTests {

        private readonly ITestOutputHelper sortie;
        private static readonly string siril = Environment.GetEnvironmentVariable("ESSAI_SIRIL");
        private static readonly string nuit = Environment.GetEnvironmentVariable("ESSAI_NUIT");

        public VraiSirilTests(ITestOutputHelper sortie) { this.sortie = sortie; }

        [FactVraiSiril]
        public async Task LImageEstFabriqueeEtLesPhotosSontIntactes() {
            var photos = Empreintes();
            var r = await Lancer(-1, TimeSpan.FromSeconds(8));

            Assert.True(r.Reussi, r.Message + " " + r.Detail);
            Assert.True(new FileInfo(r.Image).Length > 100000, r.Image);
            ToutEstFermeEtIntact(photos);
        }

        [FactVraiSiril]
        public async Task AnnulerPolimentEnPleinTravail() {
            var photos = Empreintes();
            var r = await Lancer(35, TimeSpan.FromSeconds(60));
            Assert.True(r.Arrete, r.Message + " " + r.Detail);
            ToutEstFermeEtIntact(photos);
        }

        [FactVraiSiril]
        public async Task AnnulerSansLaisserLeTempsDeFinir() {
            var photos = Empreintes();
            var r = await Lancer(35, TimeSpan.Zero);
            Assert.True(r.Arrete, r.Message + " " + r.Detail);
            ToutEstFermeEtIntact(photos);
        }

        /// <summary>Fabrique l'image ; annule dès que l'avancement atteint <paramref name="annulerA"/> (-1 : jamais).</summary>
        private async Task<ResultatTraitement> Lancer(int annulerA, TimeSpan patience) {
            using var arret = new CancellationTokenSource();
            var chrono = Stopwatch.StartNew();
            double clic = 0;
            string derniere = "";
            var auTravail = new List<string>();
            var avancement = new Avancement(p => {
                if (p.Etape != derniere) { derniere = p.Etape; sortie.WriteLine($"{chrono.Elapsed.TotalSeconds:0} s  {p.Pourcent:0} %  {p.Etape}"); }
                if (annulerA >= 0 && p.Pourcent >= annulerA && !arret.IsCancellationRequested) {
                    clic = chrono.Elapsed.TotalSeconds;
                    sortie.WriteLine("Annuler ! Programmes au travail : " + string.Join(", ", auTravail = DeSiril()));
                    arret.Cancel();
                }
            });
            var traitement = new TraitementSiril(() => siril, Path.Combine(Environnement.Dossier, "service")) { Patience = patience };
            var r = await traitement.Lancer(new DemandeTraitement { DossierNuit = nuit }, avancement, arret.Token);
            sortie.WriteLine($"{chrono.Elapsed.TotalSeconds:0} s (clic à {clic:0.0} s) : {r.Message} {r.Detail} {r.Image} | {string.Join(" / ", r.Avertissements ?? Array.Empty<string>())}");
            if (annulerA >= 0) {
                // Sans cela, « il ne reste rien » ne prouverait rien
                Assert.Contains(auTravail, l => l.Contains("siril-cli", StringComparison.OrdinalIgnoreCase));
                Assert.Contains(auTravail, l => l.Contains("python", StringComparison.OrdinalIgnoreCase));
            }
            return r;
        }

        private void ToutEstFermeEtIntact(Dictionary<string, string> photos) {
            Assert.Empty(DeSiril());        // sans délai : Lancer attend lui-même la fermeture
            Assert.Equal(photos, Empreintes());
            Assert.Empty(Directory.GetDirectories(Path.Combine(nuit, "_OSC_Studio"), "process", SearchOption.AllDirectories));
        }

        /// <summary>Empreinte de chaque fichier des photos (LIGHT, DARK, FLAT…).</summary>
        private static Dictionary<string, string> Empreintes() {
            var vues = new Dictionary<string, string>();
            foreach (var f in Directory.GetDirectories(nuit).Where(d => !Path.GetFileName(d).StartsWith("_"))
                         .SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories)).OrderBy(f => f)) {
                using var flux = File.OpenRead(f);
                vues[f] = Convert.ToHexString(SHA256.HashData(flux));
            }
            Assert.NotEmpty(vues);
            return vues;
        }

        /// <summary>Les programmes de CE Siril (et de son Python) encore ouverts.</summary>
        private static List<string> DeSiril() {
            var profil = Environment.GetEnvironmentVariable("ESSAI_PROFIL");
            var liste = new List<string>();
            foreach (var p in Process.GetProcesses()) {
                using (p) {
                    try {
                        var chemin = p.MainModule.FileName;
                        // Jamais d'après le seul nom : d'autres essais du PC peuvent lancer un « siril-cli » au même moment
                        bool aLui = chemin.StartsWith(Path.GetFullPath(siril), StringComparison.OrdinalIgnoreCase)
                            || (!string.IsNullOrEmpty(profil) && chemin.StartsWith(Path.GetFullPath(profil), StringComparison.OrdinalIgnoreCase))
                            // Le Python d'un environnement virtuel relance celui du PC : on le reconnaît au script qu'il exécute
                            || (p.ProcessName.StartsWith("python", StringComparison.OrdinalIgnoreCase) && p.StartTime > debut
                                && LigneDeCommande(p).Contains("OSC_Studio.py", StringComparison.OrdinalIgnoreCase));
                        if (aLui) { liste.Add(p.Id + " " + chemin); }
                    } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { /* programme du système, ou déjà fermé */ }
                }
            }
            return liste;
        }

        private static readonly DateTime debut = DateTime.Now;

        private static string LigneDeCommande(Process p) {
            const int LigneDeCommandeDuProcessus = 60;
            NtQueryInformationProcess(p.Handle, LigneDeCommandeDuProcessus, IntPtr.Zero, 0, out int taille);
            if (taille <= 0) { return ""; }
            var zone = Marshal.AllocHGlobal(taille);
            try {
                if (NtQueryInformationProcess(p.Handle, LigneDeCommandeDuProcessus, zone, taille, out _) != 0) { return ""; }
                // UNICODE_STRING : longueur en octets, puis l'adresse du texte
                return Marshal.PtrToStringUni(Marshal.ReadIntPtr(zone, IntPtr.Size), (ushort)Marshal.ReadInt16(zone) / 2);
            } finally { Marshal.FreeHGlobal(zone); }
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(IntPtr processus, int sujet, IntPtr zone, int taille, out int utile);

        private sealed class Avancement : IProgress<ProgressionTraitement> {
            private readonly Action<ProgressionTraitement> action;
            public Avancement(Action<ProgressionTraitement> action) { this.action = action; }
            public void Report(ProgressionTraitement p) => action(p);
        }
    }

    /// <summary>Un essai long avec le vrai Siril : seulement si on le demande.</summary>
    internal sealed class FactVraiSirilAttribute : FactAttribute {
        public FactVraiSirilAttribute() {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ESSAI_SIRIL"))) { Skip = "Essai avec le vrai Siril : donner ESSAI_SIRIL et ESSAI_NUIT."; }
        }
    }
}
