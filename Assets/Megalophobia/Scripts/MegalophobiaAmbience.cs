// Outlastaphobia - Megalophobia level: low drone, empty-city air, the giant's hum and the heartbeat.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Mixes the level's sound from two numbers the level sets every frame (same idea as the Acrophobia
    /// level's HeightAmbience):
    ///   danger  - how close the giant is (0 while it patrols, 1 when it has arrived)
    ///   tension - how frightened the player "should" be (drives the heartbeat's volume and speed)
    /// It also plays the one-off sounds: heavy steps (from the Sentinel's position), the alert sting,
    /// the grab and the success chime.
    /// </summary>
    public class MegalophobiaAmbience : MonoBehaviour
    {
        [Header("Loops")]
        [Tooltip("Very low drone, always present; swells as the giant comes.")]
        public AudioSource drone;
        [Tooltip("Quiet wind through the empty streets.")]
        public AudioSource air;
        [Tooltip("3D hum on the Sentinel's head, so you can hear where it is.")]
        public AudioSource hum;
        public AudioSource heartbeat;

        [Header("One-shots")]
        public AudioSource oneShots;
        [Tooltip("3D source for the heavy thuds; moved to where each one happens.")]
        public AudioSource stepSource;
        public AudioClip footstep;
        public AudioClip alertSting;
        public AudioClip grab;
        public AudioClip successChime;

        float targetDanger, targetTension;
        float danger, tension;
        float master = 1f, targetMaster = 1f;

        void Awake()
        {
            StartLoop(drone);
            StartLoop(air);
            StartLoop(hum);
            StartLoop(heartbeat);
            ApplyMix();
        }

        static void StartLoop(AudioSource source)
        {
            if (source == null || source.clip == null) return;
            source.loop = true;
            source.volume = 0f;
            source.time = Random.Range(0f, source.clip.length * 0.9f);
            source.Play();
        }

        public void SetTargets(float danger01, float tension01)
        {
            targetDanger = Mathf.Clamp01(danger01);
            targetTension = Mathf.Clamp01(tension01);
        }

        /// <summary>Fades everything down (to 0) or back up (to 1).</summary>
        public void SetMaster(float level)
        {
            targetMaster = Mathf.Clamp01(level);
        }

        public void PlayFootstep(Vector3 position, float strength)
        {
            if (stepSource == null || footstep == null) return;
            stepSource.transform.position = position;
            stepSource.pitch = Random.Range(0.9f, 1.05f) * Mathf.Lerp(1.1f, 0.8f, strength); // bigger = deeper
            stepSource.PlayOneShot(footstep, Mathf.Lerp(0.25f, 1f, strength));
        }

        public void PlayAlert()
        {
            if (oneShots != null && alertSting != null) oneShots.PlayOneShot(alertSting, 0.9f);
        }

        public void PlayGrab()
        {
            if (oneShots != null && grab != null) oneShots.PlayOneShot(grab, 1f);
        }

        public void PlaySuccess()
        {
            if (oneShots != null && successChime != null) oneShots.PlayOneShot(successChime, 0.9f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            danger = Mathf.MoveTowards(danger, targetDanger, dt * 0.8f);
            tension = Mathf.MoveTowards(tension, targetTension, dt * 0.4f);
            master = Mathf.MoveTowards(master, targetMaster, dt * 0.7f);
            ApplyMix();
        }

        void ApplyMix()
        {
            if (drone != null)
            {
                drone.volume = master * Mathf.Lerp(0.35f, 0.95f, danger);
                drone.pitch = Mathf.Lerp(1f, 0.82f, danger);
            }
            if (air != null) air.volume = master * Mathf.Lerp(0.3f, 0.12f, danger);
            if (hum != null) hum.volume = master * Mathf.Lerp(0.55f, 1f, danger);
            if (heartbeat != null)
            {
                heartbeat.volume = master * Mathf.SmoothStep(0f, 0.9f, Mathf.InverseLerp(0.1f, 1f, tension));
                heartbeat.pitch = Mathf.Lerp(0.9f, 1.8f, tension); // a faster heart as the giant gets closer
            }
        }
    }
}
