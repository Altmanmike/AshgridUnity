using System.Collections;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Le cordon d'appel d'un lit. La veilleuse a la clé de l'aile sur elle : elle n'ouvre que si un malade sonne.
    /// Elle déverrouille, puis marche jusqu'au lit qui a sonné. Au héros de ne plus y être.
    /// </summary>
    public class NurseCall : Interactable
    {
        [Tooltip("Drapeau posé quand elle ouvre ; la porte l'attend dans requiredFlags.")]
        public string flag = "appel:aile";
        public EnemyBrain nurse;
        [Tooltip("L'endroit où elle va.")]
        public Transform bed;
        public float unlockDelay = 3f, walkDelay = 1.5f;
        public AudioSource audioSource;
        public AudioClip ringClip;
        [TextArea] public string message = "Loin à l'ouest, une sonnette répond. Puis un trousseau de clés.";
        [TextArea] public string againMessage = "La sonnette tinte dans le vide.";

        static bool coming;

        public override string Prompt => "Tirer le cordon d'appel";
        void OnEnable() => coming = false;

        public override void Interact(Player p)
        {
            if (ringClip && audioSource) audioSource.PlayOneShot(ringClip);
            bool alive = nurse && nurse.Current != EnemyBrain.State.Dead;
            if (coming || GM.Flags.Has(flag) && !alive) { Say(againMessage); return; }
            Say(message, 4f);
            StartCoroutine(Answer(alive));
        }

        IEnumerator Answer(bool alive)
        {
            coming = true;
            yield return new WaitForSeconds(unlockDelay);
            GM.Flags.Set(flag);
            yield return new WaitForSeconds(walkDelay);
            if (alive && nurse) nurse.Send(bed ? bed.position : transform.position);
            coming = false;
        }
    }
}
