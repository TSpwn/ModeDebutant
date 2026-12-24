using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ModeDebutant.Soiree;
using NINA.Profile.Interfaces;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Les écrans (.xaml) relus comme du texte : chaque liaison vise quelque
    /// chose qui existe. Voir LiaisonsXaml. Un nouvel écran est contrôlé d'office.
    /// </summary>
    public class LiaisonsEcransTests {

        public static IEnumerable<object[]> Ecrans => Sources.Fichiers(".xaml").Select(f => new object[] { Sources.Nom(f) });

        /// <summary>Un bloc (UserControl) reçoit son cerveau de l'écran où il est posé : on va l'y chercher.</summary>
        private static readonly Lazy<Dictionary<Type, Type>> Blocs = new Lazy<Dictionary<Type, Type>>(() =>
            Sources.Fichiers(".xaml").SelectMany(f => new LiaisonsXaml(f, File.ReadAllText(f)).Blocs)
                .GroupBy(b => b.Key, b => b.Value).ToDictionary(g => g.Key, g => g.First()));

        [Theory]
        [MemberData(nameof(Ecrans))]
        public void Chaque_liaison_vise_une_propriete_qui_existe(string ecran) {
            var lu = new LiaisonsXaml(ecran, File.ReadAllText(Path.Combine(Sources.Racine, ecran)), Blocs.Value);
            Assert.True(lu.Fautes.Count == 0, lu.Fautes.Count + " liaison(s) à revoir sur " + lu.Verifiees + " :" + Environment.NewLine
                + string.Join(Environment.NewLine, lu.Fautes));
        }

        /// <summary>Une couleur ou un style demandé par {DynamicResource …} et qui n'existe pas :
        /// WPF ne dit rien du tout, le texte prend simplement une autre couleur.</summary>
        [Fact]
        public void Chaque_ressource_demandee_existe() {
            // (sans les commentaires, qui donnent des exemples)
            var ecrans = Sources.Fichiers(".xaml").ToDictionary(Sources.Nom, f => Regex.Replace(File.ReadAllText(f), "<!--.*?-->", "", RegexOptions.Singleline));
            var connues = ecrans.Values.SelectMany(t => Regex.Matches(t, "x:Key=\"([^\"{]+)\"")).Select(m => m.Groups[1].Value).ToHashSet();
            connues.UnionWith(EcransTests.CouleursDeNina.Keys);
            var inconnues = ecrans.SelectMany(e => Regex.Matches(e.Value, @"\{(?:Static|Dynamic)Resource\s+([^\s,{}]+)")
                .Select(m => m.Groups[1].Value).Where(c => !connues.Contains(c)).Select(c => e.Key + " : " + c)).Distinct().ToList();
            Assert.Empty(inconnues);
        }

        /// <summary>Le contrôle lui-même : une faute de chaque sorte doit être vue.</summary>
        [Theory]
        [InlineData("<TextBlock Text='{Binding Titre}' />", "Titre")]
        [InlineData("<TextBlock Text='{Binding Alignement.Nuage}' />", "Nuage")]
        [InlineData("<TextBlock><TextBlock.Text><MultiBinding><Binding Path='Nuage' /></MultiBinding></TextBlock.Text></TextBlock>", "Nuage")]
        [InlineData("<ItemsControl ItemsSource='{Binding Etapes}'><ItemsControl.ItemTemplate><DataTemplate><TextBlock Text='{Binding Alignement}' /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>", "EtapeSoiree")]
        [InlineData("<Button Command='{Binding Alignement}' />", "pas une commande")]
        [InlineData("<TextBox Text='{Binding Etapes.Count}' />", "Mode=OneWay")]
        [InlineData("<TextBlock Tag='{Binding Text, ElementName=Personne}' />", "Personne")]
        [InlineData("<TextBlock Tag='{Binding Nuage, RelativeSource={RelativeSource Self}}' />", "Nuage")]
        [InlineData("<TextBlock xmlns:md='clr-namespace:ModeDebutant' Tag='{Binding (md:Habillage.Icone), RelativeSource={RelativeSource Self}}' />", "Path=")]
        public void Le_controle_voit_les_fautes(string morceau, string attendu) {
            string ecran = "<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' "
                + "x:Class='ModeDebutant.Soiree.SoireeFenetre'>" + morceau + "</Window>";
            Assert.Contains(attendu, Assert.Single(new LiaisonsXaml("essai", ecran).Fautes));
        }
    }

    /// <summary>Le chargement des écrans a besoin d'une application WPF, unique
    /// dans le programme : ce groupe passe seul, après tous les autres.</summary>
    [CollectionDefinition("Écrans", DisableParallelization = true)]
    public class GroupeEcrans { }

    /// <summary>
    /// Les écrans chargés pour de vrai, avec de vrais cerveaux et de faux
    /// appareils, puis mis en page sans être affichés. WPF tait ses ennuis
    /// (liaison cassée, valeur refusée) dans un journal que personne ne lit :
    /// ici, on le lit.
    /// </summary>
    [Collection("Écrans")]
    public class EcransTests {

        [Fact]
        public void Tous_les_ecrans_se_chargent_sans_rien_reprocher() {
            using var fil = new FilEcran();
            var plaintes = new Plaintes();
            var vus = new List<string>();
            fil.Faire(OuvrirApplication);
            try {
                using var alignement = new BancAlignement(fil);
                using var sequenceur = new BancSequenceur(ecran: fil);
                var profils = Faux.De<IProfileService>();
                Faux.Derriere(profils).Repondre("get_ActiveProfile", _ => sequenceur.Profil);

                fil.Faire(() => {
                    plaintes.Ecouter();
                    var soiree = new SoireeVM(alignement.VM, sequenceur.VM, sequenceur.FausseCamera, sequenceur.FausseMonture, profils);
                    var cerveaux = new object[] { alignement.VM, sequenceur.VM, soiree, (Action)(() => { }) };

                    foreach (var fichier in Sources.Fichiers(".xaml").Select(Sources.Nom)) {
                        plaintes.Ecran = fichier;
                        string classe = Regex.Match(File.ReadAllText(Path.Combine(Sources.Racine, fichier)), "x:Class=\"([^\"]+)\"").Groups[1].Value;
                        var type = classe == "" ? null : typeof(Langue).Assembly.GetType(classe, true);
                        if (type != null && typeof(Window).IsAssignableFrom(type)) {
                            var fenetre = (Window)Construire(type, cerveaux);
                            MettreEnPage((FrameworkElement)fenetre.Content);
                        } else if (type != null && typeof(FrameworkElement).IsAssignableFrom(type)) {
                            // (un bloc : il se retrouvera aussi, avec son cerveau, dans l'écran qui le contient)
                            MettreEnPage((FrameworkElement)Construire(type, cerveaux));
                        } else {
                            // (un dictionnaire ne prépare ses ressources que si on les demande)
                            var fiches = type != null ? (ResourceDictionary)Activator.CreateInstance(type)
                                : new ResourceDictionary { Source = new Uri("pack://application:,,,/ModeDebutant;component/" + fichier) };
                            foreach (var cle in fiches.Keys.Cast<object>().ToList()) {
                                try {
                                    if (fiches[cle] == null) { plaintes.WriteLine("la ressource « " + cle + " » est vide"); }
                                } catch (Exception ex) { plaintes.WriteLine("la ressource « " + cle + " » ne se charge pas : " + ex.Message + " " + ex.InnerException?.Message); continue; }
                                if (fiches[cle] is DataTemplate gabarit && cle is string nom && (nom.EndsWith("_Dockable") || nom.EndsWith("_Options"))) {
                                    // (comme N.I.N.A. : le cerveau pour contenu, le gabarit pour l'habiller)
                                    var panneau = new ContentPresenter { Content = cerveaux.FirstOrDefault(c => nom == c.GetType().FullName + "_Dockable") ?? (nom.EndsWith("_Options") ? new ModeDebutantPlugin(profils) : new object()), ContentTemplate = gabarit };
                                    MettreEnPage(panneau);
                                    vus.Add(nom);
                                }
                            }
                        }
                        vus.Add(fichier);
                    }
                });
            } finally {
                fil.Faire(() => { plaintes.Cesser(); FermerApplication(); });
            }
            Assert.Equal(3, vus.Count(v => v.StartsWith("ModeDebutant.") || v.EndsWith("_Options")));   // les 2 panneaux et la page d'options
            Assert.True(plaintes.Liste.Count == 0, plaintes.Liste.Count + " reproche(s) de WPF :" + Environment.NewLine
                + string.Join(Environment.NewLine, plaintes.Liste));
        }

        private static object Construire(Type type, object[] cerveaux) {
            var constructeur = type.GetConstructors().Single();
            return constructeur.Invoke(constructeur.GetParameters().Select(p => cerveaux.FirstOrDefault(p.ParameterType.IsInstanceOfType)
                ?? throw new InvalidOperationException(type.Name + " réclame un " + p.ParameterType.Name + " : apprenez à ce test à en fabriquer un")).ToArray());
        }

        /// <summary>Mesure et place tout, comme à l'affichage (les listes créent alors leurs lignes), sans ouvrir de fenêtre.</summary>
        private static void MettreEnPage(FrameworkElement ecran) {
            var place = new Size(1200, 800);
            ecran.Measure(place);
            ecran.Arrange(new Rect(place));
            // Les liaisons travaillent en arrière-plan : on leur laisse la main
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            ecran.UpdateLayout();
        }

        // ---- L'application, le temps du test ----

        /// <summary>Les couleurs que N.I.N.A. prête au plugin.</summary>
        internal static readonly Dictionary<string, Color> CouleursDeNina = new Dictionary<string, Color> {
            ["BackgroundBrush"] = Colors.Black, ["PrimaryBrush"] = Colors.White,
            ["ButtonBackgroundBrush"] = Colors.DimGray, ["ButtonForegroundBrush"] = Colors.White
        };

        internal static void OuvrirApplication() {
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var (nom, couleur) in CouleursDeNina) {
                application.Resources[nom] = new SolidColorBrush(couleur);
            }
        }

        /// <summary>WPF n'admet qu'une application par programme, pour toujours : on lui
        /// fait oublier celle-ci, sinon un test joué ensuite croirait N.I.N.A. ouvert.</summary>
        internal static void FermerApplication() {
            const BindingFlags statique = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(Application).GetField("_appInstance", statique).SetValue(null, null);
            typeof(Application).GetField("_appCreatedInThisAppDomain", statique).SetValue(null, false);
            Assert.Null(Application.Current);
        }

        /// <summary>Le journal de WPF : liaisons cassées et valeurs refusées.</summary>
        private sealed class Plaintes : TraceListener {
            public readonly List<string> Liste = new List<string>();
            public string Ecran = "";
            private readonly StringBuilder ligne = new StringBuilder();
            private static TraceSource[] Journaux => new[] { PresentationTraceSources.DataBindingSource, PresentationTraceSources.ResourceDictionarySource, PresentationTraceSources.MarkupSource };

            public void Ecouter() {
                PresentationTraceSources.Refresh();
                foreach (var j in Journaux) { j.Listeners.Add(this); j.Switch.Level = SourceLevels.Warning; }
            }
            public void Cesser() {
                foreach (var j in Journaux) { j.Listeners.Remove(this); j.Switch.Level = SourceLevels.Off; }
            }
            public override void Write(string message) => ligne.Append(message);
            public override void WriteLine(string message) {
                string plainte = Ecran + " : " + ligne.Append(message);
                ligne.Clear();
                if (!Liste.Contains(plainte)) { Liste.Add(plainte); }
            }
        }
    }
}
