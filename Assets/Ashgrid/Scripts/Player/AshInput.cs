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
        InputAction move, look, lookStick, run, aim, fire, reload, interact, lamp, inventory, journal, chart, knife, pause, gun1, gun2, wheel, swap;

        public Vector2 Move => map != null && map.enabled ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        /// <summary>Rotation de caméra demandée cette image (degrés).</summary>
        public Vector2 LookDelta
        {
            get
            {
                if (map == null || !map.enabled) return Vector2.zero;
                var d = (look.ReadValue<Vector2>() * mouseSensitivity + lookStick.ReadValue<Vector2>() * (stickSensitivity * Time.deltaTime)) * GameSettings.Sensitivity;
                if (invertY != GameSettings.InvertY) d.y = -d.y;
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
        /// <summary>Arme demandée : 1 (pistolet), 2 (fusil), -1 (l'autre : molette, croix droite de la manette), 0 (aucune).</summary>
        public int GunPressed => !map.enabled ? 0 : gun1.WasPressedThisFrame() ? 1 : gun2.WasPressedThisFrame() ? 2
            : swap.WasPressedThisFrame() || wheel.WasPressedThisFrame() ? -1 : 0;
        /// <summary>Lu même quand le jeu est en pause (pour fermer les écrans).</summary>
        public bool InventoryPressed => inventory.WasPressedThisFrame();
        public bool JournalPressed => journal.WasPressedThisFrame();
        public bool MapPressed => chart.WasPressedThisFrame();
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

            gun1 = Button("Pistolet", "<Keyboard>/1", "<Keyboard>/numpad1");
            gun2 = Button("Fusil", "<Keyboard>/2", "<Keyboard>/numpad2");
            swap = map.AddAction("Changer d'arme", InputActionType.Button, "<Gamepad>/dpad/right");
            wheel = map.AddAction("Molette", InputActionType.Button);
            wheel.AddBinding("<Mouse>/scroll/up"); wheel.AddBinding("<Mouse>/scroll/down");

            // ces deux-là restent actives pendant les écrans
            var ui = new InputActionMap("Ecrans");
            inventory = ui.AddAction("Inventaire", InputActionType.Button, "<Keyboard>/tab");
            inventory.AddBinding("<Keyboard>/i");
            inventory.AddBinding("<Gamepad>/buttonNorth");
            journal = ui.AddAction("Journal", InputActionType.Button, "<Keyboard>/j");
            journal.AddBinding("<Gamepad>/select");
            // la lettre M du clavier, où qu'elle soit (AZERTY, QWERTY)
            chart = ui.AddAction("Carte", InputActionType.Button, "<Keyboard>/#(m)");
            chart.AddBinding("<Gamepad>/dpad/down");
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
