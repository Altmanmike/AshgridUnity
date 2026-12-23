using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un pas tous les ~0,75 m (1,3 m en courant) : son selon la surface, et un bruit que les ennemis entendent.</summary>
    public class Footsteps : MonoBehaviour
    {
        public FootstepBank bank;
        public AudioSource audioSource;
        public float strideWalk = 0.75f, strideRun = 1.3f;
        public SurfaceType fallback = SurfaceType.Linoleum;
        public LayerMask groundMask = ~0;

        public SurfaceType Current { get; private set; }

        Player player;
        Vector3 last;
        float travelled;
        int lastClip = -1;
        readonly RaycastHit[] hits = new RaycastHit[8];

        void Awake()
        {
            player = GetComponent<Player>();
            last = transform.position;
        }

        void Update()
        {
            var p = transform.position;
            var d = p - last; d.y = 0f;
            last = p;
            if (player.Motor && player.Motor.Speed < 0.2f) { travelled = Mathf.Min(travelled, 0.3f); return; }
            travelled += d.magnitude;
            bool running = player.Motor && player.Motor.Running;
            if (travelled < (running ? strideRun : strideWalk)) return;
            travelled = 0f;
            Step(running);
        }

        /// <summary>La surface sous les pieds : une flaque (trigger) l'emporte sur le sol.</summary>
        public SurfaceType Probe()
        {
            var origin = transform.position + Vector3.up * 0.5f;
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 1.2f, groundMask, QueryTriggerInteraction.Collide);
            SurfaceType? floor = null;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                var tag = hits[i].collider.GetComponentInParent<SurfaceTag>();
                if (!tag) continue;
                if (hits[i].collider.isTrigger) return tag.surface;
                if (hits[i].distance < best) { best = hits[i].distance; floor = tag.surface; }
            }
            return floor ?? fallback;
        }

        void Step(bool running)
        {
            Current = Probe();
            var e = bank ? bank.Get(Current) : null;
            var gm = GameManager.Instance;
            float baseNoise = gm && gm.tuning ? (running ? gm.tuning.noiseRun : gm.tuning.noiseWalk) : (running ? 11f : 3.5f);
            if (player.Weapon && player.Weapon.Aiming) baseNoise *= 0.6f;
            Noise.Emit(transform.position, baseNoise * (e != null ? e.noise : 1f), gameObject);
            if (e == null || e.clips == null || e.clips.Length == 0 || !audioSource) return;
            int k = Random.Range(0, e.clips.Length);
            if (k == lastClip && e.clips.Length > 1) k = (k + 1) % e.clips.Length;
            lastClip = k;
            audioSource.pitch = Random.Range(0.93f, 1.07f);
            audioSource.PlayOneShot(e.clips[k], e.volume * (running ? 1.2f : 1f));
        }
    }
}
