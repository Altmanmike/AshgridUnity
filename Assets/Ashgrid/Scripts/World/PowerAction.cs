using UnityEngine;

namespace Ashgrid
{
    /// <summary>À brancher sur un événement (objet pris, porte ouverte) : allume ou coupe une zone.</summary>
    public class PowerAction : MonoBehaviour
    {
        public string zone;
        public AudioSource audioSource;
        public AudioClip clip;

        public void TurnOn() { PowerGrid.Set(zone, true); Play(); }
        public void TurnOff() { PowerGrid.Set(zone, false); Play(); }
        /// <summary>Le disjoncteur général (la fin).</summary>
        public void GridDown() { PowerGrid.GridDown(); Play(); }

        void Play() { if (clip && audioSource) audioSource.PlayOneShot(clip); }
    }
}
