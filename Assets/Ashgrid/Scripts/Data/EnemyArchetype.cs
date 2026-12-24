using UnityEngine;

namespace Ashgrid
{
    /// <summary>Réglages d'un type d'ennemi (repris de TUNING dans Ashgrid).</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Type d'ennemi", fileName = "Ennemi")]
    public class EnemyArchetype : ScriptableObject
    {
        public string id;
        public string displayName;
        public float hp = 62f;
        [Tooltip("Vitesse en marche (m/s).")] public float speed = 1.15f;
        [Tooltip("Vitesse en poursuite (m/s).")] public float chase = 1.45f;
        [Tooltip("Portée de vue (m). 0 = aveugle.")] public float sight = 11f;
        [Tooltip("Portée de vue quand la lampe du héros est braquée sur lui (m).")] public float sightLit = 19f;
        [Range(10, 180)] public float fieldOfView = 126f;
        public float damage = 22f;
        [Tooltip("Distance où il frappe (m).")] public float attackRange = 1.25f;
        public float attackCooldown = 1.2f;
        [Tooltip("Multiplie le rayon des bruits qu'il entend.")] public float hearing = 1f;
        [Tooltip("Points de recul avant d'être déséquilibré (tête 2, jambes 1,5, corps 1).")]
        public float staggerPoints = 2f;
        [Tooltip("Boss : un seul coup ne le fait jamais chanceler, il faut accumuler les points de recul.")]
        public bool heavy;
        [Tooltip("Chance qu'il se relève (sauf tir à la tête).")]
        [Range(0, 1)] public float riseChance = 0f;
        [Tooltip("Part des points de vie quand il se relève.")]
        [Range(0, 1)] public float riseHp = 0.45f;

        [Header("Poursuite")]
        [Tooltip("Multiplie la vitesse pendant une ruée, quand il est tout près du héros.")]
        public float lunge = 1.6f;
        [Tooltip("Distance (m) sous laquelle il peut se ruer sur le héros.")]
        public float lungeRange = 4.5f;
        [Tooltip("Allure irrégulière en poursuite : il accélère et ralentit par à-coups (0 = régulière).")]
        [Range(0, 1)] public float surge = 0.3f;
        [Tooltip("Quand il repère le héros, il s'arrête pour hurler avant de charger (s ; 0 = jamais).")]
        public float screech = 0.7f;

        public bool Blind => sight <= 0f;
    }
}
