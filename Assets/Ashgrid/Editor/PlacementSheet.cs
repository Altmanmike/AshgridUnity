using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Planches d'orientation : chaque meuble du jeu vu depuis −Z, depuis +Z, depuis +X et de dessus (+Z en haut).
    /// Elles disent où est la face d'un modèle avant de le poser. Images : Logs/Ashgrid/faces_N.png.
    /// </summary>
    public static class PlacementSheet
    {
        public static readonly string[] Models =
        {
            "bed_A", "bed_B", "bed_C", "bench", "chair_A", "cupboard_A", "cupboard_B", "desk_A", "desk_B", "desk_C",
            "heater_A", "locker_A", "morgue_bath", "morgue_bed", "morgue_doors", "morgue_sink", "ms_1", "ms_2",
            "operating_bed_A", "operating_bed_B", "operating_lamp_A_R", "shower", "shower_curtain", "shower_curtain_B", "sink", "stool",
            "toilet_A", "toilet_flushBox", "toiletBoxWall", "toiletBox_door", "medicine_shelf", "pictureFrame_A",
            "wall_morgue", "wall_elevator", "elevator_A", "elevator_jamb", "liftShaft_A", "stairsHall", "wall_tiny_A", "wallA_transition",
        };

        public static void Batch()
        {
            try { Render(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Render()
        {
            const int cell = 220, rows = 10;
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = PackPreview.MakeCamera(new Color(0.18f, 0.19f, 0.2f), 0f);
            foreach (var (e, i) in new[] { (new Vector3(45, -35, 0), 3f), (new Vector3(40, 145, 0), 3f), (new Vector3(90, 0, 0), 1.5f) })
            {
                var l = new GameObject("Soleil").AddComponent<Light>();
                l.type = LightType.Directional; l.intensity = i; l.transform.rotation = Quaternion.Euler(e);
                l.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            }
            cam.orthographic = true; cam.nearClipPlane = 0.01f; cam.farClipPlane = 60f;
            var views = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.down };   // directions du regard
            for (int s = 0; s * rows < Models.Length; s++)
            {
                var sheet = new Texture2D(cell * views.Length, cell * rows, TextureFormat.RGB24, false);
                for (int r = 0; r < rows && s * rows + r < Models.Length; r++)
                {
                    var src = HospitalBuilder.P(Models[s * rows + r]);
                    if (!src) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
                    var rs = go.GetComponentsInChildren<Renderer>();
                    var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    cam.orthographicSize = Mathf.Max(b.size.x, b.size.y, b.size.z) * 0.55f;
                    for (int v = 0; v < views.Length; v++)
                    {
                        cam.transform.rotation = Quaternion.LookRotation(views[v], views[v] == Vector3.down ? Vector3.forward : Vector3.up);
                        cam.transform.position = b.center - views[v] * 20f;
                        var t = PackPreview.Grab(cam, cell, cell);
                        sheet.SetPixels(v * cell, (rows - 1 - r) * cell, cell, cell, t.GetPixels());
                        Object.DestroyImmediate(t);
                    }
                    Object.DestroyImmediate(go);
                }
                sheet.Apply();
                File.WriteAllBytes($"Logs/Ashgrid/faces_{s}.png", sheet.EncodeToPNG());
            }
        }
    }
}
