# Mode Débutant : le guide complet

> [Accueil](README.fr.md) · [Guide de la première nuit](GUIDE-PREMIERE-NUIT.md) · 🇬🇧 [English version](GUIDE.md)

- [La fenêtre « Ma soirée »](#-guide--la-fenêtre--ma-soirée-)
- [Alignement polaire simplifié](#-guide--alignement-polaire-simplifié)
- [Séquenceur simplifié](#-guide--séquenceur-simplifié)
- [Dépannage express](#-dépannage-express)

---

## 🌙 Guide : la fenêtre « Ma soirée »

Une fenêtre indépendante (elle a sa case dans la barre des tâches et se déplace sur un second
écran), ouverte au démarrage de N.I.N.A. ou par le bouton « ⭐ Ouvrir Ma soirée » en haut des
deux panneaux. **Toute la soirée se fait d'ici.** Un seul gros bouton coloré par écran : c'est
toujours lui, la suite.

**En haut, les six étapes.** Une coche verte quand c'est fait, détectée toute seule. Un clic sur
une étape l'affiche ; les étapes 2 à 4 peuvent être passées.

| Étape | Ce qu'on y fait |
|---|---|
| 1 · Connecter | « Tout connecter » branche la caméra et la monture. « Changer de caméra » / « Changer de monture » montre les appareils trouvés |
| 2 · Netteté | Tournez la bague : un grand chiffre baisse quand c'est plus net |
| 3 · Alignement | Deux vis, deux flèches, un chiffre qui doit descendre |
| 4 · Cible | Tapez un nom ou demandez « Proposer », puis « Pointer le télescope » |
| 5 · Photos | Combien de photos, combien de secondes, l'heure de fin, « Lancer la série » |
| 6 · Ranger | Flats et darks si vous les avez demandés, votre photo, le bilan, parquer et déconnecter |

![Choisir la cible](Images/ecrans/cible-fr.png)

**En bas, la nuit.** Le jour, les crépuscules, la nuit noire, les nuages prévus, le repère
« maintenant », la Lune. Le bouton de droite dit « Tout est prêt » ou « 2 points à voir » ; un
clic montre le détail du ciel, de la météo et du matériel.

**« Plus de réglages »** (étape Photos) ouvre un volet rangé en trois groupes :
- *Pendant la série* : centrage précis, dithering, gain, mise au point refaite toute seule (si
  vous avez un moteur de mise au point) ;
- *Si le ciel se gâte* : mettre en pause si les étoiles disparaissent, arrêter quand la cible sort
  de votre fenêtre de ciel ;
- *À la fin* : darks, flats, parquer la monture.

**L'icône en haut à droite** ouvre les réglages de la fenêtre : vision de nuit, animations,
toujours au-dessus, ouvrir au démarrage, couleurs, langue, nouvelle soirée.

**Vision de nuit** : tout l'écran passe en rouge sombre, pour garder les yeux habitués au noir.

![Vision de nuit](Images/ecrans/nuit-fr.png)

**Couleurs** : quatre ambiances au choix. « Le ciel de l’heure » (coucher de soleil, puis bleu nuit)
est celle de départ. « Galerie » est bleu ardoise et vert. « Atlas noir » a un fond noir et un blanc
adouci, doux pour les yeux la nuit. « Atlas clair » est pour le jour : il éblouit dans le noir.

![Les réglages et les quatre ambiances](Images/ecrans/couleurs-fr.png)

**Français / anglais** : le plugin démarre en anglais. Pour le français : icône en haut à droite >
**Français**. La langue change tout de suite, sans redémarrer N.I.N.A.

**La pastille** : fenêtre fermée, réduite ou cachée, un petit rappel (« Photo 12 sur 60 »…) reste
dans le coin de N.I.N.A. Un clic ramène la fenêtre.

**Raccourci du bureau** : `Outils/Raccourci-Ma-soiree.ps1` (clic droit > « Exécuter avec
PowerShell », une seule fois) pose sur le bureau un raccourci qui ouvre la fenêtre en plein écran,
et démarre N.I.N.A. s'il le faut.

La fenêtre ne contient aucune mécanique d'astronomie : chaque bouton exécute la commande du
panneau correspondant, avec tous ses garde-fous.

### Obtenir ma photo

À la fin de la série, « Obtenir ma photo » trie les photos, retire les défauts connus grâce aux
darks et aux flats si vous en avez fait, aligne et réunit le tout, puis adoucit le grain et règle
les couleurs d'après les étoiles. Siril travaille caché ; vos photos d'origine ne sont jamais
modifiées. Comptez quelques minutes, et plusieurs Go de place libre pour une longue série.

- Siril absent : le plugin le dit, donne l'adresse et un bouton pour indiquer où il se trouve.
- Première utilisation de Siril : il installe ses outils, il lui faut Internet et quelques minutes.
- « La faire toute seule après chaque série » automatise l'étape (éteint au départ).
- Prévu pour les caméras **couleur**. Avec un filtre double bande, la finition est moins éprouvée.

![Soirée terminée](Images/ecrans/fin-fr.png)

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
| Darks à la fin | OFF | Voir plus bas (15 par défaut) |
| Flats à la fin | OFF | 20 photos d'une lumière bien unie, contre les coins sombres et les ombres de poussières. Le plugin règle la pose et dit quand mettre la lumière |
| Refaire la mise au point toute seule | OFF | Avec un moteur de mise au point : au départ, puis quand la température change de 2 °C, toutes les 2 heures ou si les étoiles s'élargissent de 15 %. Un essai raté n'arrête pas la série |
| Refroidir avant, réchauffer après | OFF | Descend à −10 °C (réglable), puis réchauffe doucement à la fin, une fois la monture parquée |
| Mettre en pause si les étoiles disparaissent | OFF | Nuages ou buée : après 3 photos presque vides, un essai toutes les 2 minutes, une heure au plus |
| Arrêter quand la cible sort de ma fenêtre de ciel | ON | Sans effet tant que la fenêtre de ciel n'est pas activée |
| Recentrer si la monture dérive | ON | Mesure l'écart sur les photos et recale la cible |
| 🔧 Tous les réglages | — | Offset, binning, filtre (nom exact), dithering toutes les X photos, nombre de darks |

La **durée totale estimée** s'affiche en direct (« environ 1 h 05, fin vers 23 h 40 »).
La touche Entrée lance la recherche ; le bouton vert reste **fixé en bas du panneau**, toujours
visible quelle que soit la longueur de l'écran.

**En fin de nuit**, la monture est parquée d'abord (ou son suivi est coupé, si elle ne sait pas se parquer), et la caméra
n'est réchauffée qu'ensuite. Le plugin regarde la monture elle-même : si elle ne confirme pas, il donne l'ordre de couper le suivi
et vous prévient aussitôt, à l'écran et sur votre téléphone si les alertes sont réglées. « Parquer la monture et déconnecter »
attend aussi la fin du réchauffement avant de débrancher la caméra, et la laisse branchée (en vous prévenant) si elle refroidit encore ; « Déconnecter sans attendre » est là si vous êtes pressé.

> ⚠ **Coupoles et capteurs de sécurité.** L'édition pour N.I.N.A. 3.2 ne réagit pas à un capteur de sécurité (pluie, vent,
> nuages) et ne vérifie pas que la coupole est ouverte avant de pointer ou de photographier. Elle est faite pour une soirée
> à côté du télescope, pas pour un observatoire sans surveillance. Dans ce cas, utilisez le séquenceur avancé de N.I.N.A.
> et ses instructions de sécurité.

**📱 Alertes sur le téléphone** *(en option, à régler une seule fois)*
1. Installez l'application gratuite **ntfy** (Android/iPhone).
2. Dans l'app : « Ajouter un abonnement » → recopiez le nom de canal affiché dans les réglages de
   « Ma soirée » (la roue dentée, en haut) ou dans le panneau
   (gardez-le secret, c'est votre « fréquence » personnelle).
3. Activez l'interrupteur, puis envoyez un essai.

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
- ❌ Aucune étoile — bouchon resté en place ? nuages ? mise au point ?

Le verdict se calibre sur **votre** série (la médiane de vos cinq meilleures photos : une seule
photo exceptionnelle ne fausse plus tout le reste). Deux alarmes, à l'écran et sur le
téléphone : **plus rien n'avance** depuis trop longtemps (câble, pilote, monture bloquée), et
**la caméra ne prend plus de photos** (trois poses ratées de suite : la série s'arrête
proprement et le dit, au lieu d'annoncer « série terminée »). Boutons : ■ ARRÊTER (fixé en bas),
📊 bilan provisoire (s'ouvre dans le navigateur), voir le séquenceur avancé.

**🌡️ Les darks** (si activés) — quand les photos se terminent, le panneau demande de **couvrir
le télescope** (+ alerte téléphone), explique à quoi servent les darks, vérifie par une courte photo que le bouchon est bien en place, puis enchaîne une série
identique (même pose/gain/offset/binning, type DARK). 15 darks suffisent, quel que soit le
nombre de photos. « Non merci » (« Terminer sans darks » dans « Ma soirée ») pour sauter. Ils sont proposés **aussi quand vous arrêtez la
série avant la fin** (c'est justement là qu'on les oubliait), dès qu'au moins une photo est prise.

**📊 Le bilan de nuit** — écrit automatiquement à côté des photos (`Bilan 2026-07-19 2130 M 31.html`) :
récolte (photos × pose = exposition totale, darks, gain), qualité (validées / à surveiller /
sans étoiles, HFR meilleur-moyen-pire), **courbe de netteté de la nuit**, et la suite pour obtenir
l'image finale. L'écran de fin affiche le dossier **réel** des photos et un bouton
« 📂 Ouvrir le dossier des photos ».

---

## ❓ Dépannage express

| Symptôme | Piste |
|---|---|
| Les panneaux n'apparaissent pas | DLL au bon endroit ? N.I.N.A. redémarré ? N.I.N.A. 3.2 (et pas la 3.3) ? |
| Bandeau rouge « TPPA absent » | Installez Three Point Polar Alignment via l'onglet Plugins |
| « Lieu non réglé » (les heures de la nuit ne s’affichent pas) | « Me localiser », en bas de « Ma soirée » : votre ville est trouvée par Internet. Sans Internet : « Modifier à la main » |
| Pas de notification d'essai | Même nom de canal des deux côtés ? Internet ? Notifications autorisées pour l'app ntfy ? |
| Pas de météo / pas de ville | Pas d'Internet — tout le reste fonctionne normalement |
| « ⚠ TPPA ne répond pas » / « ne donne plus de nouvelles » | Regardez les bulles d'erreur en bas de N.I.N.A. (matériel déconnecté ?), cliquez sur Annuler ou Terminer, puis relancez |
| « ⚠ Aucune nouvelle photo depuis N minutes » pendant une série | La caméra ou la monture ne répond plus : regardez le séquenceur avancé et les bulles d'erreur ; ■ ARRÊTER puis relancer |
| Bulle rouge « Failed to load plugin Mode Debutant » juste après une installation, avec une notification de Sécurité Windows | Le « Contrôle intelligent des applications » de Windows 11 a bloqué la DLL (elle n'est pas signée). Ce n'est pas un virus. Voir « Version 0.9.0 » plus bas |
| « Le bouchon n'est pas en place » avant les darks | Il reste de la lumière : bouchon bien enfoncé, lampe éteinte, puis recommencez |
| « Il manque un logiciel gratuit, Siril » | Installez-le depuis siril.org, ou indiquez où il se trouve |
| Aucune suggestion avec la fenêtre de ciel | Fenêtre trop étroite pour cette nuit : vérifiez les azimuts (bord gauche → bord droit, dans le sens des aiguilles d'une montre) ou désactivez-la |
