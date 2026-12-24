using System;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Le monte-charge de la clinique : un bouton par étage. Le trajet est un court fondu au noir.</summary>
    public class Lift : Interactable
    {
        [Serializable]
        public class Stop
        {
            public string label;
            public Transform arrival;
        }

        public Stop[] stops;
        [Tooltip("L'étage où se trouve ce bouton.")]
        public int here;
        public AudioSource audioSource;
        public AudioClip clip;

        public override string Prompt => "Appeler le monte-charge";
        public override void Interact(Player p) => GM.OpenLift(this);

        public void Go(int stop)
        {
            if (stop == here || stop < 0 || stop >= stops.Length || !GM.Player) return;
            var a = stops[stop].arrival;
            if (clip) AudioSource.PlayClipAtPoint(clip, a.position + Vector3.up, 0.8f);
            GM.Player.Teleport(a.position, a.eulerAngles.y);
        }
    }
}
