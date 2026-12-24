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
        [Header("Visée automatique")]
        public float lockRange = 16f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Camera Camera { get; private set; }

        float aimBlend, kick;
        bool wasAiming, turning;
        float turnYaw, turnPitch, nudge;
        /// <summary>Le monstre vers lequel la vue se tourne quand on lève l'arme.</summary>
        public EnemyBrain Aimed { get; private set; }

        /// <summary>Vers où le corps doit regarder en visant : la vue, sauf pendant qu'elle vient se placer derrière lui.</summary>
        public float FacingYaw
        {
            get { WatchAim(); return turning ? turnYaw : Yaw; }
        }

        /// <summary>
        /// On lève l'arme : la vue se tourne vers le monstre visible le plus proche. S'il n'y en a pas, elle vient se placer
        /// derrière le héros, dans la direction où il regarde. À noter avant que son corps ne bouge.
        /// </summary>
        bool WatchAim()
        {
            bool aiming = target && target.Weapon && target.Weapon.Aiming;
            if (aiming && !wasAiming) 
            {
                turning = true; nudge = 0f;
                turnYaw = target.transform.eulerAngles.y;
                turnPitch = Mathf.Clamp(Pitch, -10f, 10f);
                Aimed = Nearest();
                Follow();
            }
            if (!aiming) { turning = false; Aimed = null; }
            return wasAiming = aiming;
        }

        static Vector3 Torso(EnemyBrain e) => e.transform.position + Vector3.up * (e.eyeHeight * 0.75f);

        /// <summary>Le monstre debout le plus proche que le héros peut atteindre : pas à travers un mur, ni un corps qui fait le mort.</summary>
        EnemyBrain Nearest()
        {
            EnemyBrain best = null;
            float least = lockRange;
            var from = target.ChestPosition;
            foreach (var e in EnemyBrain.All)
            {
                if (!e || e.Current is EnemyBrain.State.Dead or EnemyBrain.State.Dormant) continue;
                float d = Vector3.Distance(from, Torso(e));
                if (d < least && Reachable(from, e)) { least = d; best = e; }
            }
            return best;
        }

        bool Reachable(Vector3 from, EnemyBrain e)
        {
            var way = Torso(e) - from;
            foreach (var hit in Physics.RaycastAll(from, way.normalized, way.magnitude, obstacles, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(target.transform) && !hit.transform.GetComponentInParent<EnemyBrain>()) return false;
            return true;
        }

        /// <summary>Où tourner la vue pour que le viseur tombe sur le torse du monstre (la caméra est décalée sur l'épaule).</summary>
        void Follow()
        {
            if (!Aimed || Aimed.Current == EnemyBrain.State.Dead) return;
            var to = Torso(Aimed) - (target.transform.position + Vector3.up * aimOffset.y);
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < 0.3f) return;
            float side = Mathf.Min(aimOffset.x * distSmooth, flat * 0.8f);
            turnYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - Mathf.Asin(side / flat) * Mathf.Rad2Deg;
            turnPitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Sqrt(flat * flat - side * side)) * Mathf.Rad2Deg, pitchMin, pitchMax);
        }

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
            turning = false; wasAiming = true; Aimed = null;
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
            bool aiming = WatchAim();
            if (!(gm && gm.UiOpen))
            {
                var d = target.Input.LookDelta;
                Yaw += d.x; turnYaw += d.x; nudge += Mathf.Abs(d.x) + Mathf.Abs(d.y);
                if (Aimed && nudge > 12f) { turning = false; Aimed = null; }   // le joueur vise ailleurs : il garde la main
                if (turning)
                {
                    Follow();
                    float left = Mathf.Abs(Mathf.DeltaAngle(Yaw, turnYaw));
                    Yaw = Mathf.MoveTowardsAngle(Yaw, turnYaw, Time.deltaTime * (240f + left * 7f));
                    Pitch = Mathf.MoveTowards(Pitch, turnPitch, Time.deltaTime * 200f);
                    // face à un monstre, on le suit jusqu'à ce que la caméra soit bien en place sur l'épaule
                    if (Mathf.Abs(Mathf.DeltaAngle(Yaw, turnYaw)) < 0.05f && Mathf.Abs(Pitch - turnPitch) < 0.05f && (!Aimed || aimBlend >= 1f)) turning = false;
                }
                Pitch = Mathf.Clamp(Pitch - d.y, pitchMin, pitchMax);
            }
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
