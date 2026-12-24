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

    /// <summary>La météo de la nuit (open-meteo).</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Météo de la nuit (couverture nuageuse, service gratuit open-meteo)
        // ------------------------------------------------------------------

        // Les prévisions heure par heure : (heure locale, % de nuages)
        private List<Tuple<DateTime, int>> previsionsNuages;

        // Heure de la dernière lecture réussie (ou tentée) de la météo
        private DateTime meteoChargeeLe;

        // Premier clic sur GO avec un souci (météo, aube, cible basse,
        // disque plein) = avertissements ; second clic = on y va quand
        // même (c'est vous le chef).
        //
        // On retient QUELS soucis ont été montrés (et quand) : le second clic
        // ne lance que si la liste est la même et qu'on a eu le temps de la
        // lire. Avant, un simple booléen : un double-clic sur GO passait
        // outre sans rien montrer, et un souci apparu entre les deux clics
        // (réglage changé, cible changée) n'était jamais affiché.
        private string soucisAffiches = "";
        private DateTime soucisAffichesLe;

        /// <summary>Le libellé du gros bouton : il change quand des
        /// avertissements attendent une confirmation.</summary>
        public string TexteBoutonGo => string.IsNullOrEmpty(soucisAffiches)
            ? Langue.T("▶  LANCER LA SÉRIE")
            : Langue.T("▶  LANCER QUAND MÊME");

        /// <summary>Un réglage a changé : les avertissements affichés ne
        /// valent plus rien, le prochain clic re-vérifiera tout.</summary>
        private void OublierConfirmation() {
            if (string.IsNullOrEmpty(soucisAffiches)) { return; }
            soucisAffiches = "";
            Avertissement = "";
            RaisePropertyChanged(nameof(Avertissement));
            RaisePropertyChanged(nameof(TexteBoutonGo));
        }

        /// <summary>Résumé : « Ciel dégagé de 22 h à 2 h, nuages ensuite ».</summary>
        public string MeteoTexte { get; private set; } = "";

        /// <summary>La frise : « 21h★ 22h★ 23h☆ 0h☁ … »</summary>
        public string MeteoFrise { get; private set; } = "";

        public ICommand ActualiserMeteoCommand { get; }

        private async Task ChargerMeteo() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            if (Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001) { return; } // position non réglée
            if (!InfosDuLieu.Autorisees(reglages)) { return; }

            meteoChargeeLe = DateTime.UtcNow;
            try {
                var url = "https://api.open-meteo.com/v1/forecast?latitude="
                    + InfosDuLieu.Arrondir(lat)
                    + "&longitude=" + InfosDuLieu.Arrondir(lon)
                    + "&hourly=cloud_cover&forecast_days=2&timezone=auto";
                var json = await clientWeb.GetStringAsync(url);

                // Le lieu a changé pendant la recherche : cette réponse est
                // périmée, celle du nouveau lieu va arriver.
                if (!MemeLieu(lat, lon)) { return; }

                var previsions = new List<Tuple<DateTime, int>>();
                using (var doc = System.Text.Json.JsonDocument.Parse(json)) {
                    var horaire = doc.RootElement.GetProperty("hourly");
                    var heures = horaire.GetProperty("time");
                    var nuages = horaire.GetProperty("cloud_cover");
                    for (int i = 0; i < heures.GetArrayLength() && i < nuages.GetArrayLength(); i++) {
                        if (nuages[i].ValueKind != System.Text.Json.JsonValueKind.Number) { continue; }
                        previsions.Add(Tuple.Create(
                            DateTime.Parse(heures[i].GetString(), CultureInfo.InvariantCulture),
                            (int)nuages[i].GetDouble()));
                    }
                }
                previsionsNuages = previsions;
                ResumerMeteo();
            } catch (Exception ex) {
                // Pas d'Internet ou service en panne : la carte météo
                // disparaît simplement (jamais bloquant)
                ErreurIgnoree.Noter("lire la météo", ex);
                if (!MemeLieu(lat, lon)) { return; }
                MeteoTexte = "";
                MeteoFrise = "";
                RaisePropertyChanged(nameof(MeteoTexte));
                RaisePropertyChanged(nameof(MeteoFrise));
            }
        }

        private bool MemeLieu(double lat, double lon) {
            var lieu = profileService.ActiveProfile.AstrometrySettings;
            return lieu.Latitude == lat && lieu.Longitude == lon;
        }

        /// <summary>Traduit les pourcentages en une phrase et une frise lisibles.</summary>
        private void ResumerMeteo() {
            // La « nuit » étudiée : de ce soir 21 h (ou maintenant si on y
            // est déjà) jusqu'à demain 6 h
            var maintenant = DateTime.Now;
            var debutNuit = maintenant.Date.AddHours(21);
            if (maintenant > debutNuit) { debutNuit = new DateTime(maintenant.Year, maintenant.Month, maintenant.Day, maintenant.Hour, 0, 0); }
            var finNuit = maintenant.Date.AddDays(1).AddHours(6);
            if (maintenant.Hour < 6) { debutNuit = maintenant.Date.AddHours(maintenant.Hour); finNuit = maintenant.Date.AddHours(6); }

            var nuit = previsionsNuages.Where(p => p.Item1 >= debutNuit && p.Item1 <= finNuit).ToList();
            if (nuit.Count == 0) { return; }

            // La frise, toutes les heures. Des étoiles et des nuages — plus
            // de soleil : un « ☀ » à minuit pour dire « ciel dégagé », ça
            // faisait hésiter.
            var frise = "";
            foreach (var p in nuit) {
                string symbole = p.Item2 < 25 ? "★" : p.Item2 < 50 ? "☆" : p.Item2 < 75 ? "☁" : "☁☁";
                frise += p.Item1.Hour + (Langue.EnAnglais ? " " : "h") + symbole + "  ";
            }
            MeteoFrise = frise.TrimEnd() + Langue.T("\n★ dégagé · ☆ voilé · ☁ nuageux · ☁☁ couvert");

            // La phrase : on cherche la plus longue période dégagée (≤ 35 %)
            int debutMeilleur = -1, longueurMeilleure = 0, debutCourant = -1, longueurCourante = 0;
            for (int i = 0; i < nuit.Count; i++) {
                if (nuit[i].Item2 <= 35) {
                    if (debutCourant < 0) { debutCourant = i; }
                    longueurCourante++;
                    if (longueurCourante > longueurMeilleure) { longueurMeilleure = longueurCourante; debutMeilleur = debutCourant; }
                } else {
                    debutCourant = -1; longueurCourante = 0;
                }
            }

            if (longueurMeilleure == 0) {
                MeteoTexte = Langue.T("☁ Très nuageux toute la nuit — pas la bonne nuit pour une longue série.");
            } else if (longueurMeilleure == nuit.Count || (nuit.Count >= 6 && longueurMeilleure == nuit.Count - 1)) {
                // Une seule heure voilée sur une longue nuit ne change rien ; sur deux ou trois heures, si
                MeteoTexte = Langue.T("✨ Ciel dégagé toute la nuit — foncez !");
            } else {
                var de = nuit[debutMeilleur].Item1;
                var jusqua = nuit[debutMeilleur + longueurMeilleure - 1].Item1.AddHours(1);
                MeteoTexte = Langue.T("Ciel dégagé de ") + de.Hour + Langue.T(" h à ") + jusqua.Hour + Langue.T(" h, nuageux le reste de la nuit.");
            }
            RaisePropertyChanged(nameof(MeteoTexte));
            RaisePropertyChanged(nameof(MeteoFrise));
        }
    }
}
