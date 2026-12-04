// Outlastaphobia - Megalophobia level: big subtitle-style text, with no panel behind it.

using TMPro;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Large text that floats in front of the player with no backdrop (an outline and a soft shadow keep it
    /// readable), and fades in and out. Flash() shows a line for a few seconds and lets it fade away;
    /// Show() keeps it up until Hide(). It lazily follows the player's gaze, like a subtitle.
    /// Its material is drawn on top of everything (including the black screen fade).
    /// </summary>
    public class HeadCaption : MonoBehaviour
    {
        public TextMeshPro label;

        [Tooltip("How far in front of the player the text floats, in metres.")]
        public float distance = 2f;
        [Tooltip("Height of the text relative to the eyes, in metres (negative: below the centre of the view).")]
        public float verticalOffset = -0.2f;
        [Tooltip("How quickly the text catches up when the player turns their head.")]
        public float followSpeed = 4f;
        [Tooltip("Seconds to fade in or out.")]
        public float fadeSeconds = 0.35f;

        Transform head;
        float alpha;
        bool held;
        float holdUntil;

        /// <summary>True while the text is showing (or still fading out).</summary>
        public bool Visible => alpha > 0.001f || Wanted;
        /// <summary>The text currently shown.</summary>
        public string Text => label != null ? label.text : "";

        bool Wanted => held || Time.time < holdUntil;

        void Awake()
        {
            alpha = 0f;
            Apply();
        }

        public void SetHead(Transform headTransform)
        {
            head = headTransform;
        }

        /// <summary>Shows 'text' for 'seconds', then fades it out.</summary>
        public void Flash(string text, float seconds)
        {
            Set(text);
            held = false;
            holdUntil = Time.time + Mathf.Max(0.1f, seconds);
        }

        /// <summary>Shows 'text' until Hide() is called.</summary>
        public void Show(string text)
        {
            Set(text);
            held = true;
        }

        /// <summary>Fades the text out (at once if 'immediately').</summary>
        public void Hide(bool immediately = false)
        {
            held = false;
            holdUntil = 0f;
            if (immediately)
            {
                alpha = 0f;
                Apply();
            }
        }

        void Set(string text)
        {
            if (label != null && label.text != text) label.text = text;
            if (alpha <= 0.001f) Place(1f); // appear straight ahead instead of sliding in
        }

        void LateUpdate()
        {
            float target = Wanted ? 1f : 0f;
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / Mathf.Max(0.01f, fadeSeconds));
            Apply();
            if (alpha > 0f) Place(1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        }

        void Apply()
        {
            if (label == null) return;
            bool on = alpha > 0.001f;
            if (label.gameObject.activeSelf != on) label.gameObject.SetActive(on);
            if (on) label.alpha = alpha;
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
    }
}
