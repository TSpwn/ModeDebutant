# Mode Débutant : documentation technique

> [Accueil](README.fr.md) · 🇬🇧 [Short English version](DEVELOPERS.md)

## Environnement cible

| Élément | Valeur |
|---|---|
| N.I.N.A. | 3.2.0.9001 (.NET 8) |
| Paquet NuGet de référence | `NINA.Plugin` **3.2.0.9001** (version identique à l'application, exigé pour la compatibilité) |
| Cible de compilation | `net8.0-windows`, WPF, AnyCPU |
| Dépendance externe requise à l'exécution | plugin **TPPA** installé dans N.I.N.A. (aucune référence à sa DLL — voir architecture) |
| Déploiement | copie automatique post-build de `ModeDebutant.dll` vers `%LOCALAPPDATA%\NINA\Plugins\3.0.0\ModeDebutant\` |

Compilation : `dotnet build -c Release` (N.I.N.A. doit être fermé, sinon la DLL cible est verrouillée).

## Structure des fichiers

```
ModeDebutant/
├── ModeDebutant.csproj              Projet SDK .NET 8 WPF + cible MSBuild "DeployToNina"
│                                    (désactivable : -p:DeployToNina=false = compiler sans installer)
├── Properties/AssemblyInfo.cs       Manifeste du plugin (GUID 3d87e151-d363-4708-bce9-5db3356abccc,
│                                    nom "Mode Debutant", version, métadonnées N.I.N.A.)
├── ModeDebutantPlugin.cs            Point d'entrée : [Export(IPluginManifest)], hérite PluginBase
│                                    (les métadonnées sont lues automatiquement dans AssemblyInfo)
├── Options.xaml / .cs               Page du plugin dans l'onglet Plugins : mode d'emploi court
│                                    DataTemplate "Mode Debutant_Options", [Export(ResourceDictionary)]
├── Commandes.cs                     CommandeSimple / CommandeAsync + MinuteurEcran, communs aux deux panneaux :
│                                    toute exception d'un clic part au journal + en notification
├── Calculs.cs                       Calculs purs, sans N.I.N.A. (hauteur/azimut, fenêtre de ciel,
│                                    médianes de référence du verdict) — testables seuls
├── AideImage.cs                     Vignette : ré-étirement de l'image (voir plus bas)
├── AlignementPolaire/
│   ├── AlignementPolaireDockableVM.cs           ViewModel du panneau (toute la logique)
│   ├── AlignementPolaireDockableTemplates.xaml  UI du panneau (DataTemplate
│   │                                            "ModeDebutant.AlignementPolaire.AlignementPolaireDockableVM_Dockable")
│   ├── AlignementPolaireDockableTemplates.xaml.cs  [Export(ResourceDictionary)]
│   ├── MessagesTppa.cs                          Messages sortants vers TPPA (IMessage)
│   ├── TestCharge.cs                            Test de la monture (alimentation, suivi réel)
│   └── Controle.cs                              Une ligne de la vérification générale « Prêt ? »
├── Soiree/                                      La fenêtre « Ma soirée » (v0.7.0, pilotage complet v0.8.0, matériel et réglages v0.9.0)
│   ├── SoireeLien.cs                            Registre statique : les deux panneaux s'y inscrivent ;
│   │                                            ouvre la fenêtre, change d'onglet N.I.N.A., active un
│   │                                            panneau (AvalonDock, par réflexion)
│   ├── SoireeVM.cs                              Le « cerveau » : déduit l'étape du moment de l'état
│   │                                            réel (1 tic/s), textes, Soleil et Lune de la nuit
│   ├── SoireeMateriel.cs                        Suite du cerveau (classe partielle) : choix de la
│   │                                            caméra et de la monture, rangement (v0.9.0)
│   ├── SoireeFenetre.xaml / .cs                 La fenêtre : styles, ciel étoilé, fondu, pastille
│   ├── SoireePastille.xaml / .cs                Le mini-rappel posé sur N.I.N.A.
│   └── Dessins.cs                               Anneau de progression, frise de la nuit, Lune (OnRender)
└── Sequenceur/
    ├── SequenceurSoiree.cs                      Ce que le séquenceur expose à « Ma soirée »
    ├── SequenceurDockableVM.cs                  ViewModel du panneau (recherche, GoTo, fabrication
    │                                            de la séquence, avancement, bilan) — classe partielle
    ├── SequenceurFenetreCiel.cs                 « Ma fenêtre de ciel » + la nuit étudiée (crépuscule
    │                                            réel → aube) pour les suggestions
    ├── SequenceurSurveillance.cs                Compteur réel des photos, poses ratées, blocage,
    │                                            dossier réel des images (ImageSaved)
    ├── SequenceurDockableTemplates.xaml         UI du panneau (DataTemplate
    │                                            "ModeDebutant.Sequenceur.SequenceurDockableVM_Dockable")
    └── SequenceurDockableTemplates.xaml.cs      [Export(ResourceDictionary)]
```

## Architecture — principe central

**Aucune référence à la DLL de TPPA.** Toute la communication passe par le *message broker* de
N.I.N.A. (`NINA.Plugin.Interfaces.IMessageBroker` / `ISubscriber` / `IMessage`), un bus de
messages public inter-plugins. C'est le choix « option A » retenu après décompilation de TPPA
(ILSpy/ilspycmd) : TPPA publie et écoute volontairement ces canaux, ce qui en fait un contrat
public stable entre versions.

### Canaux utilisés (topics, relevés dans le code décompilé de TPPA)

**En réception (on s'y abonne) :**
- `PolarAlignmentPlugin_PolarAlignment_AlignmentError` — publié par TPPA à chaque plate-solve
  réussi pendant la phase d'ajustement (toutes les quelques secondes). `Content` = objet anonyme
  `{ AzimuthError, AltitudeError, TotalError }` en **degrés** (lecture par réflexion sur les
  propriétés publiques, même technique que TPPA utilise en sens inverse).
- `PolarAlignmentPlugin_PolarAlignment_Progress` — `Content` = `ApplicationStatus`
  (statut texte : Capture, Solving, Slewing…). Sert aussi de « signe de vie ».

**En émission :**
- `PolarAlignmentPlugin_DockablePolarAlignmentVM_StartAlignment` — démarre TPPA à distance.
  `Content` = classe `ContenuDemarrage` dont **toutes les propriétés sont de type `object`** :
  `null` = propriété non transmise → TPPA conserve son réglage (son `TryGetValue<T>` par
  réflexion ignore les null). Propriétés supportées (noms exacts attendus par TPPA) :
  `ManualMode` (bool), `StartFromCurrentPosition` (bool), `AlignmentTolerance` (double, arcmin),
  `ExposureTime` (double, s), `Gain` (int), `Offset` (int), `Binning` (short), `Filter` (string),
  `SearchRadius` (double, °), `TargetDistance` (int, °), `MoveRate` (int), `EastDirection` (bool).
- `PolarAlignmentPlugin_DockablePolarAlignmentVM_StopAlignment` — annule la routine en cours.

### Autres services N.I.N.A. injectés (MEF, [ImportingConstructor])

- `IProfileService` — profil actif (latitude pour l'hémisphère, stockage des réglages).
- `IMessageBroker` — le bus de messages ci-dessus.
- `IImagingMediator` — événement `ImagePrepared` : chaque image capturée/traitée par N.I.N.A.
  (dont celles de TPPA) fournit un `IRenderedImage` ; son `BitmapSource` est affiché en vignette
  (`Freeze()` obligatoire : l'événement arrive sur un thread non-UI).
- `ICameraMediator` / `ITelescopeMediator` — vérifications d'avant-démarrage
  (`GetInfo().Connected`, `GetInfo().AtPark`).
- `PluginOptionsAccessor` (NINA.Profile) — persistance des réglages par profil, clé = GUID du plugin.

## Architecture — séquenceur simplifié (étape 4)

Contrairement au panneau TPPA (message broker + contrat relevé par décompilation), le séquenceur
simplifié ne repose que sur des **interfaces publiques des paquets NuGet N.I.N.A.** — aucun
contrat fragile :

- `ISequenceMediator` (NINA.Sequencer.Interfaces.Mediator) — le point d'entrée officiel :
  `SetAdvancedSequence(racine)` remplace la séquence de l'onglet « séquenceur avancé » puis
  `StartAdvancedSequence(false)` la lance (l'`await` dure toute la série : le retour de la tâche
  = fin de série, normale ou annulée). `CancelAdvancedSequence()` pour le bouton STOP,
  `IsAdvancedSequenceRunning()` en garde-fou avant démarrage, `SwitchToAdvancedView()` pour le
  lien « voir le détail ».
- Séquence fabriquée par programme, à l'identique de ce que produirait l'onglet séquenceur :
  `SequenceRootContainer` + ses trois zones **dans cet ordre imposé** (`StartAreaContainer`,
  `TargetAreaContainer`, `EndAreaContainer` = `Items[0..2]`), un `DeepSkyObjectContainer`
  (porte le nom de la cible → noms de fichiers et affichage) contenant un `SmartExposure`
  (bloc officiel = SwitchFilter + TakeExposure + LoopCondition + DitherAfterExposures).
- Réglages traduits : `TakeExposure.ExposureTime/Gain` (−1 = réglage caméra), `Binning` 1×1,
  `ImageType` LIGHT ; `LoopCondition.Iterations` = nombre de photos ;
  `DitherAfterExposures.AfterExposures` = 1 si dithering demandé **et** guidage connecté, sinon 0 ;
  `MeridianFlipTrigger` ajouté aux déclencheurs de la racine si demandé **et** monture connectée.
- Avancement : abonnement `PropertyChanged` sur `LoopCondition.CompletedIterations` (la boucle
  compte elle-même ses tours) → « Photo x sur N » + temps restant estimé
  (N × (pose + 5 s de marge)).
- Recherche de cible : `NINA.Astrometry.DatabaseInteraction` (constructeur sans argument →
  base `%LOCALAPPDATA%\NINA\NINA.sqlite`, celle de l'atlas du ciel), `GetDeepSkyObjects` avec
  `ObjectName` (correspond sur « M31 », « M 31 », noms usuels du catalogue NAME), limite 8,
  tri magnitude croissante. Visibilité : `Coordinates.Transform(latitude, longitude)` →
  hauteur topocentrique > 0.
- GoTo : `ITelescopeMediator.SlewToCoordinatesAsync` (vérifs préalables : monture connectée,
  non parquée, cible au-dessus de l'horizon).
- Les constructeurs des blocs de séquence exigent une flopée de médiateurs N.I.N.A. : tous
  importés par MEF dans le constructeur du ViewModel (`IImageHistoryVM`, `IMeridianFlipVMFactory`,
  `INighttimeCalculator`, `IFramingAssistantVM`, `IPlanetariumFactory`, etc.).

### Machine à 3 états (SequenceurDockableVM)
- **Préparation** : cible (facultative — sinon on photographie là où pointe le télescope),
  réglages de la série, durée totale estimée en direct, gros bouton GO.
- **En cours** : avancement, barre de progression, vignette, qualité de mise au point
  (⭐ étoiles + HFR, mêmes recettes que le panneau alignement), STOP.
- **Bilan** : terminée ✅ / arrêtée ⏹ / erreur ⚠, nombre de photos réellement prises, dossier
  des images, bouton « nouvelle série ».

## Logique métier (AlignementPolaireDockableVM)

### Machine à 3 états
- **Attente** : consignes de préparation, options de démarrage, gros bouton vert.
- **Mesure** : après clic Démarrer ou dès qu'un message Progress arrive (couvre le cas où
  l'utilisateur lance TPPA depuis l'interface TPPA d'origine). Vignette photo + statut TPPA.
- **Ajustement** : dès qu'un message AlignmentError arrive. Cadran + flèches.

### Traduction des erreurs en consignes (conventions extraites de TPPA)
- Conversion : degrés × 60 → minutes d'arc ; affichage 1 décimale + symbole ′.
- Hémisphère : `Northern = latitude du profil > 0` ; inverse la consigne haut/bas au sud
  (identique au code TPPA `PolarErrorDetermination.CurrentMountAxis*ErrorDirection`).
- Azimut : erreur > 0 → pousser vers la GAUCHE (les deux hémisphères) ; < 0 → DROITE.
- Altitude (hémisphère nord) : erreur > 0 → axe trop haut → DESCENDRE ; < 0 → MONTER. Inversé au sud.
- Une seule flèche active à la fois : l'axe avec la plus grande erreur absolue.
- Échelle qualitative sur l'erreur totale : Parfait < 1′ · Presque 1–3′ (vert) · Un peu 3–10′
  (orange) · Beaucoup 10–30′ · Énormément > 30′ (rouge). Si l'erreur passe sous la tolérance
  choisie par l'utilisateur : état vert « Objectif atteint », les deux cartes affichent ✓
  (TPPA s'arrête alors de lui-même — comportement natif sous `AlignmentTolerance`).

### Garde-fous
- Avant démarrage : caméra connectée ; monture connectée (si mode GoTo) ; monture non parquée
  (`AtPark`) — sinon alerte orange en français avec la marche à suivre, et rien n'est lancé.
- Chien de garde (`System.Timers.Timer`, 5 s) : si aucun message TPPA dans les 20 s suivant un
  démarrage, alerte « TPPA ne répond pas » avec pistes de diagnostic.
- Détection de TPPA absent (existence du dossier
  `%LOCALAPPDATA%\NINA\Plugins\3.0.0\Three Point Polar Alignment`) → bandeau rouge en phase Attente.
- **Focale et taille de pixel renseignées** : TPPA résout chaque photo par astrométrie, et
  N.I.N.A. calcule le champ (`-fov`) à partir de ces deux valeurs. Si l'une manque, le solveur
  cherche à la mauvaise échelle et échoue photo après photo sans message clair. Vérifié au
  démarrage, avec renvoi vers la carte « 🔭 Votre matériel ».
  ⚠ Le test doit être `double.IsNaN(x) || x <= 0` : un profil peut contenir `NaN` (case jamais
  remplie), et **`NaN <= 0` est faux** — un simple `x <= 0` laisse passer le cas. Vu en vrai
  le 2026-08-29 sur le profil de l'utilisateur.

### Vignette : pourquoi il faut ré-étirer l'image soi-même
Une photo d'astronomie brute est presque noire ; il faut « étirer » l'histogramme pour la voir.
N.I.N.A. le fait pour son propre écran, **mais ne nous donne pas le résultat**. Vérifié par
décompilation de `ImageControlVM.ProcessAndUpdateImage` (N.I.N.A. 3.2.0.9001) :

```csharp
var etiree = await ProcessImage(brute, parameters, ct);       // version étirée
ImagePrepared?.Invoke(this, new ImagePreparedEventArgs {
    RenderedImage = brute,                                     // ← la BRUTE part dans l'événement
    Parameters = parameters });
RenderedImage = etiree;                                        // l'étirée reste pour son écran
```

L'événement transmet donc **toujours** l'image avant étirement, quels que soient les réglages du
profil ou le `PrepareImageParameters` de la capture — TPPA capture pourtant bien en
`AutoStretch = true`, et le plate solving de N.I.N.A. en `AutoStretch = null` (défaut du profil).
Aucun réglage ne change ce comportement : la vignette était noire pour cette seule raison.

Solution retenue (`EtirerPourAffichage`) : refaire l'étirement avec **exactement** les réglages du
profil, pour obtenir la même image que celle qu'affiche N.I.N.A. —
`Stretch(ImageSettings.AutoStretchFactor, ImageSettings.BlackClipping, unlinked)` avec
`unlinked = IsBayered && DebayerImage && UnlinkedStretch` (même condition que N.I.N.A.).
Le débayerisage, lui, a déjà eu lieu **avant** l'événement : l'image reçue est en couleur.
`GetThumbnail()` ne serait d'aucun secours — il se contente de réduire `Image`, donc noir aussi.

Deux précautions : l'image étirée est réduite à 640 px de large avant affichage (une vignette de
220 px n'a pas besoin de 12 mégapixels, et la machine cible n'a que 8 Go), et la réduction passe
par `Dispatcher.InvokeAsync` — **pas** `Invoke`, qui bloquerait le fil d'imagerie si l'affichage
est occupé. Un verrou `vignetteEnCours` saute les photos arrivant pendant un étirement, et la
vignette n'est préparée que quand le panneau l'affiche (réglage ou alignement en cours).

### Qualité d'image
Sur chaque `ImagePrepared` : réutilise `RawImageData.StarDetectionAnalysis` si déjà calculée par
N.I.N.A., sinon lance `IRenderedImage.DetectStars(...)` (détecteur officiel, sensibilité normale).
Affiche « ⭐ N étoiles · Netteté (HFR) : x,x (petit = net) » ou une alerte si zéro étoile.
Garde anti-concurrence (une analyse à la fois, les images excédentaires sont sautées) ;
tout échec du comptage est silencieux (bonus d'information, jamais bloquant).

### Réglages persistés (PluginOptionsAccessor, par profil)
Simples : `MontureGoto` (défaut true), `DemarrerSurPlace` (défaut false), `ToleranceArcmin`
(défaut 1.0, curseur 0,5–10 pas 0,5). Avancés (section repliée, champs texte, vide = réglage TPPA
conservé, virgule décimale acceptée) : pose, gain, offset, binning, filtre, rayon de recherche,
distance de rotation, vitesse, sens Est/Ouest (ComboBox 3 états).

## Particularités UI notables
- Le thème N.I.N.A. restyle les `CheckBox` en interrupteurs ON/OFF **et masque leur contenu** :
  les libellés doivent être placés à côté (DockPanel), jamais dans le `Content`.
- DataTemplates découverts par convention de nommage N.I.N.A. :
  `"<Nom du plugin>_Options"` et `"<Namespace.Classe VM>_Dockable"`, dans des
  `ResourceDictionary` exportés via `[Export(typeof(ResourceDictionary))]`.
- `RaisePropertyChanged(string.Empty)` = rafraîchir tous les bindings (utilisé aux changements de phase).
- Textes 100 % français, zéro jargon : « Vis du bas (gauche-droite) », « Vis du haut
  (monter-descendre) », flèches Unicode 64 px, carte inactive estompée (opacité 0,35).

## Extensions v0.3.0 (séquenceur)
- **Position d'observation en clair** (panneau alignement) : lat/long/altitude + ville (BigDataCloud),
  saisie manuelle (`ChangeLatitude/Longitude/Elevation`), géolocalisation IP (ipapi.co) + altitude
  du relief (open-meteo).
- **Vie privée** : la météo et le nom de la ville reçoivent une position arrondie à une dizaine de
  kilomètres. Une case des options du plugin (« Votre vie privée ») coupe ces deux envois.
- **Alertes téléphone** : ntfy.sh (canal aléatoire persisté, POST HTTPS, titres ASCII) — série
  lancée / changements de verdict uniquement / fin / erreur. Bouton d'essai.
- **« Que photographier ce soir ? »** : base sqlite locale (mag ≤ 9, taille ≥ 5′), altitude simulée
  sur 4 instants de la soirée, Lune (NOVAS + illumination, écart 30° si > 40 %), note
  hauteur+brillance+distance Lune, top 5 dans la liste de cibles.
- **Météo de la nuit** : open-meteo cloud_cover horaire, résumé + frise emoji, garde-fou au GO
  (≥ 70 % de nuages avant la fin estimée → avertissement, second clic force).
- **Darks fin de série** : escale « couvrez le télescope » (alerte téléphone urgente), seconde
  séquence ImageType DARK avec réglages mémorisés identiques, verdict étoiles désactivé.
- **Bilan de nuit** : rapport HTML à côté des photos (récolte, verdicts, HFR min/moy/max,
  courbe SVG, guide Siril), bouton d'ouverture dans l'écran de fin.

## Version 0.6.0 (relecture complète, décembre 2026)

Relecture de tout le plugin, mécanismes et écrans.

**Les deux panneaux — corrigé (le plus important)**
- **Les panneaux ne se rafraîchissaient pas tout seuls.** N.I.N.A. construit les panneaux des
  plugins pendant son démarrage, sur un fil de travail ; or un `DispatcherTimer` s'attache au
  fil qui le crée, et celui-là n'affiche rien : les deux minuteurs d'écran ne tiquaient
  jamais, sans la moindre erreur. Tout ce qui en dépend restait figé sur l'état d'ouverture :
  bandeau de la monture, tableau de bord « Tout est prêt ? », heure de fin, temps restant,
  chien de garde de série, fraîcheur des mesures TPPA. Vu à l'écran en changeant de profil
  (N.I.N.A. avait 127 mm, les panneaux affichaient encore « Focale non renseignée » cinq
  minutes plus tard) et prouvé par le journal. Les minuteurs passent maintenant par
  `MinuteurEcran.Demarrer` (`Commandes.cs`), rattaché d'office au fil d'interface ; le journal
  de N.I.N.A. l'atteste à chaque démarrage (« minuteur d'ecran 'Alignement' actif »).
- Place libre du disque des images lue en arrière-plan (au plus toutes les 30 s) : un lecteur
  réseau débranché ne peut plus figer l'écran.

**Séquenceur — corrigé**
- **Compteur de photos réel.** `LoopCondition.CompletedIterations` avance aussi quand la pose
  échoue (vérifié dans le code de N.I.N.A.) : une caméra débranchée donnait « 30 sur 30, série
  terminée » sans une seule image. Le compte vient maintenant de `TakeExposure.ExposureCount` ;
  un tour raté est rejoué (`Iterations` allongé d'autant) ; trois ratés de suite arrêtent la
  série proprement, avec le bon message.
- **Darks après un arrêt manuel** (ils n'étaient proposés qu'après une série complète).
- **Bouton GO** : le « second clic = on y va quand même » se déclenchait sur un double-clic, et
  ne redemandait rien si la liste des soucis changeait. Confirmation liée à la liste affichée
  et à un délai de 1,5 s.
- **Pointage** : visibilité recalculée à l'instant du clic, annulable (`StopSlew`), limité à
  5 minutes, déparquage automatique.
- **Verdict qualité** : référence = médiane des 5 meilleures photos, au lieu du record absolu
  (une seule photo exceptionnelle rendait toutes les suivantes « à revoir »).
- **Chien de garde de série** : plus aucune activité depuis max(15 min, 4 × pose + 5 min) →
  alerte à l'écran et sur le téléphone.
- Minuteurs d'écran protégés par try/catch, carnet de nuit verrouillé (il est écrit depuis un
  thread de fond), tableau de bord redessiné seulement quand il change, météo rechargée toutes
  les 30 minutes, temps restant calculé sur la cadence mesurée, dossier réel des images
  (`IImageSaveMediator.ImageSaved`).

**Séquenceur — ajouté**
- **« Ma fenêtre de ciel »** (balcon, terrasse) : azimut gauche/droit + hauteur mini/maxi. Les
  suggestions cherchent le plus long passage continu dans la fenêtre, entre le crépuscule réel
  (Soleil sous −12°) et l'aube ; recherche, pointage et GO en tiennent compte.
- Boutons GO / ARRÊTER fixés en bas du panneau, Entrée pour chercher, centrage de départ sauté
  si la cible vient d'être centrée.

**Alignement polaire — corrigé**
- Commandes protégées (`Commandes.cs`) : `Demarrer` était un `async void` sans filet autour de
  l'envoi à TPPA.
- **Monture déparquée toute seule** au démarrage ; boutons « Déparquer » / « Remettre le suivi »
  dans le bandeau.
- **L'alerte n'était affichée que dans l'onglet « Aligner »** : « Commencer le réglage » sans
  caméra ne montrait rien. Elle est maintenant au-dessus du bouton d'action de chaque onglet
  concerné, et aussi dans l'écran d'ajustement (astrométrie qui échoue en boucle pendant qu'on
  tourne les vis).
- **TPPA ne prévient pas quand il s'arrête** (aucun message sur le bus à la fin — vérifié dans
  son code) : l'écran restait figé. Son silence est maintenant lu : « TPPA a confirmé
  l'alignement » si l'objectif était atteint, alerte sinon ; âge de la dernière mesure affiché
  en permanence pendant l'ajustement.
- Un seul défilement (les `ScrollViewer` internes des onglets avalaient la molette), carte
  matériel rafraîchie quand la caméra se connecte, pas de démarrage pendant un test de monture.

**Alignement polaire — ajouté**
- Sous « Précision visée » : l'effet réel en pixels de filé avec la focale, les pixels et la
  pose, et la valeur à viser si c'est trop.
- Pose de référence reprise du séquenceur tant qu'elle n'est pas saisie ; historique des six
  derniers HFR dans l'aide à la mise au point (marge de bruit 5 % au lieu de 3 %).

## Version 0.7.0 (fenêtre « Ma soirée », décembre 2026)

Une vraie fenêtre WPF dans le plugin (pas un panneau ancrable), pour l'utilisateur qui revient
après des mois sans astro. Voir le guide en tête de ce fichier.

- **Aucune logique dupliquée** : `SoireeVM` lit l'état public des deux ViewModels (inscrits dans
  `SoireeLien` à leur construction) et des médiateurs caméra/monture, une fois par seconde, et
  en déduit l'étape. Les panneaux exposent en plus : `OngletIndex`, `MiseAuPointFaiteLe`,
  `AlignementTermineLe` / `AlignementReussi` (alignement), `DarksEnCours`, `PrevisionsNuages`
  (séquenceur). « Fait ce soir » = dans les 14 dernières heures.
- **Navigation** : `IApplicationMediator.ChangeTab`, `DockableVM.IsVisible = true`, puis
  activation du panneau dans AvalonDock par réflexion (`DockingManager.Layout` → élément dont
  le `ContentId` est le nom de la classe du VM → `IsSelected` / `IsActive`). Si N.I.N.A. change,
  cela ne fait simplement rien : l'onglet Acquisition est déjà affiché.
- **Vie de la fenêtre** : créée sur le fil d'interface au premier besoin ; la croix la cache
  (`Cancel` + `Hide`) ; elle se ferme pour de bon avec la fenêtre principale. Ouverture au
  démarrage seulement quand la fenêtre de N.I.N.A. ne bouge plus (elle s'agrandit en démarrant).
- **Pastille** : fenêtre sans bordure dont l'`Owner` est la fenêtre de N.I.N.A. (elle reste donc
  au-dessus de N.I.N.A. seulement, se réduit et se ferme avec lui). Elle apparaît quand la
  grande fenêtre est cachée ou recouverte — recouvrement mesuré dans l'ordre réel des fenêtres
  (`EnumWindows` énumère du haut vers le bas de la pile).
- **Styles** : N.I.N.A. impose ses styles implicites à toute fenêtre de l'application, et un
  style implicite de `TextBlock` posé dans la fenêtre ne traverse pas les modèles. Chaque texte
  porte donc un style nommé, chaque bouton un modèle complet.
- **Animations** peu coûteuses et coupées quand la fenêtre est cachée ou réduite (un tiers des
  étoiles scintille, à 12 images/s) ; interrupteur pour tout arrêter.

## Version 0.8.0 (tout piloter depuis « Ma soirée », décembre 2026)

Demande : « quand on clique sur connecter la monture ça met N.I.N.A. en premier plan, c'est pas
possible de faire tous les choix directement dans la mini app ? ».

- **Les boutons agissent sur place.** `SoireeVM.ConstruireHero` pose pour chaque étape le texte
  des deux boutons ET leur action (un `Action` qui exécute la commande du panneau :
  `CommencerReglageCommand`, `DemarrerCommand`, `PointerCommand`, `LancerDarksCommand`…). Texte
  et action sont posés ensemble : un clic fait toujours ce qui est écrit, même si l'état a
  changé juste avant. Aucune mécanique n'est dupliquée : les garde-fous restent ceux des panneaux.
- **Les champs sont les mêmes réglages** : les `TextBox` de la fenêtre sont liées aux propriétés
  des panneaux (`Sequenceur.NbPhotosTexte`, `Alignement.PoseReglageTexte`, `Sequenceur.CibleTexte`…),
  la liste des cibles à `Sequenceur.Resultats` / `CibleChoisie`.
- **Étape 4 confirmée, pas devinée** : choisir une ligne ne suffit plus à cocher l'étape (la
  fenêtre filerait à l'étape 5 avant qu'on ait pu pointer). Elle l'est sur « Continuer », ou
  quand une série est lancée avec une cible.
- **Connexion sans changer d'onglet** : `camera.Connect()` puis `monture.Connect()` ; un échec
  est expliqué dans la fenêtre (« pas de réponse de la caméra »).
- **Rester devant** (`SoireeFenetre.QuandOnPerdLaMain`) : Windows met une boîte ET sa fenêtre
  mère devant ; quand N.I.N.A. ouvre « Slew and center », sa grande fenêtre recouvre donc
  « Ma soirée ». À la perte de la main, si aucun bouton de souris ni Alt/Windows n'est enfoncé
  et que le curseur n'est pas sur un autre programme (barre des tâches), la fenêtre se
  réactive 150 ms plus tard. Elle attend si N.I.N.A. a ouvert une boîte modale
  (`IsWindowEnabled` faux), et laisse passer les liens « … dans N.I.N.A. » (`LaisserPasser`).
- **Boutons toujours visibles** : ils sont sortis de la zone qui défile. Les textes des panneaux
  passent par `Nettoyer` (les émojis récents s'affichent en carrés dans cette fenêtre).

## Version 0.9.0 (appareils, réglages et rangement dans « Ma soirée », décembre 2026)

Demande : mettre dans la fenêtre les trois choses qui obligeaient encore à passer par N.I.N.A.

- **Choisir la caméra et la monture** (`Soiree/SoireeMateriel.cs`). N.I.N.A. ne donne aux plugins
  que « connecter l'appareil choisi » ; la liste vit dans le sélecteur de l'onglet Équipement
  (`IDeviceChooserVM` : `Devices`, `SelectedDevice`). On l'atteint par réflexion : champ
  `handler` du médiateur (`DeviceMediator<,,>`), puis sa propriété `DeviceChooserVM`. Choisir une
  ligne pose `SelectedDevice` (après `Disconnect()` si l'ancien est connecté) ; N.I.N.A. écrit
  l'identifiant dans le profil à la première connexion réussie, comme depuis son onglet.
  « Chercher à nouveau » appelle `Rescan()` du médiateur. Si une future version de N.I.N.A.
  renomme ce champ, les sélecteurs valent `null` : les liens « Changer » disparaissent et le
  reste marche comme avant (une ligne d'avertissement dans le journal).
- **Réglages repliés** : un lien par étape déplie une tuile liée aux propriétés des panneaux —
  étape 3 `Alignement.MontureGoto`, `DemarrerSurPlace`, `ToleranceArcmin` (deux boutons, pas de
  0,5′, bornes 0,5–30 comme la réglette) ; étape 4 `Sequenceur.FenetreCielActive` et ses quatre
  champs ; étape 5 `GainSerieTexte`, `DarksActif`, `NbDarksTexte`, `DitherActif`,
  `DitherFrequenceTexte`, `CentrageActif`, `ParkFinActif`. Visible seulement tant que le réglage
  peut encore changer (panneau en attente / en préparation). Déplié, l'explication de l'étape
  s'efface pour laisser la place.
- **Ranger** (étape 6) : `ParkTelescope` (5 minutes au plus, annulable), puis `Disconnect()` de
  la caméra et de la monture. Parcage raté ou annulé : rien n'est déconnecté, on propose
  « Réessayer de parquer » ou « Déconnecter sans parquer ». Monture qui ne sait pas se parquer
  (`CanPark` faux) : déconnexion seule, avec la consigne de la replacer à la main. Caméra encore
  refroidie (`CoolerOn`) : avertissement orange. La tuile n'apparaît que si rien ne tourne.
  Pendant et après le rangement la fenêtre reste sur l'étape 6 (déconnecter ramènerait sinon
  « l'étape du moment » à 1 avant qu'on ait lu « c'est rangé »).
- **La molette** : un champ de saisie contient une zone de défilement qui avale la molette même
  quand elle n'a rien à faire défiler ; le centre restait figé dès que la souris survolait un
  champ. `SoireeFenetre.QuandLaMoletteTourne` (PreviewMouseWheel) la rend au centre, sauf si la
  liste survolée peut encore défiler elle-même.
- **Windows 11 et le « Contrôle intelligent des applications »** (Smart App Control). Vu le
  2026-12-04 : après une recompilation, N.I.N.A. affiche « Failed to load plugin Mode Debutant…
  Une stratégie de contrôle d'application a bloqué ce fichier (0x800711C7) » et Sécurité Windows
  envoie une notification. La DLL n'est pas signée ; Windows demande un avis au service en ligne
  de Microsoft pour CHAQUE fichier (donc chaque compilation), et l'avis n'est pas prévisible :
  deux compilations ont été refusées, la suivante acceptée. Ce n'est pas une détection de virus
  (aucune menace dans l'historique). Pour le voir : journal Windows
  `Microsoft-Windows-CodeIntegrity/Operational`, événements 3077 et 3118. Les seules vraies
  solutions sont de signer la DLL avec un certificat reconnu, ou que le propriétaire du PC
  désactive lui-même ce contrôle (Sécurité Windows > Contrôle des applications et du navigateur)
  — un choix de sécurité qui lui revient.

## Versions 0.9.9 (N.I.N.A. 3.2) et 0.10.9 (N.I.N.A. 3.3), décembre 2026

Même code, deux éditions : `dotnet build` pour la 3.2, `-p:Nina33=true` pour la 3.3.

- **Nouvelle fenêtre « Ma soirée »** : un écran par étape, vision de nuit, volets de réglages.
- **Quatre ambiances** (`Soiree/SoireeAmbiance.cs`, `Theme/Palette*.xaml`) : ciel de l'heure (départ),
  Galerie, Atlas noir, Atlas clair. Mêmes clés partout ; `BancEcrans --contrastes` vérifie la lisibilité.
- **Langue changée sans redémarrer**, et anglais au premier démarrage. Un choix déjà fait est gardé.
- **Nouveaux réglages** : flats, mise au point refaite toute seule, guidage, refroidissement, pause
  quand les étoiles disparaissent, arrêt à la sortie de la fenêtre de ciel, recentrage.
- **« Obtenir ma photo »** (`Traitement/`) : Siril en arrière-plan, script Python fourni.
- **Le grain n'est plus pris pour des étoiles** (`AideImage.SansLeGrain`). Le détecteur de N.I.N.A.
  trouvait jusqu'à 43 « étoiles » sur une photo prise bouchon en place : le bouchon était refusé
  avant les darks, et un bouchon oublié toute la nuit passait inaperçu. Seuls restent les points
  nettement plus brillants que le grain (3 fois en couleur, 5 fois en noir et blanc).
- **Mise au point** : l'écran ne se fige plus à chaque photo (jusqu'à 4,2 s avant, 0,2 s après).
- **Bilan** : les photos sans étoile sont signalées ; le grand chiffre compte les photos, pas les darks.
- **Tests automatiques** : près de 400, dans les deux éditions, dont une nuit complète.

---

## Version 0.9.11 (correctif de bugs et votre lieu, décembre 2026)

- **Lieu non réglé** (0°, 0° dans un N.I.N.A. tout neuf) : « Ma soirée » n'affiche plus d'heures de nuit fausses. À la
  place, « Lieu non réglé » et le bouton « Me localiser » (`Soiree/SoireeLieu.cs`), qui emploie la recherche du panneau
  d'alignement (`LocaliserParInternetCommand`) et ouvre le volet du ciel. On y trouve aussi la saisie à la main.
- **Changement de lieu** : « Ma soirée » écoute `LocationChanged` et refait la nuit tout de suite (avant : 10 minutes au plus).
  Un calcul parti avec l'ancien lieu est jeté.
- **Noms des onglets** : N.I.N.A. en français dit « Acquisition », pas « Imagerie ».
- **Caméra muette** : l'écran prévient dès que la photo a trop de retard (`AlerteEnDirect`, `PoseEnRetard`), sans attendre
  que N.I.N.A. abandonne. Le temps restant suit le rythme réel de la série (`RythmeDe`).
- **Retournement au méridien non fait** : le plugin avertit et laisse la série continuer (`SurveillerRetournement`).
- **Monture** : « Annuler » pendant que TPPA la déplace l'arrête et vérifie l'arrêt ; à la fermeture de N.I.N.A., l'ordre d'arrêt part
  avant la déconnexion, sans vérification possible ensuite (`ArretMonture.cs`). Le test de la monture lit la position directement sur la monture (`GetCurrentPosition`), pas la
  copie de `GetInfo()`, qui peut avoir deux secondes de retard.
- **Boutons** : un double ou triple clic ne lance l'action qu'une fois (`Soiree/GardeClic.cs`).
- **Recommencer une nouvelle soirée** : après une série finie, le bouton referme la série, oublie la cible et ramène à la
  première étape (`SoireeVM.NouvelleSoiree`).
- **Avertissements** : un seul modèle de bandeau, lu par les lecteurs d'écran (`Theme/Bandeau.cs`).
- **Changement d'heure** : fins de série et durées restent justes la nuit du passage à l'heure d'été ou d'hiver (`HeureDans`,
  `MinutesEntre`). En anglais, les heures s'écrivent 21:46 (`Langue.FormatHeure`).
- **Météo** : une nuit presque finie et à moitié couverte n'est plus annoncée « dégagée toute la nuit ».

## Version 0.9.10 (deuxième relecture du mainteneur de N.I.N.A., décembre 2026)

- **Fin de nuit** : la séquence fabriquée met la monture au repos (`ParkScope`, sinon suivi coupé) **avant**
  `WarmCamera`. N.I.N.A. répond « réussi » même quand le pilote refuse de parquer : le plugin regarde donc la monture
  elle-même (`QuandMontureDeFin`, `ConfirmerParcage`), donne l'ordre de couper le suivi si besoin et prévient aussitôt.
  Le retournement au méridien est accroché à la cible : il ne peut plus partir pendant la fin de nuit. « Ranger » parque, débranche la monture, attend la fin du réchauffement, puis débranche la caméra (elle reste branchée si le réchauffement n'est pas confirmé). N.I.N.A. débranche le matériel avant `Teardown()` : ce qui doit encore parler à la monture passe par `AvantFermeture` (le message WM_CLOSE de la fenêtre principale).
- **Changement de profil** : les trois écrans écoutent `ProfileChanged` et relisent réglages, lieu et fenêtre de ciel
  (`QuandProfilChange`). Une série en cours garde la cible avec laquelle elle est partie.
- **Fermeture** : `ModeDebutantPlugin.Teardown()` appelle `Fermer()` sur chaque écran (`*Fermeture.cs`) : abonnements,
  minuteurs et annulations sont rendus. `Tests/FinDeNuitTests.cs` compte les abonnés restants.
- **Test de la monture** : le suivi n'est pas remis si un arrêt est refusé ou non confirmé, ni après une erreur ou une coupure.
- **Une seule description** : `Tests/FicheDuCatalogueTests.cs` compare `AssemblyInfo.cs` et la fiche du catalogue.
- **Publication par GitHub** : pousser une étiquette `v*` lance `.github/workflows/publier.yml` (tests, DLL, empreinte,
  brouillon de Release). On relit le brouillon, puis on le publie à la main.
- **Pas couvert par l'édition 3.2** : les capteurs de sécurité (`ISafetyMonitor`) et l'ouverture de la coupole.

## Version 0.9.3 (suite de la relecture du mainteneur de N.I.N.A., décembre 2026)

Le plugin a été accepté dans le catalogue officiel de N.I.N.A. (0.9.2). Le mainteneur a laissé
trois remarques pour la suite ; les trois sont traitées :

- **Test de la monture interrompu** : s'il s'arrête parce qu'un ordre d'arrêt est refusé ou
  que la monture bouge encore, il ne remet plus le suivi. Une monture qui n'obéit plus ne
  reçoit plus aucun ordre ; le journal du test le dit.
- **Choix de la caméra et de la monture dans « Ma soirée »** : plus aucune lecture des
  coulisses de N.I.N.A. (avant : un champ privé lu par réflexion, qu'une mise à jour de
  N.I.N.A. pouvait casser). Seule l'API publique sert : `Rescan()` pour la liste, le profil
  pour l'appareil choisi, `Connect()`. Les noms lisibles viennent du profil, des appareils
  déjà vus connectés (fichier `%LOCALAPPDATA%\NINA\ModeDebutant.appareils`) et du registre
  ASCOM (lecture seule). Le choix est maintenant retenu dans le profil dès le clic.
- **Description** : elle ne dit plus que le suivi est remis d'office.
- **Nouveau nom : « Beginner Mode »** dans le catalogue (le plugin est maintenant proposé à
  tous). Même plugin, même identifiant : N.I.N.A. le met à jour sans rien perdre. En français,
  l'interface dit toujours « Mode Débutant ».
- **Logo** : nouveau logo (lunette sur monture équatoriale dans un anneau en 6 étapes).

---

## Version 0.9.2 (sécurité du pilotage de la monture, décembre 2026)

Deux corrections demandées à la relecture du plugin par le mainteneur de N.I.N.A. :

- **Suivi après l'alignement polaire** : le plugin ne remet plus lui-même le suivi sidéral
  (avant : toutes les 2 s pendant 60 s, ce qui annulait aussi un arrêt du suivi voulu). Il
  **prévient** que le suivi est coupé ; on le remet avec le bouton « ▶ Remettre le suivi »
  (bandeau du panneau, et carte « Tout est prêt ? » de « Ma soirée »), et le centrage comme le
  début de la séquence le remettent de toute façon. L'avertissement s'efface dès que le suivi
  est revenu.
- **Test de charge de la monture** : l'ordre d'arrêt est toujours envoyé aux **deux** axes, même
  si le premier le refuse ; et le test **s'interrompt aussitôt**, avec un message clair, si un
  arrêt est refusé ou si la monture bouge encore après l'arrêt (plus aucun nouveau mouvement).
- Le test ne donne un ordre d'arrêt que s'il a lui-même mis les axes en marche (interrompu
  pendant la mesure au repos, il ne touche à rien).
- **Tests automatiques** (`Tests/`, fausse monture, 14 tests) : `dotnet test Tests` — ils
  n'installent jamais le plugin dans N.I.N.A.
- **Essayé avec les simulateurs** (caméra N.I.N.A., monture ASCOM .NET) le 9 décembre 2026 :
  test normal complet, annulation de TPPA puis suivi laissé coupé, bouton de remise du suivi
  dans le panneau et dans « Ma soirée ».

---

## Version 0.9.1 (raccourci du bureau « Ma soirée » en plein écran, décembre 2026)

Demande : un raccourci sur le bureau qui ouvre l'addon en plein écran d'un double-clic.
**Essayé sur le PC de Tom** (N.I.N.A. fermé, puis déjà ouvert avec la fenêtre cachée).

- Un raccourci ne peut pas appuyer sur un bouton d'un programme. Il parle donc au plugin de
  deux façons (`SoireeLien`, « Le raccourci du bureau ») : une **variable d'environnement**
  `MODEDEBUTANT_SOIREE=plein` glissée à N.I.N.A. quand c'est lui qui le démarre, et un
  **événement nommé** Windows `ModeDebutant.MaSoiree` (une sonnette) que le plugin écoute par
  `ThreadPool.RegisterWaitForSingleObject` quand N.I.N.A. tourne déjà.
- Le raccourci lance un PowerShell caché d'une ligne : la sonnette existe → il la tire ; sinon
  il pose la variable et démarre `NINA.exe`. Pas d'argument de ligne de commande : N.I.N.A.
  analyse les siens, un argument inconnu aurait été un risque.
- `SoireeFenetre.Montrer(insister, pleinEcran)` agrandit la fenêtre AVANT de l'afficher. La
  place retenue n'est pas touchée (`RetenirPlace` ne retient que l'état normal).
- **Piège du premier plan** : réveillé par la sonnette, N.I.N.A. est derrière et Windows lui
  refuse `Activate()` (la barre des tâches clignote). `PasserDevant` passe la fenêtre un instant
  « toujours au-dessus » (`SetWindowPos`, -1 puis -2), sans casser la liaison `Topmost`.
- Le raccourci ouvre la fenêtre même si « Ouvrir au démarrage de N.I.N.A. » est décoché.


## Limites connues / risques assumés
- Si TPPA change les noms de ses topics ou de ses propriétés de message dans une future version,
  le panneau ne recevra plus rien (le chien de garde le signalera). Contrat considéré stable.
- Les textes de statut relayés de TPPA (Capture, Solving…) restent en anglais.
- Le comptage d'étoiles s'exécute sur toute image préparée pendant les phases actives, y compris
  une éventuelle capture manuelle simultanée (cas jugé marginal).
- `async void` ne subsiste que pour les handlers d'événements, chacun avec son try/catch ; les
  commandes passent par `CommandeSimple` / `CommandeAsync` (`Commandes.cs`). Exceptions avalées
  volontairement dans le comptage d'étoiles.
- La fin de TPPA est déduite de son silence (30 s après une mesure sous la tolérance) : une
  résolution astrométrique exceptionnellement lente peut l'annoncer un peu tôt — l'annonce
  disparaît dès qu'un nouveau message arrive.
- Le bouton GO **remplace** la séquence chargée dans l'onglet séquenceur avancé (comportement
  assumé de `SetAdvancedSequence` ; une séquence en cours d'exécution bloque le démarrage, mais
  une séquence simplement chargée est écrasée sans confirmation).
- L'estimation de durée AVANT la série utilise une marge fixe par photo (téléchargement,
  dithering) ; pendant la série, le temps restant suit la cadence réellement mesurée.
- Si la validation N.I.N.A. de la séquence trouve des problèmes au démarrage, ses messages
  apparaissent dans l'interface N.I.N.A. en anglais (dialogues natifs).
