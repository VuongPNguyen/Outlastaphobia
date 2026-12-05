// Outlastaphobia - Acrophobia level: the warning beacon the player walks towards.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>A rotating amber site beacon. It turns green and steady when the player arrives.</summary>
    public class GoalBeacon : MonoBehaviour
    {
        [Tooltip("The part that spins (holds the light beams).")]
        public Transform rotor;
        public Renderer lamp;
        public Renderer[] glows;
        public Light pointLight;

        public Color idleColor = new Color(1f, 0.55f, 0.05f);
        public Color reachedColor = new Color(0.2f, 1f, 0.35f);
        public float spinSpeed = 150f;
        public float lightIntensity = 2.2f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        bool reached;
        float blend;
        Material lampMaterial;
        Material[] glowMaterials;

        void Awake()
        {
            if (lamp != null) lampMaterial = lamp.material;
            if (glows != null)
            {
                glowMaterials = new Material[glows.Length];
                for (int i = 0; i < glows.Length; i++)
                    if (glows[i] != null) glowMaterials[i] = glows[i].material;
            }
            Apply();
        }

        public void SetReached(bool value)
        {
            reached = value;
        }

        void Update()
        {
            blend = Mathf.MoveTowards(blend, reached ? 1f : 0f, Time.deltaTime * 2f);
            if (rotor != null)
                rotor.Rotate(0f, spinSpeed * (1f - blend) * Time.deltaTime, 0f, Space.Self);
            Apply();
        }

        void Apply()
        {
            Color color = Color.Lerp(idleColor, reachedColor, blend);
            // The amber lamp pulses; the green one is calm.
            float pulse = Mathf.Lerp(0.7f + 0.3f * Mathf.Sin(Time.time * 7f), 1f, blend);

            if (lampMaterial != null)
            {
                lampMaterial.SetColor(BaseColorId, color);
                lampMaterial.SetColor(EmissionColorId, color * (1.5f * pulse));
            }
            if (glowMaterials != null)
            {
                for (int i = 0; i < glowMaterials.Length; i++)
                {
                    if (glowMaterials[i] == null) continue;
                    Color c = color;
                    c.a = glowMaterials[i].GetColor(ColorId).a;
                    glowMaterials[i].SetColor(ColorId, c);
                }
            }
            if (pointLight != null)
            {
                pointLight.color = color;
                // The steady green light is dimmer, so it does not wash the whole slab green.
                pointLight.intensity = lightIntensity * pulse * Mathf.Lerp(1f, 0.45f, blend);
            }
        }

        void OnDestroy()
        {
            if (lampMaterial != null) Destroy(lampMaterial);
            if (glowMaterials != null)
                for (int i = 0; i < glowMaterials.Length; i++)
                    if (glowMaterials[i] != null) Destroy(glowMaterials[i]);
        }
    }
}
