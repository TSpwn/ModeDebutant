using System.Collections.Generic;

namespace ModeDebutant {

    /// <summary>Les textes de « Obtenir ma photo » (dossier Traitement\).</summary>
    public static partial class Anglais {
        private static void AjouterTraitement() {
            Ajouter(new Dictionary<string, string> {
                ["). Installez la version 1.4 ou plus récente depuis siril.org, puis revenez cliquer ici."] =
                    "). Install version 1.4 or newer from siril.org, then come back and click here.",
                [". Elles doivent être rangées dans un dossier nommé « LIGHT »."] =
                    ". They must be stored in a folder named “LIGHT”.",
                ["Aucune photo du ciel trouvée dans "] =
                    "No sky photos found in ",
                ["Ce n'est pas Siril : il manque le programme « siril-cli.exe » à côté. Il se trouve d'habitude dans le dossier « bin » de Siril."] =
                    "This is not Siril: the program “siril-cli.exe” is missing next to it. It is usually in Siril's “bin” folder.",
                ["Dans N.I.N.A. : Options → Acquisition, le modèle de nom de fichier doit contenir $$IMAGETYPE$$\\ (N.I.N.A. crée alors les dossiers LIGHT et DARK tout seul)."] =
                    "In N.I.N.A.: Options → Imaging, the file name pattern must contain $$IMAGETYPE$$\\ (N.I.N.A. then creates the LIGHT and DARK folders by itself).",
                ["Il manque un logiciel gratuit, Siril : c'est lui qui assemble les photos. Installez-le depuis siril.org, puis revenez cliquer ici."] =
                    "A free program is missing, Siril: it is the one that combines the photos. Install it from siril.org, then come back and click here.",
                ["La caméra est au travail : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle aura fini."] =
                    "The camera is working: processing stopped to leave it the computer. Start it again when the camera is done.",
                ["La caméra ou la monture travaille encore : réessayez quand elle aura fini."] =
                    "The camera or the mount is still working: try again when it is done.",
                ["La fabrication de votre photo commencera toute seule, dès que le matériel aura fini."] =
                    "Your picture will start being made by itself, as soon as the equipment is done.",
                ["La série n'est pas tout à fait finie : faites les dernières photos proposées (ou passez-les), puis revenez ici."] =
                    "The series is not quite finished: take the last photos suggested (or skip them), then come back here.",
                ["Le dossier des photos est introuvable. S'il est sur un disque ou un ordinateur séparé, rebranchez-le puis réessayez."] =
                    "The photo folder cannot be found. If it is on a separate drive or computer, reconnect it and try again.",
                ["Le traitement n'a pas pu démarrer."] =
                    "Processing could not start.",
                ["On arrête…"] =
                    "Stopping…",
                ["On prépare le travail…"] =
                    "Getting ready…",
                ["Où est Siril ? Choisissez siril.exe"] =
                    "Where is Siril? Choose siril.exe",
                ["Siril n'a pas réussi à assembler ces photos. Le plus souvent, on y voit trop peu d'étoiles : nuages, buée ou mise au point."] =
                    "Siril could not combine these photos. Most often, too few stars are visible: clouds, dew or focus.",
                ["Siril ne répond plus. Réessayez ; si cela continue, redémarrez l'ordinateur."] =
                    "Siril is not responding. Try again; if it keeps happening, restart the computer.",
                ["Siril s'est arrêté avant de commencer. S'il vient d'être installé, vérifiez qu'Internet fonctionne, puis réessayez."] =
                    "Siril stopped before starting. If it was just installed, check that the Internet works, then try again.",
                ["Siril s'est arrêté en plein travail. Vos photos sont intactes : vous pouvez réessayer."] =
                    "Siril stopped halfway through. Your photos are untouched: you can try again.",
                ["Préparation… La toute première fois, il faut Internet et quelques minutes de plus."] =
                    "Getting ready… The very first time, this needs the Internet and a few more minutes.",
                ["Traitement arrêté. Vos photos sont intactes : vous pourrez le relancer quand vous voudrez."] =
                    "Processing stopped. Your photos are untouched: you can start it again whenever you like.",
                ["Une série de photos a commencé : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle sera finie."] =
                    "A series of photos has started: processing stopped to leave it the computer. Start it again when the series is finished.",
                ["Une série de photos est en cours : votre image se fabriquera après, quand la caméra aura fini."] =
                    "A series of photos is running: your picture will be made afterwards, once the camera is done.",
                ["Votre Siril est trop ancien (version "] =
                    "Your Siril is too old (version ",
                ["Votre photo est prête !"] =
                    "Your picture is ready!",
                ["Aller sur siril.org (gratuit)"] =
                    "Go to siril.org (free)",
                ["Annuler"] =
                    "Cancel",
                ["Avancement de votre photo"] =
                    "Progress of your picture",
                ["Dès que la série est finie et que le matériel est au repos."] =
                    "As soon as the series is finished and the equipment is at rest.",
                ["Je l’ai déjà : montrer où il est"] =
                    "I already have it: show where it is",
                ["La faire toute seule après chaque série"] =
                    "Make it automatically after each series",
                ["Obtenir ma photo"] =
                    "Get my picture",
                ["Ouvrir le dossier"] =
                    "Open the folder",
                ["Toutes vos photos réunies en une seule, bien plus belle. Comptez quelques minutes. Les originaux ne sont jamais modifiés."] =
                    "All your photos combined into one, far more beautiful. Allow a few minutes. The originals are never modified.",
                ["Voir en plein écran"] =
                    "View full screen",
                ["Votre photo de la nuit"] =
                    "Your picture of the night",
                ["Ma photo finie toute seule à la fin"] =
                    "My finished picture, automatically at the end",
                ["Vos photos sont réunies en une belle image dès que la série est finie. Il faut le logiciel gratuit Siril"] =
                    "Your photos are combined into one beautiful picture as soon as the series is finished. Requires the free program Siril",
                ["<h2>🧑‍🍳 Et maintenant : votre photo finie</h2><div class='carte'>"] =
                    "<h2>🧑‍🍳 What's next: your finished picture</h2><div class='carte'>",
                ["<p>Dans N.I.N.A., cliquez sur <b>Obtenir ma photo</b> : toutes vos images sont réunies en une seule, dans le dossier <code>"] =
                    "<p>In N.I.N.A., click <b>Get my picture</b>: all your images are combined into one, in the folder <code>",
            });
        }
    }
}
