using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace ModeDebutant.Traitement {

    /// <summary>
    /// Un programme lancé par nous, avec TOUT ce qu'il lance à son tour (Siril
    /// démarre Python, qui peut démarrer autre chose).
    ///
    /// Windows a un outil exprès pour cela, l'« objet travail » (job) : une
    /// boîte où l'on met le premier programme ; ses enfants y naissent aussi.
    /// On peut alors arrêter la boîte entière, et rien qu'elle : un Siril
    /// ouvert à la main par la personne n'est jamais touché. Et si N.I.N.A.
    /// se ferme, Windows vide la boîte tout seul.
    /// </summary>
    internal sealed class ProcessusSurveille : IDisposable {

        private readonly Process processus;
        private IntPtr boite;

        private ProcessusSurveille(Process processus) { this.processus = processus; }

        /// <summary>Lance le programme, en priorité basse, sans fenêtre.
        /// « ligne » reçoit tout ce qu'il écrit (depuis un autre fil).</summary>
        public static ProcessusSurveille Demarrer(ProcessStartInfo infos, Action<string> ligne) {
            infos.UseShellExecute = false;
            infos.CreateNoWindow = true;
            infos.RedirectStandardInput = infos.RedirectStandardOutput = infos.RedirectStandardError = true;

            var p = new Process { StartInfo = infos };
            p.OutputDataReceived += (s, e) => { if (e.Data != null) { ligne(e.Data); } };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) { ligne(e.Data); } };
            p.Start();
            var surveille = new ProcessusSurveille(p);
            surveille.MettreEnBoite();
            try { p.PriorityClass = ProcessPriorityClass.Idle; } catch (Exception ex) {
                Logger.Warning("Mode Debutant : priorite basse refusee : " + ex.Message);
            }
            p.StandardInput.Close();    // il n'y a personne au clavier
            // Il faut VIDER ce qu'il écrit : sinon, le tuyau plein, il se bloquerait
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return surveille;
        }

        public bool Fini => processus.HasExited;

        /// <summary>
        /// Arrête notre programme et ses enfants (sans effet s'ils sont déjà finis),
        /// et ATTEND qu'ils soient tous vraiment partis : Windows met un moment à
        /// fermer un programme, et tant qu'un seul respire encore, ses fichiers
        /// restent pris et le ménage échoue.
        /// </summary>
        public void Arreter() {
            var tous = EnBoite();
            try {
                if (boite != IntPtr.Zero) { TerminateJobObject(boite, 1); }
                if (!processus.HasExited) { processus.Kill(entireProcessTree: true); }
                processus.WaitForExit(5000);
                var chrono = Stopwatch.StartNew();
                foreach (var p in tous) {
                    if (!p.WaitForExit((int)Math.Max(0, 10000 - chrono.ElapsedMilliseconds))) {
                        Logger.Warning("Mode Debutant : un programme de Siril tarde a se fermer (" + p.Id + ")");
                    }
                }
                // Ses dernières lignes sont peut-être encore en route : ce sont elles qui expliquent une panne
                using var delai = new CancellationTokenSource(5000);
                processus.WaitForExitAsync(delai.Token).GetAwaiter().GetResult();
            } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is AggregateException || ex is OperationCanceledException) {
                Logger.Warning("Mode Debutant : arret de Siril : " + ex.Message);
            } finally {
                foreach (var p in tous) { p.Dispose(); }
            }
        }

        /// <summary>Les programmes encore ouverts dans la boîte (Siril, ses Python…).</summary>
        private List<Process> EnBoite() {
            var liste = new List<Process>();
            if (boite == IntPtr.Zero) { return liste; }
            // Réponse de Windows : deux nombres (total, reçus) puis les numéros des programmes
            const int place = 256;
            int taille = 8 + place * IntPtr.Size;
            var memoire = Marshal.AllocHGlobal(taille);
            try {
                if (!QueryInformationJobObject(boite, ListeDesProgrammes, memoire, taille, IntPtr.Zero)) { return liste; }
                int nombre = Marshal.ReadInt32(memoire, 4);
                for (int i = 0; i < nombre; i++) {
                    try {
                        var p = Process.GetProcessById((int)Marshal.ReadIntPtr(memoire, 8 + i * IntPtr.Size));
                        liste.Add(p);
                        _ = p.SafeHandle;       // on le « tient » dès maintenant : son numéro ne pourra pas resservir
                    } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) { /* parti entre-temps */ }
                }
            } finally { Marshal.FreeHGlobal(memoire); }
            return liste;
        }

        public void Dispose() {
            Arreter();
            if (boite != IntPtr.Zero) { CloseHandle(boite); boite = IntPtr.Zero; }
            processus.Dispose();
        }

        private void MettreEnBoite() {
            var b = CreateJobObject(IntPtr.Zero, null);
            var limites = new LimitesEtendues();
            limites.Base.Drapeaux = ArreterALaFermeture | PrioriteImposee;
            limites.Base.Priorite = PrioriteBasse;
            if (b != IntPtr.Zero
                && SetInformationJobObject(b, InformationsEtendues, ref limites, Marshal.SizeOf<LimitesEtendues>())
                && AssignProcessToJobObject(b, processus.Handle)) {
                boite = b;
                return;
            }
            // Sans boîte, Arreter() se rabat sur la recherche des enfants un à un
            Logger.Warning("Mode Debutant : Siril tourne hors de sa boite (erreur Windows " + Marshal.GetLastWin32Error() + ")");
            if (b != IntPtr.Zero) { CloseHandle(b); }
        }

        // ---- Les fonctions de Windows (kernel32), telles que Microsoft les documente ----

        private const int InformationsEtendues = 9;         // JobObjectExtendedLimitInformation
        private const int ListeDesProgrammes = 3;           // JobObjectBasicProcessIdList
        private const uint PrioriteImposee = 0x20;          // JOB_OBJECT_LIMIT_PRIORITY_CLASS
        private const uint ArreterALaFermeture = 0x2000;    // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        private const uint PrioriteBasse = 0x40;            // IDLE_PRIORITY_CLASS

        [StructLayout(LayoutKind.Sequential)]
        private struct LimitesDeBase {
            public long TempsParProcessus, TempsTotal;
            public uint Drapeaux;
            public UIntPtr MemoireMini, MemoireMaxi;
            public uint NombreMaxi;
            public UIntPtr Affinite;
            public uint Priorite, Planification;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Compteurs { public ulong Lectures, Ecritures, Autres, OctetsLus, OctetsEcrits, OctetsAutres; }

        [StructLayout(LayoutKind.Sequential)]
        private struct LimitesEtendues {
            public LimitesDeBase Base;
            public Compteurs Compteurs;
            public UIntPtr MemoireProcessus, MemoireBoite, PicProcessus, PicBoite;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr securite, string nom);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr boite, int genre, ref LimitesEtendues infos, int taille);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr boite, IntPtr processus);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryInformationJobObject(IntPtr boite, int genre, IntPtr infos, int taille, IntPtr tailleRendue);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TerminateJobObject(IntPtr boite, uint code);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr poignee);
    }
}
