using UnityEngine;

namespace Ashgrid
{
    /// <summary>Monte-charge ou escalier : mène à un autre niveau, ou termine celui-ci.</summary>
    public class SceneExit : Interactable
    {
        public string prompt = "Prendre le monte-charge";
        [Tooltip("Scène d'arrivée. Vide : le niveau se termine ici.")]
        public string targetScene;
        public string targetSpawn;
        [Tooltip("Zone électrique nécessaire (vide : aucune).")]
        public string requiredPower;
        [TextArea] public string noPowerMessage = "Le monte-charge n'a pas de courant.";
        public string endTitle;
        [TextArea] public string endText;
        public AudioSource audioSource;
        public AudioClip clip;

        public override string Prompt => prompt;

        public override void Interact(Player p)
        {
            if (!string.IsNullOrEmpty(requiredPower) && !PowerGrid.IsOn(requiredPower)) { Seen(requiredPower); Say(noPowerMessage, 3f); return; }
            if (clip && audioSource) audioSource.PlayOneShot(clip);
            if (string.IsNullOrEmpty(targetScene)) { GM.EndLevel(endTitle, endText); return; }
            if (!SaveSystem.Travel(targetScene, targetSpawn)) Say("Le monte-charge ne répond pas.");
        }
    }
}
