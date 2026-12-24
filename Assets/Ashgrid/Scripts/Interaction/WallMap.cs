using UnityEngine;

namespace Ashgrid
{
    /// <summary>La carte punaisée au mur : on l'emporte, et la carte du jeu montre aussi les pièces pas encore visitées.</summary>
    public class WallMap : Interactable
    {
        public AudioClip takeClip;
        public override string Prompt => "Prendre la carte";

        void Start()
        {
            if (GM) GM.Flags.Changed += OnFlags;
            OnFlags(null, true);
        }

        void OnDestroy() { if (GM) GM.Flags.Changed -= OnFlags; }
        void OnFlags(string f, bool on) { if (LevelMap.Instance) gameObject.SetActive(!LevelMap.Instance.HasPlan); }

        public override void Interact(Player p)
        {
            if (!LevelMap.Instance) return;
            if (takeClip) AudioSource.PlayClipAtPoint(takeClip, transform.position, 0.8f);
            GM.Flags.Set(LevelMap.Instance.PlanFlag);
            Say("Au dos, quelqu'un a dessiné toutes les pièces. (M : ouvrir la carte)", 6f);
            GM.OpenMap();
        }
    }
}
