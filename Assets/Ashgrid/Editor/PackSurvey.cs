using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Outils pour le pack « HE - Abandoned Hospital v.2 » : mise à jour des matériaux HDRP
    /// et relevé des prefabs (taille, collisions, lumières) pour la fabrique de prefabs.
    /// Le pack lui-même n'est jamais modifié à la main.
    /// </summary>
    public static class PackSurvey
    {
        public const string PackRoot = "Assets/HE_HDRP_AbandonedHospital";

        public static void UpgradeMaterialsBatch()
        {
            EditorApplication.ExecuteMenuItem("Edit/Rendering/Materials/Upgrade HDRP Materials to Latest Version");
            AssetDatabase.SaveAssets();
            Debug.Log("[Pack] matériaux HDRP mis à jour");
            EditorApplication.Exit(0);
        }

        [MenuItem("Ashgrid/Pack hôpital/Relever les prefabs")]
        public static void SurveyMenu() => Survey();

        public static void SurveyBatch() { Survey(); EditorApplication.Exit(0); }

        public static void Survey()
        {
            var sb = new StringBuilder();
            sb.AppendLine("dossier\tprefab\ttaille_x\ttaille_y\ttaille_z\tcentre_x\tcentre_y\tcentre_z\tmin_y\tcollisions\tlumieres\tanimator\tsous_objets");
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PackRoot }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var rs = go.GetComponentsInChildren<Renderer>(true);
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var dir = Path.GetFileName(Path.GetDirectoryName(path));
                sb.AppendLine(string.Join("\t", dir, go.name,
                    F(b.size.x), F(b.size.y), F(b.size.z), F(b.center.x), F(b.center.y), F(b.center.z), F(b.min.y),
                    go.GetComponentsInChildren<Collider>(true).Length, go.GetComponentsInChildren<Light>(true).Length,
                    go.GetComponentsInChildren<Animator>(true).Length, go.GetComponentsInChildren<Transform>(true).Length - 1));
            }
            Directory.CreateDirectory("Logs/Ashgrid");
            File.WriteAllText("Logs/Ashgrid/releve_pack.tsv", sb.ToString());
            Debug.Log("[Pack] relevé écrit dans Logs/Ashgrid/releve_pack.tsv");
        }


        public static void HierarchyBatch()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PackRoot }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go.transform.childCount == 0 && go.GetComponentsInChildren<Light>(true).Length == 0) continue;
                sb.AppendLine("== " + go.name);
                Dump(go.transform, 1, sb);
            }
            Directory.CreateDirectory("Logs/Ashgrid");
            File.WriteAllText("Logs/Ashgrid/hierarchie_pack.txt", sb.ToString());
            EditorApplication.Exit(0);
        }

        static void Dump(Transform t, int depth, StringBuilder sb)
        {
            var comps = string.Join(", ", t.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c =>
            {
                var n = c.GetType().Name;
                if (c is Light l) n += $"({l.type}, {l.intensity:0.##} {l.lightUnit}, portée {l.range:0.#}, {l.color})";
                if (c is MeshRenderer mr) n += "[" + string.Join("|", mr.sharedMaterials.Select(m => m ? m.name : "ABSENT")) + "]";
                if (c is MeshFilter mf && mf.sharedMesh) n += $"<{mf.sharedMesh.name}>";
                return n;
            }));
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name}  pos {F(t.localPosition.x)},{F(t.localPosition.y)},{F(t.localPosition.z)}  rot {t.localEulerAngles}  éch {t.localScale}  : {comps}");
            foreach (Transform c in t) Dump(c, depth + 1, sb);
        }


        /// <summary>Relève chaque prefab posé dans la scène d'exemple : source, position, rotation, échelle.</summary>
        public static void ExampleLayoutBatch()
        {
            var path = AssetDatabase.FindAssets("t:Scene", new[] { PackRoot }).Select(AssetDatabase.GUIDToAssetPath).First();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);
            var sb = new StringBuilder("prefab\tparent\tx\ty\tz\trx\try\trz\tsx\tsy\tsz\n");
            foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Select(t => t.gameObject))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
                var t = go.transform;
                var p = t.position; var r = t.eulerAngles; var s = t.lossyScale;
                sb.AppendLine(string.Join("\t", src ? src.name : "?", t.parent ? t.parent.name : "", F(p.x), F(p.y), F(p.z), F(r.x), F(r.y), F(r.z), F(s.x), F(s.y), F(s.z)));
            }
            var lights = new StringBuilder("nom\ttype\tx\ty\tz\tintensite\tunite\tportee\tcouleur\tmode\tombres\n");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                var p = l.transform.position;
                lights.AppendLine(string.Join("\t", l.name, l.type, F(p.x), F(p.y), F(p.z), F(l.intensity), l.lightUnit, F(l.range), ColorUtility.ToHtmlStringRGB(l.color), l.lightmapBakeType, l.shadows));
            }
            Directory.CreateDirectory("Logs/Ashgrid");
            File.WriteAllText("Logs/Ashgrid/exemple_disposition.tsv", sb.ToString());
            File.WriteAllText("Logs/Ashgrid/exemple_lumieres.tsv", lights.ToString());
            var vol = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>();
            if (vol && vol.sharedProfile)
                foreach (var c in vol.sharedProfile.components)
                    Debug.Log($"[Pack] volume : {c.GetType().Name} actif={c.active}");
            Debug.Log($"[Pack] éclairage : ambiant {RenderSettings.ambientMode}, brouillard {RenderSettings.fog}, lightmaps {LightmapSettings.lightmaps.Length}");
            EditorApplication.Exit(0);
        }

        static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }
}
