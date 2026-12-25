using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>Chaque porte battante, poussée depuis chacun de ses deux côtés : le battant part devant le héros, et rien ne le gêne.</summary>
    public static class DoorCheck
    {
        /// <summary>Une porte de chaque modèle, ouverte dans les deux sens, photographiée des deux côtés (porte_*.png).</summary>
        public static void PhotoBatch()
        {
            try
            {
                UnityEditor.ShaderUtil.allowAsyncCompilation = false;
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Ashgrid/Scenes/Sanatorium.unity");
                foreach (var f in Object.FindObjectsByType<Door>().Where(d => d.motion == Door.Motion.Swing && d.transform.position.y > -1f && d.transform.position.y < 1f).GroupBy(d => d.name.Split(' ')[0]))
                {
                    var d = f.First(); var rest = d.leaf.localRotation; var restB = d.leafB ? d.leafB.localRotation : default;
                    var lamp = new GameObject("Appoint").AddComponent<Light>(); lamp.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                    lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Candela; lamp.intensity = 30f; lamp.range = 7f; lamp.shadows = LightShadows.None;
                    foreach (float way in new[] { 1f, -1f })
                    {
                        d.leaf.localRotation = rest * Quaternion.Euler(0f, d.amount * way, 0f);
                        if (d.leafB) d.leafB.localRotation = restB * Quaternion.Euler(0f, -d.amount * way, 0f);
                        Physics.SyncTransforms();
                        foreach (var a in d.leaf.GetComponentsInChildren<Collider>())
                            foreach (var c in Physics.OverlapBox(a.bounds.center, a.bounds.extents))
                                if (!c.transform.IsChildOf(d.transform) && Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, c, c.transform.position, c.transform.rotation, out _, out float deep))
                                    Debug.Log($"[Aperçu] {d.name} sens {way} : {a.name} entre de {deep:0.000} m dans {c.name}");
                        foreach (float side in new[] { 1f, -1f })
                        {
                            var cam = new GameObject("Photo").AddComponent<Camera>(); cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
                            cam.enabled = false; cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f;
                            cam.transform.position = d.FocusPosition + d.transform.right * (1.7f * side) + d.transform.forward * 0.5f + Vector3.up * 0.7f; cam.transform.LookAt(d.FocusPosition);
                            lamp.transform.position = cam.transform.position + Vector3.up * 0.4f;
                            System.IO.File.WriteAllBytes($"Logs/Ashgrid/sana_porte_{f.Key}_{(way > 0 ? "a" : "b")}{(side > 0 ? 1 : 2)}.png", PackPreview.Grab(cam, 640, 360).EncodeToPNG());
                            Object.DestroyImmediate(cam.gameObject);
                        }
                    }
                    d.leaf.localRotation = rest; if (d.leafB) d.leafB.localRotation = restB;
                    Object.DestroyImmediate(lamp.gameObject);
                }
                UnityEditor.EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); UnityEditor.EditorApplication.Exit(1); }
        }

        public static List<string> Problems(out int tested)
        {
            var bad = new List<string>(); tested = 0;
            Physics.SyncTransforms();
            foreach (var d in Object.FindObjectsByType<Door>().Where(d => d.motion == Door.Motion.Swing && !d.IsOpen && d.leaf))
            {
                tested++;
                var leaves = new[] { d.leaf, d.leafB }.Where(l => l).ToArray();
                Vector3 Middle(Transform l) { var rs = l.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b.center; }
                var through = d.transform.right;   // la porte est dans le plan (haut, avant) de son ensemble
                foreach (float side in new[] { 1f, -1f })
                {
                    var from = d.FocusPosition + through * side;
                    float way = d.SideFrom(from);
                    for (int i = 0; i < leaves.Length; i++)
                    {
                        var l = leaves[i]; var rest = l.localRotation; var shut = Middle(l);
                        var hits = new HashSet<string>();
                        foreach (float a in new[] { 0.35f, 0.65f, 1f })
                        {
                            l.localRotation = rest * Quaternion.Euler(0f, d.amount * a * way * (i == 0 ? 1f : -1f), 0f);
                            if (a == 1f && Vector3.Dot(Middle(l) - shut, through * -side) < 0.15f) bad.Add($"{d.name} s'ouvre vers le héros");
                            foreach (var mf in l.GetComponentsInChildren<MeshFilter>())
                            {
                                var b = mf.sharedMesh.bounds; var t = mf.transform; var s = t.lossyScale;
                                var half = Vector3.Scale(b.extents, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))) * 0.88f;
                                // le bord côté gonds touche toujours son propre montant : on ne regarde que le reste du battant
                                var mid = t.TransformPoint(b.center); var span = mid - l.position; span.y = 0f;
                                if (half.x > half.z) half.x *= 0.72f; else half.z *= 0.72f;
                                mid += span * 0.2f;
                                foreach (var c in Physics.OverlapBox(mid, half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
                                    if (!c.transform.IsChildOf(d.transform) && !c.GetComponentInParent<EnemyBrain>() && !c.GetComponentInParent<Player>()) hits.Add(c.transform.name);
                            }
                        }
                        l.localRotation = rest;
                        if (hits.Count > 0) bad.Add($"{d.name} {d.FocusPosition:0.0}, poussée depuis {from:0.0} : gênée par {string.Join(", ", hits)}");
                    }
                }
            }
            Physics.SyncTransforms();
            return bad;
        }
    }
}
