// Outlastaphobia - Megalophobia level: low drone, empty-city air, the giant's hum and the heartbeat.

using Outlastaphobia.Acrophobia;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Mixes the level's sound from two numbers the level sets every frame (same idea as the Acrophobia
    /// level's HeightAmbience):
    ///   danger  - how close the giant is (0 while it patrols, 1 when it has arrived)
    ///   tension - how frightened the player "should" be (drives the heartbeat's volume and speed)
    /// The heartbeat is played one beat at a time from Heart01 (set by the level): slow and faint at 0,
    /// racing and pounding at 1, with a pulse in the controllers once it gets strong.
    /// (If no single-beat clip is set, the old looping heartbeat follows 'tension' instead.)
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

        [Header("Heartbeat, one beat at a time")]
        [Tooltip("A single lub-dub. When set, the looping heartbeat is not used.")]
        public AudioClip heartBeatClip;
        public AudioSource heartSource;
        [Tooltip("Beats per minute at Heart01 = 0 and at 1.")]
        public Vector2 heartRate = new Vector2(52f, 165f);
        [Tooltip("Volume at Heart01 = 0 (just above 0) and at 1.")]
        public Vector2 heartVolume = new Vector2(0.12f, 1f);
        [Tooltip("Controller pulse on each beat once Heart01 is above this (1 = never).")]
        [Range(0f, 1f)] public float heartHapticsFrom = 0.45f;

        /// <summary>0 = no heartbeat; just above 0 = slow and faint; 1 = racing and pounding.</summary>
        public float Heart01 { get; set; }
        /// <summary>Heartbeats played so far (for tests).</summary>
        public int HeartBeats { get; private set; }
        /// <summary>Seconds between the last two beats (for tests).</summary>
        public float LastBeatInterval { get; private set; }

        float nextBeat = -1f, lastBeat = -1f;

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
            UpdateHeart();
        }

        void UpdateHeart()
        {
            if (heartBeatClip == null || heartSource == null) return;
            float h = Mathf.Clamp01(Heart01);
            if (h <= 0.001f || master <= 0.01f)
            {
                nextBeat = -1f;
                return;
            }
            float now = Time.time;
            float interval = 60f / Mathf.Lerp(heartRate.x, heartRate.y, Mathf.Pow(h, 1.3f));
            if (nextBeat < 0f) nextBeat = now + 0.2f;
            // A quicker heart takes effect at once rather than after the last slow beat.
            if (lastBeat >= 0f) nextBeat = Mathf.Min(nextBeat, lastBeat + interval);
            if (now < nextBeat) return;

            heartSource.pitch = Mathf.Lerp(0.92f, 1.08f, h);
            heartSource.PlayOneShot(heartBeatClip, master * Mathf.Lerp(heartVolume.x, heartVolume.y, h * h));
            if (h >= heartHapticsFrom) AcroHaptics.Pulse(Mathf.Lerp(0.15f, 0.6f, h), 0.06f);
            if (lastBeat >= 0f) LastBeatInterval = now - lastBeat;
            lastBeat = now;
            HeartBeats++;
            nextBeat = now + interval;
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
            if (heartbeat != null && heartBeatClip != null && heartSource != null)
            {
                heartbeat.volume = 0f;
            }
            else if (heartbeat != null)
            {
                heartbeat.volume = master * Mathf.SmoothStep(0f, 0.9f, Mathf.InverseLerp(0.1f, 1f, tension));
                heartbeat.pitch = Mathf.Lerp(0.9f, 1.8f, tension); // a faster heart as the giant gets closer
            }
        }
    }
}
