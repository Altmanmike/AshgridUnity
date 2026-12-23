using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Fabrique les personnages à partir des modèles Meshy d'Ashgrid (riggés, clips « Walking » et « Running »),
    /// convertis en FBX par Blender dans Assets/Ashgrid/Personnages/&lt;Nom&gt;/ :
    /// réglages d'import, matériau HDRP (couleur, normales, masque métal/lissé), Animator avec un mélange
    /// marche/course sur « Speed », et prefab avec un pivot (pour les poses) et des zones de touche sur les os.
    /// </summary>
    public static class CharacterFactory
    {
        public const string Root = "Assets/Ashgrid/Personnages";
        public const string Out = "Assets/Ashgrid/Prefabs/Personnages";

        public class Spec
        {
            public string name;
            public float scale = 1f;
            public float walk = 1f, run = 2.6f;   // allure de référence des clips, à l'échelle 1
            public float tint = 0.8f;             // peau pâle : un peu moins blanche sous la lampe
            public bool hitboxes = true;
            public float Height => rawHeight * scale;
            public float rawHeight;
        }

        // tailles relevées dans Blender après conversion (m)
        public static readonly Spec[] Specs =
        {
            new() { name = "Grille", rawHeight = 1.726f, scale = 1f, walk = 1.0f, run = 2.6f },
            new() { name = "Rampeur", rawHeight = 2.217f, scale = 0.92f, walk = 1.1f, run = 3.4f },
            new() { name = "Monteur", rawHeight = 1.823f, scale = 1.18f, walk = 1.0f, run = 2.8f },
            // le Dr Lask sert de corps provisoire au héros, en attendant les modèles de Vesna et Ruben
            new() { name = "DrLask", rawHeight = 1.657f, scale = 1.75f / 1.657f, walk = 1.0f, run = 2.6f, tint = 1f, hitboxes = false },
        };

        public static Spec Get(string name) => Specs.FirstOrDefault(s => s.name == name);
        public static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Out}/{name}.prefab");

        [MenuItem("Ashgrid/Personnages/Fabriquer les personnages")]
        public static void BuildMenu()
        {
            int n = Build();
            EditorUtility.DisplayDialog("Ashgrid", $"{n} personnages fabriqués dans {Out}.", "OK");
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static int Build()
        {
            DataImporter.Folder("Assets/Ashgrid", "Prefabs");
            DataImporter.Folder("Assets/Ashgrid/Prefabs", "Personnages");
            int n = 0;
            foreach (var spec in Specs)
            {
                string dir = $"{Root}/{spec.name}";
                string fbx = $"{dir}/{spec.name}.fbx";
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(fbx)) { Debug.LogWarning($"[Personnages] modèle absent : {fbx}"); continue; }
                Textures(dir, spec.name);
                Model(fbx);
                var mat = MakeMaterial(dir, spec);
                var ctrl = Controller(dir, fbx, spec);
                MakePrefab(fbx, spec, mat, ctrl);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Personnages] {n} personnages fabriqués.");
            return n;
        }

        // --- import -------------------------------------------------------------------------

        static void Textures(string dir, string n)
        {
            Tex($"{dir}/{n}_couleur.png", TextureImporterType.Default, true);
            Tex($"{dir}/{n}_normale.png", TextureImporterType.NormalMap, false);
            Tex($"{dir}/{n}_masque.png", TextureImporterType.Default, false);
        }

        static void Tex(string path, TextureImporterType type, bool srgb)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning($"[Personnages] texture absente : {path}"); return; }
            if (ti.textureType == type && ti.sRGBTexture == srgb && ti.maxTextureSize == 2048 && ti.mipmapEnabled) return;
            ti.textureType = type; ti.sRGBTexture = srgb; ti.maxTextureSize = 2048; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        static void Model(string fbx)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            bool changed = false;
            void Set<T>(T now, T want, System.Action<T> apply) { if (!Equals(now, want)) { apply(want); changed = true; } }
            Set(mi.animationType, ModelImporterAnimationType.Generic, v => mi.animationType = v);
            Set(mi.materialImportMode, ModelImporterMaterialImportMode.None, v => mi.materialImportMode = v);
            Set(mi.importAnimation, true, v => mi.importAnimation = v);
            Set(mi.importCameras, false, v => mi.importCameras = v);
            Set(mi.importLights, false, v => mi.importLights = v);
            Set(mi.bakeAxisConversion, true, v => mi.bakeAxisConversion = v);
            if (changed) mi.SaveAndReimport();

            // clips : la marche et la course bouclent
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            bool dirty = mi.clipAnimations.Length == 0;
            foreach (var c in clips)
            {
                string want = c.takeName.Contains("Run") ? "Course" : c.takeName.Contains("Walk") ? "Marche" : c.name;
                if (c.name != want || !c.loopTime) { c.name = want; c.loopTime = true; dirty = true; }
            }
            if (dirty) { mi.clipAnimations = clips; mi.SaveAndReimport(); }
        }

        static Material MakeMaterial(string dir, Spec spec)
        {
            var m = PrefabFactory.HdrpMat("Personnage_" + spec.name, new Color(spec.tint, spec.tint, spec.tint), 0f, 0.5f);
            m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{spec.name}_couleur.png"));
            m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{spec.name}_normale.png"));
            m.SetFloat("_NormalScale", 1f);
            m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{spec.name}_masque.png"));
            m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f);
            m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 0.85f);
            m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static AnimatorController Controller(string dir, string fbx, Spec spec)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var walk = clips.FirstOrDefault(c => c.name == "Marche") ?? clips.FirstOrDefault();
            var run = clips.FirstOrDefault(c => c.name == "Course") ?? clips.LastOrDefault();
            string path = $"{dir}/{spec.name}_Animation.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.CreateBlendTreeInController("Deplacement", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            if (walk) tree.AddChild(walk, spec.walk * spec.scale);
            if (run && run != walk) tree.AddChild(run, spec.run * spec.scale);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // --- prefab -------------------------------------------------------------------------

        static void MakePrefab(string fbx, Spec spec, Material mat, AnimatorController ctrl)
        {
            var root = new GameObject(spec.name);
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            model.name = "Modele";
            model.transform.SetParent(pivot, false);
            model.transform.localScale = Vector3.one * spec.scale;
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // les modèles Meshy regardent -Z : on les tourne vers l'avant (+Z)

            var anim = model.GetComponent<Animator>();
            if (!anim) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                r.updateWhenOffscreen = true;   // la boîte englobante ne suit pas l'animation
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            if (spec.hitboxes)
            {
                // tête (de l'os de la tête à son extrémité), jambes, buste (pour quand il est couché)
                Sphere(model.transform, "Head", "head_end", 0.13f, BodyPart.Head);
                Capsule(model.transform, "Spine01", "neck", 0.17f, BodyPart.Body);
                foreach (var side in new[] { "Left", "Right" })
                {
                    Capsule(model.transform, side + "UpLeg", side + "Leg", 0.09f, BodyPart.Legs);
                    Capsule(model.transform, side + "Leg", side + "Foot", 0.075f, BodyPart.Legs);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{Out}/{spec.name}.prefab");
            Object.DestroyImmediate(root);
        }

        static Transform Bone(Transform t, string name) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == name);

        static void Sphere(Transform model, string from, string to, float radius, BodyPart part)
        {
            var a = Bone(model, from); var b = Bone(model, to);
            if (!a) { Debug.LogWarning($"[Personnages] os absent : {from}"); return; }
            var c = a.gameObject.AddComponent<SphereCollider>();
            var mid = b ? (a.position + b.position) / 2f : a.position + Vector3.up * radius;
            c.center = a.InverseTransformPoint(mid);
            c.radius = radius / Mathf.Max(1e-4f, a.lossyScale.x);
            a.gameObject.AddComponent<Hitbox>().part = part;
        }

        static void Capsule(Transform model, string from, string to, float radius, BodyPart part)
        {
            var a = Bone(model, from); var b = Bone(model, to);
            if (!a || !b) { Debug.LogWarning($"[Personnages] os absent : {from} / {to}"); return; }
            var c = a.gameObject.AddComponent<CapsuleCollider>();
            var local = a.InverseTransformPoint(b.position);
            c.center = local / 2f;
            var abs = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
            c.direction = abs.x > abs.y && abs.x > abs.z ? 0 : abs.y > abs.z ? 1 : 2;
            float s = Mathf.Max(1e-4f, a.lossyScale.x);
            c.radius = radius / s;
            c.height = local.magnitude + 2f * c.radius;
            a.gameObject.AddComponent<Hitbox>().part = part;
        }
    }
}
