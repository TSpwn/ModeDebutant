using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using ModeDebutant.AlignementPolaire;
using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using NINA.Profile.Interfaces;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La langue change au clic, sans relancer N.I.N.A. Elle est commune à tout
    /// le programme : ces tests passent donc seuls (groupe « Écrans »), et
    /// rendent toujours le français aux suivants.
    /// </summary>
    [Collection("Écrans")]
    public class LangueTests {

        [Theory]
        [InlineData(null, true)]
        [InlineData("", true)]          // rien de choisi : l'anglais
        [InlineData("n'importe quoi", true)]
        [InlineData("en", true)]
        [InlineData("fr", false)]
        [InlineData(" FR\r\n", false)]
        public void Sans_choix_le_plugin_parle_anglais(string contenu, bool anglais) => Assert.Equal(anglais, Langue.ChoixAnglais(contenu));

        /// <summary>Joue la scène en anglais, puis rend le français.</summary>
        private static void EnAnglais(Action scene) {
            Assert.False(Langue.EnAnglais);
            Langue.Basculer();
            try { scene(); } finally { if (Langue.EnAnglais) { Langue.Basculer(); } }
        }

        [Fact]
        public void Un_clic_change_la_langue_et_la_retient() {
            string fichier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NINA", "ModeDebutant.langue");
            EnAnglais(() => {
                Assert.True(Langue.EnAnglais);
                Assert.Equal("Français", Langue.AutreLangue);
                Assert.Equal("en-GB", Langue.Culture.Name);
                Assert.Equal("en", File.ReadAllText(fichier));
                Langue.Basculer();
                Assert.Equal("fr", File.ReadAllText(fichier));
                Assert.Equal("English", Langue.AutreLangue);
                Assert.Equal("fr-CA", Langue.Culture.Name);
            });
        }

        [Fact]
        public void Les_heures_s_ecrivent_comme_dans_la_langue_choisie() {
            var soir = new DateTime(2026, 12, 23, 21, 46, 0);
            var minuit = new DateTime(2026, 12, 24, 0, 5, 0);
            Assert.Equal("21h46", soir.ToString(Langue.FormatHeure));
            Assert.Equal("0h05", ModeDebutant.Sequenceur.CalculsNuit.TexteHeure(minuit));
            Assert.Equal("2 h 15", ModeDebutant.Sequenceur.CalculsNuit.TexteDuree(TimeSpan.FromMinutes(135)));
            EnAnglais(() => {
                Assert.Equal("21:46", soir.ToString(Langue.FormatHeure));
                Assert.Equal("00:05", ModeDebutant.Sequenceur.CalculsNuit.TexteHeure(minuit));
                Assert.Equal("2 h 15 min", ModeDebutant.Sequenceur.CalculsNuit.TexteDuree(TimeSpan.FromMinutes(135)));
            });
        }

        [Fact]
        public void Chaque_texte_du_plugin_se_retraduit_dans_les_deux_sens() {
            var francais = Anglais.Mots.Keys.ToList();
            var rates = new List<string>();
            EnAnglais(() => {
                foreach (string f in francais) {
                    if (PhrasesGardees.Retraduire(f) != Anglais.Mots[f]) { rates.Add("vers l'anglais : " + f + " → " + PhrasesGardees.Retraduire(f)); }
                }
                Langue.Basculer();
                foreach (string f in francais) {
                    // (deux tournures françaises peuvent avoir la même traduction : l'une ou l'autre convient)
                    string retour = PhrasesGardees.Retraduire(Anglais.Mots[f]);
                    if (retour != f && !(Anglais.Mots.TryGetValue(retour, out var a) && a == Anglais.Mots[f])) { rates.Add("vers le français : " + f + " → " + retour); }
                }
            });
            Assert.True(rates.Count == 0, string.Join("\n", rates));
        }

        [Fact]
        public void Une_phrase_en_morceaux_garde_ses_valeurs() {
            string Phrase(string v) => Langue.T("⏹ Série arrêtée — ") + "12" + Langue.T(" photo") + "s" + Langue.T(" dans la boîte") + " · " + v;
            string avant = Phrase("NGC 7000 — D:\\Photos\\Nordique");
            EnAnglais(() => {
                string anglais = PhrasesGardees.Retraduire(avant);
                Assert.NotEqual(avant, anglais);
                Assert.Equal(Phrase("NGC 7000 — D:\\Photos\\Nordique"), anglais);
                Langue.Basculer();
                Assert.Equal(avant, PhrasesGardees.Retraduire(anglais));
            });
        }

        [Fact]
        public void Les_textes_que_vous_tapez_ne_sont_jamais_traduits() {
            var noms = PhrasesGardees.TextesMontres(typeof(SequenceurDockableVM)).Concat(PhrasesGardees.TextesMontres(typeof(AlignementPolaireDockableVM))).Select(p => p.Name).ToList();
            Assert.Contains(nameof(SequenceurDockableVM.Avertissement), noms);
            Assert.DoesNotContain(nameof(SequenceurDockableVM.CibleTexte), noms);
            Assert.DoesNotContain(nameof(AlignementPolaireDockableVM.LatitudeSaisie), noms);
        }

        [Fact]
        public void Les_ecrans_ouverts_changent_de_langue_au_clic() {
            using var fil = new FilEcran();
            using var alignement = new BancAlignement(fil);
            using var sequenceur = new BancSequenceur(ecran: fil);
            var profils = Faux.De<IProfileService>();
            Faux.Derriere(profils).Repondre("get_ActiveProfile", _ => sequenceur.Profil);

            fil.Faire(() => {
                var soiree = new SoireeVM(alignement.VM, sequenceur.VM, sequenceur.FausseCamera, sequenceur.FausseMonture, profils);
                // Un texte fixe, le même dans un gabarit (copié à chaque emploi) et dans un style
                var ecran = (StackPanel)XamlReader.Parse("<StackPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' "
                    + "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:md='clr-namespace:ModeDebutant;assembly=ModeDebutant'>"
                    + "<StackPanel.Resources><DataTemplate x:Key='G'><TextBlock Text=\"{md:Tr 'Choisir la cible'}\" /></DataTemplate>"
                    + "<Style x:Key='S' TargetType='TextBlock'><Setter Property='Text' Value=\"{md:Tr 'Choisir la cible'}\" /></Style></StackPanel.Resources>"
                    + "<TextBlock Text=\"{md:Tr 'Choisir la cible'}\" /><TextBlock Style='{StaticResource S}' />"
                    + "<ContentControl Content='x' ContentTemplate='{StaticResource G}' /></StackPanel>");
                ecran.Measure(new Size(500, 500));
                List<string> Lus() => new[] { (TextBlock)ecran.Children[0], (TextBlock)ecran.Children[1],
                    (TextBlock)VisualTreeHelper.GetChild(VisualTreeHelper.GetChild(ecran.Children[2], 0), 0) }.Select(t => t.Text).ToList();

                var avant = Photo(alignement.VM, sequenceur.VM, soiree);
                Assert.All(Lus(), t => Assert.Equal("Choisir la cible", t));
                EnAnglais(() => {
                    Assert.All(Lus(), t => Assert.Equal(Anglais.Mots["Choisir la cible"], t));
                    Assert.Equal(Anglais.Mots["Choisir la cible"], soiree.Etapes[3].Titre);
                    Assert.Equal(Anglais.Mots["Séquenceur simplifié"], sequenceur.VM.Title);
                    Assert.Equal("Français", soiree.LangueBoutonTexte);

                    // Plus aucune phrase française connue ne traîne dans les trois écrans
                    var restes = Photo(alignement.VM, sequenceur.VM, soiree)
                        .Where(t => Anglais.Mots.TryGetValue(t.Value, out var a) && a != t.Value && !Anglais.Mots.ContainsValue(t.Value))
                        .Select(t => t.Key + " = « " + t.Value + " »").ToList();
                    Assert.True(restes.Count == 0, string.Join("\n", restes));
                });
                var apres = Photo(alignement.VM, sequenceur.VM, soiree);
                Assert.Equal("", string.Join("\n", avant.Where(t => apres[t.Key] != t.Value).Select(t => t.Key + " : « " + t.Value + " » puis « " + apres[t.Key] + " »")));
                Assert.All(Lus(), t => Assert.Equal("Choisir la cible", t));
            });
        }

        /// <summary>« fin vers 23h47 » est recalculé à chaque lecture : la minute peut changer entre deux photos.</summary>
        private static string SansHeure(string texte) => System.Text.RegularExpressions.Regex.Replace(texte, @"\b\d{2}h\d{2}\b", "00h00");

        /// <summary>Tous les textes montrés par ces cerveaux (sauf l'heure, qui avance toute seule).</summary>
        private static SortedDictionary<string, string> Photo(params object[] cerveaux) {
            var textes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var c in cerveaux) {
                foreach (var p in c.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)) {
                    if (p.PropertyType == typeof(string) && p.CanRead && p.Name != nameof(SoireeVM.HeureTexte)) { textes[c.GetType().Name + "." + p.Name] = SansHeure((string)p.GetValue(c) ?? ""); }
                }
            }
            return textes;
        }

        [Fact]
        public void Une_photo_ratee_garde_le_journal_de_Siril_tel_quel() {
            // Ce que cite « Détail » après un échec vient de Siril : mot pour mot
            var traitement = new Traitement.TraitementNuit(null, null);
            typeof(Traitement.TraitementNuit).GetProperty("Detail").SetValue(traitement, "Photo ");
            typeof(Traitement.TraitementNuit).GetProperty("Ton").SetValue(traitement, "Attention");
            EnAnglais(() => traitement.Retraduire());
            Assert.Equal("Photo ", traitement.Detail);
        }
    }
}
