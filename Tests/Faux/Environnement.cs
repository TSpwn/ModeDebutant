using NINA.Astrometry;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Met les tests « sous cloche », AVANT la toute première ligne de
    /// N.I.N.A. ou du plugin :
    ///  - le dossier de travail de N.I.N.A. (journaux, base du ciel) devient
    ///    un dossier temporaire : les vrais journaux ne sont ni touchés, ni
    ///    nettoyés par les tests ;
    ///  - tout accès internet passe par un faux relais local qui refuse tout
    ///    et note l'adresse demandée : aucune alerte ne peut partir ;
    ///  - le dossier personnel de Windows devient aussi un dossier jetable :
    ///    ni les réglages ni le Bureau de l'utilisateur ne sont lus ou écrits ;
    ///  - les calculs du ciel de N.I.N.A. (NOVAS) sont empruntés à
    ///    l'installation de N.I.N.A. si elle existe, sans rien copier. Sinon
    ///    (contrôle GitHub), les tests qui en dépendent sont marqués
    ///    « ignorés » au lieu d'échouer.
    /// </summary>
    internal static class Environnement {

        /// <summary>Dossier jetable, propre à cette exécution des tests.</summary>
        public static readonly string Dossier =
            Path.Combine(Path.GetTempPath(), "ModeDebutant.Tests", Guid.NewGuid().ToString("N"));

        public static readonly RelaisInterdit Internet = new RelaisInterdit();

        /// <summary>Les calculs du ciel de N.I.N.A. fonctionnent-ils ici ?</summary>
        public static bool CielDisponible { get; private set; }

        [ModuleInitializer]
        internal static void Preparer() {
            Directory.CreateDirectory(Dossier);
            SIsolerDuVraiProfil();
            CoreUtil.APPLICATIONTEMPPATH = Dossier;
            // Le plugin démarre en anglais : on choisit le français, langue des tests
            File.WriteAllText(Path.Combine(Dossier, @"AppData\Local\NINA\ModeDebutant.langue"), "fr");
            HttpClient.DefaultProxy = Internet;
            AppDomain.CurrentDomain.ProcessExit += (s, e) => {
                try { Logger.CloseAndFlush(); Directory.Delete(Dossier, true); } catch { /* restes d'un dossier temporaire */ }
            };

            // Les bulles de N.I.N.A. s'affichent sur le fil qui les a créées :
            // celui-ci n'affiche rien, elles restent donc en attente à jamais.
            try { RuntimeHelpers.RunClassConstructor(typeof(Notification).TypeHandle); } catch { /* pas d'écran */ }

            CielDisponible = EmprunterLeCiel();
        }

        // Le plugin range deux petits fichiers (la langue choisie, les appareils
        // déjà vus) dans le dossier personnel de Windows, et le test de monture
        // écrit sur le Bureau. On donne donc aux tests un dossier personnel vide :
        // ils n'écrivent jamais chez l'utilisateur.
        private static void SIsolerDuVraiProfil() {
            foreach (var d in new[] { @"AppData\Local\NINA", @"AppData\Roaming", "Desktop", "Documents" }) {
                Directory.CreateDirectory(Path.Combine(Dossier, d));
            }
            Environment.SetEnvironmentVariable("USERPROFILE", Dossier);
            Environment.SetEnvironmentVariable("LOCALAPPDATA", Path.Combine(Dossier, @"AppData\Local"));
            Environment.SetEnvironmentVariable("APPDATA", Path.Combine(Dossier, @"AppData\Roaming"));
        }

        private static bool EmprunterLeCiel() {
            if (Environment.GetEnvironmentVariable("MODEDEBUTANT_SANS_NINA") == "1") { return false; }
            string nina = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "N.I.N.A. - Nighttime Imaging 'N' Astronomy") + Path.DirectorySeparatorChar;
            if (!File.Exists(Path.Combine(nina, "External", "x64", "NOVAS", "NOVAS31lib.dll"))) { return false; }

            // NOVAS et SOFA cherchent leurs fichiers à côté du programme, une
            // seule fois, à leur premier emploi : on leur montre N.I.N.A.
            const string cle = "APP_CONTEXT_BASE_DIRECTORY";
            object avant = AppContext.GetData(cle);
            try {
                CielDeNina.Brancher(); // la 3.3 trouve ainsi la SOFA de la 3.2
                AppContext.SetData(cle, nina);
                RuntimeHelpers.RunClassConstructor(typeof(NOVAS).TypeHandle);
                RuntimeHelpers.RunClassConstructor(typeof(SOFA).TypeHandle);
            } catch {
                return false;
            } finally {
                AppContext.SetData(cle, avant);
            }
            try {
                ApprendreLaRotationDeLaTerre();
                return !double.IsNaN(AstroUtil.GetLocalSiderealTime(DateTime.UtcNow, 0));
            } catch {
                return false;
            }
        }

        // N.I.N.A. lit dans sa base de données les millièmes de seconde de
        // retard de la Terre. Ici il n'y a pas de base (et on ne touche pas à la
        // vraie) : sans ces valeurs, tous ses calculs du ciel répondent NaN.
        private static void ApprendreLaRotationDeLaTerre() {
            var memoire = (ConcurrentDictionary<DateTime, double>)typeof(AstroUtil)
                .GetField("DeltaUTCache", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
            for (int jour = -400; jour <= 400; jour++) { memoire[DateTime.UtcNow.Date.AddDays(jour)] = 0.05; }
        }
    }

    /// <summary>Un test qui a besoin des calculs du ciel de N.I.N.A.</summary>
    public sealed class FactAvecCielAttribute : FactAttribute {
        public FactAvecCielAttribute() {
            if (!Environnement.CielDisponible) { Skip = "Calculs du ciel de N.I.N.A. absents de cet ordinateur."; }
        }
    }

    /// <summary>Même chose, pour un test à plusieurs jeux de valeurs.</summary>
    public sealed class TheoryAvecCielAttribute : TheoryAttribute {
        public TheoryAvecCielAttribute() {
            if (!Environnement.CielDisponible) { Skip = "Calculs du ciel de N.I.N.A. absents de cet ordinateur."; }
        }
    }
}
