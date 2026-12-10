using UnityEngine;
using UnityEngine.InputSystem;

namespace FromNothing.Game
{
    /// <summary>
    /// Code-defined input actions (keyboard/mouse + gamepad). Binding overrides persist in PlayerPrefs so the
    /// settings screen can offer remapping.
    /// </summary>
    public sealed class GameInput : System.IDisposable
    {
        private const string OverridesKey = "fn.input.overrides";

        public readonly InputActionMap Player;
        public readonly InputAction Move, Look, Jump, Sprint, Crouch, Interact, Primary, Secondary, Inventory, Pause, Scroll;
        public readonly InputAction[] Hotbar = new InputAction[8];

        public GameInput()
        {
            Player = new InputActionMap("Player");
            Move = Player.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");
            Look = Player.AddAction("Look", InputActionType.Value);
            Look.AddBinding("<Mouse>/delta");
            Look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=12,y=12)");
            Jump = Player.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            Jump.AddBinding("<Gamepad>/buttonSouth");
            Sprint = Player.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            Sprint.AddBinding("<Gamepad>/leftStickPress");
            Crouch = Player.AddAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            Crouch.AddBinding("<Keyboard>/c");
            Crouch.AddBinding("<Gamepad>/buttonEast");
            Interact = Player.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            Interact.AddBinding("<Gamepad>/buttonWest");
            Primary = Player.AddAction("Primary", InputActionType.Button, "<Mouse>/leftButton");
            Primary.AddBinding("<Gamepad>/rightTrigger");
            Secondary = Player.AddAction("Secondary", InputActionType.Button, "<Mouse>/rightButton");
            Secondary.AddBinding("<Gamepad>/leftTrigger");
            Inventory = Player.AddAction("Inventory", InputActionType.Button, "<Keyboard>/tab");
            Inventory.AddBinding("<Keyboard>/i");
            Inventory.AddBinding("<Gamepad>/buttonNorth");
            Pause = Player.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");
            Scroll = Player.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            for (int i = 0; i < Hotbar.Length; i++)
                Hotbar[i] = Player.AddAction("Hotbar" + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1));
            LoadOverrides();
        }

        public void Enable() => Player.Enable();
        public void Disable() => Player.Disable();

        public void LoadOverrides()
        {
            var json = PlayerPrefs.GetString(OverridesKey, "");
            if (!string.IsNullOrEmpty(json)) Player.LoadBindingOverridesFromJson(json);
        }

        public void SaveOverrides()
        {
            PlayerPrefs.SetString(OverridesKey, Player.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public void Dispose() => Player.Dispose();
    }
}
