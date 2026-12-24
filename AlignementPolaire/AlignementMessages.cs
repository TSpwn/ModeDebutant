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

    /// <summary>Les messages de TPPA et leur traduction en consignes simples.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Réception des messages de TPPA
        // ------------------------------------------------------------------

        /// <summary>
        /// Appelé par N.I.N.A. chaque fois qu'un message arrive sur un canal
        /// auquel nous sommes abonnés.
        /// </summary>
        public Task OnMessageReceived(IMessage message) {
            if (VientDEtreArrete && (message.Topic == CanalErreur || message.Topic == CanalProgression)) { return Task.CompletedTask; }
            if (message.Topic == CanalErreur) {
                // TPPA vit : on annule toute alerte du chien de garde
                tppaADonneSigneDeVie = true;
                dernierSigneTppa = DateTime.UtcNow;
                Avertissement = "";

                // Une mesure d'erreur n'arrive QUE si une résolution vient de
                // réussir : c'est notre seul signal fiable de succès
                echecsConsecutifs = 0;

                // TPPA envoie trois nombres en DEGRÉS ; on les lit par leur nom
                if (LireDouble(message.Content, "AzimuthError", out var azimutDeg)
                    && LireDouble(message.Content, "AltitudeError", out var altitudeDeg)
                    && LireDouble(message.Content, "TotalError", out var totalDeg)) {
                    if (phase == Phase.Attente) { lanceParNous = false; }
                    phase = Phase.Ajustement;
                    derniereMesureLe = DateTime.UtcNow;
                    MettreAJourConsignes(azimutDeg, altitudeDeg, totalDeg);
                    NotifierToutChange();
                }
            } else if (message.Topic == CanalProgression) {
                // TPPA diffuse son avancement : il est bien vivant
                tppaADonneSigneDeVie = true;
                dernierSigneTppa = DateTime.UtcNow;

                // On dit en clair ce que TPPA est en train de faire : un petit
                // plus pour comprendre ce qui se passe
                string texteEtat = null;
                if (message.Content is NINA.Core.Model.ApplicationStatus statut && !string.IsNullOrWhiteSpace(statut.Status)) {
                    texteEtat = statut.Status;
                    DetailTechnique = EtapesTppa.EnClair(texteEtat);
                }

                // ⚠ Piège de TPPA : quand une résolution échoue, il élargit le
                // rayon de recherche et RECOMMENCE, indéfiniment — avec les
                // notifications désactivées (DisableNotifications = true dans
                // son code). Rien n'apparaît à l'écran. Notre chien de garde ne
                // le rattrape pas non plus : il ne se déclenche que si TPPA est
                // muet, or ici TPPA parle, il dit juste qu'il échoue.
                //
                // Pour un débutant, ça ressemble à « ça travaille » pendant
                // vingt minutes. On compte donc les échecs et on le dit.
                // Demander le point suivant veut dire que le précédent a été
                // résolu : les échecs d'avant ne comptent plus.
                if (texteEtat != null && (texteEtat.StartsWith("Retrieving second", StringComparison.OrdinalIgnoreCase)
                    || texteEtat.StartsWith("Retrieving final", StringComparison.OrdinalIgnoreCase))) {
                    echecsConsecutifs = 0;
                }
                bool estUnEchec = texteEtat != null
                    && (texteEtat.StartsWith("Plate solve failed", StringComparison.OrdinalIgnoreCase)
                     || texteEtat.StartsWith("Image capture failed", StringComparison.OrdinalIgnoreCase));

                if (estUnEchec) {
                    echecsConsecutifs++;
                    if (echecsConsecutifs >= SeuilAlerteEchecs) {
                        Avertissement = Langue.T("⚠ L'astrométrie échoue en boucle (") + echecsConsecutifs
                            + Langue.T(" essais de suite). TPPA continue d'essayer sans le dire. Causes les plus ")
                            + Langue.T("fréquentes, dans l'ordre : mise au point à refaire, objectif encore bouché, ")
                            + Langue.T("nuages ou buée, pose trop courte. Cliquez sur Annuler, vérifiez avec le ")
                            + Langue.T("réglage de la mise au point, puis relancez.");
                    }
                } else if (echecsConsecutifs == 0) {
                    // Pas d'échec en cours : on peut effacer une alerte périmée
                    Avertissement = "";
                }

                if (phase == Phase.Attente) {
                    // Une routine TPPA tourne (peut-être lancée depuis
                    // l'interface TPPA elle-même) : on suit le mouvement
                    lanceParNous = false;
                    phase = Phase.Mesure;
                }
                NotifierToutChange();
            }
            return Task.CompletedTask;
        }

        // Faux = la routine a été lancée depuis la fenêtre de TPPA
        private bool lanceParNous;

        /// <summary>
        /// Le chien de garde de la phase de mesure. Deux cas :
        ///  * 20 secondes après notre demande, TPPA n'a émis ni avancement ni
        ///    mesure : quelque chose l'a bloqué d'entrée (son message d'erreur
        ///    apparaît alors en bulle, en bas de N.I.N.A.) ;
        ///  * il a démarré, puis plus rien pendant 2 minutes : il s'est arrêté
        ///    en route (fenêtre TPPA fermée, erreur…). TPPA ne nous prévient
        ///    pas quand il s'arrête : sans ce contrôle, l'écran restait sur
        ///    « Mesure en cours… » indéfiniment.
        /// (La phase d'ajustement a son propre suivi : RafraichirFraicheur.)
        /// </summary>
        private void VerifierSigneDeVie(object sender, System.Timers.ElapsedEventArgs e) {
            try {
                if (phase != Phase.Mesure) { return; }
                var maintenant = DateTime.UtcNow;

                // Lancé et arrêté depuis la fenêtre de TPPA : personne n'a rien
                // demandé ici, et personne ne nous dira que c'est fini. On libère
                // l'écran ; si TPPA reparle, il repasse tout seul en mesure.
                if (!lanceParNous && maintenant - dernierSigneTppa > SilenceMesure) {
                    Logger.Info("ModeDebutant : alignement lance dans TPPA, plus de nouvelles, retour a l'attente");
                    phase = Phase.Attente;
                    Avertissement = "";
                    DetailTechnique = "";
                    NotifierToutChange();
                    return;
                }

                if (!tppaADonneSigneDeVie) {
                    if (maintenant - demarreLe > TimeSpan.FromSeconds(20)) {
                        Avertissement = Langue.T("⚠ TPPA ne répond pas. Regardez les messages d'erreur en bas de l'écran N.I.N.A. (matériel déconnecté ? plugin TPPA absent ?), puis cliquez sur Annuler pour réessayer.");
                        RaisePropertyChanged(nameof(Avertissement));
                    }
                } else if (MontureGoto && echecsConsecutifs < SeuilAlerteEchecs
                        && maintenant - dernierSigneTppa > SilenceMesure) {
                    // (En mode manuel, TPPA attend que VOUS tourniez la monture :
                    // son silence est normal, on ne dit rien.)
                    Avertissement = Langue.T("⚠ TPPA ne donne plus de nouvelles depuis plus de 2 minutes : il s'est probablement arrêté (fenêtre TPPA fermée ? erreur affichée en bas de N.I.N.A. ?). Cliquez sur Annuler, puis relancez l'alignement.");
                    RaisePropertyChanged(nameof(Avertissement));
                }
            } catch (Exception ex) {
                // Un chien de garde ne doit jamais faire tomber la maison
                ErreurIgnoree.Noter("surveiller le silence de TPPA", ex);
            }
        }

        // ------------------------------------------------------------------
        // Pendant l'ajustement des vis : les chiffres sont-ils frais ?
        // ------------------------------------------------------------------

        /// <summary>« Mesure reçue il y a 4 s » — ou l'annonce que TPPA a fini.</summary>
        public string FraicheurTexte { get; private set; } = "";
        public Brush CouleurFraicheur { get; private set; } = BrosseGrisClair;

        /// <summary>Le bouton de fin : il change de texte quand TPPA a confirmé.</summary>
        public string TexteBoutonTerminer { get; private set; } = Langue.T("■  TERMINER");

        /// <summary>
        /// Appelé chaque seconde. Quand on tourne une vis, on veut savoir si le
        /// chiffre affiché tient compte du dernier quart de tour : on affiche
        /// donc l'âge de la dernière mesure. Et comme TPPA s'arrête sans rien
        /// dire (objectif confirmé, ou panne), c'est son silence qu'on lit :
        ///  * objectif atteint + silence = il a confirmé et terminé ;
        ///  * silence prolongé sans objectif = il s'est arrêté en route.
        /// </summary>
        private void RafraichirFraicheur() {
            string texte = "";
            Brush couleur = BrosseGrisClair;
            string bouton = Langue.T("■  TERMINER");

            if (phase == Phase.Ajustement && derniereMesureLe != DateTime.MinValue) {
                var maintenant = DateTime.UtcNow;
                double ageMesure = Math.Max(0, (maintenant - derniereMesureLe).TotalSeconds);
                double silence = Math.Max(0, (maintenant - dernierSigneTppa).TotalSeconds);
                bool objectifAtteint = !double.IsNaN(derniereErreurArcmin) && derniereErreurArcmin <= ToleranceArcmin;

                // Il coupe le suivi en terminant : cette coupure suffit à
                // confirmer, sans attendre la demi-minute de silence (qui reste
                // utile quand l'option « couper le suivi » de TPPA est éteinte)
                bool suiviCoupe = SuiviCoupeTexte != "" && silence > 4;

                if (objectifAtteint && (suiviCoupe || silence > 30)) {
                    texte = Langue.T("✅ TPPA a confirmé l'alignement et s'est arrêté. Ne touchez plus aux vis — cliquez sur TERMINER.");
                    couleur = BrosseVertClair;
                    bouton = Langue.T("✓  TERMINER — ALIGNEMENT RÉUSSI");
                } else if (silence > SilenceAjustementSecondes) {
                    texte = Langue.T("⚠ TPPA ne donne plus de nouvelles depuis ") + silence.ToString("0")
                        + Langue.T(" s : il s'est arrêté (fenêtre TPPA fermée ? erreur en bas de N.I.N.A. ?). ")
                        + Langue.T("Les chiffres ci-dessus ne bougent plus. Cliquez sur TERMINER, puis relancez l'alignement.");
                    couleur = BrosseOrangeClair;
                } else if (ageMesure > 30) {
                    texte = Langue.T("⏳ Pas de nouvelle mesure depuis ") + ageMesure.ToString("0")
                        + Langue.T(" s — attendez le prochain chiffre avant de retoucher les vis.");
                    couleur = BrosseOrangeClair;
                } else {
                    texte = Langue.T("Mesure reçue il y a ") + ageMesure.ToString("0") + " s";
                }
            }

            if (texte != FraicheurTexte) { FraicheurTexte = texte; RaisePropertyChanged(nameof(FraicheurTexte)); }
            if (!ReferenceEquals(couleur, CouleurFraicheur)) { CouleurFraicheur = couleur; RaisePropertyChanged(nameof(CouleurFraicheur)); }
            if (bouton != TexteBoutonTerminer) { TexteBoutonTerminer = bouton; RaisePropertyChanged(nameof(TexteBoutonTerminer)); }
        }

        /// <summary>
        /// Lit une propriété numérique par son nom dans le contenu du message.
        /// (TPPA envoie un objet "anonyme" : on le lit par introspection,
        /// exactement comme TPPA le fait lui-même dans l'autre sens.)
        /// </summary>
        private static bool LireDouble(object contenu, string nom, out double valeur) {
            valeur = 0;
            var prop = contenu?.GetType().GetProperty(nom, BindingFlags.Instance | BindingFlags.Public);
            if (prop == null || !prop.CanRead) { return false; }
            if (prop.GetValue(contenu) is double d) { valeur = d; return true; }
            return false;
        }

        // ------------------------------------------------------------------
        // Traduction degrés -> consignes simples
        // ------------------------------------------------------------------

        // Seuils de l'échelle qualitative, en minutes d'arc (′)
        private const double SeuilParfait = 1.0;
        private const double SeuilPresque = 3.0;
        private const double SeuilUnPeu = 10.0;
        private const double SeuilBeaucoup = 30.0;

        private void MettreAJourConsignes(double azimutDeg, double altitudeDeg, double totalDeg) {
            // Conversion : 1 degré = 60 minutes d'arc
            double azimut = azimutDeg * 60.0;
            double altitude = altitudeDeg * 60.0;
            double total = Math.Abs(totalDeg * 60.0);
            derniereErreurArcmin = total;

            // Hémisphère : au sud de l'équateur, la consigne haut/bas s'inverse
            // (même logique exacte que dans le code de TPPA)
            bool hemisphereNord = profileService.ActiveProfile.AstrometrySettings.Latitude > 0;

            // Le chiffre principal : erreur totale, 1 décimale max
            ErreurTotaleTexte = total.ToString("0.0", Langue.Culture) + "′";

            // L'échelle qualitative et la couleur.
            // Priorité à la précision visée : dès qu'on passe dessous,
            // c'est vert et terminé (TPPA s'arrête de lui-même).
            if (total < SeuilParfait) {
                NiveauTexte = Langue.T("Parfait");
                CouleurEtat = BrosseVert;
            } else if (total <= ToleranceArcmin) {
                NiveauTexte = Langue.T("Objectif atteint");
                CouleurEtat = BrosseVert;
            } else if (total < SeuilPresque) {
                NiveauTexte = Langue.T("Presque");
                CouleurEtat = BrosseVert;
            } else if (total < SeuilUnPeu) {
                NiveauTexte = Langue.T("Un peu");
                CouleurEtat = BrosseOrange;
            } else if (total < SeuilBeaucoup) {
                NiveauTexte = Langue.T("Beaucoup");
                CouleurEtat = BrosseRouge;
            } else {
                NiveauTexte = Langue.T("Énormément");
                CouleurEtat = BrosseRouge;
            }

            // Terminé = précision visée atteinte (ou mieux que « Parfait »)
            bool termine = total < SeuilParfait || total <= ToleranceArcmin;

            // Objectif atteint : TPPA va s'arrêter tout seul… et couper le suivi.
            // ⚠ Pas tout de suite : il attend une 2e résolution de confirmation
            // (~10 s). D'où une VEILLE d'une minute, qui prévient l'utilisateur
            // (elle ne touche pas à la monture).
            if (termine && !veilleLanceeCetteFois) {
                veilleLanceeCetteFois = true;
                SurveillerSuivi(Langue.T("objectif atteint"));
            }

            // Les DEUX axes restent lisibles en permanence : on veut voir les
            // deux chiffres et les deux consignes, toujours. Un seul est mis en
            // avant comme « à corriger en premier » (celui dont l'erreur
            // domine) — mais l'autre n'est plus estompé.
            AzimutActif = !termine;
            AltitudeActif = !termine;
            AzimutPrioritaire = !termine && Math.Abs(azimut) >= Math.Abs(altitude);
            AltitudePrioritaire = !termine && !AzimutPrioritaire;

            // Sens des flèches — conventions relevées dans le code de TPPA :
            //  * azimut positif  -> pousser vers la GAUCHE (les deux hémisphères)
            //  * altitude positive -> l'axe pointe trop HAUT -> descendre
            //    (au nord ; inversé au sud)
            if (termine) {
                FlecheAzimut = "✓";
                FlecheAltitude = "✓";
                ConsigneAzimut = Langue.T("C'est bon !");
                ConsigneAltitude = Langue.T("C'est bon !");
            } else {
                FlecheAzimut = azimut > 0 ? "⬅" : "➡";
                ConsigneAzimut = azimut > 0 ? Langue.T("Tournez vers la GAUCHE") : Langue.T("Tournez vers la DROITE");

                bool descendre = hemisphereNord ? altitudeDeg > 0 : altitudeDeg < 0;
                FlecheAltitude = descendre ? "⬇" : "⬆";
                ConsigneAltitude = descendre ? Langue.T("Faites DESCENDRE l'axe") : Langue.T("Faites MONTER l'axe");
            }

            // Détail par vis (même format lisible : 1 décimale)
            AzimutTexte = Math.Abs(azimut).ToString("0.0", Langue.Culture) + "′";
            AltitudeTexte = Math.Abs(altitude).ToString("0.0", Langue.Culture) + "′";

            // Et surtout : ce que cette erreur donne VRAIMENT sur une pose
            MettreAJourDerive(total);
        }

        // ------------------------------------------------------------------
        // Traduction de l'erreur en filé réel sur une pose
        // ------------------------------------------------------------------

        /// <summary>
        /// Une erreur d'alignement polaire ne se juge pas en minutes d'arc dans
        /// l'absolu : elle se juge en PIXELS de filé sur la pose qu'on fait
        /// réellement. Les mêmes 10′ sont invisibles à 135 mm et rédhibitoires
        /// à 1500 mm. C'est ce chiffre-là, et lui seul, qui dit quand on peut
        /// arrêter de tourner les vis.
        ///
        /// Dérive (″) = 0,0043752 × erreur(′) × durée(s)
        ///   (rotation terrestre 7,2921e-5 rad/s, projetée sur l'écart d'axe,
        ///    convertie en secondes d'arc — 206265″ par radian)
        /// </summary>
        private void MettreAJourDerive(double erreurArcmin) {
            if (!CalculerFile(erreurArcmin, out double derivePixels, out double pose, out _)) {
                DeriveTexte = "";
                DeriveVisible = false;
                return;
            }

            string verdict;
            if (derivePixels < 0.5) {
                verdict = Langue.T("invisible — c'est déjà bon"); CouleurDerive = BrosseVert;
            } else if (derivePixels < SeuilFileInvisible) {
                verdict = Langue.T("sans conséquence — vous pouvez arrêter"); CouleurDerive = BrosseVert;
            } else if (derivePixels < SeuilFileVisible) {
                verdict = Langue.T("léger filé, encore acceptable"); CouleurDerive = BrosseOrange;
            } else {
                verdict = Langue.T("filé visible, continuez à régler"); CouleurDerive = BrosseRouge;
            }

            DeriveTexte = derivePixels.ToString("0.0", CultureInfo.InvariantCulture)
                + (derivePixels >= 2 ? Langue.T(" pixels") : Langue.T(" pixel")) + Langue.T(" de filé sur une pose de ")
                + pose.ToString("0", CultureInfo.InvariantCulture) + " s"
                + Environment.NewLine + verdict;
            DeriveVisible = true;
        }

        // En dessous de 1,5 pixel le filé ne se voit pas ; au-delà de 3, il se voit.
        private const double SeuilFileInvisible = 1.5;
        private const double SeuilFileVisible = 3.0;

        // Dérive (″) = 0,0043752 × erreur(′) × durée(s) — voir plus haut
        private const double DeriveParArcminSeconde = 0.0043752;

        /// <summary>
        /// Le filé (en pixels) que donne une erreur d'alignement sur la pose
        /// de référence. Faux si la focale ou la taille des pixels manquent.
        /// </summary>
        private bool CalculerFile(double erreurArcmin, out double pixels, out double pose, out double arcsecParPixel) {
            pixels = 0; arcsecParPixel = 0;
            pose = PoseReferenceSecondes;
            if (double.IsNaN(pose) || pose <= 0) { pose = 60.0; }

            double focale = profileService.ActiveProfile.TelescopeSettings.FocalLength;   // mm
            double pixel = profileService.ActiveProfile.CameraSettings.PixelSize;         // µm

            // Rappel : NaN répond FAUX à toute comparaison, on le teste à part
            if (double.IsNaN(focale) || focale <= 0 || double.IsNaN(pixel) || pixel <= 0) { return false; }

            arcsecParPixel = 206.265 * pixel / focale;                              // ″ par pixel
            pixels = DeriveParArcminSeconde * erreurArcmin * pose / arcsecParPixel; // pixels sur la pose
            return true;
        }

        /// <summary>
        /// Sous le curseur « Précision visée » : ce que ce choix donne en
        /// pixels de filé avec VOTRE matériel et VOTRE pose — et, si c'est
        /// trop, la valeur à viser. La minute d'arc ne parle à personne ;
        /// le pixel, si. (Vide tant que focale et pixels ne sont pas connus.)
        /// </summary>
        public string ToleranceEffetTexte {
            get {
                if (!CalculerFile(ToleranceArcmin, out double pixels, out double pose, out double echelle)) { return ""; }

                string debut = Langue.T("→ Avec votre matériel, ") + ToleranceArcmin.ToString("0.#", Langue.Culture) + Langue.T("′ d'erreur = ")
                    + pixels.ToString("0.0", Langue.Culture) + (pixels >= 2 ? Langue.T(" pixels") : Langue.T(" pixel")) + Langue.T(" de filé sur une pose de ")
                    + pose.ToString("0") + " s : ";
                if (pixels < SeuilFileInvisible) { return debut + Langue.T("invisible ✔"); }

                // La plus grande erreur qui reste sous le seuil invisible
                // (le curseur ne descend pas sous 0,5′)
                double viser = Math.Max(0.5, Math.Floor(SeuilFileInvisible * echelle / (DeriveParArcminSeconde * pose) * 2) / 2);
                return debut + (pixels < SeuilFileVisible ? Langue.T("léger filé.") : Langue.T("filé visible ⚠"))
                    + Langue.T(" Pour qu'il disparaisse, visez ") + viser.ToString("0.#", Langue.Culture) + Langue.T("′ ou moins (ou des poses plus courtes).");
            }
        }

        public Brush CouleurToleranceEffet {
            get {
                if (!CalculerFile(ToleranceArcmin, out double pixels, out _, out _)) { return BrosseGrisClair; }
                return pixels < SeuilFileInvisible ? BrosseVertClair : BrosseOrangeClair;
            }
        }
    }
}
