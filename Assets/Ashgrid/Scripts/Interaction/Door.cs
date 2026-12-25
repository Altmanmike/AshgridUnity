using UnityEngine;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>
    /// Porte battante ou coulissante. Peut attendre un objet (manivelle, badge reprogrammé),
    /// ou du courant dans une zone (portes automatiques, ascenseur).
    /// </summary>
    public class Door : Interactable
    {
        public enum Motion { Swing, Slide, Lift }

        [Header("Mouvement")]
        public Transform leaf;
        [Tooltip("Second battant (porte double) : il tourne dans l'autre sens.")]
        public Transform leafB;
        public Motion motion = Motion.Swing;
        [Tooltip("Degrés (battante) ou mètres (coulissante, rideau).")]
        public float amount = 100f;
        public Vector3 slideAxis = Vector3.right;
        public float duration = 0.9f;
        public bool startsOpen;

        [Header("Condition")]
        public ItemDefinition requiredItem;
        public bool consumeItem = true;
        [TextArea] public string lockedMessage = "C'est fermé.";
        [TextArea] public string unlockMessage;
        [Tooltip("Zone électrique nécessaire (vide : aucune).")]
        public string requiredPower;
        [TextArea] public string noPowerMessage = "Pas de courant.";
        public string saveId;
        [Tooltip("Drapeaux nécessaires (« pose:… », « code:… »). Tous doivent être présents.")]
        public string[] requiredFlags;
        [Tooltip("Dit quand il manque un drapeau. {0} = combien sont remplis, {1} = combien il en faut.")]
        [TextArea] public string flagMessage = "C'est verrouillé.";
        [Tooltip("S'ouvre toute seule quand le dernier drapeau arrive.")]
        public bool openWhenUnlocked;

        [Header("Sons et événements")]
        public AudioSource audioSource;
        public AudioClip openClip, closeClip, lockedClip, unlockClip;
        public float noise = 6f;
        public UnityEvent onUnlocked = new();

        public bool IsOpen { get; private set; }
        public bool Unlocked => !requiredItem || (GM && GM.Flags.Has(unlockFlag));

        /// <summary>Bloquée pendant un combat de boss.</summary>
        public bool Sealed { get; set; }

        int FlagsMet
        {
            get
            {
                int n = 0;
                if (requiredFlags != null && GM) foreach (var f in requiredFlags) if (GM.Flags.Has(f)) n++;
                return n;
            }
        }
        bool FlagsOk => requiredFlags == null || FlagsMet >= requiredFlags.Length;

        /// <summary>Quelque chose la retient encore : clé, courant, énigme (pour la carte).</summary>
        public bool Held => !IsOpen && (!Unlocked || !FlagsOk || !string.IsNullOrEmpty(requiredPower) && !PowerGrid.IsOn(requiredPower));

        /// <summary>
        /// Une porte battante s'ouvre toujours devant celui qui la pousse : +1 ou -1 selon le côté où se trouve ce point.
        /// À demander porte fermée.
        /// </summary>
        public float SideFrom(Vector3 from)
        {
            var rs = leaf.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return 1f;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var push = Vector3.Cross(leaf.up, b.center - leaf.position) * Mathf.Sign(amount);   // où part le battant dans le sens normal
            var away = b.center - from;
            push.y = away.y = 0f;
            return Vector3.Dot(push, away) >= 0f ? 1f : -1f;
        }

        float side = 1f;
        string sideFlag;
        string unlockFlag, openFlag;
        Vector3 closedPos;
        Quaternion closedRot, closedRotB;
        float t;
        UnityEngine.AI.NavMeshObstacle obstacle;

        void Awake()
        {
            if (!leaf) leaf = transform;
            closedPos = leaf.localPosition;
            closedRot = leaf.localRotation;
            if (leafB) closedRotB = leafB.localRotation;
            unlockFlag = PersistentId.For(this, "deverrouille:", saveId);
            openFlag = PersistentId.For(this, "ouvert:", saveId);
            sideFlag = PersistentId.For(this, "sens:", saveId);
            obstacle = GetComponentInChildren<UnityEngine.AI.NavMeshObstacle>();
            IsOpen = startsOpen;
            t = IsOpen ? 1f : 0f;
            Pose();
        }

        void Start()
        {
            if (GM) GM.Flags.Changed += OnFlags;
            OnFlags(null, true);
        }

        void OnDestroy() { if (GM) GM.Flags.Changed -= OnFlags; }

        void OnFlags(string f, bool on)
        {
            if (!GM) return;
            if (f != null)
            {
                if (on && openWhenUnlocked && !IsOpen && requiredFlags != null && System.Array.IndexOf(requiredFlags, f) >= 0 && FlagsOk)
                { Play(unlockClip); SetOpen(true); }
                return;
            }
            if (GM.Flags.Has(openFlag)) { IsOpen = true; t = 1f; side = GM.Flags.Has(sideFlag) ? -1f : 1f; Pose(); }
        }

        public override string Prompt =>
            IsOpen ? "Fermer" : !Unlocked && requiredItem ? (GM && GM.Player && GM.Player.Inventory.Has(requiredItem) ? Loc.F("Utiliser : {0}", Loc.T(requiredItem.displayName)) : "Examiner") : "Ouvrir";

        public override void Interact(Player p)
        {
            if (Sealed) { Say("Bloquée. Impossible de sortir."); Play(lockedClip); return; }
            if (!FlagsOk) { foreach (var f in requiredFlags) Seen(f); Say(Loc.F(flagMessage, FlagsMet, requiredFlags.Length), 3.5f); Play(lockedClip); return; }
            if (!string.IsNullOrEmpty(requiredPower) && !PowerGrid.IsOn(requiredPower)) { Seen(requiredPower); Say(noPowerMessage); Play(lockedClip); return; }
            if (!Unlocked)
            {
                if (!p.Inventory.Has(requiredItem)) { Seen(requiredItem.id); Say(lockedMessage); Play(lockedClip); return; }
                if (consumeItem) p.Inventory.Take(requiredItem, 1);
                GM.Flags.Set(unlockFlag);
                GM.Flags.Set("fait:" + requiredItem.id);
                Play(unlockClip);
                Say(string.IsNullOrEmpty(unlockMessage) ? Loc.F("{0} : ça s'ouvre.", Loc.T(requiredItem.displayName)) : unlockMessage, 3f);
                onUnlocked?.Invoke();
            }
            SetOpen(!IsOpen);
        }

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            IsOpen = open;
            // déjà entrouverte, elle garde son sens
            if (open && t <= 0.001f && motion == Motion.Swing && GM && GM.Player)
            {
                side = SideFrom(GM.Player.transform.position);
                GM.Flags.Set(sideFlag, side < 0f);
            }
            Play(open ? openClip : closeClip);
            Noise.Emit(transform.position, noise, gameObject);
            if (GM) GM.Flags.Set(openFlag, open);
        }

        void Update()
        {
            float goal = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(t, goal)) return;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / Mathf.Max(0.05f, duration));
            Pose();
        }

        void Pose()
        {
            float e = t * t * (3f - 2f * t);
            switch (motion)
            {
                case Motion.Swing:
                    leaf.localRotation = closedRot * Quaternion.Euler(0f, side * amount * e, 0f);
                    if (leafB) leafB.localRotation = closedRotB * Quaternion.Euler(0f, -side * amount * e, 0f);
                    break;
                case Motion.Slide: leaf.localPosition = closedPos + slideAxis.normalized * (amount * e); break;
                case Motion.Lift: leaf.localPosition = closedPos + Vector3.up * (amount * e); break;
            }
            if (obstacle) obstacle.enabled = t < 0.5f;
        }

        void Play(AudioClip c) { if (c && audioSource) audioSource.PlayOneShot(c); }
    }
}
