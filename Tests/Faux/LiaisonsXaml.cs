using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Relit un écran (.xaml) et vérifie que chaque liaison {Binding …} vise une
    /// propriété qui existe vraiment.
    ///
    /// Pourquoi : une faute de frappe dans une liaison compile, et ne plante pas.
    /// WPF n'affiche simplement rien : un texte vide, un bouton sans effet.
    ///
    /// Comment : on descend l'écran en retenant « de qui on parle » (le
    /// DataContext) : le cerveau de l'écran au départ, un élément de la liste
    /// dans le modèle d'une liste, etc. Rien ici ne dépend d'un écran précis.
    /// </summary>
    internal sealed class LiaisonsXaml {

        public readonly List<string> Fautes = new List<string>();
        /// <summary>Nombre de liaisons vérifiées (pour s'assurer qu'on a bien regardé).</summary>
        public int Verifiees;

        private static readonly Assembly Plugin = typeof(Langue).Assembly;
        private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

        private readonly string nom;
        private readonly XDocument ecran;
        private readonly Dictionary<string, XElement> fiches = new Dictionary<string, XElement>();   // ressources par x:Key
        private readonly Dictionary<string, (Type type, Type donnees)> nommes = new Dictionary<string, (Type, Type)>(); // éléments par x:Name
        private readonly HashSet<XElement> vus = new HashSet<XElement>();   // éléments dont une liaison a été contrôlée
        private readonly HashSet<string> utilisees = new HashSet<string>();   // ressources déjà relues (clé + contexte)

        /// <summary>Où en est la lecture. Donnees : le DataContext (null = inconnu).
        /// Soi : l'élément. Modele : le contrôle dont on dessine le gabarit.
        /// Cible : le contrôle qu'un style habille. Elements : ce qu'il y a dans la liste.</summary>
        private sealed record Lieu(Type Donnees, Type Soi, Type Modele, Type Cible, Type Elements, Lieu Parent);

        /// <summary>Les blocs du plugin (UserControl) posés dans cet écran, et le cerveau qu'on leur donne.</summary>
        public readonly Dictionary<Type, Type> Blocs = new Dictionary<Type, Type>();
        private readonly IReadOnlyDictionary<Type, Type> cerveauxDesBlocs;

        /// <param name="cerveauxDesBlocs">Pour l'écran d'un bloc : le cerveau reçu là où il est posé.</param>
        public LiaisonsXaml(string nom, string texte, IReadOnlyDictionary<Type, Type> cerveauxDesBlocs = null) {
            this.nom = nom;
            this.cerveauxDesBlocs = cerveauxDesBlocs ?? new Dictionary<Type, Type>();
            ecran = XDocument.Parse(texte, LoadOptions.SetLineInfo);
            foreach (var e in ecran.Descendants()) {
                if (e.Attribute(X + "Key") is XAttribute cle) { fiches[cle.Value] = e; }
            }
            // Deux passages : le premier apprend qui s'appelle comment (ElementName)
            Lire();
            Fautes.Clear(); Verifiees = 0; utilisees.Clear();
            Lire();
            foreach (var e in ecran.Descendants()) {
                if (!vus.Contains(e) && (e.Name.LocalName == "Binding" || e.Attributes().Any(a => Liaison(a) != null))) { Faute(e, "liaison jamais contrôlée"); }
            }
        }

        private void Lire() {
            Type classe = ecran.Root.Attribute(X + "Class") is XAttribute c ? Plugin.GetType(c.Value) : null;
            var cerveau = classe != null && cerveauxDesBlocs.TryGetValue(classe, out var recu) ? recu : CerveauDe(classe);
            Visiter(ecran.Root, new Lieu(cerveau, null, null, null, null, null));
            // Les ressources que rien n'emploie dans ce fichier : relues sans DataContext
            foreach (var (cle, fiche) in fiches) {
                if (!utilisees.Any(u => u.StartsWith(cle + "|"))) { VisiterFiche(cle, new Lieu(null, null, null, null, null, null)); }
            }
        }

        /// <summary>Le cerveau d'une fenêtre est celui que réclame son constructeur.</summary>
        private static Type CerveauDe(Type fenetre) => fenetre?.GetConstructors().SelectMany(k => k.GetParameters())
            .Select(p => p.ParameterType).FirstOrDefault(t => typeof(INotifyPropertyChanged).IsAssignableFrom(t));

        /// <summary>N.I.N.A. trouve l'écran d'un panneau ou des options par son nom.</summary>
        private static Type CerveauDuGabarit(string cle) =>
            cle.EndsWith("_Dockable") ? Plugin.GetType(cle.Substring(0, cle.Length - "_Dockable".Length))
            : cle.EndsWith("_Options") ? typeof(ModeDebutantPlugin) : null;

        // ---- La descente ----

        private void Visiter(XElement e, Lieu lieu) {
            string court = e.Name.LocalName;
            if (court.Contains('.')) { VisiterPropriete(e, lieu); return; }

            // La fenêtre ou le bloc lui-même porte les propriétés de sa classe à lui
            var type = (e == ecran.Root && e.Attribute(X + "Class") is XAttribute k ? Plugin.GetType(k.Value) : null) ?? TypeDe(e.Name);
            if (type == null) {
                if (e.Name.Namespace != X) { Faute(e, "élément inconnu : " + court); }
                return;
            }
            if (typeof(BindingBase).IsAssignableFrom(type)) { VisiterLiaison(e, type, lieu); return; }

            // Une aide de style (Setter, DataTrigger…) parle au nom du contrôle habillé
            bool aide = typeof(SetterBase).IsAssignableFrom(type) || typeof(TriggerBase).IsAssignableFrom(type)
                || type == typeof(Condition) || typeof(TriggerAction).IsAssignableFrom(type);
            var ici = lieu with { Soi = aide ? lieu.Cible : type, Parent = lieu };

            if (type == typeof(Style)) {
                var habille = TypeCible(e, "TargetType") ?? typeof(FrameworkElement);
                ici = ici with { Cible = habille, Soi = habille };
            } else if (type == typeof(ControlTemplate)) {
                var dessine = TypeCible(e, "TargetType") ?? lieu.Cible ?? typeof(Control);
                ici = ici with { Modele = dessine, Cible = dessine };
            } else if (typeof(DataTemplate).IsAssignableFrom(type)) {
                ici = ici with { Donnees = TypeCible(e, "DataType") ?? lieu.Donnees, Modele = typeof(ContentPresenter), Cible = typeof(ContentPresenter) };
            }

            if (Liaison(e.Attribute("DataContext")) is Balise contexte) {
                ici = ici with { Donnees = Verifier(e, contexte, ici with { Donnees = lieu.Donnees }, null) ?? typeof(object) };
            }
            if (typeof(UserControl).IsAssignableFrom(type) && type.Assembly == Plugin && ici.Donnees != null) { Blocs[type] = ici.Donnees; }
            var liste = e.Attribute("ItemsSource");
            if (liste != null) {
                ici = ici with { Elements = Liaison(liste) is Balise source ? ElementDe(Verifier(e, source, ici, null)) : typeof(object) };
            }
            if ((e.Attribute(X + "Name") ?? e.Attribute("Name")) is XAttribute n) {
                nommes[n.Value] = (type, ici.Donnees);
            }

            foreach (var a in e.Attributes()) {
                if (a.IsNamespaceDeclaration || a.Name.LocalName == "DataContext" || a.Name.LocalName == "ItemsSource") { continue; }
                var balise = Balise.Lire(a.Value);
                if (balise == null) { continue; }
                if (balise.Nom == "Binding") { Verifier(e, balise, ici, a.Name); }
                if (balise.Nom == "StaticResource" && fiches.ContainsKey(balise.Seul)) {
                    VisiterFiche(balise.Seul, LieuDe(a.Name.LocalName, ici, e));
                }
            }
            foreach (var enfant in e.Elements()) { VisiterEnfant(enfant, ici); }
        }

        private void VisiterEnfant(XElement enfant, Lieu lieu) {
            // Une ressource se relit là où elle sert (elle y prend son DataContext)
            if (enfant.Attribute(X + "Key") is XAttribute cle) {
                if (CerveauDuGabarit(cle.Value) is Type cerveau) { VisiterFiche(cle.Value, lieu with { Donnees = cerveau }); }
                return;
            }
            Visiter(enfant, lieu);
        }

        private void VisiterPropriete(XElement e, Lieu lieu) {
            var dedans = LieuDe(e.Name.LocalName.Split('.')[1], lieu, e.Parent);
            foreach (var enfant in e.Elements()) { VisiterEnfant(enfant, dedans); }
        }

        private void VisiterFiche(string cle, Lieu lieu) {
            if (utilisees.Add(cle + "|" + lieu.Donnees?.FullName)) { Visiter(fiches[cle], lieu); }
        }

        /// <summary>De quoi parle-t-on dans cette propriété ? Dans le modèle d'une
        /// liste, d'un élément ; dans le modèle d'un contenu, de ce contenu.</summary>
        private Lieu LieuDe(string propriete, Lieu lieu, XElement porteur) {
            switch (propriete) {
                case "ItemTemplate":
                case "ItemContainerStyle":
                case "CellTemplate":
                    return lieu with { Donnees = lieu.Elements ?? typeof(object), Soi = null, Parent = lieu };
                case "ContentTemplate":
                    return lieu with { Donnees = Liaison(porteur.Attribute("Content")) is Balise b ? Verifier(porteur, b, lieu, null) ?? typeof(object) : typeof(object), Soi = null, Parent = lieu };
                default:
                    return lieu;
            }
        }

        /// <summary>Une liaison écrite en élément : &lt;Binding Path="…" /&gt;, seule ou dans un MultiBinding.</summary>
        private void VisiterLiaison(XElement e, Type type, Lieu lieu) {
            if (type == typeof(Binding)) {
                var b = new Balise { Nom = "Binding" };
                foreach (var a in e.Attributes()) { b.Reglages[a.Name.LocalName] = (object)Balise.Lire(a.Value) ?? a.Value; }
                Verifier(e, b, lieu, null);
            }
            foreach (var enfant in e.Elements()) { VisiterEnfant(enfant, lieu); }
        }

        // ---- La vérification d'une liaison ----

        private static Balise Liaison(XAttribute a) => a != null && Balise.Lire(a.Value) is Balise b && b.Nom == "Binding" ? b : null;

        /// <summary>Vérifie une liaison ; répond le type de ce qu'elle vise (null = inconnu).</summary>
        private Type Verifier(XElement e, Balise b, Lieu lieu, XName propriete) {
            Verifiees++;
            vus.Add(e);
            string chemin = b.Texte("Path") ?? b.Seul ?? "";
            // {Binding (md:X.Y)} sans « Path= » : WPF oublie ce que « md: » désigne, et selon
            // l'écran ne trouve plus rien (icônes et aides absentes du panneau d'alignement)
            if (b.Seul != null && b.Seul.StartsWith("(") && b.Seul.Contains(':')) { Faute(e, "écrire {Binding Path=" + chemin + "…} : sans « Path= », WPF peut ne pas la trouver"); }
            Type source;
            if (b.Reglages.TryGetValue("Source", out var fixe)) {
                // (les pinceaux qui ne sont pas dans le fichier sont ceux de N.I.N.A.)
                source = fixe is Balise f && f.Nom == "StaticResource"
                    ? fiches.TryGetValue(f.Seul, out var fiche) ? TypeDe(fiche.Name) : f.Seul.EndsWith("Brush") ? typeof(SolidColorBrush) : typeof(object)
                    : typeof(object);
            } else if (b.Texte("ElementName") is string voisin) {
                if (!nommes.TryGetValue(voisin, out var trouve)) { Faute(e, "aucun élément ne s'appelle « " + voisin + " »"); return null; }
                source = SauterLeContexte(ref chemin) ? trouve.donnees : trouve.type;
            } else if (b.Reglages.TryGetValue("RelativeSource", out var relatif)) {
                var r = (Balise)relatif;
                string mode = r.Texte("Mode") ?? r.Seul ?? "FindAncestor";
                if (mode == "PreviousData") { return null; }
                if (mode == "Self") {
                    source = SauterLeContexte(ref chemin) ? lieu.Donnees : lieu.Soi;
                } else if (mode == "TemplatedParent") {
                    // (le contrôle dessiné vit dans l'écran d'un autre : son DataContext n'est pas connu ici)
                    source = SauterLeContexte(ref chemin) ? typeof(object) : lieu.Modele;
                } else {
                    var ancetre = r.Reglages.TryGetValue("AncestorType", out var a) ? TypeNomme(e, a is Balise ab ? ab.Seul : (string)a) : null;
                    if (ancetre == null) { Faute(e, "ancêtre introuvable dans {Binding " + chemin + "}"); return null; }
                    var au_dessus = lieu.Parent;
                    while (au_dessus != null && !(au_dessus.Soi != null && ancetre.IsAssignableFrom(au_dessus.Soi))) { au_dessus = au_dessus.Parent; }
                    if (SauterLeContexte(ref chemin)) {
                        if (au_dessus == null) { Faute(e, "pas de " + ancetre.Name + " au-dessus de {Binding DataContext." + chemin + "}"); return null; }
                        source = au_dessus.Donnees;
                    } else { source = au_dessus?.Soi ?? ancetre; }   // (le vrai parent en sait plus : BlocPhoto, pas UserControl)
                }
            } else {
                source = lieu.Donnees;
            }

            if (source == null) { Faute(e, "impossible de savoir de quoi parle {Binding " + chemin + "}"); return null; }
            var vise = Suivre(e, source, chemin, out var derniere);
            if (vise == null || derniere == null || propriete == null) { return vise; }

            string cible = propriete.LocalName.Split('.').Last();
            if (cible.EndsWith("Command") && vise != typeof(object) && !typeof(ICommand).IsAssignableFrom(vise)) {
                Faute(e, "« " + chemin + " » n'est pas une commande");
            }
            // Un champ de saisie ou une case écrit AUSSI dans la propriété : WPF
            // plante à l'ouverture de l'écran si elle ne se laisse pas écrire.
            bool ecrit = b.Texte("Mode") is string sens ? sens == "TwoWay" || sens == "OneWayToSource" : EcritDOffice(lieu.Soi, propriete);
            if (ecrit && derniere.GetSetMethod() == null) { Faute(e, "« " + chemin + " » ne se laisse pas écrire, il faut Mode=OneWay"); }
            return vise;
        }

        private static bool SauterLeContexte(ref string chemin) {
            if (chemin == "DataContext") { chemin = ""; return true; }
            if (!chemin.StartsWith("DataContext.")) { return false; }
            chemin = chemin.Substring("DataContext.".Length);
            return true;
        }

        /// <summary>Suit « Alignement.Controles.Count » ou « (md:Habillage.Icone) », morceau par morceau.</summary>
        private Type Suivre(XElement e, Type depart, string chemin, out PropertyInfo derniere) {
            derniere = null;
            var type = depart;
            if (chemin == ".") { chemin = ""; }
            foreach (var morceau in Decouper(chemin)) {
                if (type == typeof(object)) { return type; }   // on ne sait plus rien : on s'arrête là
                if (morceau.StartsWith("(")) {
                    var moitie = morceau.Trim('(', ')').Split('.');
                    var porteur = TypeNomme(e, moitie[0]);
                    var champ = porteur?.GetField(moitie[1] + "Property", BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy);
                    if (champ == null) { Faute(e, "propriété attachée inconnue : " + morceau); return null; }
                    type = ((DependencyProperty)champ.GetValue(null)).PropertyType;
                    derniere = null;
                } else if (morceau.StartsWith("[")) {
                    type = ElementDe(type); derniere = null;
                } else {
                    var p = Propriete(type, morceau);
                    if (p == null) { Faute(e, "« " + morceau + " » n'existe pas dans " + type.Name + " ({Binding " + chemin + "})"); return null; }
                    type = p.PropertyType; derniere = p;
                }
            }
            return type;
        }

        private static IEnumerable<string> Decouper(string chemin) {
            var mot = new StringBuilder(); int creux = 0;
            foreach (char c in chemin) {
                if (creux == 0 && (c == '.' || c == '[')) { if (mot.Length > 0) { yield return mot.ToString(); mot.Clear(); } if (c == '.') { continue; } }
                if (c == '(' || c == '[') { creux++; }
                if (c == ')' || c == ']') { creux--; }
                mot.Append(c);
            }
            if (mot.Length > 0) { yield return mot.ToString(); }
        }

        // WPF ne voit que les propriétés publiques (ni les champs, ni le privé)
        private static PropertyInfo Propriete(Type type, string nom) {
            for (var t = type; t != null; t = t.BaseType) {
                var p = t.GetProperty(nom, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (p?.GetGetMethod() != null) { return p; }
            }
            return type.IsInterface ? type.GetInterfaces().Select(i => i.GetProperty(nom)).FirstOrDefault(p => p != null) : null;
        }

        private static Type ElementDe(Type liste) {
            if (liste == null || liste == typeof(string)) { return typeof(object); }
            return new[] { liste }.Concat(liste.GetInterfaces())
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0] ?? typeof(object);
        }

        private static bool EcritDOffice(Type element, XName propriete) {
            if (element == null || !typeof(DependencyObject).IsAssignableFrom(element)) { return false; }
            var champ = element.GetField(propriete.LocalName + "Property", BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy);
            return champ?.GetValue(null) is DependencyProperty p
                && p.GetMetadata(element) is FrameworkPropertyMetadata m && m.BindsTwoWayByDefault;
        }

        // ---- Les noms des types ----

        private Type TypeCible(XElement e, string attribut) {
            var valeur = e.Attribute(attribut)?.Value;
            return valeur == null ? null : TypeNomme(e, Balise.Lire(valeur)?.Seul ?? valeur);
        }

        private static Type TypeNomme(XElement e, string nomComplet) {
            if (string.IsNullOrEmpty(nomComplet)) { return null; }
            var bouts = nomComplet.Split(':');
            var espace = bouts.Length == 2 ? e.GetNamespaceOfPrefix(bouts[0]) : e.GetDefaultNamespace();
            return espace == null ? null : TypeDe(espace + bouts.Last());
        }

        private static readonly ILookup<string, string> EspacesWpf =
            new[] { typeof(Window).Assembly, typeof(UIElement).Assembly, typeof(DependencyObject).Assembly }
                .SelectMany(a => a.GetCustomAttributes<XmlnsDefinitionAttribute>().Select(d => (d.XmlNamespace, nom: d.ClrNamespace, a)))
                .ToLookup(d => d.XmlNamespace, d => d.nom + ".{0}, " + d.a.FullName);

        private static Type TypeDe(XName nom) {
            string espace = nom.NamespaceName;
            if (espace.StartsWith("clr-namespace:")) {
                var bouts = espace.Substring("clr-namespace:".Length).Split(";assembly=");
                string type = bouts[0] + "." + nom.LocalName;
                return bouts.Length == 1 ? Plugin.GetType(type) : Type.GetType(type + ", " + bouts[1]);
            }
            return EspacesWpf[espace].Select(m => Type.GetType(string.Format(m, nom.LocalName))).FirstOrDefault(t => t != null);
        }

        private void Faute(XElement e, string quoi) {
            string faute = nom + ":" + ((IXmlLineInfo)e).LineNumber + "  " + quoi;
            if (!Fautes.Contains(faute)) { Fautes.Add(faute); }
        }

        /// <summary>Une expression entre accolades : {Nom valeur, Réglage=valeur, …}, où
        /// chaque valeur peut elle-même être entre accolades.</summary>
        internal sealed class Balise {
            public string Nom;
            /// <summary>La valeur donnée sans nom (le chemin d'une liaison, la clé d'une ressource).</summary>
            public string Seul;
            public readonly Dictionary<string, object> Reglages = new Dictionary<string, object>();

            public string Texte(string reglage) => Reglages.TryGetValue(reglage, out var v) ? v as string : null;

            public static Balise Lire(string texte) {
                texte = texte.Trim();
                if (!texte.StartsWith("{") || texte.StartsWith("{}") || !texte.EndsWith("}")) { return null; }
                string dedans = texte.Substring(1, texte.Length - 2).Trim();
                int blanc = dedans.IndexOfAny(new[] { ' ', '\r', '\n', '\t' });
                var balise = new Balise { Nom = blanc < 0 ? dedans : dedans.Substring(0, blanc) };
                if (blanc < 0) { return balise; }
                foreach (var part in Couper(dedans.Substring(blanc))) {
                    int egal = part.IndexOf('=');
                    // (« = » compte seulement s'il suit un simple mot)
                    if (egal > 0 && part.Take(egal).All(c => char.IsLetterOrDigit(c) || c == ' ')) {
                        string valeur = part.Substring(egal + 1).Trim();
                        balise.Reglages[part.Substring(0, egal).Trim()] = (object)Lire(valeur) ?? valeur.Trim('\'');
                    } else { balise.Seul = part.Trim('\''); }
                }
                // {StaticResource ResourceKey=…}, {x:Type TypeName=…}
                balise.Seul ??= balise.Texte("ResourceKey") ?? balise.Texte("TypeName");
                return balise;
            }

            private static IEnumerable<string> Couper(string texte) {
                var part = new StringBuilder(); int creux = 0; bool cite = false;
                foreach (char c in texte) {
                    if (c == '\'') { cite = !cite; }
                    if (!cite && (c == '{' || c == '(' || c == '[')) { creux++; }
                    if (!cite && (c == '}' || c == ')' || c == ']')) { creux--; }
                    if (c == ',' && creux == 0 && !cite) { yield return part.ToString().Trim(); part.Clear(); } else { part.Append(c); }
                }
                if (part.ToString().Trim() != "") { yield return part.ToString().Trim(); }
            }
        }
    }
}
