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

    /// <summary>La position du lieu d'observation.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Position du lieu d'observation
        // C'est LA donnée dont tout dépend (hémisphère -> sens des consignes,
        // calculs de TPPA). N.I.N.A. la cache dans Options > Général : ici,
        // elle est affichée en clair, modifiable, et réglable par Internet.
        // ------------------------------------------------------------------

        // Un seul client web pour tout le panneau (règle .NET : on ne crée
        // pas un client par requête). Délai court : c'est un bonus, pas vital.
        private static readonly HttpClient clientWeb = CreerClientWeb();

        private static HttpClient CreerClientWeb() {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CarteDeVisite.PourInternet);
            return client;
        }

        /// <summary>« 48,857° N · 2,351° E — hémisphère Nord »</summary>
        public string PositionTexte { get; private set; } = "";

        /// <summary>La ville correspondante, trouvée par Internet (vide sinon).</summary>
        public string VilleTexte { get; private set; } = "";

        /// <summary>true = latitude ET longitude à zéro : réglage oublié.</summary>
        public bool PositionNonReglee { get; private set; }

        /// <summary>true = la recherche par Internet est partie, sa réponse n'est pas encore là.</summary>
        public bool LocalisationEnCours { get; private set; }

        /// <summary>true = le petit formulaire de saisie manuelle est ouvert.</summary>
        public bool ModificationPositionOuverte { get; private set; }

        public string LatitudeSaisie { get; set; } = "";
        public string LongitudeSaisie { get; set; } = "";
        public string AltitudeSaisie { get; set; } = "";

        /// <summary>Petit message sous la carte position (résultat, erreur...).</summary>
        public string MessagePosition { get; private set; } = "";

        public ICommand OuvrirModificationPositionCommand { get; }
        public ICommand EnregistrerPositionCommand { get; }
        public ICommand LocaliserParInternetCommand { get; }

        private void RafraichirPosition() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            double altitude = profileService.ActiveProfile.AstrometrySettings.Elevation;

            PositionNonReglee = Calculs.SansLieu(lat, lon);

            PositionTexte = Math.Abs(lat).ToString("0.###", Langue.Culture) + "° " + (lat >= 0 ? "N" : "S")
                + "  ·  " + Math.Abs(lon).ToString("0.###", Langue.Culture) + "° " + (lon >= 0 ? "E" : Langue.EnAnglais ? "W" : "O")
                + "  ·  " + altitude.ToString("0") + " m"
                + Langue.T("  —  hémisphère ") + (lat >= 0 ? Langue.T("Nord") : Langue.T("Sud"));

            RaisePropertyChanged(nameof(PositionTexte));
            RaisePropertyChanged(nameof(PositionNonReglee));
        }

        /// <summary>
        /// Retrouve le nom de la ville depuis les coordonnées (service gratuit
        /// BigDataCloud, sans clé). Échec silencieux : la ville est un confort,
        /// jamais un blocage (pas d'Internet au fond du jardin = pas grave).
        /// </summary>
        private async void ChercherVille() {
            double lat = profileService.ActiveProfile.AstrometrySettings.Latitude;
            double lon = profileService.ActiveProfile.AstrometrySettings.Longitude;
            // L'ancienne ville ne correspond plus : mieux vaut rien qu'un faux nom
            VilleTexte = "";
            RaisePropertyChanged(nameof(VilleTexte));
            if (Math.Abs(lat) < 0.001 && Math.Abs(lon) < 0.001) { return; }
            if (!InfosDuLieu.Autorisees(reglages)) { return; }
            try {
                var url = "https://api.bigdatacloud.net/data/reverse-geocode-client?latitude="
                    + InfosDuLieu.Arrondir(lat)
                    + "&longitude=" + InfosDuLieu.Arrondir(lon)
                    + "&localityLanguage=" + (Langue.EnAnglais ? "en" : "fr");
                var json = await clientWeb.GetStringAsync(url);

                // La position a changé pendant la recherche : cette réponse
                // est périmée, celle de la nouvelle position va arriver.
                var lieu = profileService.ActiveProfile.AstrometrySettings;
                if (lieu.Latitude != lat || lieu.Longitude != lon) { return; }

                using var doc = JsonDocument.Parse(json);

                string ville = LireChampJson(doc, "city");
                if (string.IsNullOrWhiteSpace(ville)) { ville = LireChampJson(doc, "locality"); }
                string pays = LireChampJson(doc, "countryName");

                VilleTexte = string.IsNullOrWhiteSpace(ville)
                    ? ""
                    : "📍 " + ville + (string.IsNullOrWhiteSpace(pays) ? "" : " (" + pays + ")");
                RaisePropertyChanged(nameof(VilleTexte));
            } catch (Exception ex) {
                // Pas d'Internet ou service indisponible : on n'affiche rien
                ErreurIgnoree.Noter("retrouver le nom de la ville", ex);
            }
        }

        private static string LireChampJson(JsonDocument doc, string nom) {
            return doc.RootElement.TryGetProperty(nom, out var element) && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;
        }

        /// <summary>
        /// Altitude du terrain à une position donnée (service gratuit
        /// open-meteo, sans clé). null = pas de réponse exploitable.
        /// Seulement pour la position trouvée par Internet, donc celle d'une
        /// ville : jamais la position exacte saisie à la main.
        /// </summary>
        private static async Task<double?> ChercherAltitude(double lat, double lon) {
            try {
                var url = "https://api.open-meteo.com/v1/elevation?latitude="
                    + lat.ToString(CultureInfo.InvariantCulture)
                    + "&longitude=" + lon.ToString(CultureInfo.InvariantCulture);
                var json = await clientWeb.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                // Réponse : { "elevation": [123.0] }
                if (doc.RootElement.TryGetProperty("elevation", out var tableau)
                    && tableau.ValueKind == JsonValueKind.Array && tableau.GetArrayLength() > 0
                    && tableau[0].ValueKind == JsonValueKind.Number) {
                    return tableau[0].GetDouble();
                }
            } catch (Exception ex) {
                // Sans Internet ou service en panne : tant pis, pas d'altitude
                ErreurIgnoree.Noter("retrouver l'altitude du lieu", ex);
            }
            return null;
        }

        /// <summary>Ouvre/ferme la saisie manuelle, préremplie avec les valeurs actuelles.</summary>
        private void OuvrirModificationPosition() {
            ModificationPositionOuverte = !ModificationPositionOuverte;
            if (ModificationPositionOuverte) {
                LatitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
                LongitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
                AltitudeSaisie = profileService.ActiveProfile.AstrometrySettings.Elevation.ToString("0", CultureInfo.InvariantCulture);
                MessagePosition = Langue.T("Latitude : positif = Nord. Longitude : positif = Est, négatif = Ouest. Trouvez vos valeurs sur Google Maps (clic droit sur votre maison). Altitude : à ±100 m près, c'est très bien.");
            } else {
                MessagePosition = "";
            }
            RaisePropertyChanged(nameof(ModificationPositionOuverte));
            RaisePropertyChanged(nameof(LatitudeSaisie));
            RaisePropertyChanged(nameof(LongitudeSaisie));
            RaisePropertyChanged(nameof(AltitudeSaisie));
            RaisePropertyChanged(nameof(MessagePosition));
        }

        /// <summary>Enregistre la saisie manuelle dans le profil N.I.N.A.
        /// (API officielle : TPPA et tout N.I.N.A. voient le changement).</summary>
        private void EnregistrerPosition() {
            var latTexte = LatitudeSaisie?.Trim().Replace(',', '.');
            var lonTexte = LongitudeSaisie?.Trim().Replace(',', '.');
            var altTexte = AltitudeSaisie?.Trim().Replace(',', '.');

            if (!double.TryParse(latTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !double.TryParse(lonTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
                || !(Math.Abs(lat) <= 90) || !(Math.Abs(lon) <= 180)) { // écrit ainsi, « NaN » est refusé aussi
                MessagePosition = Langue.T("⚠ Valeurs illisibles. Attendu : des degrés décimaux, ex. 48,8566 et 2,3522 (latitude entre -90 et 90, longitude entre -180 et 180).");
                RaisePropertyChanged(nameof(MessagePosition));
                return;
            }

            // Altitude : champ facultatif — vide ou illisible = inchangée
            // (bornes larges : mer Morte -430 m, observatoires ~5000 m)
            bool altValide = double.TryParse(altTexte, NumberStyles.Float, CultureInfo.InvariantCulture, out var alt)
                && alt >= -450 && alt <= 9000;

            profileService.ChangeLatitude(lat);
            profileService.ChangeLongitude(lon);
            if (altValide) { profileService.ChangeElevation(alt); }
            ModificationPositionOuverte = false;
            MessagePosition = Langue.T("✅ Position enregistrée dans le profil N.I.N.A.");
            RaisePropertyChanged(nameof(ModificationPositionOuverte));
            RaisePropertyChanged(nameof(MessagePosition));
            // L'affichage et la ville se rafraîchissent via LocationChanged
        }

        private class LieuChange : Exception { }

        /// <summary>Le profil et sa position, pour voir s'ils changent pendant une recherche.</summary>
        private (object profil, double latitude, double longitude) LieuActuel() {
            var profil = profileService.ActiveProfile;
            return (profil, profil.AstrometrySettings.Latitude, profil.AstrometrySettings.Longitude);
        }

        /// <summary>
        /// Localisation par Internet (adresse IP, service gratuit ipapi.co) :
        /// précision « à la ville près », largement suffisante pour
        /// l'alignement polaire. Rien n'est enregistré si la requête échoue.
        /// </summary>
        private async void LocaliserParInternet() {
            if (LocalisationEnCours) { return; } // deux clics de suite : une seule recherche
            LocalisationEnCours = true;
            RaisePropertyChanged(nameof(LocalisationEnCours));
            MessagePosition = Langue.T("🌍 Recherche de votre position par Internet…");
            RaisePropertyChanged(nameof(MessagePosition));
            var depart = LieuActuel();
            try {
                var json = await clientWeb.GetStringAsync("https://ipapi.co/json/");
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("latitude", out var latElement)
                    || !doc.RootElement.TryGetProperty("longitude", out var lonElement)
                    || latElement.ValueKind != JsonValueKind.Number
                    || lonElement.ValueKind != JsonValueKind.Number) {
                    throw new Exception(Langue.T("réponse sans coordonnées"));
                }

                double lat = latElement.GetDouble();
                double lon = lonElement.GetDouble();
                // Autre profil, ou position saisie à la main entre-temps : votre
                // choix passe avant cette réponse, qui arrive trop tard.
                if (LieuActuel() != depart) { throw new LieuChange(); }
                profileService.ChangeLatitude(lat);
                profileService.ChangeLongitude(lon);
                var trouve = LieuActuel();

                // L'adresse IP ne donne pas l'altitude : on la déduit du
                // relief à cet endroit (service gratuit open-meteo).
                // Bonus silencieux : sans réponse, l'altitude reste inchangée.
                double? altitude = await ChercherAltitude(lat, lon);
                if (LieuActuel() != trouve) { throw new LieuChange(); }
                if (altitude.HasValue) { profileService.ChangeElevation(altitude.Value); }

                string ville = LireChampJson(doc, "city");
                MessagePosition = Langue.T("✅ Position réglée") + (string.IsNullOrWhiteSpace(ville) ? "" : Langue.T(" près de ") + ville)
                    + (altitude.HasValue ? Langue.T(", altitude ") + altitude.Value.ToString("0") + " m" : "")
                    + Langue.T(" (précision : la ville — suffisant pour l'alignement).");
                ModificationPositionOuverte = false;
                RaisePropertyChanged(nameof(ModificationPositionOuverte));
            } catch (LieuChange) {
                MessagePosition = Langue.T("La position a changé pendant la recherche : c'est la vôtre qui est gardée.");
            } catch (Exception ex) {
                ErreurIgnoree.Noter("localiser l'ordinateur par Internet", ex);
                MessagePosition = Langue.T("⚠ Localisation impossible (pas d'Internet ? service indisponible ?). Utilisez « Modifier à la main ».");
            }
            LocalisationEnCours = false;
            RaisePropertyChanged(nameof(LocalisationEnCours));
            RaisePropertyChanged(nameof(MessagePosition));
        }
    }
}
