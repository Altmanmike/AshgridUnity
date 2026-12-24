using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le fusil à pompe tenu à deux mains, calculé sur les os après l'Animator (le modèle n'a que marche et course) :
    /// porté bas devant soi, épaulé pour viser, recul et va-et-vient de la pompe au tir, cartouches glissées une à une.
    /// Quand le pistolet est en main, ou pendant un coup de pied-de-biche, il est en bandoulière dans le dos.
    /// L'arme se place d'abord, contre l'épaule ; les bras vont ensuite la chercher (deux os, coude guidé).
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ShotgunPose : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public Animator animator;
        [Tooltip("Le fusil : origine à la poignée, canon vers +Z, dessus vers +Y.")]
        public Transform held;
        [Tooltip("La pompe, qui coulisse sous le canon.")]
        public Transform pump;

        // mesures du modèle, depuis la poignée (m)
        const float Butt = 0.33f, Muzzle = 0.715f, PumpZ = 0.40f, PortZ = 0.17f, PumpTravel = 0.05f, Twist = 32f;

        Player player;
        Transform spine2, neck, rArm, rFore, rHand, lArm, lFore, lHand;
        Transform lamp;
        Vector3 pumpRest, lampRest;
        // épaulé, le fusil passe devant la lampe d'épaule : elle monte au-dessus, sinon elle éblouit la main gauche
        static readonly Vector3 LampAiming = new(0.08f, 1.8f, 0.38f);
        float aimW, loadW, lampW;

        void Awake()
        {
            player = GetComponent<Player>();
            if (!weapon) weapon = GetComponent<PlayerWeapon>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (pump) pumpRest = pump.localPosition;
            var light = GetComponentInChildren<Flashlight>(true);
            if (light) { lamp = light.transform; lampRest = lamp.localPosition; }
            if (!animator) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "Spine02": spine2 = t; break;
                    case "neck": neck = t; break;
                    case "RightArm": rArm = t; break;
                    case "RightForeArm": rFore = t; break;
                    case "RightHand": rHand = t; break;
                    case "LeftArm": lArm = t; break;
                    case "LeftForeArm": lFore = t; break;
                    case "LeftHand": lHand = t; break;
                }
        }

        void LateUpdate()
        {
            if (!held || !weapon || !spine2 || !rHand || !lHand) return;
            lampW = Mathf.MoveTowards(lampW, weapon.Aiming || weapon.Reloading ? 1f : 0f, Time.deltaTime * 5f);   // pistolet compris
            bool has = weapon.HasShotgun;
            if (held.gameObject.activeSelf != has) held.gameObject.SetActive(has);
            float dt = Time.deltaTime;
            bool inHand = has && weapon.Shotgun && !(weapon.SwingT >= 0f);
            aimW = Mathf.MoveTowards(aimW, inHand && weapon.Aiming ? 1f : 0f, dt * 5f);
            loadW = Mathf.MoveTowards(loadW, inHand && weapon.Reloading ? 1f : 0f, dt * 5f);
            if (weapon.muzzleFlash)
                weapon.muzzleFlash.transform.position = inHand ? held.position + held.forward * (Muzzle + 0.06f) : weapon.muzzle ? weapon.muzzle.position : transform.position + Vector3.up * 1.4f;
            if (lamp) lamp.localPosition = Vector3.Lerp(lampRest, LampAiming, Smooth(lampW));
            if (!has) return;

            var up = Vector3.up; var right = transform.right; var fwd = transform.forward;
            if (!inHand)
            {
                // dans le dos, canon vers le bas
                var down = (-up + right * 0.42f).normalized;
                held.SetPositionAndRotation(spine2.position - fwd * 0.17f + up * 0.10f - right * 0.05f, Quaternion.LookRotation(down, right));
                if (pump) pump.localPosition = pumpRest;
                return;
            }

            // le buste se place de trois quarts, l'épaule gauche en avant : la main gauche atteint la pompe
            float a = Smooth(aimW), l = Smooth(loadW), twist = Mathf.Lerp(Mathf.Lerp(18f, Twist, a), 20f, l);
            var turn = Quaternion.AngleAxis(twist, up);
            spine2.rotation = turn * spine2.rotation;
            if (neck) neck.rotation = Quaternion.Inverse(turn) * neck.rotation;

            // 1. l'arme
            var shoulder = rArm.position;
            var look = player && player.Cam ? player.Cam.transform : null;
            var atAim = shoulder - right * 0.05f + up * 0.05f;
            var aimDir = look ? (look.position + look.forward * 12f - atAim).normalized : fwd;
            if (Vector3.Dot(aimDir, fwd) < 0.1f) aimDir = fwd;
            var dir = Vector3.Slerp((fwd * 0.8f - up * 0.42f - right * 0.5f).normalized, aimDir, a);
            var at = Vector3.Lerp(shoulder - up * 0.27f + fwd * 0.17f - right * 0.06f, atAim + aimDir * Butt, a);
            dir = Vector3.Slerp(dir, (fwd * 0.85f + up * 0.22f - right * 0.42f).normalized, l);
            at = Vector3.Lerp(at, shoulder - up * 0.20f + fwd * 0.2f - right * 0.08f, l);

            float shot = weapon.BlastT, kick = shot < 0.03f ? shot / 0.03f : Mathf.Exp(-(shot - 0.03f) * 9f);
            at -= dir * (0.06f * kick);
            dir = Quaternion.AngleAxis(-8f * kick, right) * dir;
            held.SetPositionAndRotation(at, Quaternion.LookRotation(dir, Vector3.Slerp(up, (up - right * 0.6f).normalized, l)));

            // 2. la pompe : en arrière puis en avant, juste après le tir
            float k = (shot - PlayerWeapon.PumpAt) / 0.36f, slide = k is > 0f and < 1f ? Mathf.Sin(k * Mathf.PI) * PumpTravel : 0f;
            if (pump) { pump.localPosition = pumpRest; pump.position -= held.forward * slide; }

            // 3. les mains
            Vector3 gf = held.forward, gu = held.up, gr = held.right;
            Reach(rArm, rFore, rHand, at - gf * 0.075f - gu * 0.03f + gr * 0.02f, -up + right * 0.75f);
            Point(rFore, rHand, gf * 0.9f - gu * 0.35f - gr * 0.15f, 1f);
            var onPump = at + gf * (PumpZ - 0.09f - slide) - gu * 0.05f - gr * 0.015f;
            if (l > 0f)
            {
                // de la ceinture à la trappe, sous la culasse, à chaque cartouche
                float s = Mathf.Max(0f, weapon.ShellT);
                var belt = shoulder - up * 0.52f - right * 0.30f + fwd * 0.16f;
                var port = at + gf * (PortZ - 0.05f) - gu * 0.08f;
                float w = s < 0.5f ? Smooth(s / 0.5f) : s < 0.72f ? 1f : 1f - Smooth((s - 0.72f) / 0.28f);
                onPump = Vector3.Lerp(onPump, Vector3.Lerp(belt, port, w), l);
            }
            Reach(lArm, lFore, lHand, onPump, -up - right * 0.35f);
            Point(lFore, lHand, gf * 0.9f + gu * 0.3f + gr * 0.1f, 1f - 0.6f * l);
            lHand.rotation = Quaternion.AngleAxis(65f * (1f - l), gf) * lHand.rotation;   // paume vers le haut, sous la pompe
        }

        /// <summary>Les doigts (dans le prolongement de l'avant-bras) se tournent vers l'arme.</summary>
        internal static void Point(Transform lower, Transform hand, Vector3 dir, float w)
        {
            var turn = Quaternion.FromToRotation(hand.position - lower.position, dir);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, w) * hand.rotation;
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>Amène le poignet au point voulu ; le coude part du côté « pole ». Hors de portée : le bras se tend.</summary>
        internal static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 a = upper.position;
            float la = Vector3.Distance(a, lower.position), lb = Vector3.Distance(lower.position, end.position);
            var to = target - a;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(la - lb) + 0.01f, (la + lb) * 0.995f);
            if (la < 1e-3f || lb < 1e-3f || to.sqrMagnitude < 1e-6f) return;
            to.Normalize();
            var side = Vector3.ProjectOnPlane(pole, to).normalized;
            float cos = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            var elbow = a + to * (la * cos) + side * (la * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + to * d - lower.position) * lower.rotation;
        }
    }
}
