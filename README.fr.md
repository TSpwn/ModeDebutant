<p align="center"><img src="Images/banniere.png" alt="Mode Débutant"></p>

<p align="center"><b>L'astrophoto sans jargon, dans <a href="https://nighttime-imaging.eu/">N.I.N.A.</a></b><br>
Une fenêtre, six étapes, un seul gros bouton à la fois : de la caméra qu'on branche jusqu'à la photo finie.</p>

<p align="center">
<a href="https://github.com/TSpwn/ModeDebutant/releases/latest"><img src="https://img.shields.io/github/v/release/TSpwn/ModeDebutant?label=version&color=f2b84b" alt="Version"></a>
<img src="https://img.shields.io/badge/N.I.N.A.-3.2-2b4a9b" alt="N.I.N.A. 3.2">
<img src="https://img.shields.io/badge/langue-Fran%C3%A7ais%20%7C%20English-2b4a9b" alt="Français et anglais">
<a href="LICENSE"><img src="https://img.shields.io/badge/licence-MPL--2.0-2b4a9b" alt="Licence MPL-2.0"></a>
</p>

<p align="center">
<a href="https://github.com/TSpwn/ModeDebutant/releases/latest"><b>⬇ Télécharger</b></a> ·
<a href="GUIDE-PREMIERE-NUIT.md"><b>Guide de la première nuit</b></a> ·
<a href="GUIDE.fr.md"><b>Guide complet</b></a> ·
<a href="README.md"><b>🇬🇧 English</b></a>
</p>

<p align="center"><a href="https://github.com/TSpwn/ModeDebutant/releases/download/v0.9.9/video-mode-debutant-fr.mp4"><img src="Images/video-fr.gif" alt="Voir la vidéo de 30 secondes" width="800"></a></p>

<p align="center">▶ <a href="https://github.com/TSpwn/ModeDebutant/releases/download/v0.9.9/video-mode-debutant-fr.mp4">Voir la vidéo de 30 secondes</a><br><sub>Tous les écrans de cette page montrent des données simulées, sur un matériel de démonstration.</sub></p>

*Dans N.I.N.A., le plugin s'appelle « Beginner Mode ». Il démarre en anglais : pour le français, icône des réglages en haut à droite de la fenêtre, puis **Français**.*

## Toute la nuit, étape par étape

| 1 · Connecter | 2 · Netteté | 3 · Alignement |
|---|---|---|
| ![Connecter](Images/ecrans/connexion-fr.png) | ![Netteté](Images/ecrans/nettete-fr.png) | ![Alignement](Images/ecrans/alignement-fr.png) |
| La caméra et la monture, en un bouton. | Tournez la bague jusqu'à ce que le grand chiffre ne baisse plus. | Deux vis, deux flèches, un chiffre à faire descendre. |
| **4 · Cible** | **5 · Photos** | **6 · Ranger** |
| ![Cible](Images/ecrans/cible-fr.png) | ![Photos](Images/ecrans/serie-fr.png) | ![Ranger](Images/ecrans/fin-fr.png) |
| Tapez « M31 », ou demandez ce qui est beau ce soir. | Combien, combien de temps, c'est parti. Chaque photo est vérifiée. | Votre photo, le bilan de la nuit, parquer et déconnecter. |

## Ce qui va vous plaire

- 🌙 **Fait pour le noir.** La vision de nuit passe tout l'écran en rouge sombre, et *Atlas noir* garde des blancs doux.
- 🖼 **Une photo à la fin, pas un dossier de fichiers.** *Obtenir ma photo* réunit la nuit avec [Siril](https://siril.org) (gratuit), qui travaille caché. Caméras couleur.
- 📱 **Restez au chaud.** Une alerte sur le téléphone quand la série démarre, se termine ou a un problème.
- ☁️ **Il surveille le ciel.** Prévision des nuages, et pause possible quand les étoiles disparaissent.
- 🏠 **Pensé aussi pour les balcons.** Décrivez le morceau de ciel que vous voyez : il ne propose que des cibles qui y passent.
- 🎓 **On apprend en faisant.** Il fabrique une vraie séquence N.I.N.A., que vous pouvez ouvrir et lire.

| Vision de nuit | Quatre ambiances |
|---|---|
| ![Vision de nuit](Images/ecrans/nuit-fr.png) | ![Réglages et ambiances](Images/ecrans/couleurs-fr.png) |

## Installer

**La toute dernière version, à la main (2 minutes)**
1. Téléchargez `ModeDebutant.dll` depuis la **[dernière version](https://github.com/TSpwn/ModeDebutant/releases/latest)**.
2. Collez `%LOCALAPPDATA%\NINA\Plugins\3.0.0\` dans la barre d'adresse de l'explorateur Windows,
   créez-y un dossier nommé `Beginner Mode`, et copiez le fichier dedans. Si une ancienne
   `ModeDebutant.dll` se trouve dans un autre dossier à côté, retirez-la.
3. Redémarrez N.I.N.A. : la fenêtre « Ma soirée » s'ouvre toute seule.

**Depuis N.I.N.A.** : **Plugins** > **Disponibles** > « Beginner Mode » (ou « Mode Debutant », son
ancien nom). Plus simple, mais le catalogue peut avoir quelques versions de retard.

**Il vous faut**
- **N.I.N.A. 3.2** sous Windows. La version de test 3.3 (nightly) n'est pas encore prise en charge.
- Pour l'alignement polaire : le plugin **Three Point Polar Alignment** et un logiciel de reconnaissance du ciel réglé dans N.I.N.A. (ASTAP est gratuit).
- *Facultatif* : Siril 1.4 ou plus récent pour *Obtenir ma photo*, l'application gratuite ntfy pour les alertes.

> **Windows bloque le fichier ?** Le plugin n'est pas encore signé : le contrôle intelligent des
> applications peut le refuser. Détails dans le [dépannage](GUIDE.fr.md#-dépannage-express).

## Quelque chose à signaler ?

Plus de 400 tests automatiques passent sur chaque version. Si quelque chose ne va pas avec votre matériel,
ou si vous avez une idée : **[dites-le-moi ici](https://github.com/TSpwn/ModeDebutant/issues/new/choose)**.

> **Première nuit ?** Restez près de la monture, comme avec toute nouvelle installation.

> **Vous avez un observatoire ?** Le plugin est fait pour une soirée à côté du télescope. L'édition pour N.I.N.A. 3.2 ne
> réagit **pas** aux capteurs de sécurité (pluie, vent) et ne vérifie **pas** que la coupole est ouverte. Ne l'utilisez pas sans surveillance.

## Vie privée

Pas de compte, pas de pistage. Le plugin ne va sur Internet que pour : la météo (Open-Meteo), le nom de votre
ville (BigDataCloud), « Me localiser » si vous appuyez dessus (ipapi.co), et les alertes si vous les activez (ntfy.sh).

## Pour aller plus loin

[Première nuit](GUIDE-PREMIERE-NUIT.md) · [Guide complet](GUIDE.fr.md) · [Nouveautés](https://github.com/TSpwn/ModeDebutant/releases) · [Développeurs](DEVELOPPEURS.md) · [Contribuer](CONTRIBUTING.md) · [Siril OSC Studio](https://github.com/TSpwn/siril-osc-studio)

<sub>Fait par Tom S, astrophotographe amateur, avec l'aide de Claude (Anthropic). Licence : [MPL-2.0](LICENSE). Sans lien officiel avec N.I.N.A. ni Siril.</sub>
