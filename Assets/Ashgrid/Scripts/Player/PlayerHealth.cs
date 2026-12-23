using System;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Vie du héros. Pas de barre : l'état se lit sur l'électrocardiogramme de l'inventaire.</summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public float Hp { get; private set; } = 100f;
        public float MaxHp { get; private set; } = 100f;
        public event Action<float> Hurt;
        public event Action Died;

        static readonly int HurtId = Animator.StringToHash("Hurt");
        Player player;

        void Awake()
        {
            player = GetComponent<Player>();
            var gm = GameManager.Instance;
            if (gm && gm.tuning) MaxHp = Hp = gm.tuning.playerHp;
        }

        /// <summary>« Bien », « Attention » ou « Danger ».</summary>
        public string State => Hp > MaxHp * 0.6f ? "Bien" : Hp > MaxHp * 0.25f ? "Attention" : "Danger";

        public void SetHp(float hp) => Hp = Mathf.Clamp(hp, 0f, MaxHp);

        public void Heal(float amount) => Hp = Mathf.Min(MaxHp, Hp + amount);

        public void TakeDamage(in DamageInfo info)
        {
            if (Hp <= 0f) return;
            Hp = Mathf.Max(0f, Hp - info.amount);
            Hurt?.Invoke(info.amount);
            if (player)
            {
                if (player.Motor) player.Motor.Stun = 0.5f;
                if (player.Animator) player.Animator.TrySetTrigger(HurtId);
            }
            if (Hp <= 0f) Died?.Invoke();
        }
    }
}
