using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace FauxSiril {

    /// <summary>
    /// Tient les rôles de Siril ET du script OSC_Studio.py : lit la demande,
    /// joue la scène écrite dans « scene.txt » (dans le dossier de la nuit) et
    /// répond dans etat.json.
    /// </summary>
    internal static class Programme {

        private static string service, nuit, id;

        private static int Main(string[] arguments) {
            if (arguments.Contains("--version")) { Console.WriteLine("siril 1.4.6"); return 0; }
            if (arguments.Contains("enfant")) { Thread.Sleep(600000); return 0; }    // un « Python » qui traîne

            // siril-cli -s "…/lancer.ssf" : la recette doit être là, et lancer notre script
            var recette = File.ReadAllLines(arguments[Array.IndexOf(arguments, "-s") + 1]);
            var script = recette.Single(l => l.StartsWith("pyscript ")).Substring("pyscript ".Length).Trim('"');
            if (!File.ReadAllText(script).Contains("OSC_STUDIO_DEMANDE")) { return 3; }

            var demande = Environment.GetEnvironmentVariable("OSC_STUDIO_DEMANDE");
            service = Path.GetDirectoryName(demande);
            using (var doc = JsonDocument.Parse(File.ReadAllText(demande))) {
                nuit = doc.RootElement.GetProperty("dossier").GetString();
                id = doc.RootElement.GetProperty("id").GetString();
            }
            File.WriteAllLines(Path.Combine(nuit, "environnement.txt"), Environment.GetEnvironmentVariables().Keys.Cast<string>());

            var travail = Path.Combine(nuit, "_OSC_Studio", "M81");
            Directory.CreateDirectory(Path.Combine(travail, "process"));
            File.WriteAllText(Path.Combine(travail, "process", "provisoire.fit"), "des gigaoctets");

            Console.WriteLine("log: Running command: pyscript");
            Console.Error.WriteLine("une ligne d'erreur");
            var scene = File.ReadAllText(Path.Combine(nuit, "scene.txt")).Trim();
            switch (scene) {
                case "reussite":
                    Noter("en_cours", 40, travail);
                    Attendre(Path.Combine(nuit, "vu.txt"));     // écrit par le test quand il a vu les 40 %
                    File.Copy(Path.Combine(nuit, "modele.png"), Path.Combine(nuit, "M81.png"), true);
                    Noter("termine", 100, travail, image: Path.Combine(nuit, "M81.png"));
                    return 0;
                case "muet":                // réussit, mais oublie de se fermer
                    File.Copy(Path.Combine(nuit, "modele.png"), Path.Combine(nuit, "M81.png"), true);
                    LancerUnEnfant();           // AVANT la réponse : après elle, on peut être arrêté à tout moment
                    Noter("termine", 100, travail, image: Path.Combine(nuit, "M81.png"));
                    Thread.Sleep(600000);
                    return 0;
                case "menteur":             // dit avoir réussi, sans image
                    Noter("termine", 100, travail, image: Path.Combine(nuit, "absente.png"));
                    return 0;
                case "avant":               // tombe avant d'avoir commencé
                    Console.WriteLine("log: Impossible de demarrer Python");
                    return 1;
                case "pendant":             // tombe en plein travail
                    Noter("en_cours", 40, travail);
                    return 1;
                case "bavard":              // remplit le tuyau : il faut bien que quelqu'un le vide
                    for (int i = 0; i < 20000; i++) { Console.WriteLine("log: ligne " + i + " " + new string('x', 80)); }
                    Noter("erreur", 0, travail, code: "traitement", erreur: "fini de parler");
                    return 0;
                case "poli":                // s'arrête quand on le lui demande
                    Noter("en_cours", 40, travail);
                    Attendre(Path.Combine(service, "arret"));
                    Noter("arrete", 40, travail);
                    return 0;
                case "tetu":                // n'écoute rien, et son enfant non plus
                    LancerUnEnfant();
                    Noter("en_cours", 40, travail);
                    Thread.Sleep(600000);
                    return 0;
                default:                    // une panne annoncée par son code
                    Noter("erreur", 10, travail, code: scene, erreur: "détail de la panne");
                    return 0;
            }
        }

        /// <summary>Attend un fichier, sans compter le temps (le garde-fou est large : le PC peut être très chargé).</summary>
        private static void Attendre(string fichier) {
            for (int i = 0; i < 6000 && !File.Exists(fichier); i++) { Thread.Sleep(50); }
        }

        private static void LancerUnEnfant() {
            using var enfant = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "enfant") { UseShellExecute = false });
            File.WriteAllText(Path.Combine(nuit, "processus.txt"), Environment.ProcessId + "\n" + enfant.Id);
        }

        private static void Noter(string statut, int pourcent, string travail, string image = "", string code = "", string erreur = "") {
            var etat = Path.Combine(service, "etat.json");
            File.WriteAllText(etat + ".tmp", JsonSerializer.Serialize(new Dictionary<string, object> {
                ["version"] = 1, ["id"] = id, ["statut"] = statut, ["etape"] = "Alignement des étoiles", ["pourcent"] = pourcent,
                ["travail"] = travail, ["image"] = image, ["code"] = code, ["erreur"] = erreur,
                ["avertissements"] = new[] { "une remarque" }
            }));
            for (int essai = 0; ; essai++) {
                try { File.Move(etat + ".tmp", etat, true); return; } catch (Exception ex) when (essai < 1500 && (ex is IOException || ex is UnauthorizedAccessException)) { Thread.Sleep(20); }
            }
        }
    }
}
