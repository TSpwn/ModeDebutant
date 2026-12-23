using ModeDebutant;
using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Equipment.MyTelescope;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BancEcrans {

    /// <summary>
    /// Le décor : le thème de N.I.N.A. (ses vrais styles, tirés de ses
    /// briques), des appareils figurants et les vrais cerveaux des écrans.
    /// Tout ce qui est « personnel » est inventé : « Observatoire de démonstration ».
    /// </summary>
    internal class Decor {

        public readonly Application Appli;
        public readonly NINA.Profile.Profile Profil;
        public readonly AlignementPolaireDockableVM Alignement;
        public readonly SequenceurDockableVM Sequenceur;
        public readonly SoireeVM Soiree;
        public readonly CameraInfo Camera = new CameraInfo();
        public readonly TelescopeInfo Monture = new TelescopeInfo();
        public readonly GuiderInfo Guidage = new GuiderInfo();
        public readonly ImageSource PhotoCiel = FabriquerPhoto(true), PhotoEtoiles = FabriquerPhoto(false);

        public Decor() {
            Appli = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            // Position à (0, 0) pendant la construction : les panneaux ne
            // cherchent alors ni météo ni ville (aucun appel à Internet).
            Profil = new NINA.Profile.Profile("Observatoire de démonstration");
            Profil.ImageFileSettings.FilePath = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE"), "Photos");
            Profil.TelescopeSettings.FocalLength = 135;
            Profil.TelescopeSettings.FocalRatio = 2;
            Profil.CameraSettings.PixelSize = 3.76;
            ChargerThemeNina();

            Faux.Reponses[typeof(CameraInfo)] = Camera;
            Faux.Reponses[typeof(TelescopeInfo)] = Monture;
            Faux.Reponses[typeof(GuiderInfo)] = Guidage;
            Faux.Reponses[typeof(NINA.Profile.Interfaces.IProfile)] = Profil;

            Alignement = Construire<AlignementPolaireDockableVM>();
            Sequenceur = Construire<SequenceurDockableVM>();
            Soiree = new SoireeVM(Alignement, Sequenceur,
                Faux.Creer<NINA.Equipment.Interfaces.Mediator.ICameraMediator>(),
                Faux.Creer<NINA.Equipment.Interfaces.Mediator.ITelescopeMediator>(),
                Faux.Creer<NINA.Profile.Interfaces.IProfileService>());

            // Un lieu fictif, posé APRÈS coup et sans prévenir personne
            var lieu = Profil.AstrometrySettings;
            lieu.Latitude = 45; lieu.Longitude = -72; lieu.Elevation = 250;

            // Les gabarits des panneaux, comme N.I.N.A. les charge au démarrage
            Appli.Resources.MergedDictionaries.Add(new ModeDebutant.Sequenceur.SequenceurDockableTemplates());
            Appli.Resources.MergedDictionaries.Add(new ModeDebutant.AlignementPolaire.AlignementPolaireDockableTemplates());
            Appli.Resources.MergedDictionaries.Add(new ModeDebutant.Options());
        }

        private static T Construire<T>() where T : class => (T)Construire(typeof(T));

        /// <summary>Fabrique une vraie pièce du plugin : ses interfaces sont imitées, ses classes construites à leur tour.</summary>
        private static object Construire(Type type) {
            // Une seule pour tous les écrans, comme dans N.I.N.A.
            if (type == typeof(ModeDebutant.OccupationMateriel) && occupation != null) { return occupation; }
            var constructeur = type.GetConstructors().Single();
            var figurants = constructeur.GetParameters()
                .Select(p => p.ParameterType.IsInterface ? Faux.Creer(p.ParameterType) : Construire(p.ParameterType)).ToArray();
            var piece = constructeur.Invoke(figurants);
            occupation ??= piece as ModeDebutant.OccupationMateriel;
            return piece;
        }

        private static ModeDebutant.OccupationMateriel occupation;

        // ------------------------------------------------------------------
        // Le thème de N.I.N.A.
        // ------------------------------------------------------------------

        private object serviceProfil;

        private void ChargerThemeNina() {
            const string racine = "pack://application:,,,/NINA.WPF.Base;component/Resources/";
            var dictionnaires = new[] { "StaticResources/ProfileService", "StaticResources/Brushes", "StaticResources/Converters", "StaticResources/SVGDictionary",
                "Styles/TextBlock", "Styles/Path", "Styles/ToolTip", "Styles/ScrollViewer", "Styles/ToggleButton", "Styles/RepeatButton", "Styles/Button",
                "Styles/CheckBox", "Styles/TextBox", "Styles/ComboBox", "Styles/Slider", "Styles/Expander", "Styles/TabControl", "Styles/ProgressBar",
                "Styles/ListView", "Styles/GroupBox" };
            foreach (var nom in dictionnaires) {
                Appli.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(racine + nom + ".xaml") });
                if (serviceProfil == null) {
                    // Les couleurs de N.I.N.A. se lisent dans le profil actif
                    serviceProfil = Appli.Resources["ProfileService"];
                    Forcer(serviceProfil, "ActiveProfile", Profil);
                }
            }
        }

        /// <summary>Les thèmes de N.I.N.A. (« Light », « Dark », « Night »…).</summary>
        public IEnumerable<NINA.Core.Utility.ColorSchema.ColorSchema> Themes => Profil.ColorSchemaSettings.ColorSchemas.Items;

        public void ChoisirThemeNina(string nom) {
            Profil.ColorSchemaSettings.ColorSchema = Themes.First(t => t.Name == nom);
        }

        // ------------------------------------------------------------------
        // Souffler un état aux écrans (dans le banc seulement !)
        // ------------------------------------------------------------------

        private const BindingFlags Partout = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Pose une valeur, même privée : propriété, sinon champ. Sans effet si le nom n'existe pas.</summary>
        public static bool Forcer(object cible, string nom, object valeur) {
            for (var t = cible.GetType(); t != null; t = t.BaseType) {
                var p = t.GetProperty(nom, Partout | BindingFlags.DeclaredOnly);
                if (p != null && p.GetSetMethod(true) != null) { p.SetValue(cible, valeur); return true; }
                var champ = t.GetField(nom, Partout | BindingFlags.DeclaredOnly) ?? t.GetField("<" + nom + ">k__BackingField", Partout | BindingFlags.DeclaredOnly);
                if (champ != null) {
                    if (champ.FieldType.IsEnum && valeur is string mot) { valeur = Enum.Parse(champ.FieldType, mot); }
                    champ.SetValue(cible, valeur); return true;
                }
            }
            return false;
        }

        public static object Appeler(object cible, string methode, params object[] arguments) {
            return cible.GetType().GetMethods(Partout).First(m => m.Name == methode && m.GetParameters().Length == arguments.Length).Invoke(cible, arguments);
        }

        /// <summary>« Tout a peut-être changé » : l'écran relit chaque valeur.</summary>
        public static void Prevenir(object cible) {
            for (var t = cible.GetType(); t != null; t = t.BaseType) {
                var m = t.GetMethod("RaiseAllPropertiesChanged", Partout | BindingFlags.DeclaredOnly);
                if (m != null) { m.Invoke(cible, null); return; }
            }
        }

        public static CibleTrouvee Cible(string nom, string description, string resume, ApercuCible.Genre genre = ApercuCible.Genre.Galaxie) {
            var cible = (CibleTrouvee)RuntimeHelpers.GetUninitializedObject(typeof(CibleTrouvee));
            Forcer(cible, "Nom", nom);
            Forcer(cible, "NomCatalogue", nom);
            Forcer(cible, "Description", description);
            Forcer(cible, "Resume", resume);
            Forcer(cible, "Genre", genre);
            Forcer(cible, "EstVisible", true);
            return cible;
        }

        public static Brush Brosse(byte r, byte v, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, v, b)); x.Freeze(); return x; }

        // ------------------------------------------------------------------
        // Laisser WPF travailler
        // ------------------------------------------------------------------

        /// <summary>Exécute ce qui attend, SANS les minuteurs (ils ont une priorité plus basse).</summary>
        public static void Mettre_A_Jour() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

        /// <summary>Laisse tout tourner (minuteurs et animations compris) pendant un moment.</summary>
        public static void Patienter(double secondes) {
            var boucle = new DispatcherFrame();
            var fin = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(secondes) };
            fin.Tick += (s, e) => { fin.Stop(); boucle.Continue = false; };
            fin.Start();
            Dispatcher.PushFrame(boucle);
        }

        // ------------------------------------------------------------------
        // Une fausse photo du ciel (dessinée ici : aucune vraie photo)
        // ------------------------------------------------------------------

        private static ImageSource FabriquerPhoto(bool galaxie) {
            const int l = 640, h = 436;
            var hasard = new Random(galaxie ? 7 : 11);
            var dessin = new DrawingVisual();
            using (var dc = dessin.RenderOpen()) {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(17, 19, 27), Color.FromRgb(23, 21, 25), 60), null, new Rect(0, 0, l, h));
                if (galaxie) {
                    dc.PushTransform(new TranslateTransform(l * 0.52, h * 0.5));
                    dc.PushTransform(new RotateTransform(-32));
                    foreach (var (rx, ry, a) in new[] { (250.0, 62.0, 60), (180.0, 42.0, 70), (95.0, 26.0, 110), (34.0, 18.0, 235) }) {
                        var lueur = new RadialGradientBrush();
                        lueur.GradientStops.Add(new GradientStop(Color.FromArgb((byte)a, 255, 236, 208), 0));
                        lueur.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a / 2), 202, 196, 214), 0.45));
                        lueur.GradientStops.Add(new GradientStop(Color.FromArgb(0, 150, 160, 200), 1));
                        dc.DrawEllipse(lueur, null, new Point(0, 0), rx, ry);
                    }
                    dc.Pop(); dc.Pop();
                }
                for (int i = 0; i < 620; i++) {
                    double eclat = Math.Pow(hasard.NextDouble(), 7);
                    double r = 0.45 + 2.7 * eclat;
                    byte a = (byte)(70 + 185 * Math.Min(1, eclat * 3 + hasard.NextDouble() * 0.4));
                    var teinte = hasard.Next(3) switch { 0 => Color.FromArgb(a, 255, 226, 198), 1 => Color.FromArgb(a, 205, 220, 255), _ => Color.FromArgb(a, 255, 255, 255) };
                    dc.DrawEllipse(new SolidColorBrush(teinte), null, new Point(hasard.NextDouble() * l, hasard.NextDouble() * h), r, r);
                }
            }
            var image = new RenderTargetBitmap(l, h, 96, 96, PixelFormats.Pbgra32);
            image.Render(dessin);
            var finale = new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0);
            finale.Freeze();
            return finale;
        }
    }
}
