# ASHGRID — version hôpital (Unity)

Reprise du concept d'ASHGRID (prototype navigateur, dossier `../Ashgrid`) dans un **hôpital**, sous Unity 6 (6000.4.9f1).
On garde l'histoire, les deux héros, la compagnie Corvane, les énigmes de combinaison, la rareté et le son.
On quitte la rue : tout se joue à l'intérieur du **centre hospitalier Saint-Volt** de Saltmarrow, de nuit, pendant l'orage.

## Pitch

Vesna Hale ou Ruben Haske, inspecteurs de la brigade des routes de Dunmere, cherchent Mira Lask, 7 ans, disparue.
La piste mène à Saint-Volt : l'hôpital tourne encore sur son propre poste électrique Corvane, alors que la ville est noyée dans le noir.
Dans les étages, les patients « branchés » sont devenus des **Grillés**. Dans les gaines, il y a les **Rampeurs**.
Au sous-sol, dans le poste de transformation de l'hôpital, **The Lineman**, chef de l'équipe de ligne Corvane, tient le Réseau.

## Ce qu'on garde d'Ashgrid

| Mécanique | Dans l'hôpital |
|---|---|
| Troisième personne, caméra par-dessus l'épaule, visée qui se resserre à l'arrêt | identique |
| Lampe d'épaule à batterie | identique : les couloirs n'ont plus de courant hors secours |
| Inventaire de 8 cases, combinaisons, leurres qui ne se jettent pas | identique |
| Malle de la pièce sûre (8 places), coffre de la banalisée (24 places) | la banalisée est garée dans le **sas des ambulances** |
| Terminaux de sauvegarde | terminaux CRT du poste infirmier et de la loge technique |
| Pas selon la surface | linoléum, carrelage, caillebotis métallique, **eau** (fuites, sprinklers cassés) |
| Grillés (lents, voient et entendent, certains se relèvent) et Rampeurs (aveugles, rapides, chassent au bruit) | les Rampeurs sortent des **faux plafonds** et des **gaines de ventilation** |
| Le Réseau qui tombe à la fin | le disjoncteur général du poste coupe l'hôpital, puis la ville |

## Plan de l'hôpital (3 niveaux)

**Rez-de-chaussée : urgences**
- sas des ambulances (départ, banalisée et son coffre) ;
- accueil et salle d'attente ;
- box d'examen ;
- radiologie (porte au fusible) ;
- **cafétéria « Rusty's »** : la pièce sûre (lumière chaude, radio, terminal, malle ; ardoise « NE COURS PAS »).

**Étage 1 : pédiatrie et administration**
- chambres ;
- salle commune (le badge du Dr Lask : le prendre coupe le courant et réveille un « mort ») ;
- bureau du Dr Lask (sa note) ;
- poste infirmier (terminal) ;
- ascenseur en panne et escaliers de secours.

**Sous-sol : technique**
- morgue (tables, casiers réfrigérés : Grillés allongés) ;
- atelier et garage des ambulances (rideau métallique à la manivelle) ;
- chaufferie ;
- **poste de transformation Corvane** (porte au badge reprogrammé) : salle des transformateurs, trois relais A, B, C, local de commande avec le disjoncteur général.

## Énigmes (mêmes chaînes qu'Ashgrid)

| Énigme | Objets | Ouvre |
|---|---|---|
| La manivelle (3) | tige + poignée + goupille | le rideau du garage des ambulances (sous-sol) |
| Le fusible 400 A (5) | cartouche + fil de cuivre + capuchons + pince à sertir + ruban isolant | le tableau qui rend le courant à l'aile de radiologie et à l'ascenseur de service |
| Le badge (7) | 3 morceaux de carte de codes ; encodeur + pile + câble + badge du Dr Lask + carte | la porte du poste de transformation |

Les objets sont posés là où on les attend :
- chariots de soins, paillasses, tables de morgue ;
- établis de l'atelier, bureaux, comptoir de la cafétéria.

Les documents sont punaisés ou posés sur les bureaux.

## Boss : The Lineman

Il est dans la salle des transformateurs du sous-sol.
- **Champ protecteur.** Tant qu'un des trois relais l'alimente, il est protégé. Couper un relais demande de rester exposé. Le grésillement des relais encore actifs guide l'oreille.
- **Attaques.** Il frappe à la perche de près. De loin, il lance des arcs quand il lève le bras : se cacher derrière un transformateur ou une cellule haute tension.
- **Renforts.** Au deuxième relais coupé, deux Rampeurs descendent des gaines.
- **Fin.** Une fois abattu, il faut abaisser le disjoncteur général : l'hôpital s'éteint, puis la ville.

## Direction visuelle

- **Ambiance.** Rotten cyberpunk hospitalier : linoléum usé et mouillé, néons qui grésillent, rideaux de box tachés, signalétique Corvane, éclairage de secours vert et rouge.
- **Couleurs du HUD et des écrans.** Cyan `#3ff4ff`, ambre `#ffb02a`, fond noir.
- **Lumière.** Peu de lumière réelle : la lampe du héros, l'éclairage de secours, des néons qui clignotent et les éclairs à travers les fenêtres.

## Architecture Unity

```
Assets/Ashgrid/
  Scripts/Core         GameManager, sauvegarde, réglages (GameTuning)
  Scripts/Data         ItemDefinition, RecipeDefinition (ScriptableObjects)
  Scripts/Inventory    inventaire 8 cases, combinaisons, rangements
  Scripts/Player       déplacement, visée, lampe et batterie, pas selon la surface
  Scripts/Interaction  objets à ramasser, portes à condition, terminaux, rangements
  Scripts/Enemies      Grillé, Rampeur (NavMesh, vue, ouïe, recul, se relever)
  Scripts/World        néons qui grésillent, panne du Réseau, surfaces
  Editor               fabrique de prefabs (assets achetés → prefabs jouables)
  Data/                objets et recettes (.asset)
  Prefabs/             prefabs jouables (meubles, pièces, portes, lumières)
  Scenes/              Hopital.unity
```

Les packs achetés restent dans leurs dossiers d'origine et ne sont jamais modifiés.
La **fabrique de prefabs**, un outil d'éditeur, en tire des prefabs jouables, puis des ensembles réalistes :
- collisions, obstacles de navigation et surface de pas ;
- lumières liées au Réseau, points de pose d'objets ;
- ensembles du type chambre complète (lit, potence, moniteur, rideau, table de chevet), box d'urgence ou poste infirmier.

Le pipeline de rendu (URP ou HDRP) sera choisi d'après les packs achetés.
