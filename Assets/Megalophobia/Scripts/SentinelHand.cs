// Outlastaphobia - Megalophobia level: one of the Sentinel's floating hands.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A floating hand. The hand's local frame: fingers point along +Y, the palm faces +Z.
    /// Every finger is two joints; curling rotates each joint about its local X axis, which bends the
    /// fingertips towards the palm side. The Sentinel moves the hand; this class only bends it.
    /// </summary>
    public class SentinelHand : MonoBehaviour
    {
        [Tooltip("First joint of every finger (and the thumb), in any order.")]
        public Transform[] baseJoints;
        [Tooltip("Second joint of every finger (and the thumb), in the same order as Base Joints.")]
        public Transform[] tipJoints;

        [Tooltip("Bend of each base joint when fully curled, in degrees.")]
        public float baseCurlDegrees = 70f;
        [Tooltip("Bend of each tip joint when fully curled, in degrees.")]
        public float tipCurlDegrees = 85f;
        [Tooltip("Curl when the hand is relaxed (0 = flat, 1 = a fist).")]
        [Range(0f, 1f)] public float relaxedCurl = 0.18f;

        [Tooltip("How quickly the fingers follow the requested curl.")]
        public float curlSpeed = 4f;

        /// <summary>The curl the fingers move towards, 0..1.</summary>
        public float TargetCurl { get; set; }
        public float Curl { get; private set; }

        Quaternion[] baseRest, tipRest;
        float phase;

        void Awake()
        {
            baseRest = Capture(baseJoints);
            tipRest = Capture(tipJoints);
            TargetCurl = relaxedCurl;
            Curl = relaxedCurl;
            phase = Random.Range(0f, 10f);
            Apply();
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
            if (baseRest == null)
            {
                // Called before Awake (by the Sentinel, or in the Editor for preview images).
                baseRest = Capture(baseJoints);
                tipRest = Capture(tipJoints);
            }
            TargetCurl = Mathf.Clamp01(curl);
            Curl = TargetCurl;
            Apply();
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
            // A slow ripple through the fingers so a relaxed hand never looks frozen.
            float idle = Curl < 0.5f ? 0.05f * Mathf.Sin(Time.time * 1.3f + phase) : 0f;
            for (int i = 0; i < baseRest.Length; i++)
            {
                if (baseJoints[i] == null) continue;
                float c = Mathf.Clamp01(Curl + idle * Mathf.Sin(i * 1.7f + phase));
                baseJoints[i].localRotation = baseRest[i] * Quaternion.Euler(baseCurlDegrees * c, 0f, 0f);
            }
            for (int i = 0; i < tipRest.Length; i++)
            {
                if (tipJoints[i] == null) continue;
                tipJoints[i].localRotation = tipRest[i] * Quaternion.Euler(tipCurlDegrees * Curl, 0f, 0f);
            }
        }
    }
}
