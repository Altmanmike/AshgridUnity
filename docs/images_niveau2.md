# Prompts Gemini (Nano Banana) — images de la clinique

Chaque prompt est complet : copie le bloc entier, joins l'image de référence indiquée, envoie.

## Mode d'emploi

1. **Une image par demande.** Une planche de plusieurs objets donne des styles et des tailles inégaux.
2. **Joins toujours l'image de référence.** C'est elle qui garde le style des 46 icônes déjà dans le jeu.
3. **Respecte l'ordre.** `valve`, `core_storm`, `core_silence` et `dressing` se servent d'images que tu viens de générer.
4. **Enregistre avec le nom exact indiqué**, en PNG, dans le dossier `Images_brutes/` à la racine du projet (à créer).
   Le nom compte : le jeu cherche `valve_stem.png` pour l'objet `valve_stem`.
5. **Laisse le fond vert.** Demander un fond transparent donne souvent un faux damier dessiné dans l'image.
   Le détourage et la réduction se font ensuite.

Où sont les références :

- icônes : `Assets/Ashgrid/UI/Icones/`
- affiches, logo et panneaux : `Assets/Ashgrid/Decor/Affiches/`
- écrans : `Assets/Ashgrid/UI/Interface/`

## 1. Icônes de l'inventaire (11, prioritaires)

Ces objets n'ont pas d'icône : le jeu affiche un simple symbole à la place.

### 1.1 Clé des consultations

Fichier : `cons_key.png` · Référence : `lockerkey.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une clé de serrure pour ouvrir une porte, en laiton usé : anneau rond, tige fine et panneton dentelé comme sur l'image de référence. Ce n'est PAS un outil, ni une clé de mécanicien, ni une clé à molette. Avec un ruban de tissu bleu délavé noué dans l'anneau et une petite étiquette de papier jauni, vierge.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.2 Clé du local technique

Fichier : `tech_key.png` · Référence : `lockerkey.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une grosse clé ancienne à panneton, en acier sombre piqué de rouille : tige ronde, anneau ovale, dents carrées épaisses. Une petite plaque de métal vierge, cyan foncé, pend à l'anneau. Elle doit se distinguer au premier coup d'œil d'une petite clé de porte en laiton.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.3 Volant de vanne

Fichier : `valve_wheel.png` · Référence : `hinge.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Un volant de vanne industrielle en fonte peinte en rouge, peinture écaillée, rouille : une couronne ronde, quatre rayons droits en croix et un moyeu central percé d'un trou CARRÉ bien visible et vide. Aucun axe.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.4 Axe carré

Fichier : `valve_stem.png` · Référence : `hinge.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Un axe d'acier court, une barre droite à section CARRÉE sur toute sa longueur, arêtes nettes, encore luisante de graisse sombre. Ni filetage, ni tête, ni trou. Ce n'est pas une vis ni une tige ronde.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.5 Volant monté

Fichier : `valve.png` · Référence : valve_wheel.png et valve_stem.png (tes deux résultats)

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : L'objet des deux images de référence, assemblé : le volant rouge en fonte à quatre rayons, avec l'axe d'acier à section carrée enfoncé dans le trou carré du moyeu et qui dépasse nettement derrière. Garde exactement la même peinture écaillée et le même acier gras.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.6 Noyau de Cendre

Fichier : `core_ash.png` · Référence : `battery.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une ampoule industrielle cylindrique en verre épais, grosse comme une boîte de conserve, fermée en haut et en bas par deux culots HEXAGONAUX en acier usé, reliés par deux fines tiges de métal. Ce n'est pas une sphère ni un orbe. À l'intérieur, un tas de cendre grise et de braises rouge orangé qui couvent, avec quelques étincelles en suspension. Le verre est noirci par la suie sur les bords. Aucun organe, aucune forme anatomique.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.7 Noyau de Foudre

Fichier : `core_storm.png` · Référence : core_ash.png (ton résultat)

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une ampoule industrielle cylindrique en verre épais, grosse comme une boîte de conserve, fermée en haut et en bas par deux culots HEXAGONAUX en acier usé, reliés par deux fines tiges de métal. Ce n'est pas une sphère ni un orbe. Exactement la même ampoule et les mêmes culots que l'image de référence, mais l'intérieur est bleu nuit, traversé d'un seul éclair cyan très lumineux et ramifié qui relie les deux culots. Ni cendre ni braises. Aucun organe, aucune forme anatomique.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.8 Noyau du Silence

Fichier : `core_silence.png` · Référence : core_ash.png (ton résultat)

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une ampoule industrielle cylindrique en verre épais, grosse comme une boîte de conserve, fermée en haut et en bas par deux culots HEXAGONAUX en acier usé, reliés par deux fines tiges de métal. Ce n'est pas une sphère ni un orbe. Exactement la même ampoule et les mêmes culots que l'image de référence, mais l'intérieur contient un liquide noir brillant qui se hérisse de pointes fines, comme un ferrofluide attiré par un aimant, avec de légers reflets violets. Ni cendre ni braises, aucune lueur. Aucun organe, aucune forme anatomique.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.9 Bande de gaze

Fichier : `bandage.png` · Référence : `tape.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Un rouleau de bande de gaze médicale blanc cassé, trame du tissu visible, dont l'extrémité se déroule un peu. Propre, sans sang.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.10 Alcool à 90°

Fichier : `alcohol.png` · Référence : `heal.png`

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Un petit flacon de pharmacie en verre brun, ancien, avec un bouchon noir à vis, à moitié plein, et une étiquette de papier jauni vierge, un peu décollée.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

### 1.11 Pansement désinfecté

Fichier : `dressing.png` · Référence : bandage.png (ton résultat)

```text
Icône d'inventaire pour un jeu vidéo de survie horrifique, dans le même style que l'image de référence jointe : illustration peinte réaliste, contours nets et sombres, couleurs un peu ternes, métal usé, rayures, traces de saleté.

Sujet : Une compresse de gaze blanche pliée en carré, humide, tenue par deux tours de bande de gaze, avec une petite croix verte sombre imprimée dessus. Elle doit se distinguer nettement d'un simple rouleau de bande.

Un seul sujet, centré, entier, vu en diagonale légèrement de dessus, qui occupe environ 80 % de l'image. Lumière douce venant du haut à gauche. Fond vert uni #00FF00, parfaitement uniforme, sans dégradé, sans ombre portée, sans sol, sans cadre. Aucun reflet vert sur l'objet. Aucun texte, aucun logo, aucun filigrane. Image carrée 1:1.
```

## 2. Panneaux et affiches du décor (6)

Elles sont plaquées telles quelles sur les murs : il faut donc une vue bien à plat, sans décor autour.

### 2.1 Panneau des étages, près du monte-charge

Fichier : `panneau_etages.png` · Référence : `corvane_logo.png` · Format : 3:4

```text
Panneau d'orientation d'une clinique des années 1970, en tôle émaillée blanc cassé, texte bleu nuit. En haut, le logo de l'image de référence et le titre « CLINIQUE CORVANE ». Dessous, trois blocs séparés par un trait :
« ÉTAGE » : « Poste infirmier », « Chambres 1 à 3 », « Bloc opératoire », « Bureau du Dr Lask »
« REZ-DE-CHAUSSÉE » : « Accueil », « Consultations », « Pharmacie », « Toilettes »
« SOUS-SOL » : « Hydrothérapie », « Morgue », « Réserve », « Local technique »
Usure réaliste d'une clinique abandonnée : jauni, taches d'humidité, rouille, rayures. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 3:4.
```

### 2.2 Plaque au-dessus de la réception

Fichier : `plaque_accueil.png` · Référence : `danger_ht.png` · Format : 16:9

```text
Plaque murale allongée en métal émaillé blanc cassé, quatre vis rouillées aux coins, avec un seul mot centré en grandes capitales bleu nuit : « ACCUEIL ». Usure réaliste d'une clinique abandonnée : jauni, taches d'humidité, rouille, rayures. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 16:9.
```

### 2.3 Plaque des trois socles

Fichier : `plaque_noyaux.png` · Référence : `danger_ht.png` · Format : 4:3

```text
Plaque de bronze sombre, gravée, fixée par quatre vis. Trois hexagones gravés alignés, chacun avec un symbole simple : un éclair, un tas de cendre fumant, un cercle vide barré d'un trait. Sous chacun, un mot gravé : « FOUDRE », « CENDRE », « SILENCE ». Aucun organe, aucune forme anatomique. Usure réaliste d'une clinique abandonnée : jauni, taches d'humidité, rouille, rayures. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 4:3.
```

### 2.4 Affiche publicitaire, salle d'attente

Fichier : `affiche_clinique.png` · Référence : `affiche_corvane.png` · Format : 3:4

```text
Affiche de publicité médicale rétro, même style d'illustration que l'image de référence : un médecin souriant en blouse blanche tend la main vers le spectateur, des câbles électriques sortent discrètement de sa manche. Titre : « CLINIQUE CORVANE ». Slogan en bas : « Nous restons branchés sur votre santé ». Papier plié, coins abîmés. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 3:4.
```

### 2.5 Affiche « Silence », couloir des chambres

Fichier : `affiche_silence.png` · Référence : `affiche_corvane.png` · Format : 3:4

```text
Affiche hospitalière rétro : une infirmière dessinée pose un doigt sur ses lèvres, regard un peu trop fixe, ampoule qui grésille derrière elle. Un seul mot, en grandes capitales : « SILENCE ». Papier jauni et taché. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 3:4.
```

### 2.6 Consigne de lavage des mains, vestiaire du bloc

Fichier : `affiche_mains.png` · Référence : `affiche_corvane.png` · Format : 3:4

```text
Affiche d'hygiène hospitalière rétro : quatre dessins simples numérotés de 1 à 4 montrent des mains qui se mouillent, se savonnent, se rincent et se sèchent. Titre : « AVANT LE BLOC, LAVEZ-VOUS LES MAINS ». Papier gondolé par l'humidité. Vue strictement de face, à plat, sans perspective ; l'objet remplit toute l'image jusqu'aux bords, aucun mur ni décor autour. Lumière neutre et uniforme, sans ombre. Texte français net, exactement celui indiqué, accents compris, et aucun autre texte.
Format 3:4.
```

## 3. Écrans (2)

### 3.1 Écran de chargement du niveau 2

Fichier : `chargement_clinique.png` · Référence : `chargement.png`

```text
Même style de peinture que l'image de référence jointe.

Hall d'entrée d'une petite clinique abandonnée, la nuit, pendant un orage. Au centre, un comptoir de réception vide face au spectateur, deux chaises renversées derrière, des bancs d'attente de chaque côté, du plâtre tombé au sol. Au fond, une grande double porte ancienne et, devant elle, trois bornes d'acier vides, au sommet hexagonal. Carrelage mural sombre, suspensions industrielles en tôle, une seule allumée. Peinture numérique réaliste, brume légère, bleus froids et une touche d'ambre. Aucun personnage, aucun texte. Tiers inférieur sombre et peu chargé. Format 16:9.
```

### 3.2 Descente en monte-charge, de la clinique vers le sanatorium

Fichier : `fond_fin_clinique.png` · Référence : `fond_fin.png`

```text
Même style de peinture que l'image de référence jointe.

Intérieur d'un vieux monte-charge d'hôpital qui descend dans le noir. Les portes grillagées laissent voir les parois de béton du puits. Tout en bas, une faible lueur cyan de transformateur électrique et des câbles qui pendent. Peinture numérique réaliste, ambiance inquiétante et triste. Aucun personnage, aucun texte. Centre sombre et peu chargé, pour y écrire par-dessus. Format 16:9.
```

## Si le résultat ne va pas

Réponds dans la même conversation, sans tout recommencer :

| Problème | À répondre |
|---|---|
| Fond avec ombre ou dégradé | « Garde l'objet identique. Remplace tout le fond par un vert uni #00FF00, sans aucune ombre. » |
| Objet coupé ou trop petit | « Même objet, entier, centré, il occupe 80 % de l'image. » |
| Trop propre, trop « 3D » | « Même objet, style peint comme l'image de référence, plus usé, couleurs plus ternes. » |
| Faute dans un texte | « Garde l'image identique. Corrige seulement le texte : il doit être exactement « … ». » |
| Panneau en perspective | « Même panneau, vu strictement de face, il remplit toute l'image, aucun mur autour. » |
| L'axe devient rond | « La barre doit avoir quatre faces plates et des arêtes vives : section carrée. » |

## Vérifier avant d'enregistrer

- L'objet se reconnaît encore quand l'image est réduite à la taille d'un ongle.
- Les deux clés, et les trois noyaux, ne se confondent pas entre eux.
- Le trou du volant est carré, et l'axe aussi : c'est l'indice de l'énigme.
- Les textes n'ont aucune faute.

## Panneaux traduits (anglais, espagnol)

Le jeu existe en trois langues. Pour un panneau ou une affiche avec du texte, refaire la même image traduite, avec **le même nom de fichier**, et la déposer dans :

- `Assets/Ashgrid/Resources/Langues/en/` pour l'anglais (« ACCUEIL » devient « RECEPTION ») ;
- `Assets/Ashgrid/Resources/Langues/es/` pour l'espagnol (« RECEPCIÓN »).

Mêmes dimensions que l'original. Tant que l'image manque, le panneau français reste affiché.
