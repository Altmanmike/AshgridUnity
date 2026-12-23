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

        public override string Prompt => item ? $"Prendre : {item.displayName}{(item.maxStack > 1 && left > 1 ? $" ×{left}" : "")}" : "Prendre";

        void Awake()
        {
            flag = PersistentId.For(this, "pris:", saveId);
            left = count;
        }

        void Start()
        {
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
            Say(item.displayName + (item.maxStack > 1 ? $" ×{took}" : ""));
            if (!string.IsNullOrEmpty(item.pickupHint)) Say(item.pickupHint, 6f);
            left = rest;
            if (left <= 0) { GM.Flags.Set(flag); onTaken?.Invoke(); }
            else Say($"Plus de place : il en reste {left}.");
        }
    }
}
