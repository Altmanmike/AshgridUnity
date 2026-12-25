using UnityEngine;
using UnityEngine.AI;

namespace Ashgrid
{
    /// <summary>
    /// Grillé ou Rampeur. Le Grillé voit (de loin si la lampe le vise) et entend ; le Rampeur est aveugle
    /// et chasse au bruit. Ils reculent sous les balles ; certains Grillés se relèvent, sauf tir à la tête.
    /// Paramètres d'Animator lus s'ils existent : Speed (float), Attack, Hit, Die, Rise (triggers), Down (bool).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyBrain : MonoBehaviour, IDamageable
    {
        public enum State { Idle, Investigate, Chase, Attack, Search, Stagger, Dead, Dormant, Rising, Special }

        public EnemyArchetype archetype;
        [Tooltip("Fait le mort jusqu'à ce qu'on le réveille (morgue, salle commune).")]
        public bool dormant;
        [Tooltip("Hauteur des yeux (m).")]
        public float eyeHeight = 1.6f;
        public LayerMask sightBlockers = ~0;
        public float wanderRadius = 4f;
        public string saveId;

        [Header("Sons")]
        public AudioSource voice;
        public AudioClip[] idleClips, chaseClips, hurtClips;
        public AudioClip alertClip, attackClip, dieClip;

        public State Current { get; private set; } = State.Idle;
        public float Hp { get; private set; }
        public float MaxHp => archetype ? archetype.hp : 1f;
        /// <summary>Protégé (relais du boss) : les coups n'ont aucun effet.</summary>
        public bool Shielded { get; set; }
        /// <summary>Multiplie sa vitesse de poursuite (rage d'un boss).</summary>
        public float SpeedFactor { get; set; } = 1f;
        /// <summary>Un coup vient d'être arrêté par la protection.</summary>
        public event System.Action Blocked;
        public string DeadFlag => deadFlag;

        NavMeshAgent agent;
        Animator anim;
        Player player;
        Vector3 home, target, wander;
        float stateT, lostT, coolT, voiceT, staggerPts, riseAt = -1f;
        float lungeT, lungeCool, screechT, seed;
        Vector3 knock;
        bool noticed, struck, rose, canRise;
        string deadFlag;
        bool longDead, bled;
        BloodPool blood;
        /// <summary>Le sang qui coule de lui, une fois vraiment mort. Rien tant qu'il doit se relever.</summary>
        public BloodPool Blood => blood;

        // --- les lourds (boss, veilleuse) : on doit pouvoir tourner autour d'eux ---
        /// <summary>Après un coup, il reprend son souffle : il n'avance plus et se retourne lentement. C'est le moment de le contourner.</summary>
        public bool Resting => restT > 0f;
        float restT;
        const float HeavyRest = 2.2f, HeavyTurn = 80f, HeavyRestTurn = 55f, HeavyNear = 3.5f, HeavyReach = 50f;
        /// <summary>Un lourd ne dépasse jamais cette vitesse : le héros, qui court à 4,6 m/s, peut toujours le distancer.</summary>
        const float HeavyTop = 4f;

        float Off(Vector3 p) { var d = p - transform.position; d.y = 0f; return d.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(transform.forward, d); }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DieId = Animator.StringToHash("Die");
        static readonly int RiseId = Animator.StringToHash("Rise");
        static readonly int DownId = Animator.StringToHash("Down");

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            anim = GetComponentInChildren<Animator>();
            home = transform.position;
            deadFlag = PersistentId.For(this, "mort:", saveId);
            if (!archetype) archetype = ScriptableObject.CreateInstance<EnemyArchetype>();
            Hp = archetype.hp;
            canRise = Random.value < archetype.riseChance;
            voiceT = Random.Range(1f, 5f);
            seed = Random.Range(0f, 100f);
        }

        // --- lu par CharacterAnimation (gestes) ----------------------------------------

        /// <summary>Temps passé dans l'état courant (s).</summary>
        public float StateTime => stateT;
        /// <summary>Il se rue sur le héros.</summary>
        public bool Lunging => lungeT > 0f || (Current == State.Special && specialSpeed > 0f);
        /// <summary>Il vient de repérer le héros et hurle avant de charger.</summary>
        public bool Screeching => screechT > 0f || (Current == State.Special && specialSpeed <= 0f);
        /// <summary>À terre mais pas mort pour de bon (il fait le mort, ou va se relever).</summary>
        public bool Feigning => Current == State.Dormant || (Current == State.Dead && riseAt >= 0f);
        /// <summary>Ce qu'il fixe du regard, s'il fixe quelque chose.</summary>
        public bool LookAt(out Vector3 point)
        {
            point = default;
            if ((Current is State.Chase or State.Attack or State.Rising or State.Stagger or State.Special) && player) { point = player.ChestPosition; return true; }
            if (Current == State.Investigate) { point = target + Vector3.up * 1.2f; return true; }
            return false;
        }

        /// <summary>Les monstres présents (pour l'ambiance sonore : tension).</summary>
        public static readonly System.Collections.Generic.List<EnemyBrain> All = new();
        /// <summary>Un monstre vient de remarquer le héros.</summary>
        public static event System.Action<EnemyBrain> Spotted;

        void OnEnable() { Noise.Emitted += Hear; All.Add(this); }
        void OnDisable() { Noise.Emitted -= Hear; All.Remove(this); }

        void Start()
        {
            var gm = GameManager.Instance;
            // le héros ne s'inscrit qu'à son propre Start : selon l'ordre des Start, gm.Player peut être encore vide
            player = gm && gm.Player ? gm.Player : FindAnyObjectByType<Player>();
            if (gm) { gm.Flags.Changed += OnFlags; OnFlags(null, true); }
            if (dormant && Current != State.Dead) Enter(State.Dormant);
        }

        void OnDestroy() { var gm = GameManager.Instance; if (gm) gm.Flags.Changed -= OnFlags; }

        void OnFlags(string f, bool on)
        {
            if (f != null && f != deadFlag) return;
            if (GameManager.Instance.Flags.Has(deadFlag) && Current != State.Dead) { canRise = false; Die(false, silent: true); }
        }

        // --- sens ---------------------------------------------------------------

        Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        static readonly RaycastHit[] lineHits = new RaycastHit[16];

        bool LineTo(Vector3 to)
        {
            return Clear(Eye, to);
        }

        /// <summary>Le premier obstacle entre deux points, qui n'est ni son propre corps (zones de touche sur les os) ni le héros.</summary>
        bool Clear(Vector3 from, Vector3 to)
        {
            var d = to - from; float len = d.magnitude;
            if (len < 1e-3f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, lineHits, len, sightBlockers, QueryTriggerInteraction.Ignore);
            Transform first = null; float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = lineHits[i];
                if (h.transform.IsChildOf(transform) || h.distance >= best) continue;
                best = h.distance; first = h.transform;
            }
            if (!first) return true;
            return player && first.IsChildOf(player.transform);
        }

        /// <summary>
        /// Ses bras peuvent atteindre le héros : ni porte ni mur entre eux. Mesuré à hauteur de buste, au-dessus des meubles bas,
        /// et dans les deux sens : un rayon qui part de l'intérieur d'une porte ne la voit pas.
        /// </summary>
        public bool CanTouch()
        {
            if (!player) return false;
            var a = transform.position + Vector3.up * 1.3f; var b = player.transform.position + Vector3.up * 1.3f;
            return Clear(a, b) && Clear(b, a);
        }

        const float LoudNoise = 14f;
        UnityEngine.AI.NavMeshPath soundPath;

        /// <summary>Le bruit a-t-il un passage jusqu'à lui (couloir, porte ouverte), sans trop de détour ? Une porte fermée coupe le chemin.</summary>
        bool SoundGetsAround(Vector3 pos, float reach)
        {
            soundPath ??= new UnityEngine.AI.NavMeshPath();
            if (!NavMesh.SamplePosition(pos, out var a, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(transform.position, out var b, 1f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, soundPath) || soundPath.status != NavMeshPathStatus.PathComplete) return false;
            float len = 0f;
            var c = soundPath.corners;
            for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len <= reach;
        }

        bool SeesPlayer(out float dist)
        {
            dist = float.MaxValue;
            if (!player || player.IsDead || archetype.Blind) return false;
            var to = player.ChestPosition - Eye;
            dist = to.magnitude;
            bool lit = player.Lamp && player.Lamp.PointsAt(Eye);
            float range = lit ? archetype.sightLit : archetype.sight;
            if (dist > range) return false;
            var flat = new Vector3(to.x, 0f, to.z);
            bool inFov = Vector3.Angle(transform.forward, flat) < archetype.fieldOfView * 0.5f;
            return (inFov || dist < 2.2f) && LineTo(player.ChestPosition) && Clear(player.ChestPosition, Eye);
        }

        void Hear(Vector3 pos, float radius, GameObject source)
        {
            if (Current is State.Dead or State.Dormant or State.Rising or State.Special) return;
            float r = radius * archetype.hearing;
            // les murs étouffent
            bool muffled = !LineTo(pos + Vector3.up * 0.5f);
            if (muffled) r *= 0.45f;
            if ((pos - transform.position).sqrMagnitude > r * r) return;
            // des pas, même en courant, ne traversent ni un mur ni une porte fermée : seul un gros bruit (tir, choc) le peut
            if (muffled && radius < LoudNoise && !SoundGetsAround(pos, r * 1.6f)) return;
            target = pos;
            lostT = 0f;
            if (Current is State.Idle or State.Search)
            {
                if (archetype.Blind) { Notice(); Enter(State.Chase); }
                else Enter(State.Investigate);
            }
        }

        void Notice()
        {
            if (noticed) return;
            noticed = true;
            Say(alertClip, 1f);
            Spotted?.Invoke(this);
            // de loin, il s'arrête pour hurler, puis il charge
            if (archetype.screech > 0f && player && Vector3.Distance(player.transform.position, transform.position) > 3.5f)
                screechT = archetype.screech;
        }

        // --- états ---------------------------------------------------------------

        void Enter(State s)
        {
            Current = s;
            stateT = 0f;
            if (agent.isOnNavMesh) agent.isStopped = s is State.Attack or State.Stagger or State.Dead or State.Dormant or State.Rising or State.Idle or State.Special;
            SetBool(DownId, s is State.Dead or State.Dormant);
        }

        void Update()
        {
            if (!player && GameManager.Instance) player = GameManager.Instance.Player;
            stateT += Time.deltaTime;
            coolT -= Time.deltaTime;
            lungeT -= Time.deltaTime;
            lungeCool -= Time.deltaTime;
            screechT -= Time.deltaTime;
            restT -= Time.deltaTime;
            agent.updateRotation = true;
            if (Current == State.Dead) { DeadUpdate(); Animate(0f); return; }
            if (Current == State.Dormant) return;
            if (Current == State.Special) { Animate(specialSpeed); return; }   // mené par BossAttack
            if (Current == State.Rising) { if (stateT > 1.6f) Enter(State.Chase); return; }

            float dist = float.MaxValue;
            if (SeesPlayer(out dist))
            {
                Notice();
                target = player.transform.position;
                lostT = 0f;
                if (Current is not State.Attack and not State.Stagger) Enter(State.Chase);
            }
            else if (player)
            {
                dist = Vector3.Distance(transform.position, player.transform.position);
                // aveugle : le toucher, tout près
                if (archetype.Blind && dist < 1.6f && !player.IsDead && CanTouch()) { target = player.transform.position; if (Current != State.Attack) Enter(State.Chase); }
                if (Current == State.Chase && (lostT += Time.deltaTime) > (archetype.Blind ? 7f : 6f)) Enter(State.Search);
            }

            float speed = 0f;
            switch (Current)
            {
                case State.Stagger:
                    // un coup lourd le repousse
                    if (knock != Vector3.zero && stateT < 0.3f && agent.isOnNavMesh) agent.Move(knock * Time.deltaTime);
                    if (stateT > 0.85f) { knock = Vector3.zero; Enter(State.Chase); }
                    break;
                case State.Attack:
                    AttackUpdate(dist);
                    break;
                case State.Chase:
                    if (screechT > 0f)
                    {
                        // il hurle, face au héros, avant de charger
                        if (agent.isOnNavMesh) agent.isStopped = true;
                        if (player) Face(player.transform.position);
                        break;
                    }
                    if (archetype.heavy && player && dist < HeavyNear)
                    {
                        agent.updateRotation = false;
                        Face(player.transform.position, Resting ? HeavyRestTurn : HeavyTurn);
                    }
                    if (Resting)
                    {
                        if (agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
                        break;
                    }
                    // allure par à-coups ; tout près, et s'il sait où est le héros, il se rue
                    speed = archetype.chase * (1f + archetype.surge * (Mathf.PerlinNoise(Time.time * 0.9f, seed) - 0.5f) * 2f);
                    if (lungeT <= 0f && lungeCool <= 0f && lostT < 0.3f && player && !player.IsDead
                        && dist < archetype.lungeRange && dist > archetype.attackRange + 0.3f)
                    {
                        lungeT = 0.85f;
                        lungeCool = Random.Range(3f, 5.5f);
                        if (chaseClips != null && chaseClips.Length > 0) Say(chaseClips[Random.Range(0, chaseClips.Length)], 1f);
                    }
                    if (lungeT > 0f) speed = archetype.chase * archetype.lunge;
                    speed *= SpeedFactor;
                    if (archetype.heavy) speed = Mathf.Min(speed, HeavyTop);
                    Go(target, speed);
                    // un lourd s'arrête à portée de bras au lieu de se coller, et ne frappe que devant lui
                    if (archetype.heavy && player && dist < archetype.attackRange * 0.85f && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
                    if (archetype.heavy && player && Off(player.transform.position) > HeavyReach) break;
                    if (dist < archetype.attackRange && coolT <= 0f && player && !player.IsDead && CanTouch()) { Enter(State.Attack); struck = false; }
                    else if (Arrived(0.6f) && dist > 2f) Enter(State.Search);
                    break;
                case State.Investigate:
                    speed = archetype.speed;
                    Go(target, speed);
                    if (Arrived(0.8f)) Enter(State.Search);
                    break;
                case State.Search:
                    speed = archetype.speed * 0.7f;
                    if (stateT > 4f || wander == Vector3.zero) { stateT = 0f; wander = Near(target == Vector3.zero ? home : target, wanderRadius); }
                    Go(wander, speed);
                    if ((lostT += Time.deltaTime) > 18f) { lostT = 0f; Enter(State.Idle); }
                    break;
                case State.Idle:
                    if (stateT > 6f && Random.value < Time.deltaTime * 0.2f) { wander = Near(home, wanderRadius); Enter(State.Search); }
                    break;
            }
            Voice();
            Animate(agent.isOnNavMesh ? agent.velocity.magnitude : 0f);
        }

        void AttackUpdate(float dist)
        {
            if (player && (!archetype.heavy || stateT < 0.15f)) Face(player.transform.position, archetype.heavy ? HeavyTurn : 360f);
            if (stateT < 0.1f) { SetTrigger(AttackId); Say(attackClip, 1f); }
            // il se jette dans le coup
            if (!archetype.heavy && stateT > 0.25f && stateT < 0.45f && agent.isOnNavMesh) agent.Move(transform.forward * (2.2f * Time.deltaTime));
            // le coup porte quand les bras retombent
            if (!struck && stateT > 0.42f)
            {
                struck = true;
                // un lourd a l'allonge plus courte : qui marche autour de lui pendant qu'il arme son bras y échappe
                if (player && dist < archetype.attackRange + (archetype.heavy ? 0.1f : 0.4f) && player.Health && CanTouch() && (!archetype.heavy || Off(player.transform.position) < HeavyReach))
                {
                    if (archetype.heavy && player.Motor) player.Motor.Knock(player.transform.position - transform.position, 4.5f);   // le coup écarte le héros
                    player.Health.TakeDamage(new DamageInfo { amount = archetype.damage * GameSettings.EnemyDamage, kind = DamageKind.Melee, point = player.ChestPosition, direction = transform.forward, source = gameObject });
                }
            }
            if (stateT > 1.05f) { coolT = archetype.attackCooldown; if (archetype.heavy) restT = HeavyRest / Mathf.Max(1f, SpeedFactor); Enter(State.Chase); }
        }

        // --- attaque propre à un boss (BossAttack la conduit) ---------------------------------

        float specialSpeed, hop, baseOffset;

        /// <summary>Cède la main à l'attaque spéciale. Seulement pendant une poursuite.</summary>
        public bool BeginSpecial()
        {
            if (Current != State.Chase || !agent.isOnNavMesh) return false;
            lungeT = screechT = restT = 0f; specialSpeed = 0f;
            Enter(State.Special);
            return true;
        }

        /// <summary>Reprend la poursuite après « recover » secondes à découvert.</summary>
        public void EndSpecial(float recover)
        {
            if (Current != State.Special) return;
            specialSpeed = 0f; knock = Vector3.zero;
            lostT = 0f;
            if (player) target = player.transform.position;
            Enter(State.Stagger);
            stateT = 0.85f - recover;
        }

        /// <summary>Avance sans chemin, arrêté par les murs et les meubles. Rend la distance vraiment parcourue.</summary>
        public float Push(Vector3 delta, float speed)
        {
            specialSpeed = speed;
            if (!agent.isOnNavMesh) return 0f;
            var before = agent.nextPosition;
            agent.Move(delta);
            var d = agent.nextPosition - before; d.y = 0f;
            return d.magnitude;
        }

        /// <summary>Hauteur au-dessus du sol pendant un bond (m).</summary>
        public float Hop
        {
            get => hop;
            set
            {
                if (Mathf.Approximately(hop, value)) return;
                if (hop <= 0f) baseOffset = agent.baseOffset;
                hop = Mathf.Max(0f, value);
                agent.baseOffset = baseOffset + hop / Mathf.Max(0.01f, transform.lossyScale.y);
            }
        }

        public void Turn(Vector3 dir, float degreesPerSecond)
        {
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degreesPerSecond * Time.deltaTime);
        }

        /// <summary>Rien entre ses yeux et ce point (le héros n'est pas un obstacle).</summary>
        public bool ClearLine(Vector3 point) => LineTo(point);

        void Go(Vector3 p, float speed)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = speed;
            if ((agent.destination - p).sqrMagnitude > 0.25f) agent.SetDestination(p);
        }

        bool Arrived(float within) => agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance < within;

        Vector3 Near(Vector3 around, float r)
        {
            for (int i = 0; i < 6; i++)
            {
                var p = around + new Vector3(Random.Range(-r, r), 0f, Random.Range(-r, r));
                if (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) return hit.position;
            }
            return home;
        }

        void Face(Vector3 p, float degreesPerSecond = 360f)
        {
            var d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degreesPerSecond * Time.deltaTime);
        }

        void Voice()
        {
            if ((voiceT -= Time.deltaTime) > 0f) return;
            bool chasing = Current == State.Chase;
            voiceT = (archetype.Blind ? (chasing ? 0.7f : 1.5f) : (chasing ? 2.5f : 5f)) + Random.Range(0f, archetype.Blind ? 1.5f : 4f);
            var set = chasing ? chaseClips : idleClips;
            if (set != null && set.Length > 0) Say(set[Random.Range(0, set.Length)], 0.8f);
        }

        // --- dégâts ------------------------------------------------------------

        public void TakeDamage(in DamageInfo info)
        {
            if (Current is State.Dead) return;
            if (Current is State.Dormant) Wake();
            if (Shielded) { Blocked?.Invoke(); return; }
            Hp -= info.amount / GameSettings.EnemyToughness;
            if (hurtClips != null && hurtClips.Length > 0) Say(hurtClips[Random.Range(0, hurtClips.Length)], 0.9f);
            Notice();
            if (player) target = player.transform.position;
            lostT = 0f;
            if (Hp <= 0f) { Die(info.part == BodyPart.Head); return; }
            // une gerbe reçue de près (au moins la moitié des plombs) bouscule comme un coup de barre, en plus fort
            bool blast = info.kind == DamageKind.Shell && info.amount >= 28f;
            if ((info.kind == DamageKind.Blunt || blast) && !archetype.heavy && archetype.staggerPoints < 50f)
            {
                // pied-de-biche : il chancelle à chaque coup et recule d'un pas
                staggerPts = 0f;
                Enter(State.Stagger);
                if (archetype.Blind) stateT = 0.2f;
                var d = info.direction; d.y = 0f;
                knock = d.sqrMagnitude > 1e-4f ? d.normalized * (blast ? 3.6f : 2.2f) : Vector3.zero;
                SetTrigger(HitId);
                return;
            }
            if (archetype.Blind && !archetype.heavy)
            {
                Enter(State.Stagger); stateT = 0.35f;   // recul court
            }
            else
            {
                staggerPts += info.part == BodyPart.Head ? 2f : info.part == BodyPart.Legs ? 1.5f : 1f;
                if (info.kind == DamageKind.Blunt) staggerPts += 1f;
                if (blast) staggerPts += 2f;   // deux coups de près font chanceler le Brancardier, même en pleine charge
                if (staggerPts >= archetype.staggerPoints)
                {
                    staggerPts = 0f;
                    Enter(State.Stagger);
                    if (info.part == BodyPart.Legs) stateT = -0.55f;   // plus long : il tombe à genoux
                    SetTrigger(HitId);
                }
                else if (Current is not State.Attack and not State.Special && !(archetype.heavy && Current == State.Stagger)) Enter(State.Chase);
            }
        }

        void Die(bool head, bool silent = false)
        {
            if (hop > 0f) { transform.position += Vector3.down * hop; Hop = 0f; }   // tué en plein bond : il retombe
            Enter(State.Dead);
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
            SetTrigger(DieId);
            if (!silent) Say(dieClip, 1f);
            longDead = silent;
            if (head) canRise = false;
            riseAt = canRise && !rose ? Random.Range(7f, 13f) : -1f;
            if (riseAt < 0f && GameManager.Instance) GameManager.Instance.Flags.Set(deadFlag);
        }

        /// <summary>Le corps vient de toucher le sol : le sang commence à couler sous le buste.</summary>
        void Bleed()
        {
            bled = true;
            var wound = transform.position;
            foreach (var h in GetComponentsInChildren<Hitbox>(true))
                if (h.part == BodyPart.Head) { wound = Vector3.Lerp(wound, h.transform.position, 0.72f); break; }   // entre les pieds et la tête : la poitrine
            blood = BloodPool.Under(transform, wound, GetComponent<Boss>() ? 2.3f : 1.5f, longDead);
        }

        void DeadUpdate()
        {
            if (riseAt < 0f && !bled && stateT > 0.6f) Bleed();   // seulement s'il est mort pour de bon
            if (riseAt < 0f || stateT < riseAt || !player) return;
            // il n'était pas mort : il se relève quand on s'éloigne un peu
            if (Vector3.Distance(player.transform.position, transform.position) < 2f) return;
            rose = true; canRise = false;
            Hp = archetype.hp * archetype.riseHp;
            agent.enabled = true;
            target = player.transform.position;
            noticed = false; Notice();
            SetTrigger(RiseId);
            Enter(State.Rising);
        }

        /// <summary>Le Grillé qui faisait le mort se relève (objet pris, bruit tout près).</summary>
        /// <summary>Il part d'un pas tranquille vers cet endroit (la veilleuse qu'un lit appelle). En chemin, il voit et entend comme d'habitude.</summary>
        public void Send(Vector3 where)
        {
            if (Current is State.Dead or State.Dormant or State.Rising or State.Chase or State.Attack) return;
            target = where; lostT = 0f;
            Enter(State.Investigate);
        }

        public void Wake()
        {
            if (Current != State.Dormant) return;
            dormant = false;
            if (player) target = player.transform.position;
            SetTrigger(RiseId);
            Say(alertClip, 1f);
            Enter(State.Rising);
        }

        // --- animation et sons ------------------------------------------------

        void Animate(float speed) { if (anim && HasParam(SpeedId)) anim.SetFloat(SpeedId, speed, 0.1f, Time.deltaTime); }
        void SetTrigger(int id) { if (anim && HasParam(id)) anim.SetTrigger(id); }
        void SetBool(int id, bool v) { if (anim && HasParam(id)) anim.SetBool(id, v); }

        bool HasParam(int id)
        {
            if (!anim.runtimeAnimatorController) return false;
            foreach (var p in anim.parameters) if (p.nameHash == id) return true;
            return false;
        }

        void Say(AudioClip c, float vol) { if (c && voice) voice.PlayOneShot(c, vol); }

        void OnDrawGizmosSelected()
        {
            if (!archetype) return;
            Gizmos.color = new Color(1f, 0.7f, 0.1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, archetype.sight);
            Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, archetype.sightLit);
        }
    }
}
