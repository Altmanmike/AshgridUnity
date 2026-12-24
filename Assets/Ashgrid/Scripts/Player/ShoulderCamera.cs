using UnityEngine;

namespace Ashgrid
{
    /// <summary>Caméra par-dessus l'épaule droite, qui se rapproche quand on vise et ne traverse pas les murs.</summary>
    [RequireComponent(typeof(Camera))]
    public class ShoulderCamera : MonoBehaviour
    {
        public Player target;
        [Header("Position")]
        public Vector3 offset = new(0.45f, 1.55f, -2.3f);
        public Vector3 aimOffset = new(0.6f, 1.5f, -1.15f);
        public float fov = 62f, aimFov = 54f;
        public float pitchMin = -55f, pitchMax = 65f;
        [Header("Murs")]
        public LayerMask obstacles = ~0;
        public float radius = 0.2f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Camera Camera { get; private set; }

        float aimBlend, kick;
        float distSmooth = 1f;

        void Awake()
        {
            Camera = GetComponent<Camera>();
            if (!target) target = FindAnyObjectByType<Player>();
            if (target) Yaw = target.transform.eulerAngles.y;
        }

        public void SnapBehind(float yaw) { Yaw = yaw; Pitch = 8f; distSmooth = 1f; }

        /// <summary>Tourne la vue dans cette direction, tout de suite.</summary>
        public void LookAlong(Vector3 dir)
        {
            var e = Quaternion.LookRotation(dir).eulerAngles;
            Yaw = e.y; Pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), pitchMin, pitchMax);
            transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);
        }

        /// <summary>Recul d'une arme : la vue monte d'un coup, puis redescend seule (degrés).</summary>
        public void Kick(float degrees) => kick = Mathf.Max(kick, degrees);

        /// <summary>Le rayon de visée : du centre de l'écran vers l'avant.</summary>
        public Ray AimRay => new(transform.position, transform.forward);

        void LateUpdate()
        {
            if (!target) return;
            var gm = GameManager.Instance;
            if (!(gm && gm.UiOpen))
            {
                var d = target.Input.LookDelta;
                Yaw += d.x;
                Pitch = Mathf.Clamp(Pitch - d.y, pitchMin, pitchMax);
            }
            bool aiming = target.Weapon && target.Weapon.Aiming;
            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, Time.deltaTime * 5f);
            float t = aimBlend * aimBlend * (3f - 2f * aimBlend);

            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * (2f + kick * 7f));
            var rot = Quaternion.Euler(Pitch - kick, Yaw, 0f);
            var pivot = target.transform.position + Vector3.up * Mathf.Lerp(offset.y, aimOffset.y, t);
            var local = Vector3.Lerp(new Vector3(offset.x, 0f, offset.z), new Vector3(aimOffset.x, 0f, aimOffset.z), t);
            var wanted = pivot + rot * local;

            // un mur entre la tête et la caméra : on la rapproche
            var dir = wanted - pivot;
            float full = dir.magnitude, allowed = full;
            if (full > 0.01f && Physics.SphereCast(pivot, radius, dir / full, out var hit, full, obstacles, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(target.transform)) allowed = Mathf.Max(0.2f, hit.distance);
            float k = allowed / Mathf.Max(0.01f, full);
            distSmooth = k < distSmooth ? k : Mathf.MoveTowards(distSmooth, k, Time.deltaTime * 2.5f);
            transform.SetPositionAndRotation(pivot + dir * distSmooth, rot);
            Camera.fieldOfView = Mathf.Lerp(fov, aimFov, t);
        }
    }
}
