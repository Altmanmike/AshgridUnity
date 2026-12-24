using System;
using UnityEngine;
using UnityEngine.Events;

namespace Ashgrid
{
    /// <summary>
    /// Un ensemble de choses à mettre dans le bon état, sans ordre : les fenêtres du courant d'air, les conduites de la chaufferie.
    /// Réussi, pose le drapeau « etat:saveId ». Chaque état faux a sa phrase : le monde répond, il ne donne pas la solution.
    /// </summary>
    public class StatePuzzle : MonoBehaviour
    {
        [Serializable]
        public class Need
        {
            public StateSwitch part;
            [Tooltip("Ou une porte : « voulu » veut alors dire ouverte.")]
            public Door door;
            public bool wanted;
            [TextArea] public string wrongMessage;
            public bool Met => part ? part.On == wanted : !door || door.IsOpen == wanted;
        }

        public string saveId;
        [Tooltip("Dans l'ordre où le monde répond : la première exigence manquée donne sa phrase.")]
        public Need[] needs;
        [Tooltip("Se vérifie tout seul dès que quelque chose bouge ; sinon, un levier (StateLever) s'en charge.")]
        public bool auto;
        public float delay = 1.1f;
        [TextArea] public string doneMessage;
        public AudioSource audioSource;
        public AudioClip doneClip, failClip;
        public float failNoise;
        public float failDamage;
        public UnityEvent onDone = new();

        float checkT = -1f;
        int doors;

        public string Flag => "etat:" + saveId;
        public bool Done => GameManager.Instance && GameManager.Instance.Flags.Has(Flag);

        public void Touched() { if (auto && !Done) checkT = delay; }

        void Start() => doors = DoorState();

        int DoorState()
        {
            int s = 0;
            for (int i = 0; i < needs.Length; i++) if (needs[i].door && needs[i].door.IsOpen) s |= 1 << i;
            return s;
        }

        void Update()
        {
            if (Done) return;
            int now = DoorState();
            if (now != doors) { doors = now; Touched(); }
            if (checkT > 0f && (checkT -= Time.deltaTime) <= 0f) Try(null);
        }

        /// <summary>Vérifie tout. Rend vrai si c'est réussi.</summary>
        public bool Try(Player p)
        {
            var gm = GameManager.Instance;
            if (!gm || Done) return Done;
            foreach (var n in needs)
            {
                if (n.Met) continue;
                if (failClip && audioSource) audioSource.PlayOneShot(failClip);
                if (failNoise > 0f) Noise.Emit(transform.position, failNoise, gameObject);
                if (p && failDamage > 0f) p.Health.TakeDamage(new DamageInfo { amount = failDamage, kind = DamageKind.Arc, point = p.ChestPosition, source = gameObject });
                if (!string.IsNullOrEmpty(n.wrongMessage)) gm.Say(n.wrongMessage, 3.5f);
                return false;
            }
            gm.Flags.Set(Flag);
            if (doneClip && audioSource) audioSource.PlayOneShot(doneClip);
            if (!string.IsNullOrEmpty(doneMessage)) gm.Say(doneMessage, 4f);
            onDone?.Invoke();
            return true;
        }
    }
}
