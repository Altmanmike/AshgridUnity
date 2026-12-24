using UnityEngine;

namespace Ashgrid
{
    /// <summary>Terminal CRT du poste infirmier ou de la loge technique : on y sauvegarde.</summary>
    public class SaveTerminal : Interactable
    {
        public int slot;
        public AudioSource audioSource;
        public AudioClip saveClip;
        [Tooltip("Zone électrique nécessaire (vide : il marche sur batterie).")]
        public string requiredPower;

        public override string Prompt => "Sauvegarder";

        public override void Interact(Player p)
        {
            if (!string.IsNullOrEmpty(requiredPower) && !PowerGrid.IsOn(requiredPower)) { Say("L'écran reste noir."); return; }
            if (SaveSystem.Save(slot))
            {
                if (saveClip && audioSource) audioSource.PlayOneShot(saveClip);
                Say(Loc.F("Partie sauvegardée ({0}).", SaveSystem.SaveCount), 3f);
            }
            else Say("Le terminal ne répond pas.");
        }
    }
}
