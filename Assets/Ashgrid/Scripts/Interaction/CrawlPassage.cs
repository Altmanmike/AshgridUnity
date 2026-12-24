using System.Collections;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un passage où l'on rampe d'un bout à l'autre (l'étuve à linge). Le battant s'ouvre, puis on ressort de l'autre côté.</summary>
    public class CrawlPassage : Interactable
    {
        public string prompt = "Se glisser dans l'étuve";
        public Transform exit;
        public Transform leaf, exitLeaf;
        public float openAngle = -105f, delay = 0.9f;
        public AudioSource audioSource;
        public AudioClip clip;
        [TextArea] public string message;

        bool busy;
        public override string Prompt => prompt;
        public override bool CanInteract(Player p) => base.CanInteract(p) && !busy;

        public override void Interact(Player p) => StartCoroutine(Crawl(p));

        IEnumerator Crawl(Player p)
        {
            busy = true;
            if (clip && audioSource) audioSource.PlayOneShot(clip);
            for (float t = 0f; t < 1f; t += Time.deltaTime / delay) { Pose(leaf, t); yield return null; }
            Pose(leaf, 1f); Pose(exitLeaf, 1f);
            if (p && !p.IsDead)
            {
                p.Teleport(exit.position, exit.eulerAngles.y);
                if (!string.IsNullOrEmpty(message)) Say(message, 3f);
            }
            busy = false;
        }

        void Pose(Transform l, float t) { if (l) l.localRotation = Quaternion.Euler(0f, openAngle * Mathf.SmoothStep(0f, 1f, t), 0f); }
    }
}
