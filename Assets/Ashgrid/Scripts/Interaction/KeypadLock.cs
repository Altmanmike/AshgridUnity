using UnityEngine;

namespace Ashgrid
{
    /// <summary>Clavier à code : le bon code pose le drapeau « code:saveId », que la porte attend.</summary>
    public class KeypadLock : Interactable
    {
        public string saveId;
        public string label = "Digicode";
        public string code = "0000";
        public AudioSource audioSource;
        public AudioClip beepClip, okClip, wrongClip;
        [Tooltip("Témoin : rouge tant que c'est fermé, vert ensuite.")]
        public Light led;

        string Flag => "code:" + saveId;
        public bool Done => GM && GM.Flags.Has(Flag);

        public override string Prompt => Done ? "Examiner" : "Entrer un code";

        void Update() { if (led) led.color = Done ? Color.green : Color.red; }

        public override void Interact(Player p)
        {
            if (Done) Say("Le voyant est vert."); else GM.OpenKeypad(this);
        }

        public void Beep() => Play(beepClip);

        public bool TryCode(string typed)
        {
            if (typed != code) { Play(wrongClip); Say("Code refusé."); return false; }
            Play(okClip);
            GM.Flags.Set(Flag);
            Say("Le voyant passe au vert. La porte est déverrouillée.", 3f);
            return true;
        }

        void Play(AudioClip c) { if (c && audioSource) audioSource.PlayOneShot(c); }
    }
}
