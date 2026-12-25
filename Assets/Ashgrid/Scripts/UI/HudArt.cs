using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Les illustrations de l'interface, reprises d'Ashgrid (assets/interface) : cases, boutons, munitions,
    /// viseur, écrans de titre, de mort et de chargement. Rempli par l'import des données.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashgrid/Illustrations de l'interface", fileName = "Interface")]
    public class HudArt : ScriptableObject
    {
        [Header("HUD")]
        public Texture2D slot;
        public Texture2D slotSelected;
        public Texture2D slotCombine;
        public Texture2D button;
        public Texture2D ammo;
        public Texture2D key;
        public Texture2D crosshair;
        public Texture2D lamp;
        public Texture2D objective;
        public Texture2D ecg;
        public Texture2D blood;
        public Texture2D trunk;
        public Texture2D chest;
        public Texture2D terminal;
        public Texture2D bossBar;

        [Header("Écrans")]
        public Texture2D paper;
        public Texture2D titleBackground;
        public Texture2D deathBackground;
        public Texture2D endBackground;
        public Texture2D loading;
        [Tooltip("Chargement de la clinique.")]
        public Texture2D loadingClinic;
        [Tooltip("La descente en monte-charge, de la clinique vers le sanatorium.")]
        public Texture2D loadingDescent;
        public Texture2D logo;
    }
}
