# Manifeste pour le dépôt des plugins de N.I.N.A.

- `manifest.json` : la fiche de la dernière version publiée pour N.I.N.A. 3.2 (0.9.3, Release GitHub
  `v0.9.3`). L'empreinte SHA256 est celle de la DLL jointe à cette Release : ne pas la recompiler, ne
  jamais remplacer la DLL d'une Release déjà publiée — une correction = une nouvelle version.
- `Faire-manifeste.ps1` : fabrique la fiche d'une DLL, pour N.I.N.A. 3.2 ou 3.3. Il ne publie rien.
- `PASSER-EN-3.3.md` : tout pour l'édition N.I.N.A. 3.3 (compiler, essayer, numéroter, publier).

## Historique au dépôt officiel

- https://github.com/isbeorn/nina.plugin.manifests/pull/832 (0.9.2, « Mode Debutant ») : fusionnée le
  2026-12-17. Le mainteneur avait demandé deux changements sur le pilotage de la monture (plus de
  remise automatique du suivi après TPPA ; test de la monture qui arrête les deux axes séparément et
  s'interrompt au premier arrêt refusé ou mouvement qui continue), avec des tests automatiques.
- https://github.com/isbeorn/nina.plugin.manifests/pull/861 (0.9.3, renommé « Beginner Mode ») :
  ouverte, pas encore fusionnée au 2026-12-22.

## Pour une version suivante

1. Publier la Release, puis télécharger sa DLL.
2. `.\Faire-manifeste.ps1 -Dll <cette DLL>` : la fiche arrive dans `bin\manifestes`.
3. La valider dans leur dépôt (`npm install` puis `node gather.js`), ouvrir une demande de fusion.
4. Une fois fusionnée, la recopier sur `manifest.json`.
