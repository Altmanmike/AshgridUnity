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

        [Header("Fusil à pompe")]
        public int tube = 5;
        [Tooltip("Cartouches déjà dans le fusil quand on le trouve.")]
        public int startShells = 3;
        public int pellets = 9;
        [Tooltip("Dégâts d'un plomb, de près. Tous au but : 63, soit un Grillé en un coup, le Brancardier (190 PV) en quatre.")]
        public float pelletDamage = 7f;
        public float pelletHeadMultiplier = 1.5f;
        [Tooltip("Plein effet jusqu'à la première distance (m), puis il baisse jusqu'à pelletFar à la seconde.")]
        public float pelletNear = 4f, pelletFarAt = 13f;
        [Range(0, 1)] public float pelletFar = 0.35f;
        [Tooltip("Cône de la gerbe (degrés) visée large puis resserrée.")]
        public float shotgunWide = 7f, shotgunTight = 3.6f;
        [Tooltip("Secondes entre deux tirs (le temps de pomper), et pour glisser une cartouche.")]
        public float pumpTime = 0.95f, shellTime = 0.55f;
        public float noiseShotgun = 40f;

        [Header("Héros")]
        public float playerHp = 100f;
        public float healAmount = 55f;
        [Tooltip("Secondes de lampe pour une batterie.")]
        public float battery = 240f;

        [Header("Inventaire")]
        public int slots = 12;
    }
}
