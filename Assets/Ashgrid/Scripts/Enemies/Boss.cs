using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>
    /// Boss de fin de zone, par-dessus <see cref="EnemyBrain"/> : il se relève quand le héros entre dans son arène,
    /// les portes se bloquent, il enrage à mi-vie, et laisse une récompense en mourant.
    /// Avec des relais, il est protégé tant qu'il en reste un actif.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain))]
    public class Boss : MonoBehaviour
    {
        public string title = "Boss";
        [Tooltip("L'arène, en coordonnées du monde : y entrer réveille le boss et bloque les portes.")]
        public Bounds arena;
        [Tooltip("L'arène tournée autour de son centre (degrés), pour une aile en biais.")]
        public float arenaYaw;
        [Tooltip("Il ne se lève que si ce drapeau est posé (vide : dès qu'on entre).")]
        public string wakeFlag;
        public Door[] seals;
        [Tooltip("Objet désactivé dans la scène, qui apparaît à la mort du boss.")]
        public GameObject reward;

        [Header("Rage")]
        [Range(0, 1)] public float enrageAt = 0.5f;
        public float enrageSpeed = 1.25f;
        [TextArea] public string enrageMessage;
        public UnityEvent onEnraged = new();

        [Header("Protection")]
        public ShieldRelay[] relays;
        [Tooltip("Secondes sans protection quand tous les relais sont coupés.")]
        public float vulnerableTime = 16f;
        [Tooltip("Secondes avant qu'un relais coupé seul se réarme.")]
        public float partialTime = 25f;
        public Light shieldGlow;
        public AudioClip blockClip;

        /// <summary>Le boss que le héros affronte en ce moment (pour la barre de vie).</summary>
        public static Boss Active { get; private set; }
        public bool Defeated { get; private set; }
        /// <summary>Sous le seuil de rage : ses attaques reviennent plus vite.</summary>
        public bool Enraged => enraged;
        public bool Shielded => brain && brain.Shielded;
        public float Health01 => brain ? Mathf.Clamp01(brain.Hp / brain.MaxHp) : 0f;

        EnemyBrain brain;
        bool enraged, open;
        float relayT, hintT;

        void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            brain.Blocked += OnBlocked;
            if (reward) reward.SetActive(false);
            if (!GetComponent<BossAttack>()) gameObject.AddComponent<BossAttack>();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            gm.Flags.Changed += OnFlags;
            OnFlags(null, true);
        }

        void OnDestroy()
        {
            if (GameManager.Instance) GameManager.Instance.Flags.Changed -= OnFlags;
            if (Active == this) Active = null;
        }

        void OnFlags(string f, bool on)
        {
            if (Defeated || !GameManager.Instance.Flags.Has(brain.DeadFlag)) return;
            Defeated = true;
            brain.Shielded = false;
            Seal(false);
            if (Active == this) Active = null;
            if (!reward) return;
            // la récompense tombe du côté du héros, pas sous le corps
            var p = GameManager.Instance.Player;
            var at = transform.position;
            var to = p ? p.transform.position - at : transform.forward; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) to = transform.forward;
            at += to.normalized * 1.1f;
            at = NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas) ? hit.position : transform.position;
            reward.transform.position = at + Vector3.up * 0.3f;
            reward.SetActive(true);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var p = gm ? gm.Player : null;
            if (Defeated || !p) return;
            Relays();
            bool inside = !p.IsDead && InArena(p.transform.position + Vector3.up, Active == this ? Leeway : 0f);
            if (inside && brain.Current == EnemyBrain.State.Dormant && (string.IsNullOrEmpty(wakeFlag) || gm.Flags.Has(wakeFlag))) brain.Wake();
            bool fighting = brain.Current is not (EnemyBrain.State.Dormant or EnemyBrain.State.Dead);
            if (fighting && inside) { Active = this; Seal(true); }
            else if (Active == this) { Active = null; Seal(false); }

            if (fighting && !enraged && Health01 <= enrageAt)
            {
                enraged = true;
                brain.SpeedFactor = enrageSpeed;
                if (brain.voice && brain.alertClip) brain.voice.PlayOneShot(brain.alertClip);
                gm.Say(enrageMessage, 3f);
                onEnraged?.Invoke();
            }
        }

        /// <summary>Combat engagé, un coup qui repousse le héros jusqu'à la porte ne l'interrompt pas (l'arène commence 1,45 m après elle).</summary>
        const float Leeway = 1.4f;

        public bool InArena(Vector3 point, float leeway = 0f)
        {
            var b = arena;
            b.Expand(new Vector3(leeway * 2f, 0f, leeway * 2f));
            return b.Contains(b.center + Quaternion.Euler(0f, -arenaYaw, 0f) * (point - b.center));
        }

        void Relays()
        {
            if (relays == null || relays.Length == 0) return;
            int live = 0;
            foreach (var r in relays) if (r.Live) live++;
            bool nowOpen = live == 0;
            if (nowOpen && !open) { relayT = 0f; GameManager.Instance.Say("La protection tombe. Maintenant !", 2.5f); }
            open = nowOpen;
            relayT = live == relays.Length ? 0f : relayT + Time.deltaTime;
            if (relayT > (open ? vulnerableTime : partialTime))
            {
                foreach (var r in relays) r.Set(true);
                relayT = 0f; open = false;
            }
            brain.Shielded = !open;
            if (shieldGlow) shieldGlow.enabled = brain.Shielded && brain.Current != EnemyBrain.State.Dormant;
        }

        void OnBlocked()
        {
            if (blockClip && brain.voice) brain.voice.PlayOneShot(blockClip);
            if (Time.time < hintT) return;
            hintT = Time.time + 6f;
            GameManager.Instance?.Say("Les coups glissent sur lui. Quelque chose l'alimente…", 3f);
        }

        void Seal(bool on)
        {
            if (seals == null) return;
            foreach (var d in seals)
            {
                if (!d || d.Sealed == on) continue;
                if (on) d.SetOpen(false);
                d.Sealed = on;
            }
        }
    }
}
