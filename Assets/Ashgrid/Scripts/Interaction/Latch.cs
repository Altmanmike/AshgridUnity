using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un verrou qu'on ne tire que d'un côté : il ouvre un raccourci. Pose un drapeau que la porte attend.</summary>
    public class Latch : Interactable
    {
        public string flag;
        public string prompt = "Tirer le verrou";
        [TextArea] public string message = "Le verrou glisse. Le raccourci est ouvert.";
        public AudioSource audioSource;
        public AudioClip clip;

        public override string Prompt => prompt;
        public override bool CanInteract(Player p) => base.CanInteract(p) && GM && !GM.Flags.Has(flag);

        public override void Interact(Player p)
        {
            GM.Flags.Set(flag);
            if (clip && audioSource) audioSource.PlayOneShot(clip);
            Say(message, 3f);
        }
    }
}
