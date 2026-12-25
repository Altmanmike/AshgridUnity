using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using DoorDef = Ashgrid.EditorTools.HospitalBuilder.DoorDef;
using Room = Ashgrid.EditorTools.HospitalBuilder.Room;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Construit la clinique Corvane (niveau 2) : trois étages superposés, reliés par un monte-charge.
    ///   Rez-de-chaussée : entrée, hall et réception, consultations, pharmacie, garde, toilettes (le Brancardier).
    ///   Étage : poste infirmier, chambres, bureau, vestiaire, bloc opératoire (le Chirurgien).
    ///   Sous-sol : local technique, réserve, hydrothérapie, morgue à tiroirs (la Couveuse).
    /// Les noyaux des trois boss (cendre, foudre, silence) ouvrent la grande porte du hall.
    /// Les meubles sont posés d'après leur taille mesurée (<see cref="Against"/>, <see cref="Top"/>),
    /// puis contrôlés : chevauchements, murs traversés, passages de porte encombrés.
    /// Scène : Assets/Ashgrid/Scenes/Clinique.unity.
    /// </summary>
    public static partial class ClinicBuilder
    {
        public const string ScenePath = "Assets/Ashgrid/Scenes/Clinique.unity";
        const float C = PrefabFactory.Cell, S = PrefabFactory.S;
        public const float FloorGap = 10f;
        

        // Cases de 2,5 m, nord en haut : x = colonne × 2,5 ; z = (9 − rangée) × 2,5 (bord sud).
        // Les trois plans ont la même trame : le monte-charge est au bout est de la rangée 5, à chaque étage.
        static readonly string[] Ground =
        {
            "BBBB.FFF....",
            "BBBB.FFF....",
            "BBBB.FFF.PPP",
            "DDDD.AAA.PPP",
            "DDDD.AAA.PPP",
            "AAAAAAAAAAAA",
            "KKK.AAAAA.TT",
            "KKK.AAAAA.TT",
            "....AAAAA...",
            "......X.....",
        };
        static readonly string[] Upper =
        {
            ".....OOOO...",
            ".....OOOO...",
            ".....OOOO...",
            "JJJ..VVVV.11",
            "JJJ..VVVV.11",
            "UUUUUUUUUUUU",
            "222.333.IIII",
            "222.333.IIII",
            "............",
            "............",
        };
        static readonly string[] Basement =
        {
            ".....MMMMM..",
            ".....MMMMM..",
            ".....MMMMM..",
            ".....HHHH...",
            ".....HHHH...",
            "SSSSSSSSSSSS",
            "GGG..QQQ....",
            "GGG..QQQ....",
            "............",
            "............",
        };

        static Room R(string name, string floor, string wall, string zone = "secours", GridLight.Mode light = GridLight.Mode.Steady, string lamp = "lamp_B") =>
            new() { name = name, floor = floor, wall = wall, zone = zone, light = light, lamp = lamp };

        static readonly Dictionary<char, Room> GroundRooms = new()
        {
            { 'A', R("Hall", "rubberFloorPlane_A", "wallB", lamp: "lamp_A") },
            { 'X', R("Entrée", "floorPlane", "wallB", light: GridLight.Mode.Buzz) },
            { 'K', R("Salle de garde", "rubberFloorPlane_B", "wallB", "cafeteria", lamp: "lamp_A") },
            { 'P', R("Pharmacie", "floorPlane", "wallA", light: GridLight.Mode.Buzz) },
            { 'T', R("Toilettes", "floorPlane", "wallA", light: GridLight.Mode.Dying) },
            { 'D', R("Consultations", "rubberFloorPlane_A", "wallB") },
            { 'B', R("Salle d'examen", "rubberFloorPlane_A", "wallB", light: GridLight.Mode.Buzz) },
            { 'F', R("Chambre de Mira", "rubberFloorPlane_A", "wallB", "noyau", lamp: "lamp_A") },
        };
        static readonly Dictionary<char, Room> UpperRooms = new()
        {
            { 'U', R("Couloir de l'étage", "rubberFloorPlane_A", "wallB", light: GridLight.Mode.Buzz) },
            { 'I', R("Poste infirmier", "rubberFloorPlane_B", "wallB", lamp: "lamp_A") },
            { 'J', R("Bureau du Dr Lask", "rubberFloorPlane_B", "wallB", lamp: "lamp_A") },
            { '1', R("Chambre 1", "rubberFloorPlane_A", "wallB", light: GridLight.Mode.Dying) },
            { '2', R("Chambre 2", "rubberFloorPlane_A", "wallB") },
            { '3', R("Chambre 3", "rubberFloorPlane_A", "wallB", light: GridLight.Mode.Dead) },
            { 'V', R("Vestiaire stérile", "floorPlane", "wallA") },
            { 'O', R("Bloc opératoire", "floorPlane", "wallA", "bloc") },
        };
        static readonly Dictionary<char, Room> BasementRooms = new()
        {
            { 'S', R("Couloir du sous-sol", "floorPlane", "wallA", light: GridLight.Mode.Dying) },
            { 'G', R("Local technique", "floorPlane", "wallA", light: GridLight.Mode.Buzz) },
            { 'Q', R("Réserve", "floorPlane", "wallA", light: GridLight.Mode.Dying) },
            { 'H', R("Hydrothérapie", "floorPlane", "wallA", light: GridLight.Mode.Buzz) },
            { 'M', R("Morgue", "floorPlane", "wallA", light: GridLight.Mode.Buzz) },
        };

        // --- portes -------------------------------------------------------------------------------------
        static readonly DoorDef CoreDoor = new() { c = 6, r = 2, set = "Porte_large" };
        static readonly DoorDef EntryDoor = new() { c = 6, r = 8, set = "Porte_large" };
        static readonly DoorDef ConsultDoor = new() { c = 2, r = 4, set = "Porte_A", item = "cons_key", locked = "« Consultations ». Fermé à clé." };
        static readonly DoorDef ExamDoor = new() { c = 1, r = 2, set = "Porte_B" };
        static readonly DoorDef[] GroundDoors =
        {
            CoreDoor, EntryDoor, ConsultDoor, ExamDoor,
            new() { c = 10, r = 4, set = "Porte_A" }, new() { c = 1, r = 5, set = "Porte_A" }, new() { c = 10, r = 5, set = "Porte_B" },
        };
        static readonly DoorDef LockerDoor = new() { c = 7, r = 4, set = "Porte_A" };
        static readonly DoorDef TheatreDoor = new() { c = 6, r = 2, set = "Porte_double", power = "bloc", locked = "Portes automatiques du bloc. Sans courant, elles ne bougent pas." };
        static readonly DoorDef[] UpperDoors =
        {
            LockerDoor, TheatreDoor,
            new() { c = 1, r = 4, set = "Porte_A" }, new() { c = 10, r = 4, set = "Porte_B" },
            new() { c = 1, r = 5, set = "Porte_B" }, new() { c = 5, r = 5, set = "Porte_B" }, new() { c = 9, r = 5, set = "Porte_double" },
        };
        static readonly DoorDef MorgueDoor = new() { c = 7, r = 2, set = "Porte_double" };
        static readonly DoorDef TechDoor = new() { c = 1, r = 5, set = "Porte_A", item = "tech_key", locked = "« Local technique ». Une serrure Corvane, à panneton." };
        static readonly DoorDef[] BasementDoors =
        {
            MorgueDoor, TechDoor, new() { c = 6, r = 4, set = "Porte_A" }, new() { c = 6, r = 5, set = "Porte_B" },
        };

        // --- murs particuliers : (colonne, rangée, vers l'est, vers le sud) ---------------------------------
        static readonly Dictionary<(int, int, int, int), string> GroundWalls = new()
        {
            { (11, 5, 1, 0), "wall_elevator" }, { (6, 0, 0, -1), "wall_elevator" },
            { (4, 8, 0, 1), "wallB_window_A" }, { (5, 8, 0, 1), "wallB_window_A" }, { (7, 8, 0, 1), "wallB_window_A" }, { (8, 8, 0, 1), "wallB_window_A" },
            { (1, 0, 0, -1), "wallB_window_A" }, { (2, 0, 0, -1), "wallB_window_A" }, { (0, 5, -1, 0), "wallB_window_B" },
        };
        static readonly Dictionary<(int, int, int, int), string> UpperWalls = new()
        {
            { (11, 5, 1, 0), "wall_elevator" }, { (0, 5, -1, 0), "wallB_window_B" }, { (1, 3, 0, -1), "wallB_window_A" },
            { (10, 3, 0, -1), "wallB_window_A" }, { (11, 3, 0, -1), "wallB_window_A" },
            { (0, 7, 0, 1), "wallB_window_A" }, { (1, 7, 0, 1), "wallB_window_A" }, { (2, 7, 0, 1), "wallB_window_A" },
            { (4, 7, 0, 1), "wallB_window_A" }, { (5, 7, 0, 1), "wallB_window_A" }, { (6, 7, 0, 1), "wallB_window_A" },
            { (9, 7, 0, 1), "wallB_window_A" }, { (10, 7, 0, 1), "wallB_window_A" },
        };
        static readonly Dictionary<(int, int, int, int), string> BasementWalls = new()
        {
            { (11, 5, 1, 0), "wall_elevator" },
            { (5, 0, -1, 0), "wall_morgue" }, { (5, 1, -1, 0), "wall_morgue" }, { (5, 2, -1, 0), "wall_morgue" },
        };

        // =====================================================================================================

        [MenuItem("Ashgrid/Scènes/Construire la clinique (niveau 2)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildBatch() => Batch(Build);
        /// <summary>Reconstruit aussi le rez-de-chaussée de l'hôpital (il a gagné la galerie vers la clinique).</summary>
        public static void BuildBothBatch() => Batch(() => { HospitalBuilder.Build(); Build(); });

        static void Batch(System.Action a)
        {
            try { a(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Un étage en construction. Tout est posé à y = 0, puis l'étage entier est monté à sa hauteur.</summary>
        class Floor
        {
            public string name; public float y;
            public string[] plan; public Dictionary<char, Room> rooms; public DoorDef[] defs;
            public Transform fixedRoot, liveRoot, furniture, lights;
            public readonly Dictionary<(int, int), Door> doors = new();
            public readonly List<GameObject> placed = new();
            public Transform arrival; public Lift lift;
            public Door Door(DoorDef d) => doors[(d.c, d.r)];
        }

        static Floor cur;

        /// <summary>Emprise de chaque pièce, pour les photos de contrôle.</summary>
        public static readonly (string name, float x0, float x1, float z0, float z1, float y)[] Areas =
        {
            ("rdc_hall", 10f, 22.5f, 2.5f, 12.5f, 0f), ("rdc_socles", 12.5f, 20f, 10f, 17.5f, 0f), ("rdc_consultations", 0f, 10f, 12.5f, 17.5f, 0f),
            ("rdc_examen", 0f, 10f, 17.5f, 25f, 0f), ("rdc_pharmacie", 22.5f, 30f, 12.5f, 20f, 0f), ("rdc_garde", 0f, 7.5f, 5f, 10f, 0f),
            ("rdc_toilettes", 25f, 30f, 5f, 10f, 0f), ("rdc_corps", 12.5f, 20f, 17.5f, 25f, 0f), ("rdc_couloir_est", 20f, 30f, 10f, 12.5f, 0f),
            ("et_poste", 20f, 30f, 5f, 10f, FloorGap), ("et_chambre1", 25f, 30f, 12.5f, 17.5f, FloorGap), ("et_chambre2", 0f, 7.5f, 5f, 10f, FloorGap),
            ("et_chambre3", 10f, 17.5f, 5f, 10f, FloorGap), ("et_bureau", 0f, 7.5f, 12.5f, 17.5f, FloorGap), ("et_vestiaire", 12.5f, 22.5f, 12.5f, 17.5f, FloorGap),
            ("et_bloc", 12.5f, 22.5f, 17.5f, 25f, FloorGap), ("ss_technique", 0f, 7.5f, 5f, 10f, -FloorGap), ("ss_reserve", 12.5f, 20f, 5f, 10f, -FloorGap),
            ("ss_hydro", 12.5f, 22.5f, 12.5f, 17.5f, -FloorGap), ("ss_morgue", 12.5f, 25f, 17.5f, 25f, -FloorGap),
        };

        public static void Build()
        {
            if (!CharacterFactory.Prefab("Grille")) CharacterFactory.Build();
            if (!WeaponFactory.HandPrefab()) WeaponFactory.Build();
            if (!WeaponFactory.ShotgunPrefab()) WeaponFactory.BuildShotgun();
            ObjectFactory.EnsureBuilt();
            SoundWiring.EnsureSounds();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = DataImporter.Import();
            SoundWiring.Steps(data.steps);

            var game = new GameObject("Jeu");
            var gm = game.AddComponent<GameManager>();
            gm.tuning = data.tuning; gm.items = data.items; gm.recipes = data.recipes;
            gm.heroes = data.heroes; gm.hero = data.heroes.Length > 0 ? data.heroes[0] : null;
            gm.startInventory = data.startInventory;
            gm.storages = data.storages;
            gm.documents = data.documents.Values.ToArray();
            var grid = game.AddComponent<PowerGrid>();
            grid.zones.Add(new PowerGrid.Zone { id = "bloc", onAtStart = false });
            grid.zones.Add(new PowerGrid.Zone { id = "noyau", onAtStart = true });
            var hud = game.AddComponent<HudGui>();
            hud.art = data.hud;
            hud.showTitle = false;   // le titre n'existe qu'au rez-de-chaussée de l'hôpital
            SoundWiring.Ambience(game, new Vector3(15f, 1.5f, 12f), 28f, "clinic");
            HospitalBuilder.Atmosphere(game.transform, "Assets/Ashgrid/Settings/Volume_Clinique.asset");

            var building = new GameObject("Batiment").transform;
            var living = new GameObject("Vivant").transform;
            Floor Raise(string name, float y, string[] plan, Dictionary<char, Room> rooms, DoorDef[] defs, Dictionary<(int, int, int, int), string> walls, System.Action<DataImporter.Result> fill)
            {
                cur = new Floor { name = name, y = y, plan = plan, rooms = rooms, defs = defs };
                HospitalBuilder.UseLayout(plan, rooms, defs, new HashSet<int>(), walls);
                Transform Node(string n, Transform p) { var t = new GameObject(n).transform; t.SetParent(p); return t; }
                cur.fixedRoot = Node(name, building); cur.liveRoot = Node(name, living);
                HospitalBuilder.Shell(cur.fixedRoot);
                var dr = Node("Portes", cur.fixedRoot);
                foreach (var d in defs) cur.doors[(d.c, d.r)] = HospitalBuilder.PlaceDoor(dr, d, data);
                cur.furniture = Node("Mobilier", cur.fixedRoot);
                cur.lights = Node("Lumieres " + name, living);
                HospitalBuilder.Lights(cur.lights);
                Elevator();
                fill(data);
                Audit();
                cur.fixedRoot.position = cur.liveRoot.position = cur.lights.position = Vector3.up * y;
                return cur;
            }
            var floors = new[]
            {
                Raise("Sous-sol", -FloorGap, Basement, BasementRooms, BasementDoors, BasementWalls, FillBasement),
                Raise("Rez-de-chaussée", 0f, Ground, GroundRooms, GroundDoors, GroundWalls, FillGround),
                Raise("Étage", FloorGap, Upper, UpperRooms, UpperDoors, UpperWalls, FillUpper),
            };
            foreach (var f in floors)
            {
                f.lift.here = System.Array.IndexOf(floors, f);
                f.lift.stops = floors.Select(o => new Lift.Stop { label = o.name, arrival = o.arrival }).ToArray();
            }
            var map = game.AddComponent<LevelMap>();
            map.cell = C;
            map.floors = floors.Select(f => HospitalBuilder.MapFloor(f.name, f.y, f.plan, f.rooms, f.defs.Select(d => (d, f.Door(d))))).ToArray();
            // chaque étage a son orage : un seul suffit
            foreach (var storm in Object.FindObjectsByType<StormLightning>().Skip(1)) Object.DestroyImmediate(storm.gameObject);
            foreach (var storm in Object.FindObjectsByType<StormLightning>()) storm.transform.SetParent(game.transform);
            var cull = game.AddComponent<FloorCulling>();
            cull.floors = floors.Select(f => f.lights.gameObject).ToArray();
            cull.heights = floors.Select(f => f.y).ToArray();

            var nav = building.gameObject.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.agentTypeID = 0;
            nav.overrideVoxelSize = true; nav.voxelSize = 0.06f;   // une porte fait 0,80 m : au pas par défaut, elle se bouche
            Physics.SyncTransforms();
            nav.BuildNavMesh();
            const string navPath = "Assets/Ashgrid/Scenes/Clinique_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(nav.navMeshData, navPath);

            TestSceneBuilder.BuildPlayer(data, new Vector3(16.25f, 0f, 1.5f));

            HospitalBuilder.RecordPrefabs();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(Mathf.Min(1, list.Count), new EditorBuildSettingsScene(ScenePath, true));   // la première reste le titre
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Clinique] {ScenePath} : {Object.FindObjectsByType<Interactable>().Length} objets utilisables, " +
                      $"{Object.FindObjectsByType<EnemyBrain>().Length} ennemis, navmesh {(nav.navMeshData ? "ok" : "absente")}");
        }

        /// <summary>Le monte-charge, au bout est du couloir : portes et bouton du pack, dans leur mur.</summary>
        static void Elevator()
        {
            const float x = 30f, z = 11.25f;
            HospitalBuilder.Put("elevator_jamb", cur.fixedRoot, new Vector3(x + 0.07f, 0f, z), 0f, "Portes du monte-charge");
            var sw = HospitalBuilder.Put("elevator_switch", cur.fixedRoot, new Vector3(x - 0.075f, 1.08f, z - 0.83f), 0f, "Bouton du monte-charge");
            var box = sw.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(0.3f, 0.5f, 0.4f);
            cur.lift = sw.AddComponent<Lift>();
            cur.lift.range = 1.8f;
            cur.lift.clip = SoundForge.Clip("slide");
            cur.arrival = new GameObject("Arrivée du monte-charge").transform;
            cur.arrival.SetParent(cur.fixedRoot);
            cur.arrival.SetPositionAndRotation(new Vector3(x - 1.3f, 0f, z), Quaternion.Euler(0f, 270f, 0f));
        }

        // --- poser un meuble ---------------------------------------------------------------------------------

        enum Side { North = 0, East = 90, South = 180, West = 270 }

        // Côté « dos » de chaque modèle, relevé sur les planches de PlacementSheet : +Z par défaut, +X pour ceux-ci.
        static readonly HashSet<string> BackIsX = new() { "heater_A", "heater_B", "desk_B", "desk_C", "shower", "shower_curtain", "shower_curtain_B" };

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Pose libre, au sol, centrée sur (x, z) d'après la taille réelle.</summary>
        static GameObject At(string model, float x, float z, float rot, string label = null)
        {
            var go = HospitalBuilder.Put(model, cur.furniture, Vector3.zero, rot, label);
            var b = BoundsOf(go);
            go.transform.position = new Vector3(x - b.center.x, 0f, z - b.center.z);
            cur.placed.Add(go);
            return go;
        }

        /// <summary>
        /// Dos au mur. « wall » est la coordonnée de l'arête du mur, « along » la position du centre le long du mur.
        /// sideways : le grand côté d'un lit contre le mur, plutôt que sa tête.
        /// </summary>
        static GameObject Against(Side side, float wall, float along, string model, string label = null, bool sideways = false)
        {
            float rot = (float)side - (BackIsX.Contains(model) ? 90f : 0f) + (sideways ? 90f : 0f);
            var go = HospitalBuilder.Put(model, cur.furniture, Vector3.zero, rot, label);
            var b = BoundsOf(go);
            const float skin = 0.09f;   // face du mur (6 cm devant l'arête) et un doigt de jeu
            go.transform.position = side switch
            {
                Side.North => new Vector3(along - b.center.x, 0f, wall - skin - b.max.z),
                Side.South => new Vector3(along - b.center.x, 0f, wall + skin - b.min.z),
                Side.East => new Vector3(wall - skin - b.max.x, 0f, along - b.center.z),
                _ => new Vector3(wall + skin - b.min.x, 0f, along - b.center.z),
            };
            cur.placed.Add(go);
            return go;
        }

        /// <summary>Un point du plateau d'un meuble : u et v de 0 à 1, d'ouest en est et du sud au nord.</summary>
        static Vector3 Top(GameObject furniture, float u = 0.5f, float v = 0.5f)
        {
            var b = BoundsOf(furniture);
            return new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), b.max.y, Mathf.Lerp(b.min.z, b.max.z, v));
        }

        static void On(GameObject furniture, string model, float u, float v, float rot = 0f) =>
            HospitalBuilder.Put(model, cur.furniture, Top(furniture, u, v), rot);

        static void Decal(string model, float x, float z, float rot) =>
            HospitalBuilder.Put(model, cur.furniture, new Vector3(x, 0.09f, z), rot);

        /// <summary>Signale tout meuble qui en traverse un autre, sort de sa pièce ou encombre une porte.</summary>
        static void Audit()
        {
            int problems = 0;
            void Bad(string what) { problems++; Debug.LogWarning($"[Placement] {cur.name} : {what}"); }
            char Cell(float x, float z)
            {
                int rows = cur.plan.Length, c = Mathf.FloorToInt(x / C), r = rows - 1 - Mathf.FloorToInt(z / C);
                return r < 0 || r >= rows || c < 0 || c >= cur.plan[0].Length ? '.' : cur.plan[r][c];
            }
            var all = cur.placed.Select(g => (g, b: BoundsOf(g))).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var (g, b) = all[i];
                string who = $"{g.name} ({b.center.x:0.0} ; {b.center.z:0.0})";
                var corners = new[] { Cell(b.min.x, b.min.z), Cell(b.max.x, b.min.z), Cell(b.min.x, b.max.z), Cell(b.max.x, b.max.z) };
                if (corners.Distinct().Count() > 1 || corners[0] == '.') Bad($"{who} traverse un mur");
                for (int j = i + 1; j < all.Count; j++)
                {
                    var o = all[j].b;
                    float dx = Mathf.Min(b.max.x, o.max.x) - Mathf.Max(b.min.x, o.min.x), dz = Mathf.Min(b.max.z, o.max.z) - Mathf.Max(b.min.z, o.min.z);
                    float dy = Mathf.Min(b.max.y, o.max.y) - Mathf.Max(b.min.y, o.min.y);
                    if (dx > 0.03f && dz > 0.03f && dy > 0.03f) Bad($"{who} chevauche {all[j].g.name} ({o.center.x:0.0} ; {o.center.z:0.0})");
                }
                foreach (var d in cur.defs)
                {
                    float w = d.set is "Porte_large" or "Libre" ? C : 1.3f, x0 = d.c * C, x1 = x0 + w, z = (cur.plan.Length - 1 - d.r) * C;
                    if (d.side)
                    {
                        float x = x0 + C;
                        if (b.min.y < 2f && b.max.z > z && b.min.z < z + w && b.max.x > x - 1.15f && b.min.x < x + 1.15f) Bad($"{who} encombre la porte {d.c},{d.r} (côté)");
                        continue;
                    }
                    if (b.min.y < 2f && b.max.x > x0 && b.min.x < x1 && b.max.z > z - 1.15f && b.min.z < z + 1.15f)
                        Bad($"{who} encombre la porte {d.c},{d.r}");
                }
            }
            Debug.Log($"[Placement] {cur.name} : {all.Count} meubles, {problems} problème(s)");
        }

        // --- objets, documents ---------------------------------------------------------------------------------

        static void Supply(DataImporter.Result data, string id, int n, Vector3 at, string model = null)
        {
            var amber = PrefabFactory.HdrpMat("Objet_a_prendre", new Color(0.55f, 0.42f, 0.2f), 0.3f, 0.5f, new Color(0.35f, 0.22f, 0.05f));
            HospitalBuilder.Item(cur.liveRoot, data.items.Get(id), n, at, amber, model);
        }
        /// <summary>Le vrai dessus d'un meuble bas à cet endroit (matelas), pas le haut de ses montants.</summary>
        static Vector3 OnTop(GameObject furniture, float dx = 0f, float dz = 0f)
        {
            var b = BoundsOf(furniture);
            float x = b.center.x + dx, z = b.center.z + dz, top = float.MinValue;
            foreach (var mf in furniture.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var tmp = mf.gameObject.AddComponent<MeshCollider>();
                tmp.sharedMesh = mf.sharedMesh;
                if (tmp.Raycast(new Ray(new Vector3(x, b.max.y + 0.5f, z), Vector3.down), out var hit, 5f)) top = Mathf.Max(top, hit.point.y);
                Object.DestroyImmediate(tmp);
            }
            return new Vector3(x, top > float.MinValue ? top : b.max.y, z);
        }

        static void Gun(DataImporter.Result data, Vector3 at, float yaw)
        {
            var pk = HospitalBuilder.Item(cur.liveRoot, data.items.Get("shotgun"), 1, at, null, prefab: WeaponFactory.ShotgunGround());
            pk.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pk.saveId = "clinique-shotgun";
            // une lueur discrète, pour qu'on le remarque en passant : elle s'éteint quand on le prend
            var glow = new GameObject("Reflet").AddComponent<Light>();
            glow.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            glow.transform.SetParent(pk.transform, false); glow.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            glow.type = LightType.Point; glow.lightUnit = UnityEngine.Rendering.LightUnit.Candela; glow.intensity = 7f; glow.range = 2.4f;
            glow.color = new Color(0.8f, 0.9f, 1f); glow.shadows = LightShadows.None;
        }

        static void Shells(DataImporter.Result data, int n, Vector3 at, string where)
        {
            var pk = HospitalBuilder.Item(cur.liveRoot, data.items.Get("shell"), n, at, null, prefab: WeaponFactory.ShellsGround());
            pk.saveId = "clinique-shell-" + where;
        }

        static void Key(DataImporter.Result data, string id, Vector3 at) => KeyItem(cur.liveRoot, data, id, at);
        static void Doc(DataImporter.Result data, string id, Vector3 at) => HospitalBuilder.Doc(cur.liveRoot, data, id, at);

        // === rez-de-chaussée =====================================================================================

        static void FillGround(DataImporter.Result data)
        {
            var t = cur.fixedRoot;

            // Entrée : la porte d'où l'on vient (la galerie de l'hôpital)
            var back = HospitalBuilder.ExitDoor(t, "Porte_large", new Vector3(16.25f, 0f, 0.2f), 0f, "entree", 1.3f);
            back.targetScene = "Hopital_RDC"; back.targetSpawn = "galerie";
            back.prompt = "Reprendre la galerie vers les urgences";

            // Hall x 10..22,5 z 2,5..10 : la réception fait face à l'entrée, l'attente de part et d'autre
            var deskL = At("desk_A", 15.4f, 8.3f, 180f, "Réception");
            var deskR = At("desk_A", 17.12f, 8.3f, 180f, "Réception");
            At("chair_A", 15.3f, 9.4f, 8f, "Chaise de la réception");
            At("chair_A", 17.3f, 9.5f, 325f, "Chaise de la réception");
            foreach (float z in new[] { 4.3f, 6.8f })
            {
                Against(Side.West, 10f, z, "bench", "Banc de la salle d'attente");
                Against(Side.East, 22.5f, z, "bench", "Banc de la salle d'attente");
            }
            At("bench", 12.7f, 5.5f, 90f, "Banc de la salle d'attente");
            At("bench", 19.8f, 5.5f, 90f, "Banc de la salle d'attente");
            Against(Side.South, 2.5f, 13.4f, "heater_B");
            Against(Side.South, 2.5f, 19.1f, "heater_B");
            At("pillar_A", 12.5f, 10f, 0f, "Pilier"); At("pillar_A", 20f, 10f, 0f, "Pilier");
            Decal("decal_B", 14f, 5f, 40f); Decal("decal_A", 19f, 11f, 100f);
            // couloirs : un seul brancard, garé le long du mur près des consultations
            Against(Side.South, 10f, 8.7f, "bed_A_empty", "Brancard garé", sideways: true);
            Against(Side.North, 12.5f, 11.2f, "heater_B");
            Against(Side.North, 12.5f, 21.2f, "bench", "Banc du couloir");
            HangingSign(t, "plaque_accueil", new Vector3(16.25f, 2.55f, 7.7f), 1.3f, 0.73f);
            HospitalBuilder.Poster(t, "corvane_logo", new Vector3(14.1f, 1.95f, 17.5f), Vector3.back, 0.9f);
            HospitalBuilder.Poster(t, "affiche_corvane", new Vector3(22.5f, 1.7f, 9f), Vector3.left, 0.75f);
            HospitalBuilder.Poster(t, "affiche_clinique", new Vector3(22.5f, 1.75f, 4.3f), Vector3.left, 0.75f);     // salle d'attente, au-dessus du banc
            HospitalBuilder.Poster(t, "panneau_etages", new Vector3(28.8f, 1.65f, 12.5f), Vector3.back, 0.8f);       // à côté du monte-charge
            HospitalBuilder.Poster(t, "plaque_noyaux", new Vector3(18.75f, 1.65f, 17.5f), Vector3.back, 0.9f);       // à droite de la porte aux trois noyaux
            HospitalBuilder.Poster(t, "avis_disparition", new Vector3(10f, 1.6f, 9f), Vector3.right, 0.6f);

            // Consultations x 0..10 z 12,5..17,5 : bureau du médecin, table d'examen, point d'eau
            var consult = At("desk_A", 1.9f, 14.7f, 90f, "Bureau du médecin");
            At("chair_A", 0.85f, 14.7f, 275f, "Chaise du médecin");
            At("stool", 3.1f, 14.4f, 20f, "Tabouret du patient");
            var couch = Against(Side.North, 17.5f, 8.9f, "bed_A", "Table d'examen");
            Against(Side.North, 17.5f, 6.3f, "locker_A", "Armoire à dossiers");
            Against(Side.East, 10f, 13.2f, "sink");
            var consCup = Against(Side.South, 12.5f, 8.4f, "cupboard_B");
            Against(Side.South, 12.5f, 2f, "heater_B");
            On(consCup, "medicine_mid_A", 0.3f, 0.4f); On(consCup, "medicine_small_C", 0.65f, 0.6f);

            // Salle d'examen x 0..10 z 17,5..25 : l'arène du Brancardier, dégagée au centre
            Against(Side.North, 25f, 0.85f, "bed_A_empty", "Brancard");
            Against(Side.North, 25f, 9f, "bed_A", "Brancard");
            Against(Side.North, 25f, 3.75f, "heater_B"); Against(Side.North, 25f, 6.2f, "heater_B");
            var examCup = Against(Side.East, 10f, 20.4f, "cupboard_B");
            var examCup2 = Against(Side.East, 10f, 19.8f, "cupboard_A");
            Against(Side.East, 10f, 18.6f, "sink");
            var tray = Against(Side.West, 0f, 20.4f, "desk_C", "Chariot de soins");
            On(tray, "ms_1", 0.5f, 0.5f, 90f);
            Decal("decal_C", 5f, 21.5f, 70f);

            // Pharmacie x 22,5..30 z 12,5..20 : armoires au mur, îlot de préparation, comptoir de délivrance
            foreach (float x in new[] { 23.6f, 24.9f, 26.2f, 27.5f, 28.8f }) Against(Side.North, 20f, x, "locker_A", "Armoire à pharmacie");
            var island = At("desk_B", 25.4f, 16.6f, 0f, "Table de préparation");
            var island2 = At("desk_B", 26.2f, 16.6f, 0f, "Table de préparation");
            On(island, "medicine_shelf", 0.5f, 0.72f); On(island2, "medicine_shelf", 0.5f, 0.3f, 180f);
            var phCups = new[] { 14.2f, 14.76f, 15.32f, 15.88f }.Select(z => Against(Side.East, 30f, z, "cupboard_B", "Meuble à tiroirs")).ToArray();
            On(phCups[0], "medicine_big_B", 0.4f, 0.4f); On(phCups[2], "medicine_box_E", 0.5f, 0.3f, 90f); On(phCups[2], "medicine_box_B", 0.5f, 0.7f, 80f);
            At("stool", 27.3f, 16.4f, 15f);
            Against(Side.West, 22.5f, 15f, "sink");
            Decal("decal_D", 28f, 17.5f, 10f);

            // Toilettes x 25..30 z 5..10 : trois cabines au fond, deux lavabos
            const float south = 5f + 0.0625f;
            foreach (var (x, model) in new[] { (25.85f, "toilet_A"), (27.15f, "toilet_B"), (28.45f, "toilet_A") })
            {
                HospitalBuilder.Put(model, cur.furniture, new Vector3(x, 0f, south + 0.375f), 180f, "Cuvette");
                HospitalBuilder.Put("toilet_flushBox", cur.furniture, new Vector3(x, 0f, south + 0.31f), 180f, "Chasse d'eau");
            }
            // une cache par terre dans la dernière cabine, et des bandages oubliés devant les lavabos
            Supply(data, "ammo", 6, new Vector3(28.95f, 0f, south + 0.75f), "medicine_box_C");
            Supply(data, "bandage", 1, new Vector3(29.0f, 0f, 8.7f));
            foreach (var x in new[] { 26.5f, 27.8f, 29.1f }) HospitalBuilder.Put("toiletBoxWall", cur.furniture, new Vector3(x, 0f, south + 0.06f), 180f, "Cloison de WC");
            Against(Side.East, 30f, 8.2f, "sink"); Against(Side.East, 30f, 9.2f, "sink");
            Decal("decal_C", 27.5f, 7.8f, 0f);

            // Salle de garde (pièce sûre) x 0..7,5 z 5..10
            Against(Side.South, 5f, 0.8f, "bed_B", "Lit de garde");
            var night = Against(Side.South, 5f, 1.75f, "cupboard_B", "Chevet");
            Against(Side.South, 5f, 3.3f, "locker_A", "Vestiaire de garde");
            var guard = Against(Side.East, 7.5f, 7.6f, "desk_B", "Bureau de garde");
            At("chair_A", 6.2f, 7.6f, 90f, "Chaise de garde");
            Against(Side.West, 0f, 9f, "heater_B");
            var guardCup = Against(Side.North, 10f, 5.6f, "cupboard_A");
            SafeRoom(data, guard);

            // Chambre de Mira x 12,5..20 z 17,5..25 : ce que Lask gardait pour sa fille
            var crib = Against(Side.West, 12.5f, 22.6f, "bed_C", "Petit lit");
            At("stool", 14.2f, 22.4f, 0f, "Tabouret près du lit");
            var lask = Against(Side.East, 20f, 22.4f, "desk_B", "Table du Dr Lask");
            At("chair_A", 18.8f, 22.4f, 90f);
            Against(Side.West, 12.5f, 20f, "heater_A");
            _ = crib;
            HospitalBuilder.Put("elevator_jamb", t, new Vector3(16.25f, 0f, 25.07f), 270f, "Portes du monte-charge de service");
            var end = HospitalBuilder.Put("elevator_switch", t, new Vector3(15.42f, 1.08f, 24.925f), 270f, "Bouton du monte-charge de service");
            var eb = end.AddComponent<BoxCollider>(); eb.isTrigger = true; eb.size = new Vector3(0.3f, 0.5f, 0.4f);
            var exit = end.AddComponent<SceneExit>();
            exit.prompt = "Descendre au poste de transformation"; exit.range = 1.8f;
            exit.targetScene = "Sanatorium"; exit.targetSpawn = "tunnel";   // le monte-charge descend dans le tunnel Corvane, vers Haute-Veille

            // --- énigmes ---
            ItemDefinition I(string id) => data.items.Get(id);
            Socket(t, I("core_ash"), new Vector3(14f, 0f, 16.2f), "Un logement hexagonal, noirci par le feu. Gravé : « CENDRE ».", "Le Noyau de Cendre se visse. Une odeur de brûlé, puis de la chaleur.");
            Socket(t, I("core_storm"), new Vector3(16.25f, 0f, 14.6f), "Un logement hexagonal. Vos cheveux se dressent. Gravé : « FOUDRE ».", "Le Noyau de Foudre se visse. Les néons sursautent.");
            Socket(t, I("core_silence"), new Vector3(18.5f, 0f, 16.2f), "Un logement hexagonal. Vos pas ne résonnent plus, ici. Gravé : « SILENCE ».", "Le Noyau du Silence se visse. L'orage, dehors, s'éloigne d'un coup.");
            var core = cur.Door(CoreDoor);
            core.requiredFlags = new[] { "pose:core_ash", "pose:core_storm", "pose:core_silence" };
            core.flagMessage = "Aucune serrure. Trois câbles partent de la porte vers les trois socles. ({0} sur {1})";
            core.openWhenUnlocked = true; core.saveId = "clinique-noyaux";
            cur.Door(ConsultDoor).unlockMessage = "La clé tourne. Derrière, des roues grincent, puis plus rien.";

            Key(data, "cons_key", Top(phCups[3]));
            Key(data, "valve_wheel", Top(consult, 0.5f, 0.75f));
            Key(data, "valve_stem", Top(examCup));
            Doc(data, "clinique_accueil", Top(deskL, 0.6f, 0.6f));
            Doc(data, "clinique_noyaux", new Vector3(16.25f, 0.09f, 13.6f));
            Doc(data, "clinique_dossiers", Top(consult, 0.5f, 0.3f));
            Doc(data, "clinique_vestiaire", Top(guard, 0.4f, 0.8f));
            Doc(data, "clinique_lask", Top(lask, 0.5f, 0.6f));

            Supply(data, "ammo", 8, Top(island2, 0.5f, 0.75f), "medicine_box_C");
            Supply(data, "bandage", 2, Top(island, 0.5f, 0.2f));
            Supply(data, "alcohol", 1, Top(phCups[1]), "medicine_small_B");
            Supply(data, "ammo", 8, Top(consCup, 0.75f, 0.25f), "medicine_box_C");
            // le fusil du gardien, sur la table d'examen : on passe devant avant la salle du Brancardier
            var bed = OnTop(couch);
            foreach (float dz in new[] { -0.5f, -0.35f, -0.2f, 0.2f, 0.35f, 0.5f }) foreach (float dx in new[] { -0.1f, 0f, 0.1f }) bed.y = Mathf.Max(bed.y, OnTop(couch, dx, dz).y);   // il repose sur les bosses du matelas
            Gun(data, bed, 4f);
            Shells(data, 4, OnTop(couch, 0f, -0.62f), "consultations");
            Shells(data, 5, Top(guard, 0.8f, 0.2f), "garde");
            Shells(data, 4, Top(tray, 0.5f, 0.15f), "examen");
            Supply(data, "heal", 1, Top(guardCup, 0.3f, 0.6f), "medicine_small_A");
            Supply(data, "battery", 1, Top(deskR, 0.6f, 0.5f));
            Supply(data, "ammo", 4, Top(examCup2, 0.6f, 0.5f), "medicine_box_C");
            _ = night;

            // --- ennemis ---
            Spawn(data, "Grillé des consultations", "husk", 5.4f, 15.5f, false, "Grille");
            Spawn(data, "Grillé du hall", "husk", 23.5f, 11.2f, false, "Grille");
            MakeBoss(data, Spawn(data, "Le Brancardier", "boss_porter", 5f, 21.8f, true, "Grille", 1.22f), "boss_porter", "Le Brancardier",
                0f, 10f, 18.95f, 25f, ExamDoor, "core_ash", "Le Brancardier hurle. Il accélère.");
        }

        static void SafeRoom(DataImporter.Result data, GameObject desk)
        {
            var t = cur.fixedRoot;
            var at = Top(desk, 0.6f, 0.45f);
            var crt = PrefabFactory.HdrpMat("Ecran_CRT", new Color(0.05f, 0.08f, 0.06f), 0f, 0.8f, new Color(0.3f, 2.2f, 1.0f));
            var term = HospitalBuilder.Box(t, "Terminal de sauvegarde", at + Vector3.up * 0.19f, new Vector3(0.42f, 0.38f, 0.45f), PrefabFactory.HdrpMat("Boitier_CRT", new Color(0.7f, 0.68f, 0.6f), 0f, 0.4f));
            var save = term.AddComponent<SaveTerminal>();
            save.audioSource = SoundWiring.Source3D(term, 1f, 15f);
            save.saveClip = SoundForge.Clip("save");
            var screen = HospitalBuilder.Box(t, "Écran", term.transform.position + new Vector3(-0.215f, 0.02f, 0f), new Vector3(0.01f, 0.27f, 0.36f), crt);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(term.transform, true);
            var chest = HospitalBuilder.Box(t, "Malle", new Vector3(6.6f, 0.38f, 5.5f), new Vector3(1.0f, 0.6f, 0.6f), PrefabFactory.HdrpMat("Bois_malle", new Color(0.35f, 0.24f, 0.15f), 0f, 0.3f));
            var box = chest.AddComponent<StorageBox>();
            box.storageId = "malle";
            box.audioSource = SoundWiring.Source3D(chest, 1f, 15f);
            box.openClip = SoundForge.Clip("lid");
            SoundWiring.Loop3D(t, "Radio de garde", at, "radio", 0.25f, 9f);
        }

        // === étage ==============================================================================================

        static void FillUpper(DataImporter.Result data)
        {
            var t = cur.fixedRoot;

            // Poste infirmier x 20..30 z 5..10 : le comptoir regarde la porte, les réserves sont derrière
            var nurse = At("desk_A", 24.6f, 7.7f, 0f, "Comptoir infirmier");
            var nurse2 = At("desk_A", 26.32f, 7.7f, 0f, "Comptoir infirmier");
            At("chair_A", 24.7f, 6.6f, 172f, "Chaise infirmière"); At("chair_A", 26.4f, 6.5f, 200f, "Chaise infirmière");
            foreach (float z in new[] { 6f, 7.25f, 8.5f }) Against(Side.East, 30f, z, "locker_A", "Armoire à dossiers");
            var niCups = new[] { 5.9f, 6.46f, 7.02f }.Select(z => Against(Side.West, 20f, z, "cupboard_B", "Meuble à tiroirs")).ToArray();
            On(niCups[0], "medicine_mid_B", 0.4f, 0.5f); On(niCups[2], "medicine_big_D", 0.4f, 0.5f);
            Against(Side.West, 20f, 8.2f, "sink");
            var cart = Against(Side.South, 5f, 22.3f, "desk_C", "Chariot de soins");
            On(cart, "ms_1", 0.35f, 0.5f);
            Against(Side.South, 5f, 26.2f, "heater_B");

            // Chambre 1 x 25..30 z 12,5..17,5 : deux lits, tête sous les fenêtres, un chevet entre eux
            Against(Side.North, 17.5f, 26.1f, "bed_B", "Lit"); Against(Side.North, 17.5f, 28.9f, "bed_B", "Lit");
            var night1 = Against(Side.North, 17.5f, 27.5f, "cupboard_B", "Chevet");
            Against(Side.East, 30f, 13.4f, "sink");
            At("stool", 28.5f, 13.2f, 10f);   // près du lavabo : entre les lits, il barrait l'accès au chevet

            // Chambre 2 x 0..7,5 z 5..10
            foreach (float x in new[] { 1f, 3.75f, 6.5f }) Against(Side.South, 5f, x, "bed_B", "Lit");
            var night2 = Against(Side.South, 5f, 2.35f, "cupboard_B", "Chevet"); Against(Side.South, 5f, 5.15f, "cupboard_B", "Chevet");
            Against(Side.West, 0f, 9.2f, "sink");
            Against(Side.North, 10f, 6.3f, "locker_A", "Armoire des patients");

            // Chambre 3 x 10..17,5 z 5..10 : abandonnée en plein départ, un lit tiré de travers, le matelas parti
            Against(Side.South, 5f, 11f, "bed_B", "Lit");
            var night3 = Against(Side.South, 5f, 12.35f, "cupboard_A", "Chevet");
            At("bed_B_empty", 14.4f, 7f, 24f, "Lit tiré de travers");
            Against(Side.South, 5f, 16.6f, "bed_B_empty", "Lit sans matelas");
            Against(Side.East, 17.5f, 9.2f, "sink");
            Decal("decal_D", 13.6f, 7.5f, 30f);

            // Bureau du Dr Lask x 0..7,5 z 12,5..17,5 : il fait face à la porte
            var office = At("desk_A", 3.9f, 15.4f, 180f, "Bureau du Dr Lask");
            At("chair_A", 3.9f, 16.4f, 350f, "Fauteuil du Dr Lask");
            At("stool", 4.3f, 14.2f, 5f, "Siège du visiteur");
            foreach (float x in new[] { 0.8f, 6.7f }) Against(Side.North, 17.5f, x, "locker_A", "Bibliothèque");
            Against(Side.East, 7.5f, 14.3f, "bench", "Banquette");
            Against(Side.West, 0f, 14f, "heater_A");
            HospitalBuilder.WallMapAt(t, new Vector3(7.5f, 1.8f, 14.3f), Vector3.left, 1.1f);

            // Couloir x 0..30 z 10..12,5
            Against(Side.North, 12.5f, 11f, "bench", "Banc du couloir");
            Against(Side.South, 10f, 18.7f, "bed_A_empty", "Brancard garé", sideways: true);
            Against(Side.North, 12.5f, 23.6f, "heater_B");
            Decal("decal_A", 13f, 11.2f, 20f);
            HospitalBuilder.Poster(t, "affiche_corvane", new Vector3(9f, 1.7f, 10f), Vector3.forward, 0.75f);
            HospitalBuilder.Poster(t, "affiche_silence", new Vector3(11.2f, 1.7f, 10f), Vector3.forward, 0.75f);     // entre les chambres 2 et 3

            // Vestiaire stérile x 12,5..22,5 z 12,5..17,5 : lavage des mains à gauche, casiers et banc à droite
            foreach (float z in new[] { 13.6f, 14.7f, 15.8f }) Against(Side.West, 12.5f, z, "sink", "Lave-mains du bloc");
            HospitalBuilder.Poster(t, "affiche_mains", new Vector3(12.5f, 1.95f, 14.7f), Vector3.right, 0.65f);      // au-dessus des lave-mains
            foreach (float x in new[] { 18f, 19.3f, 20.6f, 21.8f }) Against(Side.North, 17.5f, x, "locker_A", "Vestiaire");
            var dressBench = At("bench", 20f, 14.9f, 0f, "Banc du vestiaire");
            var gowns = Against(Side.East, 22.5f, 14f, "desk_C", "Chariot de linge");

            // Bloc x 12,5..22,5 z 17,5..25 : la table au centre, sa lampe dessus, les chariots à portée de main
            HospitalBuilder.Put("operating_bed_A", cur.furniture, new Vector3(17.5f, 0f, 21f), 0f, "Table d'opération");
            HospitalBuilder.Put("operating_lamp_A_R", cur.furniture, new Vector3(17.46f, 5.61f * S, 21f), 0f, "Scialytique");
            var instruments = At("desk_C", 19.4f, 21.2f, 10f, "Chariot d'instruments");
            On(instruments, "ms_1", 0.5f, 0.6f, 100f);
            Against(Side.East, 22.5f, 21.4f, "locker_A", "Armoire stérile"); Against(Side.East, 22.5f, 22.7f, "locker_A", "Armoire stérile");
            var opCup = Against(Side.West, 12.5f, 20.2f, "cupboard_B"); Against(Side.West, 12.5f, 20.8f, "cupboard_B");
            At("stool", 16.2f, 19.9f, 30f, "Tabouret de l'anesthésiste");
            Decal("decal_C", 17.5f, 21.8f, 0f);

            // --- énigmes : le digicode du vestiaire ---
            var pad = Fixture(t, "digicode", "Digicode du vestiaire", new Vector3(19.2f, 1.35f, 12.437f), new Vector3(0f, 0f, -0.025f), new Vector3(0.18f, 0.27f, 0.05f));
            var kp = pad.AddComponent<KeypadLock>();
            kp.saveId = "vestiaire"; kp.label = "Vestiaire stérile"; kp.code = ClinicData.LockerCode;
            kp.audioSource = SoundWiring.Source3D(pad, 1f, 12f);
            kp.beepClip = SoundForge.Clip("switch"); kp.okClip = SoundForge.Clip("unlock"); kp.wrongClip = SoundForge.Clip("locked");
            kp.led = Glow(pad.transform, new Vector3(19.2f, 1.53f, 12.3f), Color.red, 1.5f, 1.2f);
            var locker = cur.Door(LockerDoor);
            locker.requiredFlags = new[] { "code:vestiaire" };
            locker.flagMessage = "Un digicode à quatre chiffres commande la serrure.";

            Doc(data, "clinique_bloc", Top(gowns, 0.5f, 0.3f));
            Doc(data, "clinique_chirurgien", Top(dressBench, 0.3f));
            Supply(data, "ammo", 12, Top(gowns, 0.5f, 0.75f), "medicine_box_C");
            Supply(data, "heal", 1, Top(opCup), "medicine_small_A");
            Supply(data, "alcohol", 1, Top(night1), "medicine_small_B");
            Supply(data, "bandage", 1, Top(night2));
            Supply(data, "battery", 1, Top(night3, 0.5f, 0.3f));
            Supply(data, "ammo", 6, Top(nurse, 0.3f, 0.5f), "medicine_box_C");
            Shells(data, 5, Top(nurse2, 0.7f, 0.5f), "etage");
            Supply(data, "heal", 1, Top(office, 0.7f, 0.5f), "medicine_small_A");
            _ = nurse2;

            Spawn(data, "Grillé du couloir de l'étage", "husk", 8f, 11.2f, false, "Grille");
            Spawn(data, "Grillé de la chambre 3 (fait le mort)", "husk", 15.6f, 8.8f, true, "Grille");
            var relays = new[] { Relay(t, "Relais ouest", new Vector3(13.1f, 0f, 24.4f)), Relay(t, "Relais est", new Vector3(21.9f, 0f, 18.2f)) };
            var vane = MakeBoss(data, Spawn(data, "Le Chirurgien", "boss_surgeon", 16.4f, 22.5f, true, "Monteur"), "boss_surgeon", "Dr Vane, le Chirurgien",
                12.5f, 22.5f, 18.95f, 25f, TheatreDoor, "core_storm", "« Patient suivant. »");
            vane.relays = relays;
            vane.blockClip = SoundForge.Clip("arc");
            vane.shieldGlow = Glow(vane.transform, vane.transform.position + new Vector3(0f, 1.6f, 0.5f), new Color(0.25f, 0.95f, 1f), 18f, 5f);
            foreach (var r in relays) r.boss = vane;
        }

        // === sous-sol ============================================================================================

        static void FillBasement(DataImporter.Result data)
        {
            var t = cur.fixedRoot;
            var steel = PrefabFactory.HdrpMat("Metal_peint_use", new Color(0.33f, 0.36f, 0.34f), 0.15f, 0.32f);

            // Couloir : tuyaux sous plafond sur toute la longueur
            for (int i = 0; i < 12; i++)
            {
                HospitalBuilder.Put("pipe_B", cur.furniture, new Vector3(i * C + C / 2, 3.45f, 12.3f), 90f, "Tuyau");
                HospitalBuilder.Put("pipe_B", cur.furniture, new Vector3(i * C + C / 2, 3.3f, 12.3f), 90f, "Tuyau");
            }
            Against(Side.South, 10f, 22f, "bed_A_empty", "Brancard vers la morgue", sideways: true);
            Decal("decal_C", 9f, 11.2f, 0f); Decal("decal_D", 24f, 11.3f, 90f);

            // Local technique x 0..7,5 z 5..10 : le tableau au mur du fond, l'établi à côté
            var bench = Against(Side.East, 7.5f, 7.2f, "desk_B", "Établi");
            Against(Side.West, 0f, 8.6f, "locker_A", "Armoire à outils");
            At("stool", 6.2f, 7.1f, 40f);
            for (int i = 0; i < 3; i++) HospitalBuilder.Put("pipe_B", cur.furniture, new Vector3(i * C + C / 2, 2.9f, 5.2f), 90f, "Tuyau");
            HospitalBuilder.Poster(t, "danger_ht", new Vector3(1.1f, 1.6f, 5f), Vector3.forward, 0.5f);

            // Réserve x 12,5..20 z 5..10 : lits et meubles remisés, rangés contre les murs
            foreach (float x in new[] { 13.2f, 14.3f }) Against(Side.South, 5f, x, "bed_A_empty", "Brancard remisé");
            Against(Side.South, 5f, 16f, "bed_B_empty", "Lit remisé"); Against(Side.South, 5f, 17.4f, "bed_B_empty", "Lit remisé");
            var stock = new[] { 6.5f, 7.06f, 7.62f, 8.18f }.Select(z => Against(Side.East, 20f, z, "cupboard_B", "Meuble remisé")).ToArray();
            On(stock[1], "medicine_shelf", 0.45f, 0.5f);
            Against(Side.North, 10f, 18.6f, "locker_A", "Armoire remisée");
            Against(Side.West, 12.5f, 9f, "heater_B");

            // Hydrothérapie x 12,5..22,5 z 12,5..17,5 : deux bains, deux douches à rideau, lavabos
            Against(Side.North, 17.5f, 14.1f, "morgue_bath", "Bain d'hydrothérapie");
            At("morgue_bath", 13.9f, 14.6f, 0f, "Bain d'hydrothérapie");
            foreach (float z in new[] { 13.5f, 15.3f })
            {
                var sh = Against(Side.East, 22.5f, z, "shower", "Douche");
                HospitalBuilder.Put(z < 14f ? "shower_curtain" : "shower_curtain_B", cur.furniture, sh.transform.position, sh.transform.eulerAngles.y, "Rideau de douche");
            }
            Against(Side.South, 12.5f, 18.4f, "sink"); Against(Side.South, 12.5f, 19.5f, "sink");
            Decal("decal_D", 18f, 15f, 45f);

            // Morgue x 12,5..25 z 17,5..25 : le mur de tiroirs à l'ouest, les tables au milieu, la paillasse au nord
            Drawers(new[] { 18.75f, 21.25f, 23.75f });
            At("bed_A", 17.4f, 22.6f, 0f, "Chariot mortuaire"); At("bed_A", 19.6f, 22.6f, 0f, "Chariot mortuaire");
            Against(Side.North, 25f, 22.6f, "morgue_sink", "Paillasse de la morgue");
            var clerk = Against(Side.East, 25f, 19.6f, "desk_B", "Bureau du registre");
            At("stool", 23.9f, 19.6f, 0f);
            Against(Side.East, 25f, 21.6f, "locker_A", "Armoire de la morgue");
            Decal("decal_C", 20.5f, 20.2f, 25f);

            // --- énigmes : la vanne, puis les disjoncteurs ---
            // la conduite descend du plafond au sol ; le volant manque, il reste le logement carré
            var valve = Fixture(t, "vanne_murale", "Vanne de vidange", new Vector3(20.6f, 1.1f, 17.321f), new Vector3(0f, 0f, -0.11f), new Vector3(0.3f, 0.58f, 0.46f));
            var pipe = valve.AddComponent<CapsuleCollider>();
            pipe.radius = 0.07f; pipe.height = 3.05f; pipe.center = new Vector3(0f, 0.425f, 0f);
            var vs = valve.AddComponent<ItemSocket>();
            vs.requiredItem = data.items.Get("valve"); vs.saveId = "vanne";
            vs.examineMessage = "Une vanne de vidange. Le volant a disparu, il ne reste qu'un logement carré.";
            vs.doneMessage = "La vanne cède. Derrière la porte, l'eau s'en va en grondant.";
            vs.afterMessage = "La morgue est vidée.";
            vs.audioSource = SoundWiring.Source3D(valve, 1.5f, 25f);
            vs.doneClip = SoundForge.Clip("slide");
            vs.showWhenDone = ItemModel(t, "valve", new Vector3(20.6f, 1.1f, 16.911f), Quaternion.Euler(-90f, 0f, 0f), 1.15f);
            vs.showWhenDone.SetActive(false);
            var morgue = cur.Door(MorgueDoor);
            morgue.requiredFlags = new[] { "pose:vanne" };
            morgue.flagMessage = "De l'eau filtre sous la porte. La pression la tient fermée. Il faut vidanger.";
            cur.Door(TechDoor).unlockMessage = "Le panneton accroche, puis cède.";

            var board = new GameObject("Disjoncteurs du bloc"); board.transform.SetParent(t);
            board.transform.position = new Vector3(3.8f, 1.4f, 5.2f);
            var seq = board.AddComponent<SwitchSequence>();
            seq.saveId = "bloc"; seq.order = ClinicData.BreakerOrder; seq.powerZone = "bloc";
            seq.doneMessage = "Les quatre voyants tiennent. Deux étages plus haut, les ventilateurs du bloc repartent.";
            seq.audioSource = SoundWiring.Source3D(board, 1.5f, 20f);
            seq.switchClip = SoundForge.Clip("switch"); seq.doneClip = SoundForge.Clip("breaker"); seq.failClip = SoundForge.Clip("zap");
            foreach (var (id, label, x) in new[] { ("gaz", "GAZ", 5.3f), ("lumiere", "LUMIÈRE", 4.3f), ("air", "AIR", 3.3f), ("eau", "EAU", 2.3f) })
            {
                var b = HospitalBuilder.Box(board.transform, "Disjoncteur " + label, new Vector3(x, 1.4f, 5.13f), new Vector3(0.34f, 0.5f, 0.14f), steel);
                var sw = b.AddComponent<SequenceSwitch>();
                sw.id = id; sw.label = label; sw.sequence = seq;
                sw.led = Glow(b.transform, new Vector3(x, 1.75f, 5.3f), new Color(0.3f, 1f, 0.4f), 1.5f, 1.2f);
                sw.led.enabled = false;
                Label(b.transform, label, new Vector3(x, 1.55f, 5.21f));
            }

            Key(data, "tech_key", Top(clerk, 0.5f, 0.25f));
            Doc(data, "clinique_morgue", Top(clerk, 0.5f, 0.6f));
            Doc(data, "clinique_vanne", Top(stock[3]));
            Supply(data, "ammo", 10, Top(stock[2], 0.4f, 0.5f), "medicine_box_C");
            Shells(data, 5, Top(stock[2], 0.4f, 0.12f), "sous-sol");
            Supply(data, "alcohol", 1, Top(stock[0]), "medicine_small_B");
            Supply(data, "bandage", 1, Top(bench, 0.5f, 0.3f));
            Supply(data, "heal", 1, Top(bench, 0.5f, 0.7f), "medicine_small_A");

            Spawn(data, "Grillé du sous-sol", "husk", 6f, 11.2f, false, "Grille");
            var sleeper = Spawn(data, "Grillé du local technique (fait le mort)", "husk", 2.2f, 7f, true, "Grille");
            UnityEventTools.AddPersistentListener(seq.onFailed, sleeper.Wake);
            var brood = MakeBoss(data, Spawn(data, "La Couveuse", "boss_brood", 21.4f, 21f, true, "Rampeur", 1.15f), "boss_brood", "La Couveuse",
                12.5f, 25f, 18.95f, 25f, MorgueDoor, "core_silence", "Elle appelle. Près des tiroirs, on lui répond.");
            var child = Spawn(data, "Rampeur de la morgue", "skitter", 15.8f, 20.6f, true, "Rampeur", 0.8f);
            UnityEventTools.AddPersistentListener(brood.onEnraged, child.Wake);
        }

        /// <summary>Portes et plateaux des tiroirs, aux cotes de la scène d'exemple du pack. Quelques-uns sont ouverts.</summary>
        static void Drawers(float[] walls, float wall = 12.5f)
        {
            float x = wall + 0.0625f;
            int n = 0;
            foreach (float wz in walls)
                for (int col = 0; col < 3; col++)
                    for (int row = 0; row < 3; row++, n++)
                    {
                        float hinge = wz + (-1.944f + col * 1.335f) * S, y = (1.5f + row) * S;
                        bool open = n is 4 or 9 or 21, trayOut = n == 9;
                        HospitalBuilder.Put("morgue_doors", cur.furniture, new Vector3(x, y, hinge), open ? 272f : 180f, open ? "Tiroir ouvert" : "Tiroir");
                        if (open)
                            HospitalBuilder.Put("morgue_bed", cur.furniture, new Vector3(x + (trayOut ? 0.6f : -1.2f) * S, y - 0.224f * S, hinge + 0.61f * S), 90f, "Plateau");
                    }
        }

        // --- petits montages ----------------------------------------------------------------------------------

        /// <summary>Un panneau pendu au plafond par deux tiges, lisible depuis le sud. Son bas reste au-dessus des têtes.</summary>
        static void HangingSign(Transform t, string image, Vector3 center, float width, float height)
        {
            const float ceiling = 3.75f, depth = 0.03f;
            var steel = PrefabFactory.HdrpMat("Metal_peint_use", new Color(0.33f, 0.36f, 0.34f), 0.15f, 0.32f);
            void Bar(string name, Vector3 at, Vector3 size) => Object.DestroyImmediate(HospitalBuilder.Box(t, name, at, size, steel).GetComponent<Collider>());
            Bar("Panneau suspendu", center, new Vector3(width, height, depth));
            float top = center.y + height / 2f;
            foreach (int side in new[] { -1, 1 })
                Bar("Tige du panneau", new Vector3(center.x + side * width * 0.4f, (top + ceiling) / 2f, center.z), new Vector3(0.015f, ceiling - top, 0.015f));
            HospitalBuilder.Poster(t, image, center + Vector3.back * (depth / 2f - HospitalBuilder.WallOffset), Vector3.back, width);
        }

        /// <summary>Une borne Corvane : un pied d'acier peint, et le logement hexagonal où se visse un noyau.</summary>
        static void Socket(Transform t, ItemDefinition item, Vector3 at, string examine, string done)
        {
            var paint = PrefabFactory.HdrpMat("Metal_peint_use", new Color(0.33f, 0.36f, 0.34f), 0.15f, 0.32f);
            var dark = PrefabFactory.HdrpMat("Relais_corvane", new Color(0.12f, 0.16f, 0.18f), 0.6f, 0.45f);
            var go = HospitalBuilder.Box(t, "Socle : " + item.displayName, at + Vector3.up * 0.47f, new Vector3(0.3f, 0.94f, 0.3f), paint);
            HospitalBuilder.Box(t, "Embase", at + Vector3.up * 0.04f, new Vector3(0.44f, 0.08f, 0.44f), dark);
            Hexagon(t, at + Vector3.up * 0.97f, 0.17f, 0.06f, dark);
            var s = go.AddComponent<ItemSocket>();
            var focus = new GameObject("Dessus").transform;
            focus.SetParent(t); focus.position = at + Vector3.up * 1.08f;
            s.focusPoint = focus;
            s.requiredItem = item; s.saveId = item.id;
            s.examineMessage = examine; s.doneMessage = done; s.afterMessage = "Le noyau est vissé à fond. Il ne bougera plus.";
            s.audioSource = SoundWiring.Source3D(go, 1.5f, 20f);
            s.doneClip = SoundForge.Clip(item.id);   // chaque noyau a sa voix
            s.showWhenDone = ItemModel(t, item.id, at + Vector3.up * 1.12f, Quaternion.identity, 1.2f);
            s.showWhenDone.SetActive(false);
        }

        /// <summary>Un prisme hexagonal plein : trois barres croisées à 60°.</summary>
        static void Hexagon(Transform parent, Vector3 at, float radius, float height, Material m)
        {
            for (int i = 0; i < 3; i++)
            {
                var b = HospitalBuilder.Box(parent, "Hexagone", at, new Vector3(radius * 1.732f, height, radius), m);
                b.transform.rotation = Quaternion.Euler(0f, i * 60f, 0f);
                Object.DestroyImmediate(b.GetComponent<Collider>());
            }
        }

        static ShieldRelay Relay(Transform t, string name, Vector3 at)
        {
            var mat = PrefabFactory.HdrpMat("Relais_corvane", new Color(0.12f, 0.16f, 0.18f), 0.6f, 0.45f);
            var go = HospitalBuilder.Box(t, name, at + Vector3.up * 0.8f, new Vector3(0.6f, 1.6f, 0.5f), mat);
            var r = go.AddComponent<ShieldRelay>();
            r.audioSource = SoundWiring.Source3D(go, 1.5f, 22f);
            r.cutClip = SoundForge.Clip("breaker"); r.rearmClip = SoundForge.Clip("charge");
            r.glow = Glow(go.transform, at + Vector3.up * 1.9f, new Color(0.25f, 0.95f, 1f), 14f, 4.5f);
            return r;
        }

        static Light Glow(Transform parent, Vector3 at, Color c, float candela, float range)
        {
            var go = new GameObject("Lueur");
            go.transform.position = at;
            go.transform.SetParent(parent, true);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = candela; l.shadows = LightShadows.None;
            go.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            return l;
        }

        /// <summary>Un appareil fixé au mur (modèle 3D), avec la boîte qui permet de le viser.</summary>
        static GameObject Fixture(Transform parent, string model, string name, Vector3 at, Vector3 center, Vector3 size)
        {
            ObjectFactory.EnsureBuilt();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ObjectFactory.Prefab(model), parent);
            go.name = name;
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.center = center; box.size = size;
            return go;
        }

        static void Label(Transform parent, string text, Vector3 at)
        {
            var go = new GameObject("Étiquette " + text);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // lisible depuis le nord
            go.transform.SetParent(parent, true);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 48; tm.characterSize = 0.014f;
            tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(0.9f, 0.85f, 0.7f);
        }

        static GameObject KeyItem(Transform t, DataImporter.Result data, string id, Vector3 at)
        {
            var item = data.items.Get(id);
            var go = ItemModel(t, id, at + Vector3.up * (id.StartsWith("core_") ? 0.04f : id == "valve_wheel" ? 0.018f : 0.002f), Quaternion.Euler(0f, 30f, 0f), 1f);
            go.name = "Objet : " + item.displayName;
            var col = go.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.16f;
            var pk = go.AddComponent<Pickup>();
            pk.item = item; pk.saveId = "clinique-" + id;
            pk.pickupClip = SoundForge.Clip("pickup");
            return go;
        }

        /// <summary>Petits modèles assemblés pour les objets nouveaux (clé, volant, axe, noyaux).</summary>
        static GameObject ItemModel(Transform parent, string id, Vector3 at, Quaternion rot, float scale)
        {
            if ((ObjectFactory.Prefab(id) ?? (id.EndsWith("_key") ? ObjectFactory.Prefab("cons_key") : null)) is { } made)
            {
                var real = (GameObject)PrefabUtility.InstantiatePrefab(made, parent);
                real.name = "Modele " + id;
                foreach (var c in real.GetComponentsInChildren<Collider>()) c.enabled = false;
                real.transform.SetPositionAndRotation(at, rot);
                real.transform.localScale = Vector3.one * scale;
                if (id == "core_ash") Glow(real.transform, at, new Color(1f, 0.2f, 0.03f), 5f, 2.5f);
                else if (id == "core_storm") Glow(real.transform, at, new Color(0.12f, 0.7f, 1f), 6f, 2.5f);
                else if (id == "core_silence") Glow(real.transform, at, new Color(0.05f, 0.025f, 0.09f), 1.2f, 2.5f);
                return real;
            }
            var root = new GameObject("Modele " + id);
            root.transform.SetParent(parent);
            void Part(PrimitiveType type, Vector3 p, Vector3 euler, Vector3 size, Material m)
            {
                var g = GameObject.CreatePrimitive(type);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(euler); g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            var steel = PrefabFactory.HdrpMat("Acier_objet", new Color(0.6f, 0.6f, 0.58f), 1f, 0.6f, new Color(0.05f, 0.05f, 0.045f));
            void Stem() => Part(PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.03f, 0.16f, 0.03f), steel);
            void Wheel()
            {
                var red = PrefabFactory.HdrpMat("Fonte_rouge", new Color(0.5f, 0.07f, 0.05f), 0.4f, 0.4f, new Color(0.06f, 0.008f, 0.005f));
                const int n = 12; const float r = 0.13f;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 360f / n;
                    var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    Part(PrimitiveType.Cube, dir * r, new Vector3(0f, a, 0f), new Vector3(0.075f, 0.028f, 0.028f), red);
                }
                Part(PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.25f, 0.018f, 0.022f), red);
                Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0f, 90f, 0f), new Vector3(0.25f, 0.018f, 0.022f), red);
                Part(PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.06f, 0.02f, 0.06f), red);
            }
            // ampoule Corvane : un tube de verre entre deux culots hexagonaux, et ce qu'il retient
            void Core(string mat, Color glass, Color light, float shine, float candela)
            {
                Part(PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.09f, 0.075f, 0.09f), PrefabFactory.HdrpMat(mat, glass, 0f, 0.95f, light * shine));
                foreach (float y in new[] { -0.085f, 0.085f })
                    for (int i = 0; i < 3; i++) Part(PrimitiveType.Cube, new Vector3(0f, y, 0f), new Vector3(0f, i * 60f, 0f), new Vector3(0.104f, 0.028f, 0.06f), steel);
                Glow(root.transform, Vector3.zero, light, candela, 2.5f);
            }
            switch (id)
            {
                case "valve_wheel": Wheel(); break;
                case "valve_stem": Stem(); root.transform.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 90f); break;
                case "valve": Wheel(); Stem(); break;
                case "core_ash": Core("Noyau_cendre", new Color(0.3f, 0.09f, 0.03f), new Color(1f, 0.2f, 0.03f), 0.9f, 5f); break;
                case "core_storm": Core("Noyau_foudre", new Color(0.1f, 0.35f, 0.42f), new Color(0.12f, 0.7f, 1f), 1.5f, 6f); break;
                case "core_silence": Core("Noyau_silence", new Color(0.012f, 0.01f, 0.016f), new Color(0.05f, 0.025f, 0.09f), 0.12f, 1.2f); break;
                default:   // clé
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.05f), Vector3.zero, new Vector3(0.05f, 0.004f, 0.05f), steel);
                    Part(PrimitiveType.Cube, new Vector3(0f, 0f, -0.015f), Vector3.zero, new Vector3(0.012f, 0.008f, 0.09f), steel);
                    Part(PrimitiveType.Cube, new Vector3(0.014f, 0f, -0.05f), Vector3.zero, new Vector3(0.02f, 0.008f, 0.02f), steel);
                    break;
            }
            root.transform.SetPositionAndRotation(at, rot);
            root.transform.localScale = Vector3.one * scale;
            return root;
        }

        // --- ennemis et boss ---------------------------------------------------------------------------------

        static EnemyBrain Spawn(DataImporter.Result data, string name, string type, float x, float z, bool dormant, string model, float scale = 1f)
        {
            var e = TestSceneBuilder.Enemy(cur.liveRoot, name, data.enemies[type], new Vector3(x, 0f, z), dormant, model);
            if (scale != 1f)
            {
                e.transform.localScale = Vector3.one * scale;
                e.eyeHeight *= scale;   // en mètres, il ne suit pas l'échelle
                var ca = e.GetComponent<CharacterAnimation>();
                if (ca) { ca.walkRef *= scale; ca.runRef *= scale; }
            }
            return e;
        }

        /// <summary>L'arène (x0..x1, z0..z1) commence 1,45 m après la porte, pour qu'elle ne se referme pas sur le héros.</summary>
        static Boss MakeBoss(DataImporter.Result data, EnemyBrain e, string id, string title, float x0, float x1, float z0, float z1, DoorDef seal, string rewardId, string rage)
        {
            e.saveId = id;
            var b = e.gameObject.AddComponent<Boss>();
            var arena = new Bounds();
            arena.SetMinMax(new Vector3(x0, cur.y - 1f, z0), new Vector3(x1, cur.y + 4f, z1));
            b.title = title; b.arena = arena; b.seals = new[] { cur.Door(seal) }; b.enrageMessage = rage;
            var atk = e.gameObject.AddComponent<BossAttack>();
            (atk.kind, atk.windupClip, atk.strikeClip, atk.crashClip) = id switch
            {
                "boss_porter" or "boss_stoker" => (BossAttack.Kind.Charge, SoundForge.Clip("boss_charge"), SoundForge.Clip("alert"), SoundForge.Clip("clang")),
                "boss_brood" or "boss_matron" => (BossAttack.Kind.Leap, SoundForge.Clip("boss_leap"), SoundForge.Clip("screech"), SoundForge.Clip("thud")),
                _ => (BossAttack.Kind.Discharge, SoundForge.Clip("boss_arc"), SoundForge.Clip("arc"), null),
            };
            b.reward = KeyItem(cur.liveRoot, data, rewardId, e.transform.position);
            b.reward.SetActive(false);
            return b;
        }
    }
}
