// Outlastaphobia - Megalophobia level: a street prop that rocks when the ground shakes.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Rocks this transform around its own origin (put the origin at the prop's foot, or at the hinge of
    /// a hanging sign) with a damped wobble. Kick(strength) starts or strengthens it. This is how the
    /// level shows a heavy step without shaking the player's camera.
    /// </summary>
    public class ShakeProp : MonoBehaviour
    {
        [Tooltip("Tilt at strength 1, in degrees.")]
        public float maxAngle = 3f;
        [Tooltip("Wobble frequency, in Hz.")]
        public float frequency = 1.8f;
        [Tooltip("How quickly the wobble dies away, per second.")]
        public float damping = 1.6f;

        Quaternion rest;
        Vector3 axis = Vector3.right;
        float amplitude;
        float phase;

        void Awake()
        {
            rest = transform.localRotation;
        }

        public void Kick(float strength)
        {
            float target = Mathf.Clamp01(strength) * maxAngle;
            if (target <= amplitude) return;
            amplitude = target;
            phase = 0f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            axis = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); // a random horizontal axis: tips in any direction
        }

        void Update()
        {
            if (amplitude <= 0.001f)
            {
                if (amplitude > 0f)
                {
                    amplitude = 0f;
                    transform.localRotation = rest;
                }
                return;
            }
            phase += Time.deltaTime * frequency * Mathf.PI * 2f;
            amplitude *= Mathf.Exp(-damping * Time.deltaTime);
            transform.localRotation = rest * Quaternion.AngleAxis(Mathf.Sin(phase) * amplitude, axis);
        }
    }
}
