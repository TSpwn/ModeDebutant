using NINA.Profile.Interfaces;
using NINA.Profile;
using System.ComponentModel;
using System;
using NINA.Plugin;
using NINA.Plugin.Interfaces;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using System.Windows.Input;

namespace ModeDebutant {

    /// <summary>
    /// La classe principale du plugin.
    ///
    /// Comment N.I.N.A. trouve-t-il notre plugin ?
    /// - Au démarrage, N.I.N.A. scanne le dossier Plugins et cherche dans
    ///   chaque DLL une classe marquée [Export(typeof(IPluginManifest))].
    ///   C'est un système de "prise électrique" standard (appelé MEF) :
    ///   nous exposons la prise, N.I.N.A. s'y branche.
    /// - La classe de base "PluginBase" (fournie par N.I.N.A.) lit toute
    ///   seule la carte d'identité écrite dans Properties\AssemblyInfo.cs
    ///   (nom, version, description...). Nous n'avons donc rien à recopier ici.
    ///
    /// La classe est vide, et c'est voulu : tout le plugin vit dans ses
    /// deux panneaux, que N.I.N.A. découvre de la même façon (prise
    /// [Export(typeof(IDockableVM))]) :
    ///   - AlignementPolaire\  : l'alignement polaire guidé (pilote TPPA) ;
    ///   - Sequenceur\         : le séquenceur simplifié.
    /// Commandes.cs et Calculs.cs sont partagés par les deux.
    /// </summary>
    [Export(typeof(IPluginManifest))]
    public class ModeDebutantPlugin : PluginBase, INotifyPropertyChanged, ISuitLaLangue {

        private readonly IPluginOptionsAccessor reglages;

        public event PropertyChangedEventHandler PropertyChanged;

        [ImportingConstructor]
        public ModeDebutantPlugin(IProfileService profil) {
            // Le même identifiant que les panneaux : les réglages sont communs
            reglages = new PluginOptionsAccessor(profil, Guid.Parse("3d87e151-d363-4708-bce9-5db3356abccc"));
            this.profil = profil;
            profil.ProfileChanged += QuandProfilChange;
            Langue.Suivre(this);
        }

        private readonly IProfileService profil;

        private void QuandProfilChange(object sender, EventArgs e) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InfosDuLieuParInternet)));

        /// <summary>N.I.N.A. se ferme : on arrête nos minuteurs et on se désabonne de tout (voir Fermeture.cs).</summary>
        public override async Task Teardown() {
            profil.ProfileChanged -= QuandProfilChange;
            await FilInterface.FaireEtAttendre("fermeture", Soiree.SoireeLien.Fermer);
            await base.Teardown();
        }

        // ---- La langue (le même bouton que dans la fenêtre « Ma soirée ») ----

        public ICommand ChangerLangueCommand { get; } = new CommandeSimple(Langue.Basculer);
        public string LangueBoutonTexte => Langue.AutreLangue;
        void ISuitLaLangue.LangueChangee() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LangueBoutonTexte)));

        /// <summary>La case de la page d'options (voir InfosDuLieu.cs).</summary>
        public bool InfosDuLieuParInternet {
            get => InfosDuLieu.Autorisees(reglages);
            set {
                reglages.SetValueBoolean(InfosDuLieu.Reglage, value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InfosDuLieuParInternet)));
            }
        }
    }
}
