using UnityEngine;

namespace Ashgrid
{
    public enum BodyPart { Body, Head, Legs }
    /// <summary>Blunt : coup d'arme de main lourde (pied-de-biche) : il déséquilibre à chaque fois. Shell : gerbe de plombs, reçue d'un bloc.</summary>
    public enum DamageKind { Bullet, Knife, Melee, Arc, Blunt, Shell }

    public struct DamageInfo
    {
        public float amount;
        public BodyPart part;
        public DamageKind kind;
        public Vector3 point, direction;
        public GameObject source;
    }

    public interface IDamageable
    {
        void TakeDamage(in DamageInfo info);
    }
}
