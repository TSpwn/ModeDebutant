using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using NINA.Core.Utility;

namespace ModeDebutant {

    /// <summary>Un « cerveau » d'écran qui garde des phrases en mémoire : on le
    /// prévient quand la langue change, pour qu'il les redise dans la nouvelle.</summary>
    public interface ISuitLaLangue {
        void LangueChangee();
    }

    /// <summary>
    /// La langue du plugin : anglais (au départ) ou français.
    ///
    /// Tout le plugin est écrit en français. Chaque texte montré à l'écran
    /// passe par Langue.T("…") : en français, T rend le texte tel quel ; en
    /// anglais, elle cherche sa traduction dans le dictionnaire Anglais.Mots
    /// (la clé est le texte français). Un texte absent du dictionnaire reste
    /// en français : rien ne casse, il est seulement à traduire.
    ///
    /// Les phrases du plugin sont souvent assemblées par morceaux
    /// ("… photos de " + pose + " s") : chaque morceau est traduit à part.
    ///
    /// Le choix est gardé dans un petit fichier à côté des journaux de
    /// N.I.N.A. On peut en changer à tout moment, même pendant une série :
    ///  1. les cerveaux des écrans retraduisent les phrases qu'ils gardent
    ///     en mémoire (voir PhrasesGardees.cs) ;
    ///  2. les textes fixes des écrans, posés par {md:Tr '…'}, se relisent seuls.
    /// </summary>
    public static class Langue {

        /// <summary>true = le plugin parle anglais.</summary>
        public static bool EnAnglais { get; private set; }

        /// <summary>Pour écrire les dates (« vendredi 4 décembre » / « Friday, 4 December »).</summary>
        public static CultureInfo Culture { get; private set; }

        /// <summary>L'heure telle qu'on l'écrit dans la langue choisie : « 21h46 » ou « 21:46 ».</summary>
        public static string FormatHeure => EnAnglais ? "HH\\:mm" : "HH\\hmm";

        /// <summary>La même sans zéro devant en français : « 0h45 » ou « 00:45 ».</summary>
        public static string FormatHeureCourte => EnAnglais ? "HH\\:mm" : "H\\hmm";

        /// <summary>Ce qui suit une heure pile : « 21 h » ou « 21:00 ».</summary>
        public static string FinHeurePile => EnAnglais ? ":00" : " h";

        private static string Fichier => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NINA", "ModeDebutant.langue");

        static Langue() {
            string choix = "";
            try {
                if (File.Exists(Fichier)) { choix = File.ReadAllText(Fichier); }
            } catch (Exception ex) { /* fichier illisible : comme si rien n'avait été choisi */ ErreurIgnoree.Noter("lire la langue choisie", ex); }
            Parler(ChoixAnglais(choix));
        }

        /// <summary>Ce que veut dire le contenu du fichier : l'anglais, sauf si le français a été choisi.</summary>
        public static bool ChoixAnglais(string contenu) => (contenu ?? "").Trim().ToLowerInvariant() != "fr";

        private static void Parler(bool anglais) {
            EnAnglais = anglais;
            Culture = CultureInfo.GetCultureInfo(anglais ? "en-GB" : "fr-CA");
        }

        /// <summary>Le texte dans la langue choisie.</summary>
        public static string T(string francais) {
            if (!EnAnglais || francais == null) { return francais; }
            return Anglais.Mots.TryGetValue(francais, out string traduit) ? traduit : francais;
        }

        // ---- Changer de langue ----

        /// <summary>Le texte du bouton : la langue vers laquelle il fait passer.</summary>
        public static string AutreLangue => EnAnglais ? "Français" : "English";

        /// <summary>Passe à l'autre langue, tout de suite et pour les prochaines fois.
        /// À appeler sur le fil de l'écran (un clic l'est toujours).</summary>
        public static void Basculer() {
            Parler(!EnAnglais);
            try {
                File.WriteAllText(Fichier, EnAnglais ? "en" : "fr");
            } catch (Exception ex) { /* pas grave : le choix ne vaudra que jusqu'à la fermeture */ ErreurIgnoree.Noter("retenir la langue choisie", ex); }

            foreach (var ecran in EcransOuverts()) {
                try { ecran.LangueChangee(); } catch (Exception ex) { Logger.Error(ex); }
            }
            TextesFixes.Relire();
        }

        // Ceux à prévenir, dans l'ordre où ils se sont présentés. « WeakReference » :
        // cette liste ne les retient pas en mémoire quand plus personne ne s'en sert.
        private static readonly List<WeakReference<ISuitLaLangue>> suiveurs = new List<WeakReference<ISuitLaLangue>>();

        /// <summary>« Prévenez-moi quand la langue change. »</summary>
        public static void Suivre(ISuitLaLangue ecran) {
            lock (suiveurs) {
                suiveurs.RemoveAll(s => !s.TryGetTarget(out _));
                suiveurs.Add(new WeakReference<ISuitLaLangue>(ecran));
            }
        }

        private static List<ISuitLaLangue> EcransOuverts() {
            var ouverts = new List<ISuitLaLangue>();
            lock (suiveurs) {
                foreach (var s in suiveurs) { if (s.TryGetTarget(out var ecran)) { ouverts.Add(ecran); } }
            }
            return ouverts;
        }
    }

    /// <summary>
    /// Ce que regardent tous les textes fixes des écrans : quand la langue
    /// change, « Relire » les réveille et chacun redemande sa traduction.
    /// </summary>
    internal sealed class TextesFixes : INotifyPropertyChanged, IValueConverter {
        public static readonly TextesFixes Source = new TextesFixes();
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Sa valeur ne sert à rien : c'est son changement qui réveille les textes.</summary>
        public bool Anglais => Langue.EnAnglais;

        public static void Relire() => Source.PropertyChanged?.Invoke(Source, new PropertyChangedEventArgs(nameof(Anglais)));

        /// <summary>WPF appelle ceci pour remplir le texte ; « demande » dit lequel.</summary>
        public object Convert(object value, Type cible, object demande, CultureInfo culture) => ((Tr)demande).Traduit;
        public object ConvertBack(object value, Type cible, object demande, CultureInfo culture) => Binding.DoNothing;
    }

    /// <summary>
    /// Le même service pour les écrans (XAML) : Text="{md:Tr 'Bonjour'}".
    /// WPF fabrique cet objet en lisant l'écran et lui demande la valeur. On ne
    /// lui donne pas le texte lui-même mais une liaison (comme {Binding …}) :
    /// ainsi le texte change tout seul avec la langue.
    /// </summary>
    [MarkupExtensionReturnType(typeof(string))]
    public class Tr : MarkupExtension {
        public string Texte { get; set; }
        public Tr() { }
        public Tr(string texte) { Texte = texte; }
        /// <summary>Vrai = sans le pictogramme du début (« 🔍 Chercher » → « Chercher ») : le style dessine déjà une icône.</summary>
        public bool Net { get; set; }

        internal string Traduit => Net ? TexteNet.Nettoyer(Langue.T(Texte)) : Langue.T(Texte);

        public override object ProvideValue(IServiceProvider services) {
            var place = services?.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget;
            // Une liaison n'est permise que sur une propriété de WPF ou dans un style ; ailleurs, le texte simple
            if (!(place?.TargetProperty is DependencyProperty) && !(place?.TargetObject is Setter)) { return Traduit; }
            return new Binding(nameof(TextesFixes.Anglais)) {
                Source = TextesFixes.Source, Mode = BindingMode.OneWay, Converter = TextesFixes.Source, ConverterParameter = this
            }.ProvideValue(services);
        }
    }
}
