using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Une malade endormie de la galerie. On peut prendre sa température sans la réveiller (il faut le thermomètre),
    /// puis fouiller sa main. Une seule tient la clé ; les autres se réveillent.
    /// </summary>
    public class SleeperCheck : Interactable
    {
        public EnemyBrain sleeper;
        public ItemDefinition thermometer;
        [TextArea] public string reading;
        [Tooltip("Ce qu'elle tient (désactivé dans la scène). Vide : rien, et elle se réveille.")]
        public GameObject held;
        [TextArea] public string emptyMessage = "Sa main est vide. Ses doigts se referment.";
        [TextArea] public string foundMessage = "Ses doigts s'ouvrent sans résister.";

        bool measured;
        string flag;

        void Awake() => flag = "fouille:" + name;
        void Start() { if (held) held.SetActive(GM && GM.Flags.Has(flag)); }

        bool CanMeasure => !measured && thermometer && GM && GM.Player && GM.Player.Inventory.Has(thermometer);
        public override string Prompt => CanMeasure ? "Prendre sa température" : "Fouiller sa main";
        public override bool CanInteract(Player p) => base.CanInteract(p) && sleeper && sleeper.Current == EnemyBrain.State.Dormant && !GM.Flags.Has(flag);

        public override void Interact(Player p)
        {
            if (CanMeasure) { measured = true; Say(reading, 4f); return; }
            if (!held) { Say(emptyMessage, 3f); sleeper.Wake(); return; }
            GM.Flags.Set(flag);
            held.SetActive(true);
            Say(foundMessage, 3f);
        }
    }
}
