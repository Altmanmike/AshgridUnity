using System;
using UnityEngine;

namespace Ashgrid
{
    public enum Language { French, English, Spanish }
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>
    /// Les options du joueur : langue, difficulté, son, souris, luminosité. Gardées d'une partie à l'autre
    /// (PlayerPrefs), à part des sauvegardes. En mode batch, toujours les valeurs par défaut : un contrôle
    /// ne dépend pas des options de la machine.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "ashgrid.";

        /// <summary>Une option vient de changer.</summary>
        public static event Action Changed;

        static Language language;
        static Difficulty difficulty;
        static float volume, sensitivity, brightness;
        static bool invertY;

        public static Language Language { get => language; set { if (language == value) return; language = value; Commit("langue", (int)value); } }
        public static Difficulty Difficulty { get => difficulty; set { if (difficulty == value) return; difficulty = value; Commit("difficulte", (int)value); } }
        /// <summary>Volume général, de 0 à 1.</summary>
        public static float Volume { get => volume; set { volume = Mathf.Clamp01(value); AudioListener.volume = volume; Commit("volume", volume); } }
        /// <summary>Multiplie la vitesse de la souris et du stick, de 0,2 à 3.</summary>
        public static float Sensitivity { get => sensitivity; set { sensitivity = Mathf.Clamp(value, 0.2f, 3f); Commit("souris", sensitivity); } }
        /// <summary>Correction d'exposition, de -1 à 2,5.</summary>
        public static float Brightness { get => brightness; set { brightness = Mathf.Clamp(value, MinBrightness, MaxBrightness); Commit("luminosite", brightness); } }
        public static bool InvertY { get => invertY; set { if (invertY == value) return; invertY = value; Commit("inverser", value ? 1 : 0); } }

        public const float MinBrightness = -1f, MaxBrightness = 2.5f;

        // --- ce que change la difficulté -------------------------------------------------

        /// <summary>Multiplie les dégâts des monstres.</summary>
        public static float EnemyDamage => difficulty switch { Difficulty.Easy => 0.6f, Difficulty.Hard => 1.4f, _ => 1f };
        /// <summary>Multiplie la résistance des monstres.</summary>
        public static float EnemyToughness => difficulty switch { Difficulty.Easy => 0.8f, Difficulty.Hard => 1.25f, _ => 1f };
        /// <summary>Multiplie les munitions ramassées.</summary>
        public static float AmmoFound => difficulty switch { Difficulty.Easy => 1.5f, Difficulty.Hard => 0.7f, _ => 1f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Load()
        {
            Changed = null;
            bool saved = !Application.isBatchMode;
            language = (Language)Mathf.Clamp(saved ? PlayerPrefs.GetInt(Prefix + "langue", (int)Guess()) : 0, 0, 2);
            difficulty = (Difficulty)Mathf.Clamp(saved ? PlayerPrefs.GetInt(Prefix + "difficulte", 1) : 1, 0, 2);
            volume = saved ? Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "volume", 1f)) : 1f;
            sensitivity = saved ? Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "souris", 1f), 0.2f, 3f) : 1f;
            brightness = saved ? Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "luminosite", 0f), MinBrightness, MaxBrightness) : 0f;
            invertY = saved && PlayerPrefs.GetInt(Prefix + "inverser", 0) == 1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyVolume() => AudioListener.volume = volume;

        /// <summary>Au premier lancement : la langue du système, l'anglais si on ne la connaît pas.</summary>
        static Language Guess() => Application.systemLanguage switch
        {
            SystemLanguage.French => Language.French,
            SystemLanguage.Spanish => Language.Spanish,
            _ => Language.English,
        };

        static void Commit(string key, int v) { if (!Application.isBatchMode) PlayerPrefs.SetInt(Prefix + key, v); Changed?.Invoke(); }
        static void Commit(string key, float v) { if (!Application.isBatchMode) PlayerPrefs.SetFloat(Prefix + key, v); Changed?.Invoke(); }

        /// <summary>Écrit les options sur le disque (en quittant l'écran des options).</summary>
        public static void Save() { if (!Application.isBatchMode) PlayerPrefs.Save(); }
    }
}
