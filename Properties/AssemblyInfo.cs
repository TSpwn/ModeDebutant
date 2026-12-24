using System.Reflection;
using System.Runtime.InteropServices;

// ============================================================
// Carte d'identité du plugin.
// C'est CE fichier que N.I.N.A. lit pour afficher le plugin
// dans sa liste (onglet Plugins).
// ============================================================

// [OBLIGATOIRE] Identifiant unique du plugin (généré une fois, ne change jamais)
[assembly: Guid("3d87e151-d363-4708-bce9-5db3356abccc")]

// [OBLIGATOIRE] Version du plugin (à incrémenter à chaque nouvelle version)
// Deux numéros, car N.I.N.A. propose à chacun la PLUS HAUTE version compatible :
// l'édition pour N.I.N.A. 3.3 doit toujours rester au-dessus de celle pour 3.2.
// Même troisième chiffre = même contenu : 0.9.11 (pour 3.2) et 0.10.11 (pour 3.3).
#if NINA33
[assembly: AssemblyVersion("0.10.11.0")]
[assembly: AssemblyFileVersion("0.10.11.0")]
#else
[assembly: AssemblyVersion("0.9.11.0")]
[assembly: AssemblyFileVersion("0.9.11.0")]
#endif

// [OBLIGATOIRE] Nom affiché dans la liste des plugins de N.I.N.A.
[assembly: AssemblyTitle("Beginner Mode")]

// [OBLIGATOIRE] Description courte affichée sous le nom
// Les deux descriptions doivent rester IDENTIQUES à celles de Outils/manifeste-nina/manifest.json
// (la fiche du catalogue) : le test FicheDuCatalogueTests le vérifie.
[assembly: AssemblyDescription("Astrophotography without the jargon (English / Français): one step-by-step window, from connecting the camera to your finished picture.")]

// Auteur du plugin
[assembly: AssemblyCompany("Tom S")]
[assembly: AssemblyProduct("Beginner Mode")]
[assembly: AssemblyCopyright("Copyright © 2026 Tom S")]

// Version minimale de N.I.N.A. compatible avec ce plugin
#if NINA33
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.3.0.1074")]
#else
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]
#endif

// Licence du code du plugin
[assembly: AssemblyMetadata("License", "MPL-2.0")]
[assembly: AssemblyMetadata("LicenseURL", "https://www.mozilla.org/en-US/MPL/2.0/")]

// Où trouver le code source et la page du plugin (demandé par le dépôt des plugins de N.I.N.A.)
[assembly: AssemblyMetadata("Repository", "https://github.com/TSpwn/ModeDebutant")]
[assembly: AssemblyMetadata("Homepage", "https://github.com/TSpwn/ModeDebutant")]
[assembly: AssemblyMetadata("ChangelogURL", "https://github.com/TSpwn/ModeDebutant/releases")]

// Mots-clés de recherche
[assembly: AssemblyMetadata("Tags", "beginner,debutant,mode debutant,polar alignment,sequencer,simplifie")]

// Logo affiché à côté du nom dans la liste des plugins (servi par GitHub)
[assembly: AssemblyMetadata("FeaturedImageURL", "https://raw.githubusercontent.com/TSpwn/ModeDebutant/master/Images/logo-512.png")]

// Description longue affichée sur la page du plugin
[assembly: AssemblyMetadata("LongDescription", @"Beginner Mode walks you through a whole night of astrophotography, one step and one big button at a time. In English or French. (Formerly ""Mode Debutant"".)

1. CONNECT: camera and mount, in one button.
2. SHARPNESS: turn the ring until the big number stops going down.
3. ALIGNMENT (needs the Three Point Polar Alignment plugin): which bolt to turn and which way.
4. TARGET: type a name, or ask what is good tonight from your patch of sky.
5. PHOTOS: number of photos, exposure, start. The plugin builds a real advanced-sequencer sequence and follows it: photo count, time left, quality verdict, darks and flats, optional pause for clouds, phone alerts (ntfy).
6. PACK UP: night report, park and disconnect. With Siril (free, optional), it also stacks the night into a finished picture (colour cameras).

Night vision (whole screen in dark red) and four colour themes. Two simpler panels for the Imaging tab are included.

Made for an evening next to your telescope, not for an unattended observatory: this edition does not act on safety monitors or dome shutters.

Developed with AI assistance (Claude); maintained by the author.")]

// Champs techniques standard (inutilisés mais attendus)
[assembly: ComVisible(false)]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
