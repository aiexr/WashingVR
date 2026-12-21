using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace WashingVR.XR
{
    public interface IHandInput : IDisposable
    {
        event Action<Vector3, double> Moved;
        event Action<bool, Vector3, double> TriggerChanged;
        bool Tracked { get; }
        Vector3 Position { get; }
        void BindTap(string path);
        void Pulse();
        void StopPulse();
    }

    public sealed class HandInput : IHandInput
    {
        readonly InputAction motion, trigger;
        readonly bool right;
        public event Action<Vector3, double> Moved;
        public event Action<bool, Vector3, double> TriggerChanged;
        public Vector3 Position { get; private set; }
        public bool Tracked
        {
            get
            {
                var device = right ? XRController.rightHand : XRController.leftHand;
                return device != null && device.isTracked.isPressed &&
                       (device.trackingState.ReadValue() & 1) != 0;
            }
        }

        public HandInput(bool right)
        {
            this.right = right;
            string role = right ? "{RightHand}" : "{LeftHand}";
            motion = new InputAction("Motion", InputActionType.PassThrough,
                "<XRController>" + role + "/devicePosition");
            motion.performed += OnMotion;
            motion.Enable();
            trigger = new InputAction("Tap", InputActionType.Button, "<XRController>" + role + "/triggerPressed");
            trigger.performed += OnTrigger;
            trigger.canceled += OnTrigger;
            trigger.Enable();
        }

        public void BindTap(string path)
        {
            trigger.Disable();
            trigger.ApplyBindingOverride(0, path);
            trigger.Enable();
        }

        void OnTrigger(InputAction.CallbackContext context)
        {
            if (!Tracked) return;
            Position = ((XRController)context.control.device).devicePosition.ReadValue();
            TriggerChanged?.Invoke(context.performed, Position, context.time);
        }

        void OnMotion(InputAction.CallbackContext context)
        {
            if (!Tracked) return;
            Position = context.ReadValue<Vector3>();
            Moved?.Invoke(Position, context.time);
        }

        public void Pulse() => HapticsUtility.SendHapticImpulse(.42f, .025f,
            right ? HapticsUtility.Controller.Right : HapticsUtility.Controller.Left);

        public void StopPulse()
        {
            var node = right ? UnityEngine.XR.XRNode.RightHand : UnityEngine.XR.XRNode.LeftHand;
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid) device.StopHaptics();
        }

        public void Dispose()
        {
            trigger.performed -= OnTrigger;
            trigger.canceled -= OnTrigger;
            trigger.Dispose();
            motion.Dispose();
        }
    }
}
