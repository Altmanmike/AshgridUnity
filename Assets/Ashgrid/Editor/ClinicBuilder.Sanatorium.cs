using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using DoorDef = Ashgrid.EditorTools.HospitalBuilder.DoorDef;
using Room = Ashgrid.EditorTools.HospitalBuilder.Room;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Construit le sanatorium de Haute-Veille (niveau 3), d'après le vrai plan de Romanäs (Suède, vers 1907) : voir docs/NIVEAU3.md.
    /// Trois niveaux empilés pour de vrai (5,5 m d'un sol à l'autre), reliés par l'escalier du pack ; une aile ouest tournée de 15°.
    /// Il se sert des outils de la clinique (poser un meuble, contrôler les passages…). Scène : Assets/Ashgrid/Scenes/Sanatorium.unity.
    /// </summary>
    public static partial class ClinicBuilder
    {
        public const string SanaPath = "Assets/Ashgrid/Scenes/Sanatorium.unity";
        public const float SanaGap = 5.5f, WingAngle = 15f;
        /// <summary>Le coude du couloir : l'aile ouest tourne autour de ce point.</summary>
        public static readonly Vector3 Elbow = new(0f, 0f, 7.5f), WingElbow = new(55f, 0f, 7.5f);
        public static Vector3 FromWing(float x, float z) => Elbow + Quaternion.Euler(0f, WingAngle, 0f) * (new Vector3(x, 0f, z) - WingElbow);

        static readonly string[] SanaGround =
        {
            "....................GGGGUU..",   // z 37,5
            "....................GGGGUU..",
            "....................RRRRUU..",
            "....................RRRRUU..",
            "....................CCCC....",
            "....................CCCC....",
            "....................CCCC....",
            "....................EEEE....",
            "....................EEEE....",
            "....................WWWW....",
            "OOLNN...............HHHHJJBB",
            "OOLNN...............HHHHJJBB",
            "AAAAAAAAAAAAAAAAVVVVHHHHKKYY",   // z 7,5
            "88776655443322PPVVVVHHHHXMMM",
            "88776655443322PP....HHHHXMMM",
            "....................HHHHXMMM",   // z 0
        };
        static readonly string[] SanaUpper =
        {
            "............................",
            "............................",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................FFFF....",
            "....................SSSS....",
            "....................SSSS....",
            "................VVVVSSSS....",
            "................VVVVSSSS....",
            "....................SSSS....",
            "....................SSSS....",
        };
        static readonly string[] SanaBasement =
        {
            "........................CCCC",   // z 50
            "........................CCCC",
            "........................CCCC",
            "........................CCCC",
            "........................CCCC",
            "........................P...",
            "........................P...",
            "........................P...",
            "........................P...",
            "........................P...",
            "........................P...",
            "....................QQQQP...",
            "....................QQQQP...",
            "....................QQQQP...",
            "....................QQQQ....",
            "....................HHHHFFFF",
            "..ZZZ...............HHHHFFFF",
            "..ZZZTTTTTTTTTTTDDDDHHHHIIII",   // z 7,5
            "..ZZZ...............EESSNNNN",
            "....................EESSNNNN",
            "....................EESSNNNN",
        };
        static readonly string[] SanaWing =
        {
            "...........XXRR.......",
            "...........XXRR.......",
            "GGGGGGGGGVAAAAAAAAAAAJ",   // z 7,5
            "GGGGGGGGGV445566778899",
            "..........445566778899",
            "......................",
        };

        static Room Z(string name, string skin, string floor = "floorPlane", string wall = "wallA", GridLight.Mode light = GridLight.Mode.Steady, string vault = null, bool tall = false, string zone = "secours", string lamp = "lampe_sana") =>
            new() { name = name, skin = skin, floor = floor, wall = wall, zone = zone, light = light, lamp = lamp, vault = vault, tall = tall };

        static readonly Dictionary<char, Room> SanaGroundRooms = new()
        {
            { 'A', Z("Couloir est", "couloir", light: GridLight.Mode.Buzz, vault: "x") },
            { 'V', Z("Vestibule", "hall") }, { 'H', Z("Grand hall", "hall") },
            { 'K', Z("Couloir médical", "couloir", light: GridLight.Mode.Dying) }, { 'J', Z("Médecin adjoint", "soin") }, { 'B', Z("Laboratoire", "carrele", light: GridLight.Mode.Buzz) },
            { 'Y', Z("Pharmacie", "carrele", light: GridLight.Mode.Dying) }, { 'M', Z("Cabinet du médecin-chef", "chambre") }, { 'X', Z("Chambre noire", "soin", light: GridLight.Mode.Dead) },
            { 'O', Z("Office", "service", light: GridLight.Mode.Dying) }, { 'L', Z("Lave-bassins", "carrele", light: GridLight.Mode.Dead) }, { 'N', Z("Infirmière de nuit", "soin", light: GridLight.Mode.Buzz) },
            { 'P', Z("Petit salon", "chambre") },
            { '8', Z("Chambre 8", "chambre", light: GridLight.Mode.Dead) }, { '7', Z("Chambre 7", "chambre", light: GridLight.Mode.Dying) }, { '6', Z("Chambre 6", "chambre") },
            { '5', Z("Chambre 5", "chambre", light: GridLight.Mode.Dead) }, { '4', Z("Chambre 4", "chambre", light: GridLight.Mode.Buzz) }, { '3', Z("Chambre 3", "chambre") }, { '2', Z("Chambre 2", "chambre", light: GridLight.Mode.Dying) },
            { 'W', Z("Passage", "service", light: GridLight.Mode.Dying) }, { 'E', Z("Bureau de l'économe", "soin", light: GridLight.Mode.Buzz) }, { 'C', Z("Cuisine", "cuisine", light: GridLight.Mode.Buzz) },
            { 'R', Z("Repas du personnel", "service", light: GridLight.Mode.Dying) }, { 'G', Z("Boulangerie", "cuisine", light: GridLight.Mode.Dead) }, { 'U', Z("Buanderie", "cuisine", light: GridLight.Mode.Buzz) },
        };
        static readonly Dictionary<char, Room> SanaUpperRooms = new()
        {
            { 'V', Z("Palier", "hall", light: GridLight.Mode.Buzz) }, { 'S', Z("Grande salle", "salle") }, { 'F', Z("Réfectoire", "salle", light: GridLight.Mode.Dying) },
        };
        static readonly Dictionary<char, Room> SanaBasementRooms = new()
        {
            { 'Z', Z("Monte-charge", "cave", light: GridLight.Mode.Buzz) }, { 'T', Z("Tunnel Corvane", "cave", light: GridLight.Mode.Dying, vault: "x") }, { 'D', Z("Bas de l'escalier", "cave") },
            { 'H', Z("Hall bas", "cave", light: GridLight.Mode.Buzz) }, { 'E', Z("Étuves", "carrele", light: GridLight.Mode.Buzz) }, { 'S', Z("Séchoir", "service", light: GridLight.Mode.Dying) },
            { 'F', Z("Bains des femmes", "carrele", light: GridLight.Mode.Dying) }, { 'I', Z("Douches", "carrele", light: GridLight.Mode.Dead) }, { 'N', Z("Bains des hommes", "carrele", light: GridLight.Mode.Buzz) },
            { 'Q', Z("Salle d'autopsie", "carrele") }, { 'P', Z("Couloir des tuyaux", "cave", light: GridLight.Mode.Dying, vault: "z") }, { 'C', Z("Chaufferie", "chaufferie", tall: true, zone: "chaufferie", light: GridLight.Mode.Buzz) },
        };
        static readonly Dictionary<char, Room> SanaWingRooms = new()
        {
            { 'A', Z("Couloir ouest", "couloir", light: GridLight.Mode.Dying, vault: "x") }, { 'J', Z("Coude du couloir", "couloir", light: GridLight.Mode.Buzz, vault: "x") },
            { 'V', Z("Vestiaire de la galerie", "service", light: GridLight.Mode.Dying) }, { 'G', Z("Galerie de cure", "galerie", light: GridLight.Mode.Dead) },
            { 'X', Z("Escalier effondré", "service", light: GridLight.Mode.Dead) }, { 'R', Z("Réserve de l'aile", "service", light: GridLight.Mode.Buzz) },
            { '4', Z("Chambre 14", "chambre", light: GridLight.Mode.Dead) }, { '5', Z("Chambre 13", "chambre", light: GridLight.Mode.Dying) }, { '6', Z("Chambre 12", "chambre") },
            { '7', Z("Chambre 11", "chambre", light: GridLight.Mode.Dead) }, { '8', Z("Chambre 10", "chambre", light: GridLight.Mode.Dying) }, { '9', Z("Chambre 9", "chambre", light: GridLight.Mode.Dead) },
        };

        // --- portes -------------------------------------------------------------------------------------
        static DoorDef D(int c, int r, string set = "Porte_A", bool side = false, string item = null, string locked = null) => new() { c = c, r = r, set = set, side = side, item = item, locked = locked };

        static readonly DoorDef DarkDoor = D(24, 14, "Porte_B", true);
        static readonly DoorDef[] SanaGroundDoors =
        {
            D(-1, 12, "Libre", true), D(15, 12, "Libre", true), D(19, 12, "Libre", true), D(19, 13, "Libre", true), D(18, 11, "Libre"), D(17, 13, "Libre"), D(23, 12, "Libre", true),
            D(0, 12), D(2, 12), D(4, 12), D(6, 12), D(8, 12), D(10, 12), D(12, 12), D(14, 12), D(1, 11), D(2, 11, "Porte_B"), D(3, 11),
            D(24, 11), D(26, 11, "Porte_B"), D(25, 12, "Porte_B", true), D(25, 12), DarkDoor,
            D(21, 9, "Porte_double"), D(21, 8), D(22, 6, "Porte_double"), D(21, 3), D(22, 1, "Porte_B"), D(23, 0, "Porte_A", true),
        };
        static readonly DoorDef RefectoryDoor = D(21, 9, "Porte_double");
        static readonly DoorDef HallDoor = D(19, 12, "Porte_double", true, "hall_key", "Une double porte de chêne. « Grande salle ». Fermée à clé.");
        static readonly DoorDef[] SanaUpperDoors = { D(18, 11, "Libre"), HallDoor, RefectoryDoor };
        static readonly DoorDef AutopsyPipeDoor = D(23, 13, "Porte_A", true), BoilerDoor = D(24, 4, "Porte_double"), BathDoor = D(23, 17, "Porte_B", true);
        static readonly DoorDef[] SanaBasementDoors =
        {
            D(4, 17, "Libre", true), D(15, 17, "Libre", true), D(19, 17, "Libre", true), D(18, 16, "Libre"),
            D(20, 17, "Porte_B"), BathDoor, D(25, 16), D(26, 17), D(23, 19, "Porte_A", true), D(21, 14, "Porte_double"), AutopsyPipeDoor, BoilerDoor,
        };
        static readonly DoorDef WingDoor = D(20, 2, "Porte_double", true), GalleryDoor = D(8, 2, "Porte_double", true);
        static readonly DoorDef[] SanaWingDoors =
        {
            D(21, 2, "Libre", true), WingDoor, GalleryDoor, D(9, 2, "Porte_A", true), D(13, 1),
            D(10, 2), D(12, 2), D(14, 2), D(16, 2), D(18, 2), D(20, 2),
            D(0, 3, "Libre"), D(1, 3, "Libre"), D(2, 3, "Libre"), D(3, 3, "Libre"), D(4, 3, "Libre"), D(5, 3, "Libre"), D(6, 3, "Libre"), D(7, 3, "Libre"), D(8, 3, "Libre"),
        };

        // --- fenêtres et murs particuliers ------------------------------------------------------------------
        static Dictionary<(int, int, int, int), string> Panes(params (int c, int r, int dc, int dr)[] at) => at.ToDictionary(a => a, a => "s_mur_fenetre");
        static readonly Dictionary<(int, int, int, int), string> SanaGroundWalls = Panes(
            (6, 12, 0, -1), (8, 12, 0, -1), (10, 12, 0, -1), (12, 12, 0, -1), (14, 12, 0, -1), (16, 12, 0, -1),
            (1, 14, 0, 1), (3, 14, 0, 1), (5, 14, 0, 1), (7, 14, 0, 1), (9, 14, 0, 1), (11, 14, 0, 1), (13, 14, 0, 1), (14, 14, 0, 1), (15, 14, 0, 1),
            (0, 10, 0, -1), (3, 10, 0, -1), (20, 15, 0, 1), (21, 15, 0, 1), (22, 15, 0, 1), (23, 15, 0, 1), (26, 15, 0, 1), (27, 14, 1, 0), (27, 10, 1, 0), (24, 10, 0, -1), (27, 10, 0, -1),
            (20, 7, -1, 0), (20, 5, -1, 0), (20, 4, -1, 0), (23, 5, 1, 0), (23, 6, 1, 0), (20, 2, -1, 0), (20, 0, -1, 0), (21, 0, 0, -1), (25, 1, 1, 0), (25, 3, 1, 0));
        static readonly Dictionary<(int, int, int, int), string> SanaUpperWalls = Panes(
            (16, 13, 0, 1), (17, 13, 0, 1), (18, 13, 0, 1), (16, 12, 0, -1), (20, 15, 0, 1), (23, 15, 0, 1),
            (20, 8, -1, 0), (20, 7, -1, 0), (20, 5, -1, 0), (20, 4, -1, 0), (23, 8, 1, 0), (23, 7, 1, 0), (23, 5, 1, 0), (23, 4, 1, 0), (21, 2, 0, -1), (22, 2, 0, -1))
            .Concat(new[] { (20, 14, -1, 0), (21, 15, 0, 1), (22, 15, 0, 1), (23, 14, 1, 0), (23, 11, 1, 0) }.ToDictionary(a => a, a => "s_mur_fenetre_b")).ToDictionary(k => k.Key, k => k.Value);   // celles-là s'ouvrent
        static readonly Dictionary<(int, int, int, int), string> SanaBasementWalls = new()
        {
            { (2, 17, -1, 0), "wall_elevator" }, { (26, 0, 0, -1), "wall_elevator" },
            { (20, 14, -1, 0), "wall_morgue" }, { (20, 12, -1, 0), "wall_morgue" }, { (20, 13, -1, 0), "wall_morgue" },
        };
        static readonly Dictionary<(int, int, int, int), string> SanaWingWalls = Panes(
            (10, 2, 0, -1), (15, 2, 0, -1), (17, 2, 0, -1), (19, 2, 0, -1), (11, 4, 0, 1), (13, 4, 0, 1), (15, 4, 0, 1), (17, 4, 0, 1), (19, 4, 0, 1), (21, 4, 0, 1), (13, 0, 0, -1));

        // --- habillage -------------------------------------------------------------------------------------

        /// <summary>Habille un morceau du pack selon la pièce : enduit, bas de mur, sol, plafond.</summary>
        static void SanaDress(GameObject go, Room room)
        {
            Material S(string name, string color, float m, float shade = 1f, string rest = null) => SanatoriumFactory.Surface(name, color, rest ?? color, m, new Color(shade, shade, shade));
            Material Peel(string c, float shade = 1f) => S("peint_" + c, "peel_" + c, 2.4f, shade, "peeling_painted_wall");
            var boards = S("lattes", "distressed_painted_planks", 1.6f, 0.72f);
            Material plaster = null, dado = null, floor = null, ceiling = Peel("creme", 0.75f);
            switch (room.skin)
            {
                case "hall": plaster = Peel("creme"); dado = boards; floor = S("parquet", "herringbone_parquet", 1.6f, 0.6f); break;
                case "salle": plaster = Peel("creme"); dado = S("boiserie", "dark_wooden_planks", 1.5f, 0.8f); floor = S("plancher", "old_wood_floor", 1.8f, 0.85f); break;
                case "couloir": plaster = Peel("creme"); dado = Peel("vert"); floor = S("plancher", "old_wood_floor", 1.8f, 0.85f); break;
                case "chambre": plaster = S("papier_peint", "decrepit_wallpaper", 2.2f, 1f); dado = boards; floor = S("plancher", "old_wood_floor", 1.8f, 0.85f); break;
                case "soin": plaster = Peel("vert"); dado = Peel("gris"); floor = S("plancher", "old_wood_floor", 1.8f, 0.85f); break;
                case "carrele": plaster = Peel("gris"); break;                                            // la faïence et le carrelage du pack
                case "cuisine": plaster = S("enduit_use", "damaged_plaster", 2.6f, 0.8f); floor = S("tomettes", "terracotta_floor_tiles", 1.5f, 0.7f); break;
                case "service": plaster = Peel("vert", 0.8f); dado = Peel("creme", 0.6f); floor = S("tomettes", "terracotta_floor_tiles", 1.5f, 0.7f); break;
                case "cave": plaster = S("enduit_use", "damaged_plaster", 2.6f, 0.8f); dado = S("brique", "brick_wall_10", 1.6f, 0.9f); floor = S("beton", "concrete_floor_damaged_01", 3f, 0.8f); ceiling = floor; break;
                case "chaufferie": plaster = S("brique_rouge", "broken_brick_wall", 2.4f, 0.6f); dado = S("brique", "brick_wall_10", 1.6f, 0.9f); floor = S("beton", "concrete_floor_damaged_01", 3f, 0.8f); ceiling = floor; break;
                case "galerie": plaster = S("bardage", "dark_wooden_planks", 1.5f, 0.8f); dado = plaster; floor = S("plancher", "old_wood_floor", 1.8f, 0.85f); ceiling = plaster; break;
            }
            bool top = go.name.StartsWith("Plafond") || go.name.StartsWith("roundCeiling");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? m
                    : top ? ceiling
                    : m.name.StartsWith("plasterWall") ? plaster ?? m
                    : m.name.StartsWith("tiles_A") ? dado ?? (m.name == "tiles_A" ? m : FaienceMat)
                    : m.name.StartsWith("edgesAndBars") && room.skin is not ("cave" or "chaufferie" or "carrele") ? Trim
                    : m.name.StartsWith("floorTiles") || m.name.StartsWith("floorRubbery") || m.name.StartsWith("ceiling") ? floor ?? m
                    : m).ToArray();
            if (floor != null && go.TryGetComponent<SurfaceTag>(out var tag)) tag.surface = room.skin is "cave" or "chaufferie" ? SurfaceType.Concrete : room.skin is "cuisine" or "service" ? SurfaceType.Tile : SurfaceType.Wood;
        }

        static Material Trim => PrefabFactory.HdrpMat("Sana_moulure", new Color(0.3f, 0.29f, 0.24f), 0f, 0.35f);
        static Material FaienceMat => SanatoriumFactory.Surface("faience", "interior_tiles", "interior_tiles", 1.2f, new Color(0.7f, 0.72f, 0.7f));

        // =====================================================================================================

        public static void SanaBatch() => Batch(BuildSana);

        [MenuItem("Ashgrid/Scènes/Construire le sanatorium (niveau 3)")]
        public static void BuildSanaMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildSana(); }

        /// <summary>Les petits objets ne projettent plus d'ombre ; murs, sols et plafonds cachent ce qui est derrière eux.</summary>
        static void Lighten(Transform building)
        {
            foreach (var r in building.GetComponentsInChildren<MeshRenderer>())
            {
                var s = r.bounds.size;
                bool fixedPart = r.gameObject.isStatic || GameObjectUtility.GetStaticEditorFlags(r.gameObject) != 0;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && Mathf.Max(s.x, s.y, s.z) < 0.45f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!fixedPart || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.OccludeeStatic;
                bool wall = Mathf.Max(s.x, s.y, s.z) > 2f && r.name != "vitre" && r.sharedMaterials.All(m => m && m.renderQueue < 2400);
                if (wall) f |= StaticEditorFlags.OccluderStatic; else f &= ~StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f);
            }
        }

        public static void BuildSana()
        {
            if (!CharacterFactory.Prefab("Grille")) CharacterFactory.Build();
            if (!WeaponFactory.HandPrefab()) WeaponFactory.Build();
            if (!WeaponFactory.ShotgunPrefab()) WeaponFactory.BuildShotgun();
            ObjectFactory.EnsureBuilt(); SanatoriumFactory.EnsureBuilt(); SoundWiring.EnsureSounds();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = DataImporter.Import();
            SoundWiring.Steps(data.steps);
            Random.InitState(1907);

            var game = new GameObject("Jeu");
            var gm = game.AddComponent<GameManager>();
            gm.tuning = data.tuning; gm.items = data.items; gm.recipes = data.recipes;
            gm.heroes = data.heroes; gm.hero = data.heroes.Length > 0 ? data.heroes[0] : null;
            gm.startInventory = data.startInventory; gm.storages = data.storages; gm.documents = data.documents.Values.ToArray();
            var grid = game.AddComponent<PowerGrid>();
            grid.zones.Add(new PowerGrid.Zone { id = "chaufferie", onAtStart = true });
            var hud = game.AddComponent<HudGui>(); hud.art = data.hud; hud.showTitle = false;
            SoundWiring.Ambience(game, new Vector3(30f, 0f, 12f), 60f, "clinic");
            HospitalBuilder.Atmosphere(game.transform, "Assets/Ashgrid/Settings/Volume_Sanatorium.asset");

            var building = new GameObject("Batiment").transform;
            var living = new GameObject("Vivant").transform;
            HospitalBuilder.Dresser = SanaDress;
            var done = new List<Floor>();
            try
            {
                void Raise(string name, float y, string[] plan, Dictionary<char, Room> rooms, DoorDef[] defs, Dictionary<(int, int, int, int), string> walls, System.Action<DataImporter.Result> fill, bool wing = false)
                {
                    cur = new Floor { name = name, y = y, plan = plan, rooms = rooms, defs = defs };
                    HospitalBuilder.UseLayout(plan, rooms, defs, new HashSet<int>(), walls);
                    Transform Node(string n, Transform p) { var t = new GameObject(n).transform; t.SetParent(p); return t; }
                    cur.fixedRoot = Node(name, building); cur.liveRoot = Node(name, living);
                    HospitalBuilder.Shell(cur.fixedRoot);
                    var dr = Node("Portes", cur.fixedRoot);
                    foreach (var d in defs) if (HospitalBuilder.PlaceDoor(dr, d, data) is { } made) { sanaDoors[(name, d.c, d.r, d.side)] = made; cur.doors[(d.c, d.r)] = made; }
                    cur.furniture = Node("Mobilier", cur.fixedRoot);
                    cur.lights = Node("Lumieres " + name, living);
                    HospitalBuilder.Lights(cur.lights);
                    fill(data);
                    Audit();
                    var rot = Quaternion.Euler(0f, wing ? WingAngle : 0f, 0f);
                    var pos = wing ? FromWing(0f, 0f) + Vector3.up * 0.004f : Vector3.up * y;   // 4 mm : les deux planchers se recouvrent au coude
                    if (wing) foreach (var b in cur.liveRoot.GetComponentsInChildren<Boss>(true)) { var a = b.arena; a.center = FromWing(a.center.x, a.center.z) + Vector3.up * a.center.y; b.arena = a; b.arenaYaw = WingAngle; }
                    foreach (var root in new[] { cur.fixedRoot, cur.liveRoot, cur.lights }) root.SetPositionAndRotation(pos, rot);
                    done.Add(cur);
                }
                sanaDoors.Clear(); calls.Clear();
                Raise("Sous-sol", -SanaGap, SanaBasement, SanaBasementRooms, SanaBasementDoors, SanaBasementWalls, FillSanaBasement);
                Raise("Rez-de-chaussée", 0f, SanaGround, SanaGroundRooms, SanaGroundDoors, SanaGroundWalls, FillSanaGround);
                Raise("Aile ouest", 0f, SanaWing, SanaWingRooms, SanaWingDoors, SanaWingWalls, FillSanaWing, true);
                Raise("Étage", SanaGap, SanaUpper, SanaUpperRooms, SanaUpperDoors, SanaUpperWalls, FillSanaUpper);
            }
            finally { HospitalBuilder.Dresser = null; }
            Stairs(building);
            Outside(building);

            var map = game.AddComponent<LevelMap>();
            map.cell = C;
            map.floors = done.Select(f =>
            {
                var m = HospitalBuilder.MapFloor(f.name, f.y, f.plan, f.rooms, f.defs.Where(d => d.c >= 0 && d.set != "Libre").Select(d => (d, SanaDoor(f.name, d))));
                m.gaps = f.defs.Where(d => d.c < 0 || d.set == "Libre").Select(d => new LevelMap.Way { c = d.c, r = d.r, side = d.side }).ToArray();
                if (f.name == "Aile ouest") { m.origin = FromWing(0f, 0f); m.angle = WingAngle; }
                return m;
            }).ToArray();
            game.AddComponent<RoomLights>().map = map;
            foreach (var storm in Object.FindObjectsByType<StormLightning>().Skip(1)) Object.DestroyImmediate(storm.gameObject);
            foreach (var storm in Object.FindObjectsByType<StormLightning>())
            {
                storm.transform.SetParent(game.transform);
                storm.transform.rotation = Quaternion.Euler(32f, 205f, 0f);   // la lune entre par les fenêtres nord du long couloir
                storm.calm = 2.5f; storm.flash.intensity = 40f;
            }
            var cull = game.AddComponent<FloorCulling>();
            cull.floors = done.Select(f => f.lights.gameObject).ToArray();
            cull.heights = done.Select(f => f.y).ToArray();
            cull.margin = 3.6f;

            var nav = building.gameObject.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children; nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders; nav.agentTypeID = 0;
            nav.overrideVoxelSize = true; nav.voxelSize = 0.06f;
            Physics.SyncTransforms();
            nav.BuildNavMesh();
            const string navPath = "Assets/Ashgrid/Scenes/Sanatorium_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(nav.navMeshData, navPath);

            TestSceneBuilder.BuildPlayer(data, new Vector3(7.6f, -SanaGap, 8.75f));
            HospitalBuilder.RecordPrefabs();
            Lighten(building);
            EditorSceneManager.SaveScene(scene, SanaPath);
            // ce que les murs cachent n'est plus dessiné ; les portes et les fenêtres mobiles n'y comptent pas comme obstacles
            StaticOcclusionCulling.smallestOccluder = 2f; StaticOcclusionCulling.smallestHole = 0.3f; StaticOcclusionCulling.backfaceThreshold = 100f;
            if (!StaticOcclusionCulling.Compute()) Debug.LogError("[Sanatorium] calcul de ce que les murs cachent : échec");
            EditorSceneManager.SaveScene(scene, SanaPath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == SanaPath);
            list.Insert(Mathf.Min(2, list.Count), new EditorBuildSettingsScene(SanaPath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Clinique] {SanaPath} : {Object.FindObjectsByType<Interactable>().Length} objets utilisables, {Object.FindObjectsByType<EnemyBrain>().Length} ennemis, {Object.FindObjectsByType<Light>().Length} lumières, navmesh {(nav.navMeshData ? "ok" : "absente")}");
        }

        static readonly Dictionary<(string, int, int, bool), Door> sanaDoors = new();
        static Door SanaDoor(string floor, DoorDef d) => sanaDoors.TryGetValue((floor, d.c, d.r, d.side), out var x) ? x : null;

        /// <summary>L'escalier de bois en U, du sous-sol à l'étage, au nord du vestibule (x 45 à 47,5) : modèle maison, rampes à part.</summary>
        static void Stairs(Transform parent)
        {
            var go = HospitalBuilder.Put("s_escalier", parent, new Vector3(46.25f, -SanaGap, 10f), 0f, "Escalier");
            SanaDress(go, SanaUpperRooms['V']);
            foreach (float y in new[] { -2.75f, 2.75f, 8.4f })
            {
                var lamp = HospitalBuilder.Put("lampe_sana", parent, new Vector3(46.25f, y + (y > 5f ? 0.85f : 5.2f), 14.4f), 0f, "Suspension (escalier)");
                lamp.GetComponent<GridLight>().mode = y < 0f ? GridLight.Mode.Dying : GridLight.Mode.Buzz;
            }
        }

        /// <summary>L'arche de bois qui couvre la jointure des deux voûtes, là où le couloir tourne.</summary>
        static void Portal(Vector3 at, float yaw)
        {
            foreach (var (x, y, w, h) in new[] { (0f, 3.95f, 3.1f, 1.5f), (-1.3f, 1.6f, 0.34f, 3.2f), (1.3f, 1.6f, 0.34f, 3.2f) })
            {
                var rot = Quaternion.Euler(0f, 90f + yaw, 0f);
                var b = HospitalBuilder.Box(cur.fixedRoot, "Arche", at + rot * new Vector3(x, 0f, 0f) + Vector3.left * 0.12f + Vector3.up * y, new Vector3(w, h, y > 3f ? 0.95f : 0.6f), Wood);
                b.transform.rotation = rot;
            }
        }

        /// <summary>Dehors : la terre noire et la forêt qu'on devine depuis la galerie.</summary>
        static void Outside(Transform parent)
        {
            var mud = SanatoriumFactory.Surface("terre", "concrete_floor_damaged_01", "concrete_floor_damaged_01", 4f, new Color(0.28f, 0.27f, 0.24f));
            var g = HospitalBuilder.Box(parent, "Terrain", new Vector3(-22f, -0.45f, -8f), new Vector3(90f, 0.2f, 34f), mud);
            g.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var forest = new GameObject("Forêt").transform; forest.SetParent(parent);
            for (int i = 0; i < 90; i++)
            {
                float a = Random.Range(-28f, 24f), d = Random.Range(9f, 30f);
                var tree = HospitalBuilder.Put("s_sapin", forest, FromWing(a, 5f - d) + Vector3.down * 0.4f, Random.Range(0f, 360f), "Sapin");
                tree.transform.localScale = Vector3.one * Random.Range(0.75f, 1.5f);
            }
        }

        // === mobilier ==========================================================================================

        static Material Wood => SanatoriumFactory.Surface("poutre", "dark_wooden_planks", "dark_wooden_planks", 1.2f, new Color(0.55f, 0.45f, 0.36f));

        /// <summary>Poutres apparentes sous le plafond, comme dans la grande salle de Romanäs.</summary>
        static void Beams(float x0, float x1, float z0, float z1, float step)
        {
            void Beam(Vector3 at, Vector3 size) => Object.DestroyImmediate(HospitalBuilder.Box(cur.furniture, "Poutre", at, size, Wood).GetComponent<Collider>());
            Beam(new Vector3((x0 + x1) / 2f, 3.55f, (z0 + z1) / 2f), new Vector3(0.34f, 0.4f, z1 - z0 - 0.14f));
            for (float z = z0 + step / 2f; z < z1; z += step) Beam(new Vector3((x0 + x1) / 2f, 3.65f, z), new Vector3(x1 - x0 - 0.14f, 0.2f, 0.16f));
        }

        /// <summary>Un tableau accroché au mur, face à « facing ».</summary>
        static void Picture(Vector3 edge, Vector3 facing, float scale = 1.4f)
        {
            var go = HospitalBuilder.Put("s_fancy_picture_frame_01", cur.furniture, edge + facing * 0.085f, Quaternion.LookRotation(-facing).eulerAngles.y, "Tableau");
            go.transform.localScale = Vector3.one * scale;
        }

        static GameObject Small(string model, Vector3 at, float yaw = 0f, float scale = 1f)
        {
            var go = HospitalBuilder.Put(model, cur.furniture, at, yaw);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        /// <summary>Une chambre de 5 × 5 m, porte au nord-ouest, fenêtre au sud : le lit, la table de toilette, la chaise.</summary>
        static (GameObject night, GameObject table) Chamber(float x, int kind)
        {
            const float south = 2.5f;
            bool empty = kind % 3 == 1;
            var bed = Against(Side.South, south, x + 4.35f, empty ? "s_old_bed_frame" : "bed_B", "Lit");
            var night = Against(Side.South, south, x + 3.45f, "s_painted_wooden_nightstand", "Chevet");
            Against(Side.South, south, x + 1.6f, "heater_B");
            var table = Against(Side.West, x, 4.2f, kind % 2 == 0 ? "s_ClassicNightstand_01" : "desk_C", "Table de toilette");
            if (kind % 4 != 2) At("s_painted_wooden_chair_01", x + 1.7f, 4.3f, 100f + kind * 37f, "Chaise");
            else At("s_Rockingchair_01", x + 2.4f, 4.4f, 200f, "Fauteuil à bascule");
            Against(Side.East, x + 5f, 6.4f, kind % 2 == 0 ? "locker_A" : "s_painted_wooden_bench", "Armoire");
            Decal(kind % 2 == 0 ? "decal_C" : "decal_D", x + 2.6f, 5.2f, kind * 50f);
            _ = bed;
            return (night, table);
        }

        static void FillSanaGround(DataImporter.Result data)
        {
            var t = cur.fixedRoot;
            // Grand hall x 50..60 z 0..15 : deux piliers, le poêle de faïence, l'horloge, les fauteuils en rond
            Beams(50f, 60f, 0f, 15f, 2.5f);
            At("pillar_A", 55f, 4.2f, 0f, "Pilier"); At("pillar_A", 55f, 11.6f, 0f, "Pilier");
            Against(Side.East, 60f, 3.6f, "s_scandinavian_masonry_heater", "Poêle de faïence");
            Against(Side.East, 60f, 5.8f, "s_vintage_grandfather_clock_01", "Horloge comtoise");
            var low = At("s_WoodenTable_01", 57f, 3.4f, 90f, "Table basse");
            At("s_ArmChair_01", 57.4f, 5.3f, 10f, "Fauteuil"); At("s_ArmChair_01", 55.9f, 2.6f, 260f, "Fauteuil"); At("s_Rockingchair_01", 57.3f, 1.4f, 170f, "Fauteuil à bascule");
            Against(Side.South, 0f, 52.2f, "s_painted_wooden_bench", "Banc"); Against(Side.West, 50f, 2.6f, "s_painted_wooden_bench", "Banc");
            var desk = At("desk_A", 52.6f, 12.4f, 90f, "Réception"); At("s_painted_wooden_chair_01", 51.4f, 12.5f, 275f, "Chaise de la réception");
            Against(Side.North, 15f, 58.4f, "s_GothicCabinet_01", "Armoire de chêne");
            Small("s_vintage_oil_lamp", Top(low, 0.5f, 0.35f), 0f, 0.6f); Glow(cur.furniture, Top(low, 0.5f, 0.35f) + Vector3.up * 0.35f, new Color(1f, 0.6f, 0.28f), 4.5f, 4f);
            Picture(new Vector3(60f, 1.75f, 12f), Vector3.left, 2.2f); Picture(new Vector3(50f, 1.75f, 13.6f), Vector3.right, 1.8f);
            Decal("decal_B", 53f, 7f, 40f); Decal("decal_A", 57f, 9.5f, 110f);
            // Vestibule x 40..50 z 5..10 : la porte d'entrée enchaînée, un fauteuil roulant oublié
            var front = HospitalBuilder.Put("Porte_large", t, new Vector3(43.75f, 0f, 5f), 90f, "Porte d'entrée enchaînée");
            Object.DestroyImmediate(front.GetComponent<Door>()); Object.DestroyImmediate(front.GetComponent<NavMeshObstacle>());
            Against(Side.South, 5f, 47.6f, "s_painted_wooden_bench", "Banc");
            At("s_wheelchair_01", 41.2f, 6.4f, 150f, "Fauteuil roulant");
            // Couloir est z 7,5..10 : radiateurs sous les fenêtres, un chariot, un brancard
            foreach (float x in new[] { 16.2f, 21.2f, 26.2f, 31.2f, 36.2f }) Against(Side.North, 10f, x, "heater_B");
            Against(Side.North, 10f, 28.6f, "s_painted_wooden_bench", "Banc du couloir");
            Against(Side.North, 10f, 18.7f, "bed_A_empty", "Brancard", sideways: true);
            Against(Side.North, 10f, 13.6f, "s_hand_truck", "Diable");
            for (float x = 9f; x < 40f; x += 7.5f) Decal(x % 2 < 1 ? "decal_A" : "decal_D", x, 8.6f, x * 20f);
            Picture(new Vector3(24f, 1.75f, 7.5f), Vector3.forward);
            for (int i = 0; i < 7; i++) Chamber(5f * i, i);
            // Petit salon x 35..40 z 2,5..7,5 (pièce sûre)
            var side = Against(Side.East, 40f, 4.2f, "desk_B", "Secrétaire");
            At("s_ArmChair_01", 37.2f, 4f, 215f, "Fauteuil"); At("s_Ottoman_01", 36.6f, 5.2f, 20f, "Pouf");
            Against(Side.West, 35f, 4f, "s_wooden_bookshelf_worn", "Bibliothèque");
            // Office, lave-bassins, infirmière de nuit
            Against(Side.North, 15f, 1.2f, "s_vintage_cabinet_01", "Vaisselier"); Against(Side.East, 5f, 13.6f, "s_WoodenTable_01", "Table", true);
            Against(Side.East, 7.5f, 13.2f, "sink"); Against(Side.West, 5f, 14f, "sink"); Against(Side.North, 15f, 6.6f, "s_wooden_bucket_01", "Seau");
            var nurse = Against(Side.East, 12.5f, 13.4f, "desk_B", "Bureau de l'infirmière"); At("s_painted_wooden_chair_01", 11.1f, 13.4f, 95f, "Chaise");
            Against(Side.North, 15f, 8.4f, "bed_B", "Lit de veille"); Against(Side.West, 7.5f, 12f, "cupboard_B");
            // Médecin adjoint, laboratoire, pharmacie
            var aide = Against(Side.East, 65f, 13f, "desk_B", "Bureau du médecin adjoint"); At("s_painted_wooden_chair_01", 63.6f, 13f, 80f, "Chaise");
            Against(Side.North, 15f, 60.8f, "s_drawer_cabinet", "Meuble à fiches"); Against(Side.West, 60f, 13f, "bench", "Banquette");
            var bench = Against(Side.East, 70f, 13.4f, "s_WoodenTable_01", "Paillasse", true); Against(Side.North, 15f, 66f, "s_steel_frame_shelves_01", "Étagère"); Against(Side.West, 65f, 12.2f, "sink");
            Small("s_chemistry_set", Top(bench, 0.5f, 0.5f), 90f);
            foreach (float x in new[] { 67.8f, 69.25f }) Against(Side.South, 7.5f, x, "locker_A", "Armoire à pharmacie");
            // Cabinet du médecin-chef x 62,5..70 z 0..7,5 et chambre noire x 60..62,5
            var chief = At("desk_A", 67f, 3.4f, 90f, "Bureau du médecin-chef"); At("s_ArmChair_01", 68.4f, 3.4f, 100f, "Fauteuil du médecin-chef");
            Against(Side.South, 0f, 64f, "s_vintage_cabinet_01", "Bibliothèque vitrée"); Against(Side.North, 7.5f, 68.4f, "s_GothicCabinet_01", "Armoire de chêne");
            At("s_painted_wooden_chair_01", 65.3f, 3.2f, 265f, "Chaise du malade");
            var bath = Against(Side.West, 60f, 2f, "desk_C", "Bacs de développement"); Against(Side.South, 0f, 61.4f, "sink"); Against(Side.North, 7.5f, 61.2f, "s_steel_frame_shelves_01", "Étagère");
            // Cuisines
            At("s_fourneau", 55f, 26.6f, 0f, "Fourneau"); foreach (float x in new[] { 51.6f, 58.2f }) At("s_WoodenTable_01", x, 26f, 90f, "Table de cuisine");
            Against(Side.East, 60f, 23.6f, "s_vintage_cabinet_01", "Vaisselier"); Against(Side.West, 50f, 22.9f - 0.2f, "s_wooden_bucket_01", "Seau");
            Against(Side.East, 60f, 28.4f, "s_barrel_stove", "Poêle"); Against(Side.West, 50f, 24.4f, "sink"); Against(Side.West, 50f, 27.4f, "s_wooden_bookshelf_worn", "Étagère de cuisine");
            var eco = At("desk_A", 55f, 20.3f, 180f, "Bureau de l'économe"); Against(Side.East, 60f, 19f, "s_GothicCabinet_01", "Armoire de chêne"); Against(Side.West, 50f, 19f, "s_drawer_cabinet", "Meuble à fiches");
            At("s_dining_table", 57.2f, 32.4f, 0f, "Table du personnel"); foreach (float x in new[] { 56.6f, 57.8f }) { At("s_painted_wooden_chair_01", x, 33.7f, 0f, "Chaise"); At("s_painted_wooden_chair_01", x, 31.1f, 180f, "Chaise"); }
            Against(Side.West, 50f, 37f, "s_scandinavian_masonry_heater", "Four à pain"); At("s_WoodenTable_01", 54f, 38f, 0f, "Pétrin"); foreach (float x in new[] { 57f, 58f }) Against(Side.North, 40f, x, "s_wooden_crate_01", "Caisse");
            Against(Side.East, 65f, 36.4f, "morgue_bath", "Bac à linge"); Against(Side.East, 65f, 32.4f, "morgue_bath", "Bac à linge"); Against(Side.South, 30f, 61.3f, "s_wicker_basket_01", "Panier à linge");
            _ = (desk, nurse, aide, chief, bath, eco);
            Portal(FromWing(55f, 8.75f), WingAngle / 2f);
            SanaSafeRoom(side);
            PlayGround(data);
            LifeGround();
        }

        static void FillSanaUpper(DataImporter.Result data)
        {
            // Palier x 40..50 z 5..10
            Against(Side.South, 5f, 41.4f, "s_painted_wooden_bench", "Banc"); Against(Side.West, 40f, 7.6f, "s_GothicCabinet_01", "Armoire de chêne");
            // Grande salle x 50..60 z 0..15
            Beams(50f, 60f, 0f, 15f, 1.67f);
            At("pillar_A", 55f, 4.2f, 0f, "Pilier"); At("pillar_A", 55f, 11.6f, 0f, "Pilier");
            Against(Side.East, 60f, 8.7f, "s_scandinavian_masonry_heater", "Poêle de faïence");
            foreach (var (x, z, r) in new[] { (57.4f, 7f, 230f), (57.2f, 10.2f, 300f), (52.5f, 3f, 160f), (57.6f, 2.8f, 20f) }) At("s_ArmChair_01", x, z, r, "Fauteuil");
            foreach (var (x, z, r) in new[] { (53.2f, 5.2f, 60f), (57.8f, 13.4f, 200f), (52.2f, 12.8f, 120f) }) At("s_Rockingchair_01", x, z, r, "Fauteuil à bascule");
            Against(Side.South, 0f, 58.9f, "s_vintage_cabinet_01", "Bibliothèque vitrée");
            Picture(new Vector3(60f, 1.75f, 13f), Vector3.left, 2f); Picture(new Vector3(50f, 1.8f, 12.9f), Vector3.right, 2f);
            // Réfectoire x 50..60 z 15..35 : les tables sont mises
            Beams(50f, 60f, 15f, 35f, 2.5f);
            foreach (float z in new[] { 19f, 24f, 29f })
                foreach (float x in new[] { 52.3f, 57.7f })
                {
                    At("s_dining_table", x, z, 0f, "Table dressée");
                    foreach (float dx in new[] { -0.6f, 0.6f }) { At("s_painted_wooden_chair_01", x + dx, z + 1.35f, 0f, "Chaise"); At("s_painted_wooden_chair_01", x + dx, z - 1.35f, 180f, "Chaise"); }
                }
            PlayUpper(data);
            LifeUpper();
        }

        static void FillSanaBasement(DataImporter.Result data)
        {
            // Hall bas x 50..60 z 7,5..15
            At("pillar_A", 55f, 11.2f, 0f, "Pilier"); Against(Side.West, 50f, 12.4f, "s_steel_frame_shelves_01", "Étagère"); Against(Side.North, 15f, 57.6f, "s_wooden_crate_01", "Caisse");
            Against(Side.North, 15f, 50.9f, "s_Barrel_01", "Fût");
            Against(Side.South, 5f, 8.6f, "s_industrial_storage_cart", "Chariot"); Against(Side.South, 7.5f, 24f, "s_wooden_crate_01", "Caisse"); Against(Side.North, 10f, 33f, "s_hand_truck", "Diable");
            for (float x = 13.75f; x < 40f; x += 2.5f) HospitalBuilder.Put("pipe_B", cur.furniture, new Vector3(x, 3.1f, 9.75f), 90f, "Tuyau");
            // Autopsie x 50..60 z 15..25 : tiroirs à l'ouest, table au centre
            Drawers(new[] { 16.25f, 18.75f, 21.25f }, 50f);
            var slab = At("operating_bed_A", 55.2f, 20.6f, 0f, "Table d'autopsie"); HospitalBuilder.Put("operating_lamp_A_R", cur.furniture, new Vector3(55.2f, 5.61f * S, 20.6f), 0f, "Scialytique");
            Against(Side.North, 25f, 57.4f, "morgue_sink", "Paillasse"); Against(Side.East, 60f, 22.6f, "desk_B", "Bureau du registre"); At("desk_C", 57.2f, 20.2f, 20f, "Chariot d'instruments");
            // Bains
            foreach (float x in new[] { 61.2f, 63.2f, 65.2f, 67.2f, 69.2f }) Against(Side.South, 0f, x, "s_baignoire", "Baignoire", true);
            foreach (float x in new[] { 61.2f, 63.4f, 65.6f, 67.8f }) Against(Side.North, 15f, x, "s_baignoire", "Baignoire", true); Against(Side.East, 70f, 13.4f, "s_baignoire", "Baignoire", true);
            foreach (float x in new[] { 69.2f }) { var sh = Against(Side.North, 10f, x, "shower", "Douche"); _ = sh; }
            // Étuves x 50..55 z 0..7,5 ; séchoir x 55..60
            Against(Side.West, 50f, 3.2f, "s_industrial_storage_cart", "Chariot à linge"); Against(Side.South, 0f, 51f, "s_wicker_basket_01", "Panier");
            Against(Side.South, 0f, 56f, "s_wooden_ladder", "Escabeau"); Against(Side.North, 7.5f, 59f, "s_steel_frame_shelves_01", "Étagère");
            // Chaufferie x 60..70 z 40..52,5
            Against(Side.East, 70f, 42f, "s_Barrel_01", "Fût"); Against(Side.West, 60f, 50f, "s_old_military_compressor", "Compresseur");
            foreach (var (z, r) in new[] { (1.9f, 0f), (5.7f, 6f) }) { var d = At("s_draps", 57.5f, z, r, "Draps qui sèchent"); d.transform.localScale = new Vector3(0.84f, 1f, 1f); d.transform.position = new Vector3(57.5f, 0f, z); }
            _ = slab;
            PlayBasement(data);
            LifeBasement();
        }

        static void FillSanaWing(DataImporter.Result data)
        {
            var t = cur.fixedRoot;
            for (int i = 0; i < 6; i++) Chamber(25f + 5f * i, 6 - i);
            foreach (float x in new[] { 26.4f, 39f, 44f, 49f }) Against(Side.North, 10f, x, "heater_B");
            Against(Side.North, 10f, 41.4f, "s_wheelchair_01", "Fauteuil roulant");
            for (float x = 28f; x < 50f; x += 7f) Decal("decal_D", x, 8.6f, x * 30f);
            Against(Side.North, 15f, 36.4f, "s_steel_frame_shelves_01", "Étagère"); Against(Side.East, 37.5f, 12.6f, "s_wooden_crate_01", "Caisse", true);
            // Galerie de cure x 0..22,5 z 5..10 : les lits de repos en rang, tête au mur, face au vide ; un parapet et des poteaux de bois
            for (int i = 0; i < 9; i++) Against(Side.North, 10f, 1.1f + i * 2.4f, i % 4 == 3 ? "s_old_bed_frame" : "bed_B", "Lit de cure");
            HospitalBuilder.Box(t, "Parapet", new Vector3(11.25f, 0.45f, 5.06f), new Vector3(22.5f, 0.9f, 0.12f), Wood);
            for (float x = 0.1f; x < 23f; x += 2.8f) HospitalBuilder.Box(t, "Poteau", new Vector3(x, 1.875f, 5.06f), new Vector3(0.18f, 3.75f, 0.18f), Wood);
            PlayWing(data);
            LifeWing();
        }
    }
}
