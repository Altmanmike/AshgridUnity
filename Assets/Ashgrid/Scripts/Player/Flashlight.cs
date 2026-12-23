using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Lampe d'épaule : une batterie dure 240 s ; elle vacille quand elle s'épuise ; elle suit la visée.
    /// Pile vide, il reste une lueur orangée qui éclaire à peine les pieds (et que les Grillés ne voient pas de loin).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class Flashlight : MonoBehaviour
    {
        public Player player;
        [Tooltip("Vitesse à laquelle la lampe suit la caméra.")]
        public float follow = 10f;
        public AudioSource audioSource;
        public AudioClip clickClip;
        [Tooltip("Pile vide : part de l'intensité qui reste (une lueur, pas une lampe).")]
        [Range(0f, 0.3f)] public float residual = 0.12f;
        public Color residualColor = new(1f, 0.7f, 0.45f);

        public Light Light { get; private set; }
        public bool IsOn { get; private set; } = true;
        public float Battery { get; private set; }
        public float Capacity { get; private set; } = 240f;
        public float Charge01 => Capacity > 0f ? Battery / Capacity : 0f;

        float baseIntensity, flickerT;
        Color baseColor;

        void Awake()
        {
            Light = GetComponent<Light>();
            baseIntensity = Light.intensity;
            baseColor = Light.color;
            if (!player) player = GetComponentInParent<Player>();
            var gm = GameManager.Instance;
            if (gm && gm.tuning) Capacity = gm.tuning.battery;
            Battery = Capacity;
        }

        public void Toggle()
        {
            IsOn = !IsOn;
            if (clickClip && audioSource) audioSource.PlayOneShot(clickClip, 0.6f);
        }

        /// <summary>Recharge (0 = pleine).</summary>
        public void Recharge(float seconds = 0f) => Battery = seconds <= 0f ? Capacity : Mathf.Min(Capacity, Battery + seconds);

        public void Restore(float battery, bool on) { Battery = Mathf.Clamp(battery, 0f, Capacity); IsOn = on; }

        void Update()
        {
            var gm = GameManager.Instance;
            if (player && player.Input.LampPressed && !(gm && gm.UiOpen)) Toggle();
            bool lit = IsOn && Battery > 0f;
            if (lit && !(gm && gm.UiOpen)) Battery = Mathf.Max(0f, Battery - Time.deltaTime);
            float f = 1f;
            if (lit && Charge01 < 0.15f)
            {
                // batterie faible : elle baisse et vacille
                flickerT -= Time.deltaTime;
                f = Mathf.Lerp(0.35f, 1f, Charge01 / 0.15f);
                if (flickerT < 0f) { flickerT = Random.Range(0.05f, 0.6f); }
                if (flickerT < 0.08f) f *= Random.Range(0f, 0.4f);
            }
            bool dregs = IsOn && Battery <= 0f && residual > 0f;
            if (dregs) f = residual * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 2.5f, 0.5f));
            Light.enabled = lit || dregs;
            Light.intensity = baseIntensity * f;
            Light.color = dregs ? residualColor : baseColor;
        }

        void LateUpdate()
        {
            // la lampe éclaire là où regarde la caméra
            if (!player || !player.Cam) return;
            var aim = player.Cam.AimRay;
            var point = aim.origin + aim.direction * 12f;
            var wanted = Quaternion.LookRotation(point - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, wanted, 1f - Mathf.Exp(-follow * Time.deltaTime));
        }

        /// <summary>La lampe est-elle braquée sur ce point ? (les Grillés la voient de loin)</summary>
        public bool PointsAt(Vector3 position, float cosAngle = 0.85f)
        {
            if (!IsOn || Battery <= 0f) return false;
            var to = position - transform.position;
            return Vector3.Dot(transform.forward, to.normalized) > cosAngle;
        }
    }
}
