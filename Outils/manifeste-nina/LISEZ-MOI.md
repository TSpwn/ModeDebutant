# Manifeste pour le dépôt des plugins de N.I.N.A.

`manifest.json` décrit la version 0.9.1 telle qu'elle est publiée dans la Release GitHub
`v0.9.1` (l'empreinte SHA256 est celle de la DLL jointe à cette Release : ne pas la recompiler).

Il n'est PAS encore proposé. Pour le faire, quand le plugin aura été validé sur le ciel :

1. Lire les conditions : https://github.com/isbeorn/nina.plugin.manifests (code ouvert, auteur
   responsable qui a relu et testé le code, usage de l'IA déclaré).
2. Dupliquer (« fork ») ce dépôt, y copier `manifest.json` dans
   `manifests/m/Mode Debutant/3.0.0/0.9.1/manifest.json` (vérifier la forme exacte des dossiers
   sur les plugins déjà présents).
3. Le valider : `npm install` puis `node gather.js` dans leur dépôt.
4. Ouvrir la demande de fusion et répondre aux remarques.

Les champs n'ont pas été validés contre leur schéma (`manifest.schema.json`).
