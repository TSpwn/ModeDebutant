using NINA.Core.Utility;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant.Traitement {

    /// <summary>Ce que le bloc « Obtenir ma photo » a besoin de savoir du séquenceur.</summary>
    public interface IHoteTraitement {
        /// <summary>Le dossier de la nuit, celui qui contient « LIGHT ».</summary>
        string DossierNuit { get; }
        string Cible { get; }
        /// <summary>"" = le matériel est libre. Sinon, pourquoi il faut attendre.</summary>
        string Occupation { get; }
        /// <summary>Réglage : fabriquer la photo tout seul en fin de série.</summary>
        bool TraitementAutomatique { get; set; }
        /// <summary>Réglage : où est Siril, si la personne l'a montré.</summary>
        string CheminSiril { get; set; }
        /// <summary>Petite notification (la personne regarde peut-être ailleurs).</summary>
        void Prevenir(string message, bool reussi);
    }

    /// <summary>
    /// Le « cerveau » du bloc « Obtenir ma photo » (BlocPhoto.xaml), le même
    /// dans le panneau Séquenceur et dans « Ma soirée ».
    ///
    /// Sa règle : la caméra passe TOUJOURS avant. Pas de traitement pendant une
    /// série, des darks ou une pose ; et si une série démarre pendant un
    /// traitement, c'est le traitement qui s'arrête.
    /// </summary>
    public sealed class TraitementNuit : BaseINPC {

        private const int PhotosMinimum = 3;    // en dessous, il n'y a rien à additionner

        private readonly IHoteTraitement hote;
        private readonly ITraitement traitement;
        private readonly Stopwatch chrono = new Stopwatch();
        private CancellationTokenSource arret;
        private string raisonArret = "";
        private bool attendLeMateriel;          // mode automatique : série finie, on guette le bon moment

        public TraitementNuit(IHoteTraitement hote, ITraitement traitement) {
            this.hote = hote;
            this.traitement = traitement;
            ObtenirCommand = new CommandeAsync(Obtenir);
            AnnulerCommand = new CommandeSimple(() => Arreter(""));
            OuvrirImageCommand = new CommandeSimple(() => Ouvrir(CheminImage));
            OuvrirDossierCommand = new CommandeSimple(OuvrirDossier);
            SiteSirilCommand = new CommandeSimple(() => Ouvrir("https://siril.org"));
            MontrerSirilCommand = new CommandeAsync(MontrerSiril);
        }

        public ICommand ObtenirCommand { get; }
        public ICommand AnnulerCommand { get; }
        public ICommand OuvrirImageCommand { get; }
        public ICommand OuvrirDossierCommand { get; }
        public ICommand SiteSirilCommand { get; }
        public ICommand MontrerSirilCommand { get; }

        // ---- Ce que l'écran montre ----

        public bool EnCours { get; private set; }
        public string Etape { get; private set; } = "";
        public int Pourcent { get; private set; }
        /// <summary>« 42 % · 3 min »</summary>
        public string Avancement { get; private set; } = "";
        public string Message { get; private set; } = "";
        /// <summary>La couleur du message : « Ok », « Attention » ou « Neutre » (voir Theme/Ton.cs).</summary>
        public string Ton { get; private set; } = "Neutre";
        public string Detail { get; private set; } = "";
        public string CheminImage { get; private set; } = "";
        public ImageSource Image { get; private set; }
        /// <summary>Siril absent ou trop ancien : on montre comment l'obtenir.</summary>
        public bool SirilManque { get; private set; }

        public bool ImagePrete => CheminImage != "" && !EnCours;
        public bool PeutObtenir => CheminImage == "" && !EnCours;

        public bool Automatique {
            get => hote.TraitementAutomatique;
            set { hote.TraitementAutomatique = value; Rafraichir(); }
        }

        private void Rafraichir() { RaisePropertyChanged(string.Empty); }

        /// <summary>La langue vient de changer (voir PhrasesGardees.cs). Après un
        /// échec, « Detail » cite le journal de Siril : on ne le retouche pas.</summary>
        public void Retraduire() {
            PhrasesGardees.Retraduire(this, nameof(Ton), nameof(CheminImage), Ton == "Ok" ? "" : nameof(Detail));
            raisonArret = PhrasesGardees.Retraduire(raisonArret);
            Rafraichir();
        }

        // ---- Le travail ----

        private async Task Obtenir() {
            if (EnCours) { return; }
            attendLeMateriel = false;
            SirilManque = false;
            Detail = "";
            Ton = "Neutre";
            Message = hote.Occupation;
            if (Message != "") { Rafraichir(); return; }

            var demande = new DemandeTraitement { DossierNuit = hote.DossierNuit, Cible = hote.Cible };
            using var source = new CancellationTokenSource();
            arret = source;
            raisonArret = "";
            CheminImage = "";
            Image = null;
            Pourcent = 0;
            Etape = Langue.T("On prépare le travail…");
            EnCours = true;
            chrono.Restart();
            MajAvancement();
            Rafraichir();
            try {
                var reponse = await Task.Run(traitement.Verifier);
                if (!reponse.Disponible) {
                    SirilManque = true;
                    Ton = "Attention";
                    Message = reponse.Message;
                    return;
                }
                // Progress : les nouvelles arrivent d'un autre fil, il les ramène sur celui de l'écran
                var progression = new Progress<ProgressionTraitement>(p => {
                    if (!EnCours) { return; }       // une nouvelle arrivée après la fin
                    if (p.Etape != "") { Etape = p.Etape; }
                    if (p.Pourcent >= 0) { Pourcent = p.Pourcent; }
                    MajAvancement();
                    Rafraichir();
                });
                var resultat = await traitement.Lancer(demande, progression, source.Token);

                Message = resultat.Arrete && raisonArret != "" ? raisonArret : resultat.Message;
                Ton = resultat.Reussi ? "Ok" : resultat.Arrete ? "Neutre" : "Attention";
                Detail = resultat.Reussi ? string.Join("\n", resultat.Avertissements) : resultat.Detail;
                if (resultat.Reussi) {
                    Image = await Task.Run(() => ChargerImage(resultat.Image));
                    CheminImage = resultat.Image;
                }
                if (!resultat.Arrete) { hote.Prevenir(Message, resultat.Reussi); }
            } finally {
                arret = null;
                EnCours = false;
                chrono.Stop();
                Rafraichir();
            }
        }

        /// <summary>N.I.N.A. se ferme : on arrête, et on n'attend plus rien.</summary>
        public void Fermer() {
            attendLeMateriel = false;
            Arreter("");
        }

        private void Arreter(string raison) {
            var source = arret;
            if (source == null || source.IsCancellationRequested) { return; }
            raisonArret = raison;
            Etape = Langue.T("On arrête…");
            Rafraichir();
            source.Cancel();
        }

        // ---- Ce que le séquenceur nous dit ----

        /// <summary>Une série (ou des darks) commence : on lui laisse l'ordinateur.</summary>
        public void DebutDeSerie() {
            attendLeMateriel = false;
            Arreter(Langue.T("Une série de photos a commencé : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle sera finie."));
            if (EnCours) { return; }
            // L'écran de fin de la prochaine série ne doit pas montrer la photo d'avant
            CheminImage = ""; Image = null; Message = ""; Detail = ""; SirilManque = false; Ton = "Neutre";
            Rafraichir();
        }

        /// <summary>La série est finie. Si la personne l'a demandé, on enchaîne
        /// tout seul, dès que le matériel est libre (la monture se range peut-être encore).</summary>
        public void FinDeSerie(int photos) {
            attendLeMateriel = Automatique && photos >= PhotosMinimum;
            if (!attendLeMateriel) { return; }
            Ton = "Neutre";
            Message = Langue.T("La fabrication de votre photo commencera toute seule, dès que le matériel aura fini.");
            Rafraichir();
        }

        /// <summary>Appelé toutes les deux secondes par le minuteur d'écran.</summary>
        public void Surveiller() {
            if (EnCours) {
                if (hote.Occupation != "") {
                    Arreter(Langue.T("La caméra est au travail : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle aura fini."));
                }
                MajAvancement();
                RaisePropertyChanged(nameof(Avancement));
            } else if (attendLeMateriel) {
                if (!Automatique) {             // la personne a changé d'avis entre-temps
                    attendLeMateriel = false;
                    Message = "";
                    Rafraichir();
                } else if (hote.Occupation == "") {
                    ObtenirCommand.Execute(null);
                }
            }
        }

        private void MajAvancement() {
            int minutes = (int)chrono.Elapsed.TotalMinutes;
            Avancement = Pourcent + " %" + (minutes > 0 ? " · " + minutes + " min" : "");
        }

        // ---- Les autres boutons ----

        private async Task MontrerSiril() {
            var choix = new Microsoft.Win32.OpenFileDialog {
                Title = Langue.T("Où est Siril ? Choisissez siril.exe"),
                Filter = "Siril|siril*.exe"
            };
            if (choix.ShowDialog() == true) { await ChoisirSiril(choix.FileName); }
        }

        /// <summary>La personne nous a montré Siril : on le retient et on enchaîne.</summary>
        public async Task ChoisirSiril(string chemin) {
            if (DetectionSiril.TrouverProgramme(chemin) == "") {
                Ton = "Attention";
                Message = Langue.T("Ce n'est pas Siril : il manque le programme « siril-cli.exe » à côté. Il se trouve d'habitude dans le dossier « bin » de Siril.");
                Rafraichir();
                return;
            }
            hote.CheminSiril = chemin;
            await Obtenir();
        }

        /// <summary>Le dossier de la nuit, avec la photo déjà sélectionnée.</summary>
        private void OuvrirDossier() {
            if (!File.Exists(CheminImage)) { Ouvrir(Path.GetDirectoryName(CheminImage)); return; }
            // L'Explorateur veut SA façon d'écrire : /select,"chemin" (un nom de fichier Windows ne contient jamais de guillemet)
            using var explorateur = Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + CheminImage.Replace('/', '\\') + "\"") { UseShellExecute = false });
        }

        private static void Ouvrir(string quoi) {
            if (string.IsNullOrEmpty(quoi)) { return; }
            using var programme = Process.Start(new ProcessStartInfo(quoi) { UseShellExecute = true });
        }

        /// <summary>L'image, réduite pour l'écran (l'originale fait 12 millions de
        /// pixels). null si elle est illisible : le bouton « Ouvrir » reste là.</summary>
        private static ImageSource ChargerImage(string chemin) {
            try {
                using var flux = File.OpenRead(chemin);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;   // tout lire maintenant : le fichier reste libre
                image.DecodePixelWidth = 1400;
                image.StreamSource = flux;
                image.EndInit();
                image.Freeze();                                 // « gelée », elle peut passer sur le fil de l'écran
                return image;
            } catch (Exception ex) {
                Logger.Warning("Mode Debutant : image obtenue illisible (" + chemin + ") : " + ex.Message);
                return null;
            }
        }
    }
}
