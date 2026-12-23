using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Étouffe un son derrière un mur : grave et plus faible quand rien ne passe en ligne droite
    /// entre l'oreille du joueur et la source (comme le filtre « derrière un mur » d'Ashgrid).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioOcclusion : MonoBehaviour
    {
        public float openCutoff = 20000f, blockedCutoff = 650f;
        [Range(0f, 1f)] public float blockedVolume = 0.55f;
        public float height = 1.4f;
        public LayerMask blockers = ~0;

        AudioSource src;
        AudioLowPassFilter lp;
        float baseVolume, wait, blocked, k;
        static AudioListener listener;
        static readonly RaycastHit[] hits = new RaycastHit[12];

        void Awake()
        {
            src = GetComponent<AudioSource>();
            lp = GetComponent<AudioLowPassFilter>();
            if (!lp) lp = gameObject.AddComponent<AudioLowPassFilter>();
            baseVolume = src.volume;
            wait = Random.value * 0.25f;
        }

        void Update()
        {
            if ((wait -= Time.deltaTime) <= 0f)
            {
                wait = 0.25f;
                if (!listener) listener = FindAnyObjectByType<AudioListener>();
                if (listener) blocked = Blocked(listener.transform.position, transform.position + Vector3.up * height) ? 1f : 0f;
            }
            k = Mathf.MoveTowards(k, blocked, Time.deltaTime * 4f);
            lp.cutoffFrequency = openCutoff * Mathf.Pow(blockedCutoff / openCutoff, k);   // glissement en octaves
            src.volume = baseVolume * Mathf.Lerp(1f, blockedVolume, k);
        }

        bool Blocked(Vector3 from, Vector3 to)
        {
            var d = to - from; float len = d.magnitude;
            if (len < 0.1f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, hits, len, blockers, QueryTriggerInteraction.Ignore);
            var gm = GameManager.Instance;
            var player = gm ? gm.Player : null;
            for (int i = 0; i < n; i++)
            {
                var t = hits[i].transform;
                if (t.IsChildOf(transform.root)) continue;                 // son propre corps
                if (player && t.IsChildOf(player.transform)) continue;     // le héros
                if (t.GetComponentInParent<EnemyBrain>()) continue;      // les autres monstres ne font pas mur
                return true;
            }
            return false;
        }
    }
}
