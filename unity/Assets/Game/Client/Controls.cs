using System;
using System.Collections.Generic;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NotMyBag.Client
{
    /// <summary>Keyboard, mouse and controller in one place. Nothing else in the game reads a device.</summary>
    public static class Controls
    {
        private const float DegreesPerCount = 0.08f, StickDegreesPerSecond = 200f, ShoutAfter = 0.35f;

        private static readonly Dictionary<Act, (InputAction Keys, InputAction Pad)> Actions = new Dictionary<Act, (InputAction, InputAction)>();
        private static readonly InputAction[] Digits = new InputAction[8];
        private static InputAction _move, _look, _stickMove, _stickLook;
        private static Latch _run, _crouch, _padRun;
        private static float _wheelAt = -1f;
        private static bool _shouted, _taken;
        private static int _freedIn = -1;

        /// <summary>True when the last thing touched was a controller. The keys on the screen follow it.</summary>
        public static bool UsesPad { get; set; }
        /// <summary>A short press of the wheel key.</summary>
        public static bool WheelTapped { get; private set; }
        /// <summary>The moment when the wheel key has been held long enough to shout.</summary>
        public static bool Shouts { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            foreach (var act in DefaultKeys.All.Keys) Actions[act] = (New(DefaultKeys.KeyOf(act, Settings.Now.Keys)), New(DefaultKeys.All[act].Pad));
            _look = New("<Mouse>/delta", InputActionType.Value);
            _stickMove = New("<Gamepad>/leftStick", InputActionType.Value);
            _stickLook = New("<Gamepad>/rightStick", InputActionType.Value);
            for (var i = 0; i < Digits.Length; i++) Digits[i] = New($"<Keyboard>/{i + 1}");
            Settings.Changed += Rebind;
            Rebind();
            InputSystem.onAfterUpdate += Step;
        }

        private static InputAction New(string path, InputActionType type = InputActionType.Button)
        {
            var action = new InputAction(type: type, binding: path == "" ? null : path);
            action.Enable();
            return action;
        }

        private static void Rebind()
        {
            foreach (var (act, pair) in Actions)
                if (DefaultKeys.All[act].Keys != "") pair.Keys.ApplyBindingOverride(0, DefaultKeys.KeyOf(act, Settings.Now.Keys));
            // Whoever walks with other keys also goes through the menus with them.
            var menus = InputSystem.actions?.FindAction("UI/Navigate");
            if (menus == null) return;
            foreach (var act in new[] { Act.Forward, Act.Back, Act.Left, Act.Right })
                for (var i = 0; i < menus.bindings.Count; i++)
                    if (menus.bindings[i].path == DefaultKeys.All[act].Keys) menus.ApplyBindingOverride(i, DefaultKeys.KeyOf(act, Settings.Now.Keys));
        }

        private static void Step()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            var (keys, pad) = Actions[Act.Wheel];
            WheelTapped = Shouts = false;
            // At a few pictures a second, a short press is over before anybody looks.
            var isTap = _wheelAt < 0f && !keys.IsPressed() && !pad.IsPressed() && (keys.WasPressedThisFrame() || pad.WasPressedThisFrame());
            if (isTap) WheelTapped = true;
            else if (keys.IsPressed() || pad.IsPressed())
            {
                if (_wheelAt < 0f) (_wheelAt, _shouted) = (Time.unscaledTime, false);
                Shouts = !_shouted && Time.unscaledTime - _wheelAt >= ShoutAfter;
                _shouted |= Shouts;
            }
            else if (_wheelAt >= 0f)
            {
                WheelTapped = !_shouted;
                _wheelAt = -1f;
            }
            foreach (var one in Actions.Values)
            {
                if (one.Pad.WasPressedThisFrame()) UsesPad = true;
                if (one.Keys.WasPressedThisFrame()) UsesPad = false;
            }
            if (_stickMove.ReadValue<Vector2>().sqrMagnitude > 0.1f || _stickLook.ReadValue<Vector2>().sqrMagnitude > 0.1f) UsesPad = true;
            else if (_look.ReadValue<Vector2>().sqrMagnitude > 4f) UsesPad = false;
        }

        /// <summary>Something over the game, such as the wheel, uses the keys. People can still walk and talk.</summary>
        public static bool Taken
        {
            get => _taken;
            set => (_taken, _freedIn) = (value, value ? _freedIn : Time.frameCount);
        }

        // The press that closed the wheel is still down in the same frame.
        private static bool IsFree => !_taken && Time.frameCount != _freedIn;

        /// <summary>1 to 8 in the row above the letters, or 0.</summary>
        public static int Digit => Array.FindIndex(Digits, d => d != null && d.WasPressedThisFrame()) + 1;

        /// <summary>The stick that looks around, to choose with it.</summary>
        public static Vector2 Pointing => _stickLook?.ReadValue<Vector2>() ?? Vector2.zero;

        /// <summary>For what a keyboard and a controller do with keys of different actions.</summary>
        public static bool Pressed(Act keys, Act pad) => (Actions.TryGetValue(keys, out var a) && a.Keys.WasPressedThisFrame()) || (Actions.TryGetValue(pad, out var b) && b.Pad.WasPressedThisFrame());

        public static bool Pressed(Act act) => Actions.TryGetValue(act, out var a) && (a.Keys.WasPressedThisFrame() || a.Pad.WasPressedThisFrame());
        public static bool Held(Act act) => Actions.TryGetValue(act, out var a) && (a.Keys.IsPressed() || a.Pad.IsPressed());

        /// <summary>X to the right, Y forward.</summary>
        public static Vector2 Move
        {
            get
            {
                float Axis(Act more, Act less) => (Held(more) ? 1f : 0f) - (Held(less) ? 1f : 0f);
                var keys = new Vector2(Axis(Act.Right, Act.Left), Axis(Act.Forward, Act.Back));
                return keys != Vector2.zero || _stickMove == null ? keys : _stickMove.ReadValue<Vector2>();
            }
        }

        /// <summary>Degrees this frame: to the right, and up.</summary>
        public static Vector2 Look
        {
            get
            {
                if (_look == null || Taken) return Vector2.zero;
                var stick = _stickLook.ReadValue<Vector2>();
                // Slow near the middle, to aim at small things.
                var turn = _look.ReadValue<Vector2>() * DegreesPerCount + stick * (stick.magnitude * StickDegreesPerSecond * Time.unscaledDeltaTime);
                return new Vector2(turn.x, Settings.Now.InvertY ? -turn.y : turn.y) * Settings.Now.Sensitivity;
            }
        }

        public static bool Runs(bool moving)
        {
            if (!Actions.TryGetValue(Act.Run, out var a)) return false;
            // On a controller one press runs until they stop, because nobody can hold a stick down and steer it.
            if (!moving) { _padRun.Release(); if (Settings.Now.RunToggles) _run.Release(); }
            return _run.Step(a.Keys.IsPressed(), Settings.Now.RunToggles) | (_padRun.Step(a.Pad.IsPressed(), true) && moving);
        }

        // B also closes the wheel, says the third phrase of a trial and leaves the pause. With one touch to crouch, only a press that is for the feet counts.
        public static bool Crouches() => _crouch.Step(Held(Act.Crouch) && (!Settings.Now.CrouchToggles || (Pressed(Act.Crouch) && IsFree && !Walker.Frozen)), Settings.Now.CrouchToggles);

        /// <summary>The button of an action on a controller, or empty.</summary>
        public static string ButtonOf(Act act) => DefaultKeys.All[act].Pad == "" || !Actions.TryGetValue(act, out var a) ? "" : Printed(a.Pad);

        /// <summary>B or Start: out of whatever waits for a key that a controller does not have.</summary>
        public static bool PadGivesUp => Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame);

        // What Unity calls them does not fit on a key.
        private static readonly Dictionary<string, string> Brief = new Dictionary<string, string>
        {
            ["<Gamepad>/dpad/up"] = "↑", ["<Gamepad>/dpad/down"] = "↓", ["<Gamepad>/dpad/left"] = "←", ["<Gamepad>/dpad/right"] = "→", ["<Gamepad>/leftStickPress"] = "LS",
            // Windows says "Seta Esquerda" and "Barra De Espaços".
            ["<Keyboard>/upArrow"] = "↑", ["<Keyboard>/downArrow"] = "↓", ["<Keyboard>/leftArrow"] = "←", ["<Keyboard>/rightArrow"] = "→",
            ["<Keyboard>/leftShift"] = "Shift", ["<Keyboard>/rightShift"] = "Shift", ["<Keyboard>/leftCtrl"] = "Ctrl", ["<Keyboard>/rightCtrl"] = "Ctrl", ["<Keyboard>/leftAlt"] = "Alt", ["<Keyboard>/rightAlt"] = "Alt Gr",
            ["<Keyboard>/enter"] = "Enter", ["<Keyboard>/numpadEnter"] = "Enter", ["<Keyboard>/backspace"] = "Back", ["<Keyboard>/tab"] = "Tab", ["<Keyboard>/capsLock"] = "Caps", ["<Keyboard>/escape"] = "Esc",
            ["<Keyboard>/insert"] = "Ins", ["<Keyboard>/delete"] = "Del", ["<Keyboard>/home"] = "Home", ["<Keyboard>/end"] = "End", ["<Keyboard>/pageUp"] = "PgUp", ["<Keyboard>/pageDown"] = "PgDn"
        };

        private static string Printed(InputAction action) => action.bindings.Count == 0 ? "" : action.bindings[0].effectivePath == "<Keyboard>/space" ? Say.Language == Say.English ? "Spc" : "Esp" : Brief.TryGetValue(action.bindings[0].effectivePath, out var brief) ? brief : action.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions);

        /// <summary>What is printed on the key or the button, for the device in use.</summary>
        public static string NameOf(Act act)
        {
            if (!Actions.TryGetValue(act, out var a)) return "";
            return Printed(UsesPad && DefaultKeys.All[act].Pad != "" ? a.Pad : a.Keys);
        }
    }
}
