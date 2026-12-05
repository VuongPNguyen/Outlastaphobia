// Outlastaphobia - Megalophobia level: one of the Sentinel's floating hands.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A floating hand. The hand's local frame: fingers point along +Y, the palm faces +Z.
    /// Every finger has up to three joints; curling rotates each joint about its local X axis, which bends
    /// the fingertips towards the palm side. The Sentinel moves the hand; this class only bends it.
    /// Fingers are listed index, middle, ring, little, then the thumb.
    /// </summary>
    public class SentinelHand : MonoBehaviour
    {
        [Tooltip("First joint of every finger (and the thumb): index, middle, ring, little, thumb.")]
        public Transform[] baseJoints;
        [Tooltip("Middle joint of every finger, in the same order (optional).")]
        public Transform[] midJoints;
        [Tooltip("Last joint of every finger, in the same order.")]
        public Transform[] tipJoints;

        [Tooltip("Bend of each base joint when fully curled, in degrees.")]
        public float baseCurlDegrees = 60f;
        [Tooltip("Bend of each middle joint when fully curled, in degrees.")]
        public float midCurlDegrees = 85f;
        [Tooltip("Bend of each tip joint when fully curled, in degrees.")]
        public float tipCurlDegrees = 60f;
        [Tooltip("Curl when the hand is relaxed (0 = flat, 1 = a fist).")]
        [Range(0f, 1f)] public float relaxedCurl = 0.18f;

        [Tooltip("How quickly the fingers follow the requested curl.")]
        public float curlSpeed = 4f;
        [Tooltip("Small uneven twitching of the fingers while the hand is open, 0..1.")]
        public float twitch = 0.06f;

        /// <summary>The curl the fingers move towards, 0..1.</summary>
        public float TargetCurl { get; set; }
        public float Curl { get; private set; }

        Quaternion[] baseRest, midRest, tipRest;
        float[] offsets = new float[0];
        float phase;

        void Awake()
        {
            CaptureRest();
            TargetCurl = relaxedCurl;
            Curl = relaxedCurl;
            phase = Random.Range(0f, 10f);
            Apply();
        }

        void CaptureRest()
        {
            if (baseRest != null) return;
            baseRest = Capture(baseJoints);
            midRest = Capture(midJoints);
            tipRest = Capture(tipJoints);
            offsets = new float[baseRest.Length];
        }

        static Quaternion[] Capture(Transform[] joints)
        {
            var rest = new Quaternion[joints != null ? joints.Length : 0];
            for (int i = 0; i < rest.Length; i++) rest[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
            return rest;
        }

        /// <summary>Snaps the fingers to a curl without easing.</summary>
        public void SetCurlImmediate(float curl)
        {
            CaptureRest(); // may be called before Awake (by the Sentinel, or in the Editor for preview images)
            TargetCurl = Mathf.Clamp01(curl);
            Curl = TargetCurl;
            Apply();
        }

        /// <summary>Adds to one finger's curl (index 0..3 = index..little, 4 = thumb). Negative straightens it.</summary>
        public void SetFingerOffset(int finger, float offset)
        {
            CaptureRest();
            if (finger >= 0 && finger < offsets.Length) offsets[finger] = offset;
        }

        public void ClearFingerOffsets()
        {
            CaptureRest();
            for (int i = 0; i < offsets.Length; i++) offsets[i] = 0f;
        }

        public void Relax()
        {
            TargetCurl = relaxedCurl;
        }

        void Update()
        {
            Curl = Mathf.MoveTowards(Curl, Mathf.Clamp01(TargetCurl), curlSpeed * Time.deltaTime);
            Apply();
        }

        void Apply()
        {
            if (baseRest == null) return;
            // Uneven, irregular twitches (not a smooth wave), so an open hand never looks frozen or mechanical.
            float open = Mathf.Clamp01(1f - Curl * 1.6f);
            for (int i = 0; i < baseRest.Length; i++)
            {
                float jerk = 0f;
                if (Application.isPlaying && twitch > 0f)
                {
                    float n = Mathf.PerlinNoise(Time.time * 0.9f + i * 3.7f, phase);
                    jerk = (Mathf.SmoothStep(0.55f, 0.8f, n) - 0.25f) * twitch * open;
                }
                float c = Curl + jerk + (i < offsets.Length ? offsets[i] : 0f);
                Bend(baseJoints, baseRest, i, baseCurlDegrees * Mathf.Clamp(c, -0.25f, 1f));
                Bend(midJoints, midRest, i, midCurlDegrees * Mathf.Clamp(c, -0.1f, 1f));
                Bend(tipJoints, tipRest, i, tipCurlDegrees * Mathf.Clamp(c, -0.1f, 1f));
            }
        }

        static void Bend(Transform[] joints, Quaternion[] rest, int i, float degrees)
        {
            if (joints == null || i >= joints.Length || i >= rest.Length || joints[i] == null) return;
            joints[i].localRotation = rest[i] * Quaternion.Euler(degrees, 0f, 0f);
        }
    }
}
