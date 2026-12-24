using System.Collections.Generic;

namespace ModeDebutant {

    public static partial class Anglais {
        /// <summary>Arrêts vérifiés, matériel occupé, fins de série honnêtes, vie privée.</summary>
        private static void AjouterSurete() {
            Ajouter(new Dictionary<string, string> {
                // Arrêt de la monture
                ["❌ La monture BOUGE ENCORE malgré l'ordre d'arrêt. Coupez son alimentation maintenant."] =
                    "❌ The mount is STILL MOVING despite the stop command. Switch off its power now.",
                ["⚠ Impossible de vérifier que la monture s'est arrêtée (liaison perdue ?). Allez la regarder : si elle bouge, coupez son alimentation."] =
                    "⚠ Unable to check that the mount has stopped (connection lost?). Go and look at it: if it is moving, switch off its power.",
                ["⏹ Annulation du pointage… Vérification que la monture s'arrête bien."] =
                    "⏹ Cancelling the slew… Checking that the mount really stops.",
                ["⏹ Trop long : arrêt de la monture, puis vérification…"] =
                    "⏹ Taking too long: stopping the mount, then checking…",
                ["Vérification que la monture est arrêtée"] = "Checking that the mount has stopped",
                ["⏹ Arrêt de la monture, puis vérification qu'elle ne bouge plus…"] =
                    "⏹ Stopping the mount, then checking that it no longer moves…",
                ["⚠ Matériel déconnecté, mais la monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation, puis remettez le bouchon."] =
                    "⚠ Equipment disconnected, but the mount did not confirm that tracking stopped: it may still be turning, very slowly. Switch off its power, then put the cap back on.",
                ["liaison perdue pendant le contrôle de l'arrêt : allez vérifier que la monture ne bouge plus"] =
                    "connection lost while checking the stop: go and check that the mount is no longer moving",
                ["la monture bouge encore après l'interruption du test"] = "the mount is still moving after the test was interrupted",
                ["Arret verifie apres l'interruption"] = "Stop verified after the interruption",
                ["arrêt impossible à vérifier : "] = "unable to check the stop: ",
                ["le séquenceur avancé de N.I.N.A."] = "N.I.N.A.'s advanced sequencer",
                ["une autre fonction de N.I.N.A. qui se sert de la caméra"] = "another N.I.N.A. feature that is using the camera",
                ["⚠ La monture et la caméra servent déjà à : "] = "⚠ The mount and camera are already in use by: ",
                [". Attendez la fin, ou arrêtez d'abord."] = ". Wait for it to finish, or stop it first.",
                ["la prise des darks"] = "the dark frames",
                ["la prise des flats"] = "the flat frames",
                ["la série de photos"] = "the photo series",
                ["le pointage du télescope"] = "the telescope pointing",
                ["la photo d'essai avant les darks"] = "the test shot before the darks",
                ["l'arrêt de la monture (quelques secondes)"] = "the mount stopping (a few seconds)",
                ["⚠ La monture n'a pas confirmé la fin du suivi : elle tourne peut-être encore, très lentement. Coupez son alimentation avant de la laisser seule."] = "⚠ The mount did not confirm that tracking is off: it may still be turning, very slowly. Switch off its power before leaving it alone.",
                ["🔭 Monture arrêtée, et suivi du ciel coupé."] = "🔭 Mount stopped, sky tracking off.",
                [" Elle n'est pas parquée : l'étape « Ranger » de « Ma soirée » peut le faire."] = " It is not parked: the “Pack up” step of “My evening” can do it.",
                ["Monture a verifier"] = "Check the mount",
                ["⚠ La monture n'a pas confirmé son parcage. "] = "⚠ The mount did not confirm that it is parked. ",
                ["Son suivi du ciel est coupé. "] = "Its sky tracking is off. ",
                ["Elle n'a pas confirmé la fin du suivi du ciel : coupez son alimentation avant de la laisser seule. "] =
                    "It did not confirm that sky tracking is off: switch off its power before you leave it alone. ",
                ["❌ Les photos ne s'enregistrent plus : "] = "❌ Photos are no longer being saved: ",
                [" fichiers manquent. "] = " files are missing. ",
                ["Photos non enregistrees"] = "Photos not saved",
                ["Vérifiez la place libre sur le disque, puis le dossier des images dans N.I.N.A. (Options > Imagerie) : clé débranchée, dossier réseau coupé ?"] = "Check the free disk space, then the image folder in N.I.N.A. (Options > Imaging): USB drive unplugged, network folder offline?",
                [" photo(s) et "] = " photo(s) and ",
                [" dark(s)"] = " dark(s)",
                [" photo(s)"] = " photo(s)",
                ["❌ Pris, mais PAS enregistrés sur le disque : "] = "❌ Taken, but NOT saved to disk: ",
                ["❌ Des photos manquent sur le disque"] = "❌ Some photos are missing from the disk",
                ["Sur le disque : "] = "On disk: ",
                ["⚠ La monture est en train de s'arrêter. Réessayez dans quelques secondes."] = "⚠ The mount is stopping. Try again in a few seconds.",
                ["Déplacement vers la cible, sans vérification · "] = "Move to the target, not verified · ",
                ["Une séquence que vous avez préparée est ouverte dans le séquenceur avancé : elle va être REMPLACÉE. Enregistrez-la d'abord si vous y tenez."] = "A sequence you prepared is open in the advanced sequencer: it will be REPLACED. Save it first if you want to keep it.",
                ["l'alignement polaire"] = "the polar alignment",
                ["le test de la monture"] = "the mount test",
                ["la vérification générale"] = "the general check",
                ["la mise au point"] = "focusing",
                ["le déparquage de la monture"] = "the mount unparking",
                ["le rangement du matériel"] = "packing up the equipment",
                ["le changement de matériel"] = "the equipment change",
                ["⚠ Un test de la monture est en cours : attendez qu'il se termine avant la mise au point."] = "⚠ A mount test is running: wait for it to finish before focusing.",
                ["⚠ La mise au point est en cours et se sert de la caméra. Terminez-la d'abord."] = "⚠ Focusing is in progress and is using the camera. Finish it first.",
                ["⛔ ARRÊT DE LA MONTURE NON VÉRIFIÉ"] = "⛔ MOUNT STOP NOT VERIFIED",
                ["Regardez la monture : si elle bouge encore, coupez son alimentation."] = "Look at the mount: if it is still moving, switch off its power.",
                ["Absent, mais N.I.N.A. est réglé sur un autre solveur : c'est lui qui servira."] = "Missing, but N.I.N.A. is set to another solver, which will be used.",
                ["La monture ne suit pas le ciel. Le suivi se remettra en marche au lancement de la série, ou tout de suite avec ce bouton."] = "The mount is not tracking the sky. Tracking will start again when you launch the series, or right now with this button.",
                ["⚠ La caméra n'a pas confirmé la fin de son réchauffement : elle est peut-être encore froide. Regardez-la dans N.I.N.A. (Équipement > Caméra) avant de la débrancher."] = "⚠ The camera did not confirm the end of its warm-up: it may still be cold. Check it in N.I.N.A. (Equipment > Camera) before unplugging it.",
                ["Camera a verifier"] = "Check the camera",
                ["⚠ La caméra connectée est encore froide : la débrancher d'un coup la brusquerait. Cliquez encore une fois pour le faire quand même."] = "⚠ The connected camera is still cold: disconnecting it suddenly would be rough on it. Click once more to do it anyway.",
                ["Votre vie privée"] = "Your privacy",
                ["Météo et nom de la ville par Internet"] = "Weather and town name from the Internet",
                ["Votre position est envoyée arrondie à une dizaine de kilomètres, à open-meteo.com (météo) et bigdatacloud.net (ville). Décochez pour ne rien envoyer : tout le reste continue de marcher."] = "Your position is sent rounded to about ten kilometres, to open-meteo.com (weather) and bigdatacloud.net (town). Untick to send nothing: everything else keeps working.",
            });
        }
    }
}
