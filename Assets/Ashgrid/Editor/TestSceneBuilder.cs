using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Construit une salle de test en blocs gris (graybox) pour essayer le jeu sans les assets achetés :
    /// un couloir d'hôpital, la cafétéria (pièce sûre), une salle fermée à la manivelle, un tableau à fusible,
    /// une flaque, deux Grillés (dont un qui fait le mort) et un Rampeur.
    /// </summary>
    public static class TestSceneBuilder
    {
        const string ScenePath = "Assets/Ashgrid/Scenes/SalleTest.unity";
        
        static readonly Dictionary<string, Material> mats = new();

        [MenuItem("Ashgrid/Scènes/Créer la salle de test (graybox)")]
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
            DataImporter.Folder("Assets/Ashgrid", "Scenes");
            mats.Clear();
            if (!CharacterFactory.Prefab("Grille")) CharacterFactory.Build();
            if (!WeaponFactory.HandPrefab()) WeaponFactory.Build();
            if (!WeaponFactory.ShotgunPrefab()) WeaponFactory.BuildShotgun();
            ObjectFactory.EnsureBuilt();
            SoundWiring.EnsureSounds();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // après NewScene : changer de scène décharge les assets chargés avant
            var data = DataImporter.Import();
            SoundWiring.Steps(data.steps);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.03f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.035f;

            // --- le jeu ---
            var game = new GameObject("Jeu");
            var gm = game.AddComponent<GameManager>();
            gm.tuning = data.tuning; gm.items = data.items; gm.recipes = data.recipes;
            gm.heroes = data.heroes; gm.hero = data.heroes.Length > 0 ? data.heroes[0] : null;
            gm.startInventory = data.startInventory;
            gm.storages = data.storages;
            game.AddComponent<PowerGrid>();
            game.AddComponent<HudGui>().art = data.hud;
            SoundWiring.Ambience(game, new Vector3(0f, 1.5f, 10f), 30f);
            var volProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Ashgrid/Settings/Volume_Hopital.asset");
            if (volProfile)
            {
                var vol = new GameObject("Ambiance (volume global)").AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true; vol.sharedProfile = volProfile;
            }

            // --- le bâtiment ---
            var level = new GameObject("Batiment").transform;
            var lino = Mat("Linoleum", new Color(0.33f, 0.36f, 0.33f));
            var tile = Mat("Carrelage", new Color(0.55f, 0.57f, 0.56f));
            var wall = Mat("Mur", new Color(0.62f, 0.64f, 0.6f));
            var wallLow = Mat("Soubassement", new Color(0.18f, 0.32f, 0.33f));
            var metal = Mat("Metal", new Color(0.3f, 0.31f, 0.33f));
            var wood = Mat("Bois", new Color(0.4f, 0.28f, 0.18f));
            var water = Mat("Eau", new Color(0.08f, 0.1f, 0.12f));

            // couloir : x de -1,5 à 1,5, z de 0 à 24
            Floor(level, "Sol couloir", new Vector3(0, 0, 12), new Vector3(3, 24), lino, SurfaceType.Linoleum);
            Floor(level, "Sol cafétéria", new Vector3(-5.5f, 0, 6), new Vector3(8, 8), tile, SurfaceType.Tile);
            Floor(level, "Sol salle B", new Vector3(5.5f, 0, 16), new Vector3(8, 10), lino, SurfaceType.Linoleum);
            Floor(level, "Caillebotis", new Vector3(0, 0.01f, 22), new Vector3(3, 2), metal, SurfaceType.Metal);
            Ceiling(level, new Vector3(0, 3, 12), new Vector3(20, 26), wall);

            // murs du couloir avec deux ouvertures : cafétéria (gauche, z 5..7) et salle B (droite, z 15..17)
            WallZ(level, -1.5f, 0, 5, wall, wallLow); WallZ(level, -1.5f, 7, 24, wall, wallLow);
            WallZ(level, 1.5f, 0, 15, wall, wallLow); WallZ(level, 1.5f, 17, 24, wall, wallLow);
            WallX(level, 0, -1.5f, 1.5f, wall, wallLow); WallX(level, 24, -1.5f, 1.5f, wall, wallLow);
            // cafétéria : x -9,5..-1,5, z 2..10
            WallZ(level, -9.5f, 2, 10, wall, wallLow);
            WallX(level, 2, -9.5f, -1.5f, wall, wallLow); WallX(level, 10, -9.5f, -1.5f, wall, wallLow);
            // salle B : x 1,5..9,5, z 11..21
            WallZ(level, 9.5f, 11, 21, wall, wallLow);
            WallX(level, 11, 1.5f, 9.5f, wall, wallLow); WallX(level, 21, 1.5f, 9.5f, wall, wallLow);
            // linteaux au-dessus des ouvertures
            Box(level, "Linteau", new Vector3(-1.5f, 2.6f, 6), new Vector3(0.2f, 0.8f, 2), wall);
            Box(level, "Linteau", new Vector3(1.5f, 2.6f, 16), new Vector3(0.2f, 0.8f, 2), wall);

            // mobilier en blocs
            var furniture = new GameObject("Mobilier").transform;
            Box(furniture, "Comptoir", new Vector3(-7.5f, 0.55f, 9), new Vector3(3.5f, 1.1f, 0.7f), wood);
            Box(furniture, "Table", new Vector3(-5, 0.38f, 5), new Vector3(1.2f, 0.76f, 0.8f), wood);
            Box(furniture, "Chariot de soins", new Vector3(-1.0f, 0.45f, 11), new Vector3(0.5f, 0.9f, 0.8f), metal);
            Box(furniture, "Lit", new Vector3(7.5f, 0.3f, 13), new Vector3(1.0f, 0.6f, 2.1f), metal);
            Box(furniture, "Paillasse", new Vector3(8.8f, 0.45f, 19), new Vector3(0.9f, 0.9f, 3), metal);

            // flaque (déclencheur : surface « eau »)
            var puddle = Box(furniture, "Flaque", new Vector3(0, 0.005f, 18.5f), new Vector3(2.2f, 0.01f, 1.6f), water);
            puddle.GetComponent<Collider>().isTrigger = true;
            puddle.AddComponent<SurfaceTag>().surface = SurfaceType.Water;

            // --- navigation (avant les portes et les personnages) ---
            var nav = level.gameObject.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.All;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.BuildNavMesh();
            var navPath = "Assets/Ashgrid/Scenes/SalleTest_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(nav.navMeshData, navPath);

            // --- lumières ---
            var lights = new GameObject("Lumieres").transform;
            GridLamp(lights, "Néon cafétéria", new Vector3(-5.5f, 2.9f, 6), new Color(1f, 0.78f, 0.5f), 3.2f, 9f, "cafeteria", GridLight.Mode.Steady);
            GridLamp(lights, "Secours couloir 1", new Vector3(0, 2.9f, 3), new Color(0.3f, 1f, 0.45f), 1.2f, 6f, "secours", GridLight.Mode.Buzz);
            GridLamp(lights, "Néon couloir mourant", new Vector3(0, 2.9f, 12), new Color(0.85f, 0.95f, 1f), 2.5f, 8f, "secours", GridLight.Mode.Dying);
            GridLamp(lights, "Secours couloir 2", new Vector3(0, 2.9f, 21), new Color(1f, 0.15f, 0.1f), 1.2f, 6f, "secours", GridLight.Mode.Buzz);
            GridLamp(lights, "Néon salle B", new Vector3(5.5f, 2.9f, 16), new Color(0.85f, 0.95f, 1f), 3f, 10f, "radiologie", GridLight.Mode.Steady);
            var stormGo = new GameObject("Orage");
            stormGo.transform.SetParent(lights);
            var storm = stormGo.AddComponent<Light>();
            storm.type = LightType.Directional; storm.color = new Color(0.7f, 0.8f, 1f); storm.intensity = 40f;   // lux
            stormGo.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            stormGo.transform.rotation = Quaternion.Euler(50, -30, 0);
            stormGo.AddComponent<StormLightning>().flash = storm;

            // --- portes et objets ---
            var props = new GameObject("Objets").transform;
            var item = (System.Func<string, ItemDefinition>)(id => data.items.Get(id));
            // porte de la salle B : rideau à la manivelle
            var shutter = Box(props, "Rideau métallique", new Vector3(1.5f, 1.1f, 16), new Vector3(0.12f, 2.2f, 2f), metal);
            var shutterDoor = shutter.AddComponent<Door>();
            shutterDoor.audioSource = SoundWiring.Source3D(shutter, 1.5f, 25f);
            SoundWiring.WireDoor(shutterDoor);
            shutterDoor.openClip = SoundForge.Clip("clang");
            shutterDoor.motion = Door.Motion.Lift; shutterDoor.amount = 2.1f; shutterDoor.duration = 2.2f;
            shutterDoor.requiredItem = item("crank"); shutterDoor.consumeItem = false;
            shutterDoor.lockedMessage = "Un rideau métallique. Le treuil attend une manivelle.";
            shutterDoor.unlockMessage = "La manivelle entre dans le treuil. Le rideau remonte en grinçant.";
            shutterDoor.noise = 12f;
            var obs = shutter.AddComponent<NavMeshObstacle>(); obs.carving = true; obs.shape = NavMeshObstacleShape.Box;

            PickupAt(props, item("crank_rod"), 1, new Vector3(-7.5f, 1.15f, 9), wood);
            PickupAt(props, item("crank_grip"), 1, new Vector3(-1.0f, 0.95f, 11), metal);
            PickupAt(props, item("crank_pin"), 1, new Vector3(0.8f, 0.05f, 22.5f), metal);
            PickupAt(props, item("ammo"), 6, new Vector3(-5, 0.8f, 5), wood);
            PickupAt(props, item("heal"), 1, new Vector3(8.8f, 0.95f, 18), metal);
            PickupAt(props, item("battery"), 1, new Vector3(7.5f, 0.65f, 12.5f), metal);
            PickupAt(props, item("hinge"), 1, new Vector3(-1.0f, 0.95f, 11.3f), metal);
            // le badge : le prendre réveille le mort de la salle B et coupe le courant de la salle
            var badge = PickupAt(props, item("badge"), 1, new Vector3(8.8f, 0.95f, 20), metal);

            // tableau électrique : le fusible rallume la salle B
            var panel = Box(props, "Tableau électrique", new Vector3(1.38f, 1.4f, 13.5f), new Vector3(0.1f, 0.8f, 0.6f), metal);
            var socket = panel.AddComponent<ItemSocket>();
            socket.audioSource = SoundWiring.Source3D(panel, 1f, 20f);
            socket.doneClip = SoundForge.Clip("breaker");
            socket.requiredItem = item("fuse");
            socket.examineMessage = "Tableau « RADIOLOGIE ». Un logement vide : il manque un fusible 400 A.";
            socket.doneMessage = "Le fusible claque en place. Les néons de la salle reviennent.";
            socket.powerZone = "radiologie";

            // pièce sûre : terminal, malle, document
            var term = Box(props, "Terminal", new Vector3(-8.9f, 1.25f, 8.8f), new Vector3(0.4f, 0.35f, 0.4f), metal);
            var save = term.AddComponent<SaveTerminal>();
            save.audioSource = SoundWiring.Source3D(term, 1f, 15f);
            save.saveClip = SoundForge.Clip("save");
            var chest = Box(props, "Malle", new Vector3(-9.0f, 0.3f, 3.2f), new Vector3(0.6f, 0.6f, 1.0f), wood);
            var chestBox = chest.AddComponent<StorageBox>();
            chestBox.storageId = "malle";
            chestBox.audioSource = SoundWiring.Source3D(chest, 1f, 15f);
            chestBox.openClip = SoundForge.Clip("lid");
            var trunk = Box(props, "Coffre de la banalisée", new Vector3(0, 0.45f, 0.6f), new Vector3(1.4f, 0.9f, 0.6f), metal);
            var trunkBox = trunk.AddComponent<StorageBox>();
            trunkBox.storageId = "coffre";
            trunkBox.audioSource = SoundWiring.Source3D(trunk, 1f, 15f);
            trunkBox.openClip = SoundForge.Clip("unlock");
            if (data.documents.TryGetValue("doc_11_9", out var reg))
            {
                var note = Box(props, "Registre de garde", new Vector3(-5, 0.78f, 5.2f), new Vector3(0.3f, 0.02f, 0.4f), Mat("Papier", new Color(0.85f, 0.83f, 0.75f)));
                note.AddComponent<DocumentNote>().document = reg;
            }

            // --- le héros ---
            var player = BuildPlayer(data, new Vector3(0, 0, 1.8f));

            // --- les ennemis ---
            var enemies = new GameObject("Ennemis").transform;
            Enemy(enemies, "Grillé", data.enemies["husk"], new Vector3(0, 0, 20), false, "Grille");
            var sleeper = Enemy(enemies, "Grillé (fait le mort)", data.enemies["husk"], new Vector3(5, 0, 19), true, "Grille");
            Enemy(enemies, "Rampeur", data.enemies["skitter"], new Vector3(6, 0, 13), false, "Rampeur");
            UnityEditor.Events.UnityEventTools.AddPersistentListener(badge.onTaken, sleeper.Wake);
            var cut = badge.gameObject.AddComponent<PowerAction>(); cut.zone = "radiologie";
            UnityEditor.Events.UnityEventTools.AddPersistentListener(badge.onTaken, cut.TurnOff);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Salle de test] {ScenePath} : {Object.FindObjectsByType<Interactable>().Length} objets utilisables, {Object.FindObjectsByType<EnemyBrain>().Length} ennemis, navmesh {(nav.navMeshData ? "ok" : "absente")}");
            Selection.activeGameObject = player;
        }

        // --- construction --------------------------------------------------------

        internal static Material Mat(string name, Color c)
        {
            if (mats.TryGetValue(name, out var m) && m) return m;
            m = PrefabFactory.HdrpMat("Graybox_" + name, c, 0f, 0.35f);
            mats[name] = m;
            return m;
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static void Floor(Transform p, string name, Vector3 c, Vector2 size, Material m, SurfaceType s)
        {
            var f = Box(p, name, c - new Vector3(0, 0.1f, 0), new Vector3(size.x, 0.2f, size.y), m);
            f.AddComponent<SurfaceTag>().surface = s;
        }

        static void Ceiling(Transform p, Vector3 c, Vector2 size, Material m) =>
            Box(p, "Plafond", c + new Vector3(0, 0.1f, 0), new Vector3(size.x, 0.2f, size.y), m);

        static void WallZ(Transform p, float x, float z0, float z1, Material m, Material low)
        {
            Box(p, "Mur", new Vector3(x, 1.5f, (z0 + z1) / 2), new Vector3(0.2f, 3f, z1 - z0), m);
            Box(p, "Soubassement", new Vector3(x, 0.45f, (z0 + z1) / 2), new Vector3(0.22f, 0.9f, z1 - z0), low).GetComponent<Collider>().enabled = false;
        }

        static void WallX(Transform p, float z, float x0, float x1, Material m, Material low)
        {
            Box(p, "Mur", new Vector3((x0 + x1) / 2, 1.5f, z), new Vector3(x1 - x0, 3f, 0.2f), m);
            Box(p, "Soubassement", new Vector3((x0 + x1) / 2, 0.45f, z), new Vector3(x1 - x0, 0.9f, 0.22f), low).GetComponent<Collider>().enabled = false;
        }

        static void GridLamp(Transform p, string name, Vector3 at, Color c, float intensity, float range, string zone, GridLight.Mode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(p);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity * 40f; l.range = range;   // candelas (HDRP)
            l.shadows = LightShadows.Soft;
            go.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            var gl = go.AddComponent<GridLight>();
            gl.zone = zone; gl.mode = mode; gl.lights = new[] { l };
            var tube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tube.name = "Tube";
            Object.DestroyImmediate(tube.GetComponent<Collider>());
            tube.transform.SetParent(go.transform, false);
            tube.transform.localPosition = new Vector3(0, 0.06f, 0);
            tube.transform.localScale = new Vector3(0.15f, 0.05f, 1.2f);
            var tm = PrefabFactory.HdrpMat("Graybox_Tube_" + ColorUtility.ToHtmlStringRGB(c), c, 0f, 0.5f, c * 40f);
            tube.GetComponent<Renderer>().sharedMaterial = tm;
            gl.emissive = new[] { tube.GetComponent<Renderer>() };
        }

        static Pickup PickupAt(Transform p, ItemDefinition item, int count, Vector3 at, Material m)
        {
            if (!item) { Debug.LogWarning("[Salle de test] objet introuvable dans la base"); return null; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Objet : " + item.displayName;
            go.transform.SetParent(p);
            go.transform.position = at + Vector3.up * 0.06f;
            go.transform.localScale = new Vector3(0.18f, 0.12f, 0.24f);
            go.GetComponent<Renderer>().sharedMaterial = Mat("Objet", new Color(1f, 0.69f, 0.165f));
            var pk = go.AddComponent<Pickup>();
            if (!pk) Debug.LogWarning($"[Salle de test] AddComponent<Pickup> a échoué sur {go.name}");
            pk.item = item; pk.count = count;
            pk.pickupClip = SoundForge.Clip("pickup");
            return pk;
        }

        internal static GameObject BuildPlayer(DataImporter.Result data, Vector3 at)
        {
            var go = new GameObject("Heros");
            go.transform.position = at;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.875f, 0);
            go.AddComponent<AshInput>();
            go.AddComponent<Inventory>();
            var pl = go.AddComponent<Player>();
            go.AddComponent<PlayerMotor>();
            go.AddComponent<PlayerHealth>();
            var weapon = go.AddComponent<PlayerWeapon>();
            go.AddComponent<Interactor>();
            var steps = go.AddComponent<Footsteps>();
            steps.bank = data.steps;
            var src = go.AddComponent<AudioSource>(); src.spatialBlend = 0f; src.playOnAwake = false;
            steps.audioSource = src; weapon.audioSource = src;

            var standIn = CharacterFactory.Prefab("DrLask");
            if (standIn)
            {
                // corps provisoire : le modèle du Dr Lask, en attendant ceux de Vesna et Ruben
                var spec = CharacterFactory.Get("DrLask");
                var body = (GameObject)PrefabUtility.InstantiatePrefab(standIn, go.transform);
                body.name = "Corps (provisoire : Dr Lask)";
                var ca = go.AddComponent<CharacterAnimation>();
                ca.animator = body.GetComponentInChildren<Animator>();
                ca.pivot = body.transform.Find("Pivot");
                ca.walkRef = spec.walk * spec.scale; ca.runRef = spec.run * spec.scale;
                // le geste du corps à corps, et le pied-de-biche dans le poing (affiché quand on l'a)
                var mp = go.AddComponent<MeleePose>();
                mp.weapon = weapon; mp.animator = ca.animator;
                var bar = WeaponFactory.HandPrefab();
                if (bar)
                {
                    var held = (GameObject)PrefabUtility.InstantiatePrefab(bar, go.transform);
                    held.name = "Pied-de-biche (en main)";
                    held.SetActive(false);
                    mp.held = held.transform;
                }
                // le fusil à pompe : tenu à deux mains, ou dans le dos quand le pistolet est en main
                var gun = WeaponFactory.ShotgunPrefab();
                if (gun)
                {
                    var held = (GameObject)PrefabUtility.InstantiatePrefab(gun, go.transform);
                    held.name = "Fusil à pompe (en main)";
                    held.SetActive(false);
                    var sp = go.AddComponent<ShotgunPose>();
                    sp.weapon = weapon; sp.animator = ca.animator; sp.held = held.transform;
                    sp.pump = held.transform.Find("Modele/Pompe");
                }
                var pistol = ObjectFactory.Prefab("pistol");
                if (pistol)
                {
                    var held = (GameObject)PrefabUtility.InstantiatePrefab(pistol, go.transform);
                    held.name = "Pistolet (en main)";
                    held.SetActive(false);
                    var pp = go.AddComponent<PistolPose>();
                    pp.weapon = weapon; pp.animator = ca.animator; pp.held = held.transform;
                    pp.slide = held.transform.Find("Modele/Culasse");
                }
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Corps (provisoire)";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0, 0.875f, 0);
                body.transform.localScale = new Vector3(0.6f, 0.875f, 0.6f);
                body.GetComponent<Renderer>().sharedMaterial = Mat("Heros", new Color(0.12f, 0.12f, 0.13f));
            }

            var chest = new GameObject("Poitrine").transform;
            chest.SetParent(go.transform, false); chest.localPosition = new Vector3(0, 1.3f, 0);
            pl.chest = chest;
            var muzzle = new GameObject("Canon").transform;
            muzzle.SetParent(go.transform, false); muzzle.localPosition = new Vector3(0.25f, 1.4f, 0.55f);
            weapon.muzzle = muzzle;
            // l'éclair du tir : une lumière brève au bout du canon
            var flash = new GameObject("Éclair du tir");
            flash.transform.SetParent(go.transform, false); flash.transform.localPosition = muzzle.localPosition;
            var fire = flash.AddComponent<Light>();
            flash.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            fire.type = LightType.Point; fire.lightUnit = UnityEngine.Rendering.LightUnit.Candela; fire.intensity = 260f; fire.range = 11f;
            fire.color = new Color(1f, 0.72f, 0.38f); fire.shadows = LightShadows.None; fire.enabled = false;
            weapon.muzzleFlash = fire;

            var lampGo = new GameObject("Lampe d'epaule");
            lampGo.transform.SetParent(go.transform, false);
            lampGo.transform.localPosition = new Vector3(0.22f, 1.5f, 0.15f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Spot; lamp.range = 22f; lamp.spotAngle = 52f; lamp.innerSpotAngle = 22f;
            lamp.intensity = 420f; lamp.color = new Color(1f, 0.96f, 0.88f); lamp.shadows = LightShadows.Soft;   // candelas (HDRP)
            lampGo.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            var fl = lampGo.AddComponent<Flashlight>(); fl.player = pl; fl.audioSource = src;

            // l'œil habitué au noir : une lueur froide devant le héros, sans ombre, que les monstres ne voient pas
            var nightGo = new GameObject("Vision de nuit");
            nightGo.transform.SetParent(go.transform, false);
            nightGo.transform.localPosition = new Vector3(0f, 2.5f, 2f);
            NightFill(nightGo);
            nightGo.AddComponent<NightVision>().player = pl;

            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            var sc = camGo.AddComponent<ShoulderCamera>();
            sc.target = pl;
            camGo.transform.position = at + new Vector3(0.45f, 1.55f, -2.3f);
            SoundWiring.Player(go);
            return go;
        }

        /// <summary>Lueur de nuit devant le héros (point, 45 cd, 9 m, sans ombre) : nettement moins que la lampe.</summary>
        internal static Light NightFill(GameObject go)
        {
            var l = go.AddComponent<Light>();
            go.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            l.type = LightType.Point;
            l.lightUnit = UnityEngine.Rendering.LightUnit.Candela;
            l.intensity = 45f;
            l.range = 9f;
            l.color = new Color(0.62f, 0.72f, 0.95f);
            l.shadows = LightShadows.None;
            return l;
        }

        internal static EnemyBrain Enemy(Transform p, string name, EnemyArchetype type, Vector3 at, bool dormant, string model)
        {
            var spec = CharacterFactory.Get(model);
            var prefab = CharacterFactory.Prefab(model);
            float h = spec != null ? spec.Height : 1.8f;
            var go = new GameObject(name);
            go.transform.SetParent(p);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0, 180, 0);
            // le tronc seulement : la tête et les jambes ont leurs zones de touche sur les os
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.28f; col.height = h * 0.42f; col.center = new Vector3(0, h * 0.66f, 0);
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f; agent.height = h; agent.angularSpeed = 540f; agent.acceleration = 14f; agent.stoppingDistance = 0.4f;
            var brain = go.AddComponent<EnemyBrain>();
            brain.archetype = type; brain.dormant = dormant; brain.eyeHeight = h * 0.92f;
            var voice = go.AddComponent<AudioSource>(); voice.spatialBlend = 1f; voice.playOnAwake = false;
            brain.voice = voice;
            SoundWiring.Enemy(brain, model);

            if (prefab)
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.transform);
                body.name = "Corps";
                var ca = go.AddComponent<CharacterAnimation>();
                ca.animator = body.GetComponentInChildren<Animator>();
                ca.pivot = body.transform.Find("Pivot");
                ca.walkRef = spec.walk * spec.scale; ca.runRef = spec.run * spec.scale;
                // gestes : le Rampeur court plié en deux, bras bas ; le Monteur reste droit, lourd
                switch (model)
                {
                    case "Rampeur": ca.hunch = 38f; ca.reach = 0.35f; ca.twitch = 1f; break;
                    case "Monteur": ca.hunch = 8f; ca.reach = 0.4f; ca.twitch = 0.45f; break;
                    default: ca.hunch = 18f; ca.reach = 0.85f; ca.twitch = 1f; break;
                }
                return brain;
            }

            // repli : formes simples si le modèle manque
            Debug.LogWarning($"[Scène] modèle absent pour {name} : {model}");
            col.height = h * 0.8f; col.center = new Vector3(0, h * 0.4f, 0);
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Corps (provisoire)";
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(go.transform, false);
            capsule.transform.localPosition = new Vector3(0, h / 2, 0);
            capsule.transform.localScale = new Vector3(0.6f, h / 2, 0.6f);
            capsule.GetComponent<Renderer>().sharedMaterial = Mat("Grille", new Color(0.25f, 0.2f, 0.18f));
            if (dormant) capsule.transform.localRotation = Quaternion.Euler(80, 0, 0);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Tete";
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0, h - 0.12f, 0.05f);
            head.transform.localScale = Vector3.one * 0.26f;
            head.GetComponent<Renderer>().sharedMaterial = Mat("Prise", new Color(0.25f, 0.9f, 1f));
            head.AddComponent<Hitbox>().part = BodyPart.Head;
            return brain;
        }
    }
}
