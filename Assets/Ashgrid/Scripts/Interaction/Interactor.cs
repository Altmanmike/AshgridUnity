using UnityEngine;

namespace Ashgrid
{
    /// <summary>Choisit l'objet le plus proche, devant le héros, et l'utilise à la touche d'action.</summary>
    public class Interactor : MonoBehaviour
    {
        public float radius = 2.2f;
        public LayerMask mask = ~0;
        public LayerMask occluders = ~0;

        public Interactable Current { get; private set; }

        Player player;
        readonly Collider[] found = new Collider[96];

        void Awake() => player = GetComponent<Player>();

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm && gm.UiOpen) { Current = null; return; }
            Current = player.IsDead ? null : Find();
            if (Current && player.Input.InteractPressed && !(player.Weapon && player.Weapon.Aiming))
                Current.Interact(player);
        }

        /// <summary>Quelque chose se trouve entre le héros et l'objet. Le support contre lequel il est posé ne compte pas.</summary>
        public static bool Hidden(Vector3 origin, Interactable it, Transform self, LayerMask occluders)
        {
            return Blocked(origin, it, it.SightPosition, self, occluders) && (it.SightLift <= 0f || Blocked(origin, it, it.SightPosition + Vector3.up * it.SightLift, self, occluders));
        }

        static bool Blocked(Vector3 origin, Interactable it, Vector3 at, Transform self, LayerMask occluders)
        {
            if (!Physics.Linecast(origin, at, out var hit, occluders, QueryTriggerInteraction.Ignore)) return false;
            if (hit.transform.IsChildOf(it.transform) || self && hit.transform.IsChildOf(self)) return false;
            return (hit.point - at).sqrMagnitude > 0.05f * 0.05f;
        }

        Interactable Find()
        {
            var origin = transform.position + Vector3.up * 1.1f;
            int n = Physics.OverlapSphereNonAlloc(origin, radius, found, mask, QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var it = found[i].GetComponentInParent<Interactable>();
                if (!it || !it.CanInteract(player)) continue;
                var to = it.FocusPosition - origin;
                float d = to.magnitude;
                if (!it.InReach(origin)) continue;
                var flat = new Vector3(to.x, 0f, to.z);
                float facing = flat.sqrMagnitude > 0.001f ? Vector3.Dot(transform.forward, flat.normalized) : 1f;
                if (facing < 0.1f && d > 0.8f) continue;
                if (Hidden(origin, it, transform, occluders)) continue;
                float score = d * (2f - facing);
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }
    }
}
