using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Construit le rez-de-chaussée du centre hospitalier Saint-Volt (urgences) avec les prefabs du jeu
    /// (fabriqués depuis le pack hôpital), à partir d'un plan en cases de 2,5 m.
    /// Les murs se posent seuls entre deux pièces différentes ; les portes, le mobilier, les lumières,
    /// les objets et les ennemis sont décrits plus bas. Scène : Assets/Ashgrid/Scenes/Hopital_RDC.unity.
    /// </summary>
    public static class HospitalBuilder
    {
        const string ScenePath = "Assets/Ashgrid/Scenes/Hopital_RDC.unity";
        const float C = PrefabFactory.Cell;          // 2,5 m
        const float H = PrefabFactory.CeilingHeight; // 3,75 m
        internal const float WallOffset = 0.0625f;            // les murs sont des faces simples, posées juste devant l'arête

        // Plan du rez-de-chaussée. Une lettre = une pièce, « . » = rien. Le nord est en haut.
        static readonly string[] RdcPlan =
        {
            "SSSS..AAAA.KKKK",
            "SSSS..AAAA.KKKK",
            "SSSS..AAAA.KKKK",
            "CCCCCCCCCCCCCCC",
            ".BBB.PP.TT.RRR.",
            ".BBB.PP.TT.RRR.",
            "...........RRR.",
        };

        internal class Room
        {
            public string name, floor, wall, zone;
            public GridLight.Mode light = GridLight.Mode.Steady;
            public string lamp = "lamp_B";
            /// <summary>Habillage (<see cref="Dresser"/>) ; voûte : « x » ou « z », l'axe du berceau ; tall : deux hauteurs de mur.</summary>
            public string skin, vault;
            public bool tall;
        }

        static readonly Dictionary<char, Room> RdcRooms = new()
        {
            { 'S', new Room { name = "Sas des ambulances", floor = "rubberFloorPlane_B", wall = "wallA", zone = "secours", light = GridLight.Mode.Buzz } },
            { 'C', new Room { name = "Couloir des urgences", floor = "floorPlane", wall = "wallA", zone = "secours" } },
            { 'A', new Room { name = "Accueil", floor = "rubberFloorPlane_A", wall = "wallB", zone = "secours", lamp = "lamp_A", light = GridLight.Mode.Dying } },
            { 'K', new Room { name = "Cafétéria Rusty's", floor = "rubberFloorPlane_B", wall = "wallB", zone = "cafeteria", lamp = "lamp_A" } },
            { 'B', new Room { name = "Box d'examen", floor = "rubberFloorPlane_A", wall = "wallB", zone = "secours", light = GridLight.Mode.Dying } },
            { 'P', new Room { name = "Pharmacie", floor = "floorPlane", wall = "wallA", zone = "secours", light = GridLight.Mode.Buzz } },
            { 'T', new Room { name = "Toilettes", floor = "floorPlane", wall = "wallA", zone = "secours", light = GridLight.Mode.Dead } },
            { 'R', new Room { name = "Radiologie", floor = "rubberFloorPlane_A", wall = "wallB", zone = "radiologie", lamp = "lamp_A" } },
        };

        // Portes : cellule au nord de l'arête (c, r) ; la cellule (c, r+1) est au sud.
        /// <summary>Une porte au bord sud de la case (c, r), ou à son bord est (side). « Libre » : une ouverture, sans mur ni porte.</summary>
        internal struct DoorDef { public int c, r; public bool side; public string set; public string item, power, locked; }
        static readonly DoorDef[] RdcDoors =
        {
            new() { c = 1, r = 2, set = "Porte_large" },
            new() { c = 7, r = 2, set = "Porte_double" },
            new() { c = 12, r = 2, set = "Porte_A" },
            new() { c = 2, r = 3, set = "Porte_B" },
            new() { c = 5, r = 3, set = "Porte_A" },
            new() { c = 8, r = 3, set = "Porte_B" },
            new() { c = 12, r = 3, set = "Porte_double", power = "radiologie", locked = "Portes automatiques de la radiologie. Sans courant, elles ne bougent pas." },
        };

        // Fenêtres sur la façade nord (cellules de la rangée 0)
        static readonly HashSet<int> RdcWindows = new() { 7, 9, 12, 14 };

        // le niveau en cours de construction (le rez-de-chaussée, ou la clinique de ClinicBuilder)
        static string[] Plan = RdcPlan;
        static Dictionary<char, Room> Rooms = RdcRooms;
        static DoorDef[] Doors = RdcDoors;
        static HashSet<int> NorthWindows = RdcWindows;
        /// <summary>Mur particulier sur une arête (colonne, rangée, dc, dr) : fenêtre, ascenseur, tiroirs de morgue.</summary>
        static Dictionary<(int, int, int, int), string> WallAt = new();

        internal static void UseLayout(string[] plan, Dictionary<char, Room> rooms, DoorDef[] doors, HashSet<int> windows, Dictionary<(int, int, int, int), string> wallAt = null)
        {
            Plan = plan; Rooms = rooms; Doors = doors; NorthWindows = windows; WallAt = wallAt ?? new();
            cache.Clear();
        }

        static int Rows => Plan.Length;
        static int Cols => Plan[0].Length;
        static char At(int c, int r) => r < 0 || r >= Rows || c < 0 || c >= Cols ? '.' : Plan[r][c];
        static float X0(int c) => c * C;
        static float Z0(int r) => (Rows - 1 - r) * C;     // bas (sud) de la case
        static Vector3 Center(int c, int r) => new(X0(c) + C / 2, 0f, Z0(r) + C / 2);

        static readonly Dictionary<string, GameObject> cache = new();
        internal static GameObject P(string name)
        {
            if (cache.TryGetValue(name, out var g)) return g;
            var guid = AssetDatabase.FindAssets($"{name} t:Prefab", new[] { PrefabFactory.Out })
                .FirstOrDefault(x => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(x)) == name);
            g = guid != null ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            if (!g) Debug.LogWarning($"[Hôpital] prefab introuvable : {name}");
            cache[name] = g;
            return g;
        }

        internal static GameObject Put(string prefab, Transform parent, Vector3 pos, float rotY, string label = null)
        {
            var src = P(prefab);
            if (!src) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
            if (label != null) go.name = label;
            return go;
        }

        [MenuItem("Ashgrid/Scènes/Construire l'hôpital (rez-de-chaussée)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Build()
        {
            UseLayout(RdcPlan, RdcRooms, RdcDoors, RdcWindows);
            if (!CharacterFactory.Prefab("Grille")) CharacterFactory.Build();
            if (!WeaponFactory.HandPrefab()) WeaponFactory.Build();
            if (!WeaponFactory.ShotgunPrefab()) WeaponFactory.BuildShotgun();
            ObjectFactory.EnsureBuilt();
            SoundWiring.EnsureSounds();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = DataImporter.Import();
            SoundWiring.Steps(data.steps);

            // --- le jeu ---
            var game = new GameObject("Jeu");
            var gm = game.AddComponent<GameManager>();
            gm.tuning = data.tuning; gm.items = data.items; gm.recipes = data.recipes;
            gm.heroes = data.heroes; gm.hero = data.heroes.Length > 0 ? data.heroes[0] : null;
            gm.startInventory = data.startInventory;
            gm.storages = data.storages;
            gm.documents = data.documents.Values.ToArray();
            game.AddComponent<PowerGrid>();
            game.AddComponent<HudGui>().art = data.hud;
            SoundWiring.Ambience(game, new Vector3(18.75f, 1.5f, 8.75f), 26f);
            Atmosphere(game.transform, "Assets/Ashgrid/Settings/Volume_Hopital.asset");

            // --- le bâtiment ---
            var building = new GameObject("Batiment").transform;
            Shell(building);
            var doors = new GameObject("Portes").transform; doors.SetParent(building);
            var placed = Doors.Select(d => (d, PlaceDoor(doors, d, data))).ToArray();
            var map = game.AddComponent<LevelMap>();
            map.cell = C;
            map.floors = new[] { MapFloor("Rez-de-chaussée", 0f, RdcPlan, RdcRooms, placed) };

            // --- mobilier ---
            var furniture = new GameObject("Mobilier").transform; furniture.SetParent(building);
            Furnish(furniture);
            Posters(building);

            // --- navigation (avant les personnages) ---
            var nav = building.gameObject.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.agentTypeID = 0;
            nav.overrideVoxelSize = true; nav.voxelSize = 0.06f;   // une porte fait 0,80 m : au pas par défaut, elle se bouche
            nav.BuildNavMesh();
            var navPath = "Assets/Ashgrid/Scenes/Hopital_RDC_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(nav.navMeshData, navPath);

            // --- lumières ---
            var lights = new GameObject("Lumieres").transform;
            Lights(lights);

            // --- énigme du fusible, objets, documents ---
            var props = new GameObject("Objets").transform;
            Gameplay(props, data);

            // --- le héros et les ennemis ---
            var player = TestSceneBuilder.BuildPlayer(data, new Vector3(3.2f, 0f, 11.2f));
            player.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            var enemies = new GameObject("Ennemis").transform;
            TestSceneBuilder.Enemy(enemies, "Grillé du couloir", data.enemies["husk"], new Vector3(21f, 0f, 8.8f), false, "Grille");
            var sleeper = TestSceneBuilder.Enemy(enemies, "Grillé du box (fait le mort)", data.enemies["husk"], new Vector3(5.8f, 0f, 6.6f), true, "Grille");
            TestSceneBuilder.Enemy(enemies, "Rampeur de la radiologie", data.enemies["skitter"], new Vector3(31f, 0f, 2.5f), false, "Rampeur");
            // le leurre du box réveille le mort
            var bait = props.GetComponentsInChildren<Pickup>().FirstOrDefault(p => p.item && p.item.id == "fuse_dead");
            if (bait) UnityEditor.Events.UnityEventTools.AddPersistentListener(bait.onTaken, sleeper.Wake);

            RecordPrefabs();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Hôpital] {ScenePath} : {building.GetComponentsInChildren<Transform>().Length} objets de décor, " +
                      $"{Object.FindObjectsByType<Interactable>().Length} objets utilisables, {Object.FindObjectsByType<Light>().Length} lumières, " +
                      $"navmesh {(nav.navMeshData ? "ok" : "absente")}");
        }

        /// <summary>Sols, plafonds et murs, d'après le plan en cours.</summary>
        internal static void Shell(Transform building)
        {
            var shell = new GameObject("Murs, sols, plafonds").transform; shell.SetParent(building);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    char id = At(c, r);
                    if (id == '.') continue;
                    var room = Rooms[id];
                    var ctr = Center(c, r);
                    if (room.floor != null) Dress(Put(room.floor, shell, ctr, 0f), room);
                    float top = room.tall ? 2f * H : H;
                    if (room.vault == null) Dress(Put("Plafond", shell, ctr + Vector3.up * top, 0f), room);
                    else Vault(shell, c, r, room);
                    // murs : vers chaque voisin d'une autre pièce (ou du vide)
                    Edge(shell, c, r, 0, -1, room);   // nord
                    Edge(shell, c, r, 0, 1, room);    // sud
                    Edge(shell, c, r, -1, 0, room);   // ouest
                    Edge(shell, c, r, 1, 0, room);    // est
                }
            if (Dresser != null) { Corners(shell); Blinds(shell); }
            // les murs du pack n'ont qu'une face : sans ceci, l'éclair de l'orage les traverse
            foreach (var r in shell.GetComponentsInChildren<Renderer>().Where(r => r.name != "vitre" && r.name != "Ombre"))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }

        /// <summary>
        /// À appeler avant d'enregistrer une scène : note les réglages faits par script sur les prefabs posés.
        /// Sans cela Unity peut les perdre (une porte à énigme se retrouvait sans verrou).
        /// </summary>
        internal static void RecordPrefabs()
        {
            foreach (var c in Object.FindObjectsByType<Component>(FindObjectsInactive.Include))
                if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>
        /// Des volumes invisibles qui n'ont qu'une ombre, derrière les murs du dehors et sur les plafonds : la lune n'entre que par les fenêtres.
        /// </summary>
        static void Blinds(Transform shell)
        {
            var m = PrefabFactory.HdrpMat("Ombre", Color.black, 0f, 0f);
            var root = new GameObject("Ombres").transform; root.SetParent(shell);
            void Shade(Vector3 at, Vector3 size)
            {
                var b = Box(root, "Ombre", at, size, m);
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.BatchingStatic);
            }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (At(c, r) == '.') continue;
                    var room = Rooms[At(c, r)];
                    float top = room.tall ? 2f * H : room.vault != null ? H + 0.8f : H;
                    Shade(Center(c, r) + Vector3.up * (top + 0.1f), new Vector3(C + 0.3f, 0.1f, C + 0.3f));
                    foreach (var (dc, dr) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                    {
                        if (At(c + dc, r + dr) != '.' || DoorOnEdge(c, r, dc, dr) == "Libre") continue;
                        var outward = new Vector3(dc, 0f, -dr); var along = new Vector3(Mathf.Abs(dr), 0f, Mathf.Abs(dc));
                        var at = Center(c, r) + outward * (C / 2 + 0.08f);
                        void Part(float a0, float a1, float y0, float y1) => Shade(at + along * (a0 + a1) / 2f + Vector3.up * (y0 + y1) / 2f, along * (a1 - a0) + new Vector3(Mathf.Abs(dc), 0f, Mathf.Abs(dr)) * 0.1f + Vector3.up * (y1 - y0));
                        float h = C / 2 + 0.1f;
                        if (WallAt.TryGetValue((c, r, dc, dr), out var w) && w.Contains("fenetre"))
                        { Part(-h, -0.74f, 0f, top); Part(0.74f, h, 0f, top); Part(-h, h, 0f, 0.9f); Part(-h, h, 3.14f, top); }
                        else Part(-h, h, 0f, top);
                    }
                }
        }

        /// <summary>
        /// Les murs se tiennent à 6 cm de l'arête : un angle saillant laisse un jour. Un montant le bouche, aux couleurs de la pièce
        /// (bas de mur jusqu'à 1,25 m, enduit au-dessus). Rien au milieu d'un passage libre.
        /// </summary>
        static void Corners(Transform shell)
        {
            for (int r = -1; r < Rows; r++)
                for (int c = -1; c < Cols; c++)
                {
                    // les quatre cases autour du coin sud-est de (c, r)
                    char nw = At(c, r), ne = At(c + 1, r), sw = At(c, r + 1), se = At(c + 1, r + 1);
                    bool Solid(char a, char b, int ec, int er, int dc, int dr) => a != b && !(a != '.' && b != '.' && DoorOnEdge(ec, er, dc, dr) == "Libre");
                    bool north = Solid(nw, ne, c, r, 1, 0), south = Solid(sw, se, c, r + 1, 1, 0), west = Solid(nw, sw, c, r, 0, 1), east = Solid(ne, se, c + 1, r, 0, 1);
                    if (!(north || south || west || east)) continue;
                    // la pièce qui voit l'angle : celle de deux cases voisines pareilles, sinon la première venue
                    char id = nw != '.' && (nw == ne || nw == sw) ? nw : se != '.' && (se == ne || se == sw) ? se : new[] { nw, ne, sw, se }.First(k => k != '.');
                    var room = Rooms[id];
                    var at = Center(c, r) + new Vector3(C / 2, 0f, -C / 2);
                    float top = room.tall ? 2f * H : H;
                    foreach (var (y0, y1, mat) in new[] { (0f, 1.25f, "tiles_A"), (1.25f, top, "plasterWall_A") })
                    {
                        var go = Box(shell, "Montant", at + Vector3.up * (y0 + y1) / 2f, new Vector3(2f * WallOffset - 0.003f, y1 - y0, 2f * WallOffset - 0.003f), PackMaterial(mat));
                        Dress(go, room);
                    }
                }
        }

        static Material PackMaterial(string name)
        {
            foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HE_HDRP_AbandonedHospital/Prefabs/Brushes/wallB.prefab").GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials) if (m && m.name == name) return m;
            return null;
        }

        // --- murs et portes ------------------------------------------------------------

        static string DoorOnEdge(int c, int r, int dc, int dr)
        {
            foreach (var d in Doors)
                if (d.side ? d.r == r && ((dc == 1 && d.c == c) || (dc == -1 && d.c == c - 1))
                           : d.c == c && ((dr == 1 && d.r == r) || (dr == -1 && d.r == r - 1))) return d.set;
            return null;
        }

        /// <summary>Habillage propre à un niveau : change les matières d'un morceau de mur, de sol ou de plafond selon la pièce.</summary>
        internal static System.Action<GameObject, Room> Dresser;
        static GameObject Dress(GameObject go, Room room) { if (go) Dresser?.Invoke(go, room); return go; }

        /// <summary>Plafond en voûte, posé sur les murs ; un fond ferme la voûte là où la pièce s'arrête.</summary>
        static void Vault(Transform parent, int c, int r, Room room)
        {
            bool alongX = room.vault == "x";
            var at = Center(c, r) + Vector3.up * H;
            var go = Dress(Put("roundCeiling", parent, at, alongX ? 0f : 90f), room);   // au repos, la voûte file selon x
            if (go && !go.GetComponent<Unity.AI.Navigation.NavMeshModifier>()) go.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            foreach (int s in new[] { -1, 1 })
            {
                char next = At(alongX ? c + s : c, alongX ? r : r - s);
                if (next == At(c, r)) continue;
                // un passage libre vers une autre voûte, ou vers une aile bâtie à part : rien à fermer
                if (DoorOnEdge(c, r, alongX ? s : 0, alongX ? 0 : -s) == "Libre" && (next == '.' || Rooms[next].vault == room.vault)) continue;
                // le fond du pack est au bout +x de sa case et regarde vers −x (mesuré)
                float rot = alongX ? (s < 0 ? 180f : 0f) : (s < 0 ? 90f : 270f);
                var cap = Dress(Put("roundCeiling_cap", parent, at, rot), room);
                if (cap && !cap.GetComponent<Unity.AI.Navigation.NavMeshModifier>()) cap.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            }
        }

        /// <summary>Mur sur l'arête de la case (c, r) vers (c+dc, r+dr), tourné vers l'intérieur de la case.</summary>
        static void Edge(Transform parent, int c, int r, int dc, int dr, Room room)
        {
            char other = At(c + dc, r + dr);
            if (other == At(c, r)) return;
            var ctr = Center(c, r);
            // normale vers l'intérieur ; dans le plan, rangée +1 = sud = z décroissant
            var inward = new Vector3(-dc, 0f, dr);
            var pos = ctr - inward * (C / 2 - WallOffset);
            float rot = Facing(inward);
            var doorSet = DoorOnEdge(c, r, dc, dr);
            if (room.tall) Dress(Put("wallB", parent, pos + Vector3.up * H, rot), room);
            if (doorSet == "Libre") return;
            if (doorSet != null && dc != 0)
            {
                // même chose sur une arête nord-sud : le chambranle occupe la moitié sud
                bool towardSouth = Vector3.Dot(Quaternion.Euler(0f, rot, 0f) * Vector3.back, Vector3.back) > 0.5f;
                if (doorSet == "Porte_large")
                {
                    const float gap = (C - 3.668f * PrefabFactory.S) / 2f;
                    foreach (var start in new[] { pos.z - C / 2, pos.z + C / 2 - gap })
                    {
                        var b = Dress(Put("wallA_half", parent, new Vector3(pos.x, 0f, towardSouth ? start + gap : start), rot, "Bout de mur"), room);
                        if (b) b.transform.localScale = new Vector3(1f, 1f, gap / (2f * PrefabFactory.S));
                    }
                    return;
                }
                Dress(Put("wallA_half", parent, towardSouth ? pos + Vector3.forward * (C / 2) : pos, rot), room);
                return;
            }
            if (doorSet != null)
            {
                // le demi-mur part de son pivot vers le -z local
                var dirMinusZ = Quaternion.Euler(0f, rot, 0f) * Vector3.back;
                bool towardWest = Vector3.Dot(dirMinusZ, Vector3.left) > 0.5f;
                if (doorSet == "Porte_large")
                {
                    // la porte large laisse 10 cm de chaque côté : deux bouts de mur
                    const float gap = (C - 3.668f * PrefabFactory.S) / 2f;
                    foreach (var start in new[] { pos.x - C / 2, pos.x + C / 2 - gap })
                    {
                        var piv = new Vector3(towardWest ? start + gap : start, 0f, pos.z);
                        var b = Dress(Put("wallA_half", parent, piv, rot, "Bout de mur"), room);
                        if (b) b.transform.localScale = new Vector3(1f, 1f, gap / (2f * PrefabFactory.S));
                    }
                    return;
                }
                // demi-mur sur la moitié est de l'arête (le chambranle occupe la moitié ouest)
                var pivot = towardWest ? pos + Vector3.right * (C / 2) : pos;
                Dress(Put("wallA_half", parent, pivot, rot), room);
                return;
            }
            string wall = room.wall;
            if (dr == -1 && r == 0 && NorthWindows.Contains(c)) wall = room.wall + "_window_A";
            if (WallAt.TryGetValue((c, r, dc, dr), out var special)) wall = special;
            Dress(Put(wall, parent, pos, rot), room);
        }

        /// <summary>Rotation d'un mur du pack pour qu'il fasse face à la direction donnée (sa face visible regarde -x local).</summary>
        internal static float Facing(Vector3 n)
        {
            if (n.x < -0.5f) return 0f;
            if (n.x > 0.5f) return 180f;
            if (n.z > 0.5f) return 90f;
            return 270f;
        }

        internal static Door PlaceDoor(Transform parent, DoorDef d, DataImporter.Result data)
        {
            // arête horizontale entre (c, r) au nord et (c, r+1) au sud
            float z = Z0(d.r);
            float jambHalf = d.set == "Porte_large" ? 0f : 0.647f;
            var pos = d.set == "Porte_large" ? new Vector3(X0(d.c) + C / 2, 0f, z) : new Vector3(X0(d.c) + jambHalf, 0f, z);
            if (d.side) pos = new Vector3(X0(d.c) + C, 0f, d.set == "Porte_large" ? z + C / 2 : z + jambHalf);
            if (d.set == "Libre") return null;
            var go = Put(d.set, parent, pos, d.side ? 0f : 90f, $"{d.set} ({Rooms[At(d.c, d.r)].name} / {Rooms[d.side ? At(d.c + 1, d.r) : At(d.c, d.r + 1)].name})");
            var door = go.GetComponent<Door>();
            SoundWiring.WireDoor(door);
            if (!string.IsNullOrEmpty(d.power)) { door.requiredPower = d.power; door.noPowerMessage = d.locked; }
            if (!string.IsNullOrEmpty(d.item)) { door.requiredItem = data.items.Get(d.item); door.lockedMessage = d.locked; }
            return door;
        }

        // --- mobilier : pièce par pièce (coordonnées en mètres) ---------------------------

        static void Furnish(Transform f)
        {
            // Sas des ambulances : x 0..10, z 10..17.5
            Put("bench", f, new Vector3(0.45f, 0f, 14.5f), 90f);
            Put("heater_A", f, new Vector3(5f, 0f, 17.3f), 90f);
            Put("bed_A_empty", f, new Vector3(8.2f, 0f, 15.6f), 25f, "Brancard abandonné");
            Put("desk_C", f, new Vector3(9.2f, 0f, 12.2f), 90f, "Établi");
            Put("cupboard_B", f, new Vector3(9.5f, 0f, 14.2f), 90f);
            Put("decal_C", f, new Vector3(3.5f, 0.005f, 15f), 40f);
            Put("decal_A", f, new Vector3(6f, 0.005f, 11.5f), 0f);

            // Accueil : x 15..25, z 10..17.5
            Put("desk_A", f, new Vector3(22.5f, 0f, 16.4f), 180f, "Comptoir d'accueil");
            Put("chair_A", f, new Vector3(22.3f, 0f, 17.05f), 350f);   // l'hôtesse fait face au comptoir
            for (int i = 0; i < 3; i++) Put("bench", f, new Vector3(17.6f, 0f, 11.6f + i * 1.6f), 0f, "Banc de la salle d'attente");
            Put("pictureFrame_A", f, new Vector3(15.1f, 1.6f, 15.5f), 90f);
            Put("heater_B", f, new Vector3(24.8f, 0f, 12.5f), 180f);
            Put("decal_B", f, new Vector3(20.5f, 0.005f, 13.5f), 75f);
            Put("medicine_shelf", f, new Vector3(21.95f, 0.87f, 16.4f), 180f);   // posée sur le comptoir

            // Cafétéria « Rusty's » : x 27.5..37.5, z 10..17.5 (pièce sûre)
            Put("desk_B", f, new Vector3(31f, 0f, 13f), 90f, "Table");
            Put("desk_B", f, new Vector3(34.5f, 0f, 13f), 90f, "Table");
            foreach (var (x, z, a) in new[] { (30.2f, 12.2f, 0f), (31.8f, 13.8f, 180f), (33.7f, 12.2f, 0f), (35.3f, 13.8f, 180f) })
                Put("stool", f, new Vector3(x, 0f, z), a);
            for (int i = 0; i < 3; i++) Put("cupboard_A", f, new Vector3(27.95f + i * 0.55f, 0f, 17.18f), 0f, "Comptoir de Rusty");
            Put("bench", f, new Vector3(37.1f, 0f, 15.5f), 270f);
            Put("heater_B", f, new Vector3(33f, 0f, 17.3f), 90f);

            // Couloir : x 0..37.5, z 7.5..10
            Put("heater_A", f, new Vector3(11f, 0f, 7.7f), 270f);
            Put("heater_A", f, new Vector3(25.5f, 0f, 7.7f), 270f);
            Put("bed_B_empty", f, new Vector3(18.2f, 0f, 8.4f), 92f, "Lit abandonné dans le couloir");
            Put("bench", f, new Vector3(28.5f, 0f, 9.8f), 180f);
            Put("decal_D", f, new Vector3(14f, 0.005f, 8.8f), 10f);
            Put("decal_A", f, new Vector3(30f, 0.005f, 8.6f), 130f);
            for (int i = 0; i < 15; i++) Put("pipe_B", f, new Vector3(i * C + C / 2, H - 0.25f, 9.85f), 90f, "Tuyau");

            // Box d'examen : x 2.5..10, z 2.5..7.5
            Put("bed_A", f, new Vector3(4.2f, 0f, 5.6f), 0f, "Lit du box 1");
            Put("bed_A", f, new Vector3(7.8f, 0f, 5.6f), 0f, "Lit du box 2");
            Put("shower_curtain_B", f, new Vector3(6.6f, 0f, 4.4f), 0f, "Rideau de box");
            Put("cupboard_B", f, new Vector3(2.9f, 0f, 3.1f), 270f);
            Put("stool", f, new Vector3(5.6f, 0f, 3.2f), 30f);
            Put("sink", f, new Vector3(9.75f, 0f, 3.4f), 90f);

            // Pharmacie : x 12.5..17.5, z 2.5..7.5
            Put("locker_A", f, new Vector3(15f, 0f, 2.92f), 180f, "Armoire à pharmacie");
            Put("desk_B", f, new Vector3(13.4f, 0f, 5.5f), 0f, "Paillasse");
            Put("medicine_shelf", f, new Vector3(13.4f, 0.78f, 5.15f), 0f);
            Put("medicine_box_A", f, new Vector3(13.2f, 0.78f, 6.05f), 20f);
            Put("medicine_mid_C", f, new Vector3(13.66f, 0.78f, 5.5f), 0f);

            // Toilettes : x 20..25, z 2.5..7.5
            // Les modèles du pack ont le dos (réservoir, fond du lavabo, dos des meubles) vers +Z local :
            // 180° = dos au mur sud, 90° = dos au mur est, 270° = dos au mur ouest.
            const float south = 2.5f + WallOffset;
            foreach (var (x, model) in new[] { (20.85f, "toilet_A"), (22.15f, "toilet_B"), (23.45f, "toilet_A") })
            {
                Put(model, f, new Vector3(x, 0f, south + 0.375f), 180f, "Cuvette");
                Put("toilet_flushBox", f, new Vector3(x, 0f, south + 0.31f), 180f, "Chasse d'eau");
            }
            foreach (var x in new[] { 21.5f, 22.8f, 24.1f })
                Put("toiletBoxWall", f, new Vector3(x, 0f, south + 0.06f), 180f, "Cloison de WC");
            Put("sink", f, new Vector3(24.75f, 0f, 6.5f), 90f);
            Put("decal_C", f, new Vector3(22f, 0.005f, 6f), 0f);

            // Radiologie : x 27.5..35, z 0..7.5
            Put("operating_bed_A", f, new Vector3(31.2f, 0f, 3.8f), 0f, "Table de radiologie");
            Put("operating_lamp_A_R", f, new Vector3(31.2f, H, 3.8f), 0f);
            Put("cupboard_A", f, new Vector3(34.65f, 0f, 1.5f), 90f);
            Put("ms_2", f, new Vector3(28.6f, 0f, 2.0f), 90f);
            Put("desk_C", f, new Vector3(28.4f, 0f, 6.3f), 90f, "Pupitre de commande");
        }

        // --- affiches et panneaux (images d'Ashgrid) ---------------------------------------

        static void Posters(Transform parent)
        {
            var t = new GameObject("Affiches").transform;
            t.SetParent(parent);
            // image, point de l'arête du mur, direction vers la pièce, largeur (m)
            Poster(t, "affiche_corvane", new Vector3(26.25f, 1.65f, 10f), Vector3.back, 0.75f);     // couloir, mur nord
            Poster(t, "avis_disparition", new Vector3(11.25f, 1.55f, 10f), Vector3.back, 0.6f);    // couloir, mur nord
            Poster(t, "danger_ht", new Vector3(35.6f, 1.6f, 7.5f), Vector3.forward, 0.55f);         // à côté du tableau électrique
            Poster(t, "menu_diner", new Vector3(28.75f, 1.85f, 17.5f), Vector3.back, 0.7f);        // Rusty's, au-dessus du comptoir
            Poster(t, "corvane_logo", new Vector3(16.25f, 2.25f, 17.5f), Vector3.back, 0.8f);      // accueil, mur nord
            Poster(t, "avis_disparition", new Vector3(15f, 1.55f, 12.9f), Vector3.right, 0.6f);    // accueil, mur ouest
            WallMapAt(t, new Vector3(10f, 1.6f, 16f), Vector3.left, 1.1f);              // sas, mur est
        }

        internal static GameObject Poster(Transform parent, string image, Vector3 edge, Vector3 facing, float width)
        {
            var tex = UiImporter.Poster(image);
            if (!tex) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Affiche : " + image;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = edge + facing * (WallOffset + 0.012f);
            go.transform.rotation = Quaternion.LookRotation(-facing);   // la face visible d'un quad regarde -Z
            go.transform.localScale = new Vector3(width, width * tex.height / tex.width, 1f);
            var m = PrefabFactory.HdrpMat("Affiche_" + image, new Color(0.8f, 0.78f, 0.74f), 0f, 0.22f);
            m.SetTexture("_BaseColorMap", tex);
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            go.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        /// <summary>La carte au mur : une affiche qu'on peut prendre.</summary>
        internal static void WallMapAt(Transform parent, Vector3 edge, Vector3 facing, float width)
        {
            var go = Poster(parent, "plan_ville", edge, facing, width);
            if (!go) return;
            go.name = "Carte au mur";
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1f, 1f, 0.12f);
            var map = go.AddComponent<WallMap>();
            map.takeClip = SoundForge.Clip("pickup");
        }

        /// <summary>Le plan d'un étage, pour l'écran de la carte.</summary>
        internal static LevelMap.Floor MapFloor(string name, float y, string[] plan, Dictionary<char, Room> rooms, IEnumerable<(DoorDef def, Door door)> doors) => new()
        {
            name = name, y = y, rows = plan,
            rooms = rooms.Select(r => new LevelMap.Room { key = r.Key.ToString(), name = r.Value.name }).ToArray(),
            ways = doors.Select(d => new LevelMap.Way { c = d.def.c, r = d.def.r, side = d.def.side, wide = d.def.set == "Porte_large", door = d.door }).ToArray(),
        };

        // --- lumières -------------------------------------------------------------------

        internal static void Lights(Transform parent)
        {
            var modes = new[] { GridLight.Mode.Steady, GridLight.Mode.Buzz, GridLight.Mode.Dying, GridLight.Mode.Steady, GridLight.Mode.Dead, GridLight.Mode.Buzz };
            int k = 0;
            foreach (var group in Rooms)
            {
                var cells = new List<(int c, int r)>();
                for (int r = 0; r < Rows; r++) for (int c = 0; c < Cols; c++) if (At(c, r) == group.Key) cells.Add((c, r));
                var room = group.Value;
                // une lampe toutes les deux cases, en quinconce
                // une grande salle (pas un couloir) : deux fois moins de lampes, plus fortes, car chaque lampe coûte six ombres
                bool big = Dresser != null && cells.Count >= 12 && cells.Max(q => q.r) - cells.Min(q => q.r) >= 2 && cells.Max(q => q.c) - cells.Min(q => q.c) >= 2;
                foreach (var (c, r) in cells.Where(q => (q.c + q.r) % 2 == 0 && (!big || q.c % 2 == 0)))
                {
                    var go = Put(room.lamp, parent, Center(c, r) + Vector3.up * (room.tall ? 2f * H : room.vault != null ? H + 0.7f : H), 0f, $"{(room.lamp == "lamp_A" ? "Suspension" : "Plafonnier")} ({room.name})");
                    if (!go) continue;
                    var gl = go.GetComponent<GridLight>();
                    gl.zone = room.zone;
                    if (big) foreach (var l in go.GetComponentsInChildren<Light>()) { l.intensity *= 1.9f; l.range *= 1.2f; }
                    gl.mode = (Dresser != null ? cells.Count > 9 && room.light != GridLight.Mode.Dead : group.Key == 'C') ? modes[k++ % modes.Length] : room.light;
                    if (gl.mode != GridLight.Mode.Dead)
                    {
                        // le néon bourdonne (plus fort quand il grésille) ; GridLight module le volume avec la lumière
                        var hum = SoundWiring.Source3D(go, 0.6f, 7f, gl.mode == GridLight.Mode.Steady ? 0.035f : 0.07f, true);
                        hum.clip = SoundForge.Clip("hum"); hum.loop = true; hum.playOnAwake = true;
                        gl.hum = hum;
                    }
                    if (group.Key == 'K' && Dresser == null)
                        foreach (var l in go.GetComponentsInChildren<Light>()) l.color = new Color(1f, 0.72f, 0.45f);
                }
            }
            // l'orage, par les fenêtres
            var stormGo = new GameObject("Éclairs de l'orage");
            stormGo.transform.SetParent(parent);
            stormGo.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var storm = stormGo.AddComponent<Light>();
            storm.type = LightType.Directional;
            storm.color = new Color(0.72f, 0.8f, 1f);
            storm.intensity = 40f;   // lux, en éclair
            storm.shadows = LightShadows.Hard;
            stormGo.AddComponent<HDAdditionalLightData>();
            var sl = stormGo.AddComponent<StormLightning>();
            sl.flash = storm;
            // le tonnerre, assourdi par les murs
            var thunder = stormGo.AddComponent<AudioSource>();
            thunder.playOnAwake = false; thunder.spatialBlend = 0f; thunder.volume = 0.8f;
            stormGo.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1600f;
            sl.thunder = thunder;
            sl.thunderClips = SoundForge.Clips("thunder");
        }

        /// <summary>Volume global : exposition fixe, brouillard volumétrique, nuit, grain et vignette.</summary>
        internal static void Atmosphere(Transform parent, string path)
        {
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Add<T>() where T : VolumeComponent { var v = profile.Add<T>(true); v.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(v, profile); return v; }

            var exp = Add<Exposure>(); exp.mode.Override(ExposureMode.Fixed); exp.fixedExposure.Override(1.7f);
            var env = Add<VisualEnvironment>(); env.skyType.Override((int)SkyType.Gradient); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky = Add<GradientSky>();
            sky.top.Override(new Color(0.045f, 0.06f, 0.095f)); sky.middle.Override(new Color(0.03f, 0.035f, 0.05f)); sky.bottom.Override(new Color(0.012f, 0.012f, 0.016f));
            // la nuit bleutée qui reste quand tout est éteint (Ashgrid : lumière d'hémisphère 0x27375a) :
            // assez pour deviner les murs et les silhouettes sans lampe, pas assez pour se passer d'elle
            var indirect = Add<IndirectLightingController>(); indirect.indirectDiffuseLightingMultiplier.Override(9f);
            var fog = Add<Fog>();
            fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(22f); fog.baseHeight.Override(0f); fog.maximumHeight.Override(6f);
            fog.albedo.Override(new Color(0.75f, 0.78f, 0.8f));
            var tone = Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(); bloom.intensity.Override(0.25f); bloom.scatter.Override(0.6f);
            var vig = Add<Vignette>(); vig.intensity.Override(0.38f); vig.smoothness.Override(0.45f);
            var grain = Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(0.35f);
            var col = Add<ColorAdjustments>(); col.saturation.Override(-28f); col.contrast.Override(12f); col.colorFilter.Override(new Color(0.92f, 1f, 0.97f));
            var ao = Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.Override(1.2f); ao.radius.Override(1.5f);
            var cs = Add<ContactShadows>(); cs.enable.Override(true); cs.length.Override(0.12f);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Ambiance (volume global)");
            go.transform.SetParent(parent);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // --- énigme du fusible, objets, documents, pièce sûre -------------------------------

        static void Gameplay(Transform t, DataImporter.Result data)
        {
            ItemDefinition I(string id) => data.items.Get(id);
            var amber = PrefabFactory.HdrpMat("Objet_a_prendre", new Color(0.55f, 0.42f, 0.2f), 0.3f, 0.5f, new Color(0.35f, 0.22f, 0.05f));

            // les cinq pièces du fusible 400 A
            // hauteurs des plateaux (mesurées dans le pack) : bureaux et tables 0,78 ; comptoir d'accueil 0,87 ;
            // placards bas 0,63 ; fond de la vasque 0,6 ; bas de l'armoire à pharmacie 0,11
            Item(t, I("crimper"), 1, new Vector3(9.1f, 0.78f, 12.35f), amber);       // établi du sas
            Item(t, I("caps"), 1, new Vector3(22.85f, 0.87f, 16.3f), amber);         // comptoir d'accueil
            Item(t, I("fuse_case"), 1, new Vector3(15.15f, 1.48f, 2.98f), amber);    // étagère vitrée de l'armoire à pharmacie
            // dans la vasque des toilettes : la bobine repose sur ses bords arrondis
            var bowl = new Vector3(24.47f, 0.6f, 6.5f);
            Physics.SyncTransforms();
            for (int i = 0; i < 12; i++)
                if (Physics.Raycast(bowl + Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0f, 0.6f, 0.07f), Vector3.down, out var rim, 1f, ~0, QueryTriggerInteraction.Ignore)) bowl.y = Mathf.Max(bowl.y, rim.point.y);
            Item(t, I("copper"), 1, bowl, amber);
            Item(t, I("tape"), 1, new Vector3(28.5f, 0.63f, 17.15f), amber);         // comptoir de Rusty
            // munitions, soins, batterie
            Item(t, I("ammo"), 6, new Vector3(13.55f, 0.78f, 5.95f), amber, "medicine_box_C");
            Item(t, I("heal"), 1, new Vector3(13.25f, 0.78f, 5.6f), amber, "medicine_small_A");
            Item(t, I("battery"), 1, new Vector3(9.5f, 0.63f, 14.2f), amber);       // sur le placard du sas
            // l'arme de main : par terre dans le sas, à deux pas du départ
            Item(t, I("crowbar"), 1, new Vector3(2.6f, 0f, 12.7f), amber, prefab: WeaponFactory.GroundPrefab());
            Item(t, I("ammo"), 4, new Vector3(31.0f, 0.78f, 13.15f), amber, "medicine_box_C");
            // leurres
            Item(t, I("fuse_dead"), 1, new Vector3(2.9f, 0.63f, 3.1f), amber);      // chevet du box : réveille le mort
            Item(t, I("washers"), 1, new Vector3(21.2f, 0f, 3.75f), amber);          // par terre, devant les WC
            Item(t, I("screwdriver"), 1, new Vector3(34.0f, 0.78f, 12.8f), amber);
            // ce que cache la radiologie
            Item(t, I("encoder"), 1, new Vector3(28.75f, 0.78f, 6.3f), amber);

            // tableau électrique de la radiologie (dans le couloir, à côté de la porte)
            ObjectFactory.EnsureBuilt();
            var panel = (GameObject)PrefabUtility.InstantiatePrefab(ObjectFactory.Prefab("tableau"), t);
            panel.name = "Tableau électrique « RADIOLOGIE »";
            panel.transform.SetPositionAndRotation(new Vector3(34.1f, 1.5f, 7.615f), Quaternion.Euler(0f, 180f, 0f));   // le fond du coffret contre le mur
            panel.AddComponent<BoxCollider>().size = new Vector3(0.52f, 0.76f, 0.14f);
            var inPlace = (GameObject)PrefabUtility.InstantiatePrefab(ObjectFactory.Prefab("fusible_pose"), panel.transform);
            inPlace.name = "Fusible 400 A en place";
            inPlace.SetActive(false);
            var socket = panel.AddComponent<ItemSocket>();
            socket.requiredItem = I("fuse");
            socket.examineMessage = "Tableau « RADIOLOGIE ». Le logement du fusible 400 A est vide.";
            socket.doneMessage = "Le fusible claque en place. Derrière la porte, les néons de la radiologie se rallument.";
            socket.afterMessage = "Le fusible tient. Le compteur tourne.";
            socket.powerZone = "radiologie";
            socket.showWhenDone = inPlace;
            socket.audioSource = SoundWiring.Source3D(panel, 1f, 20f);
            socket.doneClip = SoundForge.Clip("breaker");
            SoundWiring.Loop3D(t, "Grésillement du tableau", panel.transform.position, "crackle", 0.1f, 5f);

            // pièce sûre : terminal CRT et malle
            var crt = PrefabFactory.HdrpMat("Ecran_CRT", new Color(0.05f, 0.08f, 0.06f), 0f, 0.8f, new Color(0.3f, 2.2f, 1.0f));
            var term = Box(t, "Terminal de sauvegarde", new Vector3(34.6f, 0.97f, 13.1f), new Vector3(0.45f, 0.38f, 0.42f), PrefabFactory.HdrpMat("Boitier_CRT", new Color(0.7f, 0.68f, 0.6f), 0f, 0.4f));
            var save = term.AddComponent<SaveTerminal>();
            save.audioSource = SoundWiring.Source3D(term, 1f, 15f);
            save.saveClip = SoundForge.Clip("save");
            SoundWiring.Loop3D(t, "Radio de Rusty", new Vector3(35.2f, 1.0f, 13.4f), "radio", 0.3f, 11f);
            var screen = Box(term.transform, "Écran", term.transform.position + new Vector3(0f, 0.02f, -0.215f), new Vector3(0.36f, 0.27f, 0.01f), crt);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            var chest = Box(t, "Malle", new Vector3(36.8f, 0.3f, 11.0f), new Vector3(1.0f, 0.6f, 0.6f), PrefabFactory.HdrpMat("Bois_malle", new Color(0.35f, 0.24f, 0.15f), 0f, 0.3f));
            var chestBox = chest.AddComponent<StorageBox>();
            chestBox.storageId = "malle";
            chestBox.audioSource = SoundWiring.Source3D(chest, 1f, 15f);
            chestBox.openClip = SoundForge.Clip("lid");

            // la banalisée (provisoire, en attendant un modèle de voiture) et son coffre
            var car = Box(t, "Banalisée (provisoire)", new Vector3(4.6f, 0.75f, 14.6f), new Vector3(1.85f, 1.5f, 4.6f), PrefabFactory.HdrpMat("Carrosserie", new Color(0.05f, 0.05f, 0.06f), 0.9f, 0.7f));
            var trunk = Box(t, "Coffre de la banalisée", new Vector3(4.6f, 0.75f, 12.2f), new Vector3(1.7f, 0.9f, 0.3f), PrefabFactory.HdrpMat("Carrosserie", new Color(0.05f, 0.05f, 0.06f), 0.9f, 0.7f));
            var trunkBox = trunk.AddComponent<StorageBox>();
            trunkBox.storageId = "coffre";
            trunkBox.audioSource = SoundWiring.Source3D(trunk, 1f, 15f);
            trunkBox.openClip = SoundForge.Clip("unlock");
            _ = car;

            // la galerie vers la clinique, au fond de la radiologie (portes alimentées avec elle)
            var gallery = ExitDoor(t, "Porte_double", new Vector3(32.5f, 0f, 0.2f), 0f, "galerie", 1.6f);
            gallery.targetScene = "Clinique"; gallery.targetSpawn = "entree";
            gallery.requiredPower = "radiologie";
            gallery.noPowerMessage = "Portes automatiques. Sans courant, elles ne bougent pas.";
            gallery.prompt = "Prendre la galerie vers la clinique Corvane";

            // documents
            Doc(t, data, "doc_29_36", new Vector3(5.2f, 1.5f, 14.0f));     // carnet sur le toit de la voiture
            Doc(t, data, "doc_11_9", new Vector3(22.45f, 0.87f, 16.35f));  // registre de garde, à l'accueil
            Doc(t, data, "doc_45_21", new Vector3(29.05f, 0.63f, 17.15f));  // mot laissé au comptoir
            Doc(t, data, "doc_18_6", new Vector3(28.0f, 0.78f, 6.35f));    // note du Dr Lask, en radiologie
        }

        /// <summary>
        /// Une porte du pack qui mène à un autre niveau : elle ne pivote pas, elle change de scène.
        /// rotY : direction dans laquelle on en sort (0 = vers le nord).
        /// </summary>
        internal static SceneExit ExitDoor(Transform parent, string set, Vector3 at, float rotY, string spawnId, float step)
        {
            var go = Put(set, parent, at, rotY + 90f, "Sortie : " + spawnId);
            Object.DestroyImmediate(go.GetComponent<NavMeshObstacle>());
            Object.DestroyImmediate(go.GetComponent<Door>());
            var exit = go.AddComponent<SceneExit>();
            exit.focusPoint = go.transform.Find("Poignee"); exit.range = 1.8f;
            exit.audioSource = go.GetComponent<AudioSource>();
            exit.clip = SoundForge.Clip("door");
            var spawn = new GameObject("Arrivée : " + spawnId);
            spawn.transform.SetParent(parent);
            var rot = Quaternion.Euler(0f, rotY, 0f);
            spawn.transform.SetPositionAndRotation(at + rot * Vector3.forward * step, rot);
            spawn.AddComponent<SpawnPoint>().id = spawnId;
            return exit;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 at, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        internal static Pickup Item(Transform parent, ItemDefinition item, int count, Vector3 at, Material fallback, string model = null, GameObject prefab = null)
        {
            if (!item) return null;
            GameObject go;
            if (!prefab) prefab = ObjectFactory.Prefab(item.id);   // son vrai modèle, s'il existe
            if (prefab)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                go.name = "Objet : " + item.displayName;
            }
            else if (model != null && P(model))
            {
                go = Put(model, parent, at, Random.Range(0f, 360f), "Objet : " + item.displayName);
                foreach (var t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
            else
            {
                go = Box(parent, "Objet : " + item.displayName, at + Vector3.up * 0.05f, new Vector3(0.16f, 0.1f, 0.22f), fallback);
                go.GetComponent<Collider>().isTrigger = true;
            }
            var pk = go.AddComponent<Pickup>();
            pk.item = item; pk.count = count;
            pk.pickupClip = SoundForge.Clip("pickup");
            return pk;
        }

        internal static void Doc(Transform parent, DataImporter.Result data, string id, Vector3 at)
        {
            if (!data.documents.TryGetValue(id, out var doc)) return;
            var paper = Box(parent, "Document : " + doc.title, at + Vector3.up * 0.005f, new Vector3(0.21f, 0.01f, 0.297f),
                PrefabFactory.HdrpMat("Papier", new Color(0.78f, 0.76f, 0.68f), 0f, 0.15f));
            paper.transform.rotation = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f);
            paper.GetComponent<Collider>().isTrigger = true;
            paper.AddComponent<DocumentNote>().document = doc;
        }
    }
}
