using UnityEngine;

namespace Ashgrid
{
    /// <summary>Relais qui alimente la protection d'un boss. On le coupe à la main ; il se réarme au bout d'un moment.</summary>
    public class ShieldRelay : Interactable
    {
        public Boss boss;
        public Light glow;
        public AudioSource audioSource;
        public string prompt = "Couper le relais";
        public AudioClip cutClip, rearmClip;

        public bool Live { get; private set; } = true;
        public override string Prompt => prompt;
        public override bool CanInteract(Player p) => base.CanInteract(p) && Live && boss && !boss.Defeated;

        public override void Interact(Player p)
        {
            Set(false);
            Noise.Emit(transform.position, 9f, gameObject);
        }

        public void Set(bool live)
        {
            if (Live == live) return;
            Live = live;
            var c = live ? rearmClip : cutClip;
            if (c && audioSource) audioSource.PlayOneShot(c);
        }

        void Update() { if (glow) glow.enabled = Live && boss && !boss.Defeated; }
    }
}
