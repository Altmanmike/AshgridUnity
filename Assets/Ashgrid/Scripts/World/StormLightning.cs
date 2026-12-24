using UnityEngine;

namespace Ashgrid
{
    /// <summary>L'orage dehors : un éclair par les fenêtres, le tonnerre un peu après.</summary>
    public class StormLightning : MonoBehaviour
    {
        public Light flash;
        public float minInterval = 9f, maxInterval = 26f;
        [Tooltip("Éclat gardé entre deux éclairs (clair de lune par les fenêtres). 0 : rien.")]
        public float calm;
        public AudioSource thunder;
        public AudioClip[] thunderClips;
        [Tooltip("Secondes entre l'éclair et le tonnerre.")]
        public Vector2 thunderDelay = new(0.6f, 3.5f);

        float wait, flashT, peak, thunderT = -1f;

        void Awake()
        {
            if (flash) { peak = flash.intensity; flash.enabled = calm > 0f; flash.intensity = calm; }
            wait = Random.Range(3f, maxInterval);
        }

        void Update()
        {
            wait -= Time.deltaTime;
            if (wait <= 0f)
            {
                wait = Random.Range(minInterval, maxInterval);
                flashT = 0.45f;
                thunderT = Random.Range(thunderDelay.x, thunderDelay.y);
            }
            if (flash)
            {
                flashT -= Time.deltaTime;
                float f = flashT > 0f ? (Mathf.Sin(flashT * 60f) > 0.2f ? 1f : 0.25f) * Mathf.Clamp01(flashT / 0.45f + 0.3f) : 0f;
                flash.enabled = f > 0f || calm > 0f;
                flash.intensity = Mathf.Max(calm, peak * f);
            }
            if (thunderT > 0f && (thunderT -= Time.deltaTime) <= 0f && thunder && thunderClips != null && thunderClips.Length > 0)
                thunder.PlayOneShot(thunderClips[Random.Range(0, thunderClips.Length)], Random.Range(0.6f, 1f));
        }
    }
}
