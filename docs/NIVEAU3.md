# Niveau 3 : le sanatorium de Haute-Veille

Plan : [plan_niveau3.png](plan_niveau3.png). Bâtiment d'après le vrai plan du sanatorium de Romanäs (Suède, vers 1907, domaine public), délabrement d'après l'hôpital d'Ellis Island.

## Construction

- Trame de 2,5 m. Repère principal : x de 0 (coude du couloir) à 70 m, z = 10 − y du plan. Aile ouest : sa propre trame, tournée de 15° autour du point (0 ; 7,5).
- Trois niveaux empilés pour de vrai, reliés par un escalier en U (pas de téléportation).
- La chaufferie est au niveau du sous-sol, deux fois plus haute ; un long couloir de tuyaux y mène depuis l'autopsie.
- Le réfectoire est au-dessus des cuisines.

## Énigmes : ce que le genre a usé, et ce qu'on fait à la place

Relevé fait dans les guides complets de Resident Evil (2 et 4 refaits, Village), Silent Hill (2 refait, f), Tormented Souls (1 et 2), Alone in the Dark (2024) et Signalis.

| Déjà vu partout (écarté) | Exemples |
|---|---|
| Codes de coffres et de portes | tous |
| Statues, médaillons, symboles à placer | Resident Evil 2, 4 et Village ; Tormented Souls |
| Horloge à régler, piano, boîte à musique, cloches | Silent Hill 2, Resident Evil Village, Tormented Souls |
| Radiographies à superposer ou à lire | Silent Hill 2, Alone in the Dark |
| Balance, poids, pièces de monnaie | Silent Hill 2 et f |
| Produits à mélanger, fusibles et panneaux électriques | Resident Evil 2, 4 et Village |
| Fréquences radio, cartes de tarot | Signalis |

La première version du niveau (radio d'un ventre, tiroirs de morgue, cinq cloches) est abandonnée pour cette raison.

1. **L'appel.** La veilleuse garde la clé de l'aile ouest sur elle et n'ouvre que si un lit sonne. On tire un cordon, elle déverrouille et marche jusqu'à ce lit. L'ennemi est la clé ; le lit choisi décide du temps qu'on a.
2. **Les malades.** Cinq dormeuses, une seule tient la clé de la grande salle. Deux façons de la trouver : déduire (les plaques n'ont pas suivi l'échange de lits) ou prendre leur température sans les réveiller. Une erreur en réveille une.
3. **Le courant d'air.** La porte du réfectoire a gonflé. Le vent d'ouest l'enfonce s'il entre par une fenêtre et n'a aucune autre sortie, porte du palier comprise.
4. **L'auscultation.** Au stéthoscope, cinq conduites : souffle clair, râle ou silence. Les saines se chauffent, les malades s'isolent, les mortes restent ouvertes.
5. **La peinture au radium** (secret, facultatif). Des pas qu'on ne voit que lampe éteinte mènent à une réserve.

## Déroulé

1. Monte-charge (fin du niveau 2), tunnel, hall bas, escalier, grand hall. Petit salon : sauvegarde et malle.
2. Chambre de l'infirmière de nuit : cahier de la veilleuse, thermomètre. Un cordon d'appel ouvre l'aile ouest.
3. Galerie de cure : les malades, puis Sœur Agnès, qui se lève quand on tient la clé. Elle laisse son stéthoscope.
4. Étage : grande salle, le vent, le réfectoire et la clé de service.
5. Sous-sol : autopsie, couloir des tuyaux. L'étuve à linge se traverse en rampant ; le verrou des bains ouvre un raccourci.
6. Tableau de distribution, chaufferie. Le Chauffeur est protégé tant que ses deux foyers tirent. Bracelet de Mira, monte-charbon.

## Outils

- `SanatoriumPhotos.BuildBatch` : construit puis photographie (`VUES=hall,couloir`, `FABRIQUE=1` pour refaire les meubles).
- `SanatoriumCheck.RunBatch` : joue tout le niveau, rapport dans `Logs/Ashgrid/sanatorium_rapport.txt`.
- `SanatoriumPhotos.TimeBatch` : temps d'une image, comparé à la clinique. Pour rester fluide, `RoomLights` éteint les lampes des pièces fermées et éloignées.
