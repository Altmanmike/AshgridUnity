using UnityEngine;

namespace Ashgrid
{
    /// <summary>Zone de touche sur un os (tête, jambes) : envoie les dégâts à son propriétaire.</summary>
    public class Hitbox : MonoBehaviour
    {
        public BodyPart part = BodyPart.Body;
        public IDamageable Owner { get; private set; }
        void Awake() => Owner = GetComponentInParent<IDamageable>();
    }
}
