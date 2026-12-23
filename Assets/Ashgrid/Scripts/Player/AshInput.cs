using UnityEngine;
using UnityEngine.InputSystem;

namespace Ashgrid
{
    /// <summary>
    /// Commandes du héros, créées dans le code (Input System) : clavier-souris et manette.
    /// Les touches clavier suivent la position physique : ZQSD en AZERTY, WASD en QWERTY.
    /// </summary>
    public class AshInput : MonoBehaviour
    {
        public float mouseSensitivity = 0.12f;
        public float stickSensitivity = 160f;
        public bool invertY;

        InputActionMap map;
        InputAction move, look, lookStick, run, aim, fire, reload, interact, lamp, inventory, knife, pause;

        public Vector2 Move => map != null && map.enabled ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        /// <summary>Rotation de caméra demandée cette image (degrés).</summary>
        public Vector2 LookDelta
        {
            get
            {
                if (map == null || !map.enabled) return Vector2.zero;
                var d = look.ReadValue<Vector2>() * mouseSensitivity + lookStick.ReadValue<Vector2>() * (stickSensitivity * Time.deltaTime);
                if (invertY) d.y = -d.y;
                return d;
            }
        }
        public bool Run => map.enabled && run.IsPressed();
        public bool Aim => map.enabled && aim.IsPressed();
        public bool FirePressed => map.enabled && fire.WasPressedThisFrame();
        public bool ReloadPressed => map.enabled && reload.WasPressedThisFrame();
        public bool InteractPressed => map.enabled && interact.WasPressedThisFrame();
        public bool LampPressed => map.enabled && lamp.WasPressedThisFrame();
        public bool KnifePressed => map.enabled && knife.WasPressedThisFrame();
        /// <summary>Lu même quand le jeu est en pause (pour fermer les écrans).</summary>
        public bool InventoryPressed => inventory.WasPressedThisFrame();
        public bool PausePressed => pause.WasPressedThisFrame();

        void Awake()
        {
            map = new InputActionMap("Joueur");
            move = map.AddAction("Deplacer", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            look = map.AddAction("RegarderSouris", InputActionType.Value, "<Mouse>/delta");
            lookStick = map.AddAction("RegarderManette", InputActionType.Value, "<Gamepad>/rightStick");

            run = Button("Courir", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            aim = Button("Viser", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            fire = Button("Tirer", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            reload = Button("Recharger", "<Keyboard>/r", "<Gamepad>/buttonWest");
            interact = Button("Interagir", "<Keyboard>/e", "<Gamepad>/buttonSouth");
            lamp = Button("Lampe", "<Keyboard>/f", "<Gamepad>/dpad/up");
            knife = Button("Couteau", "<Keyboard>/v", "<Gamepad>/rightShoulder");

            // ces deux-là restent actives pendant les écrans
            var ui = new InputActionMap("Ecrans");
            inventory = ui.AddAction("Inventaire", InputActionType.Button, "<Keyboard>/tab");
            inventory.AddBinding("<Keyboard>/i");
            inventory.AddBinding("<Gamepad>/buttonNorth");
            pause = ui.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");
            ui.Enable();
        }

        InputAction Button(string name, string key, string pad)
        {
            var a = map.AddAction(name, InputActionType.Button, key);
            a.AddBinding(pad);
            return a;
        }

        void OnEnable() => map?.Enable();
        void OnDisable() => map?.Disable();
        void OnDestroy() { map?.Dispose(); inventory?.actionMap?.Dispose(); }

        /// <summary>Coupe les commandes de jeu pendant un écran (inventaire, document).</summary>
        public void SetGameplay(bool on)
        {
            if (on) map.Enable(); else map.Disable();
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }
    }
}
