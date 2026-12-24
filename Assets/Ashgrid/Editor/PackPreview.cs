using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Planches d'aperçu des prefabs du pack (rendu HDRP), avec un mannequin de 1,80 m pour l'échelle,
    /// et vues de la scène d'exemple. Lancer sans -nographics (il faut la carte graphique).
    /// Sortie : Logs/Ashgrid/apercu_*.png (hors du projet versionné).
    /// </summary>
    public static class PackPreview
    {
        const int Cell = 300, Cols = 7;
        const string Out = "Logs/Ashgrid";

        public static void PrefabsBatch()
        {
            try { Prefabs(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void ExampleBatch()
        {
            try { Example(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        internal static Camera MakeCamera(Color bg, float ev)
        {
            var vgo = new GameObject("Volume");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var exp = profile.Add<Exposure>(true);
            exp.mode.Override(ExposureMode.Fixed);
            exp.fixedExposure.Override(ev);
            var sky = profile.Add<GradientSky>(true);
            sky.top.Override(new Color(0.5f, 0.55f, 0.6f)); sky.middle.Override(new Color(0.4f, 0.4f, 0.4f)); sky.bottom.Override(new Color(0.15f, 0.15f, 0.15f));
            var env = profile.Add<VisualEnvironment>(true);
            env.skyType.Override((int)SkyType.Gradient);
            vol.sharedProfile = profile;

            var cgo = new GameObject("Camera");
            var cam = cgo.AddComponent<Camera>();
            var hd = cgo.AddComponent<HDAdditionalCameraData>();
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR = bg;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            return cam;
        }

        internal static Light Sun(string name, Vector3 euler, float lux)
        {
            var go = new GameObject(name);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = lux;
            l.shadows = LightShadows.Soft;
            go.AddComponent<HDAdditionalLightData>();
            go.transform.rotation = Quaternion.Euler(euler);
            return l;
        }

        internal static Texture2D Grab(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            // pas de flou de mouvement : entre deux photos, l'image d'avant date de trop loin
            var hd = cam.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            bool custom = hd && hd.customRenderingSettings;
            if (hd)
            {
                hd.customRenderingSettings = true;
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)UnityEngine.Rendering.HighDefinition.FrameSettingsField.MotionBlur] = true;
                hd.renderingPathCustomFrameSettings.SetEnabled(UnityEngine.Rendering.HighDefinition.FrameSettingsField.MotionBlur, false);
            }
            cam.Render(); cam.Render();
            if (hd) hd.customRenderingSettings = custom;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static void GamePrefabsBatch()
        {
            try { Prefabs(PrefabFactory.Out, "jeu_"); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Prefabs() => Prefabs(PackSurvey.PackRoot, "");

        public static void Prefabs(string root, string prefix)
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Out);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = MakeCamera(new Color(0.18f, 0.19f, 0.2f), 0f);
            Sun("Soleil", new Vector3(45, -35, 0), 3f);
            Sun("Contre", new Vector3(30, 150, 0), 1f);

            var man = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            man.name = "Mannequin 1,80 m";
            man.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);

            var groups = AssetDatabase.FindAssets("t:Prefab", new[] { root })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .GroupBy(p => Path.GetFileName(Path.GetDirectoryName(p)));
            var index = new List<string>();
            foreach (var g in groups)
            {
                var paths = g.ToList();
                int rows = Mathf.CeilToInt(paths.Count / (float)Cols);
                var sheet = new Texture2D(Cell * Cols, Cell * rows, TextureFormat.RGB24, false);
                var fill = Enumerable.Repeat(new Color32(20, 20, 20, 255), sheet.width * sheet.height).ToArray();
                sheet.SetPixels32(fill);
                for (int i = 0; i < paths.Count; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    var b = BoundsOf(inst);
                    man.transform.position = new Vector3(b.max.x + 0.4f, b.min.y + 0.9f, b.center.z);
                    var all = b; all.Encapsulate(BoundsOf(man));
                    var dir = new Vector3(0.9f, 0.55f, -1.1f).normalized;
                    float radius = all.extents.magnitude;
                    float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                    cam.transform.position = all.center + dir * dist;
                    cam.transform.LookAt(all.center);
                    var shot = Grab(cam, Cell, Cell);
                    int cx = (i % Cols) * Cell, cy = (rows - 1 - i / Cols) * Cell;
                    sheet.SetPixels(cx, cy, Cell, Cell, shot.GetPixels());
                    Object.DestroyImmediate(shot);
                    Object.DestroyImmediate(inst);
                    index.Add($"{g.Key}\t{i}\t{prefab.name}");
                }
                sheet.Apply();
                File.WriteAllBytes($"{Out}/apercu_{prefix}{g.Key}.png", sheet.EncodeToPNG());
                Debug.Log($"[Aperçu] {g.Key} : {paths.Count} prefabs");
            }
            File.WriteAllLines($"{Out}/apercu_{prefix}index.tsv", index);
        }

        public static void Example()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Out);
            var path = AssetDatabase.FindAssets("t:Scene", new[] { PackSurvey.PackRoot }).Select(AssetDatabase.GUIDToAssetPath).First();
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var cams = Object.FindObjectsByType<Camera>();
            Debug.Log($"[Aperçu] scène {path} : {cams.Length} caméras, {Object.FindObjectsByType<Light>().Length} lumières, {Object.FindObjectsByType<Volume>().Length} volumes");
            var floors = Object.FindObjectsByType<MeshRenderer>().Where(r => r.name.ToLowerInvariant().Contains("floor")).ToArray();
            var world = floors.Length > 0 ? floors[0].bounds : new Bounds();
            foreach (var r in floors) world.Encapsulate(r.bounds);
            Debug.Log($"[Aperçu] sols : {floors.Length}, emprise {world.size}, centre {world.center}");
            var cam = cams.FirstOrDefault(c => c.isActiveAndEnabled) ?? cams.FirstOrDefault();
            if (!cam) { cam = new GameObject("Camera").AddComponent<Camera>(); cam.gameObject.AddComponent<HDAdditionalCameraData>(); }
            var anim = cam.GetComponentInParent<Animator>();
            if (anim) anim.enabled = false;
            int n = 0;
            File.WriteAllBytes($"{Out}/exemple_{n++}.png", Grab(cam, 960, 540).EncodeToPNG());
            // quelques vues à hauteur d'yeux (1,7 m × 1,6, l'échelle du pack), au hasard sur les sols
            var rnd = new System.Random(7);
            foreach (var f in floors.OrderBy(_ => rnd.Next()).Take(7))
            {
                var c = f.bounds.center;
                cam.transform.position = new Vector3(c.x, f.bounds.max.y + 2.7f, c.z);
                cam.transform.rotation = Quaternion.Euler(5f, rnd.Next(0, 4) * 90f, 0f);
                File.WriteAllBytes($"{Out}/exemple_{n++}.png", Grab(cam, 960, 540).EncodeToPNG());
            }
            Debug.Log($"[Aperçu] {n} vues de la scène d'exemple");
        }

        /// <summary>Essaie des matériaux du pack sur la case vide (matériau absent du pack) de quelques prefabs.</summary>
        public static void CandidatesBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = MakeCamera(new Color(0.18f, 0.19f, 0.2f), 0f);
                Sun("Soleil", new Vector3(45, -35, 0), 3f);
                Sun("Contre", new Vector3(30, 150, 0), 1f);
                string[] prefabs = { "Props/operating_bed_A", "Props/operating_lamp_A_R", "Props/morgue_sink", "Brushes/wall_morgue" };
                string[] mats = { "Props/medical_furniture", "Props/hospitalFurnitureMat", "Walls&Floors/edgesAndBars", "Props/heaterAndPipes", "Walls&Floors/tiles_A", "Walls&Floors/tiles_A_2", "Props/lamps", "Elevator/elevatorMat" };
                var sheet = new Texture2D(Cell * mats.Length, Cell * prefabs.Length, TextureFormat.RGB24, false);
                for (int i = 0; i < prefabs.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PackSurvey.PackRoot}/Prefabs/{prefabs[i]}.prefab");
                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = AssetDatabase.LoadAssetAtPath<Material>($"{PackSurvey.PackRoot}/Materials/{mats[j]}.mat");
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                        foreach (var r in inst.GetComponentsInChildren<Renderer>())
                        {
                            var arr = r.sharedMaterials;
                            for (int k = 0; k < arr.Length; k++) if (!arr[k]) arr[k] = m;
                            r.sharedMaterials = arr;
                        }
                        var b = BoundsOf(inst);
                        var dir = new Vector3(0.9f, 0.55f, -1.1f).normalized;
                        float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.8f;
                        cam.transform.position = b.center + dir * dist;
                        cam.transform.LookAt(b.center);
                        var shot = Grab(cam, Cell, Cell);
                        sheet.SetPixels(j * Cell, (prefabs.Length - 1 - i) * Cell, Cell, Cell, shot.GetPixels());
                        Object.DestroyImmediate(shot);
                        Object.DestroyImmediate(inst);
                    }
                }
                sheet.Apply();
                File.WriteAllBytes($"{Out}/candidats.png", sheet.EncodeToPNG());
                Debug.Log("[Aperçu] candidats écrits");
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Personnages : de face, en marche (clip échantillonné) et couchés. Logs/Ashgrid/personnages_*.png.</summary>
        public static void CharactersBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = MakeCamera(new Color(0.18f, 0.19f, 0.2f), 0f);
                cam.fieldOfView = 30f;
                Sun("Soleil", new Vector3(40, -25, 0), 3f);
                Sun("Contre", new Vector3(30, 160, 0), 1.2f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.localScale = Vector3.one * 3f;
                floor.GetComponent<Renderer>().sharedMaterial = PrefabFactory.HdrpMat("Apercu_sol", new Color(0.3f, 0.3f, 0.3f), 0f, 0.2f);
                var man = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                man.name = "Mannequin 1,80 m";
                man.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
                man.transform.position = new Vector3(-1.4f, 0.9f, 0f);

                var insts = new List<GameObject>();
                for (int i = 0; i < CharacterFactory.Specs.Length; i++)
                {
                    var p = CharacterFactory.Prefab(CharacterFactory.Specs[i].name);
                    if (!p) continue;
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(p);
                    g.transform.SetPositionAndRotation(new Vector3(i * 1.7f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));   // de face : leur avant (+Z) vers la caméra
                    insts.Add(g);
                }
                var center = new Vector3((insts.Count - 1) * 1.7f / 2f - 0.7f, 1.05f, 0f);
                void Shot(string name, Vector3 dir, float dist)
                {
                    cam.transform.position = center + dir.normalized * dist;
                    cam.transform.LookAt(center);
                    for (int k = 0; k < 3; k++) cam.Render();
                    File.WriteAllBytes($"{Out}/personnages_{name}.png", Grab(cam, 1400, 640).EncodeToPNG());
                }
                Shot("face", new Vector3(0f, 0.12f, -1f), 13f);
                // marche : chaque modèle échantillonné au milieu de son clip de marche, vu de trois quarts
                foreach (var g in insts)
                {
                    var anim = g.GetComponentInChildren<Animator>();
                    var walk = anim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == "Marche");
                    if (walk) walk.SampleAnimation(anim.gameObject, walk.length * 0.3f);
                    g.transform.rotation = Quaternion.Euler(0f, 240f, 0f);
                }
                Shot("marche", new Vector3(0.35f, 0.15f, -1f), 13f);
                // couchés, comme CharacterAnimation pour un mort ou un dormeur
                foreach (var g in insts)
                {
                    var anim = g.GetComponentInChildren<Animator>();
                    var walk = anim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == "Marche");
                    if (walk) walk.SampleAnimation(anim.gameObject, 0f);
                    g.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    var pivot = g.transform.Find("Pivot");
                    pivot.localRotation = Quaternion.Euler(-88f, 0f, 0f);
                    pivot.localPosition = new Vector3(0f, 0.14f, 0f);
                }
                Shot("couche", new Vector3(0.3f, 0.9f, -1f), 12f);
                Debug.Log($"[Aperçu] {insts.Count} personnages rendus");
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Vues de contrôle de l'hôpital (sans jouer) : Logs/Ashgrid/hopital_*.png.</summary>
        public static void HospitalViewsBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Out);
                EditorSceneManager.OpenScene("Assets/Ashgrid/Scenes/Hopital_RDC.unity", OpenSceneMode.Single);
                foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                var cam = new GameObject("Camera de controle").AddComponent<Camera>();
                cam.gameObject.AddComponent<HDAdditionalCameraData>();
                cam.fieldOfView = 62f; cam.nearClipPlane = 0.05f;
                // la lampe d'épaule du héros, pour voir comme en jeu
                var lampGo = new GameObject("Lampe de controle");
                lampGo.transform.SetParent(cam.transform, false);
                lampGo.transform.localPosition = new Vector3(0.25f, -0.1f, 0f);
                var lamp = lampGo.AddComponent<Light>();
                lamp.type = LightType.Spot; lamp.range = 22f; lamp.spotAngle = 52f; lamp.innerSpotAngle = 22f;
                lamp.intensity = 420f; lamp.color = new Color(1f, 0.96f, 0.88f); lamp.shadows = LightShadows.Soft;
                lampGo.AddComponent<HDAdditionalLightData>();
                var views = new (string name, Vector3 from, Vector3 to)[]
                {
                    ("1_sas", new Vector3(1.4f, 1.6f, 10.6f), new Vector3(6f, 1.0f, 16f)),
                    ("2_couloir_est", new Vector3(1.2f, 1.6f, 8.75f), new Vector3(37f, 1.3f, 8.75f)),
                    ("3_couloir_ouest", new Vector3(36.3f, 1.6f, 8.75f), new Vector3(0f, 1.3f, 8.75f)),
                    ("4_accueil", new Vector3(15.8f, 1.6f, 10.6f), new Vector3(24f, 1.0f, 16.5f)),
                    ("5_cafeteria", new Vector3(28.3f, 1.6f, 10.6f), new Vector3(36f, 1.0f, 15f)),
                    ("6_box", new Vector3(9.4f, 1.6f, 3.0f), new Vector3(3f, 0.8f, 6.5f)),
                    ("7_pharmacie", new Vector3(17f, 1.6f, 7f), new Vector3(13f, 1.0f, 3f)),
                    ("8_radiologie", new Vector3(34.4f, 1.6f, 7f), new Vector3(29f, 1.0f, 2f)),
                    ("9_affiches_couloir", new Vector3(24.2f, 1.6f, 8.0f), new Vector3(26.25f, 1.6f, 10f)),
                    ("10_rusty", new Vector3(31.0f, 1.6f, 14.2f), new Vector3(28.75f, 1.6f, 17.5f)),
                    ("11_grille", new Vector3(18.6f, 1.55f, 8.3f), new Vector3(21f, 1.1f, 8.8f)),
                    ("12_accueil_ouest", new Vector3(19.5f, 1.6f, 12.0f), new Vector3(15f, 1.6f, 13.5f)),
                    // mobilier remis dans le bon sens, objets posés sur leur plateau
                    ("13_toilettes", new Vector3(21.2f, 1.7f, 7.1f), new Vector3(22.2f, 0.4f, 2.8f)),
                    ("14_paillasse", new Vector3(15.0f, 1.5f, 6.9f), new Vector3(13.4f, 0.75f, 5.5f)),
                    ("15_comptoir_accueil", new Vector3(22.4f, 1.55f, 14.4f), new Vector3(22.4f, 0.85f, 16.4f)),
                    ("16_comptoir_rusty", new Vector3(28.6f, 1.5f, 15.1f), new Vector3(28.5f, 0.6f, 17.2f)),
                    ("17_box_lavabo", new Vector3(6.6f, 1.55f, 4.6f), new Vector3(9.8f, 0.9f, 3.3f)),
                    ("18_armoire", new Vector3(15.6f, 1.3f, 5.6f), new Vector3(15.1f, 0.5f, 2.9f)),
                    ("19_etabli_sas", new Vector3(7.4f, 1.55f, 12.6f), new Vector3(9.4f, 0.75f, 13.2f)),
                };
                foreach (var v in views)
                {
                    cam.transform.position = v.from;
                    cam.transform.LookAt(v.to);
                    for (int i = 0; i < 4; i++) cam.Render();
                    File.WriteAllBytes($"{Out}/hopital_{v.name}.png", Grab(cam, 960, 540).EncodeToPNG());
                }
                // sans lampe : courant coupé partout, il ne reste que la nuit (pire cas)
                var sceneLights = Object.FindObjectsByType<Light>().Where(l => l != lamp && l.enabled).ToList();
                foreach (var l in sceneLights) l.enabled = false;
                lamp.enabled = false;
                // comme en jeu : la lueur de nuit, 2 m devant
                var nightGo = new GameObject("Vision de nuit");
                nightGo.transform.SetParent(cam.transform, false);
                nightGo.transform.localPosition = new Vector3(0f, 0.9f, 2f);
                var night = TestSceneBuilder.NightFill(nightGo);
                var dark = new (string name, Vector3 from, Vector3 to)[]
                {
                    ("20_nuit_couloir", new Vector3(1.2f, 1.6f, 8.75f), new Vector3(37f, 1.3f, 8.75f)),
                    ("21_nuit_accueil", new Vector3(15.8f, 1.6f, 10.6f), new Vector3(24f, 1.0f, 16.5f)),
                    ("22_nuit_toilettes", new Vector3(21.2f, 1.7f, 7.1f), new Vector3(22.2f, 0.4f, 2.8f)),
                };
                foreach (var v in dark)
                {
                    cam.transform.position = v.from;
                    cam.transform.LookAt(v.to);
                    for (int i = 0; i < 4; i++) cam.Render();
                    File.WriteAllBytes($"{Out}/hopital_{v.name}.png", Grab(cam, 960, 540).EncodeToPNG());
                }
                // fond de pile : la lueur orangée de la lampe vide (12 %)
                lamp.enabled = true; lamp.intensity = 420f * 0.12f; lamp.color = new Color(1f, 0.7f, 0.45f);
                cam.transform.position = dark[0].from; cam.transform.LookAt(dark[0].to);
                for (int i = 0; i < 4; i++) cam.Render();
                File.WriteAllBytes($"{Out}/hopital_23_nuit_fond_de_pile.png", Grab(cam, 960, 540).EncodeToPNG());
                foreach (var l in sceneLights) l.enabled = true;
                night.enabled = false;

                // plan vu de dessus, plafonds masqués
                lamp.enabled = false;
                foreach (var r in Object.FindObjectsByType<Renderer>().Where(r => r.transform.root.name == "Batiment" && r.GetComponentInParent<Unity.AI.Navigation.NavMeshModifier>() && r.transform.position.y > 3f)) r.enabled = false;
                cam.orthographic = true; cam.orthographicSize = 11f;
                cam.transform.position = new Vector3(18.75f, 30f, 8.75f);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var sun = Sun("Plan", new Vector3(60, 30, 0), 400f);
                for (int i = 0; i < 3; i++) cam.Render();
                File.WriteAllBytes($"{Out}/hopital_0_plan.png", Grab(cam, 1600, 940).EncodeToPNG());
                Debug.Log("[Aperçu] vues de l'hôpital écrites");
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
