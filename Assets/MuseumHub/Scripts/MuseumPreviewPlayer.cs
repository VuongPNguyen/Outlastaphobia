// Outlastaphobia - desktop preview player for walking around the museum without a headset.
// WASD to walk (physics-driven, no jumping), mouse to look, Escape frees the cursor,
// left-click in the Game view captures it again. Uses the Input System package.

using UnityEngine;
using UnityEngine.InputSystem;

namespace Outlastaphobia
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class MuseumPreviewPlayer : MonoBehaviour
    {
        [Tooltip("Camera transform at eye height (child of this object). Handles yaw and pitch.")]
        public Transform eye;

        [Header("Movement")]
        [Tooltip("Walking speed in m/s.")]
        public float walkSpeed = 3f;
        [Tooltip("How quickly the player reaches walking speed / stops, in m/s².")]
        public float acceleration = 25f;

        [Header("Look")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        public float mouseSensitivity = 0.12f;
        public float maxPitch = 85f;

        Rigidbody _rb;
        float _yaw, _pitch;
        Vector2 _moveInput;
        bool _cursorLocked;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.freezeRotation = true; // body stays upright; the eye handles all rotation

            // Frictionless so the capsule slides along walls instead of sticking to them.
            var capsule = GetComponent<CapsuleCollider>();
            capsule.material = new PhysicsMaterial("PreviewPlayer (frictionless)")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            if (eye == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) eye = cam.transform;
            }
            if (eye != null)
            {
                Vector3 e = eye.eulerAngles;
                _yaw = e.y;
                _pitch = e.x > 180f ? e.x - 360f : e.x;
            }
        }

        void OnEnable() => SetCursorLocked(true);
        void OnDisable() => SetCursorLocked(false);

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    SetCursorLocked(false);

                float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                _moveInput = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }
            else _moveInput = Vector2.zero;

            if (mouse == null) return;

            if (!_cursorLocked && mouse.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            // Look only while the cursor is captured, so the mouse is free for the Editor after Escape.
            if (_cursorLocked && eye != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                _yaw += delta.x;
                _pitch = Mathf.Clamp(_pitch - delta.y, -maxPitch, maxPitch);
                eye.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        void FixedUpdate()
        {
            // Walk relative to where the camera faces, flattened onto the floor.
            Quaternion heading = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 desired = heading * new Vector3(_moveInput.x, 0f, _moveInput.y) * walkSpeed;

            Vector3 velocity = _rb.linearVelocity;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 next = Vector3.MoveTowards(horizontal, desired, acceleration * Time.fixedDeltaTime);
            // Only horizontal velocity is driven; gravity keeps full control of vertical motion (no jumping).
            _rb.AddForce(next - horizontal, ForceMode.VelocityChange);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) SetCursorLocked(false);
        }

        void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
