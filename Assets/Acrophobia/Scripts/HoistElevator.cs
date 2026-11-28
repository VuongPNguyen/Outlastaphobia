// Outlastaphobia - Acrophobia level: the construction hoist that carries the player up.

using System.Collections;
using TMPro;
using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// The player never actually moves: the cage stays where it is and a tall shroud slides down past
    /// the mesh walls, which reads as the cage climbing. At the top the shroud drops below the floor,
    /// the sky appears through the mesh, and the gate slides up to reveal the plank.
    /// </summary>
    public class HoistElevator : MonoBehaviour
    {
        [Header("Ride")]
        [Tooltip("How long the ride up lasts, in seconds.")]
        public float rideSeconds = 11f;
        [Tooltip("The level number shown when the hoist arrives.")]
        public int topLevel = 57;
        [Tooltip("How many metres of shroud slide past during the ride.")]
        public float shroudTravel = 42f;

        [Header("Parts")]
        [Tooltip("Visual root of the cage. It trembles slightly while the motor runs.")]
        public Transform cage;
        public Transform gate;
        [Tooltip("How far the gate slides (local space) when fully open.")]
        public Vector3 gateOpenOffset = new Vector3(0f, 2.05f, 0f);
        [Tooltip("The panels that slide past the cage. Place them at their END position (top edge below the floor).")]
        public Transform shroud;
        public TextMeshPro levelDisplay;

        [Header("Audio")]
        public AudioSource motor;
        public AudioSource effects;
        public AudioClip clunk;
        public AudioClip ding;
        public AudioClip gateRattle;

        /// <summary>0 = gate closed, 1 = fully open.</summary>
        public float GateOpen01 { get; private set; }

        Vector3 gateClosedPosition;
        Vector3 shroudEndPosition;
        Vector3 cageRestPosition;
        bool initialised;
        Coroutine gateRoutine;

        void Awake()
        {
            Initialise();
        }

        void Initialise()
        {
            if (initialised) return;
            initialised = true;
            if (gate != null) gateClosedPosition = gate.localPosition;
            if (shroud != null) shroudEndPosition = shroud.localPosition;
            if (cage != null) cageRestPosition = cage.localPosition;
        }

        /// <summary>Closed gate, shroud all the way up, display on level 1.</summary>
        public void ResetToBottom()
        {
            Initialise();
            SetGate(0f);
            SetRide(0f);
            if (shroud != null) shroud.gameObject.SetActive(true);
            if (motor != null) motor.Stop();
        }

        /// <summary>Plays the whole ride. The gate is still closed when this finishes.</summary>
        public IEnumerator Ride()
        {
            Initialise();
            ResetToBottom();

            if (effects != null && clunk != null) effects.PlayOneShot(clunk, 0.7f);
            if (motor != null)
            {
                motor.loop = true;
                motor.volume = 0f;
                motor.Play();
            }

            float t = 0f;
            while (t < rideSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / rideSeconds);
                // Position follows a smoothstep; its slope is the speed (0 -> 1 -> 0).
                float position = k * k * (3f - 2f * k);
                float speed = 4f * k * (1f - k);

                SetRide(position);

                if (motor != null)
                {
                    motor.volume = Mathf.Lerp(0.15f, 0.8f, speed);
                    motor.pitch = Mathf.Lerp(0.75f, 1.25f, speed);
                }
                if (cage != null)
                {
                    float shake = speed * 0.0018f;
                    cage.localPosition = cageRestPosition + new Vector3(
                        (Mathf.PerlinNoise(Time.time * 23f, 0.1f) - 0.5f) * shake,
                        (Mathf.PerlinNoise(0.7f, Time.time * 31f) - 0.5f) * shake,
                        0f);
                }
                AcroHaptics.SetLayer(AcroHaptics.Layer.Hoist, speed * 0.12f);
                yield return null;
            }

            SetRide(1f);
            AcroHaptics.SetLayer(AcroHaptics.Layer.Hoist, 0f);
            if (motor != null) motor.Stop();
            if (shroud != null) shroud.gameObject.SetActive(false); // it is below the floor now; no need to draw it

            // The brake bites: a clunk and a small dip of the cage.
            if (effects != null && clunk != null) effects.PlayOneShot(clunk, 1f);
            AcroHaptics.Pulse(0.45f, 0.18f);
            if (cage != null)
            {
                float dip = 0f;
                while (dip < 0.4f)
                {
                    dip += Time.deltaTime;
                    float d = Mathf.Sin(dip / 0.4f * Mathf.PI) * Mathf.Exp(-dip * 4f) * 0.014f;
                    cage.localPosition = cageRestPosition + Vector3.down * d;
                    yield return null;
                }
                cage.localPosition = cageRestPosition;
            }

            yield return new WaitForSeconds(0.35f);
            if (effects != null && ding != null) effects.PlayOneShot(ding, 0.9f);
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Jumps straight to the top (used when a level restart should skip the ride).</summary>
        public void SkipToTop()
        {
            Initialise();
            SetRide(1f);
            if (shroud != null) shroud.gameObject.SetActive(false);
            if (motor != null) motor.Stop();
            if (cage != null) cage.localPosition = cageRestPosition;
            AcroHaptics.SetLayer(AcroHaptics.Layer.Hoist, 0f);
        }

        public Coroutine OpenGate(float seconds, bool withSound)
        {
            Initialise();
            if (gateRoutine != null) StopCoroutine(gateRoutine);
            gateRoutine = StartCoroutine(GateRoutine(1f, seconds, withSound));
            return gateRoutine;
        }

        public void SetGate(float open01)
        {
            Initialise();
            if (gateRoutine != null) StopCoroutine(gateRoutine);
            gateRoutine = null;
            ApplyGate(open01);
        }

        IEnumerator GateRoutine(float target, float seconds, bool withSound)
        {
            if (withSound && effects != null && gateRattle != null)
            {
                effects.pitch = Mathf.Clamp(gateRattle.length / Mathf.Max(0.2f, seconds), 0.7f, 1.4f);
                effects.PlayOneShot(gateRattle, 0.9f);
            }

            float start = GateOpen01;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                // A slight judder, like a gate on worn rollers.
                float judder = Mathf.Sin(k * 46f) * 0.012f * (1f - k);
                ApplyGate(Mathf.Clamp01(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, k)) + judder));
                yield return null;
            }
            ApplyGate(target);
            if (effects != null) effects.pitch = 1f;
            gateRoutine = null;
        }

        void ApplyGate(float open01)
        {
            GateOpen01 = Mathf.Clamp01(open01);
            if (gate != null) gate.localPosition = gateClosedPosition + gateOpenOffset * GateOpen01;
        }

        void SetRide(float position01)
        {
            if (shroud != null)
                shroud.localPosition = shroudEndPosition + Vector3.up * (shroudTravel * (1f - position01));

            if (levelDisplay != null)
            {
                int level = Mathf.RoundToInt(Mathf.Lerp(1f, topLevel, position01));
                levelDisplay.text = "LVL " + level.ToString("00");
            }
        }
    }
}
