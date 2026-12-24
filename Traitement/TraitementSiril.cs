using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Traitement {

    /// <summary>
    /// Le logiciel gratuit Siril fait les calculs, notre script OSC_Studio.py
    /// lui dit quoi faire, et la personne ne voit ni l'un ni l'autre.
    ///
    ///   plugin ──► siril-cli.exe (Siril sans fenêtre) ──► OSC_Studio.py
    ///      ▲                                                   │
    ///      └───────────── etat.json (voir EchangeOscStudio) ◄──┘
    ///
    /// On ne croit QUE etat.json : Siril ne dit pas si un script a réussi.
    /// </summary>
    public sealed class TraitementSiril : ITraitement {

        private readonly Func<string> cheminChoisi;
        private readonly string racine;
        private SirilTrouve siril;

        /// <param name="cheminChoisi">Le chemin de Siril montré par la personne ("" = chercher).</param>
        /// <param name="racine">Notre dossier de service (les tests en donnent un autre).</param>
        public TraitementSiril(Func<string> cheminChoisi, string racine = null) {
            this.cheminChoisi = cheminChoisi;
            this.racine = racine ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModeDebutant");
        }

        /// <summary>Le temps laissé à Siril pour s'arrêter de lui-même avant d'être arrêté net.</summary>
        public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(8);

        private string DossierDemandes => Path.Combine(racine, "Traitement");

        public Disponibilite Verifier() {
            siril = DetectionSiril.Chercher(cheminChoisi());
            if (siril == null) {
                return new Disponibilite { Message = Langue.T("Il manque un logiciel gratuit, Siril : c'est lui qui assemble les photos. Installez-le depuis siril.org, puis revenez cliquer ici.") };
            }
            if (!siril.AssezRecent) {
                return new Disponibilite { Message = Langue.T("Votre Siril est trop ancien (version ") + siril.Version.ToString(2)
                    + Langue.T("). Installez la version 1.4 ou plus récente depuis siril.org, puis revenez cliquer ici.") };
            }
            return new Disponibilite { Disponible = true };
        }

        public async Task<ResultatTraitement> Lancer(DemandeTraitement demande, IProgress<ProgressionTraitement> progression, CancellationToken arret) {
            try {
                if (siril == null || !File.Exists(siril.Chemin)) {
                    var reponse = await Task.Run(Verifier).ConfigureAwait(false);
                    if (!reponse.Disponible) { return new ResultatTraitement { Message = reponse.Message }; }
                }
                return await Task.Run(() => Derouler(demande, progression, arret), CancellationToken.None).ConfigureAwait(false);
            } catch (Exception ex) {
                Logger.Error(ex);
                return new ResultatTraitement { Message = Langue.T("Le traitement n'a pas pu démarrer."), Detail = ex.Message };
            }
        }

        private async Task<ResultatTraitement> Derouler(DemandeTraitement demande, IProgress<ProgressionTraitement> progression, CancellationToken arret) {
            NettoyerDemandesInterrompues();
            if (!Directory.Exists(demande.DossierNuit)) {
                return new ResultatTraitement {
                    Message = Langue.T("Le dossier des photos est introuvable. S'il est sur un disque ou un ordinateur séparé, rebranchez-le puis réessayez."),
                    Detail = demande.DossierNuit
                };
            }

            var id = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var echange = new EchangeOscStudio(Path.Combine(DossierDemandes, id));
            echange.Deposer(demande);

            // Le verrou dit « quelqu'un s'en occupe » ; Windows le lâche si N.I.N.A. disparaît
            using var verrou = new FileStream(echange.FichierVerrou, FileMode.Create, FileAccess.Write, FileShare.None);
            using var journal = new Journal(echange.FichierJournal);

            // Aucune option « -d » : Siril retiendrait notre dossier comme SON dossier habituel
            var infos = new ProcessStartInfo(siril.Chemin) { WorkingDirectory = echange.Dossier };
            infos.ArgumentList.Add("-s");                       // ArgumentList : .NET met lui-même les
            infos.ArgumentList.Add(echange.FichierRecette);     // guillemets qu'il faut, où il faut
            infos.Environment[EchangeOscStudio.VariableDemande] = echange.FichierDemande;
            infos.Environment[EchangeOscStudio.VariableLangue] = Langue.EnAnglais ? "en" : "fr";
            DetectionSiril.NettoyerEnvironnement(infos);

            progression?.Report(new ProgressionTraitement {
                Etape = Langue.T("Préparation… La toute première fois, il faut Internet et quelques minutes de plus.")
            });
            Logger.Info("Mode Debutant : traitement " + id + " avec " + siril.Chemin);

            EtatOscStudio etat = null;
            using (var programme = ProcessusSurveille.Demarrer(infos, journal.Ecrire)) {
                var depuisArret = new Stopwatch();
                while (true) {
                    bool fini = programme.Fini;     // AVANT de lire l'état : ainsi la dernière lecture est la bonne
                    var lu = echange.LireEtat();
                    if (lu != null) {
                        etat = lu;
                        progression?.Report(new ProgressionTraitement { Etape = lu.Etape, Pourcent = lu.Pourcent });
                    }
                    if (fini || etat?.Fini == true) { break; }

                    if (arret.IsCancellationRequested) {
                        if (!depuisArret.IsRunning) {
                            File.WriteAllText(echange.FichierArret, "");    // poliment d'abord…
                            depuisArret.Start();
                        } else if (depuisArret.Elapsed > Patience) {
                            break;                                          // …puis Dispose arrête tout net
                        }
                    }
                    await Task.Delay(300, CancellationToken.None).ConfigureAwait(false);
                }
                // La réponse est là : on laisse à Siril le temps de se fermer proprement
                for (int i = 0; i < 50 && etat?.Fini == true && !programme.Fini; i++) {
                    await Task.Delay(100, CancellationToken.None).ConfigureAwait(false);
                }
            }

            var resultat = Conclure(etat, demande, arret.IsCancellationRequested, journal.DernieresLignes);
            if (!resultat.Reussi) {
                MenageTraitement.Nettoyer(demande.DossierNuit, etat?.Travail);
                Logger.Warning("Mode Debutant : traitement " + id + " : " + resultat.Message + " " + resultat.Detail);
            }
            return resultat;
        }

        /// <summary>Traduit l'état final en une phrase pour la personne.</summary>
        public static ResultatTraitement Conclure(EtatOscStudio etat, DemandeTraitement demande, bool arretDemande, string journal) {
            if (etat?.Statut == "termine" && File.Exists(etat.Image)) {
                return new ResultatTraitement {
                    Reussi = true, Image = etat.Image, ImageLineaire = etat.Lineaire, Avertissements = etat.Avertissements,
                    Message = Langue.T("Votre photo est prête !")
                };
            }
            if (arretDemande || etat?.Statut == "arrete") {
                return new ResultatTraitement { Arrete = true, Message = Langue.T("Traitement arrêté. Vos photos sont intactes : vous pourrez le relancer quand vous voudrez.") };
            }
            if (etat == null) {
                return new ResultatTraitement {
                    Message = Langue.T("Siril s'est arrêté avant de commencer. S'il vient d'être installé, vérifiez qu'Internet fonctionne, puis réessayez."),
                    Detail = journal
                };
            }
            switch (etat.Code) {
                case "place":       // OSC Studio donne lui-même les chiffres
                case "trop_peu":
                case "dossier":
                    return new ResultatTraitement { Message = etat.Erreur };
                case "aucune_photo":
                    return new ResultatTraitement {
                        Message = Langue.T("Aucune photo du ciel trouvée dans ") + demande.DossierNuit + Langue.T(". Elles doivent être rangées dans un dossier nommé « LIGHT »."),
                        Detail = Langue.T("Dans N.I.N.A. : Options → Acquisition, le modèle de nom de fichier doit contenir $$IMAGETYPE$$\\ (N.I.N.A. crée alors les dossiers LIGHT et DARK tout seul).")
                    };
                case "siril":
                    return new ResultatTraitement { Message = Langue.T("Siril ne répond plus. Réessayez ; si cela continue, redémarrez l'ordinateur."), Detail = etat.Erreur };
                case "traitement":
                    return new ResultatTraitement {
                        Message = Langue.T("Siril n'a pas réussi à assembler ces photos. Le plus souvent, on y voit trop peu d'étoiles : nuages, buée ou mise au point."),
                        Detail = etat.Erreur
                    };
                default:
                    return new ResultatTraitement {
                        Message = Langue.T("Siril s'est arrêté en plein travail. Vos photos sont intactes : vous pouvez réessayer."),
                        Detail = etat.Erreur != "" ? etat.Erreur : journal
                    };
            }
        }

        private static readonly TimeSpan DelaiMenage = TimeSpan.FromDays(30);

        /// <summary>
        /// N.I.N.A. fermé en plein traitement : Windows a arrêté Siril, mais les
        /// fichiers provisoires sont restés. On les efface ici, avant le
        /// traitement suivant, avec nos anciennes demandes.
        /// </summary>
        private void NettoyerDemandesInterrompues() {
            if (!Directory.Exists(DossierDemandes)) { return; }
            foreach (var dossier in Directory.GetDirectories(DossierDemandes)) {
                try {
                    var echange = new EchangeOscStudio(dossier);
                    // Verrou tenu = un autre N.I.N.A. s'en sert : cette ligne échoue, on passe au suivant
                    using (new FileStream(echange.FichierVerrou, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None)) { }
                    var etat = echange.LireEtat();
                    // Pas pu effacer (disque débranché, fichier ouvert) : on garde la
                    // demande, seule trace de ces fichiers, et on réessaie plus tard.
                    // Un mois après, on n'insiste plus.
                    if (etat != null && !etat.Fini && !MenageTraitement.Nettoyer(NuitDemandee(echange), etat.Travail)
                        && DateTime.UtcNow - Directory.GetCreationTimeUtc(dossier) < DelaiMenage) { continue; }
                    Directory.Delete(dossier, recursive: true);
                } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) {
                    Logger.Warning("Mode Debutant : ancienne demande gardee (" + dossier + ") : " + ex.Message);
                }
            }
        }

        private static string NuitDemandee(EchangeOscStudio echange) {
            using var doc = JsonDocument.Parse(File.ReadAllText(echange.FichierDemande));
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("dossier", out var d)
                && d.ValueKind == JsonValueKind.String ? d.GetString() : "";
        }

        /// <summary>Ce que Siril raconte : tout dans un fichier, les dernières
        /// lignes en mémoire (pour les montrer si ça tourne mal).</summary>
        private sealed class Journal : IDisposable {
            private readonly object cle = new object();
            private readonly Queue<string> dernieres = new Queue<string>();
            private StreamWriter fichier;

            public Journal(string chemin) { fichier = new StreamWriter(chemin) { AutoFlush = true }; }

            public void Ecrire(string ligne) {
                lock (cle) {
                    dernieres.Enqueue(ligne);
                    if (dernieres.Count > 6) { dernieres.Dequeue(); }
                    try { fichier?.WriteLine(ligne); } catch (IOException ex) {
                        Logger.Warning("Mode Debutant : journal de Siril interrompu : " + ex.Message);
                        fichier = null;     // disque plein : on se passe du journal
                    }
                }
            }

            public string DernieresLignes { get { lock (cle) { return string.Join("\n", dernieres); } } }

            public void Dispose() { lock (cle) { fichier?.Dispose(); fichier = null; } }
        }
    }
}
