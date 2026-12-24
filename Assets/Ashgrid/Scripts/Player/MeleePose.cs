using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le geste du héros au corps à corps, calculé sur les os après l'Animator (le modèle n'a que marche et course) :
    /// - pied-de-biche : armé au-dessus de l'épaule, abattu en pivotant le buste, puis retour ;
    /// - couteau : un coup droit, bref.
    /// Tient aussi le pied-de-biche dans le poing droit (visible dès qu'il est dans l'inventaire, rangé pendant la visée).
    /// Tout se fait en repère monde, comme pour les monstres : peu importe les axes des os.
    /// </summary>
    public class MeleePose : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public Animator animator;
        [Tooltip("Le pied-de-biche en main : origine dans le poing, crochet vers +Z.")]
        public Transform held;

        Transform spine2, rArm, rFore, rHand;

        void Awake()
        {
            if (!weapon) weapon = GetComponent<PlayerWeapon>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // les gestes s'ajoutent à la pose réécrite à chaque image
                var root = animator.transform;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    switch (t.name)
                    {
                        case "Spine02": spine2 = t; break;
                        case "RightArm": rArm = t; break;
                        case "RightForeArm": rFore = t; break;
                        case "RightHand": rHand = t; break;
                    }
            }
        }

        void LateUpdate()
        {
            if (!weapon || !rArm) return;
            var up = Vector3.up; var right = transform.right; var fwd = transform.forward;
            float t = weapon.SwingT;
            float cock = 75f;   // angle du pied-de-biche par rapport à l'avant-bras (poignet cassé)

            if (t >= 0f && weapon.SwingHeavy)
            {
                float a = PlayerWeapon.HeavyWindup, slam = PlayerWeapon.HeavySlam;
                Vector3 dir; float w, twist, lean;
                if (t < a)
                {
                    // armé : bras levé derrière l'épaule, buste tourné
                    float k = Smooth(t / a);
                    dir = up * 1.1f + right * 0.35f - fwd * 0.35f; w = k; twist = 28f * k; lean = -8f * k; cock = Mathf.Lerp(75f, 100f, k);
                }
                else if (t < a + slam)
                {
                    // le coup : abattu devant, en travers (il porte aux deux tiers, voir PlayerWeapon.HeavyStrike)
                    float k = Smooth((t - a) / slam);
                    dir = Vector3.Lerp(up * 1.1f + right * 0.35f - fwd * 0.35f, fwd - up * 0.5f - right * 0.25f, k); w = 1f;
                    twist = Mathf.Lerp(28f, -25f, k); lean = Mathf.Lerp(-8f, 16f, k); cock = Mathf.Lerp(100f, 20f, k);
                }
                else
                {
                    // retour
                    float k = Smooth((t - a - slam) / (PlayerWeapon.HeavyLength - a - slam));
                    dir = fwd - up * 0.5f - right * 0.25f; w = 1f - k; twist = -25f * (1f - k); lean = 16f * (1f - k); cock = Mathf.Lerp(20f, 75f, k);
                }
                if (spine2) spine2.rotation = Quaternion.AngleAxis(twist, up) * Quaternion.AngleAxis(lean, right) * spine2.rotation;
                Aim(rArm, rFore, rHand, dir, w);
            }
            else if (t >= 0f)
            {
                // couteau : ramené, puis planté droit devant
                float a = PlayerWeapon.LightStrike;
                float w = t < a ? Smooth(t / a) : 1f - Smooth((t - a) / (PlayerWeapon.LightLength - a));
                var dir = t < a ? -fwd * 0.2f + right * 0.6f - up * 0.4f : fwd - up * 0.1f;
                if (spine2) spine2.rotation = Quaternion.AngleAxis((t < a ? 15f : -15f) * w, up) * spine2.rotation;
                Aim(rArm, rFore, rHand, dir, w);
            }

            // le pied-de-biche dans le poing
            if (held)
            {
                bool show = weapon.HasMelee && !weapon.Aiming && (!weapon.Shotgun || t >= 0f && weapon.SwingHeavy);   // le fusil occupe les deux mains
                if (held.gameObject.activeSelf != show) held.gameObject.SetActive(show);
                if (show && rFore && rHand)
                {
                    var forearm = (rHand.position - rFore.position).normalized;
                    var side = Vector3.Cross(up, forearm);
                    if (side.sqrMagnitude < 1e-4f) side = right;
                    side = Vector3.Dot(side, right) < 0f ? -side.normalized : side.normalized;
                    var bar = Quaternion.AngleAxis(-cock, side) * forearm;
                    held.SetPositionAndRotation(rHand.position + forearm * 0.07f, Quaternion.LookRotation(bar, -forearm));
                }
            }
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        static void Aim(Transform upper, Transform lower, Transform end, Vector3 dir, float w)
        {
            if (!upper || !lower || w <= 0.001f || dir.sqrMagnitude < 1e-6f) return;
            var q = Quaternion.FromToRotation(lower.position - upper.position, dir);
            upper.rotation = Quaternion.Slerp(Quaternion.identity, q, w) * upper.rotation;
            if (!end) return;
            var q2 = Quaternion.FromToRotation(end.position - lower.position, dir);
            lower.rotation = Quaternion.Slerp(Quaternion.identity, q2, w * 0.8f) * lower.rotation;
        }
    }
}
