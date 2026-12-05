// Outlastaphobia - Acrophobia level: a few birds circling below, which can swoop past the plank.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Moving things far below are what make height readable, so a small flock circles under the plank.
    /// FlyBy() sends the flock across just beneath the player's feet (the level does this once, mid-plank).
    /// Each bird needs two children named "WingL" and "WingR" that get rotated to flap.
    /// </summary>
    public class BirdFlock : MonoBehaviour
    {
        public Transform[] birds;

        [Header("Circling (local space of this object)")]
        public Vector3 orbitCentre = new Vector3(8f, -14f, 6f);
        public float orbitRadius = 16f;
        public float orbitSpeed = 7f;
        public float spread = 3.5f;

        [Header("Fly-by")]
        public AudioSource flutterSource;
        public AudioClip flutter;

        Transform[] wingLeft, wingRight;
        Vector3[] offsets;
        float[] flapPhase;
        Vector3[] lastPosition;

        float orbitAngle;
        float flyByTime = -1f;
        float flyByDuration = 4f;
        Vector3 flyByFrom, flyByTo;

        void Awake()
        {
            int n = birds != null ? birds.Length : 0;
            wingLeft = new Transform[n];
            wingRight = new Transform[n];
            offsets = new Vector3[n];
            flapPhase = new float[n];
            lastPosition = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (birds[i] == null) continue;
                wingLeft[i] = birds[i].Find("WingL");
                wingRight[i] = birds[i].Find("WingR");
                offsets[i] = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.35f, 0.35f), Random.Range(-1f, 1f));
                flapPhase[i] = Random.Range(0f, 10f);
                lastPosition[i] = birds[i].position;
            }
            orbitAngle = Random.Range(0f, Mathf.PI * 2f);
        }

        /// <summary>Sends the flock from one point to another (local space), then back to circling.</summary>
        public void FlyBy(Vector3 fromLocal, Vector3 toLocal, float seconds)
        {
            flyByFrom = fromLocal;
            flyByTo = toLocal;
            flyByDuration = Mathf.Max(1f, seconds);
            flyByTime = 0f;
            if (flutterSource != null && flutter != null)
            {
                flutterSource.transform.localPosition = Vector3.Lerp(fromLocal, toLocal, 0.5f);
                flutterSource.PlayOneShot(flutter, 0.9f);
            }
        }

        void Update()
        {
            if (birds == null) return;

            orbitAngle += orbitSpeed / Mathf.Max(1f, orbitRadius) * Time.deltaTime;
            Vector3 orbit = orbitCentre + new Vector3(Mathf.Cos(orbitAngle), 0f, Mathf.Sin(orbitAngle)) * orbitRadius;
            orbit.y += Mathf.Sin(orbitAngle * 2.3f) * 1.5f;

            // During a fly-by the flock's centre blends from the orbit onto the fly-by line and back.
            Vector3 centre = orbit;
            float tight = 1f;
            if (flyByTime >= 0f)
            {
                flyByTime += Time.deltaTime;
                float k = flyByTime / flyByDuration;
                if (k >= 1f) flyByTime = -1f;
                else
                {
                    float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(k, 1f - k) * 5f));
                    Vector3 line = Vector3.Lerp(flyByFrom, flyByTo, k);
                    line.y += Mathf.Sin(k * Mathf.PI) * 0.8f;
                    centre = Vector3.Lerp(orbit, line, blend);
                    tight = Mathf.Lerp(1f, 0.45f, blend);
                }
            }

            for (int i = 0; i < birds.Length; i++)
            {
                Transform bird = birds[i];
                if (bird == null) continue;

                // Each bird wanders a little around its slot in the flock.
                Vector3 wander = new Vector3(
                    Mathf.PerlinNoise(Time.time * 0.4f, i * 3.1f) - 0.5f,
                    Mathf.PerlinNoise(i * 5.7f, Time.time * 0.5f) - 0.5f,
                    Mathf.PerlinNoise(Time.time * 0.45f + 9f, i * 1.3f) - 0.5f);
                Vector3 local = centre + (offsets[i] + wander) * (spread * tight);
                Vector3 world = transform.TransformPoint(local);

                Vector3 velocity = world - lastPosition[i];
                lastPosition[i] = world;
                bird.position = world;
                if (velocity.sqrMagnitude > 0.000001f)
                {
                    Quaternion look = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                    bird.rotation = Quaternion.Slerp(bird.rotation, look, 1f - Mathf.Exp(-6f * Time.deltaTime));
                }

                float flap = Mathf.Sin(Time.time * 11f + flapPhase[i]) * 38f + 8f;
                if (wingLeft[i] != null) wingLeft[i].localRotation = Quaternion.Euler(0f, 0f, flap);
                if (wingRight[i] != null) wingRight[i].localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }
    }
}
