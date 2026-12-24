using System.Collections.Generic;

namespace ModeDebutant {

    /// <summary>
    /// Le dictionnaire français → anglais (voir Langue.T). La clé est le texte
    /// français EXACT du code, espaces compris : beaucoup d'entrées sont des
    /// morceaux de phrase. Pour corriger une traduction, changez la valeur.
    /// </summary>
    public static partial class Anglais {
        public static readonly Dictionary<string, string> Mots = new Dictionary<string, string> {
            ["Alignement polaire simplifié"] =
                "Simplified polar alignment",
            ["  —  hémisphère "] =
                "  —  hemisphere: ",
            ["Nord"] =
                "North",
            ["Sud"] =
                "South",
            ["Latitude : positif = Nord. Longitude : positif = Est, négatif = Ouest. Trouvez vos valeurs sur Google Maps (clic droit sur votre maison). Altitude : à ±100 m près, c'est très bien."] =
                "Latitude: positive = North. Longitude: positive = East, negative = West. Find your values on Google Maps (right-click on your house). Altitude: within ±100 m is perfectly fine.",
            ["⚠ Valeurs illisibles. Attendu : des degrés décimaux, ex. 48,8566 et 2,3522 (latitude entre -90 et 90, longitude entre -180 et 180)."] =
                "⚠ Unreadable values. Expected: decimal degrees, e.g. 48.8566 and 2.3522 (latitude between -90 and 90, longitude between -180 and 180).",
            ["✅ Position enregistrée dans le profil N.I.N.A."] =
                "✅ Location saved in the N.I.N.A. profile",
            ["🌍 Recherche de votre position par Internet…"] =
                "🌍 Looking up your location over the Internet…",
            ["réponse sans coordonnées"] =
                "response without coordinates",
            ["✅ Position réglée"] =
                "✅ Location set",
            [" près de "] =
                " near ",
            [", altitude "] =
                ", altitude ",
            [" (précision : la ville — suffisant pour l'alignement)."] =
                " (accuracy: city level — good enough for alignment).",
            ["⚠ Localisation impossible (pas d'Internet ? service indisponible ?). Utilisez « Modifier à la main »."] =
                "⚠ Could not locate you (no Internet? service unavailable?). Use “Edit manually”.",
            ["Focale "] =
                "Focal length ",
            [" mm"] =
                " mm",
            ["  ·  Diamètre "] =
                "  ·  Diameter ",
            ["  ·  pixels "] =
                "  ·  pixels ",
            ["Focale non renseignée"] =
                "Focal length not set",
            ["″ par pixel"] =
                "″ per pixel",
            ["  ·  champ "] =
                "  ·  field ",
            ["  ·  connectez la caméra pour voir votre champ"] =
                "  ·  connect the camera to see your field of view",
            ["Ouverture : tapez au choix le rapport f/ de votre objectif (ex : 2,8) OU le diamètre en mm de votre tube (ex : 72 — souvent gravé « 72/400 »). La taille de pixel est dans la fiche technique de la caméra (souvent remplie automatiquement à la connexion)."] =
                "Aperture: type either the f/ ratio of your lens (e.g. 2.8) OR the diameter in mm of your scope (e.g. 72 — often engraved “72/400”). The pixel size is in the camera's spec sheet (often filled in automatically on connection).",
            ["⚠ Aucune valeur lisible. Attendu : des nombres — focale 400, ouverture 2,8 (rapport f/) ou 72 (mm), pixels 3,76."] =
                "⚠ No readable value. Expected: numbers — focal length 400, aperture 2.8 (f/ ratio) or 72 (mm), pixels 3.76.",
            ["✅ Matériel enregistré dans le profil N.I.N.A. (le cadrage et les suggestions du séquenceur en profitent)."] =
                "✅ Equipment saved in the N.I.N.A. profile (framing and the sequencer's suggestions benefit from it).",
            ["Mode Débutant : la monture n'a pas pu être déparquée. Essayez depuis l'onglet Équipement > Monture, bouton « Unpark »."] =
                "Beginner Mode: the mount could not be unparked. Try from the Equipment > Mount tab, “Unpark” button.",
            ["○ non connectée — onglet Équipement > Monture"] =
                "○ not connected — Equipment > Mount tab",
            ["Az "] =
                "Az ",
            ["°  ·  Haut "] =
                "°  ·  Alt ",
            ["⏸ PARQUÉE (position repos) — elle sera déparquée toute seule au démarrage de l'alignement"] =
                "⏸ PARKED (rest position) — it will be unparked automatically when the alignment starts",
            ["🟢 EN MOUVEMENT — laissez-la finir"] =
                "🟢 MOVING — let it finish",
            ["✓ immobile, suivi actif (elle compense la Terre, c'est normal)"] =
                "✓ still, tracking on (it compensates for the Earth, that's normal)",
            ["■ immobile, suivi coupé"] =
                "■ still, tracking off",
            ["⚠ La caméra n'est pas connectée. Allez dans l'onglet Équipement > Caméra, connectez-la, puis revenez."] =
                "⚠ The camera is not connected. Go to the Equipment > Camera tab, connect it, then come back.",
            ["Première photo en cours…"] =
                "First photo in progress…",
            ["⚠ Le réglage s'est interrompu : "] =
                "⚠ The adjustment was interrupted: ",
            ["Aucune étoile détectée : visez une étoile bien visible, ou allongez un peu la pose."] =
                "No star detected: aim at a clearly visible star, or lengthen the exposure a little.",
            ["Tournez LÉGÈREMENT la molette de mise au point, puis attendez la photo suivante."] =
                "Turn the focus ring SLIGHTLY, then wait for the next photo.",
            ["Ça s'améliore — continuez DANS LE MÊME SENS, par petites touches."] =
                "It's improving — keep going IN THE SAME DIRECTION, in small steps.",
            ["Ça se dégrade — tournez dans L'AUTRE SENS."] =
                "It's getting worse — turn THE OTHER WAY.",
            ["Stable et proche de votre record : c'est très bon, vous pouvez arrêter là !"] =
                "Stable and close to your best: that's very good, you can stop there!",
            ["Stable. Tournez un peu la molette pour chercher mieux."] =
                "Stable. Turn the ring a little to look for better.",
            [" étoiles"] =
                " stars",
            [" étoile"] =
                " star",
            ["   ·   record de la session : "] =
                "   ·   session best: ",
            [" (petit = net)"] =
                " (small = sharp)",
            ["Dernières photos : "] =
                "Latest photos: ",
            ["   ·   Netteté (HFR) : "] =
                "   ·   Sharpness (HFR): ",
            ["⚠ Aucune étoile détectée — mise au point ? nuages ?"] =
                "⚠ No star detected — focus? clouds?",
            ["⚠ L'astrométrie échoue en boucle ("] =
                "⚠ Plate solving keeps failing (",
            [" essais de suite). TPPA continue d'essayer sans le dire. Causes les plus "] =
                " attempts in a row). TPPA keeps trying without saying so. Most ",
            ["fréquentes, dans l'ordre : mise au point à refaire, objectif encore bouché, "] =
                "common causes, in order: focus needs redoing, lens cap still on, ",
            ["nuages ou buée, pose trop courte. Cliquez sur Annuler, vérifiez avec le "] =
                "clouds or dew, exposure too short. Click Cancel, check with the ",
            ["réglage de la mise au point, puis relancez."] =
                "focus adjustment, then start again.",
            ["⚠ TPPA ne répond pas. Regardez les messages d'erreur en bas de l'écran N.I.N.A. (matériel déconnecté ? plugin TPPA absent ?), puis cliquez sur Annuler pour réessayer."] =
                "⚠ TPPA is not responding. Look at the error messages at the bottom of the N.I.N.A. screen (equipment disconnected? TPPA plugin missing?), then click Cancel to try again.",
            ["⚠ TPPA ne donne plus de nouvelles depuis plus de 2 minutes : il s'est probablement arrêté (fenêtre TPPA fermée ? erreur affichée en bas de N.I.N.A. ?). Cliquez sur Annuler, puis relancez l'alignement."] =
                "⚠ No news from TPPA for more than 2 minutes: it has probably stopped (TPPA window closed? error shown at the bottom of N.I.N.A.?). Click Cancel, then restart the alignment.",
            ["■  TERMINER"] =
                "■  FINISH",
            ["✅ TPPA a confirmé l'alignement et s'est arrêté. Ne touchez plus aux vis — cliquez sur TERMINER."] =
                "✅ TPPA confirmed the alignment and stopped. Don't touch the screws any more — click FINISH.",
            ["✓  TERMINER — ALIGNEMENT RÉUSSI"] =
                "✓  FINISH — ALIGNMENT SUCCESS",
            ["⚠ TPPA ne donne plus de nouvelles depuis "] =
                "⚠ No news from TPPA for ",
            [" s : il s'est arrêté (fenêtre TPPA fermée ? erreur en bas de N.I.N.A. ?). "] =
                " s: it has stopped (TPPA window closed? error at the bottom of N.I.N.A.?). ",
            ["Les chiffres ci-dessus ne bougent plus. Cliquez sur TERMINER, puis relancez l'alignement."] =
                "The figures above are no longer changing. Click FINISH, then restart the alignment.",
            ["⏳ Pas de nouvelle mesure depuis "] =
                "⏳ No new measurement for ",
            [" s — attendez le prochain chiffre avant de retoucher les vis."] =
                " s — wait for the next figure before touching the screws again.",
            ["Mesure reçue il y a "] =
                "Measurement age: ",
            ["Parfait"] =
                "Perfect",
            ["Objectif atteint"] =
                "Goal reached",
            ["Presque"] =
                "Almost",
            ["Un peu"] =
                "A little",
            ["Beaucoup"] =
                "A lot",
            ["Énormément"] =
                "A huge amount",
            ["objectif atteint"] =
                "goal reached",
            ["C'est bon !"] =
                "All good!",
            ["Tournez vers la GAUCHE"] =
                "Turn to the LEFT",
            ["Tournez vers la DROITE"] =
                "Turn to the RIGHT",
            ["Faites DESCENDRE l'axe"] =
                "LOWER the axis",
            ["Faites MONTER l'axe"] =
                "RAISE the axis",
            ["invisible — c'est déjà bon"] =
                "invisible — already good",
            ["sans conséquence — vous pouvez arrêter"] =
                "no consequence — you can stop",
            ["léger filé, encore acceptable"] =
                "slight trailing, still acceptable",
            ["filé visible, continuez à régler"] =
                "visible trailing, keep adjusting",
            [" pixels"] =
                " pixels",
            [" pixel"] =
                " pixel",
            [" de filé sur une pose de "] =
                " of trailing on an exposure of ",
            ["→ Avec votre matériel, "] =
                "→ With your equipment, ",
            ["′ d'erreur = "] =
                "′ of error = ",
            ["invisible ✔"] =
                "invisible ✔",
            ["léger filé."] =
                "slight trailing.",
            ["filé visible ⚠"] =
                "visible trailing ⚠",
            [" Pour qu'il disparaisse, visez "] =
                " To make it disappear, aim for ",
            ["′ ou moins (ou des poses plus courtes)."] =
                "′ or less (or shorter exposures).",
            ["⚠ Un test de la monture est en cours. Attendez qu'il se termine (ou arrêtez-le dans son onglet) avant de démarrer l'alignement."] =
                "⚠ A mount test is in progress. Wait for it to finish (or stop it in its tab) before starting the alignment.",
            ["⚠ La monture n'est pas connectée. Allez dans l'onglet Équipement > Monture, connectez-la, puis revenez. (Ou décochez « GoTo » si vous tournez la monture à la main.)"] =
                "⚠ The mount is not connected. Go to the Equipment > Mount tab, connect it, then come back. (Or untick “GoTo” if you turn the mount by hand.)",
            ["⚠ La focale de votre instrument n'est pas renseignée. Sans elle, l'astrométrie cherche à la mauvaise échelle et échoue. Remplissez-la dans la carte « 🔭 Votre matériel », juste au-dessus."] =
                "⚠ Your instrument's focal length is not set. Without it, plate solving searches at the wrong scale and fails. Fill it in on the “🔭 Your equipment” card, just above.",
            ["⚠ La taille des pixels de la caméra n'est pas renseignée. Sans elle, l'astrométrie cherche à la mauvaise échelle et échoue. Remplissez-la dans la carte « 🔭 Votre matériel », juste au-dessus."] =
                "⚠ The camera's pixel size is not set. Without it, plate solving searches at the wrong scale and fails. Fill it in on the “🔭 Your equipment” card, just above.",
            ["⏳ La monture était parquée : déparquage en cours…"] =
                "⏳ The mount was parked: unparking…",
            ["⚠ La monture est parquée (position repos) et n'a pas pu être déparquée automatiquement. Déparquez-la : onglet Équipement > Monture, bouton « Unpark », puis revenez cliquer sur Démarrer."] =
                "⚠ The mount is parked (rest position) and could not be unparked automatically. Unpark it: Equipment > Mount tab, “Unpark” button, then come back and click Start.",
            ["⚠ Impossible de lancer TPPA : "] =
                "⚠ Could not start TPPA: ",
            ["⚠ Impossible de prévenir TPPA : "] =
                "⚠ Could not notify TPPA: ",
            ["fin de l'alignement"] =
                "end of alignment",
            ["✔ Suivi sidéral remis en marche (TPPA l'avait coupé, "] =
                "✔ Sidereal tracking turned back on (TPPA had switched it off, ",
            ["⚠ Impossible de remettre le suivi : "] =
                "⚠ Could not turn tracking back on: ",
            [" — faites-le à la main : Équipement > Monture > Sidereal."] =
                " — do it by hand: Equipment > Mount > Sidereal.",
            ["⚠ La monture n'est pas connectée. Onglet Équipement > Monture, puis revenez."] =
                "⚠ The mount is not connected. Equipment > Mount tab, then come back.",
            ["Démarrage…"] =
                "Starting…",
            ["✅ LE SUIVI FONCTIONNE"] =
                "✅ TRACKING WORKS",
            ["Dérive de "] =
                "Drift of ",
            ["″/s : la monture tient sa position, elle accompagne bien le ciel."] =
                "″/s: the mount holds its position, it follows the sky properly.",
            ["Vous pouvez lancer votre séance."] =
                "You can start your session.",
            ["⛔ LE SUIVI N'EST PAS ACTIF"] =
                "⛔ TRACKING IS NOT ACTIVE",
            ["″/s, soit la vitesse sidérale : la monture est mécaniquement immobile "] =
                "″/s, i.e. the sidereal rate: the mount is mechanically still ",
            ["pendant que le ciel tourne."] =
                "while the sky turns.",
            ["Vos étoiles seront des traits et le plate solve échouera. "] =
                "Your stars will be streaks and plate solving will fail. ",
            ["Allez dans Équipement > Monture : déparquez-la (Unpark), mettez Tracking sur "] =
                "Go to Equipment > Mount: unpark it (Unpark), set Tracking to ",
            ["Sidereal, cliquez sur « Set tracking rate », puis relancez cette vérification."] =
                "Sidereal, click “Set tracking rate”, then run this check again.",
            ["⚠ SUIVI PARTIEL"] =
                "⚠ PARTIAL TRACKING",
            ["″/s : la monture bouge, mais pas à la bonne vitesse."] =
                "″/s: the mount is moving, but not at the right speed.",
            ["Vérifiez que le mode de suivi est bien « Sidereal » et non lunaire ou solaire."] =
                "Check that the tracking mode is “Sidereal” and not lunar or solar.",
            ["Test non réalisé."] =
                "Test not performed.",
            ["⛔ PROBLÈME CONFIRMÉ"] =
                "⛔ PROBLEM CONFIRMED",
            [" fois sur "] =
                " time(s) out of ",
            [", un axe a continué de bouger APRÈS l'ordre d'arrêt."] =
                ", an axis kept moving AFTER the stop command.",
            ["C'est exactement ce qui fait partir la monture n'importe où en pleine séance : l'ordre d'arrêt "] =
                "This is exactly what sends the mount off anywhere in the middle of a session: the stop command ",
            ["part, la monture l'accepte sans erreur, mais l'axe ne s'immobilise pas. "] =
                "is sent, the mount accepts it without error, but the axis does not come to rest. ",
            ["Pistes, dans l'ordre : tension qui chute quand les moteurs tirent du courant, "] =
                "Leads, in order: voltage dropping when the motors draw current, ",
            ["puis firmware de la monture, puis liaison série."] =
                "then the mount's firmware, then the serial link.",
            ["⛔ La monture n'a pas obéi"] =
                "⛔ The mount did not obey",
            [", rien n'a bougé alors qu'un déplacement était commandé."] =
                ", nothing moved although a move was commanded.",
            ["Regardez d'abord la mécanique : freins (clutches) desserrés, courroie détendue, vis de poulie. "] =
                "Look at the mechanics first: loose clutches, slack belt, pulley screws. ",
            ["Puis l'alimentation."] =
                "Then the power supply.",
            ["⚠ La liaison est instable"] =
                "⚠ The link is unstable",
            [" coupure(s) et "] =
                " dropout(s) and ",
            [" erreur(s) pendant le test."] =
                " error(s) during the test.",
            ["Les axes obéissent, mais la communication décroche. Pistes : câble USB, "] =
                "The axes obey, but communication drops out. Leads: USB cable, ",
            ["Latency Timer du port série, alimentation."] =
                "the serial port's Latency Timer, power supply.",
            ["✅ La monture tient la charge"] =
                "✅ The mount holds up under load",
            [" mesures : les deux axes ont bougé quand il le fallait, "] =
                " measurements: both axes moved when they had to, ",
            ["se sont arrêtés quand il le fallait, sans aucune coupure."] =
                "stopped when they had to, with no dropout at all.",
            ["  Et ce, avec la caméra qui tournait en même temps ("] =
                "  And that with the camera running at the same time (",
            [" photos)."] =
                " photos).",
            ["L'alimentation et la liaison ne sont pas en cause dans ces conditions."] =
                "The power supply and the link are not at fault in these conditions.",
            ["Dérive au repos (référence) : "] =
                "Drift at rest (reference): ",
            ["(test interrompu avant la fin)"] =
                "(test interrupted before the end)",
            ["Journal : "] =
                "Log: ",
            [" (sur le Bureau)"] =
                " (on the Desktop)",
            ["⚠ Le test a échoué : "] =
                "⚠ The test failed: ",
            ["▶  PASSER AU SÉQUENCEUR"] =
                "▶  GO TO THE SEQUENCER",
            ["C'est parti. Ouvrez le panneau « Séquenceur » (Mode Débutant) "] =
                "Off you go. Open the “Sequencer” panel (Beginner Mode) ",
            ["dans l'onglet Imagerie, choisissez votre cible et lancez la série."] =
                "in the Imaging tab, choose your target and start the run.",
            ["Monture…"] =
                "Mount…",
            ["Monture"] =
                "Mount",
            ["Non connectée. Onglet Équipement > Monture."] =
                "Not connected. Equipment > Mount tab.",
            ["Connectée mais PARQUÉE — le suivi ne peut pas s'activer. Cliquez sur Unpark."] =
                "Connected but PARKED — tracking cannot be turned on. Click Unpark.",
            ["Connectée et déparquée."] =
                "Connected and unparked.",
            ["Caméra…"] =
                "Camera…",
            ["Caméra"] =
                "Camera",
            ["Non connectée. Onglet Équipement > Caméra."] =
                "Not connected. Equipment > Camera tab.",
            [" (objectif "] =
                " (setpoint ",
            ["Refroidissement"] =
                "Cooling",
            ["En marche — "] =
                "On — ",
            ["Éteint — "] =
                "Off — ",
            ["Lieu d'observation"] =
                "Observing site",
            ["Latitude et longitude à zéro : la monture pointera n'importe où."] =
                "Latitude and longitude at zero: the mount will slew anywhere.",
            ["Optique"] =
                "Optics",
            ["Focale ou taille de pixel manquante : le plate solve ne peut pas fonctionner."] =
                "Focal length or pixel size missing: plate solving cannot work.",
            [" mm · "] =
                " mm · ",
            ["″/pixel"] =
                "″/pixel",
            ["Introuvable. Options > Plate Solving > chemin de astap.exe."] =
                "Not found. Options > Plate Solving > path to astap.exe.",
            [" trouvé."] =
                " found.",
            ["Espace disque"] =
                "Disk space",
            [" Go libres dans "] =
                " GB free in ",
            ["Mesure du suivi (20 s)…"] =
                "Measuring tracking (20 s)…",
            ["Suivi sidéral"] =
                "Sidereal tracking",
            ["Actif — dérive "] =
                "Active — drift ",
            ["INACTIF — dérive "] =
                "INACTIVE — drift ",
            ["″/s, soit la vitesse du ciel. Vos étoiles seront des traits."] =
                "″/s, i.e. the speed of the sky. Your stars will be streaks.",
            ["Vitesse inhabituelle — "] =
                "Unusual speed — ",
            ["″/s. Mode lunaire ou solaire au lieu de sidéral ?"] =
                "″/s. Lunar or solar mode instead of sidereal?",
            ["Photo d'essai…"] =
                "Test photo…",
            ["Photo d'essai"] =
                "Test photo",
            [" étoiles détectées — la caméra répond et les étoiles sont des points, "] =
                " stars detected — the camera responds and the stars are points, ",
            ["donc le suivi fonctionne réellement."] =
                "so tracking really works.",
            ["Seulement "] =
                "Only ",
            [" étoile(s) détectée(s). Mise au point à revoir, "] =
                " star(s) detected. Focus needs checking, ",
            ["pose trop courte, ou ciel voilé."] =
                "exposure too short, or hazy sky.",
            ["Aucune étoile — normal en plein jour ou objectif bouché. "] =
                "No stars — normal in daylight or with the lens cap on. ",
            ["À refaire sous le ciel pour que ce contrôle ait un sens."] =
                "Redo it under the sky for this check to mean anything.",
            ["HFR "] =
                "HFR ",
            [" (votre meilleur de la séance : "] =
                " (your best of the session: ",
            ["Netteté"] =
                "Sharpness",
            [" — au niveau de votre meilleur"] =
                " — on par with your best",
            [", soit "] =
                ", i.e. ",
            [" % au-dessus"] =
                "% above",
            [". Dérive thermique : prévoyez un refocus."] =
                ". Thermal drift: plan a refocus.",
            [". Refaites la mise au point avant de lancer."] =
                ". Redo the focus before starting.",
            [" — aucune référence : passez par l'onglet « Mise au point » "] =
                " — no reference: go through the “Focus” tab ",
            ["pour trouver le minimum, le plugin s'en souviendra."] =
                "to find the minimum, the plugin will remember it.",
            ["Alignement polaire"] =
                "Polar alignment",
            ["Dernière mesure de la séance : "] =
                "Last measurement of the session: ",
            ["Aucun alignement mesuré depuis le démarrage de N.I.N.A."] =
                "No alignment measured since N.I.N.A. started",
            [" point(s) bloquant(s) — corrigez avant de lancer la séance"] =
                " blocking issue(s) — fix them before starting the session",
            [" point(s) à corriger"] =
                " issue(s) to fix",
            ["⚠ Jouable, avec "] =
                "⚠ Workable, with ",
            [" point(s) d'attention"] =
                " point(s) to watch",
            ["▶  PASSER AU SÉQUENCEUR  ("] =
                "▶  GO TO THE SEQUENCER  (",
            [" point(s) d'attention)"] =
                " point(s) to watch)",
            ["✅ TOUT EST PRÊT — vous pouvez lancer votre séance"] =
                "✅ ALL SET — you can start your session",
            ["Vérification interrompue."] =
                "Check interrupted.",
            ["⚠ La vérification s'est interrompue : "] =
                "⚠ The check was interrupted: ",
            ["Mode Debutant"] =
                "Beginner Mode",
            ["verification du suivi"] =
                "tracking check",
            ["DUR (moteurs + caméra)"] =
                "HARD (motors + camera)",
            ["Test "] =
                "Test ",
            [" — vitesse "] =
                " — speed ",
            [" deg/s, poussees de "] =
                " deg/s, pushes of ",
            [" cycles"] =
                " cycles",
            ["ARRET : monture non connectee"] =
                "STOP: mount not connected",
            ["Camera lancee en boucle (poses de "] =
                "Camera started in loop (exposures of ",
            ["Camera indisponible : test des moteurs seuls"] =
                "Camera unavailable: testing motors only",
            ["Phase 1/3 — mesure au repos ("] =
                "Phase 1/3 — measuring at rest (",
            [" s), ne touchez à rien…"] =
                " s), don't touch anything…",
            ["Derive au repos : "] =
                "Drift at rest: ",
            [" arcsec/s"] =
                " arcsec/s",
            ["cycle "] =
                "cycle ",
            [" aller"] =
                " out",
            [" retour"] =
                " back",
            ["Phase 2/3 — "] =
                "Phase 2/3 — ",
            [" : contrôle de l'arrêt…"] =
                ": checking the stop…",
            [" | parcouru "] =
                " | travelled ",
            [" deg (attendu ~"] =
                " deg (expected ~",
            [" | apres arret "] =
                " | after stop ",
            [" arcsec/s (seuil "] =
                " arcsec/s (threshold ",
            ["  >> N'A PAS BOUGE"] =
                "  >> DID NOT MOVE",
            ["  >> NE S'EST PAS ARRETE"] =
                "  >> DID NOT STOP",
            ["Phase 3/3 — arrêt des axes…"] =
                "Phase 3/3 — stopping the axes…",
            ["Test interrompu"] =
                "Test interrupted",
            ["EXCEPTION : "] =
                "EXCEPTION: ",
            ["Suivi remis dans son etat initial : "] =
                "Tracking restored to its initial state: ",
            ["Impossible de remettre le suivi : "] =
                "Unable to restore tracking: ",
            ["Suivi laisse tel quel : erreur ou coupure de liaison pendant le test"] = "Tracking left as it is: error or lost connection during the test",
            ["Le suivi n'a pas été remis, par prudence : vérifiez la monture, puis cliquez sur « ▶ Remettre le suivi »."] = "Tracking was not switched back on, to be safe: check the mount, then click “▶ Resume tracking”.",
            ["Suivi laisse tel quel : test abandonne, plus aucun ordre a la monture"] =
                "Tracking left as is: test aborted, no further command sent to the mount",
            ["Fin — "] =
                "End — ",
            [" mesures, "] =
                " measurements, ",
            [" sans arret, "] =
                " not stopped, ",
            [" sans mouvement, "] =
                " not moved, ",
            [" coupures, "] =
                " dropouts, ",
            [" photos"] =
                " photos",
            ["Camera arretee sur erreur : "] =
                "Camera stopped on error: ",
            ["Mode Débutant : "] =
                "Beginner Mode: ",
            ["sur le fil d'interface"] =
                "on the UI thread",
            ["hors du fil d'interface, rattache a celui-ci"] =
                "off the UI thread, attached to it",
            ["Séquenceur simplifié"] =
                "Simplified sequencer",
            ["✅ Caméra connectée"] =
                "✅ Camera connected",
            ["❌ Caméra non connectée — onglet Équipement > Caméra"] =
                "❌ Camera not connected — Equipment tab > Camera",
            ["✅ Monture connectée — parquée : elle sera déparquée toute seule au lancement"] =
                "✅ Mount connected — parked: it will be unparked automatically at start",
            ["✅ Monture connectée"] =
                "✅ Mount connected",
            ["⚠ Monture non connectée — pointage, centrage et méridien indisponibles"] =
                "⚠ Mount not connected — slew, centring and meridian unavailable",
            ["✅ Guidage connecté — dithering possible"] =
                "✅ Guiding connected — dithering available",
            ["⚠ Pas de guideur : le dithering sera ignoré — astuce : connectez « Direct Guider » (Équipement > Guideur)"] =
                "⚠ No guider: dithering will be skipped — tip: connect “Direct Guider” (Equipment > Guider)",
            ["· Guidage non connecté (dithering désactivé, rien à faire)"] =
                "· Guiding not connected (dithering disabled, nothing to do)",
            ["❌ Position non réglée (0°, 0°) — carte 📍 du panneau Alignement"] =
                "❌ Location not set (0°, 0°) — 📍 card in the Alignment panel",
            ["✅ Position réglée ("] =
                "✅ Location set (",
            ["✅ Matériel renseigné — champ "] =
                "✅ Equipment filled in — field of view ",
            ["⚠ Focale connue ("] =
                "⚠ Focal length known (",
            [" mm) mais champ incalculable — caméra déconnectée ou taille de pixel absente"] =
                " mm) but field of view can't be computed — camera disconnected or pixel size missing",
            ["⚠ Focale non renseignée — carte 🔭 du panneau Alignement (cadrage aveugle sinon)"] =
                "⚠ Focal length not set — 🔭 card in the Alignment panel (blind framing otherwise)",
            ["⚠ Disque des images presque plein : "] =
                "⚠ Image disk almost full: ",
            [" Go libres"] =
                " GB free",
            [" Go libres pour les images"] =
                " GB free for images",
            ["🚦 Pas encore prêt — réglez les lignes rouges"] =
                "🚦 Not ready yet — fix the red lines",
            ["🚦 Prêt à lancer (avec les remarques ci-dessous)"] =
                "🚦 Ready to start (with the notes below)",
            ["🚦 Tout est prêt — bonne nuit d'étoiles !"] =
                "🚦 All set — enjoy your night under the stars!",
            ["▶  LANCER LA SÉRIE"] =
                "▶  START THE RUN",
            ["▶  LANCER QUAND MÊME"] =
                "▶  START ANYWAY",
            ["\n★ dégagé · ☆ voilé · ☁ nuageux · ☁☁ couvert"] =
                "\n★ clear · ☆ hazy · ☁ cloudy · ☁☁ overcast",
            ["☁ Très nuageux toute la nuit — pas la bonne nuit pour une longue série."] =
                "☁ Very cloudy all night — not the right night for a long run.",
            ["✨ Ciel dégagé toute la nuit — foncez !"] =
                "✨ Clear sky all night — go for it!",
            ["Ciel dégagé de "] =
                "Clear sky from ",
            [" h, nuageux le reste de la nuit."] =
                " h, cloudy the rest of the night.",
            ["Envoi de la notification d'essai…"] =
                "Sending the test notification…",
            ["Essai reussi"] =
                "Test successful",
            ["🎉 Les alertes du Mode Débutant fonctionnent ! Vous recevrez ici les nouvelles de vos séries de photos."] =
                "🎉 Beginner Mode alerts are working! You'll get news of your photo runs here.",
            ["✅ Notification envoyée — elle doit apparaître sur votre téléphone dans les secondes qui viennent."] =
                "✅ Notification sent — it should appear on your phone within a few seconds.",
            ["⚠ Échec de l'envoi. Vérifiez votre connexion Internet et le nom du canal (lettres, chiffres et tirets uniquement)."] =
                "⚠ Sending failed. Check your Internet connection and the channel name (letters, digits and hyphens only).",
            ["Serie lancee"] =
                "Run started",
            [" · 📱 alerte envoyée ✔"] =
                " · 📱 alert sent ✔",
            [" · ⚠ alerte téléphone NON partie (Internet ? canal ?)"] =
                " · ⚠ phone alert NOT sent (Internet? channel?)",
            ["Tapez un nom d'objet : M31, NGC 7000, Orion…"] =
                "Type an object name: M31, NGC 7000, Orion…",
            ["Recherche en cours…"] =
                "Searching…",
            ["Aucun objet trouvé avec ce nom. Essayez « M31 », « NGC 7000 » ou un nom anglais (« Orion Nebula »)."] =
                "No object found with that name. Try “M31”, “NGC 7000” or an English name (“Orion Nebula”).",
            ["Cliquez sur un objet dans la liste, puis sur « Pointer le télescope »."] =
                "Click an object in the list, then “Slew the telescope”.",
            ["  (Votre champ : "] =
                "  (Your field of view: ",
            ["  💡 Connectez la caméra (et renseignez focale + taille de pixel dans les options N.I.N.A.) pour vérifier le cadrage."] =
                "  💡 Connect the camera (and set focal length + pixel size in the N.I.N.A. options) to check the framing.",
            ["⚠ La recherche a échoué : "] =
                "⚠ The search failed: ",
            ["⚠ Réglez d'abord votre position (carte « 📍 Votre position » du panneau Alignement polaire simplifié) : les suggestions dépendent de l'endroit où vous êtes."] =
                "⚠ Set your location first (“📍 Your location” card in the Simplified polar alignment panel): suggestions depend on where you are.",
            ["🌌 Calcul des meilleures cibles pour ce soir, chez vous… (quelques secondes)"] =
                "🌌 Working out the best targets for tonight, from your place… (a few seconds)",
            [" (Lune éclairée à "] =
                " (Moon lit at ",
            ["Rien ne passe assez longtemps dans votre fenêtre de ciel cette nuit"] =
                "Nothing stays long enough in your sky window tonight",
            [". Vérifiez ses réglages (« 🏠 Ma fenêtre de ciel »), ou réessayez à une autre saison : le ciel tourne !"] =
                ". Check its settings (“🏠 My sky window”), or try again in another season: the sky turns!",
            ["Rien d'idéal en ce moment"] =
                "Nothing ideal right now",
            [" : objets trop bas ou trop près de la Lune. Réessayez à une autre heure."] =
                ": objects too low or too close to the Moon. Try again at another time.",
            ["Les "] =
                "The ",
            [" meilleures cibles de ce soir"] =
                " best targets for tonight",
            [", dans votre fenêtre de ciel"] =
                ", in your sky window",
            [". Cliquez-en une, puis « Pointer le télescope »."] =
                ". Click one, then “Slew the telescope”.",
            ["  (Classées aussi selon votre champ : "] =
                "  (Also ranked by your field of view: ",
            ["  💡 Connectez la caméra pour que les suggestions tiennent compte de votre cadrage."] =
                "  💡 Connect the camera so the suggestions take your framing into account.",
            ["⚠ Le calcul a échoué : "] =
                "⚠ The calculation failed: ",
            ["🌟 au mieux "] =
                "🌟 at best ",
            ["° vers "] =
                "° around ",
            ["⚠ déborde de votre cadre — visez le cœur"] =
                "⚠ overflows your frame — aim for the core",
            ["🖼 remplit superbement votre cadre"] =
                "🖼 fills your frame beautifully",
            ["🖼 belle taille dans votre cadre"] =
                "🖼 nice size in your frame",
            ["assez petit dans votre cadre"] =
                "rather small in your frame",
            ["⚠ minuscule pour votre champ (timbre-poste)"] =
                "⚠ tiny for your field of view (postage stamp)",
            ["⏹ Annulation du pointage…"] =
                "⏹ Cancelling the slew…",
            ["⚠ La monture n'est pas connectée. Allez dans l'onglet Équipement > Monture, connectez-la, puis revenez."] =
                "⚠ The mount is not connected. Go to the Equipment tab > Mount, connect it, then come back.",
            [" » est sous l'horizon en ce moment : le télescope ne peut pas le viser. Choisissez un autre objet (ou réessayez plus tard dans la nuit)."] =
                "” is below the horizon right now: the telescope can't aim at it. Choose another object (or try again later in the night).",
            [" » est hors de votre fenêtre de ciel en ce moment (direction "] =
                "” is outside your sky window right now (direction ",
            ["°, hauteur "] =
                "°, altitude ",
            ["°) : le télescope viserait un mur ou un toit. Choisissez une cible marquée 🏠 — ou décochez « Ma fenêtre de ciel » si elle est mal réglée."] =
                "°): the telescope would aim at a wall or a roof. Choose a target marked 🏠 — or untick “My sky window” if it is set wrong.",
            ["🔓 La monture est parquée : déparquage…"] =
                "🔓 The mount is parked: unparking…",
            ["⚠ La monture est parquée et n'a pas voulu se déparquer. Essayez à la main : onglet Équipement > Monture, bouton « Unpark »."] =
                "⚠ The mount is parked and refused to unpark. Try by hand: Equipment tab > Mount, “Unpark” button.",
            ["🔭 Pointage et centrage précis vers « "] =
                "🔭 Slewing and precise centring on “",
            [" »… (photo, reconnaissance du ciel, correction — comptez quelques dizaines de secondes)"] =
                "”… (photo, sky recognition, correction — allow a few tens of seconds)",
            ["🔭 Pointage en cours vers « "] =
                "🔭 Slewing to “",
            [" »… (le télescope se déplace)"] =
                "”… (the telescope is moving)",
            [" » est centré, et c'est VÉRIFIÉ : le ciel a été photographié et reconnu. Vous pouvez lancer la série."] =
                "” is centred, and it's VERIFIED: the sky was photographed and recognised. You can start the run.",
            ["❌ Le centrage a ÉCHOUÉ : le télescope n'est PAS vérifié sur « "] =
                "❌ Centring FAILED: the telescope is NOT verified on “",
            [" ». Causes habituelles : étoiles filées (suivi arrêté), nuages, buée ou mise au point. Le détail est dans le journal de N.I.N.A."] =
                "”. Usual causes: trailing stars (tracking stopped), clouds, dew or focus. Details are in the N.I.N.A. log.",
            ["⚠ Télescope pointé sur « "] =
                "⚠ Telescope slewed to “",
            [" » — mais SANS vérification : la caméra n'est pas connectée, donc aucun contrôle n'a pu être fait. Si la monture se trompe, rien ne le dira. Connectez la caméra et recommencez."] =
                "” — but WITHOUT verification: the camera is not connected, so no check could be done. If the mount is wrong, nothing will tell you. Connect the camera and start again.",
            ["⚠ Le pointage a été refusé par la monture. Vérifiez qu'elle est déparquée et que le suivi est actif."] =
                "⚠ The mount refused the slew. Check that it is unparked and that tracking is on.",
            ["⏹ Pointage annulé : le télescope s'est arrêté là où il était. Rien n'est vérifié — relancez un pointage avant la série."] =
                "⏹ Slew cancelled: the telescope stopped where it was. Nothing is verified — slew again before the run.",
            ["⚠ Le centrage a dépassé 5 minutes et a été interrompu. Causes habituelles : étoiles filées (le suivi ne fonctionne pas), pose de plate-solve trop courte, ou ciel voilé."] =
                "⚠ Centring took more than 5 minutes and was interrupted. Usual causes: trailing stars (tracking isn't working), plate-solve exposure too short, or hazy sky.",
            ["⚠ Le pointage a échoué : "] =
                "⚠ The slew failed: ",
            [" — si c'est la reconnaissance du ciel qui échoue, vérifiez que les étoiles sont des points et non des traits."] =
                " — if it's the sky recognition that fails, check that the stars are dots and not streaks.",
            ["Durée totale : environ "] =
                "Total duration: about ",
            [" (fin vers "] =
                " (ends around ",
            [" min"] =
                " min",
            ["Monture : elle n'est pas connectée — « "] =
                "Mount: it is not connected — “",
            [" » ne sera PAS pointé, les photos se prendront là où regarde le télescope en ce moment."] =
                "” will NOT be slewed to, photos will be taken wherever the telescope is looking right now.",
            ["Météo : "] =
                "Weather: ",
            [" % de nuages prévus vers "] =
                "% clouds forecast around ",
            [" h (fin de série "] =
                " h (end of run ",
            ["Aube : à la fin prévue ("] =
                "Dawn: at the planned end (",
            ["), le ciel sera déjà clair — raccourcissez la série pour finir de nuit."] =
                "), the sky will already be bright — shorten the run to finish in the dark.",
            ["Cible : « "] =
                "Target: “",
            [" » est SOUS L'HORIZON en ce moment — le télescope ne peut pas la viser."] =
                "” is BELOW THE HORIZON right now — the telescope can't aim at it.",
            ["Cible : elle sera COUCHÉE avant la fin de la série (sous l'horizon à "] =
                "Target: it will have SET before the end of the run (below the horizon at ",
            [") ! Raccourcissez, ou choisissez une cible plus à l'est."] =
                ")! Shorten it, or choose a target further east.",
            ["Cible : elle ne sera plus qu'à "] =
                "Target: it will be only ",
            ["° de haut en fin de série — si bas, les photos deviennent molles (atmosphère). Raccourcir la série serait mieux."] =
                "° high at the end of the run — that low, photos turn soft (atmosphere). Shortening the run would be better.",
            ["Disque : la série pèsera environ "] =
                "Disk: the run will take about ",
            [" Go, mais il ne reste que "] =
                " GB, but there are only ",
            [" Go sur le disque des images. Faites de la place !"] =
                " GB left on the image disk. Free up some space!",
            ["⚠ Un pointage est en cours : attendez sa fin (ou annulez-le) avant de lancer la série."] =
                "⚠ A slew is in progress: wait for it to finish (or cancel it) before starting the run.",
            ["⚠ Une séquence est déjà en cours dans le séquenceur de N.I.N.A. Arrêtez-la d'abord (ou attendez sa fin)."] =
                "⚠ A sequence is already running in the N.I.N.A. sequencer. Stop it first (or wait for it to finish).",
            ["⚠ Vérifiez le nombre de photos et le temps de pose : il faut des nombres plus grands que zéro."] =
                "⚠ Check the number of photos and the exposure time: they must be greater than zero.",
            ["\n→ Corrigez… ou cliquez sur « LANCER QUAND MÊME »."] =
                "\n→ Fix it… or click “START ANYWAY”.",
            ["Mode de lecture reposé · "] =
                "Readout mode reset · ",
            ["Mode de lecture n° "] =
                "Readout mode no. ",
            [" du profil absent de la caméra, ignoré · "] =
                " from the profile missing on the camera, skipped · ",
            ["Monture déparquée au départ · "] =
                "Mount unparked at start · ",
            ["Refroidissement à "] =
                "Cooling to ",
            [" °C (sans attendre) · "] =
                " °C (without waiting) · ",
            ["Position actuelle"] =
                "Current position",
            ["Centrage déjà vérifié par le pointage "] =
                "Centring already verified by the slew ",
            ["à l'instant"] =
                "just now",
            ["il y a "] =
                "in the last ",
            [" (non refait) · "] =
                " (not redone) · ",
            ["Centrage précis au départ · "] =
                "Precise centring at start · ",
            ["Filtre « "] =
                "Filter “",
            [" » introuvable dans le profil, ignoré · "] =
                "” not found in the profile, skipped · ",
            ["Dithering actif (chaque photo) · "] =
                "Dithering on (every photo) · ",
            ["Dithering actif (toutes les "] =
                "Dithering on (every ",
            [" photos) · "] =
                " photos) · ",
            ["Dithering ignoré (guidage non connecté) · "] =
                "Dithering skipped (guiding not connected) · ",
            ["Arrêt sous "] =
                "Stop below ",
            ["Retournement au méridien surveillé · "] =
                "Meridian flip monitored · ",
            ["Retournement au méridien ignoré (monture non connectée) · "] =
                "Meridian flip skipped (mount not connected) · ",
            ["Contrôle de dérive toutes les "] =
                "Drift check every ",
            [" photos, recentrage au-delà de "] =
                " photos, recentring beyond ",
            ["Monture parquée à la fin · "] =
                "Mount parked at the end · ",
            [" photos de "] =
                " photos of ",
            [" s. Fin prévue vers "] =
                " s. Expected end around ",
            ["la série s'est arrêtée avant la fin"] =
                "the run stopped before the end",
            ["la cible est descendue sous "] =
                "the target dropped below ",
            ["° : la série s'est arrêtée comme demandé"] =
                "°: the run stopped as requested",
            ["✅ Photos terminées !"] =
                "✅ Photos done!",
            ["Vos "] =
                "Your ",
            [" photos de « "] =
                " photos of “",
            [" » sont dans la boîte. "] =
                "” are in the bag. ",
            ["⏹ Série arrêtée — "] =
                "⏹ Run stopped — ",
            [" photo"] =
                " photo",
            [" dans la boîte"] =
                " in the bag",
            ["Série arrêtée à votre demande"] =
                "Run stopped at your request",
            ["Série écourtée ("] =
                "Run cut short (",
            [" de « "] =
                " of “",
            [" » sur "] =
                "” out of ",
            [" prévues, toutes enregistrées. "] =
                " planned, all saved. ",
            ["Avant de ranger : les darks ! Couvrez le télescope (bouchon sur le tube), puis lancez."] =
                "Before packing up: the darks! Cover the telescope (cap on the tube), then start.",
            ["Photos terminees - place aux darks"] =
                "Photos done - time for darks",
            ["Serie ecourtee - place aux darks"] =
                "Run cut short - time for darks",
            [" photos finies ! "] =
                " photos done! ",
            [" photos sur "] =
                " photos out of ",
            ["🌡 Allez COUVRIR le télescope (bouchon sur le tube), puis validez « Lancer les darks » dans N.I.N.A."] =
                "🌡 Go COVER the telescope (cap on the tube), then confirm “Start the darks” in N.I.N.A.",
            ["dark(s)"] =
                "dark(s)",
            ["photo(s)"] =
                "photo(s)",
            ["❌ Série arrêtée : le centrage a échoué"] =
                "❌ Run stopped: centring failed",
            ["Le télescope n'a pas pu être calé sur « "] =
                "The telescope could not be locked onto “",
            [" » (reconnaissance du ciel impossible). "] =
                "” (could not recognise the sky). ",
            ["Plutôt que de photographier au mauvais endroit toute la nuit, la série a été arrêtée.\n"] =
                "Rather than shooting the wrong spot all night, the run was stopped.\n",
            ["Causes habituelles : étoiles filées (suivi arrêté), nuages, buée, mise au point."] =
                "Usual causes: trailing stars (tracking stopped), clouds, dew, focus.",
            ["⚠ La série s'est arrêtée sur une erreur"] =
                "⚠ The run stopped on an error",
            [" sur "] =
                " out of ",
            [".\nDétail technique : "] =
                ".\nTechnical detail: ",
            ["❌ Série interrompue : la caméra ne prenait plus de photos"] =
                "❌ Run interrupted: the camera was no longer taking photos",
            [" réellement pris sur "] =
                " actually taken out of ",
            [" prévus — ceux-là sont bien enregistrés.\n"] =
                " planned — those are safely saved.\n",
            ["Trois poses de suite ont échoué : caméra déconnectée (câble USB ? alimentation ?), ou refus de la caméra. "] =
                "Three exposures in a row failed: camera disconnected (USB cable? power?), or the camera refused. ",
            ["Le détail est dans le journal de N.I.N.A."] =
                "The details are in the N.I.N.A. log.",
            ["⏹ Darks arrêtés"] =
                "⏹ Darks stopped",
            ["⏹ Série arrêtée"] =
                "⏹ Run stopped",
            [" prévus. Tout est enregistré."] =
                " planned. Everything is saved.",
            ["Aucune photo n'a été prise ("] =
                "No photo was taken (",
            [" prévues)."] =
                " planned).",
            ["\nPourquoi : "] =
                "\nWhy: ",
            ["✅ Série complète !"] =
                "✅ Run complete!",
            [" darks : la nuit est complète, l'empilement n'attend plus que vous. Bravo !"] =
                " darks: the night is complete, stacking is just waiting for you. Well done!",
            ["✅ Série terminée !"] =
                "✅ Run finished!",
            [" s sont dans la boîte. Bravo !"] =
                " s are in the bag. Well done!",
            [" photos, elles, sont bien enregistrées.)"] =
                " photos, though, are safely saved.)",
            ["Serie arretee - centrage rate"] =
                "Run stopped - centring failed",
            ["❌ Centrage impossible sur « "] =
                "❌ Centring impossible on “",
            [" » : série arrêtée plutôt que de photographier au mauvais endroit. Suivi ? nuages ? buée ?"] =
                "”: run stopped rather than shooting the wrong spot. Tracking? clouds? dew?",
            ["Serie arretee sur une erreur"] =
                "Run stopped on an error",
            [". Erreur : "] =
                ". Error: ",
            ["Serie interrompue"] =
                "Run interrupted",
            ["❌ Bilan : "] =
                "❌ Report: ",
            [". La caméra ne répondait plus."] =
                ". The camera was no longer responding.",
            ["Darks arretes"] =
                "Darks stopped",
            ["Serie arretee"] =
                "Run stopped",
            [" prévus."] =
                " planned.",
            ["Nuit complete"] =
                "Night complete",
            [" photos + "] =
                " photos + ",
            [" darks. Vous pouvez ranger le matériel, bravo !"] =
                " darks. You can pack up the gear, well done!",
            ["Serie terminee"] =
                "Run finished",
            [" s dans la boîte. Bravo !"] =
                " s in the bag. Well done!",
            ["⚠ La caméra n'est plus connectée ! Reconnectez-la (onglet Équipement > Caméra) puis relancez les darks."] =
                "⚠ The camera is no longer connected! Reconnect it (Equipment tab > Camera) then restart the darks.",
            ["Télescope couvert · "] =
                "Telescope covered · ",
            [" darks de "] =
                " darks of ",
            [" · suivi de la monture arrêté (inutile, télescope bouché)"] =
                " · mount tracking stopped (not needed, telescope capped)",
            ["Darks lances"] =
                "Darks started",
            [" s — fin vers "] =
                " s — ends around ",
            [". Vous pouvez retourner au chaud."] =
                ". You can go back inside to warm up.",
            [" s sont dans la boîte (darks sautés). Bravo !"] =
                " s are in the bag (darks skipped). Well done!",
            [" prévues sont dans la boîte, toutes enregistrées (darks sautés)."] =
                " planned are in the bag, all saved (darks skipped).",
            ["Rien à raconter pour l'instant : aucune photo prise dans cette session."] =
                "Nothing to tell yet: no photo taken in this session.",
            ["✅ Bilan enregistré et ouvert dans le navigateur."] =
                "✅ Report saved and opened in the browser.",
            ["⚠ Impossible d'écrire le bilan (dossier d'images de N.I.N.A. introuvable ?)."] =
                "⚠ Could not write the report (N.I.N.A. image folder not found?).",
            ["⚠ Une série est en cours — arrêtez-la d'abord (bouton ARRÊTER) avant de remettre à zéro."] =
                "⚠ A run is in progress — stop it first (STOP button) before resetting.",
            ["🧹 Session remise à zéro — vos réglages (pose, gain, alertes…) sont conservés."] =
                "🧹 Session reset — your settings (exposure, gain, alerts…) are kept.",
            ["<!DOCTYPE html><html lang='fr'><head><meta charset='utf-8'>"] =
                "<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'>",
            ["<title>Bilan de nuit — "] =
                "<title>Night report — ",
            ["<style>body{font-family:Segoe UI,sans-serif;background:#14161a;color:#e8e8e8;max-width:760px;margin:24px auto;padding:0 16px}"] =
                "<style>body{font-family:Segoe UI,sans-serif;background:#14161a;color:#e8e8e8;max-width:760px;margin:24px auto;padding:0 16px}",
            ["h1{font-size:26px}h2{font-size:18px;margin-top:28px;border-bottom:1px solid #333;padding-bottom:4px}"] =
                "h1{font-size:26px}h2{font-size:18px;margin-top:28px;border-bottom:1px solid #333;padding-bottom:4px}",
            ["<h1>🔭 Bilan de nuit — "] =
                "<h1>🔭 Night report — ",
            ["dddd d MMMM yyyy, HH\\hmm"] =
                "dddd d MMMM yyyy, HH:mm",
            ["<h2>📷 La récolte</h2><div class='carte'><table>"] =
                "<h2>📷 The harvest</h2><div class='carte'><table>",
            ["<tr><td>Photos</td><td><b>"] =
                "<tr><td>Photos</td><td><b>",
            ["</b> d'exposition totale</td></tr>"] =
                "</b> of total exposure</td></tr>",
            ["<tr><td>Darks</td><td><b>"] =
                "<tr><td>Darks</td><td><b>",
            ["</b> (mêmes réglages) ✔</td></tr>"] =
                "</b> (same settings) ✔</td></tr>",
            ["<tr><td>Gain</td><td>"] =
                "<tr><td>Gain</td><td>",
            ["<h2>⭐ Qualité (sur "] =
                "<h2>⭐ Quality (",
            [" photos analysées)</h2><div class='carte'><table>"] =
                " photos analysed)</h2><div class='carte'><table>",
            ["<tr><td class='vert'>✅ Validées</td><td><b>"] =
                "<tr><td class='vert'>✅ Validated</td><td><b>",
            ["<tr><td class='orange'>⚠ À surveiller</td><td><b>"] =
                "<tr><td class='orange'>⚠ To watch</td><td><b>",
            ["<tr><td class='rouge'>❌ Sans étoiles</td><td><b>"] =
                "<tr><td class='rouge'>❌ No stars</td><td><b>",
            ["<tr><td>Netteté (HFR)</td><td>meilleure <b>"] =
                "<tr><td>Sharpness (HFR)</td><td>best <b>",
            ["</b> · moyenne "] =
                "</b> · average ",
            [" · pire "] =
                " · worst ",
            [" (petit = net)</td></tr>"] =
                " (small = sharp)</td></tr>",
            ["<tr><td>Étoiles</td><td>en moyenne "] =
                "<tr><td>Stars</td><td>on average ",
            [" par photo</td></tr>"] =
                " per photo</td></tr>",
            ["<h2>📈 La netteté au fil de la nuit</h2><div class='carte'>"] =
                "<h2>📈 Sharpness through the night</h2><div class='carte'>",
            ["<svg viewBox='0 0 720 180' style='width:100%'>"] =
                "<svg viewBox='0 0 720 180' style='width:100%'>",
            ["<polyline points='"] =
                "<polyline points='",
            ["</svg><p style='opacity:.6;font-size:13px'>Vers le haut = plus net. Si la courbe descend au fil des heures, pensez à refaire la mise au point en cours de nuit.</p></div>"] =
                "</svg><p style='opacity:.6;font-size:13px'>Upwards = sharper. If the curve drops over the hours, consider refocusing during the night.</p></div>",
            ["<h2>🧑‍🍳 Et maintenant : l'empilement (Siril)</h2><div class='carte'>"] =
                "<h2>🧑‍🍳 And now: stacking (Siril)</h2><div class='carte'>",
            ["<p>1. Copiez le dossier de la nuit <code>"] =
                "<p>1. Copy the night's folder <code>",
            ["</code> tel quel "] =
                "</code> as is ",
            ["…) · 2. Dans Siril : <i>Scripts</i> → <i>Scripts Python</i> → "] =
                "…) · 2. In Siril: <i>Scripts</i> → <i>Python Scripts</i> → ",
            ["<b>OSC_Studio</b> · 3. Choisissez ce dossier : les cibles sont trouvées toutes seules · "] =
                "<b>OSC_Studio</b> · 3. Choose this folder: the targets are found automatically · ",
            ["4. Lancez, patientez, admirez.</p>"] =
                "4. Start, wait, admire.</p>",
            ["<p style='opacity:.6;font-size:13px'>Pas de darks cette nuit ? OSC Studio prend ceux de sa "] =
                "<p style='opacity:.6;font-size:13px'>No darks tonight? OSC Studio uses those from its ",
            ["bibliothèque s'ils ont les mêmes réglages. Des flats en fin de nuit (sans toucher à la mise au point) "] =
                "library if they have the same settings. Flats at the end of the night (without touching the focus) ",
            ["corrigeraient le vignettage.</p>"] =
                "would correct the vignetting.</p>",
            ["yyyy-MM-dd HHmm"] =
                "yyyy-MM-dd HHmm",
            ["Dark "] =
                "Dark ",
            ["Photo "] =
                "Photo ",
            [" déjà "] =
                " already ",
            ["Il reste environ "] =
                "Remaining: about ",
            ["⏳  Arrêt en cours…"] =
                "⏳  Stopping…",
            ["■  ARRÊTER LES DARKS"] =
                "■  STOP THE DARKS",
            ["■  ARRÊTER LA SÉRIE"] =
                "■  STOP THE RUN",
            ["🎯 Dérive mesurée : "] =
                "🎯 Measured drift: ",
            ["  ❌ ANORMAL (suivi arrêté ? monture qui a bougé ?)"] =
                "  ❌ ABNORMAL (tracking stopped? mount moved?)",
            ["  → recentrage"] =
                "  → recentring",
            ["Derive anormale"] =
                "Abnormal drift",
            ["❌ La cible a dérivé de "] =
                "❌ The target has drifted by ",
            ["′ (seuil d'alerte "] =
                "′ (alert threshold ",
            ["′). Ce n'est pas une dérive normale : suivi arrêté, monture qui a glissé, câble accroché ? N.I.N.A. tente de recentrer."] =
                "′). This is not normal drift: tracking stopped, mount slipped, snagged cable? N.I.N.A. is trying to recentre.",
            ["   ·   Mise au point (HFR) : "] =
                "   ·   Focus (HFR): ",
            ["⚠ Aucune étoile détectée — bouchon resté en place ? mise au point ? nuages ? pose trop courte ?"] =
                "⚠ No stars detected — cap still on? focus? clouds? exposure too short?",
            ["❌ Photo à vérifier : aucune étoile détectée"] =
                "❌ Photo to check: no stars detected",
            ["⚠ Mise au point à revoir : la netteté baisse (HFR "] =
                "⚠ Focus needs checking: sharpness is dropping (HFR ",
            [" contre "] =
                " versus ",
            [" pour vos meilleures photos)"] =
                " for your best photos)",
            ["⚠ Beaucoup moins d'étoiles que tout à l'heure — nuages ou buée ?"] =
                "⚠ Far fewer stars than earlier — clouds or dew?",
            ["✅ Photo validée"] =
                "✅ Photo validated",
            ["photo "] =
                "photo ",
            ["Probleme sur la serie"] =
                "Problem with the run",
            ["A surveiller"] =
                "To watch",
            ["Retour a la normale"] =
                "Back to normal",
            ["✅ Les photos sont de nouveau bonnes ("] =
                "✅ The photos are good again (",
            ["🌡️  Darks en cours… (télescope couvert)"] =
                "🌡️  Darks in progress… (telescope covered)",
            ["📷  Série en cours…"] =
                "📷  Run in progress…",
            ["  ·  magnitude "] =
                "  ·  magnitude ",
            ["  ·  ✅ visible (à "] =
                "  ·  ✅ visible (",
            ["° de haut)"] =
                "° high)",
            ["  ·  🚫 sous l'horizon en ce moment"] =
                "  ·  🚫 below the horizon right now",
            ["Désactivée : le plugin considère que vous voyez tout le ciel."] =
                "Disabled: the plugin assumes you can see the whole sky.",
            ["⚠ La hauteur maximale doit être plus grande que la minimale."] =
                "⚠ The maximum height must be greater than the minimum.",
            ["tout le tour d'horizon"] =
                "the whole horizon",
            ["du "] =
                "from ",
            ["°) au "] =
                "°) to ",
            ["°), en tournant vers la droite"] =
                "°), turning to the right",
            ["✅ Vous voyez : "] =
                "✅ You can see: ",
            [", entre "] =
                ", between ",
            ["° et "] =
                "° and ",
            ["° de haut."] =
                "° high.",
            ["nord-est"] =
                "north-east",
            ["sud-est"] =
                "south-east",
            ["sud-ouest"] =
                "south-west",
            ["nord-ouest"] =
                "north-west",
            ["🚫 ne passe pas dans votre fenêtre de ciel cette nuit"] =
                "🚫 does not pass through your sky window tonight",
            ["dès maintenant"] =
                "right now",
            ["dès la nuit tombée ("] =
                "as soon as night falls (",
            ["à partir de "] =
                "from ",
            ["jusqu'à l'aube"] =
                "until dawn",
            ["jusqu'à "] =
                "until ",
            ["🏠 dans votre fenêtre "] =
                "🏠 in your window ",
            ["Fenêtre de ciel : la cible est HORS de votre fenêtre en ce moment (direction "] =
                "Sky window: the target is OUTSIDE your window right now (direction ",
            ["°) — vous photographieriez un mur ou un toit."] =
                "°) — you would be photographing a wall or a roof.",
            ["Fenêtre de ciel : la cible sortira de votre fenêtre vers "] =
                "Sky window: the target will leave your window around ",
            [", avant la fin de la série ("] =
                ", before the end of the run (",
            ["). Les photos suivantes seraient perdues"] =
                "). The following photos would be lost",
            [" — il y a le temps pour environ "] =
                " — there is time for about ",
            [" photos."] =
                " photos.",
            ["Serie interrompue - camera muette"] =
                "Run interrupted - camera silent",
            ["❌ Trois poses de suite ont échoué : caméra déconnectée (câble USB ? alimentation ?) ou refus de la caméra. "] =
                "❌ Three exposures in a row failed: camera disconnected (USB cable? power?) or the camera refused. ",
            ["La série s'arrête avec "] =
                "The run is stopping with ",
            [" réellement pris."] =
                " actually taken.",
            ["⚠ Aucune nouvelle photo depuis "] =
                "⚠ No new photo for ",
            [" minutes. "] =
                " minutes. ",
            ["N.I.N.A. attend peut-être quelque chose : retournement au méridien (normal, patience), "] =
                "N.I.N.A. may be waiting for something: meridian flip (normal, be patient), ",
            ["centrage qui n'aboutit pas (nuages ?), fenêtre de N.I.N.A. en attente d'une réponse, caméra figée. "] =
                "centring that won't complete (clouds?), a N.I.N.A. window waiting for an answer, frozen camera. ",
            ["Regardez « Voir le détail dans le séquenceur avancé »."] =
                "Look at “See the details in the advanced sequencer”.",
            ["Serie bloquee ?"] =
                "Run stuck?",
            [" min ("] =
                " min (",
            ["). Retournement au méridien en cours ? centrage impossible (nuages) ? caméra figée ? À vérifier."] =
                "). Meridian flip in progress? centring impossible (clouds)? frozen camera? Please check.",
            ["Serie repartie"] =
                "Run resumed",
            ["✅ La série a repris ("] =
                "✅ The run has resumed (",
            ["Vos fichiers sont dans : "] =
                "Your files are in: ",
            ["Segoe UI"] =
                "Segoe UI",
            ["Mode Débutant : « Ma soirée » n'est pas encore prête, réessayez dans un instant."] =
                "Beginner Mode: “My evening” is not ready yet, try again in a moment.",
            ["Mode Débutant : impossible d'ouvrir « Ma soirée » — "] =
                "Beginner Mode: could not open “My evening” — ",
            ["Recherche des appareils branchés… (quelques secondes)"] =
                "Searching for connected devices… (a few seconds)",
            ["⚠ La recherche a échoué. Vérifiez le câble, puis réessayez."] =
                "⚠ The search failed. Check the cable, then try again.",
            ["Aucun appareil trouvé. Vérifiez le câble USB et l'alimentation, puis cherchez à nouveau."] =
                "No device found. Check the USB cable and the power, then search again.",
            ["Déconnexion de l'appareil précédent…"] =
                "Disconnecting the previous device…",
            ["⚠ Le changement n'a pas abouti : "] =
                "⚠ The change did not go through: ",
            ["Aucune caméra choisie"] =
                "No camera chosen",
            ["Caméra du profil"] =
                "Profile camera",
            ["Aucune monture choisie"] =
                "No mount chosen",
            ["Monture du profil"] =
                "Profile mount",
            ["non connectée"] =
                "not connected",
            ["connectée — parquée"] =
                "connected — parked",
            ["connectée — suivi actif"] =
                "connected — tracking on",
            ["connectée — suivi coupé"] =
                "connected — tracking off",
            ["QUELLE CAMÉRA UTILISER ?"] =
                "WHICH CAMERA TO USE?",
            ["QUELLE MONTURE UTILISER ?"] =
                "WHICH MOUNT TO USE?",
            ["La monture rejoint sa position de repos… Ne la touchez pas."] =
                "The mount is moving to its rest position… Don't touch it.",
            ["Annuler le parcage"] =
                "Cancel parking",
            ["Déconnexion de la caméra et de la monture…"] =
                "Disconnecting the camera and the mount…",
            ["✓ Matériel déconnecté. Remettez le bouchon, puis coupez les alimentations. Bonne nuit !"] =
                "✓ Gear disconnected. Put the cap back on, then switch off the power. Good night!",
            ["⚠ La monture n'est pas arrivée à sa position de repos (parcage annulé, refusé ou trop long). "] =
                "⚠ The mount did not reach its rest position (parking cancelled, refused or took too long). ",
            ["Rien n'a été déconnecté. Vous pouvez réessayer, ou déconnecter quand même et la remettre en place à la main."] =
                "Nothing was disconnected. You can try again, or disconnect anyway and put it back in place by hand.",
            ["Déconnecter sans parquer"] =
                "Disconnect without parking",
            ["Fini pour ce soir ? Un clic : la monture rejoint sa position de repos (elle est « parquée »), puis la caméra et la monture sont déconnectées."] =
                "Done for tonight? One click: the mount returns to its rest position (it is “parked”), then the camera and the mount are disconnected.",
            ["La monture est déjà parquée : il ne reste qu'à déconnecter."] =
                "The mount is already parked: all that's left is to disconnect.",
            ["Votre monture ne sait pas se parquer toute seule : après la déconnexion, remettez-la à la main en position de départ."] =
                "Your mount can't park itself: after disconnecting, put it back in its start position by hand.",
            ["Il ne reste qu'à déconnecter la caméra."] =
                "All that's left is to disconnect the camera.",
            ["⚠ La monture n'a pas confirmé la fin du suivi : coupez son alimentation maintenant. La caméra, elle, se réchauffe doucement (environ 5 minutes) avant d'être déconnectée."] =
                "⚠ The mount did not confirm that tracking stopped: switch its power off now. The camera is warming up gently (about 5 minutes) before it is disconnected.",
            ["La monture est arrêtée. La caméra se réchauffe doucement avant d'être déconnectée (environ 5 minutes) : vous pouvez laisser faire."] =
                "The mount is stopped. The camera is warming up gently before it is disconnected (about 5 minutes): you can leave it to finish.",
            ["Déconnecter sans attendre"] =
                "Disconnect without waiting",
            [" La caméra est encore froide : elle se réchauffera doucement (environ 5 minutes) avant d'être déconnectée."] =
                " The camera is still cold: it will warm up gently (about 5 minutes) before it is disconnected.",
            ["Parquer la monture et déconnecter"] =
                "Park the mount and disconnect",
            ["Déconnecter le matériel"] =
                "Disconnect the equipment",
            ["Brancher et connecter"] =
                "Plug in and connect",
            ["Faire la mise au point"] =
                "Focus",
            ["Aligner sur le pôle"] =
                "Polar align",
            ["Choisir la cible"] =
                "Choose the target",
            ["Lancer la série de photos"] =
                "Start the photo run",
            ["Darks, puis ranger"] =
                "Darks, then pack up",
            ["Ma soiree"] =
                "Ma soiree",
            ["Calcul de la nuit…"] =
                "Calculating the night…",
            ["caméra et monture connectées"] =
                "camera and mount connected",
            ["il manque la monture"] =
                "the mount is missing",
            ["il manque la caméra"] =
                "the camera is missing",
            ["rien n'est connecté"] =
                "nothing is connected",
            ["réglage en cours…"] =
                "adjusting…",
            ["netteté "] =
                "sharpness ",
            ["passée ce soir"] =
                "skipped tonight",
            ["des étoiles nettes avant tout"] =
                "sharp stars come first",
            ["en cours — erreur "] =
                "in progress — error ",
            ["réussi — erreur "] =
                "success — error ",
            ["à reprendre — erreur "] =
                "to redo — error ",
            ["passé ce soir"] =
                "skipped tonight",
            ["pour des étoiles rondes"] =
                "for round stars",
            ["pointage en cours…"] =
                "slewing…",
            [" — à confirmer"] =
                " — to confirm",
            ["là où pointe déjà le télescope"] =
                "where the telescope is already pointing",
            ["facultatif"] =
                "optional",
            ["photos terminées"] =
                "photos finished",
            [" s prévues"] =
                " s planned",
            [" darks"] =
                " darks",
            ["couvrez le télescope"] =
                "cover the telescope",
            ["soirée terminée"] =
                "evening finished",
            ["en fin de soirée"] =
                "at the end of the evening",
            ["Options de l'alignement (monture GoTo, précision visée)"] =
                "Alignment options (GoTo mount, target accuracy)",
            ["Ma fenêtre de ciel (si vous ne voyez qu'un morceau du ciel)"] =
                "My sky window (if you only see part of the sky)",
            ["Plus de réglages (gain, darks, dithering, fin de série)"] =
                "More settings (gain, darks, dithering, end of run)",
            ["Soirée terminée"] =
                "Evening finished",
            ["le bilan est prêt"] =
                "the report is ready",
            ["aucune photo récente — à vérifier"] =
                "no recent photo — check",
            ["Étape "] =
                "Step ",
            [" sur 6"] =
                " of 6",
            ["Cliquez sur l'appareil à utiliser. Si l'ancien est encore connecté, il est d'abord déconnecté."] =
                "Click the device to use. If the previous one is still connected, it is disconnected first.",
            ["Choix de la caméra"] =
                "Choose the camera",
            ["Choix de la monture"] =
                "Choose the mount",
            ["La caméra et la monture répondent. Rien d'autre à faire ici."] =
                "The camera and the mount are responding. Nothing else to do here.",
            ["✓ Tout est connecté"] =
                "✓ Everything is connected",
            ["N.I.N.A. interroge les deux appareils. Comptez quelques secondes pour chacun."] =
                "N.I.N.A. is querying both devices. Allow a few seconds for each.",
            ["Connexion en cours…"] =
                "Connecting…",
            ["Branchez la caméra et la monture (câbles USB et alimentations), puis cliquez : le bouton connecte, "] =
                "Plug in the camera and the mount (USB cables and power supplies), then click: the button connects, ",
            ["sans quitter cette fenêtre, les deux appareils affichés ci-dessous."] =
                "without leaving this window, the two devices shown below.",
            ["À faire maintenant"] =
                "To do now",
            ["Connecter ma monture"] =
                "Connect my mount",
            ["Connecter ma caméra"] =
                "Connect my camera",
            ["Connecter ma caméra et ma monture"] =
                "Connect my camera and mount",
            ["Autres appareils (focuseur, roue à filtres…) : onglet Équipement de N.I.N.A."] =
                "Other devices (focuser, filter wheel…): N.I.N.A.'s Equipment tab",
            ["Sans étoiles nettes, ni l'alignement ni les photos ne fonctionnent. Visez une étoile bien visible, "] =
                "Without sharp stars, neither the alignment nor the photos will work. Aim at a clearly visible star, ",
            ["lancez le réglage, puis tournez doucement la bague de mise au point : le chiffre doit descendre le plus bas possible."] =
                "start the adjustment, then gently turn the focus ring: the number should go as low as possible.",
            ["Tournez doucement la bague de mise au point, puis attendez la photo suivante : le chiffre doit descendre le plus bas possible."] =
                "Gently turn the focus ring, then wait for the next photo: the number should go as low as possible.",
            ["Réglage en cours — tournez la bague entre deux photos"] =
                "Adjusting — turn the ring between two photos",
            ["J'ai fini : arrêter le réglage"] =
                "I'm done: stop the adjustment",
            ["L'alignement (étape 3) est en cours : terminez-le d'abord"] =
                "The alignment (step 3) is in progress: finish it first",
            ["✓ Faite ce soir — meilleure netteté "] =
                "✓ Done tonight — best sharpness ",
            ["Refaire la mise au point"] =
                "Redo the focus",
            ["Pas encore faite ce soir"] =
                "Not done yet tonight",
            ["Commencer le réglage"] =
                "Start the adjustment",
            ["Les étoiles sont déjà nettes — passer cette étape"] =
                "The stars are already sharp — skip this step",
            ["Voir ce réglage dans le panneau de N.I.N.A."] =
                "See this setting in the N.I.N.A. panel",
            ["La monture doit tourner exactement autour du même axe que la Terre : sinon les étoiles s'étirent en traits. "] =
                "The mount must turn around exactly the same axis as the Earth: otherwise the stars stretch into streaks. ",
            ["L'erreur est mesurée en trois photos, puis on vous dit quelle vis tourner, et dans quel sens."] =
                "The error is measured in three photos, then you are told which screw to turn, and which way.",
            ["Trois photos, à trois endroits du ciel : la monture se déplace toute seule entre chacune. Le résultat s'affiche ici."] =
                "Three photos, at three places in the sky: the mount moves by itself between each one. The result appears here.",
            ["Mesure en cours — ne touchez à rien"] =
                "Measuring — don't touch anything",
            ["Annuler l'alignement"] =
                "Cancel the alignment",
            ["Tournez une vis à la fois, un peu, puis attendez le chiffre suivant : l'erreur doit descendre."] =
                "Turn one screw at a time, a little, then wait for the next number: the error should go down.",
            ["À vous : tournez les vis en suivant les flèches"] =
                "Your turn: turn the screws following the arrows",
            ["RÉUSSI"] =
                "SUCCESS",
            ["Terminer — alignement réussi"] =
                "Finish — alignment successful",
            ["J'ai fini : terminer l'alignement"] =
                "I'm done: finish the alignment",
            ["La mise au point (étape 2) est en cours : terminez-la d'abord"] =
                "The focus (step 2) is in progress: finish it first",
            ["✓ Réussi ce soir — erreur restante "] =
                "✓ Success tonight — remaining error ",
            ["Refaire l'alignement"] =
                "Redo the alignment",
            ["⚠ Arrêté à "] =
                "⚠ Stopped at ",
            ["′ — au-dessus de la précision visée"] =
                "′ — above the target accuracy",
            ["Reprendre l'alignement"] =
                "Resume the alignment",
            ["À faire maintenant — comptez 5 à 10 minutes"] =
                "To do now — allow 5 to 10 minutes",
            ["Pas encore fait ce soir"] =
                "Not done yet tonight",
            ["Démarrer l'alignement"] =
                "Start the alignment",
            ["La monture n'a pas bougé depuis le dernier alignement — passer"] =
                "The mount hasn't moved since the last alignment — skip",
            ["Voir le panneau complet dans N.I.N.A."] =
                "See the full panel in N.I.N.A.",
            ["Le plugin « Three Point Polar Alignment » n'est pas installé dans N.I.N.A. : l'alignement ne peut pas démarrer. Le panneau de N.I.N.A. explique comment l'installer."] =
                "The “Three Point Polar Alignment” plugin is not installed in N.I.N.A.: the alignment cannot start. The N.I.N.A. panel explains how to install it.",
            ["Tapez un nom (M31, M42…) ou demandez des idées pour ce soir. "] =
                "Type a name (M31, M42…) or ask for ideas for tonight. ",
            ["Le pointage déplace le télescope, puis vérifie par une photo qu'il vise juste."] =
                "The slew moves the telescope, then checks with a photo that it is aiming right.",
            ["Cliquez sur une cible dans la liste, puis pointez le télescope dessus."] =
                "Click a target in the list, then slew the telescope to it.",
            ["La cible se choisit avant de lancer la série."] =
                "The target is chosen before starting the run.",
            ["✓ Cible de la série : "] =
                "✓ Target of the run: ",
            ["Série lancée là où pointait le télescope"] =
                "Run started where the telescope was pointing",
            ["Pointage en cours — le télescope bouge"] =
                "Slewing — the telescope is moving",
            ["Annuler le pointage"] =
                "Cancel the slew",
            ["Aucune cible choisie"] =
                "No target chosen",
            ["✓ Télescope pointé sur "] =
                "✓ Telescope slewed to ",
            ["Continuer vers la série"] =
                "Continue to the run",
            ["Pointer à nouveau"] =
                "Slew again",
            ["✓ Cible retenue : "] =
                "✓ Target selected: ",
            ["Cible choisie : "] =
                "Target chosen: ",
            ["Pointer le télescope"] =
                "Slew the telescope",
            ["Continuer sans pointer"] =
                "Continue without slewing",
            ["Finalement, pas de cible : photographier là où pointe déjà le télescope"] =
                "No target after all: photograph where the telescope is already pointing",
            ["Photographier là où pointe déjà le télescope — passer"] =
                "Photograph where the telescope is already pointing — skip",
            ["La série est en cours"] =
                "The run is in progress",
            ["Tout est automatique : vous pouvez rentrer au chaud. Si quelque chose cloche, c'est écrit ici "] =
                "Everything is automatic: you can go back inside in the warm. If something goes wrong, it is written here ",
            ["(et sur votre téléphone si l'alerte est activée)."] =
                "(and on your phone if the alert is enabled).",
            ["Arrêter la série"] =
                "Stop the run",
            ["Ajouter des photos, voir le détail : panneau dans N.I.N.A."] =
                "Add photos, see the details: panel in N.I.N.A.",
            ["Les photos de cette série sont sur le disque."] =
                "The photos of this run are on the disk.",
            ["✓ Photos terminées"] =
                "✓ Photos finished",
            ["Voir le panneau dans N.I.N.A."] =
                "See the panel in N.I.N.A.",
            ["Vérifiez le nombre de photos et le temps de pose, puis lancez : la série se déroule toute seule. "] =
                "Check the number of photos and the exposure time, then start: the run proceeds by itself. ",
            ["Cible : "] =
                "Target: ",
            ["Sans cible choisie : là où pointe déjà le télescope."] =
                "With no target chosen: where the telescope is already pointing.",
            ["Tout est prêt : c'est le moment"] =
                "Everything is ready: now is the time",
            ["Après les étapes précédentes"] =
                "After the previous steps",
            ["QUAND MÊME"] =
                "ANYWAY",
            ["Lancer quand même"] =
                "Start anyway",
            ["Lancer la série"] =
                "Start the run",
            ["LANCER QUAND MÊME"] =
                "START ANYWAY",
            ["Le reste (refroidissement, filtre…) : panneau dans N.I.N.A."] =
                "The rest (cooling, filter…): panel in N.I.N.A.",
            ["Le bilan résume la nuit et explique comment assembler les photos. "] =
                "The report sums up the night and explains how to stack the photos. ",
            ["Pour ranger : le bouton ci-dessous s'occupe de la monture et des connexions ; ensuite le bouchon, puis les alimentations."] =
                "To pack up: the button below takes care of the mount and the connections; then the cap, then the power supplies.",
            ["Ouvrir le bilan de la nuit"] =
                "Open the night's report",
            ["Ouvrir le dossier des photos"] =
                "Open the photos folder",
            ["Il reste du temps ? Préparer une autre série ce soir"] =
                "Time left? Prepare another run tonight",
            ["Les darks sont en cours"] =
                "The darks are in progress",
            ["Le télescope est couvert : la caméra enregistre son propre « bruit », que le logiciel d'assemblage "] =
                "The telescope is covered: the camera is recording its own “noise”, which the stacking software ",
            ["retirera de vos photos. Ne touchez à rien, c'est automatique."] =
                "will remove from your photos. Don't touch anything, it's automatic.",
            ["Arrêter les darks"] =
                "Stop the darks",
            ["Les photos sont faites. Avant de ranger : mettez le bouchon sur le télescope, puis lancez les darks "] =
                "The photos are done. Before packing up: put the cap on the telescope, then start the darks ",
            ["(des photos dans le noir, avec les mêmes réglages). Ils rendent l'image finale bien plus propre."] =
                "(photos taken in the dark, with the same settings). They make the final image much cleaner.",
            ["À vous : couvrez le télescope"] =
                "Your turn: cover the telescope",
            ["Télescope couvert : lancer les darks"] =
                "Telescope covered: start the darks",
            ["Terminer sans darks"] =
                "Finish without darks",
            ["Après la dernière photo : les darks (télescope couvert), puis le rangement. "] =
                "After the last photo: the darks (telescope covered), then packing up. ",
            ["Cette étape s'ouvrira toute seule à la fin de la série."] =
                "This step will open by itself at the end of the run.",
            ["Après la série"] =
                "After the run",
            ["Arrêt en cours"] =
                "Stopping",
            ["Arrêt en cours…"] =
                "Stopping…",
            ["la caméra"] =
                "the camera",
            ["la monture"] =
                "the mount",
            ["Pas de réponse de "] =
                "No response from ",
            [" ni de "] =
                " or ",
            [". Vérifiez le câble USB et l'alimentation, puis recliquez. "] =
                ". Check the USB cable and the power supply, then click again. ",
            ["Si ce n'est pas le bon appareil qui est affiché, cliquez sur « Changer » dans sa tuile."] =
                "If the wrong device is shown, click “Change” in its tile.",
            ["Lune éclairée à "] =
                "Moon illuminated at ",
            ["décroissante"] =
                "waning",
            [" — elle éclaircit le ciel, visez loin d'elle"] =
                " — it brightens the sky, aim far from it",
            [" — ciel bien noir"] =
                " — nice dark sky",
            ["Pas de nuit noire cette nuit : le Soleil reste trop près de l'horizon"] =
                "No full darkness tonight: the Sun stays too close to the horizon",
            ["Nuit noire de "] =
                "Full darkness from ",
            ["Nuit noire dans "] =
                "Full darkness in ",
            ["Il fait nuit noire — encore "] =
                "It is fully dark — for another ",
            ["Il fait nuit noire"] =
                "It is fully dark",
            ["Le jour se lève"] =
                "Day is breaking",
            ["moins d'une minute"] =
                "less than a minute",
            ["⭐ Ouvrir « Ma soirée » — le guide de la nuit, étape par étape"] =
                "⭐ Open “My evening” — the guide to the night, step by step",
            ["Une fenêtre à part qui montre où vous en êtes et quoi faire ensuite."] =
                "A separate window that shows where you are and what to do next.",
            ["🔭 Monture"] =
                "🔭 Mount",
            ["Déparquer"] =
                "Unpark",
            ["▶ Remettre le suivi"] =
                "▶ Resume tracking",
            ["Le plugin « Three Point Polar Alignment » (TPPA) ne semble pas installé. Installez-le via l’onglet Plugins de N.I.N.A., puis redémarrez."] =
                "The “Three Point Polar Alignment” (TPPA) plugin does not seem to be installed. Install it from N.I.N.A.'s Plugins tab, then restart.",
            ["  Préparer  "] =
                "  Prepare  ",
            ["Prêt à aligner votre monture.\n\n1. Connectez caméra et monture\n2. Pointez approximativement vers le pôle\n3. Suivez les onglets de gauche à droite : Préparer, Mise au point, puis Aligner."] =
                "Ready to align your mount.  1. Connect camera and mount 2. Point roughly towards the pole 3. Follow the tabs from left to right: Prepare, Focus, then Align.",
            ["📍 Votre position d’observation"] =
                "📍 Your observing location",
            ["⚠ Position non réglée (0°, 0° = en plein océan) ! Les consignes de vis seraient fausses. Réglez-la avec l’un des deux boutons ci-dessous."] =
                "⚠ Location not set (0°, 0° = in the middle of the ocean)! The screw instructions would be wrong. Set it with one of the two buttons below.",
            ["C’est la position enregistrée dans N.I.N.A. : TPPA et les consignes de vis s’en servent. Vérifiez que c’est bien chez vous !"] =
                "This is the location saved in N.I.N.A.: TPPA and the screw instructions use it. Check that it really is your place!",
            ["✏ Modifier à la main"] =
                "✏ Edit by hand",
            ["🌍 Me localiser par Internet"] =
                "🌍 Locate me via the Internet",
            ["Latitude (degrés)"] =
                "Latitude (degrees)",
            ["Longitude (degrés)"] =
                "Longitude (degrees)",
            ["Altitude (mètres)"] =
                "Altitude (metres)",
            ["💾 Enregistrer cette position"] =
                "💾 Save this location",
            ["🔭 Votre matériel"] =
                "🔭 Your equipment",
            ["⚠ Focale non renseignée : le cadrage et les suggestions de cibles du séquenceur ne peuvent pas tenir compte de votre champ. Cliquez sur « Modifier »."] =
                "⚠ Focal length not set: the framing and the sequencer's target suggestions cannot take your field of view into account. Click “Edit”.",
            ["Ce sont les réglages du profil N.I.N.A. : ils servent au cadrage, aux suggestions de cibles et au plate-solving."] =
                "These are the N.I.N.A. profile settings: they are used for framing, target suggestions and plate solving.",
            ["✏ Modifier le matériel"] =
                "✏ Edit the equipment",
            ["Focale (mm)"] =
                "Focal length (mm)",
            ["Ouverture"] =
                "Aperture",
            ["f/ (ex : 2,8) ou diamètre en mm (ex : 72)"] =
                "f/ (e.g. 2.8) or diameter in mm (e.g. 72)",
            ["Pixels de la caméra (µm)"] =
                "Camera pixels (µm)",
            ["💾 Enregistrer le matériel"] =
                "💾 Save the equipment",
            ["  Mise au point  "] =
                "  Focus  ",
            ["🔍 La mise au point (à faire avant d’aligner)"] =
                "🔍 Focus (to do before aligning)",
            ["Des étoiles nettes sont indispensables pour que la mesure fonctionne. Visez une étoile bien visible, lancez, et laissez l’écran vous guider pendant que vous tournez la molette."] =
                "Sharp stars are essential for the measurement to work. Aim at a clearly visible star, start, and let the screen guide you while you turn the focus knob.",
            ["Pose des photos de réglage (secondes)"] =
                "Exposure of the adjustment photos (seconds)",
            ["🔍 Commencer le réglage de la mise au point"] =
                "🔍 Start the focus adjustment",
            ["  Aligner  "] =
                "  Align  ",
            ["Avant de démarrer"] =
                "Before you start",
            ["Ma monture bouge toute seule (GoTo)"] =
                "My mount moves by itself (GoTo)",
            ["OFF = c’est vous qui tournez la monture à la main entre les photos"] =
                "OFF = you turn the mount by hand between photos",
            ["Démarrer sur place"] =
                "Start from here",
            ["ON = mesurer là où pointe le télescope — OFF = le télescope va d’abord au point de départ"] =
                "ON = measure where the telescope is pointing — OFF = the telescope goes to the starting point first",
            ["Précision visée : "] =
                "Target accuracy: ",
            ["Quand l’erreur passe sous ce seuil, l’alignement est considéré terminé et s’arrête tout seul. Ne visez pas plus serré que nécessaire : ce qui compte n’est pas la minute d’arc, c’est le filé en pixels sur VOS poses."] =
                "When the error drops below this threshold, the alignment is considered done and stops by itself. Don't aim tighter than needed: what matters isn't the arcminute, it's the trailing in pixels on YOUR exposures.",
            ["Pose que vous ferez cette nuit (secondes)"] =
                "Exposure you'll use tonight (seconds)",
            ["Sert uniquement à calculer le filé en pixels. Tant que vous n’y touchez pas, c’est la pose réglée dans le Séquenceur simplifié qui est reprise."] =
                "Only used to compute the trailing in pixels. As long as you don't touch it, the exposure set in the Simplified Sequencer is used.",
            ["🔧 Tous les réglages (au besoin)"] =
                "🔧 All settings (if needed)",
            ["Laissez un champ vide pour garder le réglage habituel de TPPA. Ces valeurs sont mémorisées."] =
                "Leave a field empty to keep TPPA's usual setting. These values are remembered.",
            ["Temps de pose (secondes)"] =
                "Exposure time (seconds)",
            ["Gain de la caméra"] =
                "Camera gain",
            ["Offset de la caméra"] =
                "Camera offset",
            ["Binning (1, 2, 3…)"] =
                "Binning (1, 2, 3…)",
            ["Filtre (nom exact)"] =
                "Filter (exact name)",
            ["Rayon de recherche (degrés)"] =
                "Search radius (degrees)",
            ["Rotation entre les photos (degrés)"] =
                "Rotation between photos (degrees)",
            ["Vitesse de déplacement"] =
                "Slew speed",
            ["Réglage TPPA"] =
                "TPPA setting",
            ["Vers l’Est"] =
                "East",
            ["Vers l’Ouest"] =
                "West",
            ["Sens de rotation"] =
                "Rotation direction",
            ["▶  DÉMARRER L’ALIGNEMENT"] =
                "▶  START ALIGNMENT",
            ["  Diagnostic  "] =
                "  Diagnostics  ",
            ["🔋 Test de la monture (alimentation)"] =
                "🔋 Mount test (power supply)",
            ["Fait travailler les deux moteurs pendant une minute et vérifie trois choses : la monture obéit-elle, s’arrête-t-elle quand on lui dit, et reste-t-elle connectée ? Un axe qui ne s’arrête pas est le signe d’une alimentation qui faiblit sous charge. À faire au chaud, appareil photo retiré si possible — la monture revient à son point de départ."] =
                "Works both motors for one minute and checks three things: does the mount obey, does it stop when told to, and does it stay connected? An axis that doesn't stop is the sign of a power supply sagging under load. Do it indoors, with the camera removed if possible — the mount returns to its starting point.",
            ["✔  VÉRIFIER LE SUIVI (20 s)"] =
                "✔  CHECK TRACKING (20 s)",
            ["À faire avant chaque séance. Si le suivi n’est pas actif, vos étoiles seront des traits et rien d’autre ne marchera : ni le plate solve, ni le centrage, ni l’alignement."] =
                "Do this before every session. If tracking isn't active, your stars will be streaks and nothing else will work: not plate solving, not centring, not alignment.",
            ["🔋 Test normal (environ 3 min)"] =
                "🔋 Normal test (about 3 min)",
            ["🔥 Test DUR — moteurs rapides + caméra (environ 8 min)"] =
                "🔥 HARD test — fast motors + camera (about 8 min)",
            ["Le test dur pousse les moteurs à 3°/s pendant 5 secondes d’affilée, pendant que la caméra prend des photos en continu. C’est ce qui reproduit les conditions d’un alignement polaire — le moment où les pannes arrivent vraiment."] =
                "The hard test pushes the motors to 3°/s for 5 seconds in a row, while the camera takes photos continuously. This reproduces the conditions of a polar alignment — the moment when failures really happen.",
            ["✖  Arrêter le test"] =
                "✖  Stop the test",
            ["  Prêt ?  "] =
                "  Ready?  ",
            ["Le contrôle final avant de lancer une série. Faites-le une fois tout le reste réglé : il passe en revue le matériel, le suivi réellement actif, la netteté, et prend une photo d’essai."] =
                "The final check before starting a run. Do it once everything else is set: it reviews the equipment, whether tracking is really active, the sharpness, and takes a test photo.",
            ["🔎  VÉRIFICATION GÉNÉRALE"] =
                "🔎  FULL CHECK",
            ["Passe en revue tout ce qui doit être vrai avant de lancer une série : matériel, lieu, optique, ASTAP, disque, suivi réellement actif, et une photo d’essai. Environ 1 minute."] =
                "Reviews everything that must be true before starting a run: equipment, location, optics, ASTAP, disk, tracking really active, and a test photo. About 1 minute.",
            ["🔍  Réglage de la mise au point"] =
                "🔍  Focus adjustment",
            ["Tournez DOUCEMENT la molette de mise au point entre deux photos, et regardez le chiffre : plus il est PETIT, plus c’est net."] =
                "Turn the focus ring GENTLY between two photos, and watch the number: the SMALLER it is, the sharper the image.",
            ["Photo en cours…"] =
                "Taking photo…",
            ["✓  C’EST NET — TERMINER LE RÉGLAGE"] =
                "✓  IT'S SHARP — FINISH FOCUSING",
            ["📷  Mesure en cours…"] =
                "📷  Measuring…",
            ["Le télescope prend 3 photos pour situer précisément l’axe de la monture. Ne touchez à rien : les consignes s’afficheront ici dans environ une minute."] =
                "The telescope takes 3 photos to locate the mount's axis precisely. Don't touch anything: the instructions will appear here in about a minute.",
            ["En attente de la première photo…"] =
                "Waiting for the first photo…",
            ["✖  Annuler"] =
                "✖  Cancel",
            ["CE QUE ÇA DONNE SUR VOS POSES"] =
                "WHAT IT MEANS FOR YOUR EXPOSURES",
            ["À FAIRE EN PREMIER"] =
                "DO THIS FIRST",
            ["Vis du bas"] =
                "Bottom screw",
            ["(gauche-droite)"] =
                "(left-right)",
            ["Vis du haut"] =
                "Top screw",
            ["(monter-descendre)"] =
                "(up-down)",
            ["Les deux vis sont affichées en permanence. Commencez par celle entourée en jaune (la plus grosse erreur), tournez doucement, puis attendez quelques secondes : les chiffres se mettent à jour après chaque photo. Arrêtez-vous dès que le filé en pixels vous convient — inutile de chercher la perfection."] =
                "Both screws are always shown. Start with the one outlined in yellow (the biggest error), turn gently, then wait a few seconds: the numbers update after each photo. Stop as soon as the trailing in pixels suits you — no need to chase perfection.",
            ["Les mesures proviennent du plugin Three Point Polar Alignment (TPPA)."] =
                "Measurements come from the Three Point Polar Alignment (TPPA) plugin.",
            ["Mode Débutant — installé ✔"] =
                "Beginner Mode — installed ✔",
            ["Il n’y a presque rien à régler ici. Le plugin ajoute deux panneaux dans l’onglet Imagerie de N.I.N.A. : c’est là que tout se passe."] =
                "There is almost nothing to set up here. The plugin adds two panels to N.I.N.A.'s Imaging tab: that's where everything happens.",
            ["Où les trouver"] =
                "Where to find them",
            ["Onglet Imagerie, barre d’icônes en haut à droite : activez « Alignement polaire simplifié » (côté outils) et « Séquenceur simplifié ». Un panneau activé reste en place d’une session à l’autre ; vous pouvez le déplacer et l’agrandir à la souris."] =
                "Imaging tab, icon bar at the top right: enable “Simplified Polar Alignment” (tools side) and “Simplified Sequencer”. An enabled panel stays in place from one session to the next; you can move and resize it with the mouse.",
            ["L’ordre d’une soirée"] =
                "The order of an evening",
            ["1.  Alignement polaire simplifié, onglets de gauche à droite : Préparer (lieu, matériel), Mise au point, Aligner, puis « Prêt ? » pour le contrôle final."] =
                "1.  Simplified Polar Alignment, tabs from left to right: Prepare (location, equipment), Focus, Align, then “Ready?” for the final check.",
            ["2.  Séquenceur simplifié : choisir une cible, la pointer, régler le nombre de photos et la pose, puis le bouton vert."] =
                "2.  Simplified Sequencer: choose a target, slew to it, set the number of photos and the exposure, then the green button.",
            ["Ce qu’il faut à côté"] =
                "What you need alongside",
            ["•  Le plugin « Three Point Polar Alignment » (TPPA) pour l’alignement polaire — onglet Plugins > Disponibles."] =
                "•  The “Three Point Polar Alignment” (TPPA) plugin for polar alignment — Plugins tab > Available.",
            ["•  Un solveur astrométrique réglé dans N.I.N.A. (ASTAP et son catalogue d’étoiles) : il sert à l’alignement et au centrage des cibles."] =
                "•  A plate solver set up in N.I.N.A. (ASTAP and its star catalogue): it is used for alignment and for centring targets.",
            ["•  Facultatif : l’application gratuite ntfy sur votre téléphone, pour recevoir les alertes du séquenceur."] =
                "•  Optional: the free ntfy app on your phone, to receive the sequencer's alerts.",
            ["Les réglages des deux panneaux sont enregistrés dans le profil N.I.N.A. actif : un profil par instrument, et chacun garde les siens."] =
                "The settings of both panels are saved in the active N.I.N.A. profile: one profile per instrument, and each keeps its own.",
            ["Prêt à photographier ! Choisissez une cible (ou visez-la vous-même), réglez la série, puis appuyez sur le gros bouton."] =
                "Ready to shoot! Choose a target (or aim at it yourself), set up the run, then press the big button.",
            ["🧹 Nouvelle soirée — repartir à zéro (réglages conservés)"] =
                "🧹 New evening — start from scratch (settings kept)",
            ["📊 Revoir le bilan de la dernière série"] =
                "📊 Review the report of the last run",
            ["Actualiser les prévisions"] =
                "Refresh the forecast",
            ["1 · La cible"] =
                "1 · The target",
            ["Facultatif : sans cible choisie, les photos se prennent là où pointe le télescope."] =
                "Optional: with no target chosen, photos are taken wherever the telescope is pointing.",
            ["🔍 Chercher"] =
                "🔍 Search",
            ["Exemples : M31, M42, NGC 7000, Andromeda… puis Entrée"] =
                "Examples: M31, M42, NGC 7000, Andromeda… then Enter",
            ["🌌 Pas d’idée ? Proposer des cibles pour ce soir"] =
                "🌌 No idea? Suggest targets for tonight",
            ["🔭 Pointer le télescope sur la cible"] =
                "🔭 Slew the telescope to the target",
            ["⏹ Annuler le pointage (arrête le télescope)"] =
                "⏹ Cancel the slew (stops the telescope)",
            ["🏠 Ma fenêtre de ciel (balcon, terrasse, cour…)"] =
                "🏠 My sky window (balcony, terrace, courtyard…)",
            ["Vous ne voyez qu’un morceau du ciel ? Décrivez-le une fois : les suggestions, la recherche, le pointage et le lancement en tiendront compte. Directions en degrés d’azimut : 0 = nord, 90 = est, 180 = sud, 270 = ouest (la boussole d’un téléphone suffit). Placez-vous face à votre ouverture : bord gauche, puis bord droit."] =
                "Can you only see a piece of the sky? Describe it once: suggestions, search, slewing and starting will take it into account. Directions in degrees of azimuth: 0 = north, 90 = east, 180 = south, 270 = west (a phone compass is enough). Stand facing your opening: left edge, then right edge.",
            ["Tenir compte de ma fenêtre de ciel"] =
                "Take my sky window into account",
            ["Décoché = ciel dégagé de partout (comme en rase campagne)"] =
                "Unchecked = clear sky all around (as in open countryside)",
            ["Bord gauche (azimut, degrés)"] =
                "Left edge (azimuth, degrees)",
            ["Bord droit (azimut, degrés)"] =
                "Right edge (azimuth, degrees)",
            ["Hauteur minimale visible (degrés)"] =
                "Minimum visible altitude (degrees)",
            ["Hauteur maximale visible (degrés)"] =
                "Maximum visible altitude (degrees)",
            ["2 · La série de photos"] =
                "2 · The photo run",
            ["Nombre de photos"] =
                "Number of photos",
            ["Plus il y en a, plus l’image finale sera propre"] =
                "The more there are, the cleaner the final image",
            ["30 s est un bon départ avec un suivi correct"] =
                "30 s is a good start with decent tracking",
            ["Gain / ISO"] =
                "Gain / ISO",
            ["Vide = garder le réglage actuel de la caméra"] =
                "Empty = keep the camera's current setting",
            ["Dithering (décaler un peu entre les photos)"] =
                "Dithering (shift slightly between photos)",
            ["Améliore l’empilement. Nécessite le guidage — ignoré sinon"] =
                "Improves stacking. Requires guiding — ignored otherwise",
            ["Retournement au méridien automatique"] =
                "Automatic meridian flip",
            ["Si la cible passe plein sud, la monture se retourne toute seule"] =
                "If the target crosses due south, the mount flips by itself",
            ["Centrage précis au démarrage"] =
                "Precise centring at start",
            ["La cible est recalée pile au centre (analyse d’image) avant la 1ʳᵉ photo — cible choisie et monture requises"] =
                "The target is placed dead centre (image analysis) before the 1st photo — chosen target and mount required",
            ["Darks à la fin de la série"] =
                "Darks at the end of the run",
            ["On vous demandera de couvrir le télescope, puis les images de calibration s’enchaînent toutes seules"] =
                "You'll be asked to cover the telescope, then the calibration frames run by themselves",
            ["🌙 Laisser tourner sans surveiller"] =
                "🌙 Let it run unattended",
            ["Ces options ajoutent à votre série de vraies instructions du séquenceur de N.I.N.A. Elles servent surtout si vous partez dormir."] =
                "These options add real N.I.N.A. sequencer instructions to your run. They are mostly useful if you go to bed.",
            ["Reposer le mode de lecture au départ"] =
                "Reapply the readout mode at start",
            ["N.I.N.A. ne l’envoie qu’à la connexion de la caméra. Si quelque chose l’a changé depuis, la nuit entière peut sortir en 8 bits sans le moindre message. Laissez coché."] =
                "N.I.N.A. only sends it when the camera connects. If something has changed it since, the whole night can come out in 8 bits without a single message. Leave it checked.",
            ["Refroidir avant, réchauffer après"] =
                "Cool down before, warm up after",
            ["Descente progressive sur 5 minutes, remontée idem à la fin. Décoché = vous le faites à la main, comme aujourd’hui."] =
                "Gradual cool-down over 5 minutes, same for the warm-up at the end. Unchecked = you do it by hand, as you do today.",
            ["Température visée (°C) — la même que vos darks"] =
                "Target temperature (°C) — the same as your darks",
            ["Arrêter quand la cible descend trop bas"] =
                "Stop when the target gets too low",
            ["Près de l’horizon, on photographie à travers beaucoup plus d’atmosphère : les images ne valent plus grand-chose."] =
                "Near the horizon, you shoot through much more atmosphere: the images are no longer worth much.",
            ["Hauteur minimale (degrés)"] =
                "Minimum altitude (degrees)",
            ["Recentrer si la monture dérive"] =
                "Recentre if the mount drifts",
            ["Sans autoguidage, la cible s’échappe lentement du cadre. N.I.N.A. mesure l’écart par analyse d’image et recentre au-delà du seuil."] =
                "Without autoguiding, the target slowly slips out of the frame. N.I.N.A. measures the offset by image analysis and recentres beyond the threshold.",
            ["Dérive tolérée (minutes d’arc)"] =
                "Tolerated drift (arcminutes)",
            ["Vérifier toutes les N photos (en parallèle, sans ralentir)"] =
                "Check every N photos (in parallel, without slowing down)",
            ["Alerte « problème » au-delà de (minutes d’arc)"] =
                "“Problem” alert beyond (arcminutes)",
            ["Parquer la monture à la fin"] =
                "Park the mount at the end",
            ["Elle se remet en position repos toute seule une fois la série terminée."] =
                "It returns to its rest position by itself once the run is finished.",
            ["Laissez un champ vide pour garder le réglage habituel. Ces valeurs sont mémorisées."] =
                "Leave a field empty to keep the usual setting. These values are remembered.",
            ["Dithering : toutes les X photos"] =
                "Dithering: every X photos",
            ["Nombre de darks"] =
                "Number of darks",
            ["📱 Alertes sur le téléphone (en option)"] =
                "📱 Phone alerts (optional)",
            ["À régler une seule fois : soyez prévenu au chaud — série lancée, photo douteuse, série terminée"] =
                "Set up just once: get notified while staying warm — run started, doubtful photo, run finished",
            ["Une seule fois : installez l’application gratuite « ntfy » (Android ou iPhone), ouvrez-la, « Ajouter un abonnement », et tapez exactement le nom de canal ci-dessous. C’est tout."] =
                "Just once: install the free “ntfy” app (Android or iPhone), open it, “Add subscription”, and type exactly the channel name below. That's all.",
            ["Nom du canal"] =
                "Channel name",
            ["Gardez ce nom pour vous : quiconque le connaît peut lire vos alertes (elles passent par le service public ntfy.sh)."] =
                "Keep this name to yourself: anyone who knows it can read your alerts (they go through the public ntfy.sh service).",
            ["Activer les alertes"] =
                "Enable alerts",
            ["Envoyées seulement quand la situation change — pas à chaque photo"] =
                "Sent only when the situation changes — not for every photo",
            ["📨 Envoyer une notification d’essai"] =
                "📨 Send a test notification",
            ["Le bouton LANCER fabrique une vraie séquence dans le séquenceur avancé de N.I.N.A. et la lance : les photos sont enregistrées comme d’habitude, dans le dossier d’images de N.I.N.A."] =
                "The START button builds a real sequence in N.I.N.A.'s advanced sequencer and starts it: photos are saved as usual, in N.I.N.A.'s image folder.",
            ["Finir après celle-ci"] =
                "Finish after this one",
            ["Vous pouvez laisser tourner : tout est automatique. Le verdict compare chaque photo aux meilleures de la série : au moindre doute (netteté en baisse, étoiles qui disparaissent), il passe à l’orange."] =
                "You can let it run: everything is automatic. The verdict compares each photo with the best of the run: at the slightest doubt (sharpness dropping, stars disappearing), it turns orange.",
            ["Voir le détail dans le séquenceur avancé"] =
                "See details in the advanced sequencer",
            ["📊 Générer le bilan provisoire (état actuel)"] =
                "📊 Generate the interim report (current state)",
            ["🌡️ C’est quoi, les darks ?"] =
                "🌡️ What are darks?",
            ["Des photos prises dans le noir complet, avec exactement les mêmes réglages que vos photos. Elles enregistrent le « bruit » propre à votre capteur, que le logiciel d’empilement (Siril, DeepSkyStacker…) soustraira ensuite de vos images. Résultat : un fond de ciel bien plus propre.\n\n1. Mettez le bouchon sur le télescope (ou couvrez-le complètement)\n2. Ne touchez à rien d’autre\n3. Cliquez sur le bouton — et retournez au chaud, le téléphone vous préviendra"] =
                "Photos taken in complete darkness, with exactly the same settings as your photos. They record the “noise” specific to your sensor, which the stacking software (Siril, DeepSkyStacker…) will then subtract from your images. Result: a much cleaner sky background.  1. Put the cap on the telescope (or cover it completely) 2. Don't touch anything else 3. Click the button — and go back inside, your phone will notify you",
            ["🌡️  TÉLESCOPE COUVERT — LANCER LES DARKS"] =
                "🌡️  TELESCOPE COVERED — START THE DARKS",
            ["Non merci — terminer sans darks"] =
                "No thanks — finish without darks",
            ["📂 Ouvrir le dossier des photos"] =
                "📂 Open the photo folder",
            ["📊  Ouvrir le bilan de la nuit"] =
                "📊  Open the night's report",
            ["Prochaine étape : empilez vos photos avec un logiciel gratuit comme Siril ou DeepSkyStacker pour révéler votre image finale."] =
                "Next step: stack your photos with free software such as Siril or DeepSkyStacker to reveal your final image.",
            ["↩  Préparer une nouvelle série"] =
                "↩  Prepare a new run",
            ["🧹 Nouvelle session — tout remettre à zéro (réglages conservés)"] =
                "🧹 New session — reset everything (settings kept)",
            ["Ma soirée — Mode Débutant"] =
                "My evening — Beginner Mode",
            ["Ma soirée"] =
                "My evening",
            ["LES ÉTAPES DE LA SOIRÉE"] =
                "THE STEPS OF THE EVENING",
            ["↺  Nouvelle soirée (tout reprendre)"] =
                "↺  New evening (start over)",
            ["Oublie les étapes que vous avez passées ce soir."] =
                "Forgets the steps you went through tonight.",
            ["←  Revenir à l’étape en cours"] =
                "←  Back to the current step",
            ["CAMÉRA"] =
                "CAMERA",
            ["Changer de caméra"] =
                "Change camera",
            ["MONTURE"] =
                "MOUNT",
            ["Changer de monture"] =
                "Change mount",
            ["Fermer"] =
                "Close",
            ["Votre appareil n’est pas dans la liste ? Chercher à nouveau"] =
                "Your device isn't in the list? Search again",
            ["Le choix est retenu dans le profil N.I.N.A. pour les prochaines soirées."] =
                "The choice is saved in the N.I.N.A. profile for the next evenings.",
            ["Sélection de l'appareil…"] =
                "Selecting the device…",
            ["La caméra est connectée : N.I.N.A. ne cherche pas d'autres appareils pendant ce temps. « Chercher à nouveau » la déconnecte d'abord."] =
                "The camera is connected: N.I.N.A. does not look for other devices meanwhile. \"Search again\" disconnects it first.",
            ["La monture est connectée : N.I.N.A. ne cherche pas d'autres appareils pendant ce temps. « Chercher à nouveau » la déconnecte d'abord."] =
                "The mount is connected: N.I.N.A. does not look for other devices meanwhile. \"Search again\" disconnects it first.",
            ["DURÉE DE CHAQUE PHOTO DE RÉGLAGE (secondes)"] =
                "DURATION OF EACH ADJUSTMENT PHOTO (seconds)",
            ["2 s conviennent presque toujours. Montez à 4 ou 5 si aucune étoile n’apparaît."] =
                "2 s is almost always fine. Go up to 4 or 5 if no star appears.",
            ["NETTETÉ — plus c’est petit, plus c’est net"] =
                "SHARPNESS — the smaller, the sharper",
            ["ERREUR TOTALE"] =
                "TOTAL ERROR",
            ["Chercher"] =
                "Search",
            ["Le nom d’un objet du ciel : M31, NGC 7000, Orion Nebula… puis Entrée."] =
                "The name of a sky object: M31, NGC 7000, Orion Nebula… then Enter.",
            ["Pas d’idée ? Proposer les meilleures cibles de ce soir"] =
                "No idea? Suggest tonight's best targets",
            ["NOMBRE DE PHOTOS"] =
                "NUMBER OF PHOTOS",
            ["TEMPS DE POSE (secondes)"] =
                "EXPOSURE TIME (seconds)",
            ["DERNIÈRE PHOTO"] =
                "LAST PHOTO",
            ["Éteint = c’est vous qui tournez la monture à la main entre les photos."] =
                "Off = you turn the mount by hand between photos.",
            ["Allumé = mesurer là où pointe le télescope. Éteint = le télescope va d’abord à son point de départ."] =
                "On = measure where the telescope is pointing. Off = the telescope goes to its starting point first.",
            ["Plus serré (plus long à obtenir)"] =
                "Tighter (takes longer to reach)",
            ["Plus large (plus vite fini)"] =
                "Looser (finished sooner)",
            ["Précision visée (minutes d’arc)"] =
                "Target accuracy (arcminutes)",
            ["Sous ce seuil, l’alignement est considéré réussi et s’arrête tout seul. Inutile de viser plus serré que nécessaire."] =
                "Below this threshold, the alignment is considered successful and stops by itself. No need to aim tighter than necessary.",
            ["Les suggestions, la recherche, le pointage et le lancement en tiennent compte. Éteint = ciel dégagé de partout."] =
                "Suggestions, search, slewing and starting take it into account. Off = clear sky all around.",
            ["Bord gauche (azimut, °)"] =
                "Left edge (azimuth, °)",
            ["Bord droit (azimut, °)"] =
                "Right edge (azimuth, °)",
            ["Hauteur minimale (°)"] =
                "Minimum altitude (°)",
            ["Hauteur maximale (°)"] =
                "Maximum altitude (°)",
            ["Azimut : 0 = nord, 90 = est, 180 = sud, 270 = ouest (la boussole d’un téléphone suffit). Placez-vous face à votre ouverture : bord gauche, puis bord droit."] =
                "Azimuth: 0 = north, 90 = east, 180 = south, 270 = west (a phone compass is enough). Stand facing your opening: left edge, then right edge.",
            ["Vide = garder le réglage actuel de la caméra."] =
                "Empty = keep the camera's current setting.",
            ["On vous demandera de couvrir le télescope, puis les images de calibration s’enchaînent toutes seules."] =
                "You'll be asked to cover the telescope, then the calibration frames run by themselves.",
            ["Améliore l’empilement. Nécessite le guidage — ignoré sinon."] =
                "Improves stacking. Requires guiding — ignored otherwise.",
            ["La cible est recalée pile au centre (analyse d’image) avant la 1ʳᵉ photo — cible choisie et monture requises."] =
                "The target is placed dead centre (image analysis) before the 1st photo — chosen target and mount required.",
            ["Elle se remet en position de repos toute seule une fois la série terminée."] =
                "It returns to its rest position by itself once the run is finished.",
            ["RANGER LE MATÉRIEL"] =
                "PACK UP THE EQUIPMENT",
            ["Réessayer de parquer"] =
                "Retry parking",
            ["LE CIEL CETTE NUIT"] =
                "THE SKY TONIGHT",
            ["jour"] =
                "day",
            ["crépuscule"] =
                "twilight",
            ["nuit noire"] =
                "full night",
            ["nuages"] =
                "clouds",
            ["MÉTÉO"] =
                "WEATHER",
            ["TOUT EST PRÊT ?"] =
                "ALL SET?",
            ["Fermer cette fenêtre ne ferme pas N.I.N.A. — elle se rouvre depuis les deux panneaux."] =
                "Closing this window does not close N.I.N.A. — you can reopen it from either panel.",
            ["Animations"] =
                "Animations",
            ["Toujours au-dessus"] =
                "Always on top",
            ["Ouvrir au démarrage de N.I.N.A."] =
                "Open when N.I.N.A. starts",
            ["Cliquer : rouvrir « Ma soirée ». Glisser : déplacer."] =
                "Click: reopen “My evening”. Drag: move.",
            ["MA SOIRÉE"] =
                "MA SOIRÉE",
            ["Ne plus afficher ce rappel"] =
                "Don't show this reminder again",
            ["connectée"] =
                "connected",
            ["Monture : "] =
                "Mount: ",
            ["darks pris"] =
                "darks taken",
            ["photos prises"] =
                "photos taken",
            ["ÉTAPE "] =
                "STEP ",
            [" SUR 6"] =
                " OF 6",
            [" à "] =
                " to ",
            ["midi"] =
                "noon",
            [" h à "] =
                " h to ",
            ["\n(Les "] =
                "\n(The ",
            ["′ à "] =
                "′ at ",
            ["nord"] =
                "north",
            ["est"] =
                "east",
            ["sud"] =
                "south",
            ["ouest"] =
                "west",
            ["croissante"] =
                "waxing",
            // --- 0.9.2 : veille du suivi et arrêt du test de charge
            ["⚠ Le suivi de la monture est coupé — TPPA le coupe à la fin de l'alignement. Cliquez sur « ▶ Remettre le suivi » ; sinon il sera remis au prochain centrage ou au lancement de la séquence."] =
                "⚠ Mount tracking is off — TPPA switches it off when the alignment ends. Click “▶ Resume tracking”; otherwise it will be turned back on at the next centring or when the sequence starts.",
            ["⛔ TEST INTERROMPU : LA MONTURE A REFUSÉ L'ORDRE D'ARRÊT"] =
                "⛔ TEST ABORTED: THE MOUNT REFUSED THE STOP COMMAND",
            ["Le test s'est arrêté aussitôt et a redemandé l'arrêt des deux axes. Regardez la monture : "] =
                "The test stopped at once and asked both axes to stop again. Look at the mount: ",
            ["si elle bouge encore, coupez son alimentation. Pistes : liaison série ou USB, pilote ASCOM, alimentation."] =
                "if it is still moving, cut its power. Leads: serial or USB link, ASCOM driver, power supply.",
            ["Un axe a continué de bouger APRÈS l'ordre d'arrêt ("] =
                "An axis kept moving AFTER the stop command (",
            ["Le test s'est interrompu aussitôt, par sécurité, et a redemandé l'arrêt des deux axes."] =
                "The test aborted at once, for safety, and asked both axes to stop again.",
            ["axe 1 (ascension droite)"] =
                "axis 1 (right ascension)",
            ["axe 2 (déclinaison)"] =
                "axis 2 (declination)",
            ["ORDRE D'ARRET REFUSE — "] =
                "STOP COMMAND REFUSED — ",
            [" | ordre de mouvement refuse : "] =
                " | move command refused: ",
            ["Ordre d'arrêt refusé pendant le "] =
                "Stop command refused during ",
            ["TEST INTERROMPU : "] =
                "TEST ABORTED: ",
            [" : encore "] =
                ": still ",
            ["″/s plusieurs secondes après l'arrêt, pour un seuil de "] =
                "″/s several seconds after the stop, for a threshold of ",
            ["TEST INTERROMPU : la monture bouge encore apres l'ordre d'arret — "] =
                "TEST ABORTED: the mount is still moving after the stop command — ",
            ["Ordre d'arrêt refusé à la fin du test — "] =
                "Stop command refused at the end of the test — ",
        };
    }
}
