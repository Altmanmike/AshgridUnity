using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Anime un personnage Meshy (deux clips seulement : marche et course).
    /// - Cale la cadence des pas sur la vitesse réelle, pour que les pieds ne glissent pas.
    /// - Donne aux monstres les poses qui manquent aux modèles, en penchant tout le corps (le pivot) :
    ///   couché (mort, ou qui fait le mort), relevé, élan puis coup d'attaque, recul quand on le touche.
    /// - Ajoute par-dessus les clips des gestes calculés sur les os : dos voûté, bras tendus vers le héros,
    ///   tête qui le fixe, secousses brusques du cou, hurlement bras écartés, bras levés puis abattus pour frapper,
    ///   spasmes du « mort » qui va se relever. Tout se fait en repère monde : peu importe les axes des os.
    /// Le paramètre « Speed » de l'Animator est réglé par <see cref="EnemyBrain"/> ou <see cref="PlayerMotor"/>.
    /// </summary>
    [DefaultExecutionOrder(-10)]   // avant les poses d'armes, qui partent de celle-ci
    public class CharacterAnimation : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("Tout le corps : c'est lui qu'on penche ou qu'on couche.")]
        public Transform pivot;
        [Tooltip("Vitesse (m/s) à laquelle le clip de marche ne glisse pas.")]
        public float walkRef = 1f;
        [Tooltip("Vitesse (m/s) à laquelle le clip de course ne glisse pas.")]
        public float runRef = 2.6f;
        [Tooltip("Cadence à l'arrêt : un balancement lent plutôt qu'une pose figée.")]
        public float idleRate = 0.12f;

        [Header("Gestes (monstres)")]
        [Tooltip("Dos voûté en chasse (degrés).")]
        public float hunch = 18f;
        [Tooltip("Les bras se tendent vers le héros en chasse (0 à 1).")]
        [Range(0, 1)] public float reach = 0.85f;
        [Tooltip("Secousses brusques de la tête (0 = aucune).")]
        [Range(0, 1)] public float twitch = 1f;

        EnemyBrain brain;
        Collider torso;
        Collider[] bones;
        Vector3 lastPos;
        float speed, lie, lean, stateT, seed;
        EnemyBrain.State last;
        bool first = true;

        // os (squelette Meshy, façon Mixamo)
        Transform spine1, spine2, neck, head, lArm, lFore, lHand, rArm, rFore, rHand;
        float hunchW, reachW, screechW, lookW, twW, twT = 1f, twHold;
        Vector3 twAngles;

        void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            torso = brain ? GetComponent<CapsuleCollider>() : null;
            if (brain) bones = System.Array.ConvertAll(GetComponentsInChildren<Hitbox>(true), h => h.GetComponent<Collider>());
            if (!animator) animator = GetComponentInChildren<Animator>();
            lastPos = transform.position;
            seed = Random.Range(0f, 100f);
            if (!brain && animator) FindStance();
            if (brain && animator)
            {
                // les gestes s'ajoutent à la pose du clip : l'Animator doit la réécrire à chaque image
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var root = animator.transform;
                spine1 = Bone(root, "Spine01"); spine2 = Bone(root, "Spine02");
                neck = Bone(root, "neck"); head = Bone(root, "Head");
                lArm = Bone(root, "LeftArm"); lFore = Bone(root, "LeftForeArm"); lHand = Bone(root, "LeftHand");
                rArm = Bone(root, "RightArm"); rFore = Bone(root, "RightForeArm"); rHand = Bone(root, "RightHand");
            }
        }

        // --- le héros à l'arrêt ------------------------------------------------------------------------
        // Le modèle n'a que deux clips, marche et course. Debout, il reprend la pose de repos de son squelette
        // (jambes droites, pieds à plat), les bras le long du corps, et respire.

        struct Joint { public Transform bone; public Quaternion rest; }
        readonly System.Collections.Generic.List<Joint> stance = new();
        Transform hips, chestBone;
        Vector3 hipsRest;
        float standW;

        /// <summary>1 : tout à fait immobile, debout.</summary>
        public float Standing => standW;

        void FindStance()
        {
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!skin || !skin.sharedMesh) return;
            var bones = skin.bones; var bind = skin.sharedMesh.bindposes;
            var world = new System.Collections.Generic.Dictionary<Transform, Matrix4x4>();
            for (int i = 0; i < bones.Length && i < bind.Length; i++) if (bones[i]) world[bones[i]] = skin.transform.localToWorldMatrix * bind[i].inverse;
            foreach (var (b, m) in world)
            {
                var parent = b.parent && world.TryGetValue(b.parent, out var pm) ? pm : b.parent ? b.parent.localToWorldMatrix : Matrix4x4.identity;
                var local = parent.inverse * m;
                stance.Add(new Joint { bone = b, rest = local.rotation });
                if (b.name == "Hips") { hips = b; hipsRest = local.GetColumn(3); }
            }
            var root = animator.transform;
            chestBone = Bone(root, "Spine01"); head = Bone(root, "Head");
            lArm = Bone(root, "LeftArm"); lFore = Bone(root, "LeftForeArm"); lHand = Bone(root, "LeftHand");
            rArm = Bone(root, "RightArm"); rFore = Bone(root, "RightForeArm"); rHand = Bone(root, "RightHand");
            if (!hips || !lHand || !rHand) stance.Clear();
        }

        void Stand(float dt)
        {
            if (stance.Count == 0 || dt <= 0f) return;
            standW = Mathf.MoveTowards(standW, speed < 0.12f ? 1f : 0f, dt * (speed < 0.12f ? 4f : 7f));
            if (standW <= 0f) return;
            float w = standW * standW * (3f - 2f * standW);
            // la pose voulue, puis le mélange avec celle du clip
            for (int i = 0; i < stance.Count; i++) { clip[i] = stance[i].bone.localRotation; stance[i].bone.localRotation = stance[i].rest; }
            var hipsClip = hips.localPosition; hips.localPosition = hipsRest;
            float breath = Mathf.Sin(Time.time * 1.6f);
            var right = transform.right; var up = Vector3.up; var fwd = transform.forward;
            if (chestBone) chestBone.rotation = Quaternion.AngleAxis(-0.7f * breath, right) * chestBone.rotation;
            if (head) head.rotation = Quaternion.AngleAxis(0.6f * breath, right) * Quaternion.AngleAxis((Mathf.PerlinNoise(Time.time * 0.13f, seed) - 0.5f) * 7f, up) * head.rotation;
            Hang(lArm, lFore, lHand, -right, up, fwd, breath);
            Hang(rArm, rFore, rHand, right, up, fwd, breath);
            for (int i = 0; i < stance.Count; i++) stance[i].bone.localRotation = Quaternion.Slerp(clip[i], stance[i].bone.localRotation, w);
            hips.localPosition = Vector3.Lerp(hipsClip, hipsRest, w);
        }

        readonly Quaternion[] clip = new Quaternion[128];

        /// <summary>Un bras qui pend : le coude à peine plié, la main un peu devant la cuisse.</summary>
        static void Hang(Transform arm, Transform fore, Transform hand, Vector3 outward, Vector3 up, Vector3 fwd, float breath)
        {
            Aim(arm, fore, -up + outward * (0.20f + 0.006f * breath) - fwd * 0.04f);
            Aim(fore, hand, -up + outward * 0.06f + fwd * 0.20f);
        }

        static void Aim(Transform bone, Transform tip, Vector3 dir) =>
            bone.rotation = Quaternion.FromToRotation(tip.position - bone.position, dir) * bone.rotation;

        static Transform Bone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var d = transform.position - lastPos; d.y = 0f;
            lastPos = transform.position;
            speed = Mathf.Lerp(speed, d.magnitude / dt, 1f - Mathf.Exp(-dt * 10f));

            if (brain) Poses(dt);

            if (!animator) return;
            if (lie > 0.02f) { animator.speed = 0f; return; }   // couché : figé
            float rate = speed < 0.05f ? (brain ? idleRate : 0f) : speed / Mathf.Clamp(speed, walkRef, runRef);
            animator.speed = Mathf.Max(idleRate, rate);
        }

        void Poses(float dt)
        {
            var s = brain.Current;
            if (first || s != last) { stateT = 0f; first = false; if (s == EnemyBrain.State.Dormant) lie = 1f; }
            last = s;
            stateT += dt;

            float lieTarget = s is EnemyBrain.State.Dead or EnemyBrain.State.Dormant ? 1f : 0f;
            // tombe vite, se relève lentement (l'état « Rising » dure 1,6 s)
            float rate = lieTarget > lie ? 2.4f : s == EnemyBrain.State.Rising ? 0.75f : 2f;
            lie = Mathf.MoveTowards(lie, lieTarget, dt * rate);

            float leanTarget = 0f;
            if (s == EnemyBrain.State.Attack)
                leanTarget = stateT < 0.3f ? -12f : stateT < 0.6f ? 28f : 0f;   // il se cambre, puis s'abat
            else if (s == EnemyBrain.State.Stagger)
                leanTarget = stateT < 0.35f ? -22f : 0f;                         // il encaisse et recule
            else if (brain.Lunging)
                leanTarget = 14f;                                               // il fonce, penché en avant
            lean = Mathf.MoveTowards(lean, leanTarget, dt * 160f);

            if (pivot)
            {
                float e = lie * lie * (3f - 2f * lie);
                // couché sur le dos, pivot aux pieds ; légèrement soulevé pour ne pas traverser le sol
                pivot.localRotation = Quaternion.Euler(-88f * e + lean * (1f - e), 0f, 0f);
                pivot.localPosition = new Vector3(0f, 0.14f * e, 0f);
            }
            // debout, le tronc arrête les balles et le héros ; couché, ce sont les os qui comptent
            // (il ne redevient solide qu'une fois le héros écarté : jamais l'un dans l'autre)
            if (torso) torso.enabled = lie < 0.5f && (torso.enabled || !HeroWithin(0.75f));
            if (lie > 0.02f) LetHeroPass();
        }

        /// <summary>
        /// À terre, son corps ne gêne pas le héros : tombé devant une porte, il l'enfermerait.
        /// Les balles et les coups le touchent toujours. Répété tant que le héros est près :
        /// Unity oublie cette exception quand un des deux est désactivé un instant (téléportation).
        /// </summary>
        void LetHeroPass()
        {
            if (bones == null || !HeroWithin(4f)) return;
            var hero = GameManager.Instance.Player.GetComponent<CharacterController>();
            if (!hero || !hero.enabled) return;
            foreach (var b in bones) if (b && b.enabled && b.gameObject.activeInHierarchy) Physics.IgnoreCollision(hero, b, true);
        }

        // --- gestes, après l'Animator --------------------------------------------------------

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!brain) { Stand(dt); return; }
            if (!head) return;
            if (dt <= 0f) return;
            var s = brain.Current;
            float t = Time.time + seed;
            var up = Vector3.up; var right = transform.right; var fwd = transform.forward;
            bool hunting = s is EnemyBrain.State.Chase or EnemyBrain.State.Attack;

            Twitch(dt, s, hunting);

            if (lie > 0.02f)
            {
                // à terre : de brefs spasmes, seulement s'il n'est pas mort pour de bon et que le héros approche
                if (twW > 0.001f && brain.Feigning && HeroWithin(7f))
                {
                    head.rotation = Quaternion.AngleAxis(twAngles.y * twW, up) * Quaternion.AngleAxis(twAngles.z * twW, fwd) * head.rotation;
                    Aim(rArm, rFore, rHand, (up * 0.6f + right * 0.8f + fwd * Mathf.Sign(twAngles.x) * 0.4f), twW * 0.5f);
                }
                hunchW = reachW = screechW = lookW = 0f;
                return;
            }

            hunchW = Mathf.MoveTowards(hunchW, hunting ? 1f : s == EnemyBrain.State.Investigate ? 0.6f : s == EnemyBrain.State.Stagger ? 0.2f : 0.35f, dt * 2.5f);
            reachW = Mathf.MoveTowards(reachW, s == EnemyBrain.State.Chase && !brain.Screeching ? (brain.Lunging ? 1f : reach) : 0f, dt * 3f);
            screechW = Mathf.MoveTowards(screechW, brain.Screeching ? 1f : 0f, dt * 7f);

            // 1. le dos : voûté en chasse, cambré pour hurler, un lent roulis au repos
            float bend = hunch * hunchW - screechW * (hunch * hunchW + 22f);
            float roll = Mathf.Sin(t * 0.55f) * 5f * (1f - hunchW);
            if (spine1) spine1.rotation = Quaternion.AngleAxis(bend * 0.5f, right) * Quaternion.AngleAxis(roll, fwd) * spine1.rotation;
            if (spine2) spine2.rotation = Quaternion.AngleAxis(bend * 0.5f, right) * spine2.rotation;

            // 2. les bras
            if (s == EnemyBrain.State.Attack)
            {
                float a = brain.StateTime;
                Vector3 dir; float w;
                if (a < 0.3f) { dir = up * 1.2f + fwd * 0.45f; w = Mathf.Clamp01(a / 0.12f); }          // levés au-dessus de la tête
                else if (a < 0.6f) { dir = fwd - up * 0.6f; w = 1f; }                                    // abattus
                else { dir = fwd - up * 0.3f; w = Mathf.Clamp01(1f - (a - 0.6f) / 0.4f); }
                Aim(lArm, lFore, lHand, dir - right * 0.15f, w);
                Aim(rArm, rFore, rHand, dir + right * 0.15f, w);
            }
            else if (screechW > 0.01f)
            {
                // il hurle, bras écartés
                Aim(lArm, lFore, lHand, -right + up * 0.35f + fwd * 0.25f, screechW);
                Aim(rArm, rFore, rHand, right + up * 0.35f + fwd * 0.25f, screechW);
            }
            else if (reachW > 0.01f)
            {
                // bras tendus vers le héros, qui ballottent
                Aim(lArm, lFore, lHand, fwd - right * 0.12f + up * (0.05f + 0.12f * Mathf.Sin(t * 5.1f)), reachW);
                Aim(rArm, rFore, rHand, fwd + right * 0.12f + up * (0.05f + 0.12f * Mathf.Sin(t * 4.3f + 1.7f)), reachW);
            }

            // 3. la tête : elle fixe ce qu'il chasse ; au repos, elle dodeline
            bool looks = brain.LookAt(out var point);
            lookW = Mathf.MoveTowards(lookW, looks && !brain.Screeching ? 1f : 0f, dt * 4f);
            if (lookW > 0.001f)
            {
                var face = Quaternion.AngleAxis(bend, right) * fwd;
                var q = Quaternion.FromToRotation(face, point - head.position);
                q.ToAngleAxis(out float ang, out var axis);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang, -70f, 70f) * lookW;
                if (neck) neck.rotation = Quaternion.AngleAxis(ang * 0.4f, axis) * neck.rotation;
                head.rotation = Quaternion.AngleAxis(ang * (neck ? 0.6f : 1f), axis) * head.rotation;
            }
            float loll = Mathf.Sin(t * 0.4f) * 14f * (1f - lookW) * (1f - screechW);
            head.rotation = Quaternion.AngleAxis(loll, fwd) * Quaternion.AngleAxis(-38f * screechW, right) * head.rotation;

            // 4. secousses brusques
            if (twW > 0.001f)
                head.rotation = Quaternion.AngleAxis(twAngles.y * twW, up) * Quaternion.AngleAxis(twAngles.z * twW, fwd)
                              * Quaternion.AngleAxis(twAngles.x * twW, right) * head.rotation;
        }

        /// <summary>Une secousse de temps en temps : elle part d'un coup, tient un instant, revient.</summary>
        void Twitch(float dt, EnemyBrain.State s, bool hunting)
        {
            if (twitch <= 0f) { twW = 0f; return; }
            twT -= dt;
            if (twT <= 0f)
            {
                bool down = lie > 0.02f;
                twT = (down ? Random.Range(0.7f, 2.6f) : hunting ? Random.Range(0.9f, 2.4f) : Random.Range(1.6f, 4.5f)) / Mathf.Max(0.25f, twitch);
                twHold = Random.Range(0.08f, 0.3f);
                twAngles = new Vector3(Random.Range(-22f, 22f), Random.Range(-35f, 35f), Random.Range(-32f, 32f)) * twitch;
            }
            twHold -= dt;
            twW = twHold > 0f ? Mathf.MoveTowards(twW, 1f, dt * 22f) : Mathf.MoveTowards(twW, 0f, dt * 3.5f);
        }

        bool HeroWithin(float r)
        {
            var gm = GameManager.Instance;
            var p = gm ? gm.Player : null;
            return p && (p.transform.position - transform.position).sqrMagnitude < r * r;
        }

        /// <summary>Oriente un membre (os, os suivant, bout) vers une direction, en repère monde.</summary>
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
