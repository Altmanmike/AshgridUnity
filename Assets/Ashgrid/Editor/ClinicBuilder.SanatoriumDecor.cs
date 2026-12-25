using System.Linq;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Niveau 3 : ce qui remplit les pièces, posé en dernier. Rien ici ne sert à jouer : un objet qui chevauche un meuble,
    /// sort de sa pièce, encombre une porte ou s'approche trop d'une énigme ou d'un ennemi n'est pas posé (et le journal le dit).
    /// </summary>
    public static partial class ClinicBuilder
    {
        static int extras, refused;

        static bool Fits(GameObject g, out string why)
        {
            var b = BoundsOf(g); why = null;
            char Cell(float x, float z)
            {
                int rows = cur.plan.Length, c = Mathf.FloorToInt(x / C), r = rows - 1 - Mathf.FloorToInt(z / C);
                return r < 0 || r >= rows || c < 0 || c >= cur.plan[0].Length ? '.' : cur.plan[r][c];
            }
            var k = Cell(b.center.x, b.center.z);
            if (k == '.' || Cell(b.min.x, b.min.z) != k || Cell(b.max.x, b.min.z) != k || Cell(b.min.x, b.max.z) != k || Cell(b.max.x, b.max.z) != k) { why = "sort de la pièce"; return false; }
            foreach (var p in cur.placed)
            {
                if (p == g || !p) continue;
                var o = BoundsOf(p);
                if (Mathf.Min(b.max.x, o.max.x) - Mathf.Max(b.min.x, o.min.x) > 0.02f && Mathf.Min(b.max.z, o.max.z) - Mathf.Max(b.min.z, o.min.z) > 0.02f && Mathf.Min(b.max.y, o.max.y) - Mathf.Max(b.min.y, o.min.y) > 0.02f)
                { why = "chevauche " + p.name; return false; }
            }
            if (b.min.y < 2.2f)
                foreach (var d in cur.defs)
                {
                    float w = d.set is "Porte_large" or "Libre" ? C : 1.3f, x0 = d.c * C, z = (cur.plan.Length - 1 - d.r) * C;
                    // de la place des deux côtés : la porte s'ouvre toujours devant le héros
                    bool near = d.side ? b.max.z > z - 0.1f && b.min.z < z + w + 0.1f && b.max.x > x0 + C - 1.25f && b.min.x < x0 + C + 1.25f
                                       : b.max.x > x0 - 0.1f && b.min.x < x0 + w + 0.1f && b.max.z > z - 1.25f && b.min.z < z + 1.25f;
                    if (near) { why = $"encombre la porte {d.c},{d.r}"; return false; }
                }
            float Gap(Vector3 q) => new Vector2(Mathf.Max(0f, b.min.x - q.x, q.x - b.max.x), Mathf.Max(0f, b.min.z - q.z, q.z - b.max.z)).magnitude;
            foreach (var root in new[] { cur.fixedRoot, cur.liveRoot })
            {
                foreach (var it in root.GetComponentsInChildren<Interactable>(true)) if (it is not Door && Gap(it.FocusPosition) < 0.6f) { why = "gêne " + it.name; return false; }
                foreach (var e in root.GetComponentsInChildren<EnemyBrain>(true)) if (Gap(e.transform.position) < 0.7f) { why = "gêne " + e.name; return false; }
            }
            return true;
        }

        static GameObject Keep(GameObject g)
        {
            if (Fits(g, out string why))
            {
                extras++;
                if (!cur.placed.Contains(g)) cur.placed.Add(g);
                return g;
            }
            var at = BoundsOf(g).center;
            Debug.Log($"[Décor] {cur.name} : {g.name} ({at.x:0.0} ; {at.z:0.0}) non posé, {why}");
            refused++;
            cur.placed.Remove(g); Object.DestroyImmediate(g);
            return null;
        }

        static GameObject XWall(Side side, float wall, float along, string model, string label, bool sideways = false) => Keep(Against(side, wall, along, model, label, sideways));
        static GameObject XFloor(string model, float x, float z, float rot, string label) => Keep(At(model, x, z, rot, label));
        /// <summary>Accroché au mur, bas du modèle à « y » mètres.</summary>
        static void XHung(Side side, float wall, float along, float y, string model, string label, float scale = 1f)
        {
            var g = Against(side, wall, along, model, label);
            if (scale != 1f)
            {
                g.transform.localScale = Vector3.one * scale;
                var b = BoundsOf(g); const float skin = 0.09f;
                g.transform.position += side switch
                {
                    Side.North => new Vector3(along - b.center.x, 0f, wall - skin - b.max.z), Side.South => new Vector3(along - b.center.x, 0f, wall + skin - b.min.z),
                    Side.East => new Vector3(wall - skin - b.max.x, 0f, along - b.center.z), _ => new Vector3(wall + skin - b.min.x, 0f, along - b.center.z),
                };
            }
            g.transform.position += Vector3.up * y;
            Keep(g);
        }
        /// <summary>Un petit objet sur le meuble qui se trouve là. Pas de meuble, ou un objet à prendre tout près : rien.</summary>
        static void XTop(string model, float x, float z, float rot, string label, float scale = 1f)
        {
            var at = Rest(x, z);
            if (at.y < 0.25f) { refused++; Debug.Log($"[Décor] {cur.name} : {label} ({x:0.0} ; {z:0.0}) non posé, aucun meuble"); return; }
            foreach (var it in cur.fixedRoot.GetComponentsInChildren<Interactable>(true).Concat(cur.liveRoot.GetComponentsInChildren<Interactable>(true)))
                if (it is not Door && Vector2.Distance(new Vector2(x, z), new Vector2(it.FocusPosition.x, it.FocusPosition.z)) < 0.4f) { refused++; Debug.Log($"[Décor] {cur.name} : {label} ({x:0.0} ; {z:0.0}) non posé, gêne {it.name}"); return; }
            var g = Small(model, at, rot, scale); g.name = label;
            var b = BoundsOf(g); g.transform.position += new Vector3(x - b.center.x, at.y - b.min.y, z - b.center.z);
            extras++;
        }

        static void Report() { Debug.Log($"[Décor] {cur.name} : {extras} objets ajoutés, {refused} refusés"); extras = refused = 0; }

        /// <summary>Une chambre : les affaires de celui qui y vivait. Jamais deux fois les mêmes à la suite.</summary>
        static void ChamberLife(float x, int kind)
        {
            switch (kind % 4)
            {
                case 0:
                    XWall(Side.North, 7.5f, x + 3f, "s_vintage_suitcase", "Valises");
                    XHung(Side.North, 7.5f, x + 2.6f, 0.62f, "s_serviettes", "Serviettes");
                    XFloor("s_paravent", x + 3f, 4.7f, 92f, "Paravent");
                    break;
                case 1:
                    XHung(Side.North, 7.5f, x + 2.8f, 0.5f, "s_pateres", "Peignoirs");
                    XFloor("s_sac", x + 2.7f, 4.4f, 30f, "Sac de linge");
                    XWall(Side.West, x, 5.5f, "s_painted_wooden_shelves", "Étagère");
                    break;
                case 2:
                    XWall(Side.East, x + 5f, 5.3f, "s_vintage_crutches_01", "Béquilles");
                    XWall(Side.North, 7.5f, x + 2.8f, "s_vintage_suitcase", "Valises");
                    XFloor("s_side_table_01", x + 1.6f, 5.2f, 12f, "Guéridon");
                    XTop("s_chess_set", x + 1.6f, 5.2f, 20f, "Partie d'échecs", 0.8f);
                    break;
                default:
                    XFloor("s_paravent", x + 3f, 4.7f, 86f, "Paravent");
                    XWall(Side.West, x, 5.6f, "s_wicker_basket_02", "Panier");
                    XHung(Side.North, 7.5f, x + 2.8f, 0.5f, "s_pateres", "Peignoirs");
                    break;
            }
            XHung(Side.West, x, 4.2f, 1.2f, "s_ornate_mirror_01", "Miroir");
            XTop("s_wooden_bowl_01", x + 0.4f, 4.35f, 0f, "Cuvette"); XTop("s_jug_01", x + 0.4f, 4f, kind * 70f, "Broc");
            XTop(kind % 2 == 0 ? "s_ceramic_vase_01" : "s_jug_01", x + 3.45f, 2.75f, kind * 40f, "Vase", 0.6f);
        }

        static void LifeGround()
        {
            for (int i = 0; i < 7; i++) ChamberLife(5f * i, i);
            // Grand hall : la salle d'attente, les bagages des arrivants
            XWall(Side.South, 0f, 56.4f, "s_painted_wooden_sofa", "Canapé"); XWall(Side.South, 0f, 53.9f, "s_GothicCommode_01", "Commode"); XTop("s_marble_bust_01", 53.9f, 0.4f, 180f, "Buste du fondateur");
            XWall(Side.East, 60f, 10.4f, "s_vintage_suitcase", "Bagages"); XFloor("s_standing_chalkboard_01", 54.6f, 10.3f, 200f, "Heures de visite"); XWall(Side.North, 15f, 56.6f, "s_painted_wooden_bench", "Banc d'attente");
            XFloor("s_side_table_01", 58.7f, 5.1f, 0f, "Guéridon"); XTop("s_tea_set_01", 57f, 3.7f, 90f, "Service à thé", 0.8f);
            XFloor("s_ArmChair_01", 52.6f, 4.4f, 60f, "Fauteuil"); XFloor("s_Ottoman_01", 53.8f, 5.2f, 20f, "Pouf"); XFloor("s_potted_plant_04", 59.4f, 0.7f, 0f, "Plante"); XFloor("s_potted_plant_04", 50.7f, 0.7f, 80f, "Plante");
            XWall(Side.East, 60f, 13.4f, "s_vintage_crutches_01", "Béquilles");
            // Vestibule : le vestiaire des visiteurs
            XHung(Side.South, 5f, 46f, 0.5f, "s_pateres", "Vestiaire"); XWall(Side.North, 10f, 43.2f, "s_vintage_suitcase", "Valises"); XWall(Side.South, 5f, 41.8f, "s_potted_plant_04", "Plante");
            // Long couloir : contre le mur des fenêtres seulement
            foreach (var (m, x, l) in new[] { ("s_potted_plant_04", 14.7f, "Plante"), ("s_vintage_crutches_01", 22.8f, "Béquilles"), ("s_painted_wooden_bench", 33.6f, "Banc du couloir"), ("s_sac", 11.4f, "Sac de linge"), ("s_vintage_suitcase", 24.4f, "Valises") }) XWall(Side.North, 10f, x, m, l);
            // Petit salon
            XFloor("s_side_table_01", 38.2f, 5.4f, 0f, "Guéridon"); XTop("s_tea_set_01", 38.2f, 5.4f, 0f, "Service à thé", 0.55f); XHung(Side.East, 40f, 6.2f, 1.25f, "s_ornate_mirror_01", "Miroir");
            XWall(Side.West, 35f, 5.6f, "s_potted_plant_04", "Plante");
            // Office, lave-bassins, infirmière de nuit
            XTop("s_tea_set_01", 4.5f, 13.6f, 90f, "Service à thé", 0.8f); XWall(Side.West, 0f, 12.6f, "s_painted_wooden_cabinet", "Buffet"); XTop("s_brass_pot_02", 0.45f, 12.4f, 90f, "Marmite"); XTop("s_jug_01", 0.45f, 12.95f, 40f, "Broc"); XWall(Side.North, 15f, 2.8f, "s_wine_barrel_01", "Tonneau");
            XWall(Side.West, 5f, 12.4f, "s_wooden_broom", "Balai"); XWall(Side.North, 15f, 5.6f, "s_wicker_basket_02", "Panier"); XHung(Side.East, 7.5f, 13.2f, 1.3f, "s_ornate_mirror_01", "Miroir", 0.8f); XWall(Side.North, 15f, 7.1f, "s_sac", "Sac de linge");
            XFloor("s_paravent", 9.7f, 13.1f, 92f, "Paravent"); XHung(Side.West, 7.5f, 13.8f, 0.5f, "s_pateres", "Blouses"); XWall(Side.North, 15f, 11.2f, "s_painted_wooden_shelves", "Étagère");
            // Médecin adjoint, laboratoire, pharmacie
            XWall(Side.North, 15f, 63.6f, "s_pese", "Pèse-personne"); XFloor("s_paravent", 61.9f, 12.4f, 85f, "Paravent"); XTop("s_book_encyclopedia_set_01", 64.5f, 13.55f, 90f, "Dossiers", 0.8f); XHung(Side.South, 10f, 63.9f, 0.5f, "s_pateres", "Blouses");
            XTop("s_vintage_microscope", 68.5f, 13.4f, 250f, "Microscope"); XTop("s_jug_01", 69.7f, 13.35f, 10f, "Broc", 0.7f); XFloor("s_folding_wooden_stool", 68.5f, 12.4f, 70f, "Tabouret"); XWall(Side.North, 15f, 67.7f, "s_painted_wooden_cabinet", "Armoire à flacons"); XTop("s_chemistry_set", 67.7f, 14.6f, 0f, "Verrerie", 0.8f); XWall(Side.West, 65f, 14f, "s_metal_trash_can", "Poubelles", true);
            XWall(Side.North, 10f, 67.6f, "s_painted_wooden_cabinet", "Comptoir de la pharmacie"); XTop("s_jug_01", 67.3f, 9.6f, 60f, "Broc", 0.7f); XTop("s_linge", 67.9f, 9.6f, 0f, "Compresses", 0.6f);
            // Médecin-chef, chambre noire
            XWall(Side.East, 70f, 5.6f, "s_GothicCommode_01", "Commode"); XTop("s_marble_bust_01", 69.6f, 5.6f, 270f, "Buste"); XWall(Side.South, 0f, 66.8f, "s_painted_wooden_sofa", "Canapé du médecin-chef"); XTop("s_book_encyclopedia_set_01", 67f, 2.7f, 90f, "Traités de médecine", 0.8f);
            XWall(Side.South, 0f, 69.3f, "s_potted_plant_04", "Plante"); XWall(Side.West, 62.5f, 5f, "s_wooden_bookshelf_worn", "Bibliothèque"); XWall(Side.North, 7.5f, 67f, "s_pese", "Pèse-personne");
            XTop("s_wooden_bowl_01", 60.4f, 1.6f, 0f, "Cuvette"); XWall(Side.West, 60f, 3.6f, "s_metal_toolbox", "Boîte à plaques");
            // Économe, cuisine
            XTop("s_book_encyclopedia_set_01", 54.4f, 20.3f, 0f, "Registres", 0.8f); XWall(Side.West, 50f, 21f, "s_wooden_bookshelf_worn", "Bibliothèque"); XFloor("s_WoodenChair_01", 53.9f, 21.3f, 0f, "Chaise de l'économe"); XWall(Side.East, 60f, 21.2f, "s_vintage_suitcase", "Valises"); XWall(Side.South, 17.5f, 57.4f, "s_GothicCommode_01", "Commode"); XWall(Side.South, 17.5f, 51.2f, "s_metal_trash_can", "Poubelles");
            XTop("s_brass_pot_02", 54.6f, 26.4f, 10f, "Marmite"); XTop("s_brass_pan_01", 55.9f, 26.9f, 60f, "Poêle"); XTop("s_pot_enamel_01", 54f, 26.8f, 0f, "Casserole");
            XTop("s_wooden_cutting_board", 51.6f, 26.6f, 95f, "Planche"); XTop("s_wooden_bowl_01", 51.6f, 25.4f, 0f, "Saladier"); XTop("s_wooden_bowl_01", 58.2f, 26.7f, 30f, "Saladier"); XTop("s_wooden_cutting_board", 58.2f, 25.4f, 80f, "Planche");
            XWall(Side.East, 60f, 25.6f, "s_wine_barrel_01", "Tonneau"); XWall(Side.East, 60f, 26.6f, "s_wine_barrel_01", "Tonneau"); XWall(Side.South, 22.5f, 53.3f, "s_painted_wooden_cabinet", "Buffet"); XTop("s_tea_set_01", 53.3f, 22.9f, 0f, "Service", 0.9f);
            XWall(Side.West, 50f, 28.7f, "s_wooden_broom", "Balai"); XFloor("s_wooden_stool_02", 53f, 27.2f, 40f, "Tabouret"); XWall(Side.West, 50f, 25.6f, "s_wooden_crate_01", "Caisse"); XWall(Side.North, 30f, 51.6f, "s_wicker_basket_02", "Panier");
            // Repas du personnel, boulangerie, buanderie
            XTop("s_tea_set_01", 57.2f, 32.4f, 0f, "Couverts"); XWall(Side.East, 60f, 32.6f, "s_painted_wooden_sofa", "Canapé"); XWall(Side.West, 50f, 33f, "s_vintage_cabinet_01", "Vaisselier"); XHung(Side.North, 35f, 53f, 0.5f, "s_pateres", "Blouses"); XWall(Side.North, 35f, 51.4f, "s_potted_plant_04", "Plante"); XWall(Side.North, 35f, 57.6f, "s_painted_wooden_cabinet", "Buffet"); XFloor("s_standing_chalkboard_01", 54.2f, 33.8f, 160f, "Tableau de service");
            XWall(Side.South, 35f, 51.2f, "s_wine_barrel_01", "Tonneau de farine"); XWall(Side.South, 35f, 52.1f, "s_wine_barrel_01", "Tonneau de farine"); XTop("s_wooden_bowl_01", 53.6f, 38f, 0f, "Pétrissée"); XTop("s_wooden_cutting_board", 54.4f, 38.1f, 10f, "Planche"); XWall(Side.South, 35f, 57f, "s_steel_frame_shelves_01", "Étagère à pain"); XWall(Side.North, 40f, 52.4f, "s_wooden_broom", "Balai"); XFloor("s_wooden_stool_02", 53.1f, 36.6f, 25f, "Tabouret"); XWall(Side.North, 40f, 51.2f, "s_wicker_basket_01", "Panier à pain");
            foreach (var (x, z) in new[] { (64.4f, 38.8f), (61.9f, 39.5f), (63.9f, 38.2f) }) XFloor("s_sac", x, z, x * 90f, "Sac de linge"); XWall(Side.North, 40f, 63.1f, "s_WoodenTable_01", "Table à repasser"); XTop("s_linge", 62.8f, 39.5f, 0f, "Draps pliés"); XTop("s_linge", 63.4f, 39.5f, 5f, "Draps pliés");
            XWall(Side.West, 60f, 36.4f, "s_steel_frame_shelves_01", "Étagère à linge"); XWall(Side.East, 65f, 39.4f, "s_wicker_basket_01", "Panier à linge"); XWall(Side.South, 30f, 63.4f, "s_wooden_broom", "Balai"); XWall(Side.South, 30f, 64.4f, "s_wicker_basket_02", "Panier"); XWall(Side.West, 60f, 33.6f, "s_industrial_storage_cart", "Chariot à linge");
            Report();
        }

        static void LifeWing()
        {
            for (int i = 0; i < 6; i++) ChamberLife(25f + 5f * i, 6 - i);
            // Vestiaire de la galerie : manteaux et bagages de ceux qui ne sont pas repartis
            XHung(Side.South, 5f, 23.8f, 0.5f, "s_pateres", "Manteaux");
            // Réserve de l'aile
            XWall(Side.West, 32.5f, 13.6f, "s_WoodenTable_01", "Table à linge"); XTop("s_linge", 33f, 13.4f, 80f, "Draps pliés"); XTop("s_linge", 33f, 14f, 95f, "Draps pliés"); XWall(Side.West, 32.5f, 12.2f, "s_sac", "Sac de linge"); XWall(Side.North, 15f, 34.6f, "s_vintage_crutches_01", "Béquilles"); XWall(Side.East, 37.5f, 11.4f, "s_metal_toolbox", "Boîte à outils"); XWall(Side.West, 32.5f, 14.6f, "s_wooden_broom", "Balai");
            // Couloir ouest : contre le mur des fenêtres
            foreach (var (m, x, l) in new[] { ("s_vintage_crutches_01", 29.4f, "Béquilles"), ("s_sac", 34.2f, "Sac de linge"), ("s_painted_wooden_bench", 36.4f, "Banc du couloir") }) XWall(Side.North, 10f, x, m, l);
            // Galerie de cure : entre les lits, une tablette et son broc ; le milieu reste libre
            for (int i = 0; i < 8; i++) { float x = 2.3f + i * 2.4f; XWall(Side.North, 10f, x, "s_side_table_01", "Tablette"); XTop(i % 2 == 0 ? "s_jug_01" : "s_wooden_bowl_01", x, 9.6f, i * 50f, "Broc", 0.8f); }
            Report();
        }

        static void LifeUpper()
        {
            // Grande salle : les jeux, la lecture, le thé
            XFloor("s_wooden_table_02", 54.3f, 8f, 20f, "Table de jeu"); XTop("s_chess_set", 54.3f, 8f, 20f, "Partie d'échecs"); XFloor("s_WoodenChair_01", 53.2f, 7.7f, 285f, "Chaise"); XFloor("s_WoodenChair_01", 55.4f, 8.4f, 105f, "Chaise renversée");
            XWall(Side.East, 60f, 11.2f, "s_painted_wooden_sofa", "Canapé"); XWall(Side.West, 50f, 11.2f, "s_wooden_bookshelf_worn", "Bibliothèque"); XWall(Side.West, 50f, 1.2f, "s_GothicCommode_01", "Commode"); XTop("s_marble_bust_01", 50.4f, 1.2f, 90f, "Buste"); XFloor("s_side_table_01", 58.3f, 8.5f, 0f, "Guéridon");
            XFloor("s_side_table_01", 54.2f, 3.2f, 10f, "Guéridon"); XTop("s_tea_set_01", 54.2f, 3.2f, 10f, "Service à thé", 0.55f); XFloor("s_potted_plant_04", 59.3f, 6.6f, 50f, "Plante"); XFloor("s_wheelchair_01", 54f, 12.9f, 140f, "Fauteuil roulant");
            XWall(Side.North, 15f, 51f, "s_painted_wooden_cabinet", "Buffet"); XTop("s_mantel_clock_01", 51f, 14.6f, 0f, "Pendule"); XWall(Side.North, 15f, 56.6f, "s_standing_chalkboard_01", "Programme du jour");
            // Réfectoire : le couvert, les buffets contre les murs
            foreach (float z in new[] { 19f, 24f, 29f })
                foreach (float x in new[] { 52.3f, 57.7f }) { XTop("s_tea_set_01", x + 0.1f, z + 0.35f, 0f, "Couverts", 0.8f); XTop("s_wooden_bowl_01", x - 0.4f, z - 0.3f, z * 9f, "Bol"); XTop("s_jug_01", x + 0.45f, z - 0.35f, x * 7f, "Broc"); }
            foreach (var (side, wall, z) in new[] { (Side.West, 50f, 21.5f), (Side.East, 60f, 26.5f), (Side.West, 50f, 31.5f) }) XWall(side, wall, z, "s_painted_wooden_cabinet", "Buffet");
            XWall(Side.East, 60f, 16.4f, "s_vintage_cabinet_01", "Vaisselier"); XFloor("s_standing_chalkboard_01", 51.3f, 16.6f, 40f, "Menu"); XWall(Side.South, 15f, 57.6f, "s_industrial_storage_cart", "Chariot de service"); XWall(Side.North, 35f, 58.8f, "s_potted_plant_04", "Plante"); XWall(Side.North, 35f, 51.2f, "s_potted_plant_04", "Plante"); XFloor("s_wheelchair_01", 55f, 21.4f, 200f, "Fauteuil roulant");
            // Palier
            XWall(Side.South, 5f, 43.6f, "s_potted_plant_04", "Plante"); XWall(Side.South, 5f, 48.4f, "s_vintage_suitcase", "Valises");
            Report();
        }

        static void LifeBasement()
        {
            // Bains des femmes (x 60..70, z 10..15) : paravents entre les baignoires, caillebotis devant, linge propre et peignoirs
            foreach (float x in new[] { 62.3f, 64.5f, 66.7f }) XFloor("s_paravent", x, 14.05f, 90f, "Paravent");
            foreach (float x in new[] { 61.2f, 63.4f, 65.6f, 67.8f }) XFloor("s_caillebotis", x, 12.6f, x % 1f * 10f - 5f, "Caillebotis");
            XFloor("s_folding_wooden_stool", 64.5f, 12.75f, 10f, "Tabouret"); XTop("s_linge", 64.5f, 12.75f, 5f, "Serviettes pliées", 0.75f); XFloor("s_wooden_stool_02", 66.65f, 12.7f, 80f, "Tabouret");
            XHung(Side.South, 10f, 67.6f, 0.5f, "s_pateres", "Peignoirs"); XHung(Side.East, 70f, 11.5f, 0.6f, "s_serviettes", "Serviettes"); XHung(Side.South, 10f, 65f, 0.6f, "s_serviettes", "Serviettes");
            XWall(Side.West, 60f, 11.9f, "sink", "Lavabo"); XHung(Side.West, 60f, 11.9f, 1.3f, "s_ornate_mirror_01", "Miroir"); XWall(Side.South, 10f, 69.3f, "s_pese", "Pèse-personne"); XWall(Side.South, 10f, 66f, "s_wicker_basket_01", "Panier à linge");
            XFloor("s_sac", 61.4f, 11.2f, 20f, "Sac de linge"); XWall(Side.South, 10f, 64.4f, "s_wooden_bucket_01", "Seau"); XTop("s_jug_01", 60.35f, 12.05f, 100f, "Broc", 0.8f);
            // Douches (z 7,5..10)
            foreach (float x in new[] { 67.3f }) XWall(Side.North, 10f, x, "shower", "Douche");
            XHung(Side.South, 7.5f, 68.4f, 0.5f, "s_pateres", "Peignoirs"); XHung(Side.South, 7.5f, 63.6f, 0.6f, "s_serviettes", "Serviettes"); XWall(Side.South, 7.5f, 62f, "s_wooden_bucket_01", "Seau"); XWall(Side.South, 7.5f, 67.1f, "s_wooden_broom", "Balai");
            // Bains des hommes (z 0..7,5) : les bancs et le chariot au milieu
            foreach (float x in new[] { 62.2f, 64.2f, 66.2f, 68.2f }) XFloor("s_paravent", x, 0.98f, 90f, "Paravent"); foreach (float x in new[] { 63.2f, 65.2f, 67.2f, 69.2f }) XFloor("s_caillebotis", x, 2.25f, x * 3f % 8f - 4f, "Caillebotis");
            XFloor("s_painted_wooden_bench", 63.6f, 4.55f, 0f, "Banc"); XFloor("s_industrial_storage_cart", 68.6f, 6.1f, 90f, "Chariot à linge"); XFloor("s_sac", 66.6f, 5.3f, 10f, "Sac de linge"); XFloor("s_wheelchair_01", 62f, 5.8f, 130f, "Fauteuil roulant");
            XTop("s_linge", 63.2f, 4.5f, 0f, "Serviettes pliées", 0.8f); XHung(Side.North, 7.5f, 62.2f, 0.5f, "s_pateres", "Peignoirs"); XHung(Side.North, 7.5f, 64.04f, 0.6f, "s_serviettes", "Serviettes"); XWall(Side.North, 7.5f, 67.3f, "s_painted_wooden_bench", "Banc");
            foreach (float z in new[] { 3.6f, 5.2f }) { XWall(Side.East, 70f, z, "sink", "Lavabo"); XHung(Side.East, 70f, z, 1.3f, "s_ornate_mirror_01", "Miroir"); } XWall(Side.West, 60f, 5.4f, "s_pese", "Pèse-personne"); XWall(Side.West, 60f, 6.7f, "s_wicker_basket_01", "Panier à linge");
            // Étuves et séchoir : linge sale d'un côté, propre de l'autre
            foreach (var (x, z) in new[] { (50.6f, 5.6f), (51.35f, 5.3f), (50.7f, 4.85f) }) XFloor("s_sac", x, z, z * 80f, "Sac de linge sale"); XWall(Side.South, 0f, 53f, "s_WoodenTable_01", "Table de tri"); XTop("s_linge", 53f, 0.6f, 10f, "Linge"); XHung(Side.West, 50f, 1.2f, 0.5f, "s_pateres", "Tabliers"); XWall(Side.North, 7.5f, 53.4f, "s_wooden_broom", "Balai");
            XWall(Side.North, 7.5f, 57.2f, "s_WoodenTable_01", "Table de pliage"); XTop("s_linge", 56.8f, 7f, 5f, "Draps pliés"); XTop("s_linge", 57.6f, 7f, -5f, "Draps pliés"); XWall(Side.South, 0f, 58.8f, "s_wicker_basket_01", "Panier à linge"); XWall(Side.East, 60f, 1.2f, "s_wicker_basket_02", "Panier"); XWall(Side.South, 0f, 57.2f, "s_sac", "Sac de linge");
            // Autopsie
            XFloor("bed_A_empty", 52.8f, 23.2f, 80f, "Brancard"); XFloor("s_paravent", 56.6f, 23f, 10f, "Paravent"); XWall(Side.North, 25f, 54.6f, "s_pese", "Balance"); XHung(Side.East, 60f, 20.4f, 0.5f, "s_pateres", "Tabliers"); XWall(Side.South, 15f, 56.4f, "locker_A", "Armoire à instruments"); XWall(Side.South, 15f, 58f, "locker_A", "Armoire à instruments"); XFloor("s_standing_chalkboard_01", 53.4f, 18.4f, 60f, "Tableau des pesées"); XFloor("s_wooden_bucket_01", 54.3f, 19.4f, 0f, "Seau"); XWall(Side.South, 15f, 51.2f, "s_sac", "Sac");
            // Hall bas : on y a entassé ce dont on n'avait plus besoin
            XWall(Side.North, 15f, 56.2f, "s_wine_barrel_01", "Tonneau"); XWall(Side.East, 60f, 12.6f, "s_old_bed_frame", "Lit démonté"); XWall(Side.South, 7.5f, 57f, "s_wooden_crate_01", "Caisse"); XWall(Side.South, 7.5f, 54.6f, "s_vintage_suitcase", "Valises"); XWall(Side.West, 50f, 14f, "s_vintage_crutches_01", "Béquilles"); XFloor("s_metal_trash_can", 56.8f, 12.2f, 80f, "Poubelles");
            // Tunnel et monte-charge
            foreach (var (m, x, l) in new[] { ("s_wine_barrel_01", 16.6f, "Tonneau"), ("s_rusted_spade_01", 15f, "Pelle"), ("s_wooden_crate_01", 19.4f, "Caisse"), ("s_metal_toolbox", 23f, "Boîte à outils"), ("s_vintage_suitcase", 29f, "Valises"), ("s_wine_barrel_01", 35.6f, "Tonneau"), ("s_sac", 37f, "Sac") }) XWall(Side.South, 7.5f, x, m, l);
            XWall(Side.North, 12.5f, 8.4f, "s_wooden_crate_01", "Caisse"); XWall(Side.North, 12.5f, 9.6f, "s_wine_barrel_01", "Tonneau"); XWall(Side.East, 12.5f, 6.2f, "s_metal_toolbox", "Boîte à outils"); XWall(Side.South, 5f, 10.4f, "s_wooden_crate_01", "Caisse"); XWall(Side.South, 5f, 6.4f, "s_Barrel_01", "Fût"); XWall(Side.East, 12.5f, 11.6f, "s_rusted_spade_01", "Pelle");
            // Chaufferie : contre les murs, l'arène reste libre
            XWall(Side.East, 70f, 44f, "s_rusted_spade_01", "Pelle à charbon"); XWall(Side.East, 70f, 45f, "s_metal_toolbox", "Boîte à outils"); XWall(Side.West, 60f, 43.6f, "s_Barrel_01", "Fût"); XWall(Side.West, 60f, 44.6f, "s_Barrel_01", "Fût"); XWall(Side.South, 40f, 68.6f, "s_wooden_crate_01", "Caisse"); XWall(Side.South, 40f, 66.6f, "s_metal_trash_can", "Bacs à cendres");
            Report();
        }
    }
}
