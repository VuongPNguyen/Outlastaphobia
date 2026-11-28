// Outlastaphobia - Acrophobia level: wind, city noise, heartbeat and gusts.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Mixes the level's sound from three numbers the level sets every frame:
    ///   exposure - how much open air is around the player (0 inside the closed hoist, 1 mid-plank)
    ///   muffle   - how much the cage walls dull the sound (1 = gate closed, 0 = outside)
    ///   tension  - how frightened the player "should" be (drives the heartbeat)
    /// It also throws gusts: louder whistling, cloth whipping, wind streaks and controller rumble.
    /// </summary>
    public class HeightAmbience : MonoBehaviour
    {
        [Header("Loops")]
        public AudioSource windLow;
        public AudioSource windWhistle;
        public AudioSource city;
        public AudioSource heartbeat;

        [Header("One-shots")]
        public AudioSource oneShots;
        [Tooltip("3D source on the hoist mast for the occasional metal groan.")]
        public AudioSource mastSource;
        public AudioClip[] gustClips;
        public AudioClip metalGroan;
        public AudioClip fallWhoosh;
        public AudioClip successChime;

        [Header("Gusts")]
        public bool gustsEnabled;
        public float minGustInterval = 7f;
        public float maxGustInterval = 13f;
        public ParticleSystem windStreaks;

        /// <summary>Current gust strength, 0..1.</summary>
        public float Gust { get; private set; }

        static readonly int GustId = Shader.PropertyToID("_OlaGust");

        float targetExposure, targetMuffle = 1f, targetTension;
        float exposure, muffle = 1f, tension;
        float gustTime = -1f;
        float gustDuration = 3.5f;
        float gustStrength = 1f;
        float nextGustAt;
        float nextGroanAt;
        AudioLowPassFilter[] filters;

        void Awake()
        {
            filters = GetComponentsInChildren<AudioLowPassFilter>(true);
            nextGustAt = Time.time + 4f;
            nextGroanAt = Time.time + Random.Range(12f, 22f);
            StartLoop(windLow);
            StartLoop(windWhistle);
            StartLoop(city);
            StartLoop(heartbeat);
            ApplyMix();
        }

        static void StartLoop(AudioSource source)
        {
            if (source == null || source.clip == null) return;
            source.loop = true;
            source.volume = 0f;
            // Start each loop at a random point so restarts do not sound identical.
            source.time = Random.Range(0f, source.clip.length * 0.9f);
            source.Play();
        }

        public void SetTargets(float exposure01, float muffle01, float tension01)
        {
            targetExposure = Mathf.Clamp01(exposure01);
            targetMuffle = Mathf.Clamp01(muffle01);
            targetTension = Mathf.Clamp01(tension01);
        }

        public void TriggerGust(float strength = 1f)
        {
            gustTime = 0f;
            gustStrength = Mathf.Clamp(strength, 0.3f, 1.2f);
            gustDuration = Random.Range(3f, 4.5f);
            nextGustAt = Time.time + gustDuration + Random.Range(minGustInterval, maxGustInterval);
            if (oneShots != null && gustClips != null && gustClips.Length > 0)
            {
                AudioClip clip = gustClips[Random.Range(0, gustClips.Length)];
                oneShots.PlayOneShot(clip, 0.75f * gustStrength * Mathf.Lerp(0.4f, 1f, exposure));
            }
        }

        public void PlayFall()
        {
            if (oneShots != null && fallWhoosh != null) oneShots.PlayOneShot(fallWhoosh, 1f);
        }

        public void PlaySuccess()
        {
            if (oneShots != null && successChime != null) oneShots.PlayOneShot(successChime, 0.9f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            exposure = Mathf.MoveTowards(exposure, targetExposure, dt * 0.9f);
            muffle = Mathf.MoveTowards(muffle, targetMuffle, dt * 1.2f);
            tension = Mathf.MoveTowards(tension, targetTension, dt * 0.5f);

            // Gust envelope: quick swell, slow die-away.
            if (gustTime >= 0f)
            {
                gustTime += dt;
                float k = gustTime / gustDuration;
                Gust = k >= 1f ? 0f : gustStrength * Mathf.Sin(Mathf.Pow(k, 0.6f) * Mathf.PI);
                if (k >= 1f) gustTime = -1f;
            }
            else
            {
                Gust = 0f;
                if (gustsEnabled && exposure > 0.5f && Time.time >= nextGustAt) TriggerGust(Random.Range(0.6f, 1f));
            }

            if (gustsEnabled && exposure > 0.4f && Time.time >= nextGroanAt)
            {
                nextGroanAt = Time.time + Random.Range(18f, 34f);
                if (mastSource != null && metalGroan != null)
                {
                    mastSource.pitch = Random.Range(0.85f, 1.1f);
                    mastSource.PlayOneShot(metalGroan, 0.7f);
                }
            }

            ApplyMix();
        }

        void ApplyMix()
        {
            float gust = Mathf.Clamp01(Gust);

            if (windLow != null)
            {
                windLow.volume = Mathf.Lerp(0.04f, 0.7f, exposure) * (1f + 0.25f * gust);
                windLow.pitch = 0.9f + 0.15f * exposure + 0.1f * gust;
            }
            if (windWhistle != null)
            {
                windWhistle.volume = exposure * exposure * (0.22f + 0.6f * gust);
                windWhistle.pitch = 0.92f + 0.1f * exposure + 0.22f * gust;
            }
            if (city != null)
            {
                city.volume = Mathf.Lerp(0.05f, 0.32f, exposure);
            }
            if (heartbeat != null)
            {
                heartbeat.volume = Mathf.SmoothStep(0f, 0.85f, Mathf.InverseLerp(0.15f, 1f, tension));
                heartbeat.pitch = Mathf.Lerp(0.95f, 1.75f, tension);
            }

            // Inside the closed cage everything is dull; opening the gate lets the high frequencies in.
            if (filters != null)
            {
                float cutoff = 500f * Mathf.Pow(22000f / 500f, 1f - muffle);
                for (int i = 0; i < filters.Length; i++) filters[i].cutoffFrequency = cutoff;
            }

            // Cloth shaders read this: a steady breeze plus the gust on top.
            Shader.SetGlobalFloat(GustId, Mathf.Clamp01(0.12f + gust));

            if (windStreaks != null)
            {
                ParticleSystem.EmissionModule emission = windStreaks.emission;
                emission.rateOverTime = Mathf.Lerp(5f, 70f, gust);
            }

            AcroHaptics.SetLayer(AcroHaptics.Layer.Wind, gust * 0.22f * exposure);
        }

        void OnDisable()
        {
            Shader.SetGlobalFloat(GustId, 0.12f);
            AcroHaptics.SetLayer(AcroHaptics.Layer.Wind, 0f);
        }
    }
}
