using UnityEngine;

namespace Ashgrid
{
    /// <summary>Tout ce qu'on peut utiliser avec la touche d'action (E / A).</summary>
    public abstract class Interactable : MonoBehaviour
    {
        [Tooltip("Point où s'affiche l'invite. Sinon : l'objet.")]
        public Transform focusPoint;
        public float range = 1.7f;

        public Vector3 FocusPosition => focusPoint ? focusPoint.position : transform.position;
        /// <summary>Le point qui doit être visible du héros pour qu'on puisse s'en servir.</summary>
        public virtual Vector3 SightPosition => FocusPosition;
        /// <summary>Si ce point est masqué, on essaie aussi un peu plus haut (m) : un objet au creux d'un matelas.</summary>
        public virtual float SightLift => 0f;
        /// <summary>Assez près pour qu'on le propose. <paramref name="origin"/> : le buste du héros.</summary>
        public virtual bool InReach(Vector3 origin) => Vector3.Distance(FocusPosition, origin) <= range + 0.3f;
        public abstract string Prompt { get; }
        public virtual bool CanInteract(Player p) => isActiveAndEnabled;
        public abstract void Interact(Player p);

        protected static GameManager GM => GameManager.Instance;
        /// <summary>Le héros a vu cet obstacle : il devient une piste du journal (<see cref="Objectives"/>).</summary>
        protected static void Seen(string what) { if (GM && !string.IsNullOrEmpty(what)) GM.Flags.Set("vu:" + what); }
        protected static void Say(string text, float seconds = 2.5f) => GameManager.Instance?.Say(text, seconds);
    }
}
