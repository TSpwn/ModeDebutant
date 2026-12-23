# Passer à N.I.N.A. 3.3

Le même code donne deux éditions du plugin. Rien n'a été publié ni installé pour la 3.3.

| | N.I.N.A. 3.2 | N.I.N.A. 3.3 |
|---|---|---|
| Se compile avec | SDK .NET 8 (rien à préciser) | SDK .NET 10 et `-p:Nina33=true` |
| Paquet NINA.Plugin | 3.2.0.9001 | 3.3.0.1074-nightly (téléchargé tout seul) |
| DLL | `bin\Release\net8.0-windows\` | `bin\nina33\Release\net10.0-windows\` |
| Numéro du plugin | 0.9.N | 0.10.N (même N = même contenu) |
| N.I.N.A. minimum | 3.2.0.9001 | 3.3.0.1074 |
| S'installe à la compilation | oui, sauf `-p:DeployToNina=false` | non, sauf `-p:DeployToNina=true` |

**À savoir avant tout :**

- **La DLL 3.2 ne fonctionne pas dans N.I.N.A. 3.3** : elle se charge, puis GO, les darks et le
  centrage échouent (essayé avec les bibliothèques de la 3.3). La DLL 3.3 ne s'ouvre pas dans la 3.2.
- **Les deux N.I.N.A. lisent le même dossier de plugins**, `%LOCALAPPDATA%\NINA\Plugins\3.0.0`, et
  les mêmes profils (`%LOCALAPPDATA%\NINA\Profiles`). « 3.0.0 » est la version du système de plugins,
  pas celle de N.I.N.A. Il n'existe donc pas de dossier « 3.3 ».
- **N.I.N.A. propose la plus haute version de plugin compatible.** L'édition 3.3 doit toujours avoir
  un numéro au-dessus de l'édition 3.2. Ne jamais publier une édition 3.2 numérotée 0.10 ou plus.

## 1. Compiler et tester

Depuis le dossier du projet. `dotnet` est celui du SDK .NET 10 (10.0.405 essayé ; il peut rester dans
un dossier à part, appelé par son chemin complet).

```
dotnet build -c Release -p:Nina33=true -p:DeployToNina=false
dotnet test Tests -c Release -p:Nina33=true
```

Et l'édition 3.2, avec le SDK .NET 8 seul :

```
dotnet build -c Release -p:DeployToNina=false
dotnet test Tests -c Release
```

Les tests d'instructions utilisent les calculs de ciel du N.I.N.A. installé sur le PC ; sans lui, ils
sont signalés « ignorés ». Avec le SDK 8 seul, `-p:Nina33=true` s'arrête sur l'erreur NETSDK1045
(« ne prend pas en charge le ciblage .NET 10.0 ») : c'est normal.

Pour viser une nightly plus récente : changer `VersionNinaPlugin` dans `Directory.Build.props`, puis
`MinimumApplicationVersion` dans `Properties/AssemblyInfo.cs` (partie `#if NINA33`), et relancer les tests.

## 2. L'essayer dans N.I.N.A. 3.3

1. Fermer N.I.N.A. **Copier tout `%LOCALAPPDATA%\NINA` ailleurs** (profils et plugins) : c'est le
   chemin du retour.
2. Installer N.I.N.A. 3.3 (nightly).
3. Installer le plugin : `dotnet build -c Release -p:Nina33=true -p:DeployToNina=true`
4. Vérifier de jour, avec le simulateur ou le matériel, dans cet ordre :
   - les panneaux « Mode Débutant » et la fenêtre « Ma soirée » s'ouvrent, en français et en anglais ;
   - monture parquée, déparcage par le plugin : **le suivi est bien en marche ensuite** (la 3.3 le
     coupe après chaque déparcage) ;
   - hauteur minimale réglée à autre chose que 30° : la même valeur apparaît dans le séquenceur avancé ;
   - GO sur 3 poses courtes, puis « + photos » et « dernière photo » pendant la série ;
   - darks automatiques : même gain et même offset que les photos ;
   - pointage et centrage, puis le bouton Annuler ;
   - alignement polaire, avec une version de Three Point Polar Alignment faite pour la 3.3.
5. Revenir à la 3.2 : fermer, réinstaller N.I.N.A. 3.2, remettre la copie de `%LOCALAPPDATA%\NINA`.

## 3. Publier (quand les essais sont bons)

1. **D'abord une édition 3.2 à jour** (0.9.N) : elle contient le message « cette édition du plugin
   n'est pas faite pour votre version de N.I.N.A. » que verront ceux qui passent en 3.3 sans mettre
   le plugin à jour.
2. Augmenter N dans les deux parties de `Properties/AssemblyInfo.cs`, compiler, tester.
3. Créer **une Release GitHub par édition** : `v0.9.N` avec la DLL 3.2, `v0.10.N` avec la DLL 3.3
   (même nom de fichier, `ModeDebutant.dll`). Ne plus recompiler ensuite : l'empreinte changerait.
4. Fabriquer les fiches, à partir des DLL retéléchargées depuis les Releases (PowerShell, depuis ce dossier) :

   ```
   .\Faire-manifeste.ps1 -Dll <DLL 3.2>
   .\Faire-manifeste.ps1 -Dll <DLL 3.3> -Beta
   ```

   Si Windows refuse les scripts : `powershell -ExecutionPolicy Bypass -File .\Faire-manifeste.ps1 …`.
   Elles arrivent dans `bin\manifestes`. `-Beta` range l'édition dans le canal bêta de N.I.N.A. : à
   garder tant que la 3.3 est une nightly.
5. Les déposer dans le fork de https://github.com/isbeorn/nina.plugin.manifests, côte à côte :
   `manifests/b/Beginner Mode/3.0.0/manifest.0.9.N.0.json` et `manifest.0.10.N.0.json`. ninaAPI et
   Ground Station font exactement ainsi : deux fiches dans le même dossier, le numéro le plus haut pour
   la 3.3, avec `"Channel": "Beta"`. Le nom du dossier ne compte pas ; seule compte la version minimale.
6. Valider (`npm install` puis `node gather.js`), puis ouvrir la demande de fusion. Le dépôt exige de
   **déclarer l'aide de l'IA** et d'avoir soi-même relu, compris et testé le code.

## 4. Quand la 3.3 sortira pour de bon

- `Directory.Build.props` : mettre le paquet définitif à la place de la nightly.
- `Properties/AssemblyInfo.cs` : version minimale = la 3.3 définitive.
- Nouvelle fiche **sans** `-Beta`, avec un N plus grand.
- Le jour où la 3.2 n'est plus soutenue : supprimer les parties `#if NINA33 … #else … #endif`
  (seulement `FabriqueInstructions.cs`, `AssemblyInfo.cs` et `Tests/InstructionsNinaTests.cs`).

## 5. Ce qui a changé dans N.I.N.A. pour ce plugin

Comparaison de la source 3.2.0.9001 et de la 3.3.0.1074
([commit d85f0ca](https://github.com/isbeorn/nina/tree/d85f0ca44f0d2305756649b298400eda4b152fe7)).

| API | État en 3.3 | Réponse du plugin | Preuve |
|---|---|---|---|
| `SmartExposure`, `MeridianFlipTrigger`, `CenterAfterDriftTrigger` | un service de plus : moniteur de sécurité | `FabriqueInstructions` | [1][s1] [2][s2] [3][s3] |
| `DeepSkyObjectContainer` | un service de plus : « symbol broker » | `FabriqueInstructions` | [l.73-81][s4] |
| `AltitudeCondition.Data.Offset` | remplacé sans prévenir par 30° | `ArretSousHauteur` écrit au bon endroit | [l.96][s5] |
| Gain et offset -1 (« réglage caméra ») | relus sur l'instruction, ils ont changé de valeur | notés depuis le réglage, pas relus | [l.88-97][s6] |
| Dithering toutes les N photos | 32 au plus | borné par `FrequenceDithering` | [l.78][s7] |
| Durée de pose | 3600 s au plus | rien : à éviter en 3.3 | [l.84][s6] |
| Déparcage | coupe le suivi | `SuiviMonture.Remettre` | [l.257-258][s8] |
| Moniteur de sécurité « dangereux » | plus de dithering, de recentrage ni de retournement | voulu par N.I.N.A., rien à faire | [l.96][s7] |
| Nombre de photos changé en route | respecté | rien, un test le garde | [l.587][s9] |
| `AstroUtil` : Lune et Soleil sans altitude | marqués « à remplacer », fonctionnent | rien pour l'instant | [l.340][s10] |
| HFR | nouvelle méthode de mesure, valeurs différentes | rien : le plugin compare à la séance, jamais à un chiffre fixe | |
| Médiateurs, `SetTracking`, `UnparkScope`, `ParkScope`, `WarmCamera`, `CoolCamera`, `LoopCondition`, `TakeExposure`, `SwitchFilter`, `Center`, options et panneaux de plugin | identiques, ou ajouts sans effet | rien | compilation et tests |

[s1]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/SequenceItem/Imaging/SmartExposure.cs#L60
[s2]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Trigger/MeridianFlip/MeridianFlipTrigger.cs#L64
[s3]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Trigger/Platesolving/CenterAfterDriftTrigger.cs#L75
[s4]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Container/DeepSkyObjectContainer.cs#L73
[s5]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Conditions/AltitudeCondition.cs#L96
[s6]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/SequenceItem/Imaging/TakeExposure.cs#L84
[s7]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Trigger/Guider/DitherAfterExposures.cs#L78
[s8]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.WPF.Base/ViewModel/Equipment/Telescope/TelescopeVM.cs#L257
[s9]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Sequencer/Logic/Expression.cs#L587
[s10]: https://github.com/isbeorn/nina/blob/d85f0ca44f0d2305756649b298400eda4b152fe7/NINA.Astrometry/AstroUtil.cs#L340
