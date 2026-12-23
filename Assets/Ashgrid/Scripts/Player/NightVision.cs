using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// L'œil habitué au noir : une lueur froide, sans ombre, posée un peu devant le héros, du côté où il regarde.
    /// Sans lampe, on devine les murs et les silhouettes à quelques mètres ; au-delà, le noir.
    /// Elle recule devant un mur (elle n'a pas d'ombre : derrière une cloison, elle éclairerait la pièce voisine).
    /// Les monstres ne la voient pas : seule la lampe d'épaule les attire.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class NightVision : MonoBehaviour
    {
        public Player player;
        [Tooltip("Distance devant le héros (m).")]
        public float ahead = 2f;
        [Tooltip("Hauteur au-dessus du sol (m).")]
        public float height = 2.5f;
        public LayerMask walls = ~0;

        void Awake() { if (!player) player = GetComponentInParent<Player>(); }

        void LateUpdate()
        {
            if (!player) return;
            var cam = player.Cam;
            var fwd = cam ? cam.transform.forward : player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = player.transform.forward;
            fwd.Normalize();
            var origin = player.transform.position + Vector3.up * 1.6f;
            float d = ahead;
            if (Physics.SphereCast(origin, 0.2f, fwd, out var hit, ahead + 0.3f, walls, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player.transform))
                d = Mathf.Max(0f, hit.distance - 0.3f);
            var p = origin + fwd * d;
            p.y = player.transform.position.y + height;
            transform.position = Vector3.Lerp(transform.position, p, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }
    }
}
