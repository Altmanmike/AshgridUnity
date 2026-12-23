# ASHGRID — Saint-Volt (Unity)

Survival horror à la troisième personne, dans les urgences d'un hôpital abandonné, de nuit, pendant l'orage.
Le jeu reprend le concept d'ASHGRID, un prototype pour navigateur, dans un hôpital. Le concept complet est dans [docs/CONCEPT_HOPITAL.md](docs/CONCEPT_HOPITAL.md).

- Unity **6000.4.9f1**, pipeline **HDRP 17.4**, espace colorimétrique Linear
- Scènes : `Assets/Ashgrid/Scenes/Hopital_RDC.unity` (le jeu) et `SalleTest.unity` (salle de test en graybox)

## Pack requis, absent du dépôt

Le décor de l'hôpital vient du pack payant **« HE - Abandoned Hospital v.2 » (Artur G.)** de l'Asset Store.
Sa licence est par siège : il n'est **pas** dans ce dépôt (voir `.gitignore`).
Pour ouvrir le projet complet, achetez le pack, puis importez-le dans `Assets/HE_HDRP_AbandonedHospital`.
Sans lui, les prefabs de `Assets/Ashgrid/Prefabs/Hopital` restent vides : ils ne font que pointer vers les modèles du pack.

## Reconstruire

Tout est généré par des scripts d'éditeur (`Assets/Ashgrid/Editor`), dans le menu **Ashgrid** :

1. `Données/Importer depuis Ashgrid (JSON)` : objets, recettes, documents et monstres ;
2. `Pack hôpital/Fabriquer les prefabs du jeu`, `Personnages/Fabriquer les personnages` et `Armes/Fabriquer le pied-de-biche` ;
3. `Sons/Générer les sons` : tous les sons sont synthétisés, il n'y a aucun enregistrement ;
4. `Scènes/Construire l'hôpital (rez-de-chaussée)`.

Le contrôle `Ashgrid.EditorTools.PlayCheck.RunBatch` lance une partie en mode batch. Il photographie une poursuite, un combat au pied-de-biche et l'éclairage de nuit, puis écrit son rapport dans `Logs/Ashgrid/`.

## Commandes

| Action | Touche |
|---|---|
| Se déplacer, courir | ZQSD (AZERTY) / WASD (QWERTY), Maj gauche |
| Viser, tirer | clic droit, clic gauche |
| Recharger | R |
| Frapper (pied-de-biche, sinon couteau) | clic gauche sans viser, ou V |
| Lampe | F |
| Interagir | E |
| Inventaire, pause | Tab (ou I), Échap |

## Crédits

- Décor : « HE - Abandoned Hospital v.2 », Artur G. (Asset Store, non inclus)
- Pied-de-biche : « Crowbar 01 », [Poly Haven](https://polyhaven.com), licence CC0
- Personnages : modélisés par l'auteur avec Meshy
- Icônes, illustrations et panneaux : dessinés par l'auteur avec Gemini
- Sons : synthétisés par `SoundForge.cs`
