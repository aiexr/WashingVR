using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
using WashingVR.Core;

namespace WashingVR.XR
{
    public sealed class PlayerControls : IDisposable
    {
        readonly InputActionMap map = new InputActionMap("WashingVR");
        readonly InputAction start, pause, center, leftStick, rightStick, lights, mode;
        readonly InputAction[] keyboard = new InputAction[12];
        public ControlLayout Layout { get; } = new ControlLayout();
        const string Preferences = "WashingVR.bindings.v1.";
        public bool Start => start.WasPressedThisFrame();
        public bool KeyboardStart => Start && start.activeControl?.device is Keyboard;
        public bool KeyboardCenter => Center && center.activeControl?.device is Keyboard;
        public bool Pause => pause.WasPressedThisFrame();
        public bool Center => center.WasPressedThisFrame();
        public bool NextMode => mode.WasPressedThisFrame();
        public bool ToggleLights => lights.WasPressedThisFrame();
        public Vector2 Placement => leftStick.ReadValue<Vector2>();
        public float SpeedAxis => rightStick.ReadValue<Vector2>().y;
        public event Action<int, double> PreviewTap;

        public PlayerControls(Camera head)
        {
            var driver = head.gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput = Pose("Position", "centerEyePosition");
            driver.rotationInput = Pose("Rotation", "centerEyeRotation");
            driver.trackingStateInput = Pose("Tracking", "trackingState");

            foreach (ControlDevice device in Enum.GetValues(typeof(ControlDevice)))
                Layout.Restore(device, PlayerPrefs.GetString(Preferences + device));

            pause = map.AddAction("Pause", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            pause.AddBinding("<Keyboard>/escape");
            start = keyboard[ControlLayout.Play] = map.AddAction("Start", InputActionType.Button);
            center = keyboard[ControlLayout.Center] = map.AddAction("Center", InputActionType.Button);
            mode = keyboard[ControlLayout.Mode] = map.AddAction("Mode", InputActionType.Button);
            lights = keyboard[ControlLayout.Lights] = map.AddAction("Lights", InputActionType.Button);
            leftStick = map.AddAction("Placement", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
            leftStick.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            rightStick = map.AddAction("Note speed", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
            for (int i = 0; i < 8; i++)
            {
                int zone = i;
                var tap = map.AddAction("Tap" + i, InputActionType.Button);
                tap.performed += context => PreviewTap?.Invoke(zone, context.time);
                keyboard[ControlLayout.FirstDot + i] = tap;
            }
            for (int i = 0; i < keyboard.Length; ++i)
                keyboard[i].AddBinding(Layout.Path(ControlDevice.Keyboard, i));
            foreach (var device in new[] { ControlDevice.Left, ControlDevice.Right })
            {
                (device == ControlDevice.Left ? center : start).AddBinding(Layout.Path(device, ControlLayout.HandShortcut));
                mode.AddBinding(Layout.Path(device, ControlLayout.HandMode));
                lights.AddBinding(Layout.Path(device, ControlLayout.HandLights));
            }
            map.Enable();
        }

        public void SaveBindings(ControlDevice device, IHandInput[] hands)
        {
            map.Disable();
            if (device == ControlDevice.Keyboard)
            {
                for (int i = 0; i < keyboard.Length; i++)
                    keyboard[i].ApplyBindingOverride(0, Layout.Path(device, i));
            }
            else
            {
                int hand = device == ControlDevice.Left ? 0 : 1;
                (hand == 0 ? center : start).ApplyBindingOverride(1, Layout.Path(device, ControlLayout.HandShortcut));
                mode.ApplyBindingOverride(hand + 1, Layout.Path(device, ControlLayout.HandMode));
                lights.ApplyBindingOverride(hand + 1, Layout.Path(device, ControlLayout.HandLights));
                hands[hand].BindTap(Layout.Path(device, ControlLayout.HandTap));
            }
            map.Enable();
            PlayerPrefs.SetString(Preferences + device, Layout.Save(device));
            PlayerPrefs.Save();
        }

        public static bool Pressed(int hand, string control) => Button(hand, control)?.wasPressedThisFrame == true;
        public static bool Held(int hand, string control) => Button(hand, control)?.isPressed == true;

        static ButtonControl Button(int hand, string control)
        {
            var device = hand == 0 ? XRController.leftHand : XRController.rightHand;
            return device != null ? device.TryGetChildControl<ButtonControl>(control) : null;
        }

        public static string Capture(ControlDevice target)
        {
            if (target == ControlDevice.Keyboard)
            {
                if (Keyboard.current == null) return null;
                foreach (var key in Keyboard.current.allKeys)
                    if (key.wasPressedThisFrame && ControlLayout.Allowed(target, key.name)) return key.name;
            }
            else
            {
                int hand = target == ControlDevice.Left ? 0 : 1;
                if (Pressed(hand, "gripPressed")) return "gripPressed";
                if (Pressed(hand, "primaryButton")) return "primaryButton";
                if (Pressed(hand, "secondaryButton")) return "secondaryButton";
                if (Pressed(hand, "triggerPressed")) return "triggerPressed";
            }
            return null;
        }

        static InputActionProperty Pose(string name, string control) =>
            new InputActionProperty(new InputAction(name, InputActionType.Value, "<XRHMD>/" + control));

        public void Dispose() => map.Dispose();
    }
}
