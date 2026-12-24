using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Image.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>La dernière photo : vignette et étoiles.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Vignette de la dernière photo prise
        //
        // ⚠ PIÈGE DE N.I.N.A. — c'est ce qui rendait la vignette toute noire.
        //
        // Une photo d'astronomie brute est presque entièrement noire : les
        // étoiles n'occupent qu'une minuscule partie de l'échelle de
        // luminosité. Pour qu'elle devienne regardable, il faut l'« étirer »
        // (redistribuer les niveaux). N.I.N.A. le fait pour son propre écran.
        //
        // Mais son code (ImageControlVM.ProcessAndUpdateImage, vérifié par
        // décompilation) fait ceci :
        //
        //     var etiree = await ProcessImage(brute, ...);      // version étirée
        //     ImagePrepared?.Invoke(..., RenderedImage = brute) // ← il nous
        //                                                       //   donne la BRUTE
        //     RenderedImage = etiree;                           // et garde
        //                                                       // l'étirée pour lui
        //
        // Autrement dit : l'événement auquel nous sommes abonnés transmet
        // l'image AVANT étirement, quels que soient les réglages. Ce n'est pas
        // une erreur de notre côté, et aucun réglage de N.I.N.A. n'y change
        // quoi que ce soit. La seule solution est de refaire l'étirement
        // nous-mêmes — avec exactement les mêmes réglages, pour obtenir la
        // même image que celle qu'affiche N.I.N.A.
        // ------------------------------------------------------------------

        /// <summary>La dernière image capturée, étirée et prête à afficher.</summary>
        public ImageSource DerniereImage { get; private set; }

        // Garde-fou : une seule préparation de vignette à la fois. Étirer une
        // image de 12 mégapixels prend un moment ; si les photos arrivent plus
        // vite, on saute simplement celles de trop.
        private bool vignetteEnCours;

        private async void QuandImagePrete(object sender, ImagePreparedEventArgs e) {
            var rendu = e?.RenderedImage;
            if (rendu == null) { return; }

            // Note : ne PAS filtrer sur DockableVM.IsVisible. Ce drapeau ne dit
            // pas « le panneau est à l'écran » — N.I.N.A. le met à true au
            // chargement de la disposition pour tous les panneaux enregistrés
            // (y compris masqués) et ne le repasse à false qu'à la fermeture
            // explicite du panneau. Un panneau activé en cours de session peut
            // rester à false. Le test ci-dessous suffit de toute façon : ces
            // deux modes ne se lancent que depuis ce panneau.

            // On ne prépare la vignette que quand le panneau l'affiche :
            // pendant le réglage de la mise au point, ou pendant l'alignement.
            // Le reste du temps, ce serait du calcul pour rien.
            if (!modeReglage && phase == Phase.Attente) { return; }

            if (!vignetteEnCours) {
                vignetteEnCours = true;
                try {
                    var affichable = await AideImage.PreparerVignette(rendu, profileService);
                    if (affichable != null) {
                        DerniereImage = affichable;
                        RaisePropertyChanged(nameof(DerniereImage));
                    }
                } catch (Exception ex) {
                    // La vignette est un confort : si elle échoue, elle ne doit
                    // jamais perturber l'alignement lui-même
                    ErreurIgnoree.Noter("préparer la vignette de l'alignement", ex);
                } finally {
                    vignetteEnCours = false;
                }
            }

            // Et on compte les étoiles sur cette photo (en tâche de fond)
            CompterEtoiles(rendu);
        }


        // ------------------------------------------------------------------
        // Comptage des étoiles : un bon indicateur de qualité
        // (mise au point, nuages, buée...)
        // ------------------------------------------------------------------

        // Garde-fou : une seule analyse à la fois (si les photos arrivent
        // plus vite que l'analyse, on saute simplement celles de trop)
        private bool comptageEnCours;

        // Quand a-t-on lancé la dernière détection d'étoiles COMPLÈTE ?
        //
        // Pourquoi la limiter : TPPA capture ses photos avec « detectStars:
        // false », donc N.I.N.A. ne calcule jamais l'analyse pour elles, et
        // nous devons la faire nous-mêmes — sur 11,7 millions de pixels. Or
        // au même instant, TPPA envoie exactement la même image au solveur
        // astrométrique, qui y cherche lui aussi les étoiles. On dupliquerait
        // le travail le plus lourd de la soirée, à chaque photo, en x64 émulé
        // sur ARM, pendant que le solveur en a besoin.
        //
        // Une fois toutes les 25 secondes suffit largement : cette information
        // sert à voir que les étoiles sont toujours là, pas à suivre chaque
        // cliché. En mode réglage de la mise au point, c'est une autre méthode
        // qui s'en charge (AnalyserPhotoReglage), sur chaque photo — là, c'est
        // tout l'intérêt.
        private DateTime dernierComptageComplet = DateTime.MinValue;
        private static readonly TimeSpan IntervalleComptageComplet = TimeSpan.FromSeconds(25);

        private async void CompterEtoiles(IRenderedImage rendu) {
            if (comptageEnCours || phase == Phase.Attente) { return; }
            comptageEnCours = true;
            try {
                // Si N.I.N.A. a déjà analysé cette image, on réutilise le
                // résultat : c'est gratuit, donc jamais limité
                var analyse = rendu.RawImageData?.StarDetectionAnalysis;

                if (analyse == null || analyse.DetectedStars <= 0) {
                    // Sinon il faut lancer le détecteur officiel nous-mêmes.
                    // C'est l'opération coûteuse : on l'espace.
                    if (DateTime.UtcNow - dernierComptageComplet < IntervalleComptageComplet) { return; }
                    dernierComptageComplet = DateTime.UtcNow;
                }
                // Toujours par ici, même quand N.I.N.A. a déjà compté : c'est ce
                // passage qui retire les fausses étoiles du grain. Sans lui,
                // objectif bouché, on annonçait « ⭐ 38 étoiles ».
                analyse = await AideImage.CompterEtoiles(rendu);

                if (analyse != null) {
                    int n = analyse.DetectedStars;
                    if (n > 0) {
                        NbEtoilesTexte = "⭐ " + n + (n > 1 ? Langue.T(" étoiles") : Langue.T(" étoile"));

                        // La netteté (HFR) : taille moyenne des étoiles sur la
                        // photo. Plus le chiffre est PETIT, plus c'est net.
                        // (La bonne valeur dépend de votre matériel : ce qui
                        // compte, c'est qu'elle ne grimpe pas.)
                        double hfr = analyse.HFR;
                        if (!double.IsNaN(hfr) && hfr > 0) {
                            NbEtoilesTexte += Langue.T("   ·   Netteté (HFR) : ") + hfr.ToString("0.0", Langue.Culture) + Langue.T(" (petit = net)");
                        }
                    } else {
                        NbEtoilesTexte = Langue.T("⚠ Aucune étoile détectée — mise au point ? nuages ?");
                    }
                    RaisePropertyChanged(nameof(NbEtoilesTexte));
                }
            } catch (Exception ex) {
                // Le comptage est un bonus : s'il échoue, il ne doit
                // jamais perturber l'alignement lui-même
                ErreurIgnoree.Noter("compter les étoiles pendant l'alignement", ex);
            } finally {
                comptageEnCours = false;
            }
        }

        /// <summary>Résumé du comptage d'étoiles de la dernière photo.</summary>
        public string NbEtoilesTexte { get; private set; } = "";
    }
}
