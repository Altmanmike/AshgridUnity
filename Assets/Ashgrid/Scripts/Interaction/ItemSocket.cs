using UnityEngine;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>
    /// Un emplacement qui attend un objet : le tableau électrique et son fusible 400 A,
    /// le treuil du rideau et sa manivelle, le lecteur de badge. Peut rendre le courant à une zone.
    /// </summary>
    public class ItemSocket : Interactable
    {
        public ItemDefinition requiredItem;
        public bool consumeItem = true;
        [TextArea] public string examineMessage = "Il manque quelque chose.";
        [TextArea] public string doneMessage;
        [TextArea] public string afterMessage = "C'est fait.";
        [Tooltip("Zone électrique rallumée une fois l'objet posé (vide : aucune).")]
        public string powerZone;
        [Tooltip("Ce qui apparaît une fois l'objet posé (le fusible dans son logement).")]
        public GameObject showWhenDone;
        public string saveId;
        public AudioSource audioSource;
        public AudioClip doneClip;
        public UnityEvent onDone = new();

        string flag;
        public bool Done => GM && GM.Flags.Has(flag);

        void Awake() => flag = PersistentId.For(this, "pose:", saveId);

        void Start()
        {
            if (GM) GM.Flags.Changed += OnFlags;
            Refresh();
        }

        void OnDestroy() { if (GM) GM.Flags.Changed -= OnFlags; }
        void OnFlags(string f, bool on) { if (f == null || f == flag) Refresh(); }
        void Refresh() { if (showWhenDone) showWhenDone.SetActive(Done); }

        public override string Prompt =>
            Done ? "Examiner" : requiredItem && GM && GM.Player && GM.Player.Inventory.Has(requiredItem) ? Loc.F("Utiliser : {0}", Loc.T(requiredItem.displayName)) : "Examiner";

        public override void Interact(Player p)
        {
            if (Done) { Say(afterMessage); return; }
            if (!requiredItem || !p.Inventory.Has(requiredItem)) { Seen(string.IsNullOrEmpty(saveId) ? powerZone : saveId); Say(examineMessage, 3f); return; }
            if (consumeItem) p.Inventory.Take(requiredItem, 1);
            GM.Flags.Set(flag);
            if (!string.IsNullOrEmpty(powerZone)) PowerGrid.Set(powerZone, true);
            if (doneClip && audioSource) audioSource.PlayOneShot(doneClip);
            Say(string.IsNullOrEmpty(doneMessage) ? Loc.F("{0} : en place.", Loc.T(requiredItem.displayName)) : doneMessage, 3.5f);
            onDone?.Invoke();
        }
    }
}
