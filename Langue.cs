using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Markup;

namespace ModeDebutant {

    /// <summary>
    /// La langue du plugin : français (d'origine) ou anglais.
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
    /// La langue est lue UNE fois, au démarrage de N.I.N.A., dans un petit
    /// fichier à côté des journaux : beaucoup de textes sont posés dès la
    /// fabrication des écrans. Changer de langue demande donc de relancer.
    /// </summary>
    public static class Langue {

        /// <summary>true = le plugin parle anglais.</summary>
        public static bool EnAnglais { get; }

        /// <summary>Pour écrire les dates (« vendredi 4 décembre » / « Friday, 4 December »).</summary>
        public static CultureInfo Culture { get; }

        private static string Fichier => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NINA", "ModeDebutant.langue");

        static Langue() {
            try {
                if (File.Exists(Fichier)) { EnAnglais = File.ReadAllText(Fichier).Trim().ToLowerInvariant() == "en"; }
            } catch { /* fichier illisible : on reste en français */ }
            Culture = CultureInfo.GetCultureInfo(EnAnglais ? "en-GB" : "fr-CA");
        }

        /// <summary>Le texte dans la langue choisie.</summary>
        public static string T(string francais) {
            if (!EnAnglais || francais == null) { return francais; }
            return Anglais.Mots.TryGetValue(francais, out string traduit) ? traduit : francais;
        }

        /// <summary>La langue retenue pour le PROCHAIN démarrage (peut différer de celle en cours).</summary>
        public static bool AnglaisAuProchainDemarrage {
            get {
                try { return File.Exists(Fichier) ? File.ReadAllText(Fichier).Trim().ToLowerInvariant() == "en" : false; }
                catch { return EnAnglais; }
            }
            set {
                try { File.WriteAllText(Fichier, value ? "en" : "fr"); } catch { /* pas grave : la langue ne changera pas */ }
            }
        }
    }

    /// <summary>
    /// Le même service pour les écrans (XAML) : Text="{md:Tr 'Bonjour'}".
    /// WPF fabrique cet objet en lisant l'écran et lui demande la valeur.
    /// </summary>
    [MarkupExtensionReturnType(typeof(string))]
    public class Tr : MarkupExtension {
        public string Texte { get; set; }
        public Tr() { }
        public Tr(string texte) { Texte = texte; }
        public override object ProvideValue(IServiceProvider services) { return Langue.T(Texte); }
    }
}
