using System.Collections.Generic;

namespace ModeDebutant {

    public static partial class Anglais {
        private static void AjouterNuit() {
            Ajouter(new Dictionary<string, string> {
                ["Mode Débutant : attend que le ciel revienne avant de reprendre les photos"] = "Beginner Mode: waits for the sky to come back before resuming the photos",
                ["Pause si les étoiles disparaissent"] = "Pause if the stars disappear",
                ["Arrêter quand la cible sort de ma fenêtre de ciel"] = "Stop when the target leaves my sky window",
                ["Attendre au plus (minutes)"] = "Wait at most (minutes)",
                ["La photo en cours se termine, puis fin normale (darks, parking). Sans effet si votre fenêtre de ciel n’est pas activée."] = "The current photo finishes, then the normal ending (darks, parking). No effect if your sky window is not turned on.",
                ["Mettre en pause si les étoiles disparaissent"] = "Pause if the stars disappear",
                ["Nuages ou buée : après 3 photos presque vides, la série attend et refait un essai toutes les 2 minutes. Décoché : vous êtes seulement prévenu."] = "Clouds or dew: after 3 almost empty photos, the series waits and tries again every 2 minutes. Unticked: you only get an alert.",
                ["La série s'arrêtera toute seule à ce moment-là"] = "The series will stop on its own at that point",
                ["Les photos suivantes seraient perdues"] = "The photos after that would be wasted",
                ["Arrêt à la sortie de votre fenêtre de ciel · "] = "Stops when leaving your sky window · ",
                ["Pause si les étoiles disparaissent · "] = "Pauses if the stars disappear · ",
                [" min : la série a repris ("] = " min: the series has resumed (",
                [" min d'attente"] = " min of waiting",
                [" min)."] = " min).",
                [" photos de suite presque sans étoiles : "] = " photos in a row with almost no stars: ",
                [", hauteur "] = ", altitude ",
                [". La série continue."] = ". The series carries on.",
                ["La série attend et reprendra seule (au plus "] = "The series is waiting and will resume on its own (at most ",
                ["La série continue."] = "The series carries on.",
                ["Plus d'etoiles"] = "No more stars",
                ["Serie en pause"] = "Series paused",
                ["la cible sort de votre fenêtre de ciel (direction "] = "the target is leaving your sky window (direction ",
                ["les étoiles ne sont pas revenues après "] = "the stars did not come back after ",
                ["les étoiles ont baissé peu à peu puis disparu : sans doute de la buée sur l'objectif"] = "the stars faded little by little then disappeared: probably dew on the lens",
                ["les étoiles ont disparu d'un coup : sans doute des nuages"] = "the stars disappeared all at once: probably clouds",
                ["⏸ Série en pause : "] = "⏸ Series paused: ",
                ["✅ Les étoiles sont revenues après "] = "✅ The stars are back after ",
                ["🌙 Dernière photo : "] = "🌙 Last photo: ",
                ["❌ La monture n'a pas accepté l'ordre d'arrêt. Si elle bouge encore, coupez son alimentation."] = "❌ The mount did not accept the stop command. If it is still moving, switch off its power.",

                // Une série qui ne montre rien du tout
                ["Photos noires"] = "Black photos",
                [" photos prises : "] = " photos taken: ",
                ["aucune étoile depuis le début de la série. Le capuchon est-il retiré ? Y a-t-il des nuages ? La mise au point est-elle faite ?"] =
                    "no stars since the start of the series. Is the lens cap off? Are there clouds? Has the focusing been done?",

                // Le pointage dit ce qu'il fait (CentrageAssiste.cs)
                ["La monture est parquée."] = "The mount is parked.",
                ["Pointage en cours"] = "Pointing in progress",
                ["Déparquage de la monture"] = "Unparking the mount",
                ["Le télescope se déplace vers la cible"] = "The telescope is moving to the target",
                ["La coupole se place devant le télescope"] = "The dome is moving in front of the telescope",
                ["Photo du ciel pour vérifier (essai "] = "Photo of the sky to check (try ",
                [", pose de "] = ", exposure ",
                ["Ciel non reconnu : nouvel essai dans "] = "Sky not recognised: trying again in ",
                ["Ciel non reconnu (nuages ?) : nouvel essai à "] = "Sky not recognised (clouds?): trying again at ",
                ["Ciel reconnu : la cible est à "] = "Sky recognised: the target is off by ",
                [", correction puis nouvelle photo"] = ", correcting, then another photo",
                ["Ciel non reconnu : nouvel essai"] = "Sky not recognised: trying again",
                ["Photo ratée : nouvel essai"] = "Photo failed: trying again",
                ["Photo du ciel…"] = "Taking a photo of the sky…",
                ["Lecture des étoiles…"] = "Reading the stars…",
                ["On laisse la monture se stabiliser…"] = "Letting the mount settle…",
                ["On attend que la monture s'arrête…"] = "Waiting for the mount to stop…",
                ["On attend la coupole…"] = "Waiting for the dome…",
                ["La monture va au point de départ…"] = "The mount is moving to its starting point…",
                ["Point de mesure 1 sur 3…"] = "Measurement point 1 of 3…",
                ["Point de mesure 2 sur 3…"] = "Measurement point 2 of 3…",
                ["Point de mesure 3 sur 3…"] = "Measurement point 3 of 3…",
                ["Calcul de l'erreur…"] = "Working out the error…",
                [", correction n° "] = ", correction no. ",
                [" puis nouvelle photo"] = ", then another photo",
                ["⚠ La monture n'est toujours pas arrivée. Regardez-la : si elle est immobile ou coincée, arrêtez, puis relancez."] =
                    "⚠ The mount still hasn't arrived. Go and look at it: if it is stuck or not moving, stop, then start again.",
                ["Ciel reconnu : la cible est au centre"] = "Sky recognised: the target is centred",
                ["Recherche de la cause"] = "Looking for the cause",
                ["La monture n'est pas allée vers la cible. Vérifiez qu'elle est déparquée, que rien ne la bloque et que son câble est bien branché."] =
                    "The mount did not go to the target. Check that it is unparked, that nothing is blocking it and that its cable is properly plugged in.",
                ["Le ciel est bien reconnu, mais la monture ne tombe jamais juste malgré plusieurs corrections. Vérifiez les freins des deux axes et l'alignement polaire, puis recommencez."] =
                    "The sky is recognised, but the mount keeps missing despite several corrections. Check the clutches on both axes and the polar alignment, then try again.",
                ["La photo de contrôle ne montre presque aucune étoile. Dans l'ordre : le capuchon est-il retiré ? Y a-t-il des nuages ? Les étoiles sont-elles nettes (étape de mise au point) ?"] =
                    "The check photo shows almost no stars. In this order: is the lens cap off? Are there clouds? Are the stars sharp (focusing step)?",
                ["la focale ("] = "the focal length (",
                [" mm) et la taille des pixels ("] = " mm) and the pixel size (",
                ["La photo montre pourtant "] = "Yet the photo shows ",
                [" étoiles. Si ce sont des traits, le suivi est arrêté ; si ce sont de grosses boules, refaites la mise au point. Sinon, vérifiez dans N.I.N.A. "] =
                    " stars. If they are streaks, tracking is off; if they are big blobs, redo the focusing. Otherwise, check in N.I.N.A. ",
                ["Regardez la dernière photo : des traits = le suivi est arrêté ; de grosses boules = mise au point ; un gris uni = nuages, buée ou capuchon. Si tout paraît normal, vérifiez dans N.I.N.A. "] =
                    "Look at the last photo: streaks = tracking is off; big blobs = focusing; plain grey = clouds, dew or lens cap. If everything looks normal, check in N.I.N.A. ",

                // L'heure de fin tient compte de la surveillance
                ["quand la cible sortira de votre fenêtre"] = "when the target leaves your window",
                ["quand la cible passera sous "] = "when the target drops below ",

                // Fin de série sans parcage : la monture ne tourne pas toute la nuit
                ["Suivi de la monture coupé à la fin · "] = "Mount tracking stopped at the end · ",

                // Vérifications de la monture (AlignementTestCharge.cs, AlignementVerification.cs)
                ["Mesure du suivi interrompue : aucun résultat. Relancez-la quand vous voulez."] =
                    "Tracking measurement interrupted: no result. Run it again whenever you like.",
                ["Non mesuré : la liaison avec la monture a décroché. Relancez la vérification."] =
                    "Not measured: the connection to the mount dropped. Run the check again.",
                ["⚠ Un alignement est en cours : il se sert de la monture et de la caméra. Arrêtez-le ou terminez-le d'abord."] =
                    "⚠ An alignment is running: it is using the mount and the camera. Stop it or finish it first.",

                ["Caméra réseau (Alpaca)"] = "Network camera (Alpaca)",
                ["Monture réseau (Alpaca)"] = "Network mount (Alpaca)",

                // Le bouchon oublié avant les darks
                ["⚠ Le bouchon n'est pas en place : la photo d'essai montre de la lumière ou des étoiles. Couvrez bien le télescope, puis relancez. (S'il est vraiment couvert, relancez aussi : les darks partiront.)"] =
                    "⚠ The cap is not on: the test shot shows light or stars. Cover the telescope properly, then start again. (If it really is covered, start again anyway: the darks will run.)",
                ["Un instant : une courte photo d'essai vérifie que le bouchon est bien en place."] =
                    "One moment: a short test shot checks that the cap is on.",
                ["Vérification du bouchon…"] = "Checking the cap…",

                // N.I.N.A. a changé de version, pas le plugin (MessageErreur.cs)
                ["cette édition du plugin n'est pas faite pour votre version de N.I.N.A. Mettez le plugin à jour (onglet Plugins), puis relancez N.I.N.A."] =
                    "this edition of the plugin was not made for your version of N.I.N.A. Update the plugin (Plugins tab), then restart N.I.N.A.",

                // Flats : la caméra ne répond pas aux essais (SequenceurFlats.cs)
                ["⚠ La caméra n'a pas réussi à prendre de flat"] = "⚠ The camera could not take any flat",
                ["Aucune image d'essai n'est arrivée. Vérifiez le câble et l'alimentation de la caméra, puis relancez. "] =
                    "No test image came through. Check the camera's cable and power supply, then start again. ",

                // Le traitement des photos (Traitement/*.cs)
                ["On prépare le travail…"] = "Getting things ready…",
                ["On arrête…"] = "Stopping…",
                [" · depuis "] = " · for ",
                ["La fabrication de votre photo commencera toute seule, dès que le matériel aura fini."] =
                    "Your picture will start being made on its own, as soon as the equipment has finished.",
                ["Une série de photos a commencé : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle sera finie."] =
                    "A photo run has started: processing stopped to leave it the computer. Start it again when the run is over.",
                ["La caméra est au travail : le traitement s'est arrêté pour lui laisser l'ordinateur. Relancez-le quand elle aura fini."] =
                    "The camera is busy: processing stopped to leave it the computer. Start it again when the camera has finished.",
                ["OSC Studio va s'ouvrir dans sa propre fenêtre. La toute première fois, il installe ses outils : cela demande Internet et un peu de patience."] =
                    "OSC Studio will open in its own window. The very first time, it installs its tools: this needs Internet and a little patience.",
                ["Où est Siril ? Choisissez siril.exe"] = "Where is Siril? Choose siril.exe",
                ["Ce n'est pas Siril : il manque le programme « siril-cli.exe » à côté. Il se trouve d'habitude dans le dossier « bin » de Siril."] =
                    "This is not Siril: the program “siril-cli.exe” is missing next to it. It is usually in Siril's “bin” folder.",
                ["Il manque un logiciel gratuit, Siril : c'est lui qui assemble les photos. Installez-le depuis siril.org, puis revenez cliquer ici."] =
                    "A free program is missing, Siril: it is the one that combines the photos. Install it from siril.org, then come back and click here.",
                ["Votre Siril est trop ancien (version "] = "Your Siril is too old (version ",
                ["). Installez la version 1.4 ou plus récente depuis siril.org, puis revenez cliquer ici."] =
                    "). Install version 1.4 or newer from siril.org, then come back and click here.",
                ["Le traitement n'a pas pu démarrer."] = "Processing could not start.",
                ["Siril se prépare… La toute première fois, il installe ses outils : cela demande Internet et quelques minutes."] =
                    "Siril is getting ready… The very first time, it installs its tools: this needs Internet and a few minutes.",
                ["Votre photo est prête !"] = "Your picture is ready!",
                ["Traitement arrêté. Vos photos sont intactes : vous pourrez le relancer quand vous voudrez."] =
                    "Processing stopped. Your photos are untouched: you can start it again whenever you like.",
                ["Siril s'est arrêté avant de commencer. S'il vient d'être installé, vérifiez qu'Internet fonctionne, puis réessayez."] =
                    "Siril stopped before it began. If it has just been installed, check that Internet works, then try again.",
                ["Siril s'est arrêté en plein travail. Vos photos sont intactes : vous pouvez réessayer."] =
                    "Siril stopped halfway through. Your photos are untouched: you can try again.",
                ["Siril ne répond plus. Réessayez ; si cela continue, redémarrez l'ordinateur."] =
                    "Siril is no longer responding. Try again; if it keeps happening, restart the computer.",
                ["Siril n'a pas réussi à assembler ces photos. Le plus souvent, on y voit trop peu d'étoiles : nuages, buée ou mise au point."] =
                    "Siril could not combine these photos. Most of the time, too few stars are visible in them: clouds, dew or focus.",
                ["Aucune photo du ciel trouvée dans "] = "No photo of the sky found in ",
                [". Elles doivent être rangées dans un dossier nommé « LIGHT »."] = ". They must be stored in a folder named “LIGHT”.",
                ["Dans N.I.N.A. : Options → Acquisition, le modèle de nom de fichier doit contenir $$IMAGETYPE$$\\ (N.I.N.A. crée alors les dossiers LIGHT et DARK tout seul)."] =
                    "In N.I.N.A.: Options → Imaging, the file name pattern must contain $$IMAGETYPE$$\\ (N.I.N.A. then creates the LIGHT and DARK folders on its own).",
            });
        }
    }
}
