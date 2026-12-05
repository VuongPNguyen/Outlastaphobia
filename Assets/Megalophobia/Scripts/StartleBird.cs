// Outlastaphobia - Megalophobia level: the bird that gives the player away.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A pigeon perched somewhere on the plaza. Each attempt it lands on a perch picked at random from
    /// Perches, never too close to where the player starts, so the player can look round and walk a few
    /// steps before they have to worry about it.
    /// While perched it pecks, looks about and coos now and then. The level sets Nervous01 as the player
    /// comes close: it stops pecking, crouches, jerks its head about and twitches its wings.
    /// Startle() makes it shriek and burst away into the air: that is the sound that alerts the Sentinel.
    /// Startle(from, false) makes it take off without the shriek (the rest of the flock, when one of them shrieks).
    /// ResetToPerch() puts it on a (new) perch for the next attempt; with several pigeons, the level passes
    /// the perches already taken so they spread out over the plaza.
    /// The bird's visible parts live under 'visual'; the wings are rotated about their local Z to flap.
    /// </summary>
    public class StartleBird : MonoBehaviour
    {
        [Header("Parts")]
        public Transform visual;
        public Transform head;
        public Transform wingLeft;
        public Transform wingRight;

        [Header("Where it perches")]
        [Tooltip("Possible perches (the bird stands at each one's position). Empty: it stays where it was placed.")]
        public Transform[] perches;
        [Tooltip("Usually the player's start point: perches closer to it than Min Distance are not used.")]
        public Transform avoid;
        public float minDistance = 10f;
        [Tooltip("Keeps this far (metres) from the perches other pigeons have taken, if it can.")]
        public float spacing = 7f;

        [Header("Sound")]
        public AudioSource voice;
        public AudioClip screech;
        public AudioClip chirp;
        public AudioClip flutter;
        [Tooltip("Seconds between chirps while perched (random in this range).")]
        public Vector2 chirpInterval = new Vector2(5f, 12f);

        [Header("Flight")]
        [Tooltip("World direction it flies off in, unless it is startled from a given point (then: away from it).")]
        public Vector3 flyDirection = new Vector3(0.5f, 0f, 1f);
        public float flySpeed = 7f;
        [Tooltip("Seconds until it is out of sight and hidden.")]
        public float flySeconds = 5f;

        public bool HasFlown { get; private set; }

        /// <summary>How nervous it is, 0..1. Set by the level from the player's distance and speed.</summary>
        public float Nervous01 { get; set; }

        /// <summary>Index of the perch it is on, or -1 if it has no perches.</summary>
        public int PerchIndex { get; private set; } = -1;

        Vector3 perchPosition;
        Quaternion perchRotation;
        Vector3 velocity;
        Vector3 flight;
        float flightTime;
        float nextChirp;
        float peckTime = -1f;
        float nextPeck;
        Quaternion headRest;
        Vector3 visualRest;
        float headYaw, headYawTarget, nextHeadTurn;

        void Awake()
        {
            perchPosition = transform.position;
            perchRotation = transform.rotation;
            if (head != null) headRest = head.localRotation;
            if (visual != null) visualRest = visual.localPosition;
            ResetToPerch();
        }

        /// <summary>Lands it on a perch (a new random one, if there are perches) and folds its wings.</summary>
        public void ResetToPerch()
        {
            ResetToPerch(null);
        }

        /// <summary>As ResetToPerch(), keeping away from 'taken' (positions of other pigeons); adds its own.</summary>
        public void ResetToPerch(System.Collections.Generic.List<Vector3> taken)
        {
            ChoosePerch(taken);
            if (taken != null) taken.Add(perchPosition);
            HasFlown = false;
            Nervous01 = 0f;
            transform.SetPositionAndRotation(perchPosition, perchRotation);
            if (visual != null) visual.gameObject.SetActive(true);
            SetWings(70f); // folded down along the body
            nextChirp = Time.time + Random.Range(chirpInterval.x, chirpInterval.y);
            nextPeck = Time.time + Random.Range(1f, 3f);
        }

        void ChoosePerch(System.Collections.Generic.List<Vector3> taken)
        {
            if (perches == null || perches.Length == 0) return;
            var usable = new System.Collections.Generic.List<int>();
            // Best: away from the start and from the other pigeons; then just away from the start.
            for (int pass = 0; pass < 3 && usable.Count == 0; pass++)
            {
                for (int i = 0; i < perches.Length; i++)
                {
                    if (perches[i] == null) continue;
                    Vector3 p = perches[i].position;
                    if (pass < 2 && avoid != null && Flat(p - avoid.position).magnitude < minDistance) continue;
                    if (pass == 0 && taken != null && taken.Exists(t => Flat(t - p).magnitude < spacing)) continue;
                    if (pass == 1 && taken != null && taken.Exists(t => Flat(t - p).magnitude < 0.5f)) continue;
                    usable.Add(i);
                }
            }
            if (usable.Count == 0) return;
            // A different perch from last time, if there is a choice.
            if (usable.Count > 1) usable.Remove(PerchIndex);
            PerchIndex = usable[Random.Range(0, usable.Count)];
            perchPosition = perches[PerchIndex].position;
            perchRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        /// <summary>Shrieks and flies away. Does nothing if it has already gone.</summary>
        public void Startle()
        {
            Vector3 dir = new Vector3(flyDirection.x, 0f, flyDirection.z);
            Launch(dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward);
        }

        /// <summary>Shrieks (unless 'shriek' is false) and flies away from 'from' (the player).</summary>
        public void Startle(Vector3 from, bool shriek = true)
        {
            Vector3 away = Flat(transform.position - from);
            if (away.sqrMagnitude < 0.0001f) away = transform.forward;
            Launch((away.normalized + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f))).normalized, shriek);
        }

        void Launch(Vector3 direction, bool shriek = true)
        {
            if (HasFlown) return;
            HasFlown = true;
            flightTime = 0f;
            flight = Flat(direction).normalized;
            velocity = (flight * 0.6f + Vector3.up * 0.8f) * flySpeed * 0.6f;
            if (visual != null) visual.localPosition = visualRest;
            if (voice != null)
            {
                voice.pitch = shriek ? 1f : Random.Range(0.9f, 1.15f);
                if (shriek && screech != null) voice.PlayOneShot(screech, 1f);
                if (flutter != null) voice.PlayOneShot(flutter, shriek ? 0.9f : 0.6f);
            }
        }

        void Update()
        {
            if (HasFlown) Fly();
            else Perch();
        }

        void Perch()
        {
            float nervous = Mathf.Clamp01(Nervous01);
            if (Time.time >= nextChirp)
            {
                nextChirp = Time.time + Random.Range(chirpInterval.x, chirpInterval.y);
                if (voice != null && chirp != null && nervous < 0.5f)
                {
                    voice.pitch = Random.Range(0.92f, 1.12f);
                    voice.PlayOneShot(chirp, 0.6f);
                }
            }

            // Little pecks and head turns, so it reads as alive. A nervous bird stops pecking and its head
            // jerks about quickly.
            if (head != null)
            {
                if (Time.time >= nextHeadTurn)
                {
                    nextHeadTurn = Time.time + Mathf.Lerp(Random.Range(0.6f, 1.6f), Random.Range(0.12f, 0.35f), nervous);
                    headYawTarget = Random.Range(-60f, 60f);
                }
                headYaw = Mathf.Lerp(headYaw, headYawTarget, 1f - Mathf.Exp(-Mathf.Lerp(6f, 30f, nervous) * Time.deltaTime));
                if (peckTime < 0f && Time.time >= nextPeck && nervous < 0.3f)
                {
                    peckTime = 0f;
                    nextPeck = Time.time + Random.Range(1.5f, 4f);
                }
                Quaternion look = Quaternion.Euler(-12f * nervous, headYaw, 0f);
                if (peckTime >= 0f)
                {
                    peckTime += Time.deltaTime;
                    float k = peckTime / 0.35f;
                    if (k >= 1f) peckTime = -1f;
                    else look *= Quaternion.Euler(Mathf.Sin(k * Mathf.PI) * 50f, 0f, 0f);
                }
                head.localRotation = headRest * look;
            }
            if (visual != null) visual.localPosition = visualRest + Vector3.down * (0.012f * nervous); // crouches, ready to go
            float twitch = Mathf.Lerp(2f, 9f, nervous) * Mathf.Sin(Time.time * Mathf.Lerp(1.7f, 14f, nervous));
            SetWings(70f + twitch);
        }

        void Fly()
        {
            flightTime += Time.deltaTime;
            if (flightTime > flySeconds)
            {
                if (visual != null && visual.gameObject.activeSelf) visual.gameObject.SetActive(false);
                return;
            }
            // Burst upward first, then level out and speed away.
            Vector3 target = (flight * (flightTime < 0.6f ? 0.5f : 1f) + Vector3.up * (flightTime < 0.6f ? 0.9f : 0.25f)).normalized * flySpeed;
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

        static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }
    }
}
