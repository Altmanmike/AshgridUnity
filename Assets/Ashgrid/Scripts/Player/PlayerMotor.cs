using UnityEngine;

namespace Ashgrid
{
    /// <summary>Marche, course, marche en visée ; le corps suit la direction (ou la visée).</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public float turnSpeed = 540f;
        public float acceleration = 14f;
        public float gravity = -18f;

        CharacterController cc;
        Player player;
        Vector3 velocity;
        float vertical;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AimId = Animator.StringToHash("Aiming");

        public float Speed { get; private set; }
        public bool Running { get; private set; }
        /// <summary>Bloque le déplacement (rechargement, soin, coup reçu).</summary>
        public float Stun { get; set; }

        Vector3 knock;
        /// <summary>Un coup lourd le repousse (environ speed² / 18 mètres), même étourdi.</summary>
        public void Knock(Vector3 away, float speed)
        {
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f) knock = away.normalized * speed;
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            player = GetComponent<Player>();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var tune = gm ? gm.tuning : null;
            bool ui = gm && gm.UiOpen;
            Stun = Mathf.Max(0f, Stun - Time.deltaTime);
            bool aiming = player.Weapon && player.Weapon.Aiming;
            var input = ui || player.IsDead || Stun > 0f ? Vector2.zero : player.Input.Move;

            float yaw = player.Cam ? player.Cam.Yaw : transform.eulerAngles.y;
            var fwd = Quaternion.Euler(0f, yaw, 0f);
            var wish = fwd * new Vector3(input.x, 0f, input.y);
            Running = !aiming && player.Input.Run && input.sqrMagnitude > 0.1f;
            float max = tune ? (aiming ? tune.aimWalk : Running ? tune.run : tune.walk) : 2.3f;
            var target = wish * max;
            velocity = Vector3.MoveTowards(velocity, target, acceleration * Time.deltaTime);

            // le corps regarde la visée, ou la direction de marche
            Vector3 face = aiming ? Quaternion.Euler(0f, player.Cam ? player.Cam.FacingYaw : yaw, 0f) * Vector3.forward : (wish.sqrMagnitude > 0.01f ? wish : Vector3.zero);
            if (face.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), turnSpeed * Time.deltaTime);

            vertical = cc.isGrounded ? -2f : vertical + gravity * Time.deltaTime;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 9f * Time.deltaTime);
            cc.Move((velocity + knock + Vector3.up * vertical) * Time.deltaTime);
            Speed = new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude;

            if (player.Animator)
            {
                player.Animator.TrySetFloat(SpeedId, Speed, 0.1f, Time.deltaTime);
                player.Animator.TrySetBool(AimId, aiming);
            }
        }
    }
}
