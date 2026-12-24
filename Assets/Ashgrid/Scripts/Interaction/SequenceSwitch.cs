namespace Ashgrid
{
    /// <summary>Un des disjoncteurs d'une <see cref="SwitchSequence"/>.</summary>
    public class SequenceSwitch : Interactable
    {
        public string id;
        public string label;
        public SwitchSequence sequence;
        public UnityEngine.Light led;

        public bool On => sequence && sequence.IsOn(id);
        public override string Prompt => On ? $"{label} : enclenché" : $"Enclencher : {label}";

        void Update() { if (led) led.enabled = On; }

        public override void Interact(Player p) { if (sequence) sequence.Press(this, p); }
    }
}
