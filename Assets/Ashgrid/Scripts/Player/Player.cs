using UnityEngine;

namespace Ashgrid
{
    /// <summary>Le héros : relie ses morceaux (déplacement, vie, arme, lampe, inventaire).</summary>
    [RequireComponent(typeof(CharacterController), typeof(AshInput), typeof(Inventory))]
    public class Player : MonoBehaviour
    {
        public AshInput Input { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerHealth Health { get; private set; }
        public PlayerWeapon Weapon { get; private set; }
        public Flashlight Lamp { get; private set; }
        public Inventory Inventory { get; private set; }
        public ShoulderCamera Cam { get; private set; }
        public Interactor Interactor { get; private set; }
        public Animator Animator { get; private set; }

        [Tooltip("Point visé par les ennemis (poitrine).")]
        public Transform chest;

        public Vector3 ChestPosition => chest ? chest.position : transform.position + Vector3.up * 1.3f;
        public bool IsDead => Health && Health.Hp <= 0f;

        void Awake()
        {
            Input = GetComponent<AshInput>();
            Motor = GetComponent<PlayerMotor>();
            Health = GetComponent<PlayerHealth>();
            Weapon = GetComponent<PlayerWeapon>();
            Lamp = GetComponentInChildren<Flashlight>();
            Inventory = GetComponent<Inventory>();
            Interactor = GetComponent<Interactor>();
            Animator = GetComponentInChildren<Animator>();
            Cam = FindAnyObjectByType<ShoulderCamera>();
        }

        void Start()
        {
            if (GameManager.Instance) GameManager.Instance.RegisterPlayer(this);
            Input.SetGameplay(true);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            var cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            if (Cam) Cam.SnapBehind(yaw);
        }
    }
}
