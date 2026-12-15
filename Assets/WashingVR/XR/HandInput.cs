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
        bool Tracked { get; }
        Vector3 Position { get; }
        void Pulse();
    }

    public sealed class HandInput : IHandInput
    {
        readonly InputAction motion;
        readonly bool right;
        public event Action<Vector3, double> Moved;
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
        }

        void OnMotion(InputAction.CallbackContext context)
        {
            if (!Tracked) return;
            Position = context.ReadValue<Vector3>();
            Moved?.Invoke(Position, context.time);
        }

        public void Pulse() => HapticsUtility.SendHapticImpulse(.42f, .025f,
            right ? HapticsUtility.Controller.Right : HapticsUtility.Controller.Left);

        public void Dispose() => motion.Dispose();
    }
}
