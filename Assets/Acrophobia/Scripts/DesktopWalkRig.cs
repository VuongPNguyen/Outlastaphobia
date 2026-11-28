// Outlastaphobia - Acrophobia level: keyboard and mouse stand-in for a headset.

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Lets the level be played in the Editor without a headset. It only switches itself on when no
    /// XR device is running, and never on a Quest build. Instead of moving the rig (which is what a
    /// joystick would do), it moves the HEAD inside the rig, exactly like a person walking around
    /// their room, so falling off the plank behaves the same as in the headset.
    ///   WASD / arrows: walk     hold right mouse: look     Shift: slow     Space: confirm     hold Esc: quit level
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class DesktopWalkRig : MonoBehaviour
    {
        public float eyeHeight = 1.68f;
        public float walkSpeed = 1.1f;
        public float slowSpeed = 0.35f;
        public float lookSensitivity = 0.15f;
        public float fieldOfView = 80f;
        public bool showHelp = true;

        /// <summary>True when this component is driving the head (no headset present).</summary>
        public static bool Active { get; private set; }

        /// <summary>Set to true to drive the head from code (automated tests) instead of the keyboard.</summary>
        [System.NonSerialized] public bool scripted;
        /// <summary>Head position inside the rig, in the rig's local space (y is ignored; eyeHeight is used).</summary>
        [System.NonSerialized] public Vector3 headLocalPosition;
        [System.NonSerialized] public float yaw;
        [System.NonSerialized] public float pitch;

        Transform head;

        void Awake()
        {
            Active = Application.platform != RuntimePlatform.Android && !XRSettings.isDeviceActive;
            if (!Active)
            {
                enabled = false;
                return;
            }

            var rig = GetComponentInChildren<OVRCameraRig>(true);
            if (rig != null)
            {
                head = rig.centerEyeAnchor;
                rig.enabled = false; // otherwise it resets the anchors to the (absent) headset pose every frame
                var emulator = rig.GetComponent<OVRHeadsetEmulator>();
                if (emulator != null) emulator.enabled = false;
            }
            else
            {
                var cam = GetComponentInChildren<Camera>(true);
                if (cam != null) head = cam.transform;
            }

            if (head == null)
            {
                Active = false;
                enabled = false;
                return;
            }

            var eye = head.GetComponent<Camera>();
            if (eye != null) eye.fieldOfView = fieldOfView;

            headLocalPosition = Vector3.zero;
            Apply();
        }

        void OnDestroy()
        {
            Active = false;
        }

        void Update()
        {
            if (!scripted) ReadInput();
            Apply();
        }

        void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -89f, 89f);
            }

            if (keyboard == null) return;
            float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            if (x == 0f && z == 0f) return;

            float speed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? slowSpeed : walkSpeed;
            Vector3 step = Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
            headLocalPosition += step * (speed * Time.deltaTime);
        }

        void Apply()
        {
            // The head's parent is the tracking space, which sits at the rig origin with no rotation.
            head.localPosition = new Vector3(headLocalPosition.x, eyeHeight, headLocalPosition.z);
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void OnGUI()
        {
            if (!showHelp || scripted) return;
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(12f, 8f, 900f, 24f),
                "Desktop preview (no headset):  WASD walk  |  hold right mouse to look  |  Shift slow  |  Space confirm  |  hold Esc to quit the level");
        }
    }
}
