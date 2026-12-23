using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Armes de main. Pour l'instant : le pied-de-biche (« Crowbar 01 », Poly Haven, CC0, repris d'Ashgrid ;
    /// converti en FBX par Blender, textures 512 px). Il fait 55 cm ; on le tient par le bout droit. Son orientation n'est pas
    /// supposée : on la mesure sur le maillage (axe le plus long, bout qui se recourbe le plus = le crochet, sens de la courbure).
    /// Fabrique : Armes/PiedDeBiche/*, Prefabs/Armes/PiedDeBiche_sol (posé à plat, ramassable) et PiedDeBiche_main
    /// (origine dans le poing, crochet vers +Z), icône UI/Icones/crowbar.png.
    /// </summary>
    public static class WeaponFactory
    {
        const string Dir = "Assets/Ashgrid/Armes/PiedDeBiche";
        const string PrefabDir = "Assets/Ashgrid/Prefabs/Armes";
        const string Ground = PrefabDir + "/PiedDeBiche_sol.prefab";
        const string Hand = PrefabDir + "/PiedDeBiche_main.prefab";
        const string IconPath = "Assets/Ashgrid/UI/Icones/crowbar.png";
        const float Grip = 0.09f;   // le poing, à 9 cm du bout droit

        public static GameObject GroundPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(Ground);
        public static GameObject HandPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(Hand);

        [MenuItem("Ashgrid/Armes/Fabriquer le pied-de-biche")]
        public static void Build()
        {
            var fbx = $"{Dir}/PiedDeBiche.fbx";
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter mi) { Debug.LogWarning($"[Armes] modèle absent : {fbx}"); return; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None || !mi.bakeAxisConversion || mi.importAnimation || !mi.isReadable)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.isReadable = true;   // on lit ses sommets pour trouver le crochet
                mi.bakeAxisConversion = true;
                mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false; mi.importLights = false;
                mi.SaveAndReimport();
            }
            Tex($"{Dir}/PiedDeBiche_couleur.png", TextureImporterType.Default, true);
            Tex($"{Dir}/PiedDeBiche_normale.png", TextureImporterType.NormalMap, false);
            Tex($"{Dir}/PiedDeBiche_masque.png", TextureImporterType.Default, false);

            var m = PrefabFactory.HdrpMat("Arme_PiedDeBiche", Color.white, 0f, 0.5f);
            m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/PiedDeBiche_couleur.png"));
            m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/PiedDeBiche_normale.png"));
            m.SetFloat("_NormalScale", 1f);
            m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/PiedDeBiche_masque.png"));
            m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f);
            m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 0.9f);
            m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            DataImporter.Folder("Assets/Ashgrid/Prefabs", "Armes");

            var pts = Points(model);
            Shape(pts, out var along, out var bend);

            // en main : origine dans le poing, crochet vers l'avant (+Z), la griffe recourbée vers -Y
            // (MeleePose oriente -Y du côté où frappe la barre : c'est la griffe qui touche, comme un pic)
            var handRot = Quaternion.Inverse(Quaternion.LookRotation(along, -bend));
            var hand = new GameObject("PiedDeBiche_main");
            var hm = Instance(model, hand.transform, handRot);
            var hb = Box(pts, handRot, out var shaft);
            hm.transform.localPosition = new Vector3(-shaft.x, -shaft.y, -hb.min.z - Grip);   // le poing serre la tige, pas le centre des bornes
            PrefabUtility.SaveAsPrefabAsset(hand, Hand);
            Object.DestroyImmediate(hand);

            // au sol : couché sur le flanc, la griffe à plat (vers +X), ramassable (le détecteur d'interaction cherche un collider)
            var groundRot = Quaternion.Inverse(Quaternion.LookRotation(along, Vector3.Cross(along, bend)));
            var ground = new GameObject("PiedDeBiche_sol");
            var gm = Instance(model, ground.transform, groundRot);
            var gb = Box(pts, groundRot, out _);
            gm.transform.localPosition = new Vector3(-gb.center.x, -gb.min.y + 0.002f, -gb.center.z);
            var box = ground.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, gb.size.y / 2f + 0.03f, 0f);
            box.size = new Vector3(Mathf.Max(0.2f, gb.size.x + 0.05f), Mathf.Max(0.12f, gb.size.y + 0.06f), gb.size.z + 0.05f);
            PrefabUtility.SaveAsPrefabAsset(ground, Ground);
            Object.DestroyImmediate(ground);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Armes] pied-de-biche : {hb.size.z:0.00} m de long (axe {along}, griffe {bend}), au sol {gb.size.x:0.00} × {gb.size.y:0.00} × {gb.size.z:0.00} m, prefabs écrits");
        }

        static GameObject Instance(GameObject model, Transform parent, Quaternion rot)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            g.name = "Modele";
            g.transform.localRotation = rot;
            g.transform.localPosition = Vector3.zero;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PrefabFactory.MatDir}/Arme_PiedDeBiche.mat");
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return g;
        }

        /// <summary>Les sommets du modèle, dans le repère de sa racine.</summary>
        static List<Vector3> Points(GameObject model)
        {
            var pts = new List<Vector3>();
            var root = model.transform.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var m = root * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            return pts;
        }

        /// <summary>
        /// L'axe de la barre (du bout droit vers le crochet) et le sens où le crochet se recourbe : on compare le centre de chaque bout
        /// (12 % de la longueur) à celui du milieu de la tige ; le bout qui s'en écarte le plus est le crochet.
        /// </summary>
        static void Shape(List<Vector3> pts, out Vector3 along, out Vector3 bend)
        {
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(p);
            int ax = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
            float lo = b.min[ax], len = b.size[ax];
            Vector3 cLo = default, cHi = default, cMid = default; int nLo = 0, nHi = 0, nMid = 0;
            foreach (var p in pts)
            {
                float u = (p[ax] - lo) / len;
                if (u < 0.12f) { cLo += p; nLo++; }
                else if (u > 0.88f) { cHi += p; nHi++; }
                else if (u > 0.4f && u < 0.6f) { cMid += p; nMid++; }
            }
            cLo /= Mathf.Max(1, nLo); cHi /= Mathf.Max(1, nHi); cMid /= Mathf.Max(1, nMid);
            Vector3 offLo = cLo - cMid, offHi = cHi - cMid;
            offLo[ax] = 0f; offHi[ax] = 0f;
            bool hookHi = offHi.sqrMagnitude >= offLo.sqrMagnitude;
            along = Vector3.zero; along[ax] = hookHi ? 1f : -1f;
            var off = hookHi ? offHi : offLo;
            bend = off.sqrMagnitude > 1e-6f ? off.normalized : Vector3.Cross(along, Vector3.up).normalized;
        }

        /// <summary>Bornes des sommets tournés ; <paramref name="shaft"/> = centre de la tige (milieu de la longueur).</summary>
        static Bounds Box(List<Vector3> pts, Quaternion rot, out Vector3 shaft)
        {
            var b = new Bounds(rot * pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(rot * p);
            shaft = Vector3.zero; int n = 0;
            foreach (var p in pts)
            {
                var q = rot * p;
                float u = (q.z - b.min.z) / Mathf.Max(1e-4f, b.size.z);
                if (u > 0.3f && u < 0.6f) { shaft += q; n++; }
            }
            shaft /= Mathf.Max(1, n);
            return b;
        }

        static void Tex(string path, TextureImporterType type, bool srgb)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning($"[Armes] texture absente : {path}"); return; }
            if (ti.textureType == type && ti.sRGBTexture == srgb && ti.mipmapEnabled) return;
            ti.textureType = type; ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>
        /// Icône d'inventaire (256 px, fond transparent, en biais comme les autres) : deux rendus, sur fond noir et sur fond blanc ;
        /// la différence donne la transparence. À lancer sans -nographics.
        /// </summary>
        public static void IconBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = PackPreview.MakeCamera(Color.black, 0f);
                cam.orthographic = true; cam.orthographicSize = 0.255f;
                cam.transform.position = new Vector3(0f, 0f, -2f);
                cam.transform.rotation = Quaternion.identity;
                PackPreview.Sun("Cle", new Vector3(35f, -30f, 0f), 3f);
                PackPreview.Sun("Contre", new Vector3(-20f, 150f, 0f), 1.2f);
                var bar = (GameObject)PrefabUtility.InstantiatePrefab(HandPrefab());
                // dans le plan de l'image, en diagonale : crochet en haut à droite, griffe recourbée vers le haut à gauche
                // (le prefab en main a la barre sur +Z et la griffe vers -Y)
                bar.transform.rotation = Quaternion.LookRotation(new Vector3(1f, 1f, 0f).normalized, new Vector3(1f, -1f, 0f).normalized);
                var rb = bar.GetComponentInChildren<Renderer>().bounds;
                bar.transform.position -= rb.center;
                var hd = cam.GetComponent<HDAdditionalCameraData>();
                Texture2D Shot(Color bg)
                {
                    hd.backgroundColorHDR = bg;
                    for (int i = 0; i < 3; i++) cam.Render();
                    return PackPreview.Grab(cam, 512, 512);
                }
                var black = Shot(Color.black);
                var white = Shot(Color.white);
                var outTex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
                var pb = black.GetPixels(); var pw = white.GetPixels(); var po = new Color[pb.Length];
                // le fond blanc sort grisé (exposition, tonemapping) : on rapporte l'écart à celui du fond
                float D(int i) => ((pw[i].r - pb[i].r) + (pw[i].g - pb[i].g) + (pw[i].b - pb[i].b)) / 3f;
                float bgDiff = 0.001f;
                for (int i = 0; i < pb.Length; i++) bgDiff = Mathf.Max(bgDiff, D(i));
                for (int i = 0; i < pb.Length; i++)
                {
                    float a = 1f - Mathf.Clamp01(D(i) / bgDiff);
                    a = Mathf.Clamp01((a - 0.08f) / 0.92f);
                    po[i] = a > 0.001f ? new Color(pb[i].r / a, pb[i].g / a, pb[i].b / a, a) : new Color(0, 0, 0, 0);
                }
                outTex.SetPixels(po); outTex.Apply();
                // 256 px, comme les autres icônes
                var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(outTex, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var small = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); small.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(IconPath, small.EncodeToPNG());
                AssetDatabase.ImportAsset(IconPath);
                Debug.Log("[Armes] icône du pied-de-biche écrite");
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
