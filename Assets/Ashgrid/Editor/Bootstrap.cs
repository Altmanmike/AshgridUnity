// Mise en place du projet, lancée en ligne de commande :
// Unity.exe -batchmode -projectPath AshgridUnity -executeMethod Ashgrid.EditorTools.Bootstrap.AddPackages
// Unity.exe -batchmode -projectPath AshgridUnity -executeMethod Ashgrid.EditorTools.Bootstrap.AddHdrp
// Unity.exe -batchmode -projectPath AshgridUnity -executeMethod Ashgrid.EditorTools.Bootstrap.SetupHdrp
// Le Package Manager choisit lui-même les versions compatibles avec l'éditeur.
using System;
using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ashgrid.EditorTools
{
    public static class Bootstrap
    {
        static readonly string[] Packages =
        {
            "com.unity.inputsystem",     // clavier, souris, manette
            "com.unity.ai.navigation",   // NavMesh des monstres
            "com.unity.cinemachine",     // caméra par-dessus l'épaule
            "com.unity.ugui",            // interface (TextMeshPro inclus)
        };

        public static void AddPackages() => Add(Packages);

        /// <summary>HDRP : le pack « HE - Abandoned Hospital v.2 » est fait pour lui.</summary>
        public static void AddHdrp() => Add(new[] { "com.unity.render-pipelines.high-definition" });

        static void Add(string[] packages)
        {
            var req = Client.AddAndRemove(packages, null);
            while (!req.IsCompleted) Thread.Sleep(200);
            if (req.Status == StatusCode.Success)
                foreach (var p in req.Result) Debug.Log($"[Bootstrap] paquet {p.name} {p.version}");
            else
                Debug.LogError($"[Bootstrap] échec : {req.Error?.message}");
            EditorApplication.Exit(req.Status == StatusCode.Success ? 0 : 1);
        }

        const string HdrpAssetPath = "Assets/Ashgrid/Settings/HDRP_Ashgrid.asset";

        /// <summary>Crée l'asset HDRP du jeu et le branche partout (sans dépendre du code HDRP à la compilation).</summary>
        public static void SetupHdrp()
        {
            try
            {
                var type = Type.GetType("UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset, Unity.RenderPipelines.HighDefinition.Runtime");
                if (type == null) throw new Exception("HDRP n'est pas installé (lancer AddHdrp d'abord).");
                DataImporter.Folder("Assets/Ashgrid", "Settings");
                var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(HdrpAssetPath);
                if (!asset)
                {
                    asset = (RenderPipelineAsset)ScriptableObject.CreateInstance(type);
                    AssetDatabase.CreateAsset(asset, HdrpAssetPath);
                }
                GraphicsSettings.defaultRenderPipeline = asset;
                int keep = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = null;   // tous les niveaux suivent l'asset par défaut
                }
                QualitySettings.SetQualityLevel(keep, false);
                PlayerSettings.colorSpace = ColorSpace.Linear;
                AssetDatabase.SaveAssets();
                Debug.Log($"[Bootstrap] HDRP branché : {HdrpAssetPath} ({QualitySettings.names.Length} niveaux de qualité), espace couleur {PlayerSettings.colorSpace}");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
