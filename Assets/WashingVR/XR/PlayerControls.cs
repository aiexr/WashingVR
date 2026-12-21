using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace WashingVR.XR
{
    public sealed class PlayerControls : IDisposable
    {
        readonly InputActionMap map = new InputActionMap("WashingVR");
        readonly InputAction start, center, leftStick, rightStick, lights, mode;
        public bool Start => start.WasPressedThisFrame();
        public bool Center => center.WasPressedThisFrame();
        public bool NextMode => mode.WasPressedThisFrame();
        public bool ToggleLights => lights.WasPressedThisFrame();
        public Vector2 Placement => leftStick.ReadValue<Vector2>();
        public Vector2 Scale => rightStick.ReadValue<Vector2>();
        public event Action<int, double> PreviewTap;

        public PlayerControls(Camera head)
        {
            var driver = head.gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput = Pose("Position", "centerEyePosition");
            driver.rotationInput = Pose("Rotation", "centerEyeRotation");
            driver.trackingStateInput = Pose("Tracking", "trackingState");

            start = map.AddAction("Start", InputActionType.Button, "<XRController>{RightHand}/gripPressed");
            start.AddBinding("<Keyboard>/space");
            center = map.AddAction("Center", InputActionType.Button, "<XRController>{LeftHand}/gripPressed");
            center.AddBinding("<Keyboard>/r");
            mode = map.AddAction("Mode", InputActionType.Button, "<XRController>/secondaryButton");
            mode.AddBinding("<Keyboard>/m");
            lights = map.AddAction("Lights", InputActionType.Button, "<XRController>/primaryButton");
            lights.AddBinding("<Keyboard>/l");
            leftStick = map.AddAction("Placement", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
            leftStick.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            rightStick = map.AddAction("Scale", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
            for (int i = 0; i < 8; i++)
            {
                int zone = i;
                map.AddAction("Tap" + i, InputActionType.Button, "<Keyboard>/" + (i + 1))
                    .performed += context => PreviewTap?.Invoke(zone, context.time);
            }
            map.Enable();
        }

        static InputActionProperty Pose(string name, string control) =>
            new InputActionProperty(new InputAction(name, InputActionType.Value, "<XRHMD>/" + control));

        public void Dispose() => map.Dispose();
    }
}
