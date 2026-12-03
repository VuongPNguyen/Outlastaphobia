// Outlastaphobia - Megalophobia level: the bird that gives the player away.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A bird perched close to the player. While perched it pecks, looks about and chirps now and then.
    /// Startle() makes it shriek and burst away into the air: that is the sound that alerts the Sentinel.
    /// ResetToPerch() puts it back for the next attempt.
    /// The bird's visible parts live under 'visual'; the wings are rotated about their local Z to flap.
    /// </summary>
    public class StartleBird : MonoBehaviour
    {
        [Header("Parts")]
        public Transform visual;
        public Transform head;
        public Transform wingLeft;
        public Transform wingRight;

        [Header("Sound")]
        public AudioSource voice;
        public AudioClip screech;
        public AudioClip chirp;
        public AudioClip flutter;
        [Tooltip("Seconds between chirps while perched (random in this range).")]
        public Vector2 chirpInterval = new Vector2(5f, 12f);

        [Header("Flight")]
        [Tooltip("World direction it flies off in. It climbs steeply at first.")]
        public Vector3 flyDirection = new Vector3(0.5f, 0f, 1f);
        public float flySpeed = 7f;
        [Tooltip("Seconds until it is out of sight and hidden.")]
        public float flySeconds = 5f;

        public bool HasFlown { get; private set; }

        Vector3 perchPosition;
        Quaternion perchRotation;
        Vector3 velocity;
        float flightTime;
        float nextChirp;
        float peckTime = -1f;
        float nextPeck;
        Quaternion headRest;

        void Awake()
        {
            perchPosition = transform.position;
            perchRotation = transform.rotation;
            if (head != null) headRest = head.localRotation;
            ResetToPerch();
        }

        public void ResetToPerch()
        {
            HasFlown = false;
            transform.SetPositionAndRotation(perchPosition, perchRotation);
            if (visual != null) visual.gameObject.SetActive(true);
            SetWings(70f); // folded down along the body
            nextChirp = Time.time + Random.Range(chirpInterval.x, chirpInterval.y);
            nextPeck = Time.time + Random.Range(1f, 3f);
        }

        /// <summary>Shrieks and flies away. Does nothing if it has already gone.</summary>
        public void Startle()
        {
            if (HasFlown) return;
            HasFlown = true;
            flightTime = 0f;
            Vector3 dir = new Vector3(flyDirection.x, 0f, flyDirection.z);
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            velocity = (dir * 0.6f + Vector3.up * 0.8f) * flySpeed * 0.6f;
            if (voice != null)
            {
                if (screech != null) voice.PlayOneShot(screech, 1f);
                if (flutter != null) voice.PlayOneShot(flutter, 0.9f);
            }
        }

        void Update()
        {
            if (HasFlown) Fly();
            else Perch();
        }

        void Perch()
        {
            if (Time.time >= nextChirp)
            {
                nextChirp = Time.time + Random.Range(chirpInterval.x, chirpInterval.y);
                if (voice != null && chirp != null)
                {
                    voice.pitch = Random.Range(0.92f, 1.12f);
                    voice.PlayOneShot(chirp, 0.55f);
                }
            }

            // Little pecks and head turns, so it reads as alive.
            if (head != null)
            {
                if (peckTime < 0f && Time.time >= nextPeck)
                {
                    peckTime = 0f;
                    nextPeck = Time.time + Random.Range(1.5f, 4f);
                }
                Quaternion look = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.8f) * 35f, 0f);
                if (peckTime >= 0f)
                {
                    peckTime += Time.deltaTime;
                    float k = peckTime / 0.35f;
                    if (k >= 1f) peckTime = -1f;
                    else look *= Quaternion.Euler(Mathf.Sin(k * Mathf.PI) * 50f, 0f, 0f);
                }
                head.localRotation = headRest * look;
            }
            SetWings(70f + Mathf.Sin(Time.time * 1.7f) * 2f);
        }

        void Fly()
        {
            flightTime += Time.deltaTime;
            if (flightTime > flySeconds)
            {
                if (visual != null && visual.gameObject.activeSelf) visual.gameObject.SetActive(false);
                return;
            }
            Vector3 dir = new Vector3(flyDirection.x, 0f, flyDirection.z).normalized;
            // Burst upward first, then level out and speed away.
            Vector3 target = (dir * (flightTime < 0.6f ? 0.5f : 1f) + Vector3.up * (flightTime < 0.6f ? 0.9f : 0.25f)).normalized * flySpeed;
            velocity = Vector3.Lerp(velocity, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
            transform.position += velocity * Time.deltaTime;
            if (velocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(velocity.normalized, Vector3.up), 1f - Mathf.Exp(-8f * Time.deltaTime));
            SetWings(Mathf.Sin(flightTime * 26f) * 55f + 5f);
        }

        void SetWings(float angle)
        {
            if (wingLeft != null) wingLeft.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (wingRight != null) wingRight.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }
}
