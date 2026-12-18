# Mode Débutant (Beginner Mode) — plugin N.I.N.A.

![Beginner Mode](Images/banniere.png)

*Dans le catalogue de N.I.N.A., le plugin s'appelle « Beginner Mode » depuis la 0.9.3 ; l'interface en français garde « Mode Débutant ».*

> 🇬🇧 [English version](README.md)

**L'astrophoto sans jargon.** Plugin pour [N.I.N.A.](https://nighttime-imaging.eu/) (Nighttime
Imaging 'N' Astronomy) qui ajoute deux panneaux « débutant », 100 % en français, par-dessus les
fonctions existantes :

- 🎯 **Alignement polaire simplifié** — quelle vis tourner, dans quel sens, en grosses flèches,
  jusqu'au « ✓ Objectif atteint » (s'appuie sur le plugin TPPA).
- 📷 **Séquenceur simplifié** — tapez « M31 », pointez, choisissez 3 chiffres, appuyez sur GO.
  Suggestions de cibles pour ce soir, météo de la nuit, alertes sur votre téléphone, darks
  automatiques et bilan de nuit inclus.
- 🌙 **Ma soirée** — une fenêtre à part, très visuelle, qui montre les six étapes de la nuit,
  celle où vous en êtes, quoi faire ensuite — et d'où tout se lance, sans retourner dans
  N.I.N.A. Faite pour retrouver ses repères après des mois sans astro.

Écrit par Tom S (astrophotographe amateur), avec l'assistance de Claude (Anthropic).
Licence : MPL-2.0.

---

## 📦 Installation

1. Téléchargez `ModeDebutant.dll` depuis la page **[Releases](../../releases)**.
2. Créez le dossier `%LOCALAPPDATA%\NINA\Plugins\3.0.0\ModeDebutant\` et copiez-y la DLL.
   (Collez ce chemin tel quel dans la barre de l'explorateur Windows, il s'ouvrira tout seul.)
3. Redémarrez N.I.N.A. → onglet **Imagerie** → les deux panneaux sont dans la barre d'outils en
   haut à droite (icône cible et icône appareil photo).

**Prérequis** :
- N.I.N.A. **3.2** (.NET 8), Windows.
- Pour l'alignement polaire : le plugin **Three Point Polar Alignment (TPPA)** installé
  (onglet Plugins de N.I.N.A.) et un système de plate-solving qui marche (ASTAP).
- Le séquenceur, lui, fonctionne sans TPPA.

Vous préférez compiler ? `dotnet build -c Release` (SDK .NET 8, N.I.N.A. fermé) — la DLL se
copie automatiquement au bon endroit.

---

## 🌙 Guide : la fenêtre « Ma soirée »

Une fenêtre indépendante (elle a sa case dans la barre des tâches, se déplace sur un second
écran) qui s'ouvre au démarrage de N.I.N.A. — ou par le bouton « ⭐ Ouvrir Ma soirée » en haut
des deux panneaux. Depuis la 0.8.0, **toute la soirée se fait d'ici** : ses boutons appuient
sur ceux des deux panneaux. Depuis la 0.9.0 on y choisit aussi sa caméra et sa monture, on y
change les réglages courants et on y range le matériel : l'onglet Équipement et les panneaux
ne servent plus que pour le reste (focuseur, refroidissement, filtre, alerte téléphone…).

**Français / anglais (0.9.1)** : bouton « English / Français » en bas de la fenêtre, puis
redémarrer N.I.N.A. Chaque texte passe par `Langue.T("…")` (`{md:Tr '…'}` dans les écrans) ;
le dictionnaire est dans `Anglais.cs`. Un texte absent du dictionnaire reste en français.

**Raccourci du bureau (0.9.1)** : `Outils/Raccourci-Ma-soiree.ps1` (clic droit > « Exécuter avec
PowerShell », une seule fois) pose sur le bureau « Ma soirée (N.I.N.A.) ». Un double-clic démarre
N.I.N.A. avec la fenêtre **en plein écran** ; si N.I.N.A. tourne déjà, la fenêtre revient
simplement devant, en plein écran, sans lancer un deuxième N.I.N.A.

- **À gauche, les six étapes** : brancher et connecter → mise au point → alignement polaire →
  choix de la cible → série de photos → darks et rangement. Une coche verte quand c'est fait
  (détecté tout seul : matériel connecté, mise au point faite ce soir, alignement réussi, cible
  choisie…), un rond qui « respire » sur l'étape du moment. Un clic sur une étape l'affiche.
- **Au centre, l'étape en grand** : ce qu'il faut faire, pourquoi, et les boutons qui le font,
  sur place :
  1. *Connecter* la caméra et la monture affichées (un message dit laquelle n'a pas répondu) ;
     « Changer de caméra » / « Changer de monture » ouvre la liste des appareils que N.I.N.A.
     a trouvés — un clic choisit, l'ancien est déconnecté d'abord s'il le faut ;
  2. *Mise au point* : durée des photos de réglage, puis la netteté en direct, la tendance et
     la photo ;
  3. *Alignement* : démarrer, puis l'erreur et les vis à tourner, la photo de TPPA, terminer ;
     options repliées : monture GoTo, démarrer sur place, précision visée (boutons − / +) ;
  4. *Cible* : chercher par nom ou demander les meilleures cibles de ce soir, choisir dans la
     liste, pointer (et annuler), ou continuer sans pointer ; replié : « Ma fenêtre de ciel »
     (les quatre chiffres du morceau de ciel visible de chez vous) ;
  5. *Série* : nombre de photos, temps de pose, durée estimée, avertissements à confirmer,
     lancer, arrêter ; pendant la série, anneau de progression, temps restant, dernière photo ;
     replié : gain, darks et leur nombre, dithering, centrage précis, parquer à la fin ;
  6. *Darks* : les lancer une fois le télescope couvert (ou terminer sans), puis le bilan ;
     *Ranger* : un bouton parque la monture puis déconnecte la caméra et la monture.

  Les étapes 2 à 4 peuvent être passées (« les étoiles sont déjà nettes », « la monture n'a
  pas bougé »…). Sous les boutons, un petit lien mène au panneau complet de N.I.N.A. pour le
  reste (refroidissement, filtre, alerte sur le téléphone, autres appareils).
- **Elle reste devant** : quand N.I.N.A. ouvre une de ses boîtes (« Slew and center » pendant un
  pointage) et repasse devant, la fenêtre reprend sa place toute seule — sauf si c'est vous
  qui êtes allé voir N.I.N.A., ou si N.I.N.A. attend une réponse de votre part.
- **À droite** : la frise de la nuit (jour, crépuscules, nuit noire, nuages prévus, curseur
  « maintenant »), la Lune avec sa vraie phase, la météo, et ce qui reste à régler sur le
  matériel.
- **La pastille** : quand la fenêtre est fermée, réduite ou passée derrière N.I.N.A., un petit
  rappel (« Étape 3 sur 6 », « Photo 12 sur 60 »…) reste posé dans le coin de N.I.N.A. Un clic
  ramène la fenêtre ; on peut le déplacer ou le renvoyer avec sa croix.
- **En bas** : trois interrupteurs — animations (ciel étoilé, étoiles filantes), toujours
  au-dessus, ouverture au démarrage. Fermer la fenêtre ne ferme pas N.I.N.A.

La fenêtre ne contient aucune mécanique d'astronomie : chaque bouton exécute la commande du
panneau correspondant, avec tous ses garde-fous (les refus et avertissements des panneaux
s'affichent en orange au-dessus des boutons).

---

## 🎯 Guide : Alignement polaire simplifié

Le panneau traduit les mesures de TPPA en gestes physiques, et rassemble tous les réglages de
début de soirée.

**🔭 La monture en direct** (bandeau tout en haut, dans toutes les phases) — sa position
(azimut/hauteur) relue chaque seconde et son activité : « 🟢 EN MOUVEMENT — laissez-la finir »,
« ✓ immobile, suivi actif », « ■ suivi coupé », « ⏸ PARQUÉE ». Répond au doute classique
« est-ce que ça bouge ou c'est planté ? », y compris après un Stop. Le mouvement est détecté par
le pilote **et** par le changement réel de position (certains pilotes déclarent mal leur état).
Quand c'est à vous d'agir, le geste est sur la même ligne : bouton **Déparquer** si elle est
parquée, bouton **▶ Remettre le suivi** s'il est coupé (cachés pendant un alignement ou un test).

**📍 Votre position d'observation** (en haut de l'écran d'attente)
| Élément | À quoi ça sert |
|---|---|
| Ligne position | Latitude, longitude, altitude et hémisphère lus dans le profil N.I.N.A. — **tout l'alignement en dépend**, vérifiez que c'est chez vous |
| Ville affichée | Retrouvée par Internet, pour vérifier d'un coup d'œil (rien ne s'affiche sans Internet, ce n'est jamais bloquant) |
| ✏ Modifier à la main | Latitude/longitude en degrés décimaux (virgule acceptée) + altitude en mètres. Astuce : clic droit sur votre maison dans Google Maps pour lire les valeurs |
| 🌍 Me localiser par Internet | Règle tout automatiquement (précision « à la ville près », suffisant) ; l'altitude est déduite du relief |
| Alerte rouge (0°, 0°) | Position jamais réglée = consignes fausses. Réglez-la avant tout |

**🔭 Votre matériel** — focale, ouverture (tapez le rapport f/ de votre objectif, ex. « 2,8 »,
**ou** le diamètre en mm de votre tube, ex. « 72 ») et taille de pixel de la caméra. Le panneau
en déduit votre échantillonnage (″/pixel) et votre champ de vision — dont se servent le cadrage
et les suggestions de cibles du séquenceur. Alerte si la focale n'est pas renseignée. La carte
se met à jour toute seule quand la caméra se connecte ou que le profil change.

**🔍 La mise au point** (à faire **avant** d'aligner : TPPA a besoin d'étoiles nettes) — visez
une étoile brillante, lancez, et le panneau prend une photo toutes les quelques secondes en
affichant la netteté (HFR) **en chiffres géants** avec une flèche de tendance : « ↘ ça
s'améliore, continuez dans le même sens », « ↗ ça se dégrade, tournez dans l'autre sens »,
« → stable et proche de votre record : c'est très bon ». Sous le chiffre, les six dernières
mesures (« 2,81 → 2,60 → 2,41 ») montrent la tendance d'un coup d'œil ; en dessous de 5 %
d'écart entre deux photos, l'écran dit « stable » (c'est la turbulence, pas votre molette).
Les photos de réglage ne sont pas enregistrées. (Avec un masque de Bahtinov : servez-vous de la
vignette, et ignorez le chiffre HFR que les aigrettes faussent.)

**Options de démarrage**
| Option | Défaut | Explication |
|---|---|---|
| Ma monture bouge toute seule (GoTo) | ON | OFF = c'est vous qui tournez la monture à la main entre les photos |
| Démarrer sur place | OFF | ON = mesurer là où pointe le télescope ; OFF = TPPA va d'abord à son point de départ |
| Précision visée | 20′ | Sous ce seuil, l'alignement est déclaré terminé et s'arrête seul. Sous le curseur, le panneau dit ce que ce choix donne **en pixels de filé avec votre matériel et votre pose** (« 20′ = 0,7 pixel sur 60 s : invisible ✔ ») et, si c'est trop, la valeur à viser |
| Pose que vous ferez cette nuit | celle du séquenceur | Sert uniquement à ce calcul de filé. Tant que vous n'y touchez pas, c'est la pose réglée dans le Séquenceur simplifié |
| 🔧 Tous les réglages | vides | Pose, gain, offset, binning, filtre, rayon de recherche, rotation, vitesse, sens Est/Ouest — vide = réglage TPPA conservé |

**Pendant l'ajustement** : un gros cadran coloré (erreur totale), puis **le chiffre qui dit
quand s'arrêter** — le filé en pixels sur votre pose (« 0,7 pixel de filé sur une pose de 60 s —
sans conséquence, vous pouvez arrêter ») — et deux cartes de vis, toujours lisibles toutes les
deux, celle à corriger en premier entourée en jaune :
- « Vis du bas (gauche-droite) » = les molettes d'azimut de la base ;
- « Vis du haut (monter-descendre) » = la vis de latitude.

Tournez doucement, les chiffres se remettent à jour à chaque photo. Une ligne dit **si les
chiffres sont frais** (« Mesure reçue il y a 4 s », ou « ⏳ pas de nouvelle mesure depuis 35 s —
attendez avant de retoucher les vis »). Quand l'objectif est atteint et confirmé, elle annonce
que TPPA a terminé et le bouton devient « ✓ TERMINER — ALIGNEMENT RÉUSSI ». Vignette + comptage
d'étoiles + netteté (HFR) pour surveiller la qualité.

**Garde-fous** : caméra/monture connectées, focale et pixels renseignés, **monture déparquée
toute seule au démarrage**, pas de démarrage pendant un test de la monture. Chien de garde :
TPPA muet au départ, TPPA qui s'arrête en route (il ne prévient pas : c'est son silence qui est
détecté), astrométrie qui échoue en boucle — l'alerte s'affiche aussi pendant l'ajustement.
À la fin, TPPA coupe le suivi sidéral : le plugin vous **prévient** (il ne le remet plus d'office
depuis la 0.9.2) ; bouton **▶ Remettre le suivi**, sinon le centrage et le début de la séquence
le remettent.

---

## 📷 Guide : Séquenceur simplifié

L'écran de préparation suit l'ordre d'une soirée :

**🚦 Tout est prêt ?** (tableau de bord en tête, rafraîchi toutes les 2 secondes) — l'état en
direct de la caméra, de la monture (connectée ? parquée ?), du guidage (avec l'astuce « Direct
Guider » si le dithering est demandé sans guideur), de la position, du matériel/champ et de
l'espace disque. Un bandeau résume : « Tout est prêt », « Prêt avec remarques » ou « Pas encore
prêt — réglez les lignes rouges ».

**🧹 Nouvelle soirée** — remet à zéro les données de la dernière session (cible, verdicts,
bilan…) en conservant vos réglages. **📊 Revoir le bilan de la dernière série** juste en dessous.

**☁️ Météo de la nuit** (bandeau d'info) — couverture nuageuse heure par heure pour chez vous :
« Ciel dégagé de 22 h à 2 h, nuageux le reste de la nuit » + frise `21h★ 22h★ 23h☆ 0h☁`
(★ dégagé · ☆ voilé · ☁ nuageux · ☁☁ couvert). Rechargée toute seule toutes les 30 minutes,
bouton ⟳ pour forcer. (Sans Internet, le bandeau disparaît.)

**1 · La cible** *(facultatif : sans cible, on photographie là où pointe le télescope)*
| Élément | Explication |
|---|---|
| Champ + 🔍 Chercher | Tapez « M31 », « NGC 7000 », « Andromeda »… La liste montre magnitude et visibilité (✅ à 32° de haut / 🚫 sous l'horizon) |
| 🌌 Proposer des cibles pour ce soir | Les 5 meilleures cibles du moment **pour votre position et votre matériel** : assez brillantes et étendues pour débuter, hautes plusieurs heures, loin de la Lune si elle est brillante, et qui tiennent dans votre cadre. « 🌟 au mieux 62° vers 23h · 🖼 remplit superbement votre cadre » |
| Conseils de cadrage | Chaque objet (recherche comme suggestions) est comparé à **votre** champ : « 🖼 remplit superbement », « belle taille », « ⚠ déborde de votre cadre — visez le cœur », « ⚠ minuscule (timbre-poste) » |
| 🔭 Pointer le télescope | GoTo sur la cible choisie. La visibilité est recalculée **à l'instant du clic** (pas celle de la recherche, qui peut dater d'une heure), la monture est **déparquée toute seule**, et un bouton « ⏹ Annuler le pointage » arrête le télescope en route |
| 🏠 Ma fenêtre de ciel | Pour un balcon, une terrasse, une cour : décrivez le morceau de ciel que vous voyez (azimut du bord gauche et du bord droit, hauteur mini et maxi). Les suggestions ne proposent alors que ce qui **passe dans la fenêtre** cette nuit (« 🏠 dans votre fenêtre à partir de 22h10, jusqu'à 0h40 (2 h 30) »), la recherche l'indique pour chaque objet, et le pointage refuse une cible hors fenêtre |

**2 · La série de photos**
| Réglage | Défaut | Explication |
|---|---|---|
| Nombre de photos | 30 | Plus il y en a, plus l'image empilée sera propre |
| Temps de pose | 30 s | 30 s est un bon départ avec un suivi correct |
| Gain / ISO | vide | Vide = garder le réglage actuel de la caméra |
| Dithering | ON | Petit décalage entre les photos (meilleur empilement). Nécessite le guidage — **ignoré automatiquement sinon** |
| Retournement au méridien | ON | La monture se retourne toute seule si la cible passe plein sud (ignoré si monture non connectée) |
| Centrage précis au démarrage | ON | Avant la 1ʳᵉ photo : analyse d'image (plate-solving) et recalage de la monture jusqu'à ce que la cible soit **pile au centre** — rattrape un GoTo approximatif. Nécessite une cible choisie et la monture connectée |
| Darks à la fin | OFF | Voir plus bas |
| 🔧 Tous les réglages | — | Offset, binning, filtre (nom exact), dithering toutes les X photos, nombre de darks |

La **durée totale estimée** s'affiche en direct (« environ 1 h 05, fin vers 23 h 40 »).
La touche Entrée lance la recherche ; le bouton vert reste **fixé en bas du panneau**, toujours
visible quelle que soit la longueur de l'écran.

**📱 Alertes sur le téléphone** *(en option, à régler une seule fois)*
1. Installez l'application gratuite **ntfy** (Android/iPhone).
2. Dans l'app : « Ajouter un abonnement » → recopiez le nom de canal affiché dans le panneau
   (gardez-le secret, c'est votre « fréquence » personnelle).
3. Activez l'interrupteur, puis « 📨 Envoyer une notification d'essai ».

Vous recevrez : série lancée (avec accusé « 📱 alerte envoyée ✔ » dans le panneau), photo
douteuse (uniquement aux **changements**, pas de spam), retour à la normale, « couvrez le
télescope » pour les darks, bilan de fin. Série trop nuageuse, mise au point qui dérive :
vous le savez depuis le canapé.

**▶ LANCER LA SÉRIE** — le plugin fabrique une **vraie séquence dans le séquenceur avancé** de
N.I.N.A. et la lance (bouton « voir le détail » pour apprendre comment c'est construit).
Contrôles bloquants : caméra connectée, pas de séquence déjà en cours, pas de pointage en cours.
La monture parquée n'est plus un blocage : la séquence commence par la déparquer.
Puis les pièges de la nuit — la liste s'affiche au-dessus du bouton, qui devient « ▶ LANCER
QUAND MÊME » (un double-clic trop rapide ne passe pas outre, et la liste est redemandée si elle
change) : **météo** (≥ 70 % de nuages avant la fin), **aube** (le Soleil sera trop haut à
l'heure de fin), **cible qui se couche** (sous l'horizon ou sous 20° en fin de série),
**fenêtre de ciel** (la cible en sort avant la fin : « il y a le temps pour environ 34 photos ») et
**espace disque**. Si la cible vient d'être centrée (moins de 10 minutes, monture restée dessus),
le centrage de départ n'est pas refait.

**Pendant la série** : « Photo 12 sur 30 » — le compte des photos **réellement prises** (une
pose ratée ne compte pas, la série la refait) —, barre de progression, temps restant calculé sur
la cadence **mesurée** (téléchargement et dithering compris), vignette de la dernière photo,
« ⭐ 543 étoiles · HFR 2,1 » et le **verdict automatique** :
- ✅ Photo validée — netteté stable, étoiles au rendez-vous ;
- ⚠ Mise au point à revoir — le HFR dépasse de 30 % celui de vos meilleures photos ;
- ⚠ Moins d'étoiles — nuages ou buée probables ;
- ❌ Aucune étoile — bouchon ? gros souci ?

Le verdict se calibre sur **votre** série (la médiane de vos cinq meilleures photos : une seule
photo exceptionnelle ne fausse plus tout le reste). Deux alarmes, à l'écran et sur le
téléphone : **plus rien n'avance** depuis trop longtemps (câble, pilote, monture bloquée), et
**la caméra ne prend plus de photos** (trois poses ratées de suite : la série s'arrête
proprement et le dit, au lieu d'annoncer « série terminée »). Boutons : ■ ARRÊTER (fixé en bas),
📊 bilan provisoire (s'ouvre dans le navigateur), voir le séquenceur avancé.

**🌡️ Les darks** (si activés) — quand les photos se terminent, le panneau demande de **couvrir
le télescope** (+ alerte téléphone), explique à quoi servent les darks, puis enchaîne une série
identique (même pose/gain/offset/binning, type DARK). 15 darks suffisent, quel que soit le
nombre de photos. « Non merci » pour sauter. Ils sont proposés **aussi quand vous arrêtez la
série avant la fin** (c'est justement là qu'on les oubliait), dès qu'au moins une photo est prise.

**📊 Le bilan de nuit** — écrit automatiquement à côté des photos (`Bilan 2026-07-19 2130 M 31.html`) :
récolte (photos × pose = exposition totale, darks, gain), qualité (validées / à surveiller /
sans étoiles, HFR meilleur-moyen-pire), **courbe de netteté de la nuit**, et guide d'empilement
Siril en 4 étapes. L'écran de fin affiche le dossier **réel** des photos et un bouton
« 📂 Ouvrir le dossier des photos ».

---

## ❓ Dépannage express

| Symptôme | Piste |
|---|---|
| Les panneaux n'apparaissent pas | DLL au bon endroit ? N.I.N.A. redémarré ? Version N.I.N.A. 3.2 ? |
| Bandeau rouge « TPPA absent » | Installez Three Point Polar Alignment via l'onglet Plugins |
| « Position non réglée (0°, 0°) » | Carte 📍 → « Me localiser par Internet » ou « Modifier à la main » |
| Pas de notification d'essai | Même nom de canal des deux côtés ? Internet ? Notifications autorisées pour l'app ntfy ? |
| Pas de météo / pas de ville | Pas d'Internet — tout le reste fonctionne normalement |
| « ⚠ TPPA ne répond pas » / « ne donne plus de nouvelles » | Regardez les bulles d'erreur en bas de N.I.N.A. (matériel déconnecté ?), cliquez sur Annuler ou Terminer, puis relancez |
| « ⚠ Aucune nouvelle photo depuis N minutes » pendant une série | La caméra ou la monture ne répond plus : regardez le séquenceur avancé et les bulles d'erreur ; ■ ARRÊTER puis relancer |
| Bulle rouge « Failed to load plugin Mode Debutant » juste après une installation, avec une notification de Sécurité Windows | Le « Contrôle intelligent des applications » de Windows 11 a bloqué la DLL (elle n'est pas signée). Ce n'est pas un virus. Voir « Version 0.9.0 » plus bas |
| Aucune suggestion avec la fenêtre de ciel | Fenêtre trop étroite pour cette nuit : vérifiez les azimuts (bord gauche → bord droit, dans le sens des aiguilles d'une montre) ou désactivez-la |

---

# 🔧 Documentation technique (développeurs)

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

## Historique Git

| Commit | Contenu |
|---|---|
| 4c49c1e | Squelette du plugin (étape 1) — manifeste, options placeholder, build + déploiement auto |
| 02e8b10 | Écran « Alignement polaire simplifié » (étape 3) — abonnement TPPA, cadran, flèches |
| 8e77ef0 | Options de démarrage : GoTo/manuel, sur place, précision visée (persistées, transmises à TPPA) |
| 6c51ad4 | Section repliable « Tous les réglages » (tous les paramètres acceptés par TPPA par message) |
| 4990daf | Étiquettes déplacées devant les interrupteurs ON/OFF (contournement du thème N.I.N.A.) |
| 89495dc | Vignette de la dernière photo (événement ImagePrepared) |
| 2b7fbe1 | Vérifs caméra/monture avant démarrage, statut TPPA en direct, chien de garde 20 s |
| cc85cd2 | Compteur d'étoiles sous la vignette |
| cc69979 | Netteté HFR sur la ligne des étoiles + alerte monture parquée |
| 27e6d7a | README complet |
| 65e8af5 | Séquenceur simplifié (étape 4) : cible par nom, GoTo, série de photos, suivi — version 0.2.0.0 |

L'« étape 2 » du plan (reconnaissance TPPA par décompilation) n'a pas produit de code : ses
conclusions (topics, conventions de signes, TryGetValue) sont documentées ci-dessus.

## Extensions v0.3.0 (séquenceur)
- **Position d'observation en clair** (panneau alignement) : lat/long/altitude + ville (BigDataCloud),
  saisie manuelle (`ChangeLatitude/Longitude/Elevation`), géolocalisation IP (ipapi.co) + altitude
  du relief (open-meteo).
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

Relecture de tout le plugin, mécanismes et écrans. **Compilé, mais non essayé sur le ciel** (la
monture était en réparation) : voir « À valider » plus bas.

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
après des mois sans astro. Voir le guide en tête de ce fichier. **Essayée sur les simulateurs**
de N.I.N.A. (caméra et monture), pas encore sur le ciel.

- **Aucune logique dupliquée** : `SoireeVM` lit l'état public des deux ViewModels (inscrits dans
  `SoireeLien` à leur construction) et des médiateurs caméra/monture, une fois par seconde, et
  en déduit l'étape. Les panneaux exposent en plus : `OngletIndex`, `MiseAuPointFaiteLe`,
  `AlignementTermineLe` / `AlignementReussi` (alignement), `DarksEnCours`, `PrevisionsNuages`
  (séquenceur). « Fait ce soir » = dans les 14 dernières heures.
- **Navigation** : `IApplicationMediator.ChangeTab`, `DockableVM.IsVisible = true`, puis
  activation du panneau dans AvalonDock par réflexion (`DockingManager.Layout` → élément dont
  le `ContentId` est le nom de la classe du VM → `IsSelected` / `IsActive`). Si N.I.N.A. change,
  cela ne fait simplement rien : l'onglet Imagerie est déjà affiché.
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
possible de faire tous les choix directement dans la mini app ? ». **Essayée sur les
simulateurs**, pas encore sur le ciel.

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
**Essayée sur les simulateurs**, pas encore sur le ciel ni avec le vrai matériel.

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
  dans le panneau et dans « Ma soirée ». Pas encore essayé sur la vraie monture.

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

## État et suite prévue
- **À valider avec le vrai matériel (v0.9.0)** : la SV405CC et la monture iEXOS-100 dans la
  liste des appareils, le parcage réel de la monture (durée, position de repos), l'avertissement
  « caméra encore refroidie », et la fenêtre de ciel de la terrasse (jamais renseignée jusqu'ici :
  azimut 309 → 0, jusqu'à 30° de haut).
- **À valider sur le ciel (v0.8.0)** : la soirée complète menée depuis « Ma soirée » avec de
  vraies étoiles — mise au point et alignement jusqu'au bout (sur simulateurs, seuls le
  démarrage, l'affichage et l'arrêt ont pu être joués), pointage réussi, « rester devant » quand
  N.I.N.A. pose une vraie question (synchronisation de la monture), pastille sur deux écrans,
  coût des animations sur le portable pendant une série.
- **Fait, testé de jour** : affichage des deux panneaux, options, persistance, alertes matériel
  (dont monture parquée), démarrage/annulation, alertes téléphone (essai), suggestions de cibles,
  météo.
- **À valider sur le ciel (alignement)** : cycle complet mesure → ajustement (flèches, échelle,
  HFR, arrêt auto).
- **À valider sur le ciel (séquenceur)** : recherche + GoTo réels, série complète GO → darks →
  bilan, avancement, dithering avec guidage, retournement au méridien, alertes en conditions
  réelles.
- **À valider sur le ciel (v0.6.0)** : panneaux qui suivent tout seuls la connexion de la caméra
  et de la monture (minuteurs d'écran, jamais actifs avant cette version) ; compteur réel et pose ratée rejouée (débrancher la caméra
  en cours de série), darks après arrêt, annulation d'un pointage, fenêtre de ciel (suggestions
  et heure de sortie), détection de la fin de TPPA, déparquage automatique des deux panneaux.
- **Idées pour la suite** : assistant de flats (`AutoExposureFlat`), arrêt automatique de la
  série quand la cible sort de la fenêtre de ciel (condition de boucle), test de réception de la
  monture axe par axe, tests unitaires de `Calculs.cs`.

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
