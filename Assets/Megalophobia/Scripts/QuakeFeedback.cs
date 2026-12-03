// Outlastaphobia - Megalophobia level: what a heavy step feels like, without moving the camera.

using Outlastaphobia.Acrophobia;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Listens to the Sentinel's heavy thuds (a hand coming down) and turns each one into: a deep thud from its position, a
    /// controller rumble, a pulse of the edge vignette, street props rocking, and dust falling from
    /// the bus shelter and the lamp. The player's camera is never shaken.
    /// </summary>
    public class QuakeFeedback : MonoBehaviour
    {
        public Sentinel sentinel;
        public MegalophobiaAmbience ambience;
        public EdgeVignette vignette;
        public ShakeProp[] props;
        public ParticleSystem[] dust;

        [Tooltip("Controller rumble at full strength, 0..1.")]
        public float hapticStrength = 0.85f;
        [Tooltip("Vignette pulse at full strength, 0..1.")]
        public float vignetteStrength = 0.55f;
        [Tooltip("Steps weaker than this do not rock the props or shake dust loose.")]
        public float propThreshold = 0.25f;
        [Tooltip("Dust particles per emitter at full strength.")]
        public int dustAtFullStrength = 45;

        void OnEnable()
        {
            if (sentinel != null) sentinel.Footstep += OnFootstep;
        }

        void OnDisable()
        {
            if (sentinel != null) sentinel.Footstep -= OnFootstep;
        }

        void OnFootstep(Vector3 position, float strength)
        {
            if (ambience != null) ambience.PlayFootstep(position, strength);

            // Faint patrol steps are only heard; the closer ones are felt.
            if (strength < propThreshold * 0.6f) return;
            AcroHaptics.Pulse(strength * hapticStrength, 0.1f + 0.25f * strength); // reused from the Acrophobia level
            if (vignette != null) vignette.Pulse(strength * vignetteStrength);

            if (strength < propThreshold) return;
            if (props != null)
                foreach (ShakeProp prop in props)
                    if (prop != null) prop.Kick(strength);
            if (dust != null)
                foreach (ParticleSystem ps in dust)
                    if (ps != null) ps.Emit(Mathf.RoundToInt(dustAtFullStrength * strength * Random.Range(0.7f, 1.2f)));
        }
    }
}
