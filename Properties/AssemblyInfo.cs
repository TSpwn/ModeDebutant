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
[assembly: AssemblyVersion("0.9.3.0")]
[assembly: AssemblyFileVersion("0.9.3.0")]

// [OBLIGATOIRE] Nom affiché dans la liste des plugins de N.I.N.A.
[assembly: AssemblyTitle("Beginner Mode")]

// [OBLIGATOIRE] Description courte affichée sous le nom
[assembly: AssemblyDescription("Astrophotography without the jargon (English / Français): guided polar alignment (TPPA), a 3-setting sequencer and a step-by-step evening window. — L'astrophoto sans jargon : alignement polaire guidé (TPPA) et séquenceur en 3 réglages, avec de gros boutons et des consignes en français.")]

// Auteur du plugin
[assembly: AssemblyCompany("Tom S")]
[assembly: AssemblyProduct("Beginner Mode")]
[assembly: AssemblyCopyright("Copyright © 2026 Tom S")]

// Version minimale de N.I.N.A. compatible avec ce plugin
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]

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
[assembly: AssemblyMetadata("LongDescription", @"ENGLISH — The whole plugin is available in English: open « Ma soirée », click « English » at the bottom, restart N.I.N.A. It adds a guided polar alignment panel (needs the Three Point Polar Alignment plugin), a simplified sequencer (target, number of photos, exposure, gain, one GO button) and a step-by-step evening window that drives both.

FRANÇAIS — Deux panneaux « débutant » dans l'onglet imagerie, tout en français, sans jargon :

1. ALIGNEMENT POLAIRE SIMPLIFIÉ (nécessite le plugin TPPA)
Lance la mesure en un clic (monture déparquée toute seule), puis traduit les chiffres en consignes physiques : quelle vis tourner (bas ou haut), dans quel sens (grosses flèches), avec code couleur — et surtout ce que l'erreur donne en pixels de filé sur VOS poses, le seul chiffre qui dise quand s'arrêter. S'arrête tout seul quand la précision visée est atteinte ; si TPPA coupe le suivi sidéral, le plugin le signale et propose un bouton pour le remettre (jamais d'office).
Avec aussi : aide à la mise au point à la main, test de la monture, et un contrôle général « Prêt ? » avant de lancer une série.

2. SÉQUENCEUR SIMPLIFIÉ
- Tapez le nom d'une cible (M31, NGC 7000…) : le plugin la trouve, dit si elle est visible, et pointe le télescope dessus.
- « Ma fenêtre de ciel » : décrivez le morceau de ciel visible depuis votre balcon ou votre terrasse (de tel azimut à tel azimut, jusqu'à telle hauteur) ; les suggestions, la recherche et les avertissements en tiennent compte.
- Trois réglages : nombre de photos, temps de pose, gain — et un gros bouton GO.
- Le plugin fabrique alors une vraie séquence dans le séquenceur avancé de N.I.N.A. et la lance : dithering et retournement au méridien gérés automatiquement (ignorés si le matériel nécessaire n'est pas connecté).
- Pendant la série : avancement (photos RÉELLEMENT prises sur N), temps restant mesuré, dernière photo à l'écran et verdict qualité automatique (✅ photo validée / ⚠ mise au point à revoir / ⚠ nuages ou buée probables). Si plus rien n'avance ou si la caméra ne répond plus, le plugin le dit (à l'écran et sur le téléphone) au lieu de laisser croire que tout va bien.
- « Que photographier ce soir ? » : cinq cibles idéales calculées pour chez vous (hauteur, Lune, brillance).
- Météo de la nuit intégrée (couverture nuageuse heure par heure) avec garde-fou avant de lancer une longue série.
- Alertes sur votre téléphone (application gratuite ntfy) : série lancée, photo douteuse, série terminée.
- Darks automatiques en fin de série, même si vous l'arrêtez avant la fin : le plugin vous demande de couvrir le télescope, puis enchaîne tout seul.
- Bilan de nuit : un rapport HTML enregistré à côté des photos (qualité, courbe de netteté, guide Siril).
- Une section « Tous les réglages » (offset, binning, filtre, fréquence du dithering, nombre de darks) pour aller plus loin, au besoin.

Les photos sont enregistrées comme d'habitude dans le dossier d'images de N.I.N.A., prêtes à empiler (Siril, DeepSkyStacker…).")]

// Champs techniques standard (inutilisés mais attendus)
[assembly: ComVisible(false)]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
