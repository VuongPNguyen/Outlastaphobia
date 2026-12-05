// Outlastaphobia - Megalophobia level: darkens the edges of the view.

using UnityEngine;
using UnityEngine.Rendering;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A quad in front of the eyes drawn with the "Overlay Vignette" shader. It stands in for screen shake,
    /// which this level never uses (moving the camera makes people sick): a steady darkening of the edges
    /// set by the level (Baseline), plus short pulses that fade away (Pulse, one per heavy step).
    /// Call AttachTo(head) once.
    /// </summary>
    public class EdgeVignette : MonoBehaviour
    {
        [Tooltip("Material using the 'Outlastaphobia/Overlay Vignette' shader.")]
        public Material vignetteMaterial;
        [Tooltip("Distance of the quad from the eyes, in metres. Must be closer than the screen fade.")]
        public float distance = 0.35f;
        [Tooltip("How fast a pulse fades, per second.")]
        public float pulseDecay = 2.2f;
        [Tooltip("How quickly the baseline follows its target.")]
        public float baselineSpeed = 1.5f;

        /// <summary>The steady darkening the level asks for, 0..1.</summary>
        public float Baseline { get; set; }
        public float Intensity { get; private set; }

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        Renderer quadRenderer;
        Material instance;
        float baseline;
        float pulse;

        public void AttachTo(Transform head)
        {
            if (quadRenderer == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Edge Vignette";
                Destroy(quad.GetComponent<Collider>());
                quadRenderer = quad.GetComponent<Renderer>();
                quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                instance = new Material(vignetteMaterial);
                quadRenderer.sharedMaterial = instance;
            }
            Transform t = quadRenderer.transform;
            t.SetParent(head, false);
            t.localPosition = new Vector3(0f, 0f, distance);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * (distance * 16f); // covers any headset field of view
            Apply();
        }

        /// <summary>A short darkening of the edges, 0..1. Overlapping pulses keep the strongest.</summary>
        public void Pulse(float strength)
        {
            pulse = Mathf.Max(pulse, Mathf.Clamp01(strength));
        }

        public void Clear()
        {
            Baseline = 0f;
            baseline = 0f;
            pulse = 0f;
            Apply();
        }

        void Update()
        {
            baseline = Mathf.MoveTowards(baseline, Mathf.Clamp01(Baseline), baselineSpeed * Time.deltaTime);
            pulse = Mathf.MoveTowards(pulse, 0f, pulseDecay * Time.deltaTime);
            Apply();
        }

        void Apply()
        {
            // Pulses add on top of the baseline but never quite black out the view.
            Intensity = Mathf.Min(0.92f, baseline + pulse * (1f - baseline * 0.5f));
            if (quadRenderer == null) return;
            instance.SetFloat(IntensityId, Intensity);
            quadRenderer.enabled = Intensity > 0.002f;
        }

        void OnDestroy()
        {
            if (instance != null) Destroy(instance);
        }
    }
}
