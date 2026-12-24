using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La carte d'identité du plugin (Properties/AssemblyInfo.cs) et la fiche du catalogue de N.I.N.A.
    /// (Outils/manifeste-nina/manifest.json) décrivent le même plugin : elles doivent dire la même chose.
    /// Le numéro de version et l'empreinte n'y sont pas comparés : la fiche garde ceux de la dernière
    /// version PUBLIÉE, et Faire-manifeste.ps1 les lit dans la DLL.
    /// </summary>
    public class FicheDuCatalogueTests {
        private static readonly Assembly Plugin = typeof(ModeDebutantPlugin).Assembly;
        private static readonly JsonElement Fiche = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Sources.Racine, "Outils", "manifeste-nina", "manifest.json"))).RootElement;

        private static string Info(string cle) =>
            Plugin.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == cle).Value;

        [Fact]
        public void Meme_nom_meme_auteur_meme_identifiant() {
            Assert.Equal(Plugin.GetCustomAttribute<AssemblyTitleAttribute>().Title, Fiche.GetProperty("Name").GetString());
            Assert.Equal(Plugin.GetCustomAttribute<AssemblyCompanyAttribute>().Company, Fiche.GetProperty("Author").GetString());
            Assert.Equal(Plugin.GetCustomAttribute<GuidAttribute>().Value, Fiche.GetProperty("Identifier").GetString());
        }

        [Theory]
        [InlineData("License")]
        [InlineData("LicenseURL")]
        [InlineData("Repository")]
        [InlineData("Homepage")]
        [InlineData("ChangelogURL")]
        public void Memes_adresses(string champ) => Assert.Equal(Info(champ), Fiche.GetProperty(champ).GetString());

        [Fact]
        public void Memes_mots_cles() =>
            Assert.Equal(Info("Tags"), string.Join(",", Fiche.GetProperty("Tags").EnumerateArray().Select(t => t.GetString())));

        [Fact]
        public void Memes_descriptions() {
            var textes = Fiche.GetProperty("Descriptions");
            Assert.Equal(Plugin.GetCustomAttribute<AssemblyDescriptionAttribute>().Description, textes.GetProperty("ShortDescription").GetString());
            Assert.Equal(Info("LongDescription").Replace("\r\n", "\n"), textes.GetProperty("LongDescription").GetString());
            Assert.Equal(Info("FeaturedImageURL"), textes.GetProperty("FeaturedImageURL").GetString());
        }

        [Fact]
        public void L_aide_de_l_IA_est_dite() => Assert.Contains("AI assistance", Info("LongDescription"), StringComparison.Ordinal);
    }
}
