// Outlastaphobia - Acrophobia level: a short text panel that floats in front of the player.

using TMPro;
using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Text that lazily follows the player's gaze. Its materials are drawn on top of everything
    /// (including the black screen fade), so it can be read during calibration and after a fall.
    /// </summary>
    public class HeadMessage : MonoBehaviour
    {
        public TextMeshPro label;
        public Renderer backdrop;

        [Tooltip("How far in front of the player the panel floats, in metres.")]
        public float distance = 1.5f;
        [Tooltip("Height of the panel relative to the eyes, in metres.")]
        public float verticalOffset = -0.1f;
        [Tooltip("How quickly the panel catches up when the player turns their head.")]
        public float followSpeed = 3.5f;

        Transform head;
        bool visible;

        public bool Visible => visible;

        void Awake()
        {
            SetVisible(false);
        }

        public void SetHead(Transform headTransform)
        {
            head = headTransform;
        }

        public void Show(string text)
        {
            if (label != null) label.text = text;
            bool wasVisible = visible;
            SetVisible(true);
            if (!wasVisible) Place(1f); // appear straight ahead instead of sliding in
        }

        public void SetText(string text)
        {
            if (label != null && label.text != text) label.text = text;
        }

        public void Hide()
        {
            SetVisible(false);
        }

        void LateUpdate()
        {
            if (visible) Place(1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        }

        void Place(float blend)
        {
            if (head == null) return;

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();

            Vector3 target = head.position + forward * distance + Vector3.up * verticalOffset;
            transform.position = Vector3.Lerp(transform.position, target, blend);

            // TextMeshPro text reads correctly when its forward axis points away from the reader.
            Vector3 away = transform.position - head.position;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        void SetVisible(bool value)
        {
            visible = value;
            if (label != null) label.gameObject.SetActive(value);
            if (backdrop != null) backdrop.gameObject.SetActive(value);
        }
    }
}
