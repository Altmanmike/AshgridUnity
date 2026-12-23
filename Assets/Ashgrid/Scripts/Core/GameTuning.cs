using UnityEngine;

namespace Ashgrid
{
    /// <summary>Réglages d'équilibrage (repris de TUNING dans Ashgrid).</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Réglages", fileName = "Reglages")]
    public class GameTuning : ScriptableObject
    {
        [Header("Déplacement (m/s)")]
        public float walk = 2.3f;
        public float run = 4.6f;
        public float aimWalk = 1.1f;

        [Header("Bruit (rayon où on l'entend, m)")]
        public float noiseWalk = 3.5f;
        public float noiseRun = 11f;
        public float noiseShot = 32f;

        [Header("Pistolet et couteau")]
        public int magazine = 10;
        public int startMagazine = 7;
        public float bulletDamage = 12f;
        public float headMultiplier = 2.6f;
        public float legMultiplier = 0.8f;
        public float knifeDamage = 9f;
        [Tooltip("Coup de pied-de-biche (au corps ; ×meleeHeadMultiplier à la tête). Un Grillé a 62 PV.")]
        public float meleeDamage = 24f;
        public float meleeHeadMultiplier = 1.5f;
        [Tooltip("Secondes pour resserrer la visée à l'arrêt.")]
        public float focusTime = 0.9f;
        [Tooltip("Dispersion (degrés) visée large puis resserrée.")]
        public float spreadWide = 4.5f, spreadTight = 0.35f;
        public float reloadTime = 1.7f;

        [Header("Héros")]
        public float playerHp = 100f;
        public float healAmount = 55f;
        [Tooltip("Secondes de lampe pour une batterie.")]
        public float battery = 240f;

        [Header("Inventaire")]
        public int slots = 8;
    }
}
