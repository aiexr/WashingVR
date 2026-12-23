using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace WashingVR.XR
{
    public interface IHandInput : IDisposable
    {
        event Action<Vector3, double> Moved;
        event Action<bool, Vector3, double> TriggerChanged;
        bool Tracked { get; }
        bool Fingertip { get; }
        bool TapHeld { get; }
        void Poll();
        bool TryJoint(int index, out Vector3 position, out float radius);
        Vector3 Position { get; }
        void BindTap(string path);
        void Pulse(float amplitude, float duration);
        void StopPulse();
    }

    public sealed class HandInput : IHandInput
    {
        readonly InputAction motion, trigger;
        readonly bool right;
        bool pulsing;
        XRHand trackedHand;
        public event Action<Vector3, double> Moved;
        public event Action<bool, Vector3, double> TriggerChanged;
        public Vector3 Position { get; private set; }
        public bool Fingertip { get; private set; }
        public bool TapHeld => !Fingertip && trigger.IsPressed();
        public bool Tracked => Fingertip || ControllerTracked;
        bool ControllerTracked
        {
            get
            {
                var device = right ? XRController.rightHand : XRController.leftHand;
                return device != null && device.isTracked.isPressed &&
                       (device.trackingState.ReadValue() & 1) != 0;
            }
        }

        // Called once before processing input, after the dynamic XR Hands update.
        // The joint and controller poses share the headset's tracking space.
        public void Poll()
        {
            bool wasFinger = Fingertip;
            Fingertip = false;
            if (ControllerTracked)
            {
                if (wasFinger)
                    Position = Tip(right ? XRController.rightHand : XRController.leftHand);
                return;
            }
            if (pulsing) StopPulse();
            var subsystem = HandTracking.subsystem;
            if (subsystem == null || !subsystem.running) return;
            var flags = right ? XRHandSubsystem.UpdateSuccessFlags.RightHandJoints :
                XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints;
            if ((subsystem.updateSuccessFlags & flags) == 0) return;
            trackedHand = right ? subsystem.rightHand : subsystem.leftHand;
            Fingertip = trackedHand.isTracked;
        }

        public bool TryJoint(int index, out Vector3 position, out float radius)
        {
            var joint = trackedHand.GetJoint(XRHandJointIDUtility.FromIndex(index));
            bool valid = joint.TryGetPose(out var pose);
            position = pose.position;
            joint.TryGetRadius(out radius);
            return valid;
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

        static Vector3 Tip(XRController device)
        {
            Vector3 p = device.devicePosition.ReadValue();
            return (device.trackingState.ReadValue() & 2) != 0
                ? p + device.deviceRotation.ReadValue() * new Vector3(0, .018f, .075f) : p;
        }

        void OnTrigger(InputAction.CallbackContext context)
        {
            if (Fingertip || !ControllerTracked) return;
            Position = Tip((XRController)context.control.device);
            TriggerChanged?.Invoke(context.performed, Position, context.time);
        }

        void OnMotion(InputAction.CallbackContext context)
        {
            if (Fingertip || !ControllerTracked) return;
            Position = Tip((XRController)context.control.device);
            Moved?.Invoke(Position, context.time);
        }

        UnityEngine.XR.InputDevice Device => UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
            right ? UnityEngine.XR.XRNode.RightHand : UnityEngine.XR.XRNode.LeftHand);

        public void Pulse(float amplitude, float duration)
        {
            if (Fingertip || !ControllerTracked) return;
            pulsing = true;
            if (HapticsUtility.SendHapticImpulse(amplitude, duration,
                right ? HapticsUtility.Controller.Right : HapticsUtility.Controller.Left)) return;

            var device = Device;
            if (device.isValid && device.TryGetHapticCapabilities(out var capabilities) &&
                capabilities.supportsImpulse && capabilities.numChannels > 0)
                device.SendHapticImpulse(0, amplitude, duration);
        }

        public void StopPulse()
        {
            pulsing = false;
            var device = Device;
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
