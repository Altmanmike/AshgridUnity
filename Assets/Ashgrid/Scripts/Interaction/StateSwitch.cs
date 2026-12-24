using UnityEngine;

namespace Ashgrid
{
    /// <summary>Une chose à deux positions (fenêtre, vanne), rattachée à une <see cref="StatePuzzle"/>. Sa position est gardée dans la partie.</summary>
    public class StateSwitch : Interactable
    {
        public string id;
        [Tooltip("Position au départ.")]
        public bool startsOn;
        public string promptOn = "Fermer", promptOff = "Ouvrir";
        public StatePuzzle puzzle;
        [Header("Mouvement")]
        public Transform[] parts;
        [Tooltip("Rotation locale de chaque pièce en position « ouverte ».")]
        public Vector3[] turn;
        public float duration = 0.7f;
        public AudioSource audioSource;
        public AudioClip clip;
        [Tooltip("Bruit entendu par les ennemis (m).")]
        public float noise = 5f;
        [Tooltip("Son entendu tant que c'est ouvert (le vent).")]
        public AudioSource whileOn;
        [Tooltip("Voyant allumé tant que c'est ouvert.")]
        public Light lamp;

        Quaternion[] rest;
        float t;

        string Flag => "inverse:" + id;
        public bool On => startsOn != (GM && GM.Flags.Has(Flag));
        public override string Prompt => On ? promptOn : promptOff;

        void Start()
        {
            rest = new Quaternion[parts?.Length ?? 0];
            for (int i = 0; i < rest.Length; i++) rest[i] = parts[i].localRotation;
            t = On ? 1f : 0f;
            Pose();
        }

        public override void Interact(Player p)
        {
            GM.Flags.Set(Flag, !GM.Flags.Has(Flag));
            if (clip && audioSource) audioSource.PlayOneShot(clip);
            Noise.Emit(transform.position, noise, gameObject);
            if (puzzle) puzzle.Touched();
        }

        void Update()
        {
            float goal = On ? 1f : 0f;
            if (whileOn) whileOn.mute = !On;
            if (lamp) lamp.enabled = On;
            if (Mathf.Approximately(t, goal)) return;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / Mathf.Max(0.05f, duration));
            Pose();
        }

        void Pose()
        {
            float e = t * t * (3f - 2f * t);
            for (int i = 0; i < rest.Length; i++) parts[i].localRotation = rest[i] * Quaternion.Euler(turn[i] * e);
        }
    }
}
