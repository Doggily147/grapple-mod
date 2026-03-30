using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;

namespace GrappleArena
{
    // VR input abstraction — auto-detects VR headset and provides unified input
    // Falls back to keyboard/mouse when no VR is detected
    public static class VRInput
    {
        private static bool? vrActive = null;
        private static InputDevice leftHand;
        private static InputDevice rightHand;
        private static InputDevice head;

        // Thresholds
        private const float TriggerThreshold = 0.5f;
        private const float GripThreshold = 0.5f;

        // Previous frame state for "down" detection
        private static bool prevLeftTrigger, prevRightTrigger;
        private static bool prevLeftGrip, prevRightGrip;
        private static bool prevLeftPrimary, prevRightPrimary;
        private static bool prevLeftSecondary, prevRightSecondary;
        private static bool prevLeftStickClick, prevRightStickClick;

        // ======================== VR DETECTION ========================
        public static bool IsVR
        {
            get
            {
                if (vrActive == null)
                    vrActive = XRSettings.isDeviceActive && XRSettings.loadedDeviceName != "" && XRSettings.loadedDeviceName != "None";
                return vrActive.Value;
            }
        }

        public static void Refresh()
        {
            vrActive = XRSettings.isDeviceActive && XRSettings.loadedDeviceName != "" && XRSettings.loadedDeviceName != "None";
            if (vrActive.Value)
            {
                var leftDevices = new List<InputDevice>();
                InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, leftDevices);
                if (leftDevices.Count > 0) leftHand = leftDevices[0];

                var rightDevices = new List<InputDevice>();
                InputDevices.GetDevicesAtXRNode(XRNode.RightHand, rightDevices);
                if (rightDevices.Count > 0) rightHand = rightDevices[0];

                var headDevices = new List<InputDevice>();
                InputDevices.GetDevicesAtXRNode(XRNode.Head, headDevices);
                if (headDevices.Count > 0) head = headDevices[0];
            }
        }

        // ======================== CONTROLLER TRACKING ========================
        public static Vector3 LeftHandPosition
        {
            get
            {
                Vector3 pos;
                if (IsVR && leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
                    return Camera.main.transform.parent != null
                        ? Camera.main.transform.parent.TransformPoint(pos)
                        : pos;
                return Vector3.zero;
            }
        }

        public static Vector3 RightHandPosition
        {
            get
            {
                Vector3 pos;
                if (IsVR && rightHand.isValid && rightHand.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
                    return Camera.main.transform.parent != null
                        ? Camera.main.transform.parent.TransformPoint(pos)
                        : pos;
                return Vector3.zero;
            }
        }

        public static Quaternion LeftHandRotation
        {
            get
            {
                Quaternion rot;
                if (IsVR && leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
                    return Camera.main.transform.parent != null
                        ? Camera.main.transform.parent.rotation * rot
                        : rot;
                return Quaternion.identity;
            }
        }

        public static Quaternion RightHandRotation
        {
            get
            {
                Quaternion rot;
                if (IsVR && rightHand.isValid && rightHand.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
                    return Camera.main.transform.parent != null
                        ? Camera.main.transform.parent.rotation * rot
                        : rot;
                return Quaternion.identity;
            }
        }

        public static Vector3 LeftHandForward { get { return LeftHandRotation * Vector3.forward; } }
        public static Vector3 RightHandForward { get { return RightHandRotation * Vector3.forward; } }

        // ======================== BUTTON STATES ========================
        static float GetTrigger(InputDevice dev)
        {
            float val;
            if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.trigger, out val)) return val;
            return 0f;
        }

        static float GetGrip(InputDevice dev)
        {
            float val;
            if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.grip, out val)) return val;
            return 0f;
        }

        static bool GetButton(InputDevice dev, InputFeatureUsage<bool> usage)
        {
            bool val;
            if (dev.isValid && dev.TryGetFeatureValue(usage, out val)) return val;
            return false;
        }

        static Vector2 GetStick(InputDevice dev)
        {
            Vector2 val;
            if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.primary2DAxis, out val)) return val;
            return Vector2.zero;
        }

        // ======================== UNIFIED INPUT API ========================

        // --- Left hand ---
        public static bool LeftTrigger { get { return IsVR ? GetTrigger(leftHand) > TriggerThreshold : Input.GetMouseButton(0); } }
        public static bool LeftTriggerDown { get { return IsVR ? (GetTrigger(leftHand) > TriggerThreshold && !prevLeftTrigger) : Input.GetMouseButtonDown(0); } }
        public static bool LeftGrip { get { return IsVR ? GetGrip(leftHand) > GripThreshold : false; } }
        public static bool LeftGripDown { get { return IsVR ? (GetGrip(leftHand) > GripThreshold && !prevLeftGrip) : false; } }
        public static bool LeftPrimary { get { return IsVR ? GetButton(leftHand, CommonUsages.primaryButton) : false; } }
        public static bool LeftPrimaryDown { get { return IsVR ? (GetButton(leftHand, CommonUsages.primaryButton) && !prevLeftPrimary) : false; } }
        public static bool LeftSecondary { get { return IsVR ? GetButton(leftHand, CommonUsages.secondaryButton) : false; } }
        public static bool LeftStick { get { return IsVR ? GetButton(leftHand, CommonUsages.primary2DAxisClick) : false; } }
        public static Vector2 LeftStickAxis { get { return IsVR ? GetStick(leftHand) : Vector2.zero; } }

        // --- Right hand ---
        public static bool RightTrigger { get { return IsVR ? GetTrigger(rightHand) > TriggerThreshold : Input.GetMouseButton(1); } }
        public static bool RightTriggerDown { get { return IsVR ? (GetTrigger(rightHand) > TriggerThreshold && !prevRightTrigger) : Input.GetMouseButtonDown(1); } }
        public static bool RightGrip { get { return IsVR ? GetGrip(rightHand) > GripThreshold : Input.GetMouseButton(2); } }
        public static bool RightGripDown { get { return IsVR ? (GetGrip(rightHand) > GripThreshold && !prevRightGrip) : Input.GetMouseButtonDown(2); } }
        public static bool RightPrimary { get { return IsVR ? GetButton(rightHand, CommonUsages.primaryButton) : false; } }
        public static bool RightPrimaryDown { get { return IsVR ? (GetButton(rightHand, CommonUsages.primaryButton) && !prevRightPrimary) : false; } }
        public static bool RightSecondary { get { return IsVR ? GetButton(rightHand, CommonUsages.secondaryButton) : false; } }
        public static bool RightStick { get { return IsVR ? GetButton(rightHand, CommonUsages.primary2DAxisClick) : false; } }
        public static Vector2 RightStickAxis { get { return IsVR ? GetStick(rightHand) : Vector2.zero; } }

        // --- Jump ---
        public static bool Jump { get { return IsVR ? (LeftPrimaryDown || GetButton(rightHand, CommonUsages.primaryButton) && !prevRightPrimary) : Input.GetKeyDown(KeyCode.Space); } }

        // --- Movement (left stick in VR, WASD in flat) ---
        public static Vector2 MoveAxis
        {
            get
            {
                if (IsVR) return LeftStickAxis;
                return new Vector2(
                    (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                    (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            }
        }

        // --- Snap turn (right stick in VR) ---
        public static float SnapTurn { get { return IsVR ? RightStickAxis.x : 0f; } }

        // --- Menu ---
        public static bool MenuDown { get { return IsVR ? (GetButton(leftHand, CommonUsages.menuButton) && !prevLeftSecondary) : Input.GetKeyDown(KeyCode.Escape); } }
        public static bool ModMenuDown { get { return IsVR ? (LeftStick && !prevLeftStickClick) : Input.GetKeyDown(KeyCode.F2); } }

        // ======================== FRAME UPDATE — call once per frame ========================
        public static void UpdatePrevState()
        {
            if (!IsVR) return;
            prevLeftTrigger = GetTrigger(leftHand) > TriggerThreshold;
            prevRightTrigger = GetTrigger(rightHand) > TriggerThreshold;
            prevLeftGrip = GetGrip(leftHand) > GripThreshold;
            prevRightGrip = GetGrip(rightHand) > GripThreshold;
            prevLeftPrimary = GetButton(leftHand, CommonUsages.primaryButton);
            prevRightPrimary = GetButton(rightHand, CommonUsages.primaryButton);
            prevLeftSecondary = GetButton(leftHand, CommonUsages.secondaryButton);
            prevRightSecondary = GetButton(rightHand, CommonUsages.secondaryButton);
            prevLeftStickClick = GetButton(leftHand, CommonUsages.primary2DAxisClick);
            prevRightStickClick = GetButton(rightHand, CommonUsages.primary2DAxisClick);
        }

        // ======================== HAPTICS ========================
        public static void VibrateLeft(float amplitude = 0.3f, float duration = 0.1f)
        {
            if (IsVR && leftHand.isValid)
                leftHand.SendHapticImpulse(0, amplitude, duration);
        }

        public static void VibrateRight(float amplitude = 0.3f, float duration = 0.1f)
        {
            if (IsVR && rightHand.isValid)
                rightHand.SendHapticImpulse(0, amplitude, duration);
        }

        public static void VibrateBoth(float amplitude = 0.5f, float duration = 0.15f)
        {
            VibrateLeft(amplitude, duration);
            VibrateRight(amplitude, duration);
        }
    }
}
