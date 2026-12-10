# Manifeste pour le dépôt des plugins de N.I.N.A.

`manifest.json` décrit la version 0.9.2 telle qu'elle est publiée dans la Release GitHub
`v0.9.2` (l'empreinte SHA256 est celle de la DLL jointe à cette Release : ne pas la recompiler,
ne jamais remplacer la DLL d'une Release déjà publiée — une correction = une nouvelle version).

Il est proposé au dépôt officiel : https://github.com/isbeorn/nina.plugin.manifests/pull/832
(branche `mode-debutant-0.9.1` du fork `TSpwn/nina.plugin.manifests`, fichier
`manifests/m/Mode Debutant/3.0.0/manifest.0.9.2.0.json`).

- 2026-12-09 : première relecture du mainteneur. Deux changements demandés sur le pilotage de la
  monture (plus de remise automatique du suivi après TPPA ; test de la monture qui arrête les
  deux axes séparément et s'interrompt au premier arrêt refusé ou mouvement qui continue), avec
  des tests automatiques. Faits dans la 0.9.2 (dossier `Tests/`).

Pour une version suivante : publier la Release, calculer l'empreinte de la DLL téléchargée
(`sha256sum`), mettre à jour `Version`, `Installer.URL` et `Installer.Checksum`, valider dans
leur dépôt (`npm install` puis `node gather.js`), puis ouvrir une demande de fusion.
