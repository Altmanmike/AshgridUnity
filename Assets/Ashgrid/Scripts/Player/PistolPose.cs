using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le pistolet : à la hanche tant qu'on ne vise pas, tenu à deux mains devant soi pour viser ou recharger.
    /// Même principe que <see cref="ShotgunPose"/> : l'arme se place, puis les bras vont la chercher. La culasse recule à chaque tir.
    /// </summary>
    [DefaultExecutionOrder(51)]
    public class PistolPose : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public Animator animator;
        [Tooltip("Le pistolet : origine en haut de la poignée, canon vers +Z.")]
        public Transform held;
        public Transform slide;

        const float Muzzle = 0.19f, SlideTravel = 0.028f;

        Player player;
        Transform hips, spine2, neck, rArm, rFore, rHand, lArm, lFore, lHand;
        Vector3 slideRest;
        float outW, aimW;

        void Awake()
        {
            player = GetComponent<Player>();
            if (!weapon) weapon = GetComponent<PlayerWeapon>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (slide) slideRest = slide.localPosition;
            if (!animator) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "Hips": hips = t; break;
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
            if (!held || !weapon || !hips || !spine2 || !rHand || !lHand) return;
            bool has = weapon.HasPistol;
            if (held.gameObject.activeSelf != has) held.gameObject.SetActive(has);
            if (!has) { outW = aimW = 0f; return; }
            bool mine = !weapon.Shotgun && weapon.SwingT < 0f;
            bool wanted = mine && (weapon.Aiming || weapon.Reloading);
            float dt = Time.deltaTime;
            outW = mine ? Mathf.MoveTowards(outW, wanted ? 1f : 0f, dt * 6f) : 0f;
            aimW = Mathf.MoveTowards(aimW, mine && weapon.Aiming ? 1f : 0f, dt * 6f);

            var up = Vector3.up; var right = transform.right; var fwd = transform.forward;
            if (outW <= 0f)
            {
                // rangé contre la hanche droite, canon vers le bas
                held.SetPositionAndRotation(hips.position + right * 0.19f + up * 0.03f + fwd * 0.02f, Quaternion.LookRotation((-up - fwd * 0.12f).normalized, fwd));
                if (slide) slide.localPosition = slideRest;
                return;
            }

            float w = Smooth(outW), a = Smooth(aimW);
            var turn = Quaternion.AngleAxis(8f * w, up);
            spine2.rotation = turn * spine2.rotation;
            if (neck) neck.rotation = Quaternion.Inverse(turn) * neck.rotation;

            var chest = (rArm.position + lArm.position) * 0.5f;
            var look = player && player.Cam ? player.Cam.transform : null;
            var atAim = chest + up * 0.05f + right * 0.05f;
            var aimDir = look ? (look.position + look.forward * 12f - atAim).normalized : fwd;
            if (Vector3.Dot(aimDir, fwd) < 0.1f) aimDir = fwd;
            // recharger : l'arme revient près du buste, un peu basculée
            var loadDir = (fwd + up * 0.35f - right * 0.35f).normalized;
            var dir = Vector3.Slerp(loadDir, aimDir, a);
            var at = Vector3.Lerp(chest - up * 0.10f + fwd * 0.32f + right * 0.05f, atAim + aimDir * 0.47f, a);

            float shot = weapon.FireT, kick = shot < 0.02f ? shot / 0.02f : Mathf.Exp(-(shot - 0.02f) * 14f);
            at -= dir * (0.03f * kick);
            dir = Quaternion.AngleAxis(-10f * kick, right) * dir;
            held.SetPositionAndRotation(at, Quaternion.LookRotation(dir, Vector3.Slerp((up - right * 0.5f).normalized, up, a)));
            if (slide)
            {
                slide.localPosition = slideRest;
                // elle recule au tir ; vide, elle reste ouverte
                float back = weapon.Magazine <= 0 ? 1f : Mathf.Clamp01(1f - shot / 0.09f);
                slide.position -= held.forward * (SlideTravel * back);
            }
            if (weapon.muzzleFlash) weapon.muzzleFlash.transform.position = held.position + held.forward * (Muzzle + 0.05f);

            Vector3 gf = held.forward, gu = held.up, gr = held.right;
            ShotgunPose.Reach(rArm, rFore, rHand, Vector3.Lerp(rHand.position, at - gf * 0.085f - gu * 0.055f + gr * 0.012f, w), -up + right * 0.6f);
            ShotgunPose.Point(rFore, rHand, gf + gu * 0.22f - gr * 0.12f, w);
            // la main gauche enveloppe la droite ; en rechargeant, elle descend chercher un chargeur
            var grip = at - gf * 0.075f - gu * 0.075f - gr * 0.05f;
            if (weapon.Reloading)
            {
                float s = Mathf.Sin(Mathf.Clamp01(weapon.ReloadT) * Mathf.PI);
                grip = Vector3.Lerp(grip, hips.position - right * 0.16f + fwd * 0.16f + up * 0.05f, s * (1f - a));
            }
            ShotgunPose.Reach(lArm, lFore, lHand, Vector3.Lerp(lHand.position, grip, w), -up - right * 0.5f);
            ShotgunPose.Point(lFore, lHand, gf + gu * 0.2f + gr * 0.3f, w);
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
