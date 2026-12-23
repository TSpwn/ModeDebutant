using NINA.Core.Enum;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant {

    /// <summary>
    /// Outillage commun aux deux panneaux pour fabriquer la vignette de la
    /// dernière photo.
    ///
    /// ⚠ POURQUOI CE FICHIER EXISTE — le piège central de N.I.N.A.
    ///
    /// Une photo d'astronomie brute est presque entièrement noire : les étoiles
    /// n'occupent qu'une minuscule partie de l'échelle de luminosité. Pour la
    /// rendre regardable, il faut l'« étirer » (redistribuer les niveaux).
    ///
    /// N.I.N.A. le fait pour son propre écran, mais ne nous donne pas le
    /// résultat. Vérifié par décompilation de `ImageControlVM.ProcessAndUpdateImage`
    /// (N.I.N.A. 3.2.0.9001) :
    ///
    ///     var etiree = await ProcessImage(brute, parameters, ct);
    ///     ImagePrepared?.Invoke(this, new ImagePreparedEventArgs {
    ///         RenderedImage = brute,          // ← la BRUTE part dans l'événement
    ///         Parameters = parameters });
    ///     RenderedImage = etiree;             // l'étirée reste pour son écran
    ///
    /// L'événement transmet donc TOUJOURS l'image avant étirement, quels que
    /// soient les réglages du profil ou le PrepareImageParameters de la capture.
    /// Aucun réglage n'y change rien, et `GetThumbnail()` non plus (il se
    /// contente de réduire `Image`, donc noir aussi). La seule issue est de
    /// refaire l'étirement soi-même.
    ///
    /// Le débayerisage, lui, a bien lieu AVANT l'événement : l'image reçue est
    /// déjà en couleur.
    /// </summary>
    public static class AideImage {

        /// <summary>
        /// Le nombre d'étoiles d'une photo et leur taille (HFR). Le résultat est
        /// repris tel quel si N.I.N.A. a déjà compté : c'est gratuit.
        /// </summary>
        public static async Task<IStarDetectionAnalysis> CompterEtoiles(IRenderedImage rendu, CancellationToken jeton = default) {
            var analyse = rendu?.RawImageData?.StarDetectionAnalysis;
            if (rendu == null) { return null; }
            if (analyse == null || analyse.DetectedStars <= 0) {
                var compte = await HorsEcran(rendu, () => rendu.DetectStars(false, StarSensitivityEnum.Normal, NoiseReductionEnum.None, jeton), jeton);
                analyse = compte?.RawImageData?.StarDetectionAnalysis;
            }
            if (analyse == null || analyse.DetectedStars <= 0) { return analyse; }
            var brute = rendu.RawImageData;
            return await Task.Run(() => SansLeGrain(analyse, brute?.Data?.FlatArray, brute?.Properties?.Width ?? 0, brute?.Properties?.IsBayered ?? false), jeton);
        }

        // Une étoile dépasse nettement du grain de la photo. Mesuré dans
        // N.I.N.A. 3.2 : fausses étoiles d'une photo noire, 1,0 à 1,4 fois le
        // grain ; vraies étoiles, même sous les nuages, 7 fois et plus. (Une
        // caméra noir et blanc n'a pas ses couleurs mélangées, ce qui lisse le
        // grain : on y demande davantage.)
        private const double GrainCouleur = 3, GrainNoirEtBlanc = 5;
        // Très floue, une vraie étoile s'étale et ne dépasse presque plus : on la garde
        private const double HfrTresFlou = 5;

        /// <summary>
        /// Retire du compte les fausses étoiles. Télescope couvert, N.I.N.A.
        /// en « voit » jusqu'à une quarantaine dans le seul grain de la photo :
        /// on aurait dit « photo validée » avec le bouchon, et « le bouchon
        /// n'est pas en place » alors qu'il y est.
        /// </summary>
        public static IStarDetectionAnalysis SansLeGrain(IStarDetectionAnalysis analyse, ushort[] pixels, int largeur, bool couleur) {
            var liste = analyse?.StarList;
            // Un autre détecteur (plugin) peut ne pas donner ces détails : on le croit
            if (liste == null || liste.Count == 0 || liste.All(e => e.MaxBrightness - e.Background <= 1)) { return analyse; }
            double seuil = Grain(pixels, largeur) * (couleur ? GrainCouleur : GrainNoirEtBlanc);
            if (seuil <= 0) { return analyse; }
            var vraies = liste.Where(e => e.HFR > HfrTresFlou || e.MaxBrightness - e.Background >= seuil).ToList();
            if (vraies.Count == liste.Count) { return analyse; }
            // Le nombre annoncé peut différer de la liste : on garde la proportion
            int nombre = (int)Math.Round(analyse.DetectedStars * (double)vraies.Count / liste.Count);
            return new StarDetectionAnalysis {
                DetectedStars = nombre,
                HFR = vraies.Count > 0 ? vraies.Average(e => e.HFR) : double.NaN,
                HFRStDev = analyse.HFRStDev,
                StarList = vraies
            };
        }

        /// <summary>
        /// Le grain (bruit) de la photo : l'écart habituel entre deux pixels
        /// voisins de la même couleur. Ni un ciel éclairé d'un côté, ni les
        /// étoiles, ni les couleurs du capteur ne faussent cette mesure.
        /// </summary>
        public static double Grain(ushort[] pixels, int largeur) {
            if (pixels == null || largeur < 3) { return 0; }
            var ecarts = new List<int>(100_000);
            // Un pas impair : on ne retombe pas toujours sur la même colonne
            int pas = Math.Max(1, pixels.Length / 100_000) | 1;
            for (int i = 0; i + 2 < pixels.Length; i += pas) {
                if (i % largeur < largeur - 2) { ecarts.Add(Math.Abs(pixels[i] - pixels[i + 2])); }
            }
            if (ecarts.Count == 0) { return 0; }
            ecarts.Sort();
            // 1,4826 : de la médiane à l'écart-type ; racine de 2 : deux pixels bruités
            return ecarts[ecarts.Count / 2] * 1.4826 / Math.Sqrt(2);
        }

        /// <summary>
        /// Un calcul lourd, loin du fil de l'écran. `DetectStars` a beau
        /// s'attendre avec `await`, N.I.N.A. y calcule sur le fil qui
        /// l'appelle : lancé depuis un bouton, il figeait toute la fenêtre
        /// plusieurs secondes à CHAQUE photo. (Une image pas encore figée ne
        /// peut pas changer de fil : on calcule alors sur place.)
        /// </summary>
        private static Task<T> HorsEcran<T>(IRenderedImage rendu, Func<Task<T>> calcul, CancellationToken jeton) {
            var image = rendu.Image;
            if (image != null && !image.IsFrozen) {
                if (!image.CheckAccess() || !image.CanFreeze) { return calcul(); }
                image.Freeze();
            }
            return Task.Run(calcul, jeton);
        }

        /// <summary>
        /// Transforme l'image reçue par `ImagePrepared` en vignette affichable :
        /// étirement identique à celui de N.I.N.A., puis réduction.
        /// Renvoie null si l'image n'est pas exploitable.
        /// </summary>
        internal static async Task<ImageSource> PreparerVignette(
                IRenderedImage rendu, IProfileService profileService, int largeurMax = 1200) {

            if (rendu == null || profileService == null) { return null; }

            var reglagesImage = profileService.ActiveProfile.ImageSettings;

            // « unlinked » = étirer chaque couche de couleur séparément.
            // Même condition que N.I.N.A., pour un rendu identique au sien.
            bool separement = rendu.RawImageData != null
                           && rendu.RawImageData.Properties.IsBayered
                           && reglagesImage.DebayerImage
                           && reglagesImage.UnlinkedStretch;

            // On étire toujours, même si l'étirement automatique est décoché
            // dans les options : ces vignettes existent précisément pour voir
            // s'il y a des étoiles et si elles sont nettes. Une vignette noire
            // ne servirait à rien. L'image « vraie », non étirée, reste
            // consultable dans l'onglet image de N.I.N.A.
            var etiree = await HorsEcran(rendu, () => rendu.Stretch(reglagesImage.AutoStretchFactor,
                                                                    reglagesImage.BlackClipping,
                                                                    separement), default);

            return await ReduireEtFiger(etiree?.Image, largeurMax);
        }

        /// <summary>
        /// Réduit une image à une largeur maximale et la « fige » (Freeze), ce
        /// que WPF exige pour afficher une image fabriquée par un autre fil
        /// d'exécution. En cas de souci, renvoie l'image d'origine figée plutôt
        /// que rien.
        ///
        /// La réduction n'est pas qu'un confort : une image de 12 mégapixels
        /// pèse une cinquantaine de mégaoctets, pour une vignette de 220 pixels
        /// de haut. La copie en `WriteableBitmap` est ce qui permet de libérer
        /// l'original — un `TransformedBitmap` figé garderait une référence
        /// dessus. C'est exactement la méthode qu'utilise N.I.N.A. lui-même.
        /// </summary>
        private static async Task<ImageSource> ReduireEtFiger(BitmapSource source, int largeurMax) {
            if (source == null) { return null; }

            // Figer d'abord : une image non figée ne peut pas voyager d'un fil
            // d'exécution à l'autre
            if (!source.IsFrozen) {
                if (!source.CanFreeze) { return null; }
                source.Freeze();
            }

            if (source.PixelWidth <= largeurMax) { return source; }

            // La réduction doit se faire sur le fil de l'affichage. On l'attend
            // SANS le bloquer (InvokeAsync et non Invoke) : on tourne ici sur le
            // fil qui enchaîne les photos, et le figer en attendant un affichage
            // occupé retarderait toute la séquence.
            var filAffichage = System.Windows.Application.Current?.Dispatcher;
            if (filAffichage == null) { return source; }

            try {
                return await filAffichage.InvokeAsync(() => {
                    try {
                        double facteur = largeurMax / (double)source.PixelWidth;
                        var reduite = new WriteableBitmap(
                            new TransformedBitmap(source, new ScaleTransform(facteur, facteur)));
                        reduite.Freeze();
                        return (ImageSource)reduite;
                    } catch (Exception ex) {
                        // On garde l'image pleine taille : moins économe, mais visible
                        ErreurIgnoree.Noter("réduire une image pour l'écran", ex);
                        return (ImageSource)source;
                    }
                });
            } catch (Exception ex) {
                ErreurIgnoree.Noter("préparer une image pour l'écran", ex);
                return source;
            }
        }
    }
}
