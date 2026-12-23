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

    /// <summary>Le matériel : focale, diamètre, pixels de la caméra.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Votre matériel : focale, diamètre, pixels de la caméra
        // Ces trois chiffres conditionnent le cadrage (champ de vision) et
        // les suggestions de cibles du séquenceur. N.I.N.A. les cache dans
        // ses options : ici, ils sont lisibles et modifiables directement.
        // (N.I.N.A. stocke focale + rapport F/D ; le diamètre s'en déduit.)
        // ------------------------------------------------------------------

        /// <summary>« Focale 400 mm · Diamètre 72 mm · F/5,6 · pixels 3,76 µm »</summary>
        public string MaterielTexte { get; private set; } = "";

        /// <summary>« → 1,9″ par pixel · champ 132′ × 88′ » (si calculable).</summary>
        public string CadrageTexte { get; private set; } = "";

        /// <summary>true = focale absente : cadrage et suggestions aveugles.</summary>
        public bool MaterielNonRegle { get; private set; }

        public bool ModificationMaterielOuverte { get; private set; }

        public string FocaleSaisie { get; set; } = "";
        public string DiametreSaisie { get; set; } = "";
        public string PixelSaisie { get; set; } = "";

        public string MessageMateriel { get; private set; } = "";

        public ICommand OuvrirModificationMaterielCommand { get; }
        public ICommand EnregistrerMaterielCommand { get; }

        private void RafraichirMateriel() {
            double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            double rapportFD = profileService.ActiveProfile.TelescopeSettings.FocalRatio;
            double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;

            // ⚠ Attention aux comparaisons quand la valeur est « NaN »
            // (Not a Number = case jamais remplie). En informatique, NaN
            // répond FAUX à tout : « NaN <= 0 » est faux, « NaN > 0 » aussi.
            // Un simple « focale <= 0 » laisserait donc passer une focale
            // vide sans lever l'alerte. Le cas s'est produit pour de vrai.
            bool focaleValide = !double.IsNaN(focale) && focale > 0;
            MaterielNonRegle = !focaleValide;

            if (focaleValide) {
                MaterielTexte = Langue.T("Focale ") + focale.ToString("0") + Langue.T(" mm");
                if (rapportFD > 0) {
                    MaterielTexte += Langue.T("  ·  Diamètre ") + (focale / rapportFD).ToString("0") + Langue.T(" mm")
                        + "  ·  F/" + rapportFD.ToString("0.#", Langue.Culture);
                }
                if (pixel > 0) { MaterielTexte += Langue.T("  ·  pixels ") + pixel.ToString("0.##", Langue.Culture) + " µm"; }
            } else {
                MaterielTexte = Langue.T("Focale non renseignée");
            }

            // L'échantillonnage et le champ, si tout est connu
            CadrageTexte = "";
            if (focale > 0 && pixel > 0) {
                double arcsecParPixel = 206.265 * pixel / focale;
                CadrageTexte = "→ " + arcsecParPixel.ToString("0.0", Langue.Culture) + Langue.T("″ par pixel");
                var camera = cameraMediator.GetInfo();
                if (camera.Connected && camera.XSize > 0 && camera.YSize > 0) {
                    CadrageTexte += Langue.T("  ·  champ ") + (camera.XSize * arcsecParPixel / 60.0).ToString("0")
                        + "′ × " + (camera.YSize * arcsecParPixel / 60.0).ToString("0") + "′";
                } else {
                    CadrageTexte += Langue.T("  ·  connectez la caméra pour voir votre champ");
                }
            }

            RaisePropertyChanged(nameof(MaterielTexte));
            RaisePropertyChanged(nameof(CadrageTexte));
            RaisePropertyChanged(nameof(MaterielNonRegle));
            // La focale et les pixels changent aussi ce que vaut la précision visée
            RaisePropertyChanged(nameof(ToleranceEffetTexte));
            RaisePropertyChanged(nameof(CouleurToleranceEffet));
        }

        // Ce que la carte affichait la dernière fois (focale, F/D, pixels, capteur)
        private string empreinteMateriel = "";

        /// <summary>
        /// La carte « Votre matériel » dépend de la caméra (taille du capteur)
        /// et du profil. Si l'un des deux change après l'ouverture du panneau
        /// — caméra connectée ensuite, focale modifiée dans les options de
        /// N.I.N.A. — on la redessine. Sans ça elle restait figée sur
        /// « connectez la caméra pour voir votre champ » toute la soirée.
        /// </summary>
        private void RafraichirMaterielSiChange() {
            var camera = cameraMediator.GetInfo();
            var profil = profileService.ActiveProfile;
            string empreinte = profil.TelescopeSettings.FocalLength.ToString(CultureInfo.InvariantCulture)
                + "|" + profil.TelescopeSettings.FocalRatio.ToString(CultureInfo.InvariantCulture)
                + "|" + profil.CameraSettings.PixelSize.ToString(CultureInfo.InvariantCulture)
                + "|" + (camera.Connected ? camera.XSize + "x" + camera.YSize : "-");
            if (empreinte == empreinteMateriel) { return; }
            empreinteMateriel = empreinte;
            RafraichirMateriel();
        }

        /// <summary>Ouvre/ferme la saisie, préremplie avec les valeurs actuelles.</summary>
        private void OuvrirModificationMateriel() {
            ModificationMaterielOuverte = !ModificationMaterielOuverte;
            if (ModificationMaterielOuverte) {
                double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
                double rapportFD = profileService.ActiveProfile.TelescopeSettings.FocalRatio;
                double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;
                FocaleSaisie = focale > 0 ? focale.ToString("0", CultureInfo.InvariantCulture) : "";
                // Préremplie en « f/5.6 » : sans ambiguïté (le « f/ » est
                // compris à l'enregistrement, et modifiable en mm si on veut)
                DiametreSaisie = rapportFD > 0 ? "f/" + rapportFD.ToString("0.##", CultureInfo.InvariantCulture) : "";
                PixelSaisie = pixel > 0 ? pixel.ToString("0.##", CultureInfo.InvariantCulture) : "";
                MessageMateriel = Langue.T("Ouverture : tapez au choix le rapport f/ de votre objectif (ex : 2,8) OU le diamètre en mm de votre tube (ex : 72 — souvent gravé « 72/400 »). La taille de pixel est dans la fiche technique de la caméra (souvent remplie automatiquement à la connexion).");
            } else {
                MessageMateriel = "";
            }
            RaisePropertyChanged(nameof(ModificationMaterielOuverte));
            RaisePropertyChanged(nameof(FocaleSaisie));
            RaisePropertyChanged(nameof(DiametreSaisie));
            RaisePropertyChanged(nameof(PixelSaisie));
            RaisePropertyChanged(nameof(MessageMateriel));
        }

        /// <summary>Enregistre dans le profil N.I.N.A. (champ vide = inchangé).</summary>
        private void EnregistrerMateriel() {
            var focaleTexte = FocaleSaisie?.Trim().Replace(',', '.');
            // L'ouverture accepte les deux écritures : « f/2.8 » ou « 2.8 »
            // (rapport, comme sur un objectif photo) ou « 72 » (diamètre en
            // mm, comme sur un tube astro)
            var ouvertureTexte = DiametreSaisie?.Trim().Replace(',', '.')
                .Replace("f/", "").Replace("F/", "").Replace("f", "").Replace("F", "").Trim();
            var pixelTexte = PixelSaisie?.Trim().Replace(',', '.');

            bool focaleOk = double.TryParse(focaleTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var focale) && focale > 0 && focale < 20000;
            bool ouvertureOk = double.TryParse(ouvertureTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var ouverture) && ouverture > 0 && ouverture < 2000;
            bool pixelOk = double.TryParse(pixelTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var pixel) && pixel > 0 && pixel < 100;

            if (!focaleOk && !ouvertureOk && !pixelOk) {
                MessageMateriel = Langue.T("⚠ Aucune valeur lisible. Attendu : des nombres — focale 400, ouverture 2,8 (rapport f/) ou 72 (mm), pixels 3,76.");
                RaisePropertyChanged(nameof(MessageMateriel));
                return;
            }

            if (focaleOk) { profileService.ActiveProfile.TelescopeSettings.FocalLength = focale; }

            // N.I.N.A. stocke le rapport F/D. Deux cas selon ce qui est tapé :
            //  - petite valeur (<= 20)  -> c'est déjà un rapport f/ (objectif
            //    photo : f/1.4 à f/16, ou Maksutov jusqu'à f/15 environ)
            //  - grande valeur (> 20)   -> c'est un diamètre en mm,
            //    on convertit : F/D = focale ÷ diamètre
            double focaleFinale = profileService.ActiveProfile.TelescopeSettings.FocalLength;
            if (ouvertureOk) {
                if (ouverture <= 20) {
                    profileService.ActiveProfile.TelescopeSettings.FocalRatio = ouverture;
                } else if (focaleFinale > 0) {
                    profileService.ActiveProfile.TelescopeSettings.FocalRatio = focaleFinale / ouverture;
                }
            }

            if (pixelOk) { profileService.ActiveProfile.CameraSettings.PixelSize = pixel; }

            ModificationMaterielOuverte = false;
            MessageMateriel = Langue.T("✅ Matériel enregistré dans le profil N.I.N.A. (le cadrage et les suggestions du séquenceur en profitent).");
            RaisePropertyChanged(nameof(ModificationMaterielOuverte));
            RaisePropertyChanged(nameof(MessageMateriel));
            RafraichirMateriel();
        }
    }
}
