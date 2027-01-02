using UnityEngine;
using UnityEngine.InputSystem;

namespace SailSim.Input
{
    /// <summary>Reads the Xbox controller using the mapping confirmed in docs/sail.md, and a keyboard as well on a PC.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class XboxSailInput : MonoBehaviour
    {
        // Same values as Assets/Input/xbox_controller_bindings.json.
        [SerializeField] private float leftStickDeadzone = 0.12f;
        [SerializeField] private float rightStickDeadzone = 0.15f;
        [SerializeField] private float triggerThreshold = 0.08f;

        /// <summary>How fast the wheel is turned: -1 is quickly to port, 1 quickly to starboard and 0 leaves it.</summary>
        public float RudderInput { get; private set; }
        public Vector2 CameraOrbitDelta { get; private set; }
        /// <summary>Negative trims in (LT), positive eases (RT).</summary>
        public float SheetTrimDelta { get; private set; }
        /// <summary>Positive hoists, negative lowers.</summary>
        public float HalyardDelta { get; private set; }
        /// <summary>1 on the frame D-pad up is pressed, -1 for down. Used by menus.</summary>
        public int HalyardStep { get; private set; }
        /// <summary>1 takes in a reef, -1 shakes one out, 0 otherwise.</summary>
        public int ReefStep { get; private set; }
        /// <summary>1 selects the next sheet, -1 the previous one, 0 otherwise.</summary>
        public int SheetCycleStep { get; private set; }
        /// <summary>Pressing the left stick brings the rudder amidships.</summary>
        public bool AmidshipsPressed { get; private set; }
        /// <summary>Pressing the right stick goes through the autopilot's modes.</summary>
        public bool AutopilotPressed { get; private set; }
        public bool EnginePressed { get; private set; }
        public bool AnchorPressed { get; private set; }
        public bool ViewPressed { get; private set; }
        public bool MenuPressed { get; private set; }
        /// <summary>The View button makes the active sail fast, or lets it go.</summary>
        public bool SecurePressed { get; private set; }
        /// <summary>The Menu button passes the mooring lines, or takes them in.</summary>
        public bool MooringPressed { get; private set; }

        private void Update()
        {
            Clear();
            if (Gamepad.current != null) ReadPad(Gamepad.current);
            if (Keyboard.current != null) AddKeyboard(Keyboard.current);
        }

        private void ReadPad(Gamepad pad)
        {
            RudderInput = ApplyDeadzone(pad.leftStick.x.ReadUnprocessedValue(), leftStickDeadzone);
            Vector2 orbit = pad.rightStick.ReadUnprocessedValue();
            float magnitude = orbit.magnitude;
            CameraOrbitDelta = magnitude > 0f
                ? orbit / magnitude * ApplyDeadzone(magnitude, rightStickDeadzone)
                : Vector2.zero;
            SheetTrimDelta = ApplyDeadzone(pad.rightTrigger.ReadUnprocessedValue(), triggerThreshold)
                           - ApplyDeadzone(pad.leftTrigger.ReadUnprocessedValue(), triggerThreshold);
            HalyardDelta = Axis(pad.dpad.up.isPressed, pad.dpad.down.isPressed);
            HalyardStep = Axis(pad.dpad.up.wasPressedThisFrame, pad.dpad.down.wasPressedThisFrame);
            ReefStep = Axis(pad.dpad.left.wasPressedThisFrame, pad.dpad.right.wasPressedThisFrame);
            SheetCycleStep = Axis(pad.rightShoulder.wasPressedThisFrame, pad.leftShoulder.wasPressedThisFrame);
            AmidshipsPressed = pad.leftStickButton.wasPressedThisFrame;
            AutopilotPressed = pad.rightStickButton.wasPressedThisFrame;
            EnginePressed = pad.buttonSouth.wasPressedThisFrame;
            AnchorPressed = pad.buttonEast.wasPressedThisFrame;
            ViewPressed = pad.buttonWest.wasPressedThisFrame;
            MenuPressed = pad.buttonNorth.wasPressedThisFrame;
            SecurePressed = pad.selectButton.wasPressedThisFrame;
            MooringPressed = pad.startButton.wasPressedThisFrame;
        }

        private void AddKeyboard(Keyboard keys)
        {
            RudderInput = Mathf.Clamp(RudderInput + Axis(keys.dKey.isPressed, keys.aKey.isPressed), -1f, 1f);
            SheetTrimDelta = Mathf.Clamp(SheetTrimDelta + Axis(keys.eKey.isPressed, keys.qKey.isPressed), -1f, 1f);
            CameraOrbitDelta = Vector2.ClampMagnitude(CameraOrbitDelta + new Vector2(
                Axis(keys.lKey.isPressed, keys.jKey.isPressed), Axis(keys.iKey.isPressed, keys.kKey.isPressed)), 1f);
            if (HalyardDelta == 0f) HalyardDelta = Axis(keys.upArrowKey.isPressed, keys.downArrowKey.isPressed);
            if (HalyardStep == 0) HalyardStep = Axis(keys.upArrowKey.wasPressedThisFrame, keys.downArrowKey.wasPressedThisFrame);
            if (ReefStep == 0) ReefStep = Axis(keys.leftArrowKey.wasPressedThisFrame, keys.rightArrowKey.wasPressedThisFrame);
            if (SheetCycleStep == 0 && keys.tabKey.wasPressedThisFrame) SheetCycleStep = keys.shiftKey.isPressed ? -1 : 1;
            AmidshipsPressed |= keys.sKey.wasPressedThisFrame;
            AutopilotPressed |= keys.pKey.wasPressedThisFrame;
            // Enter only accepts in menus, so that it can't start the engine by accident.
            EnginePressed |= keys.mKey.wasPressedThisFrame || (Time.timeScale == 0f && keys.enterKey.wasPressedThisFrame);
            AnchorPressed |= keys.fKey.wasPressedThisFrame;
            ViewPressed |= keys.vKey.wasPressedThisFrame;
            MenuPressed |= keys.escapeKey.wasPressedThisFrame;
            SecurePressed |= keys.hKey.wasPressedThisFrame;
            MooringPressed |= keys.tKey.wasPressedThisFrame;
        }

        /// <summary>Ignores small inputs and rescales the rest so that output still starts at zero.</summary>
        public static float ApplyDeadzone(float value, float deadzone)
        {
            float magnitude = Mathf.Abs(value);
            return magnitude <= deadzone
                ? 0f
                : Mathf.Sign(value) * Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void Clear()
        {
            RudderInput = SheetTrimDelta = HalyardDelta = 0f;
            CameraOrbitDelta = Vector2.zero;
            HalyardStep = ReefStep = SheetCycleStep = 0;
            AmidshipsPressed = AutopilotPressed = EnginePressed = AnchorPressed = ViewPressed = MenuPressed = SecurePressed = MooringPressed = false;
        }
    }
}
