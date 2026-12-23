using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un objet du jeu : munitions, soin, pièce d'énigme, leurre.</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Objet", fileName = "Objet")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Identifiant stable (repris d'Ashgrid), utilisé par les sauvegardes.")]
        public string id;
        public string displayName;
        [TextArea(2, 5)] public string description;
        [Min(1)] public int maxStack = 1;
        [Tooltip("Objet d'énigme : il ne se jette pas.")]
        public bool isKey;
        [Tooltip("Icône provisoire en texte, reprise d'Ashgrid.")]
        public string glyph;
        public Sprite icon;
        [Tooltip("Modèle posé dans le monde (prefab de la fabrique).")]
        public GameObject worldPrefab;
        [Tooltip("Dit au héros quand il le ramasse (comment s'en servir).")]
        [TextArea(1, 3)] public string pickupHint;

        [Header("Utilisation depuis l'inventaire")]
        public ItemUse use = ItemUse.None;
        [Tooltip("Points de vie rendus (soin) ou secondes de lampe (batterie, 0 = pleine).")]
        public float useAmount;

        public string Glyph => string.IsNullOrEmpty(glyph) ? "■" : glyph;
    }

    public enum ItemUse { None, Heal, Battery, Ammo, Weapon }
}
