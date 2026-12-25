# ASHGRID — Saint-Volt (Unity)

Survival horror à la troisième personne, dans les urgences d'un hôpital abandonné, de nuit, pendant l'orage.
Le jeu reprend le concept d'ASHGRID, un prototype pour navigateur, dans un hôpital. Le concept complet est dans [docs/CONCEPT_HOPITAL.md](docs/CONCEPT_HOPITAL.md).

- Unity **6000.4.9f1**, pipeline **HDRP 17.4**, espace colorimétrique Linear
- Scènes, dans `Assets/Ashgrid/Scenes` : `Hopital_RDC.unity` (niveau 1, écran titre), `Clinique.unity` (niveau 2 : trois étages, trois boss), `Sanatorium.unity` (niveau 3 : trois étages et une aile tournée, deux boss ; voir `docs/NIVEAU3.md`) et `SalleTest.unity` (salle de test en graybox)

## Pack requis, absent du dépôt

Le décor de l'hôpital vient du pack payant **« HE - Abandoned Hospital v.2 » (Artur G.)** de l'Asset Store.
Sa licence est par siège : il n'est **pas** dans ce dépôt (voir `.gitignore`).
Pour ouvrir le projet complet, achetez le pack, puis importez-le dans `Assets/HE_HDRP_AbandonedHospital`.
Sans lui, les prefabs de `Assets/Ashgrid/Prefabs/Hopital` restent vides : ils ne font que pointer vers les modèles du pack.

## Reconstruire

Tout est généré par des scripts d'éditeur (`Assets/Ashgrid/Editor`), dans le menu **Ashgrid** :

1. `Données/Importer depuis Ashgrid (JSON)` : objets, recettes, documents et monstres ;
2. `Pack hôpital/Fabriquer les prefabs du jeu`, `Personnages/Fabriquer les personnages`, `Armes/Fabriquer le pied-de-biche` et `Armes/Fabriquer le fusil à pompe`, `Objets/Fabriquer les objets à ramasser` ;
3. `Sons/Générer les sons` : presque tous les sons sont synthétisés ; les voix des Grillés et les armes à feu sont des enregistrements libres (voir Crédits) ;
4. `Scènes/Construire l'hôpital (rez-de-chaussée)`, puis la clinique (`ClinicBuilder.BuildBothBatch` construit les deux en mode batch) et le sanatorium (`ClinicBuilder.SanaBatch`).

Le contrôle `Ashgrid.EditorTools.PlayCheck.RunBatch` lance une partie en mode batch. Il photographie une poursuite, un combat au pied-de-biche et l'éclairage de nuit, puis écrit son rapport dans `Logs/Ashgrid/`. `ClinicCheck.RunBatch` joue toute la clinique : énigmes, boss, fusil à pompe, langues et journal. `SanatoriumCheck.RunBatch` joue tout le sanatorium. `ObjectFactory.CheckBatch` photographie chaque objet à ramasser à sa place.

## Langues et options

Le jeu est en français, en anglais et en espagnol. La langue se choisit sur l'écran titre ou dans les options, avec la difficulté, le volume, la souris et la luminosité.

- **Textes** : `Assets/Ashgrid/Resources/Langues/textes.txt`. Le texte français sert de clé ; un texte sans traduction reste en français.
- **Panneaux** : déposer l'image traduite dans `Resources/Langues/en` ou `Resources/Langues/es`, avec le même nom que l'original (`plaque_accueil.png`). Sans elle, le panneau français reste affiché.

## Commandes

| Action | Touche |
|---|---|
| Se déplacer, courir | ZQSD (AZERTY) / WASD (QWERTY), Maj gauche |
| Viser, tirer | clic droit, clic gauche |
| Recharger | R |
| Pistolet, fusil à pompe | 1, 2 ou molette (manette : croix droite) |
| Frapper (pied-de-biche, sinon couteau) | clic gauche sans viser, ou V |
| Lampe | F |
| Interagir | E |
| Inventaire, journal, carte, pause | Tab (ou I), J, M, Échap |

## Crédits

- Décor : « HE - Abandoned Hospital v.2 », Artur G. (Asset Store, non inclus)
- Sanatorium : plan d'après celui de [Romanäs](https://commons.wikimedia.org/wiki/Category:Roman%C3%A4s_sanatorium) (Suède, domaine public) ; 72 meubles et objets et 18 matières de [Poly Haven](https://polyhaven.com), licence CC0 ; chaudières, étuve, fourneau, baignoires, paravents, linge, fenêtres et escalier faits pour le jeu
- Pied-de-biche : « Crowbar 01 », [Poly Haven](https://polyhaven.com), licence CC0
- Fusil à pompe : d'après « [Shotgun](https://opengameart.org/content/shotgun-1) », par MikeMoon, licence CC0 ; bois « walnut_veneer », Poly Haven, licence CC0
- Pistolet, pince, tournevis et rouleaux : « service_pistol », « pliers », « screwdriver » et « medical_tape », Poly Haven, licence CC0
- Tableau électrique : « power_box_01 », Poly Haven, licence CC0 (logement du fusible ajouté)
- Digicode : d'après « [Security Keypad](https://opengameart.org/content/security-keypad) », par LeeZH, licence CC0 (matières, écran et chiffres ajoutés)
- Vanne et conduite de vidange : « modular_pipes », Poly Haven, licence CC0 (volant retiré, logement carré ajouté)
- Autres objets à ramasser : modélisés sous Blender d'après les icônes (`Assets/Ashgrid/Objets`)
- Personnages : modélisés par l'auteur avec Meshy
- Icônes, illustrations et panneaux : dessinés par l'auteur avec Gemini
- Voix des Grillés (`zombie_*.wav`) : [Zombies Sound Pack](https://opengameart.org/content/zombies-sound-pack), par Dome, licence CC0, ralenties et retravaillées
- Coups de pistolet et de fusil (`pistol_shot_*.wav`, `shotgun_shot_*.wav`) : [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library), licence CC0
- Pompe et cartouches (`shotgun_pump_0.wav`, `shotgun_shell_*.wav`) : [Shotgun Reload Sound effects](https://opengameart.org/content/shotgun-reload-sound-effects), par zer0_sol, licence CC0
- Autres sons : synthétisés par `SoundForge.cs`
