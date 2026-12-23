using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ModeDebutant.Traitement {

    /// <summary>
    /// La « boîte aux lettres » entre le plugin et OSC Studio : un dossier à
    /// nous, un par traitement, où l'on dépose la demande et où l'on relit
    /// l'état. (Le même accord est décrit dans OSC_Studio.py, partie « SANS
    /// FENÊTRE ».)
    ///
    ///   demande.json   ce qu'on veut (écrit par nous)
    ///   etat.json      où ça en est, puis le résultat (écrit par OSC Studio)
    ///   arret          posé par nous : « arrête-toi »
    ///   lancer.ssf     la recette de deux lignes que Siril exécute
    ///   OSC_Studio.py  le script lui-même (il voyage DANS le plugin), et sa LICENSE
    ///   journal.txt    ce que Siril a raconté
    ///   verrou         tenu ouvert tant que le traitement tourne
    /// </summary>
    public sealed class EchangeOscStudio {

        public const string VariableDemande = "OSC_STUDIO_DEMANDE";
        public const string VariableLangue = "OSC_STUDIO_LANG";

        private const int VersionDemande = 1;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false); // sans marque en tête : Siril lit le .ssf tel quel

        public EchangeOscStudio(string dossier) {
            Dossier = dossier;
            Id = Path.GetFileName(dossier);
        }

        public string Dossier { get; }
        public string Id { get; }
        public string FichierDemande => Path.Combine(Dossier, "demande.json");
        public string FichierEtat => Path.Combine(Dossier, "etat.json");
        public string FichierArret => Path.Combine(Dossier, "arret");
        public string FichierRecette => Path.Combine(Dossier, "lancer.ssf");
        public string FichierScript => Path.Combine(Dossier, "OSC_Studio.py");
        public string FichierJournal => Path.Combine(Dossier, "journal.txt");
        public string FichierVerrou => Path.Combine(Dossier, "verrou");

        /// <summary>Range le script, sa licence, la recette et la demande.</summary>
        public void Deposer(DemandeTraitement demande) {
            Directory.CreateDirectory(Dossier);
            Copier("OscStudio.OSC_Studio.py", FichierScript);
            Copier("OscStudio.LICENSE", Path.Combine(Dossier, "LICENSE"));
            File.WriteAllText(FichierRecette, Recette(FichierScript), Utf8);
            File.WriteAllText(FichierDemande, Demande(demande, Id), Utf8);
        }

        /// <summary>Sort un fichier rangé dans la DLL (voir ModeDebutant.csproj).</summary>
        private static void Copier(string ressource, string fichier) {
            using var source = typeof(EchangeOscStudio).Assembly.GetManifestResourceStream(ressource);
            using var copie = File.Create(fichier);
            source.CopyTo(copie);
        }

        /// <summary>La demande, en JSON. C'est le JSON qui protège les accents, les
        /// apostrophes et les chemins réseau : aucun chemin de photo ne passe par
        /// une ligne de commande.</summary>
        public static string Demande(DemandeTraitement demande, string id) {
            return JsonSerializer.Serialize(new Dictionary<string, object> {
                ["version"] = VersionDemande,
                ["id"] = id,
                ["dossier"] = demande.DossierNuit,
                ["cible"] = demande.Cible ?? "",
                ["mode"] = "color",
                ["nettoyer"] = true
            });
        }

        /// <summary>Le petit fichier de commandes de Siril qui lance le script.</summary>
        public static string Recette(string script) {
            return "requires 1.4.0\npyscript " + PourSiril(script) + "\n";
        }

        /// <summary>
        /// Un chemin écrit pour Siril : entre guillemets, avec des barres
        /// obliques. Un guillemet ou un retour à la ligne permettrait de glisser
        /// une AUTRE commande dans la recette : refusé (Windows les interdit de
        /// toute façon dans un nom de fichier).
        /// </summary>
        public static string PourSiril(string chemin) {
            if (string.IsNullOrWhiteSpace(chemin) || chemin.Any(c => c == '"' || char.IsControl(c))) {
                throw new ArgumentException("Chemin impossible à donner à Siril : " + chemin);
            }
            return "\"" + chemin.Replace('\\', '/') + "\"";
        }

        /// <summary>
        /// L'état du moment, ou null s'il n'y en a pas (encore), s'il est
        /// abîmé, ou s'il répond à une autre demande. Ne lève jamais.
        /// </summary>
        public EtatOscStudio LireEtat() {
            try {
                if (!File.Exists(FichierEtat)) { return null; }
                // « Delete » : on laisse OSC Studio remplacer le fichier pendant qu'on le lit
                using var flux = new FileStream(FichierEtat, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var lecteur = new StreamReader(flux, Encoding.UTF8);
                var etat = EtatOscStudio.Interpreter(lecteur.ReadToEnd());
                // Sans identifiant : la demande était illisible, OSC Studio le dit
                return etat != null && (etat.Id == Id || etat.Id == "") ? etat : null;
            } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                return null; // en train d'être remplacé : on relira dans un instant
            }
        }
    }

    /// <summary>Le contenu de etat.json.</summary>
    public sealed class EtatOscStudio {
        public string Id { get; private set; } = "";
        /// <summary>en_cours, termine, arrete ou erreur.</summary>
        public string Statut { get; private set; } = "";
        public string Etape { get; private set; } = "";
        public int Pourcent { get; private set; }
        /// <summary>Le dossier de travail créé par OSC Studio (le seul qu'on ait le droit de vider).</summary>
        public string Travail { get; private set; } = "";
        public string Image { get; private set; } = "";
        public string Lineaire { get; private set; } = "";
        public string Code { get; private set; } = "";
        public string Erreur { get; private set; } = "";
        public IReadOnlyList<string> Avertissements { get; private set; } = Array.Empty<string>();

        public bool Fini => Statut == "termine" || Statut == "arrete" || Statut == "erreur";

        /// <summary>Lit le JSON avec indulgence : un champ absent ou d'un autre
        /// type est vide ; un texte qui n'est pas du JSON donne null.</summary>
        public static EtatOscStudio Interpreter(string json) {
            try {
                using var doc = JsonDocument.Parse(json ?? "");
                var racine = doc.RootElement;
                if (racine.ValueKind != JsonValueKind.Object) { return null; }

                string Texte(string cle) => racine.TryGetProperty(cle, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
                int pourcent = racine.TryGetProperty("pourcent", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out int n) ? n : 0;

                return new EtatOscStudio {
                    Id = Texte("id"), Statut = Texte("statut"), Etape = Texte("etape"),
                    Pourcent = Math.Clamp(pourcent, 0, 100),
                    Travail = Texte("travail"), Image = Texte("image"), Lineaire = Texte("lineaire"),
                    Code = Texte("code"), Erreur = Texte("erreur"),
                    Avertissements = racine.TryGetProperty("avertissements", out var a) && a.ValueKind == JsonValueKind.Array
                        ? a.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()).ToList()
                        : new List<string>()
                };
            } catch (JsonException) {
                return null;
            }
        }
    }
}
