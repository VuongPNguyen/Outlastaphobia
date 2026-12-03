// Outlastaphobia - Megalophobia level: the Sentinel, a giant head with two floating hands.

using System;
using System.Collections;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    public enum SentinelState { Patrolling, Turning, Approaching, Grabbing, Holding }

    /// <summary>
    /// The giant. It has no body: a head and two hands that float together above the street.
    ///
    /// The object's origin is the point on the ground under the head, and the whole thing is scaled
    /// uniformly. At scale 1 the model is Base Height tall (ground to the top of the head), so its height
    /// in metres is always PlayerHeight * HeightMultiplier. While patrolling it is Patrol Height Multiplier
    /// times the player's height; while approaching it grows with the remaining distance until it is
    /// Final Height Multiplier times the player's height when it arrives.
    ///
    /// The level drives it with coroutines: TurnToward, Approach and Grab. Patrolling runs by itself.
    /// The player's camera is never touched here: only the Sentinel moves.
    /// </summary>
    public class Sentinel : MonoBehaviour
    {
        [Header("Parts")]
        [Tooltip("Child that holds the head and the hands. It bobs while floating.")]
        public Transform model;
        public Transform head;
        public SentinelHand leftHand;
        public SentinelHand rightHand;
        [Tooltip("Eye renderers. Their colour changes when the Sentinel notices the player.")]
        public Renderer[] eyes;
        [ColorUsage(false, true)] public Color calmEyeColor = new Color(0.9f, 0.85f, 0.7f) * 0.6f;
        [ColorUsage(false, true)] public Color alertEyeColor = new Color(1f, 0.25f, 0.12f) * 3f;

        [Header("Size")]
        [Tooltip("Height of the model at scale 1, from the ground to the top of the head (model units).")]
        public float baseHeight = 1.78f;
        [Tooltip("The Sentinel's height while patrolling, as a multiple of the player's height.")]
        public float patrolHeightMultiplier = 4f;
        [Tooltip("The Sentinel's height when it reaches the player, as a multiple of the player's height.")]
        public float finalHeightMultiplier = 8f;
        [Tooltip("Shape of the growth over the approach. 1 = grows evenly with distance, >1 = most of the growth happens at the end.")]
        public float growthExponent = 1.6f;

        [Header("Patrol")]
        public Transform[] waypoints;
        [Tooltip("Patrol speed in m/s.")]
        public float patrolSpeed = 2.4f;
        [Tooltip("How fast it turns while patrolling, in degrees per second.")]
        public float patrolTurnRate = 22f;
        [Tooltip("Pause at each waypoint, in seconds.")]
        public float waypointPause = 2.5f;
        [Tooltip("How far the head looks left and right while patrolling, in degrees.")]
        public float lookAroundAngle = 40f;
        [Tooltip("Seconds for one full left-right look.")]
        public float lookAroundPeriod = 7f;

        [Header("Floating")]
        [Tooltip("Up-down bob while floating, in model units.")]
        public float hoverBob = 0.035f;
        public float hoverPeriod = 3.4f;

        [Header("Alert")]
        [Tooltip("Seconds to turn and face the player after being alerted.")]
        public float turnSeconds = 1.6f;
        [Tooltip("The farthest the head may turn away from the body to look at the player, in degrees.")]
        public float maxHeadAngle = 70f;

        [Header("Approach")]
        [Tooltip("Seconds from the end of the turn until it reaches the player.")]
        public float approachSeconds = 12f;
        [Tooltip("Where it stops, as a distance from the player in model units (multiplied by the final scale).")]
        public float stopDistance = 0.85f;

        [Header("Grab")]
        [Tooltip("Seconds for the hands to come together around the player.")]
        public float grabSeconds = 3.2f;
        [Tooltip("Distance of each palm from the player's chest when the hands have closed, in metres.")]
        public float closedPalmDistance = 0.42f;
        [Tooltip("Distance of each palm from the player's chest before they close in, as a fraction of the Sentinel's height.")]
        public float openPalmDistance = 0.2f;

        [Header("Footsteps (heavy pulses as it moves)")]
        public float patrolStepInterval = 2.6f;
        [Tooltip("Strength of a patrol step, 0..1.")]
        public float patrolStepStrength = 0.12f;
        public float approachStepIntervalFar = 1.4f;
        public float approachStepIntervalNear = 0.75f;
        [Tooltip("How far the model dips on each step, in model units.")]
        public float stepDip = 0.04f;

        /// <summary>A heavy step: world position and strength 0..1.</summary>
        public event Action<Vector3, float> Footstep;

        public SentinelState State { get; private set; } = SentinelState.Patrolling;

        /// <summary>Player's height in metres; the level sets it once the player has been measured.</summary>
        public float PlayerHeight { get; set; } = 1.75f;

        public float HeightMultiplier { get; private set; }

        /// <summary>The Sentinel's height in metres, ground to the top of the head.</summary>
        public float CurrentHeight => PlayerHeight * HeightMultiplier;

        /// <summary>0 when the approach starts, 1 when it has reached the player.</summary>
        public float Proximity01 { get; private set; }

        Vector3 startPosition;
        Quaternion startRotation;
        Vector3 leftRestPosition, rightRestPosition;
        Quaternion leftRestRotation, rightRestRotation;
        int waypointIndex;
        float pauseLeft;
        float stepTimer;
        float dipTime = -1f;
        Transform lookTarget;
        bool handsDriven;
        MaterialPropertyBlock eyeBlock;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            startPosition = transform.position;
            startRotation = transform.rotation;
            if (leftHand != null)
            {
                leftRestPosition = leftHand.transform.localPosition;
                leftRestRotation = leftHand.transform.localRotation;
            }
            if (rightHand != null)
            {
                rightRestPosition = rightHand.transform.localPosition;
                rightRestRotation = rightHand.transform.localRotation;
            }
            eyeBlock = new MaterialPropertyBlock();
            ResetToPatrol();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Puts the Sentinel back where it started, patrolling, at patrol size.</summary>
        public void ResetToPatrol()
        {
            StopAllCoroutines();
            transform.SetPositionAndRotation(startPosition, startRotation);
            SetHeightMultiplier(patrolHeightMultiplier);
            waypointIndex = 0;
            pauseLeft = 0f;
            stepTimer = patrolStepInterval * 0.5f;
            lookTarget = null;
            handsDriven = false;
            Proximity01 = 0f;
            if (leftHand != null)
            {
                leftHand.transform.SetLocalPositionAndRotation(leftRestPosition, leftRestRotation);
                leftHand.Relax();
            }
            if (rightHand != null)
            {
                rightHand.transform.SetLocalPositionAndRotation(rightRestPosition, rightRestRotation);
                rightHand.Relax();
            }
            if (head != null) head.localRotation = Quaternion.identity;
            SetEyes(calmEyeColor);
            State = SentinelState.Patrolling;
        }

        public void SetHeightMultiplier(float multiplier)
        {
            HeightMultiplier = Mathf.Max(0.01f, multiplier);
            float scale = PlayerHeight * HeightMultiplier / Mathf.Max(0.01f, baseHeight);
            transform.localScale = Vector3.one * scale;
        }

        /// <summary>Stops patrolling, looks at the target and turns the whole body to face it.</summary>
        public IEnumerator TurnToward(Transform target)
        {
            State = SentinelState.Turning;
            lookTarget = target;
            SetEyes(alertEyeColor);

            Quaternion from = transform.rotation;
            float t = 0f;
            while (t < turnSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / turnSeconds));
                transform.rotation = Quaternion.Slerp(from, FacingRotation(target.position), k);
                yield return null;
            }
            transform.rotation = FacingRotation(target.position);
        }

        /// <summary>Moves straight at the player, growing as the remaining distance shrinks.</summary>
        public IEnumerator Approach(Transform playerHead)
        {
            State = SentinelState.Approaching;
            lookTarget = playerHead;
            Proximity01 = 0f;

            Vector3 player = Flat(playerHead.position, transform.position.y);
            Vector3 away = Flat(transform.position - player, 0f);
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
            away.Normalize();

            float startDistance = Vector3.Distance(Flat(transform.position, 0f), Flat(player, 0f));
            float finalScale = PlayerHeight * finalHeightMultiplier / Mathf.Max(0.01f, baseHeight);
            float finalDistance = stopDistance * finalScale;
            if (startDistance < finalDistance) startDistance = finalDistance; // already close: grow where it stands

            stepTimer = 0f;
            float t = 0f;
            float duration = Mathf.Max(0.1f, approachSeconds);
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                // Starts slowly, keeps coming at a steady pace, settles at the end.
                float eased = k * k * (3f - 2f * k);
                float distance = Mathf.Lerp(startDistance, finalDistance, eased);

                // Size follows the remaining distance.
                float span = startDistance - finalDistance;
                float growth = span > 0.001f ? 1f - (distance - finalDistance) / span : 1f;
                Proximity01 = Mathf.Clamp01(growth);
                SetHeightMultiplier(Mathf.Lerp(patrolHeightMultiplier, finalHeightMultiplier, Mathf.Pow(Proximity01, growthExponent)));

                transform.position = player + away * distance;
                transform.rotation = FacingRotation(playerHead.position);

                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f && k < 0.97f)
                {
                    stepTimer = Mathf.Lerp(approachStepIntervalFar, approachStepIntervalNear, Proximity01);
                    Step(Mathf.Lerp(0.3f, 1f, Proximity01));
                }
                yield return null;
            }
            Proximity01 = 1f;
            SetHeightMultiplier(finalHeightMultiplier);
        }

        /// <summary>
        /// Brings both hands in from the sides and closes them around the player's chest.
        /// 'progress' is called every frame with 0..1, so the level can fade out in time with it.
        /// </summary>
        public IEnumerator Grab(Transform playerHead, Action<float> progress)
        {
            State = SentinelState.Grabbing;
            lookTarget = playerHead;
            handsDriven = true;

            Vector3 chest = playerHead.position + Vector3.down * 0.3f;
            Vector3 toPlayer = Flat(chest - transform.position, 0f);
            if (toPlayer.sqrMagnitude < 0.0001f) toPlayer = transform.forward;
            toPlayer.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, toPlayer).normalized; // the Sentinel's right, as it faces the player

            Transform lt = leftHand != null ? leftHand.transform : null;
            Transform rt = rightHand != null ? rightHand.transform : null;
            Vector3 lFrom = lt != null ? lt.position : chest, rFrom = rt != null ? rt.position : chest;
            Quaternion lFromRot = lt != null ? lt.rotation : Quaternion.identity, rFromRot = rt != null ? rt.rotation : Quaternion.identity;

            float open = Mathf.Max(closedPalmDistance + 0.5f, CurrentHeight * openPalmDistance);
            // Palms face the player; the fingers point up and lean slightly towards the Sentinel's face.
            Vector3 fingerUp = (Vector3.up - toPlayer * 0.25f).normalized;
            Quaternion lPalm = Quaternion.LookRotation(right, fingerUp);   // left hand is on the left, palm faces right
            Quaternion rPalm = Quaternion.LookRotation(-right, fingerUp);

            float t = 0f;
            float duration = Mathf.Max(0.1f, grabSeconds);
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);

                // First 45%: swing in to an open cup either side of the player. Then close.
                float swing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.45f));
                float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.45f) / 0.55f));
                float gap = Mathf.Lerp(open, closedPalmDistance, close);
                Vector3 lift = Vector3.up * (CurrentHeight * 0.04f * (1f - close));

                if (lt != null)
                {
                    lt.position = Vector3.Lerp(lFrom, chest - right * gap + lift, swing);
                    lt.rotation = Quaternion.Slerp(lFromRot, lPalm, swing);
                    leftHand.TargetCurl = Mathf.Lerp(leftHand.relaxedCurl, 1f, close);
                }
                if (rt != null)
                {
                    rt.position = Vector3.Lerp(rFrom, chest + right * gap + lift, swing);
                    rt.rotation = Quaternion.Slerp(rFromRot, rPalm, swing);
                    rightHand.TargetCurl = Mathf.Lerp(rightHand.relaxedCurl, 1f, close);
                }
                if (k > 0.4f && k - Time.deltaTime / duration <= 0.4f) Step(1f); // the hands start to close: one last heavy beat

                progress?.Invoke(k);
                yield return null;
            }
            progress?.Invoke(1f);
            State = SentinelState.Holding;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (State == SentinelState.Patrolling) Patrol();
        }

        void LateUpdate()
        {
            float bob = Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, hoverPeriod)) * hoverBob;
            if (dipTime >= 0f)
            {
                dipTime += Time.deltaTime;
                float k = dipTime / 0.6f;
                if (k >= 1f) dipTime = -1f;
                else bob -= stepDip * Mathf.Sin(k * Mathf.PI) * (1f - k);
            }
            if (model != null) model.localPosition = new Vector3(0f, bob, 0f);

            UpdateHead();
            if (!handsDriven) FloatHands();
        }

        void Patrol()
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = patrolStepInterval;
                Step(patrolStepStrength);
            }

            if (waypoints == null || waypoints.Length == 0) return;
            if (pauseLeft > 0f)
            {
                pauseLeft -= Time.deltaTime;
                return;
            }

            Transform wp = waypoints[waypointIndex % waypoints.Length];
            if (wp == null)
            {
                waypointIndex++;
                return;
            }
            Vector3 to = Flat(wp.position - transform.position, 0f);
            if (to.magnitude < 0.6f)
            {
                waypointIndex = (waypointIndex + 1) % waypoints.Length;
                pauseLeft = waypointPause;
                return;
            }

            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, patrolTurnRate * Time.deltaTime);
            // Only glide forward once it is roughly facing the way it is going.
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
            transform.position += to.normalized * (patrolSpeed * facing * facing * Time.deltaTime);
        }

        void UpdateHead()
        {
            if (head == null || head.parent == null) return;
            Quaternion targetLocal;
            if (lookTarget != null)
            {
                Vector3 dir = lookTarget.position - head.position;
                if (dir.sqrMagnitude < 0.0001f) return;
                Quaternion world = Quaternion.LookRotation(dir.normalized, Vector3.up);
                targetLocal = Quaternion.Inverse(head.parent.rotation) * world;
                targetLocal = Quaternion.RotateTowards(Quaternion.identity, targetLocal, maxHeadAngle);
            }
            else
            {
                float yaw = Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, lookAroundPeriod)) * lookAroundAngle;
                float pitch = 6f + 4f * Mathf.Sin(Time.time * 0.37f);
                targetLocal = Quaternion.Euler(pitch, yaw, 0f);
            }
            float speed = lookTarget != null ? 4f : 1.5f;
            head.localRotation = Quaternion.Slerp(head.localRotation, targetLocal, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }

        void FloatHands()
        {
            float t = Time.time;
            if (leftHand != null)
                leftHand.transform.SetLocalPositionAndRotation(
                    leftRestPosition + new Vector3(0f, Mathf.Sin(t * 0.9f) * 0.03f, Mathf.Sin(t * 0.6f) * 0.02f),
                    leftRestRotation * Quaternion.Euler(Mathf.Sin(t * 0.7f) * 4f, 0f, Mathf.Sin(t * 0.5f) * 3f));
            if (rightHand != null)
                rightHand.transform.SetLocalPositionAndRotation(
                    rightRestPosition + new Vector3(0f, Mathf.Sin(t * 0.9f + 1.9f) * 0.03f, Mathf.Sin(t * 0.6f + 1.1f) * 0.02f),
                    rightRestRotation * Quaternion.Euler(Mathf.Sin(t * 0.7f + 2.3f) * 4f, 0f, Mathf.Sin(t * 0.5f + 0.7f) * 3f));
        }

        void Step(float strength)
        {
            dipTime = 0f;
            Footstep?.Invoke(transform.position, Mathf.Clamp01(strength));
        }

        void SetEyes(Color color)
        {
            if (eyes == null) return;
            foreach (Renderer r in eyes)
            {
                if (r == null) continue;
                r.GetPropertyBlock(eyeBlock);
                eyeBlock.SetColor(EmissionId, color);
                r.SetPropertyBlock(eyeBlock);
            }
        }

        Quaternion FacingRotation(Vector3 target)
        {
            Vector3 dir = Flat(target - transform.position, 0f);
            if (dir.sqrMagnitude < 0.0001f) return transform.rotation;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        static Vector3 Flat(Vector3 v, float y)
        {
            return new Vector3(v.x, y, v.z);
        }

        void OnDrawGizmosSelected()
        {
            if (waypoints == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.9f);
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform a = waypoints[i], b = waypoints[(i + 1) % waypoints.Length];
                if (a == null || b == null) continue;
                Gizmos.DrawLine(a.position, b.position);
                Gizmos.DrawWireSphere(a.position, 1f);
            }
        }
    }
}
