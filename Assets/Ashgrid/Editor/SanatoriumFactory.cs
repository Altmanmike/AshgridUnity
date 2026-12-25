using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Le décor propre au sanatorium (niveau 3) : meubles et matières de Poly Haven (CC0), rangés dans Decor/Sanatorium.
    /// - chaque « s_nom.fbx » devient un prefab du même nom, dos vers +Z, posé au sol ;
    /// - les matières « Mur_… » habillent les murs et les sols du pack, projetées en mètres (sans toucher au pack).
    /// </summary>
    public static class SanatoriumFactory
    {
        const string Dir = "Assets/Ashgrid/Decor/Sanatorium", Tex = Dir + "/Textures", Out = PrefabFactory.Out + "/Sanatorium";

        /// <summary>Taille corrigée des modèles dont l'échelle est fausse à la source.</summary>
        static readonly Dictionary<string, float> Scale = new() { { "s_steel_frame_shelves_01", 0.1f }, { "s_WoodenChair_01", 0.9f }, { "s_wooden_stool_02", 2.4f } };
        /// <summary>Petits objets et cadres : on ne s'y cogne pas.</summary>
        static readonly HashSet<string> Soft = new()
        {
            "s_brass_candleholders", "s_brass_pot_01", "s_chemistry_set", "s_fancy_picture_frame_01", "s_industrial_wall_lamp", "s_mantel_clock_01", "s_pot_enamel_01",
            "s_potted_plant_04", "s_vintage_oil_lamp", "s_vintage_telephone_wall_clock", "s_wall_clock", "s_wicker_basket_01", "s_hanging_industrial_lamp", "s_vintage_radio_transceiver",
            "s_etuve_porte", "s_cordon", "s_levier", "s_fenetre_battant", "s_coiffe", "s_draps", "s_negatoscope", "s_cloche", "s_sapin", "s_conduite",
            "s_serviettes", "s_pateres", "s_caillebotis", "s_linge", "s_ornate_mirror_01", "s_jug_01", "s_wooden_bowl_01", "s_ceramic_vase_01", "s_chess_set", "s_tea_set_01", "s_brass_pan_01",
            "s_brass_pot_02", "s_wooden_cutting_board", "s_book_encyclopedia_set_01", "s_vintage_microscope", "s_marble_bust_01", "s_wooden_broom", "s_rusted_spade_01", "s_vintage_crutches_01",
        };

        public static void EnsureBuilt() { if (!AssetDatabase.LoadAssetAtPath<GameObject>($"{Out}/s_paravent.prefab")) Build(); }

        public static void Batch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Texture2D T(string file, TextureImporterType type, bool srgb)
        {
            string path = $"{Tex}/{file}";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            if (ti.textureType != type || ti.sRGBTexture != srgb || ti.maxTextureSize != 1024)
            {
                ti.textureType = type; ti.sRGBTexture = srgb; ti.maxTextureSize = 1024; ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Fill(Material m, string color, string rest)
        {
            var mask = T(rest + "_m.png", TextureImporterType.Default, false);
            m.SetTexture("_BaseColorMap", T(color + "_c.jpg", TextureImporterType.Default, true));
            m.SetTexture("_NormalMap", T(rest + "_n.jpg", TextureImporterType.NormalMap, false));
            m.SetTexture("_MaskMap", mask);
            m.SetFloat("_NormalScale", 1f);
            m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f);
            m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 0.6f);
            m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
        }

        /// <summary>Une matière de mur ou de sol, projetée dans le monde : un motif tous les « meters » mètres.</summary>
        public static Material Surface(string name, string color, string rest, float meters, Color tint)
        {
            var m = PrefabFactory.HdrpMat("Sana_" + name, tint, 0f, 0.3f);
            Fill(m, "Mur_" + color, "Mur_" + rest);
            m.SetFloat("_UVBase", 5f);                       // projection sur trois axes
            m.SetFloat("_TexWorldScale", 1f / meters);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Peinture lumineuse (additive), pour ce qu'on ne voit que dans le noir.</summary>
        public static Material Glowing(string texture)
        {
            string path = $"Assets/Ashgrid/Materials/Lueur_{texture}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("HDRP/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_UnlitColorMap", T(texture + "_c.jpg", TextureImporterType.Default, true));
            m.SetColor("_UnlitColor", Color.white);
            m.SetFloat("_BlendMode", 1f); m.SetFloat("_EnableFogOnTransparent", 0f); m.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.SetSurfaceType(m, true);
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Matières des machines faites maison : une couleur et l'usure d'un relevé, projetées dans le monde.</summary>
        static Material Machine(string name)
        {
            Material S(string relief, float meters, Color c, float metal, float smooth)
            {
                var m = Surface(name, relief, relief, meters, c);
                m.name = "Sana_" + name;
                if (metal > 0f) { m.SetTexture("_MaskMap", null); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); HDShaderUtils.ResetMaterialKeywords(m); }
                return m;
            }
            var none = default(Color);
            return name switch
            {
                "fonte" => S("concrete_floor_damaged_01", 0.9f, new Color(0.62f, 0.62f, 0.66f), 0.15f, 0.42f),
                "tole" => S("concrete_floor_damaged_01", 1.4f, new Color(1f, 0.96f, 0.9f), 0.2f, 0.4f),
                "rouille" => S("dirty_tiles", 2.1f, new Color(0.8f, 0.7f, 0.62f), 0.25f, 0.3f),
                "brique" => S("broken_brick_wall", 1.6f, new Color(0.7f, 0.66f, 0.62f), 0f, 0f),
                "email" => S("painted_plaster_wall", 1.1f, new Color(0.95f, 0.92f, 0.84f), 0f, 0f),
                "drap" => S("painted_plaster_wall", 1.7f, new Color(0.8f, 0.78f, 0.7f), 0f, 0f),
                "marche" => S("dark_wooden_planks", 1.3f, new Color(1f, 0.92f, 0.84f), 0f, 0f),
                "bois_fonce" => S("dark_wooden_planks", 0.9f, new Color(0.62f, 0.45f, 0.34f), 0f, 0f),
                "laiton" => PrefabFactory.HdrpMat("Sana_laiton", new Color(0.62f, 0.46f, 0.2f), 0.85f, 0.55f),
                "braise" => PrefabFactory.HdrpMat("Sana_braise", new Color(0.4f, 0.08f, 0.02f), 0f, 0.3f, new Color(60f, 14f, 1.6f)),
                "opale" => PrefabFactory.HdrpMat("Sana_opale", new Color(0.8f, 0.85f, 0.8f), 0f, 0.6f, new Color(6f, 6.4f, 5.8f)),
                "noir" => PrefabFactory.HdrpMat("Sana_noir", new Color(0.02f, 0.02f, 0.02f), 0f, 0.3f),
                "rouge" => PrefabFactory.HdrpMat("Sana_rouge", new Color(0.4f, 0.03f, 0.03f), 0f, 0.4f),
                "corde" => PrefabFactory.HdrpMat("Sana_corde", new Color(0.42f, 0.35f, 0.24f), 0f, 0.1f),
                "porcelaine" => PrefabFactory.HdrpMat("Sana_porcelaine", new Color(0.8f, 0.77f, 0.7f), 0f, 0.7f),
                "ecorce" or "sapin" => PrefabFactory.HdrpMat("Sana_sapin", new Color(0.012f, 0.016f, 0.014f), 0f, 0f),
                _ => null,
            };
        }

        [MenuItem("Ashgrid/Pack hôpital/Fabriquer le décor du sanatorium")]
        public static void Build()
        {
            DataImporter.Folder(PrefabFactory.Out, "Sanatorium");
            int n = 0;
            foreach (var file in Directory.GetFiles(Dir, "s_*.fbx"))
            {
                string path = file.Replace('\\', '/'), id = Path.GetFileNameWithoutExtension(path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.bakeAxisConversion = true; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false; mi.importLights = false;
                mi.SaveAndReimport();
                var root = new GameObject(id);
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform);
                g.name = "Modele";
                if (Scale.TryGetValue(id, out float k)) g.transform.localScale *= k;
                var rs = g.GetComponentsInChildren<MeshRenderer>();
                foreach (var r in rs) r.sharedMaterials = r.sharedMaterials.Select(m => Matter(m ? m.name : "San_vide")).ToArray();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (id.StartsWith("s_mur_"))
                {
                    // un mur percé : même repère que ceux du pack (face visible vers −x)
                    g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * g.transform.localRotation;
                    var wall = root.AddComponent<BoxCollider>(); wall.center = new Vector3(0.1f, 1.875f, 0f); wall.size = new Vector3(0.2f, 3.75f, 2.5f);
                    foreach (var r in rs) if (r.name == "vitre") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (id == "s_escalier")
                {
                    foreach (var r in rs)
                    {
                        if (r.name == "vitre") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        else if (r.name != "collision") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                        if (r.name != "collision") continue;
                        r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                        r.enabled = false;
                    }
                }
                else if (!Soft.Contains(id)) { var box = root.AddComponent<BoxCollider>(); box.center = b.center; box.size = b.size; }
                if (id == "s_hanging_industrial_lamp") { Lamp(root, g, b); id = "lampe_sana"; root.name = id; }
                else foreach (var t in root.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                PrefabUtility.SaveAsPrefabAsset(root, $"{Out}/{id}.prefab");
                Object.DestroyImmediate(root);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Fabrique] {n} meubles du sanatorium");
        }

        static Material Matter(string name)
        {
            if (name == "San_vitre") return PrefabFactory.HdrpMat(name, new Color(0.05f, 0.06f, 0.07f), 0f, 0.8f, new Color(0.16f, 0.21f, 0.3f));   // carreaux sales, la nuit derrière
            if (name == "San_bois_fenetre") return PrefabFactory.HdrpMat(name, new Color(0.42f, 0.4f, 0.34f), 0f, 0.35f);
            if (name.StartsWith("San_") && !File.Exists($"{Tex}/{name}_c.jpg") && Machine(name[4..]) is { } made)
            {
                if (name is "San_drap" or "San_sapin") { made.SetFloat("_DoubleSidedEnable", 1f); HDShaderUtils.ResetMaterialKeywords(made); }
                return made;
            }
            bool glass = name.Contains("glass") || name.Contains("Glass"), glow = name.Contains("bulb") || name.Contains("flame") || name.Contains("light");
            var tint = Color.Lerp(Color.white, new Color(0.62f, 0.58f, 0.52f), 0.45f);   // un siècle de poussière
            var m = PrefabFactory.HdrpMat(name, glass ? new Color(0.7f, 0.75f, 0.7f, 0.22f) : tint, 0f, glass ? 0.9f : 0.35f, glow ? new Color(9f, 6f, 3f) : default);
            if (!glass && File.Exists($"{Tex}/{name}_c.jpg")) Fill(m, name, name);
            HDMaterial.SetSurfaceType(m, glass);
            if (File.Exists($"{Tex}/{name}_a.txt")) { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_DoubleSidedEnable", 1f); }
            HDShaderUtils.ResetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>La suspension : accrochée par le haut, une lumière chaude dans l'abat-jour, reliée au courant.</summary>
        static void Lamp(GameObject root, GameObject model, Bounds b)
        {
            model.transform.localPosition += Vector3.down * b.size.y;
            var l = new GameObject("Ampoule").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, -b.size.y + 0.02f, 0f);
            var hd = l.gameObject.AddComponent<HDAdditionalLightData>();
            hd.fadeDistance = 45f; hd.shadowFadeDistance = 13f;   // au loin : la lumière sans son ombre, sinon le couloir coûte trop cher
            l.type = LightType.Point; l.lightUnit = UnityEngine.Rendering.LightUnit.Candela; l.intensity = 42f; l.range = 9f;
            l.color = new Color(1f, 0.76f, 0.5f); l.shadows = LightShadows.Soft;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var gl = root.AddComponent<GridLight>();
            gl.zone = "secours"; gl.lights = new[] { l };
            gl.emissive = model.GetComponentsInChildren<Renderer>();
            GameObjectUtility.SetStaticEditorFlags(root, 0);
        }
    }
}
