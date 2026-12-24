using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Camera;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.Sequencer.Utility;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    /// <summary>Les réglages de la série, mémorisés dans le profil.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Réglages de la série (mémorisés dans le profil)
        // ------------------------------------------------------------------

        /// <summary>Nombre de photos à prendre (texte, pour rester tolérant).</summary>
        public string NbPhotosTexte {
            get => reglages.GetValueString(nameof(NbPhotosTexte), "30");
            set {
                reglages.SetValueString(nameof(NbPhotosTexte), value);
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(DureeEstimeeTexte));
                OublierConfirmation();
            }
        }

        /// <summary>Temps de pose de chaque photo, en secondes.</summary>
        public string PoseSecondesTexte {
            get => reglages.GetValueString(nameof(PoseSecondesTexte), "30");
            set {
                reglages.SetValueString(nameof(PoseSecondesTexte), value);
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(DureeEstimeeTexte));
                OublierConfirmation();
            }
        }

        /// <summary>Gain/ISO. Vide = garder le réglage actuel de la caméra.</summary>
        public string GainSerieTexte {
            get => reglages.GetValueString(nameof(GainSerieTexte), "");
            set { reglages.SetValueString(nameof(GainSerieTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Dithering : petit décalage entre les photos (guidage requis).</summary>
        public bool DitherActif {
            get => reglages.GetValueBoolean(nameof(DitherActif), true);
            set { reglages.SetValueBoolean(nameof(DitherActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Surveiller le passage au méridien et retourner la monture.</summary>
        public bool FlipActif {
            get => reglages.GetValueBoolean(nameof(FlipActif), true);
            set { reglages.SetValueBoolean(nameof(FlipActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Recaler la cible pile au centre avant la première photo
        /// (plate-solving + correction de la monture, répété jusqu'à être
        /// dans la tolérance du profil).</summary>
        public bool CentrageActif {
            get => reglages.GetValueBoolean(nameof(CentrageActif), true);
            set { reglages.SetValueBoolean(nameof(CentrageActif), value); RaisePropertyChanged(); }
        }

        /// <summary>
        /// Forcer le mode de lecture de la caméra au début de la série.
        ///
        /// Pourquoi ce réglage existe : N.I.N.A. n'envoie le mode de lecture à
        /// la caméra qu'à la connexion, jamais avant une pose. Si quoi que ce
        /// soit l'a changé entre-temps, toute la nuit peut être enregistrée en
        /// 8 bits sans que rien ne le signale. Cette instruction le repose
        /// explicitement à chaque lancement. Coût : nul.
        /// </summary>
        public bool ModeLectureActif {
            get => reglages.GetValueBoolean(nameof(ModeLectureActif), true);
            set { reglages.SetValueBoolean(nameof(ModeLectureActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Refroidir la caméra avant la série, la réchauffer après.</summary>
        public bool RefroidirActif {
            get => reglages.GetValueBoolean(nameof(RefroidirActif), false);
            set { reglages.SetValueBoolean(nameof(RefroidirActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Température visée, en °C (défaut −10).</summary>
        public string TemperatureCibleTexte {
            get => reglages.GetValueString(nameof(TemperatureCibleTexte), "-10");
            set { reglages.SetValueString(nameof(TemperatureCibleTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Parquer la monture à la fin de la série.</summary>
        public bool ParkFinActif {
            get => reglages.GetValueBoolean(nameof(ParkFinActif), false);
            set { reglages.SetValueBoolean(nameof(ParkFinActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Arrêter la série quand la cible descend trop bas.</summary>
        public bool ArretBasActif {
            get => reglages.GetValueBoolean(nameof(ArretBasActif), false);
            set { reglages.SetValueBoolean(nameof(ArretBasActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Hauteur minimale de la cible, en degrés (défaut 30).</summary>
        public string AltitudeMiniTexte {
            get => reglages.GetValueString(nameof(AltitudeMiniTexte), "30");
            set { reglages.SetValueString(nameof(AltitudeMiniTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Recentrer automatiquement si la monture dérive.</summary>
        public bool RecentrageDeriveActif {
            // Actif par défaut : sans autoguidage (le cas de l'utilisateur),
            // c'est ce qui garde la cible dans le cadre sur une longue série
            get => reglages.GetValueBoolean(nameof(RecentrageDeriveActif), true);
            set { reglages.SetValueBoolean(nameof(RecentrageDeriveActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Dérive tolérée avant recentrage, en minutes d'arc (défaut 15 :
        /// ~120 px au 135 mm, champ de 8,6° — assez pour ne pas recentrer pour rien).</summary>
        public string DeriveMaxTexte {
            get => reglages.GetValueString(nameof(DeriveMaxTexte), "15");
            set { reglages.SetValueString(nameof(DeriveMaxTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>
        /// Seuil d'ALERTE, en minutes d'arc (défaut 60). Au-delà, ce n'est plus
        /// une dérive normale mais un problème : suivi arrêté, monture qui a
        /// glissé, câble accroché. Alerte urgente sur le téléphone.
        /// </summary>
        public string DeriveAlerteTexte {
            get => reglages.GetValueString(nameof(DeriveAlerteTexte), "60");
            set { reglages.SetValueString(nameof(DeriveAlerteTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Dernière dérive mesurée pendant la série (vide = pas encore mesurée).</summary>
        public string DeriveMesureeTexte { get; private set; } = "";

        /// <summary>Contrôle de dérive toutes les N photos (défaut 10). N.I.N.A.
        /// résout la photo déjà enregistrée, en fond : aucune pose en plus.</summary>
        public string DeriveFrequenceTexte {
            get => reglages.GetValueString(nameof(DeriveFrequenceTexte), "10");
            set { reglages.SetValueString(nameof(DeriveFrequenceTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Proposer les darks à la fin de la série de photos.</summary>
        public bool DarksActif {
            get => reglages.GetValueBoolean(nameof(DarksActif), false);
            set { reglages.SetValueBoolean(nameof(DarksActif), value); RaisePropertyChanged(); }
        }

        /// <summary>Nombre de darks à prendre (défaut : 15).</summary>
        public string NbDarksTexte {
            get => reglages.GetValueString(nameof(NbDarksTexte), "15");
            set { reglages.SetValueString(nameof(NbDarksTexte), value); RaisePropertyChanged(); }
        }

        // ------------------------------------------------------------------
        // Réglages avancés (section repliée « Tous les réglages »)
        // Un champ vide = garder le réglage habituel de la caméra / ne rien
        // changer. Tous mémorisés dans le profil, comme les options simples.
        // ------------------------------------------------------------------

        /// <summary>Offset de la caméra. Vide = réglage actuel de la caméra.</summary>
        public string OffsetSerieTexte {
            get => reglages.GetValueString(nameof(OffsetSerieTexte), "");
            set { reglages.SetValueString(nameof(OffsetSerieTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Binning : 1, 2, 3… Vide = 1 (pleine résolution).</summary>
        public string BinningSerieTexte {
            get => reglages.GetValueString(nameof(BinningSerieTexte), "");
            set { reglages.SetValueString(nameof(BinningSerieTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Nom exact du filtre à mettre en place. Vide = ne pas changer.</summary>
        public string FiltreSerieTexte {
            get => reglages.GetValueString(nameof(FiltreSerieTexte), "");
            set { reglages.SetValueString(nameof(FiltreSerieTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>Dithering toutes les N photos (défaut : 1 = chaque photo).</summary>
        public string DitherFrequenceTexte {
            get => reglages.GetValueString(nameof(DitherFrequenceTexte), "1");
            set { reglages.SetValueString(nameof(DitherFrequenceTexte), value); RaisePropertyChanged(); }
        }

        /// <summary>« environ 25 min » : durée prévisible de la série.</summary>
        public string DureeEstimeeTexte {
            get {
                int nb = EntierOuDefaut(NbPhotosTexte, 0);
                double pose = DoubleOuDefaut(PoseSecondesTexte, 0);
                if (nb <= 0 || pose <= 0) { return ""; }
                var duree = TimeSpan.FromSeconds(nb * (pose + MargeParPhotoSecondes));
                return Langue.T("Durée totale : environ ") + FormatDuree(duree)
                    + Langue.T(" (fin vers ") + CalculsNuit.HeureDans(DateTime.Now, duree.TotalMinutes).ToString(Langue.FormatHeure) + ")";
            }
        }

        // Conversions texte -> nombre, tolérantes (virgule française acceptée)
        private static int EntierOuDefaut(string texte, int defaut) {
            return int.TryParse(texte?.Trim(), out var i) && i > 0 ? i : defaut;
        }

        /// <summary>Comme EntierOuDefaut, mais zéro est accepté : un gain ou un
        /// offset à 0 est un vrai réglage.</summary>
        private static int ZeroOuPlus(string texte, int defaut) {
            return int.TryParse(texte?.Trim(), out var i) && i >= 0 ? i : defaut;
        }

        private static double DoubleOuDefaut(string texte, double defaut) {
            texte = texte?.Trim().Replace(',', '.');
            return double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 0 ? d : defaut;
        }

        private static string FormatDuree(TimeSpan duree) => CalculsNuit.TexteDuree(duree);
    }
}
