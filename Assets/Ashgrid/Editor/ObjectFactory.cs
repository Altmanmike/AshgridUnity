using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Les objets à ramasser, et le pistolet : modèles de Assets/Ashgrid/Objets (un FBX par identifiant d'objet, taille réelle),
    /// fabriqués sous Blender d'après les icônes ; pinces, tournevis, rouleaux, pistolet et tableau électrique viennent de Poly Haven (CC0).
    /// Fabrique : Materials/Obj_*, Prefabs/Objets/&lt;id&gt;. Pour changer un objet : remplacer son FBX, puis relancer la fabrique.
    /// </summary>
    public static class ObjectFactory
    {
        const string Dir = "Assets/Ashgrid/Objets", PrefabDir = "Assets/Ashgrid/Prefabs/Objets";

        // matière : couleur, métal, lissage, lumière propre, opacité
        static readonly Dictionary<string, (Color c, float metal, float smooth, float glow, float alpha)> Look = new()
        {
            { "laiton", (new Color(0.78f, 0.62f, 0.32f), 0.7f, 0.65f, 0f, 1f) },
            { "porcelaine", (new Color(0.80f, 0.77f, 0.69f), 0f, 0.6f, 0f, 1f) },
            { "cuivre", (new Color(0.82f, 0.46f, 0.31f), 0.7f, 0.65f, 0f, 1f) },
            { "jaune", (new Color(0.80f, 0.58f, 0.10f), 0f, 0.55f, 0f, 1f) },
            { "acier", (new Color(0.62f, 0.62f, 0.61f), 0.6f, 0.6f, 0f, 1f) },
            { "acier_noir", (new Color(0.30f, 0.30f, 0.31f), 0.6f, 0.5f, 0f, 1f) },
            { "ambre", (new Color(0.62f, 0.34f, 0.10f), 0f, 0.85f, 0f, 0.72f) },
            { "plastique_noir", (new Color(0.13f, 0.13f, 0.14f), 0f, 0.55f, 0f, 1f) },
            { "ecran", (new Color(0.10f, 0.22f, 0.22f), 0f, 0.9f, 0.25f, 1f) },
            { "bouton", (new Color(0.50f, 0.51f, 0.51f), 0f, 0.5f, 0f, 1f) },
            { "carton", (new Color(0.62f, 0.51f, 0.38f), 0f, 0.15f, 0f, 1f) },
            { "papier", (new Color(0.80f, 0.76f, 0.66f), 0f, 0.1f, 0f, 1f) },
            { "verre", (new Color(0.80f, 0.88f, 0.88f), 0f, 0.95f, 0f, 0.16f) },
            { "verre_brun", (new Color(0.36f, 0.17f, 0.05f), 0f, 0.92f, 0f, 0.85f) },
            { "serum", (new Color(0.22f, 0.80f, 0.20f), 0f, 0.85f, 0.35f, 1f) },
            { "rouille", (new Color(0.42f, 0.32f, 0.26f), 0.4f, 0.35f, 0f, 1f) },
            { "email_rouge", (new Color(0.62f, 0.14f, 0.10f), 0f, 0.6f, 0f, 1f) },
            { "ruban_bleu", (new Color(0.28f, 0.40f, 0.62f), 0f, 0.2f, 0f, 1f) },
            { "plaque_bleue", (new Color(0.12f, 0.48f, 0.52f), 0f, 0.5f, 0f, 1f) },
            { "cendre", (new Color(0.13f, 0.12f, 0.11f), 0f, 0.1f, 0f, 1f) },
            { "braise", (new Color(1f, 0.32f, 0.06f), 0f, 0.3f, 7f, 1f) },
            { "eclair", (new Color(0.35f, 0.78f, 1f), 0f, 0.3f, 9f, 1f) },
            { "caoutchouc", (new Color(0.34f, 0.12f, 0.08f), 0f, 0.4f, 0f, 1f) },
            { "mercure", (new Color(0.85f, 0.15f, 0.12f), 0f, 0.8f, 0f, 1f) },
            { "email", (new Color(0.80f, 0.78f, 0.72f), 0f, 0.7f, 0f, 1f) },
            { "noir_liquide", (new Color(0.02f, 0.018f, 0.025f), 0f, 0.95f, 0f, 1f) },
        };

        public static GameObject Prefab(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{id}.prefab");

        /// <summary>Ce qui fait partie du décor : pas de boîte pour le viser.</summary>
        static readonly HashSet<string> Decor = new() { "pistol", "tableau", "fusible_pose", "digicode", "vanne_murale" };

        public static void EnsureBuilt() { if (new[] { "pistol", "tableau", "digicode", "vanne_murale", "stethoscope" }.Any(id => !Prefab(id))) Build(); BloodFactory.EnsureBuilt(); Spark(); }

        [InitializeOnLoadMethod]
        static void Auto() => EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Spark(); };

        /// <summary>La matière de l'éclat qui signale les objets (Resources/Eclat, lue par <see cref="Glint"/>).</summary>
        static void Spark()
        {
            const string path = "Assets/Ashgrid/Resources/Eclat/eclat.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) || !File.Exists($"{Dir}/eclat.png")) return;
            DataImporter.Folder("Assets/Ashgrid/Resources", "Eclat");
            var m = new Material(Shader.Find("HDRP/Unlit")) { name = "eclat" };
            m.SetTexture("_UnlitColorMap", T("eclat", TextureImporterType.Default, true));
            m.SetColor("_UnlitColor", Color.white);
            m.SetFloat("_BlendMode", 1f);             // la lumière s'ajoute
            m.SetFloat("_EnableFogOnTransparent", 0f);
            HDMaterial.SetSurfaceType(m, true);
            HDShaderUtils.ResetMaterialKeywords(m);
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
        }

        static Texture2D T(string file, TextureImporterType type, bool srgb)
        {
            string path = $"{Dir}/{file}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            if (ti.textureType != type || ti.sRGBTexture != srgb)
            {
                ti.textureType = type; ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>La matière du jeu qui porte ce nom dans le modèle (« Obj_laiton », « Obj_ph_pliers »…).</summary>
        static Material Matter(string name)
        {
            string key = name.StartsWith("Obj_") ? name[4..] : name;
            bool scanned = key.StartsWith("ph_");
            var look = scanned ? (c: Color.white, metal: 0f, smooth: 0.5f, glow: 0f, alpha: 1f) : Look[key];
            var c = look.c; c.a = look.alpha;
            var m = PrefabFactory.HdrpMat("Obj_" + key, c, look.metal, look.smooth, look.glow > 0f ? look.c * look.glow : scanned ? default : look.c * 0.05f);   // un rien de lumière : on doit pouvoir les trouver dans le noir
            bool clear = look.alpha < 1f;
            if (!clear && look.glow <= 0f && key != "noir_liquide")
            {
                string set = scanned ? key : look.metal > 0.5f ? "Usure_metal" : "Usure_mat";
                m.SetTexture("_BaseColorMap", T(scanned ? key + "_couleur" : "Usure_couleur", TextureImporterType.Default, true));
                m.SetTexture("_MaskMap", T(set + "_masque", TextureImporterType.Default, false));
                if (scanned) { m.SetTexture("_NormalMap", T(key + "_normale", TextureImporterType.NormalMap, false)); m.SetFloat("_NormalScale", 1f); }
                m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", scanned ? 1f : look.metal);
                m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", scanned ? 1f : Mathf.Min(1f, look.smooth * 1.35f));
                m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
            }
            HDMaterial.SetSurfaceType(m, clear);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        [MenuItem("Ashgrid/Objets/Fabriquer les objets à ramasser")]
        public static void Build()
        {
            DataImporter.Folder("Assets/Ashgrid/Prefabs", "Objets");
            int n = 0;
            foreach (var file in Directory.GetFiles(Dir, "*.fbx"))
            {
                string path = file.Replace('\\', '/'), id = Path.GetFileNameWithoutExtension(path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;   // pour les noms des matières
                mi.bakeAxisConversion = true; mi.preserveHierarchy = true;
                mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false; mi.importLights = false;
                mi.SaveAndReimport();

                var root = new GameObject(id);
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform);
                g.name = "Modele";
                var rs = g.GetComponentsInChildren<MeshRenderer>();
                foreach (var r in rs) r.sharedMaterials = r.sharedMaterials.Select(m => Matter(m.name)).ToArray();
                if (!Decor.Contains(id))
                {
                    // une boîte un peu plus grande que l'objet : facile à viser du regard, sans gêner le passage
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    var box = root.AddComponent<BoxCollider>();
                    box.isTrigger = true; box.center = b.center;
                    box.size = Vector3.Max(b.size + Vector3.one * 0.03f, Vector3.one * 0.14f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{id}.prefab");
                Object.DestroyImmediate(root);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Fabrique] {n} objets");
        }

        // --- contrôle --------------------------------------------------------------------------------------------

        /// <summary>Comme en jeu (<see cref="Interactor"/>) : d'au moins un endroit où le héros peut se tenir, l'objet lui est proposé.</summary>
        static int Offered(Pickup pk)
        {
            int from = 0;
            var near = new Collider[64];
            for (int i = 0; i < 48; i++)
            {
                var o = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * (0.6f + 0.35f * (i / 16));
                if (!UnityEngine.AI.NavMesh.SamplePosition(pk.transform.position + o + Vector3.down * 0.7f, out var stand, 0.9f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                var origin = stand.position + Vector3.up * 1.1f;
                if (!pk.InReach(origin)) continue;
                int n = Physics.OverlapSphereNonAlloc(origin, 2.2f, near, ~0, QueryTriggerInteraction.Collide);
                if (!near.Take(n).Any(c => c.GetComponentInParent<Interactable>() == pk)) continue;
                if (!Interactor.Hidden(origin, pk, null, ~0)) from++;
            }
            return from;
        }

        /// <summary>
        /// Les deux niveaux : plus aucun objet à prendre en forme de cube, chacun posé sur quelque chose,
        /// et une photo de chacun à sa place (Logs/Ashgrid/objets_*.png).
        /// </summary>
        public static void CheckBatch()
        {
            int bad = 0;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                const string outDir = "Logs/Ashgrid";
                Directory.CreateDirectory(outDir);
                var report = new StringBuilder();
                foreach (var scene in new[] { "Hopital_RDC", "Clinique" })
                {
                    EditorSceneManager.OpenScene($"Assets/Ashgrid/Scenes/{scene}.unity", OpenSceneMode.Single);
                    foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                    var cam = new GameObject("Photo").AddComponent<Camera>();
                    cam.gameObject.AddComponent<HDAdditionalCameraData>();
                    cam.fieldOfView = 30f; cam.nearClipPlane = 0.03f; cam.enabled = false;
                    var lamp = new GameObject("Appoint").AddComponent<Light>();
                    lamp.gameObject.AddComponent<HDAdditionalLightData>();
                    lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela; lamp.intensity = 9f; lamp.range = 3f; lamp.shadows = LightShadows.None;
                    var done = new HashSet<string>();
                    Physics.SyncTransforms();
                    foreach (var pk in Object.FindObjectsByType<Pickup>().OrderBy(p => p.item.id))
                    {
                        var filters = pk.GetComponentsInChildren<MeshFilter>();
                        bool cube = filters.Length == 0 || filters.Any(f => f.sharedMesh && f.sharedMesh.name is "Cube" or "Sphere" or "Cylinder" or "Capsule");
                        var rs = pk.GetComponentsInChildren<Renderer>();
                        var b = rs[0].bounds;
                        foreach (var r in rs) b.Encapsulate(r.bounds);
                        // ce qui le porte : le premier solide sous lui (les meubles sans volume de collision ne comptent pas)
                        float gap = Physics.Raycast(b.center + Vector3.up * 0.3f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? b.min.y - hit.point.y : 9f;
                        int spots = Offered(pk);
                        bool offered = spots >= 3;
                        bool ok = !cube && offered;
                        if (!ok) bad++;
                        report.AppendLine($"[{(ok ? "ok" : "ÉCHEC")}] {scene} : {pk.item.id} {b.center:0.00}, écart au support {gap:0.000} m{(cube ? " : encore un volume de base" : "")}{(offered ? "" : " : TROP DIFFICILE À PRENDRE")}, {spots} endroits sur 48");
                        if (!done.Add(pk.item.id)) continue;
                        var from = b.center + new Vector3(0.45f, 0.75f, -0.6f);
                        foreach (var a in new[] { 0f, 90f, 180f, 270f })   // du côté où rien ne cache l'objet
                        {
                            var d = Quaternion.Euler(0f, a, 0f) * new Vector3(0.45f, pk.item.id == "fuse_case" ? 0.05f : 0.75f, -0.6f);
                            if (Physics.Raycast(b.center + Vector3.up * 0.05f, d.normalized, 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            from = b.center + d; break;
                        }
                        cam.transform.position = from; cam.transform.LookAt(b.center);
                        lamp.transform.position = from + Vector3.up * 0.3f;
                        File.WriteAllBytes($"{outDir}/objet_{scene}_{pk.item.id}.png", PackPreview.Grab(cam, 480, 360).EncodeToPNG());
                    }
                }
                report.AppendLine(bad == 0 ? "TOUT PASSE" : $"{bad} ÉCHEC(S)");
                File.WriteAllText($"{outDir}/objets_rapport.txt", report.ToString());
            }
            catch (System.Exception e) { Debug.LogException(e); bad++; }
            EditorApplication.Exit(bad == 0 ? 0 : 1);
        }
    }
}
