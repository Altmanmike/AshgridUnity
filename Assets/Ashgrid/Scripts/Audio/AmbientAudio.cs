using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// L'ambiance sonore, comme dans Ashgrid : un bourdon grave qui monte quand un monstre vous chasse,
    /// la pluie sur le toit et le vent derrière les fenêtres (étouffés : on est dedans), le cœur qui bat
    /// quand l'état se dégrade, un coup de cordes quand un monstre vous remarque, le cri quand on est touché.
    /// </summary>
    public class AmbientAudio : MonoBehaviour
    {
        public AudioClip drone, rain, wind, heart, stinger, hurt;
        [Tooltip("Boucle propre au lieu (la ventilation de la clinique). Vide : aucune.")]
        public AudioClip room;
        public float roomVolume = 0.12f;
        public float droneBase = 0.05f, droneTension = 0.22f;
        public float rainVolume = 0.09f, windVolume = 0.05f;
        [Tooltip("Distance (m) à laquelle un monstre en chasse fait monter la tension.")]
        public float tensionRange = 22f;

        AudioSource droneSrc, fx, voice;
        Player player;
        float tension, heartT, stingerCool;

        void Start()
        {
            droneSrc = Loop("Bourdon", drone, 0f, 0f);
            Loop("Pluie sur le toit", rain, rainVolume, 1400f);
            Loop("Vent derrière les fenêtres", wind, windVolume, 900f);
            if (room) Loop("Ambiance du lieu", room, roomVolume, 0f);
            fx = gameObject.AddComponent<AudioSource>();
            fx.playOnAwake = false; fx.spatialBlend = 0f;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0f;
            EnemyBrain.Spotted += OnSpotted;
        }

        void OnDestroy() => EnemyBrain.Spotted -= OnSpotted;

        AudioSource Loop(string name, AudioClip clip, float volume, float cutoff)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.volume = volume; s.spatialBlend = 0f; s.playOnAwake = false;
            if (cutoff > 0f) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = cutoff;
            if (clip) s.Play();
            return s;
        }

        void OnSpotted(EnemyBrain e)
        {
            if (stingerCool > 0f || !stinger || !fx) return;
            stingerCool = 25f;
            fx.PlayOneShot(stinger, 0.5f);
        }

        void OnHurt(float amount)
        {
            if (!hurt || !voice) return;
            var gm = GameManager.Instance;
            voice.pitch = (gm && gm.hero ? gm.hero.voicePitch : 1f) * Random.Range(0.95f, 1.05f);
            voice.PlayOneShot(hurt, 0.9f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!player && GameManager.Instance)
            {
                player = GameManager.Instance.Player;
                if (player && player.Health) player.Health.Hurt += OnHurt;
            }
            stingerCool -= Time.unscaledDeltaTime;
            if (!player) return;

            // tension : un monstre en chasse (ou qui frappe), pas trop loin
            float target = 0f;
            var p = player.transform.position;
            foreach (var e in EnemyBrain.All)
            {
                if (!e || e.Current is not (EnemyBrain.State.Chase or EnemyBrain.State.Attack)) continue;
                float d = Vector3.Distance(e.transform.position, p);
                if (d < tensionRange) target = Mathf.Max(target, 1f - d / tensionRange * 0.5f);
            }
            tension = Mathf.MoveTowards(tension, target, dt * (target > tension ? 1.5f : 0.25f));
            if (droneSrc) droneSrc.volume = droneBase + droneTension * tension;

            // cœur : de plus en plus vite et fort quand l'état se dégrade
            var hp = player.Health;
            if (hp && heart && hp.Hp > 0f && hp.State != "Bien")
            {
                bool danger = hp.State == "Danger";
                heartT -= dt;
                if (heartT <= 0f)
                {
                    heartT = danger ? 0.62f : 0.95f;
                    fx.PlayOneShot(heart, danger ? 0.75f : 0.4f);
                }
            }
        }
    }
}
