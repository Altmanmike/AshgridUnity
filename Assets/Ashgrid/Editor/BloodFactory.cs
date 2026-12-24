using System.IO;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>Les matières du sang (Resources/Sang), à partir des images de Assets/Ashgrid/Sang. Fabriquées d'elles-mêmes si elles manquent.</summary>
    public static class BloodFactory
    {
        const string Src = "Assets/Ashgrid/Sang", Out = "Assets/Ashgrid/Resources/Sang";
        static readonly string[] Names = { "flaque_0", "flaque_1", "coulure_0" };

        [InitializeOnLoadMethod]
        static void Auto() => EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) EnsureBuilt(); };

        public static void EnsureBuilt()
        {
            foreach (var n in Names)
                if (!AssetDatabase.LoadAssetAtPath<Material>($"{Out}/{n}.mat") && File.Exists($"{Src}/{n}.png")) { Build(); return; }
        }

        [MenuItem("Ashgrid/Personnages/Fabriquer le sang")]
        public static void Build()
        {
            var shader = Shader.Find("HDRP/Decal");
            if (!shader) return;
            DataImporter.Folder("Assets/Ashgrid/Resources", "Sang");
            foreach (var n in Names)
            {
                string path = $"{Out}/{n}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(shader) { name = n }; AssetDatabase.CreateAsset(m, path); }
                m.SetTexture("_BaseColorMap", Texture(n, TextureImporterType.Default, true));
                m.SetTexture("_NormalMap", Texture(n + "_normale", TextureImporterType.NormalMap, false));
                m.SetTexture("_MaskMap", Texture(n + "_masque", TextureImporterType.Default, false));
                m.SetFloat("_DecalBlend", 1f);
                m.SetFloat("_AffectAlbedo", 1f); m.SetFloat("_AffectNormal", 1f); m.SetFloat("_AffectSmoothness", 1f);
                m.SetFloat("_AffectMetal", 0f); m.SetFloat("_AffectAO", 0f); m.SetFloat("_AffectEmission", 0f);
                m.SetFloat("_NormalBlendSrc", 0f); m.SetFloat("_MaskBlendSrc", 0f);   // opacité : celle de l'image de couleur
                m.SetInt("_DrawOrder", n.StartsWith("flaque") ? 1 : 0);
                HDShaderUtils.ResetMaterialKeywords(m);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Une flaque complète à deux endroits, de près et éclairée : pour juger le sang (Logs/Ashgrid/sang_*.png).</summary>
        public static void PhotoBatch()
        {
            int code = 1;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                foreach (var (scene, name, at) in new[] { ("Hopital_RDC", "carrelage", new Vector3(19.4f, 0f, 13.3f)), ("Clinique", "gravats", new Vector3(3.2f, 0f, 19.6f)) })
                {
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"Assets/Ashgrid/Scenes/{scene}.unity");
                    foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                    Physics.SyncTransforms();
                    var body = new GameObject("Corps").transform; body.position = at;
                    var b = BloodPool.Under(body, at + Vector3.up * 0.2f, 1.5f, true);
                    var cam = new GameObject("Photo").AddComponent<Camera>();
                    cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
                    cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f; cam.enabled = false;
                    cam.transform.position = at + new Vector3(0.2f, 1.7f, -1.7f); cam.transform.LookAt(at);
                    var l = new GameObject("Lampe").AddComponent<Light>();
                    l.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                    l.type = LightType.Point; l.lightUnit = UnityEngine.Rendering.LightUnit.Candela; l.intensity = 60f; l.range = 8f;
                    l.transform.position = at + new Vector3(-0.9f, 2f, -0.6f);
                    Debug.Log($"[Fabrique] sang {name} : {b.transform.position}, {b.Width:0.00} m");
                    File.WriteAllBytes($"Logs/Ashgrid/sang_{name}.png", PackPreview.Grab(cam, 800, 500).EncodeToPNG());
                }
                code = 0;
            }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        static Texture2D Texture(string name, TextureImporterType type, bool srgb)
        {
            string path = $"{Src}/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            ti.textureType = type; ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.maxTextureSize = 512;
            ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = srgb;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
