# Manifeste pour le dépôt des plugins de N.I.N.A.

- `manifest.json` : la fiche de la dernière version publiée pour N.I.N.A. 3.2 (0.9.11, Release GitHub
  `v0.9.11`). L'empreinte SHA256 est celle de la DLL jointe à cette Release : ne pas la recompiler, ne
  jamais remplacer la DLL d'une Release déjà publiée — une correction = une nouvelle version.
- `Faire-manifeste.ps1` : fabrique la fiche d'une DLL, pour N.I.N.A. 3.2 ou 3.3. Il ne publie rien.
- `PASSER-EN-3.3.md` : tout pour l'édition N.I.N.A. 3.3 (compiler, essayer, numéroter, publier).

## Historique au dépôt officiel

- https://github.com/isbeorn/nina.plugin.manifests/pull/832 (0.9.2, « Mode Debutant ») : fusionnée le
  2026-12-17. Le mainteneur avait demandé deux changements sur le pilotage de la monture (plus de
  remise automatique du suivi après TPPA ; test de la monture qui arrête les deux axes séparément et
  s'interrompt au premier arrêt refusé ou mouvement qui continue), avec des tests automatiques.
- https://github.com/isbeorn/nina.plugin.manifests/pull/861 (renommé « Beginner Mode ») :
  0.9.3, puis 0.9.9, puis 0.9.10 le 2026-12-23 (fin de nuit plus sûre, demandée par le mainteneur), fusionnée le jour même.
- https://github.com/isbeorn/nina.plugin.manifests/pull/867 : 0.9.11 (correctif de bugs), ouverte le 2026-12-24.

## Pour une version suivante

1. Pousser l'étiquette (`v0.9.N`) : GitHub teste, compile et prépare un brouillon de Release. Le relire, le publier,
   puis télécharger sa DLL. (Changer une description ? Le faire dans `manifest.json` ET `Properties/AssemblyInfo.cs`.)
2. `.\Faire-manifeste.ps1 -Dll <cette DLL>` : la fiche arrive dans `bin\manifestes`.
3. La valider dans leur dépôt (`npm install` puis `node gather.js`), ouvrir une demande de fusion.
4. Tant que la demande est ouverte, la mettre à jour au lieu d'en ouvrir une autre. Recopier la fiche sur `manifest.json`.
