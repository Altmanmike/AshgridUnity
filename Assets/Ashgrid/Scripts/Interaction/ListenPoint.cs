using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un endroit à ausculter. Avec le stéthoscope : un souffle, et une phrase pour qui joue sans le son.</summary>
    public class ListenPoint : Interactable
    {
        public ItemDefinition stethoscope;
        [TextArea] public string bareMessage = "La conduite est tiède. À l'oreille nue, rien de clair.";
        [TextArea] public string heard;
        public AudioSource audioSource;
        public AudioClip clip;

        public override string Prompt => GM && GM.Player && stethoscope && GM.Player.Inventory.Has(stethoscope) ? "Ausculter la conduite" : "Examiner";

        public override void Interact(Player p)
        {
            if (!stethoscope || !p.Inventory.Has(stethoscope)) { Say(bareMessage, 3f); return; }
            if (audioSource) { audioSource.Stop(); if (clip) audioSource.PlayOneShot(clip); }
            Say(heard, 4.5f);
        }
    }
}
