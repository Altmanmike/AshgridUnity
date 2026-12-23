using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un des deux inspecteurs jouables : même histoire, corps et voix différents.</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Héros", fileName = "Heros")]
    public class HeroDefinition : ScriptableObject
    {
        public string id;
        public string fullName;
        public string title;
        [Tooltip("Accord féminin : « e » ou vide.")]
        public string feminine;
        [Tooltip("« elle » ou « il ».")]
        public string pronoun;
        public float voicePitch = 1f;
        [TextArea] public string description;
        [Tooltip("Portrait de l'écran de choix du personnage.")]
        public Texture2D portrait;
        [Tooltip("Modèle animé du héros.")]
        public GameObject characterPrefab;

        /// <summary>Remplace {NOM}, {TITRE}, {E} et {IL} selon le héros.</summary>
        public string Format(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Replace("{NOM}", fullName).Replace("{TITRE}", title)
                       .Replace("{E}", feminine).Replace("{IL}", pronoun);
        }
    }
}
