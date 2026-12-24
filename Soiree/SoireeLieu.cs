using System;
using System.Windows.Input;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Votre lieu, dans « Ma soirée ». Sans lui, N.I.N.A. vous croit à 0°, 0°
    /// (en plein océan) et toutes les heures de nuit seraient fausses : on ne
    /// les affiche donc pas, et un bouton propose de vous localiser.
    ///
    /// La recherche elle-même est celle du panneau d'alignement (voir
    /// AlignementPosition.cs) : une seule façon de faire, à un seul endroit.
    /// </summary>
    public partial class SoireeVM {

        /// <summary>true = latitude ET longitude à zéro dans le profil : réglage oublié.</summary>
        public bool LieuNonRegle { get; private set; }

        /// <summary>« Me localiser » : ouvre le volet du ciel (on y lit la réponse) et cherche par Internet.</summary>
        public ICommand MeLocaliserCommand { get; private set; }

        private void InitialiserLieu() {
            MeLocaliserCommand = new CommandeSimple(() => {
                MaterielOuvert = true;
                Alignement.LocaliserParInternetCommand.Execute(null);
            });
            profil.LocationChanged += QuandLieuChange;
        }

        /// <summary>Le lieu vient de changer, ici ou dans N.I.N.A. : la nuit et la Lune se recalculent tout de suite.</summary>
        private void QuandLieuChange(object sender, EventArgs e) =>
            FilInterface.Faire("changement de lieu (Ma soirée)", () => {
                cielCalculeLe = DateTime.MinValue;
                Rafraichir();
            });

        private (double latitude, double longitude, double altitude) LieuDuProfil() {
            var astro = profil.ActiveProfile.AstrometrySettings;
            return (astro.Latitude, astro.Longitude, astro.Elevation);
        }

        /// <summary>À chaque tic : sans lieu, on efface les heures au lieu d'en montrer de fausses.</summary>
        private void RafraichirLieu() {
            var (latitude, longitude, _) = LieuDuProfil();
            bool sansLieu = Calculs.SansLieu(latitude, longitude);
            if (sansLieu) {
                debutNuit = finNuit = null;
                Poser(nameof(AltitudesSoleil), AltitudesSoleil, null, v => AltitudesSoleil = v);
                Poser(nameof(NuitTexte), NuitTexte, Langue.T("Réglez-le pour avoir les heures de la nuit"), v => NuitTexte = v);
            } else if (LieuNonRegle) {
                NuitTexte = Langue.T("Calcul de la nuit…");
                RaisePropertyChanged(nameof(NuitTexte));
            }
            Poser(nameof(LieuNonRegle), LieuNonRegle, sansLieu, v => LieuNonRegle = v);
        }
    }
}
