using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.AI;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Fabrique de prefabs : transforme les prefabs du pack « HE - Abandoned Hospital v.2 » en prefabs du jeu,
    /// sans jamais modifier le pack.
    /// - échelle 0,625 (le kit est environ 1,6 fois plus grand que nature) : cases de 2,5 m, plafonds à 3,75 m ;
    /// - matériaux absents du pack remplacés (inox brossé pour la morgue, métal peint pour le bloc) ;
    /// - surfaces de pas, objets statiques, lampes reliées au courant, portes qui s'ouvrent ;
    /// - ensembles : portes posées dans leur encadrement.
    /// Sortie : Assets/Ashgrid/Prefabs/Hopital/.
    /// </summary>
    public static class PrefabFactory
    {
        public const float S = 0.625f;
        public const float Cell = 4f * S;          // 2,5 m
        public const float CeilingHeight = 6f * S; // 3,75 m
        public const string Out = "Assets/Ashgrid/Prefabs/Hopital";
        internal const string MatDir = "Assets/Ashgrid/Materials";

        // matériaux absents du pack (GUID cités par ses prefabs) → remplacement
        static readonly Dictionary<string, string> MissingByPrefab = new()
        {
            { "morgue", "Inox_brosse" }, { "wall_morgue", "Inox_brosse" },
            { "operating", "Metal_peint_use" }, { "ms_", "Metal_peint_use" },
        };

        static readonly Dictionary<string, Material> mats = new();

        [MenuItem("Ashgrid/Pack hôpital/Fabriquer les prefabs du jeu")]
        public static void BuildMenu()
        {
            int n = Build();
            EditorUtility.DisplayDialog("Ashgrid", $"{n} prefabs fabriqués dans {Out}.", "OK");
        }

        public static void BuildBatch()
        {
            try { int n = Build(); Debug.Log($"[Fabrique] {n} prefabs dans {Out}"); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static int Build()
        {
            DataImporter.Folder("Assets/Ashgrid", "Prefabs");
            DataImporter.Folder("Assets/Ashgrid/Prefabs", "Hopital");
            DataImporter.Folder("Assets/Ashgrid", "Materials");
            mats.Clear();
            Mat("Inox_brosse", new Color(0.62f, 0.63f, 0.62f), 1f, 0.58f);
            Mat("Metal_peint_use", new Color(0.33f, 0.36f, 0.34f), 0.15f, 0.32f);

            int n = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { PackSurvey.PackRoot }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var cat = Path.GetFileName(Path.GetDirectoryName(path));
                if (cat == "Prefabs") cat = "Divers";
                Wrap(src, cat);
                n++;
            }
            n += DoorSets();
            n += Ceiling();
            AssetDatabase.SaveAssets();
            return n;
        }

        // --- matériaux -------------------------------------------------------------

        /// <summary>Matériau HDRP/Lit du jeu (créé ou mis à jour), émissif si emissive n'est pas noir.</summary>
        public static Material HdrpMat(string name, Color c, float metallic, float smoothness, Color emissive = default)
        {
            DataImporter.Folder("Assets/Ashgrid", "Materials");
            var m = Mat(name, c, metallic, smoothness);
            if (emissive.maxColorComponent > 0f)
            {
                m.SetColor("_EmissiveColor", emissive);
                m.SetColor("_EmissiveColorLDR", emissive.linear);
                HDShaderUtils.ResetMaterialKeywords(m);
            }
            return m;
        }

        static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("HDRP/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static void FixMaterials(GameObject inst, string prefabName)
        {
            var key = MissingByPrefab.Keys.FirstOrDefault(k => prefabName.StartsWith(k));
            if (key == null) return;
            var repl = mats[MissingByPrefab[key]];
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < arr.Length; i++) if (!arr[i]) { arr[i] = repl; changed = true; }
                if (changed) r.sharedMaterials = arr;
            }
        }

        // --- un prefab du pack → un prefab du jeu ------------------------------------

        static GameObject Place(GameObject src, Transform parent, Vector3 packLocal, float rotY)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            inst.transform.localPosition = packLocal * S;
            inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            inst.transform.localScale = Vector3.one * S;
            FixMaterials(inst, src.name);
            return inst;
        }

        static void SetStatic(GameObject go, bool occluder)
        {
            var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (occluder) flags |= StaticEditorFlags.OccluderStatic;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }

        static string Save(GameObject root, string cat)
        {
            DataImporter.Folder(Out, cat);
            var path = $"{Out}/{cat}/{root.name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return path;
        }

        static void Wrap(GameObject src, string cat)
        {
            var root = new GameObject(src.name);
            var inst = Place(src, root.transform, Vector3.zero, 0f);
            var name = src.name;
            switch (cat)
            {
                case "Brushes":
                    SetStatic(root, !name.StartsWith("floorPlane_") && !name.Contains("Ceiling"));
                    var surf = SurfaceOf(inst);
                    if (surf.HasValue) root.AddComponent<SurfaceTag>().surface = surf.Value;
                    break;
                case "Decals":
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c, true);
                    SetStatic(root, false);
                    break;
                case "Props":
                    if (name.StartsWith("lamp_")) Lamp(root, inst);
                    else SetStatic(root, false);
                    break;
                case "Medicines":
                case "Divers":
                    SetStatic(root, false);
                    break;
                // Doors : battants seuls, utilisés par les ensembles ; Elevator : parties animées
            }
            Save(root, cat);
        }

        static SurfaceType? SurfaceOf(GameObject inst)
        {
            var names = inst.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name.ToLowerInvariant()).ToList();
            if (names.Count == 0) return null;
            var n = inst.name.ToLowerInvariant();
            if (!n.Contains("floor") && !n.Contains("stairs")) return null;
            if (names.Any(m => m.Contains("rubber"))) return SurfaceType.Linoleum;
            if (names.Any(m => m.Contains("floortiles") || m.Contains("tiles"))) return SurfaceType.Tile;
            if (names.Any(m => m.Contains("edges"))) return SurfaceType.Metal;
            return SurfaceType.Concrete;
        }

        /// <summary>Plafonnier : lumière et émission reliées au courant ; portée et intensité ramenées à l'échelle.</summary>
        static void Lamp(GameObject root, GameObject inst)
        {
            var lights = inst.GetComponentsInChildren<Light>(true);
            foreach (var l in lights)
            {
                l.range *= S;
                l.intensity *= S * S;          // même éclairement à distance réduite
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.shadows = LightShadows.Soft;
            }
            var gl = root.AddComponent<GridLight>();
            gl.zone = "secours";
            gl.lights = lights;
            gl.emissive = inst.GetComponentsInChildren<Renderer>(true);
            GameObjectUtility.SetStaticEditorFlags(root, 0);
        }

        /// <summary>Plafond plat : la dalle de sol retournée, avec le matériau de plafond du pack. Exclu de la navigation.</summary>
        static int Ceiling()
        {
            var root = new GameObject("Plafond");
            var inst = Place(Pack("Brushes", "floorPlane"), root.transform, Vector3.zero, 0f);
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 180f);
            var ceil = AssetDatabase.LoadAssetAtPath<Material>($"{PackSurvey.PackRoot}/Materials/Walls&Floors/ceiling_A.mat");
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = ceil;
            SetStatic(root, false);
            var mod = root.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
            Save(root, "Ensembles");
            return 1;
        }

        // --- ensembles : portes dans leur encadrement --------------------------------

        static GameObject Pack(string cat, string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PackSurvey.PackRoot}/Prefabs/{cat}/{name}.prefab");

        static int DoorSets()
        {
            // positions relevées dans la scène d'exemple du pack (unités du pack)
            DoorSet("Porte_A", "doors_jamb_A", "doors_A", new Vector3(-0.045f, 1.649f, 0.885f), 0f, 1.77f, false);
            DoorSet("Porte_B", "doors_jamb_B", "doors_B", new Vector3(0.045f, 1.482f, -0.637f), 180f, 1.275f, false);
            DoorSet("Porte_double", "doors_jamb_C", "doors_C", Vector3.zero, 0f, 1.276f, true);
            DoorSet("Porte_large", "doors_jamb_wide", "doors_wide", Vector3.zero, 0f, 2.873f, true);
            return 4;
        }

        /// <summary>
        /// Dans le pack, les vitres des portes sont marquées « immobiles » : Unity les fond dans le décor et elles restent en place
        /// quand le battant s'ouvre. Rien de ce qui bouge avec une porte ne doit l'être.
        /// </summary>
        static bool Loosen(GameObject moving)
        {
            bool any = false;
            foreach (var t in moving.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                any = true;
            }
            return any;
        }

        /// <summary>Corrige les portes déjà fabriquées, sans avoir à tout reconstruire.</summary>
        [InitializeOnLoadMethod]
        static void LoosenDoors() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var name in new[] { "Porte_A", "Porte_B", "Porte_double", "Porte_large" })
            {
                string path = $"{Out}/Ensembles/{name}.prefab";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset || !asset.TryGetComponent<Door>(out var made) || !made.leaf) continue;
                if (!Leaves(made).Any(l => l.GetComponentsInChildren<Transform>(true).Any(t => GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0))) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                foreach (var l in Leaves(root.GetComponent<Door>()).ToArray()) Loosen(l.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        };

        static System.Collections.Generic.IEnumerable<Transform> Leaves(Door d) => new[] { d.leaf, d.leafB }.Where(l => l);

        static void DoorSet(string name, string jamb, string door, Vector3 doorLocal, float doorRot, float width, bool twoWings)
        {
            var root = new GameObject(name);
            var j = Place(Pack("Brushes", jamb), root.transform, Vector3.zero, 0f);
            SetStatic(j, true);
            var d = Place(Pack("Doors", door), root.transform, doorLocal, doorRot);
            Loosen(d);
            // le battant bouge : hors du NavMesh cuit (l'obstacle « carving » le remplace quand la porte est fermée)
            d.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            var comp = root.AddComponent<Door>();
            comp.motion = Door.Motion.Swing;
            comp.amount = 95f;
            comp.duration = 0.8f;
            comp.noise = 6f;
            if (twoWings)
            {
                var wings = d.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform).Where(t => t.parent == d.transform).OrderBy(t => t.localPosition.z).ToArray();
                comp.leaf = wings.Length > 1 ? wings[1] : d.transform;
                comp.leafB = wings.Length > 1 ? wings[0] : null;
            }
            else comp.leaf = d.transform;
            var focus = new GameObject("Poignee").transform;
            focus.SetParent(root.transform, false);
            focus.localPosition = new Vector3(0f, 1.05f, 0f);
            comp.focusPoint = focus;
            comp.range = 1.4f;
            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.carving = true;
            obs.center = new Vector3(0f, 1.0f, 0f);
            obs.size = new Vector3(0.3f, 2.0f, width * S);
            var audio = root.AddComponent<AudioSource>();
            audio.spatialBlend = 1f; audio.playOnAwake = false; audio.minDistance = 1.5f; audio.maxDistance = 25f;
            comp.audioSource = audio;
            Save(root, "Ensembles");
        }
    }
}
