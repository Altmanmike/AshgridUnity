using UnityEngine;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>Un objet posé (chariot, paillasse, établi) : on le ramasse s'il reste de la place.</summary>
    public class Pickup : Interactable
    {
        public ItemDefinition item;
        [Min(1)] public int count = 1;
        [Tooltip("Identifiant de sauvegarde. Vide : calculé d'après la position.")]
        public string saveId;
        public AudioClip pickupClip;
        [Tooltip("Ce qui arrive quand on le prend (le courant saute, un mort se relève…).")]
        public UnityEvent onTaken = new();

        string flag;
        int left;

        /// <summary>Un peu au-dessus de l'objet : son origine est au ras du meuble qui le porte, et ce meuble le « cacherait ».</summary>
        public override Vector3 SightPosition => FocusPosition + Vector3.up * 0.1f;

        /// <summary>À portée de main (m, au sol). Le corps du héros en prend déjà 0,3.</summary>
        const float Arm = 1.05f;
        float arm;

        /// <summary>Il faut être tout près. Un objet au fond d'un meuble large reste prenable depuis le bord le plus proche.</summary>
        public override bool InReach(Vector3 origin)
        {
            var at = FocusPosition;
            if (arm <= 0f)
            {
                arm = Arm;
                if (UnityEngine.AI.NavMesh.SamplePosition(at + Vector3.down * 0.9f, out var stand, 2f, UnityEngine.AI.NavMesh.AllAreas))
                    arm = Mathf.Clamp(Flat(stand.position - at) + 0.2f, Arm, 1.7f);
            }
            return Flat(at - origin) <= arm && Mathf.Abs(at.y - origin.y) < 1.4f;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        public override string Prompt => item ? Loc.F("Prendre : {0}", Loc.T(item.displayName)) + (item.maxStack > 1 && left > 1 ? $" ×{left}" : "") : "Prendre";

        void Awake()
        {
            flag = PersistentId.For(this, "pris:", saveId);
            left = item && item.use == ItemUse.Ammo ? Mathf.Max(1, Mathf.RoundToInt(count * GameSettings.AmmoFound)) : count;
        }

        void Start()
        {
            if (!GetComponent<Glint>()) gameObject.AddComponent<Glint>();
            var gm = GM;
            if (!gm) return;
            gm.Flags.Changed += OnFlags;
            OnFlags(null, true);
        }

        void OnDestroy() { if (GM) GM.Flags.Changed -= OnFlags; }

        void OnFlags(string f, bool on)
        {
            if (f != null && f != flag) return;
            gameObject.SetActive(!GM.Flags.Has(flag));
        }

        public override void Interact(Player p)
        {
            if (!item) return;
            int rest = p.Inventory.Add(item, left);
            int took = left - rest;
            if (took <= 0) { Say("Inventaire plein."); return; }
            if (pickupClip) AudioSource.PlayClipAtPoint(pickupClip, transform.position, 0.8f);
            if (item.use == ItemUse.Weapon) p.Weapon?.Equip(item);   // une arme à feu trouvée passe en main
            Say(Loc.T(item.displayName) + (item.maxStack > 1 ? $" ×{took}" : ""));
            if (!string.IsNullOrEmpty(item.pickupHint)) Say(item.pickupHint, 6f);
            left = rest;
            if (left <= 0) { GM.Flags.Set(flag); onTaken?.Invoke(); }
            else Say(Loc.F("Plus de place : il en reste {0}.", left));
        }
    }
}
