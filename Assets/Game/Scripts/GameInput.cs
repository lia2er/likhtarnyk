using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Likhtarnyk
{
    public enum ControlScheme { Keyboard, Gamepad, Touch }
    public enum KeySlot { Up, Down, Left, Right, Dash, Pause, Reroll }

    /// <summary>Керування під час ночі. Меню працює через стандартний EventSystem.</summary>
    public sealed class GameInput : IDisposable
    {
        readonly InputAction move = new InputAction("Move", InputActionType.Value);
        readonly InputAction dash = Button("Dash", "<Keyboard>/space", "<Keyboard>/leftShift", "<Gamepad>/buttonSouth", "<Gamepad>/rightTrigger");
        readonly InputAction pause = Button("Pause", "<Keyboard>/escape", "<Keyboard>/p", "<Gamepad>/start");
        readonly InputAction reroll = Button("Reroll", "<Keyboard>/r", "<Gamepad>/buttonNorth");
        readonly InputAction back = Button("Back", "<Gamepad>/buttonEast", "<Keyboard>/escape", "<Keyboard>/backspace");
        readonly InputAction use = Button("Use", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        readonly InputAction previousTab = Button("Previous Tab", "<Gamepad>/leftShoulder", "<Keyboard>/pageUp");
        readonly InputAction nextTab = Button("Next Tab", "<Gamepad>/rightShoulder", "<Keyboard>/pageDown");
        readonly InputAction[] cards =
        {
            Button("Card1", "<Keyboard>/1", "<Keyboard>/numpad1"),
            Button("Card2", "<Keyboard>/2", "<Keyboard>/numpad2"),
            Button("Card3", "<Keyboard>/3", "<Keyboard>/numpad3")
        };
        InputActionRebindingExtensions.RebindingOperation rebinding;
        float lastTouch = -10f;

        /// <summary>Чим грають просто зараз. Перемикається само, щойно торкнутися іншого пристрою.</summary>
        public ControlScheme Scheme { get; private set; }
        public event Action SchemeChanged = delegate { };

        public Vector2 Move => move.ReadValue<Vector2>();
        public bool Dash => dash.WasPressedThisFrame();
        public bool Pause => pause.WasPressedThisFrame();
        public bool Reroll => reroll.WasPressedThisFrame();
        /// <summary>Заговорити чи відкрити в шинку.</summary>
        public bool Use => use.WasPressedThisFrame();
        /// <summary>«Назад» у меню: Esc або B.</summary>
        public bool Back => back.WasPressedThisFrame();
        /// <summary>Бокові кнопки: –1 ліва, 1 права.</summary>
        public int TabStep => nextTab.WasPressedThisFrame() ? 1 : previousTab.WasPressedThisFrame() ? -1 : 0;
        public bool Card(int index) => cards[index].WasPressedThisFrame();
        public bool IsRebinding => rebinding != null;

        public GameInput()
        {
            move.AddCompositeBinding("2DVector") // прив'язки 1–4 цього набору можна змінити
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");
            move.AddBinding("<Gamepad>/dpad");
            ForEach(action => action.Enable());
            Scheme = GuessScheme();
        }

        public void Dispose()
        {
            rebinding?.Dispose();
            ForEach(action => action.Dispose());
        }

        // ---------- Пристрій ----------

        /// <summary>Що показати до першого натискання.</summary>
        static ControlScheme GuessScheme()
        {
            if (Application.isMobilePlatform) return ControlScheme.Touch;
            if (Keyboard.current != null) return ControlScheme.Keyboard;
            if (Gamepad.current != null) return ControlScheme.Gamepad;
            return Touchscreen.current != null ? ControlScheme.Touch : ControlScheme.Keyboard;
        }

        public void Tick()
        {
            var next = Scheme;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                next = ControlScheme.Touch;
                lastTouch = Time.unscaledTime;
            }
            else if (IsGamepadUsed()) next = ControlScheme.Gamepad;
            else if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) next = ControlScheme.Keyboard;
            // Після дотику браузер ще вигадує рухи миші — їх не слухаємо.
            else if (Mouse.current != null && Time.unscaledTime - lastTouch > 1f
                     && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.delta.ReadValue().sqrMagnitude > 16f)) next = ControlScheme.Keyboard;
            if (next == Scheme) return;
            Scheme = next;
            SchemeChanged();
        }

        static bool IsGamepadUsed()
        {
            var pad = Gamepad.current;
            if (pad == null) return false;
            return pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.rightStick.ReadValue().sqrMagnitude > 0.25f || pad.dpad.ReadValue().sqrMagnitude > 0.25f
                || pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonNorth.isPressed || pad.buttonWest.isPressed
                || pad.startButton.isPressed || pad.selectButton.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.rightTrigger.isPressed;
        }

        /// <summary>Як підписати дію на поточному пристрої; для сенсорного екрана — порожньо.</summary>
        public string Prompt(KeySlot slot)
        {
            if (Scheme == ControlScheme.Touch) return "";
            if (Scheme == ControlScheme.Keyboard) return KeyName(PathOf(slot));
            var pad = Gamepad.current;
            switch (slot)
            {
                case KeySlot.Dash: return ButtonName(pad?.buttonSouth, "A");
                case KeySlot.Reroll: return ButtonName(pad?.buttonNorth, "Y");
                case KeySlot.Pause: return "Start";
                default: return L.T("Лівий стік");
            }
        }

        public string UsePrompt => Scheme == ControlScheme.Gamepad ? ButtonName(Gamepad.current?.buttonSouth, "A") : "E";

        /// <summary>Назва з самого геймпада (на PlayStation інша), а для безіменного — як на Xbox.</summary>
        static string ButtonName(InputControl button, string fallback)
        {
            string name = button?.displayName;
            return string.IsNullOrEmpty(name) || name.StartsWith("Button") ? fallback : name;
        }

        /// <summary>«WASD», «Лівий стік» або «Стік ліворуч».</summary>
        public string MovePrompt
        {
            get
            {
                if (Scheme == ControlScheme.Gamepad) return L.T("Лівий стік");
                if (Scheme == ControlScheme.Touch) return L.T("Палець ліворуч");
                string up = Prompt(KeySlot.Up), left = Prompt(KeySlot.Left), down = Prompt(KeySlot.Down), right = Prompt(KeySlot.Right);
                bool letters = up.Length == 1 && left.Length == 1 && down.Length == 1 && right.Length == 1;
                return letters ? up + left + down + right : $"{up}, {left}, {down}, {right}";
            }
        }

        // ---------- Перепризначення ----------

        (InputAction action, int binding) Locate(KeySlot slot)
        {
            switch (slot)
            {
                case KeySlot.Dash: return (dash, 0);
                case KeySlot.Pause: return (pause, 0);
                case KeySlot.Reroll: return (reroll, 0);
                default: return (move, 1 + (int)slot);
            }
        }

        public void ApplyKeys(string[] paths)
        {
            foreach (KeySlot slot in Enum.GetValues(typeof(KeySlot)))
            {
                var (action, binding) = Locate(slot);
                string path = paths[(int)slot];
                if (string.IsNullOrEmpty(path)) action.RemoveBindingOverride(binding);
                else action.ApplyBindingOverride(binding, path);
            }
        }

        public string PathOf(KeySlot slot)
        {
            var (action, binding) = Locate(slot);
            return action.bindings[binding].effectivePath;
        }

        /// <summary>Чекає на клавішу. Якщо вона вже зайнята, клавіші міняються місцями.</summary>
        public void Rebind(KeySlot slot, string[] paths, Action done)
        {
            if (rebinding != null) return;
            var (action, binding) = Locate(slot);
            string old = PathOf(slot);
            action.Disable();
            rebinding = action.PerformInteractiveRebinding(binding)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithTimeout(6f)
                .OnComplete(_ => Finish(true))
                .OnCancel(_ => Finish(false));
            rebinding.Start();

            void Finish(bool changed)
            {
                rebinding.Dispose();
                rebinding = null;
                if (changed) Assign(slot, PathOf(slot), old, paths);
                ApplyKeys(paths);
                action.Enable();
                done();
            }
        }

        void Assign(KeySlot slot, string path, string old, string[] paths)
        {
            foreach (KeySlot other in Enum.GetValues(typeof(KeySlot)))
                if (other != slot && PathOf(other) == path) paths[(int)other] = old;
            paths[(int)slot] = path;
        }

        /// <summary>Назва клавіші для людини.</summary>
        public static string KeyName(string path)
        {
            string name = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            switch (name)
            {
                case "Space": return L.T("Пробіл");
                case "Escape": return "Esc";
                case "Left Shift": return L.T("Лівий Shift");
                case "Right Shift": return L.T("Правий Shift");
                case "Up Arrow": return L.T("Стрілка вгору");
                case "Down Arrow": return L.T("Стрілка вниз");
                case "Left Arrow": return L.T("Стрілка вліво");
                case "Right Arrow": return L.T("Стрілка вправо");
                default: return name.Length == 1 ? name.ToUpperInvariant() : name;
            }
        }

        void ForEach(Action<InputAction> action)
        {
            action(move);
            action(dash);
            action(pause);
            action(reroll);
            action(back);
            action(use);
            action(previousTab);
            action(nextTab);
            foreach (var card in cards) action(card);
        }

        static InputAction Button(string name, params string[] paths)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (var path in paths) action.AddBinding(path);
            return action;
        }
    }
}
