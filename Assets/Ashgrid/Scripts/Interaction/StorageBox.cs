using UnityEngine;

namespace Ashgrid
{
    /// <summary>La malle de la pièce sûre, ou le coffre de la banalisée : un rangement partagé par identifiant.</summary>
    public class StorageBox : Interactable
    {
        public string storageId = "malle";
        public AudioSource audioSource;
        public AudioClip openClip;

        public override string Prompt
        {
            get
            {
                var c = GM ? GM.Storage(storageId) : null;
                return c != null ? Loc.F("Ouvrir : {0}", Loc.T(c.displayName).ToLowerInvariant()) : "Ouvrir";
            }
        }

        public override void Interact(Player p)
        {
            if (openClip && audioSource) audioSource.PlayOneShot(openClip);
            GM?.OpenStorage(storageId);
        }
    }
}
