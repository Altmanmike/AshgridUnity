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
        public abstract string Prompt { get; }
        public virtual bool CanInteract(Player p) => isActiveAndEnabled;
        public abstract void Interact(Player p);

        protected static GameManager GM => GameManager.Instance;
        protected static void Say(string text, float seconds = 2.5f) => GameManager.Instance?.Say(text, seconds);
    }
}
