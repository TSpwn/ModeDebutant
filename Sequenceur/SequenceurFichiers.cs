using NINA.Core.Utility;
using System;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Les photos prises sont-elles vraiment sur le disque ?
    ///
    /// Le compteur de N.I.N.A. avance dès que la pose est finie, AVANT que le
    /// fichier soit écrit. Disque plein, clé débranchée, dossier réseau
    /// coupé : on pouvait lire « 200 photos dans la boîte, bravo ! » devant un
    /// dossier vide. On compte donc aussi les fichiers réellement écrits
    /// (N.I.N.A. prévient après chacun : voir QuandImageEnregistree).
    /// </summary>
    public partial class SequenceurDockableVM {

        // Autant de fichiers en retard, c'est trop : un ou deux, c'est normal
        // (la photo est encore en train d'être analysée puis écrite)
        private const int RetardAnormal = 3;

        private int fichiersEcrits;            // de la prise en cours (photos, darks ou flats)
        private DateTime dernierFichierLe;
        private bool fichiersSignales;
        private int photosPerdues, darksPerdus; // pris, mais jamais arrivés sur le disque

        // Combien de temps on laisse aux derniers fichiers pour arriver
        private TimeSpan delaiDerniersFichiers = TimeSpan.FromSeconds(20);

        /// <summary>Au départ de chaque prise (photos, darks, flats).</summary>
        private void ReinitialiserFichiers() {
            System.Threading.Interlocked.Exchange(ref fichiersEcrits, 0);
            dernierFichierLe = DateTime.UtcNow;
            fichiersSignales = false;
        }

        private void NoterFichierEcrit() {
            System.Threading.Interlocked.Increment(ref fichiersEcrits);
            dernierFichierLe = DateTime.UtcNow;
        }

        private int FichiersEnRetard => priseEnCours == null ? 0
            : Math.Max(0, priseEnCours.ExposureCount - System.Threading.Volatile.Read(ref fichiersEcrits));

        /// <summary>Appelé toutes les 2 secondes pendant une prise.</summary>
        private void SurveillerFichiers() {
            if (phase != Phase.EnCours || conclusionEnCours) { return; }
            int retard = FichiersEnRetard;
            // Il faut les deux : plusieurs fichiers en retard, ET plus rien
            // d'écrit depuis un bon moment (un disque lent finit par arriver)
            bool anormal = retard >= RetardAnormal
                && (DateTime.UtcNow - dernierFichierLe).TotalSeconds > Math.Max(60, 3 * poseSecondesEnCours);
            if (anormal && !fichiersSignales) {
                fichiersSignales = true;
                AlerteBlocage = Langue.T("❌ Les photos ne s'enregistrent plus : ") + retard + Langue.T(" fichiers manquent. ") + CauseFichiers;
                RaisePropertyChanged(nameof(AlerteBlocage));
                Logger.Warning("ModeDebutant : " + retard + " fichiers en retard, plus rien d'ecrit");
                EnvoyerAlerte(Langue.T("Photos non enregistrees"), AlerteBlocage, true);
            } else if (!anormal && fichiersSignales) {
                fichiersSignales = false;
                if (!blocageSignale && !reposDejaDit) {
                    AlerteBlocage = "";
                    RaisePropertyChanged(nameof(AlerteBlocage));
                }
            }
        }

        private static string CauseFichiers =>
            Langue.T("Vérifiez la place libre sur le disque, puis le dossier des images dans N.I.N.A. (Options > Acquisition) : clé débranchée, dossier réseau coupé ?");

        /// <summary>Laisse aux derniers fichiers le temps d'arriver, puis note ce qui manque.</summary>
        private async Task AttendreLesFichiers() {
            var limite = DateTime.UtcNow + delaiDerniersFichiers;
            while (FichiersEnRetard > 0 && DateTime.UtcNow < limite) { await Task.Delay(100); }
            int perdus = FichiersEnRetard;
            if (perdus > 0) { Logger.Warning("ModeDebutant : " + perdus + " fichier(s) jamais ecrit(s) sur le disque"); }
            if (flatsEnCours) { return; } // les flats ont leur propre contrôle (SequenceurFlats.cs)
            if (darksEnCours) { darksPerdus = perdus; } else { photosPerdues = perdus; }
        }

        private bool FichiersPerdus => photosPerdues + darksPerdus > 0;

        /// <summary>« 12 photos et 3 darks n'ont pas été enregistrés… » (vide = tout est là).</summary>
        private string PhraseFichiersPerdus {
            get {
                if (!FichiersPerdus) { return ""; }
                string quoi = photosPerdues > 0 && darksPerdus > 0 ? photosPerdues + Langue.T(" photo(s) et ") + darksPerdus + Langue.T(" dark(s)")
                    : photosPerdues > 0 ? photosPerdues + Langue.T(" photo(s)")
                    : darksPerdus + Langue.T(" dark(s)");
                return Langue.T("❌ Pris, mais PAS enregistrés sur le disque : ") + quoi + ". " + CauseFichiers;
            }
        }

        /// <summary>
        /// Remplace un bilan trop optimiste. À appeler juste après avoir écrit
        /// un bilan : si tout est sur le disque, on n'y touche pas.
        /// </summary>
        private void CorrigerBilanSiFichiersPerdus(int photos, int darks) {
            if (!FichiersPerdus) { return; }
            TitreBilan = Langue.T("❌ Des photos manquent sur le disque");
            ResumeBilan = PhraseFichiersPerdus + "\n" + Langue.T("Sur le disque : ") + Math.Max(0, photos - photosPerdues) + Langue.T(" photo(s)")
                + (darks > 0 ? " + " + Math.Max(0, darks - darksPerdus) + Langue.T(" dark(s)") : "") + ".";
            CouleurBilan = BrosseRouge;
        }
    }
}
