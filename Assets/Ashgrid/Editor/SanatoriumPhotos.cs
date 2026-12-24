using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid.EditorTools
{
    /// <summary>
    /// Photos du sanatorium (Logs/Ashgrid/sana_*.png), pour comparer avec les vraies photos.
    /// VUES=hall,couloir choisit les vues ; APPOINT=1 ajoute une lampe pour juger le mobilier et non l'ambiance.
    /// </summary>
    public static class SanatoriumPhotos
    {
        const float B = -ClinicBuilder.SanaGap, U = ClinicBuilder.SanaGap;
        static Vector3 V(float x, float y, float z) => new(x, y, z);
        static Vector3 W(float x, float y, float z) => ClinicBuilder.FromWing(x, z) + Vector3.up * y;

        static readonly (string name, Vector3 from, Vector3 to)[] Views =
        {
            ("hall", V(50.6f, 1.7f, 14.3f), V(58f, 1.2f, 2f)), ("hall_feu", V(53f, 1.6f, 6.6f), V(59f, 1f, 3f)), ("reception", V(57f, 1.7f, 7f), V(51f, 1.1f, 13f)),
            ("vestibule", V(41f, 1.7f, 9f), V(49f, 1.3f, 7f)), ("escalier", V(45.6f, 1.7f, 6f), V(46.5f, 1.4f, 13f)), ("escalier_haut", V(46.8f, U + 1.7f, 7f), V(46f, U + 0.6f, 13f)), ("escalier_bas", V(45.6f, B + 1.7f, 8f), V(46.5f, B + 1.6f, 13f)),
            ("couloir", V(39f, 1.65f, 8.7f), V(20f, 1.5f, 8.7f)), ("couloir_b", V(1f, 1.65f, 8.7f), V(20f, 1.5f, 8.7f)),
            ("chambre2", V(34.4f, 1.8f, 5.2f), V(30.6f, 0.9f, 2.8f)), ("chambre3", V(25.6f, 1.8f, 6.9f), V(29f, 0.8f, 2.8f)), ("salon", V(39.3f, 1.8f, 7f), V(36f, 0.7f, 3f)),
            ("nuit", V(8f, 1.8f, 10.6f), V(12f, 0.8f, 14.5f)), ("office", V(4.5f, 1.8f, 10.6f), V(1f, 0.9f, 14.5f)),
            ("adjoint", V(60.5f, 1.8f, 10.6f), V(64f, 0.8f, 14.5f)), ("labo", V(65.5f, 1.8f, 10.6f), V(69f, 0.8f, 14.5f)), ("chef", V(63f, 1.8f, 7f), V(68f, 0.8f, 2f)), ("noire", V(61f, 1.8f, 7f), V(61.2f, 0.8f, 1f)), ("pharmacie", V(65.6f, 1.8f, 9.6f), V(69f, 0.9f, 7.8f)),
            ("cuisine", V(50.6f, 1.8f, 22.9f), V(57f, 0.8f, 29f)), ("econome", V(50.6f, 1.8f, 21.8f), V(57f, 0.8f, 18f)), ("personnel", V(50.6f, 1.8f, 30.6f), V(57f, 0.8f, 34f)), ("four", V(59f, 1.8f, 35.6f), V(51f, 0.9f, 38.5f)), ("buanderie", V(60.6f, 1.8f, 30.6f), V(64.6f, 0.7f, 37f)),
            ("grande_salle", V(50.7f, U + 1.7f, 0.8f), V(58f, U + 1.1f, 13f)), ("refectoire", V(51f, U + 1.8f, 15.6f), V(56f, U + 0.8f, 28f)), ("palier", V(41f, U + 1.7f, 9f), V(48f, U + 1.2f, 7f)),
            ("tunnel", V(38f, B + 1.65f, 8.7f), V(15f, B + 1.5f, 8.7f)), ("arrivee", V(12f, B + 1.8f, 9.8f), V(5f, B + 1.2f, 6f)), ("hall_bas", V(50.6f, B + 1.8f, 8f), V(58f, B + 1f, 14f)), ("etuves", V(54f, B + 1.8f, 7f), V(51f, B + 0.8f, 0.6f)), ("sechoir", V(55.6f, B + 1.8f, 0.6f), V(59f, B + 1f, 7f)),
            ("bains_f", V(60.6f, B + 1.8f, 10.6f), V(68f, B + 0.6f, 14f)), ("bains_h", V(60.6f, B + 1.8f, 7f), V(68f, B + 0.6f, 1f)), ("douches", V(60.6f, B + 1.8f, 8f), V(68f, B + 1f, 9.8f)), ("autopsie", V(59f, B + 1.8f, 15.8f), V(51.5f, B + 0.9f, 21f)),
            ("tuyaux", V(61.2f, B + 1.7f, 18f), V(61.2f, B + 1.4f, 36f)), ("chaufferie", V(61f, B + 1.8f, 40.8f), V(67f, B + 2.4f, 50f)), ("chaufferie_b", V(69f, B + 1.8f, 51.5f), V(62f, B + 1.6f, 42f)),
            ("coude", V(6f, 1.7f, 8.8f), W(48f, 1.4f, 8.8f)), ("aile", W(50f, 1.65f, 8.7f), W(27f, 1.4f, 8.7f)), ("chambre12", W(39.3f, 1.8f, 7f), W(36f, 0.7f, 3f)), ("chambre13", W(34.4f, 1.8f, 7f), W(31f, 0.7f, 3f)), ("reserve", W(33f, 1.8f, 10.6f), W(37f, 0.8f, 14.5f)),
            ("vannes", V(60.4f, B + 1.7f, 32f), V(62.3f, B + 1.3f, 36f)), ("etuve2", V(51f, B + 1.7f, 6.6f), V(54f, B + 1f, 3.4f)), ("malades", W(6f, 1.7f, 5.8f), W(11f, 0.4f, 7.8f)), ("fenetre", V(57f, U + 1.7f, 4f), V(56.2f, U + 1.5f, 0f)), ("cordon", V(27.2f, 1.7f, 5.6f), V(29f, 1.1f, 2.6f)), ("galerie", W(21.8f, 1.65f, 6f), W(4f, 1f, 8.5f)), ("galerie_dehors", W(12f, 1.65f, 9f), W(8f, 1.2f, 0f)),
        };

        public static void BuildBatch() => Run(true);
        public static void Batch() => Run(false);

        /// <summary>Temps d'une image en 1920 × 1080, sanatorium et clinique : pour comparer, pas pour promettre un nombre d'images par seconde.</summary>
        public static void TimeBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                float passes = 0f;
                void Time(string scene, params (string name, Vector3 from, Vector3 to)[] views)
                {
                    EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                    foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                    var cull = Object.FindAnyObjectByType<FloorCulling>();
                    var rt = new RenderTexture(1920, 1080, 24); var one = new Texture2D(1, 1);
                    foreach (var (name, from, to) in views)
                    {
                        for (int i = 0; i < cull.floors.Length; i++) cull.floors[i].SetActive(Mathf.Abs(from.y - 1.6f - cull.heights[i]) < cull.margin);
                        var gate = Object.FindAnyObjectByType<RoomLights>(); if (gate) gate.Apply(from + Vector3.down * 0.6f, passes += 10f);
                        var cam = new GameObject("Mesure").AddComponent<Camera>(); cam.gameObject.AddComponent<HDAdditionalCameraData>();
                        cam.enabled = false; cam.fieldOfView = 65f; cam.nearClipPlane = 0.05f; cam.targetTexture = rt; cam.transform.position = from; cam.transform.LookAt(to);
                        void Sync() { RenderTexture.active = rt; one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); one.Apply(); RenderTexture.active = null; }
                        for (int i = 0; i < 8; i++) cam.Render(); Sync();
                        var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 30; i++) cam.Render(); Sync();
                        double Again() { for (int i = 0; i < 6; i++) cam.Render(); Sync(); w.Restart(); for (int i = 0; i < 30; i++) cam.Render(); Sync(); return w.Elapsed.TotalMilliseconds / 30; }
                        double full = w.Elapsed.TotalMilliseconds / 30;
                        var lights = Object.FindObjectsByType<Light>().Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
                        var kinds = lights.Select(l => l.shadows).ToArray();
                        int near = lights.Count(l => l.shadows != LightShadows.None && Vector3.Distance(l.transform.position, from) < 13f);
                        foreach (var l in lights) if (l.type != LightType.Directional) l.shadows = LightShadows.None;
                        double noLamp = Again();
                        foreach (var l in lights) l.shadows = LightShadows.None;
                        double noShadow = Again();
                        foreach (var l in lights) l.enabled = false;
                        double dark = Again();
                        for (int i = 0; i < lights.Length; i++) { lights[i].enabled = true; lights[i].shadows = kinds[i]; }
                        int seen = Object.FindObjectsByType<Renderer>().Count(r => r.enabled);
                        Debug.Log($"[Aperçu] {Path.GetFileNameWithoutExtension(scene)} {name} : {full:0.0} ms ; sans ombres de lampes {noLamp:0.0} ; sans aucune ombre {noShadow:0.0} ; sans lumière {dark:0.0} ; {lights.Length} lumières, {near} à ombres proches, {seen} objets");
                        Object.DestroyImmediate(cam.gameObject);
                    }
                }
                Time(ClinicBuilder.ScenePath, ("hall", V(16.25f, 1.65f, 3.2f), V(16.25f, 1.8f, 8f)), ("couloir", V(29f, 1.65f, 11.2f), V(5f, 1.5f, 11.2f)));
                Time(ClinicBuilder.SanaPath, Views.Where(v => v.name is "hall" or "couloir" or "aile" or "grande_salle" or "refectoire" or "galerie" or "chaufferie" or "autopsie").ToArray());
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Run(bool build)
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory("Logs/Ashgrid");
                if (System.Environment.GetEnvironmentVariable("FABRIQUE") == "1") SanatoriumFactory.Build();
                if (build) ClinicBuilder.BuildSana(); else EditorSceneManager.OpenScene(ClinicBuilder.SanaPath, OpenSceneMode.Single);
                foreach (var c in Object.FindObjectsByType<Camera>()) c.enabled = false;
                var wanted = (System.Environment.GetEnvironmentVariable("VUES") ?? "").Split(',').Where(v => v.Length > 0).ToArray();
                Light lamp = null;
                if (System.Environment.GetEnvironmentVariable("APPOINT") == "1")
                {
                    lamp = new GameObject("Appoint").AddComponent<Light>();
                    lamp.type = LightType.Point; lamp.range = 16f; lamp.intensity = 120f; lamp.gameObject.AddComponent<HDAdditionalLightData>();
                }
                var cull = Object.FindAnyObjectByType<FloorCulling>();
                foreach (var (name, from, to) in Views)
                {
                    if (wanted.Length > 0 && !wanted.Contains(name)) continue;
                    for (int i = 0; i < cull.floors.Length; i++) cull.floors[i].SetActive(Mathf.Abs(from.y - 1.6f - cull.heights[i]) < cull.margin);   // comme en jeu
                    if (lamp) lamp.transform.position = Vector3.Lerp(from, to, 0.45f) + Vector3.up * 0.9f;
                    var cam = new GameObject("Photo").AddComponent<Camera>();
                    cam.gameObject.AddComponent<HDAdditionalCameraData>();
                    cam.fieldOfView = 65f; cam.nearClipPlane = 0.05f; cam.enabled = false;
                    cam.transform.position = from; cam.transform.LookAt(to);
                    File.WriteAllBytes($"Logs/Ashgrid/sana_{name}.png", PackPreview.Grab(cam, 960, 540).EncodeToPNG());
                    Object.DestroyImmediate(cam.gameObject);
                }
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
