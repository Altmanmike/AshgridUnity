using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>
    /// Des disjoncteurs à enclencher dans le bon ordre. Une erreur fait tout sauter : décharge, bruit, et on recommence.
    /// Réussie, elle pose le drapeau « sequence:saveId » et rallume une zone.
    /// </summary>
    public class SwitchSequence : MonoBehaviour
    {
        public string saveId;
        public string[] order;
        public string powerZone;
        [TextArea] public string doneMessage;
        [TextArea] public string failMessage = "Tout disjoncte. Une décharge remonte dans le bras.";
        public float shock = 8f;
        public float failNoise = 18f;
        public AudioSource audioSource;
        public AudioClip switchClip, doneClip, failClip;
        public UnityEvent onFailed = new();

        readonly List<string> pressed = new();
        string Flag => "sequence:" + saveId;
        public bool Done => GameManager.Instance && GameManager.Instance.Flags.Has(Flag);
        public bool IsOn(string id) => Done || pressed.Contains(id);

        public void Press(SequenceSwitch s, Player p)
        {
            var gm = GameManager.Instance;
            if (!gm || IsOn(s.id)) return;
            if (order[pressed.Count] != s.id)
            {
                pressed.Clear();
                Play(failClip);
                gm.Say(failMessage, 3.5f);
                // la décharge ne tue jamais : elle laisse au moins un point de vie
                if (p && p.Health && p.Health.Hp > 1f)
                    p.Health.TakeDamage(new DamageInfo { amount = Mathf.Min(shock, p.Health.Hp - 1f), kind = DamageKind.Arc, point = p.ChestPosition, source = gameObject });
                Noise.Emit(transform.position, failNoise, gameObject);
                onFailed?.Invoke();
                return;
            }
            pressed.Add(s.id);
            Play(switchClip);
            if (pressed.Count < order.Length) { gm.Say(Loc.F("{0} : le voyant s'allume.", Loc.T(s.label))); return; }
            gm.Flags.Set(Flag);
            if (!string.IsNullOrEmpty(powerZone)) PowerGrid.Set(powerZone, true);
            Play(doneClip);
            gm.Say(doneMessage, 4f);
        }

        void Play(AudioClip c) { if (c && audioSource) audioSource.PlayOneShot(c); }
    }
}
