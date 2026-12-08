// Outlastaphobia - Acrophobia level: the plank bends, twists and creaks under the player.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Deforms the plank mesh like a beam resting on two supports with the player's weight on it.
    /// The movement is only a few centimetres (the real floor does not move, so more would feel wrong),
    /// but together with the creaks it is enough to make the plank feel alive.
    /// The mesh must run along local +Z from z = 0 to z = length, with the top face at y = 0.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class PlankSway : MonoBehaviour
    {
        [Tooltip("Length of the plank along local Z, in metres.")]
        public float length = 2f;
        [Tooltip("How far the middle sinks under the player, in metres.")]
        public float maxSag = 0.028f;
        [Tooltip("How far the plank twists side to side, in degrees.")]
        public float maxRoll = 1.3f;
        [Tooltip("The plank creaks every time the player has moved this far along it.")]
        public float stepDistance = 0.3f;
        [Tooltip("How far the plank dips, then springs back, with each of those steps, in metres.")]
        public float stepBounce = 0.012f;

        [Header("Audio")]
        public AudioSource creakSource;
        public AudioClip[] creaks;
        public AudioClip crack;

        /// <summary>Extra twist from the wind, set by the level (0..1).</summary>
        public float Gust { get; set; }

        Mesh mesh;
        Vector3[] rest;
        Vector3[] work;

        float weight;        // 0 = nobody on the plank, 1 = player on it (smoothed)
        float targetWeight;
        float loadPosition = 0.5f;
        float lastCreakMetres = -10f;
        float jolt;
        float step;          // 1 just after a footstep, back to 0 a quarter of a second later
        int lastCreakIndex = -1;

        void Awake()
        {
            var filter = GetComponent<MeshFilter>();
            mesh = Instantiate(filter.sharedMesh);
            mesh.name = filter.sharedMesh.name + " (runtime)";
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            rest = mesh.vertices;
            work = new Vector3[rest.Length];
        }

        /// <summary>Tells the plank where the player is. progress01: 0 = hoist end, 1 = far end.</summary>
        public void SetLoad(bool onPlank, float progress01, Vector3 headWorldPosition)
        {
            targetWeight = onPlank ? 1f : 0f;
            if (!onPlank) return;

            loadPosition = Mathf.Clamp(progress01, 0.02f, 0.98f);
            float metres = progress01 * length;
            if (Mathf.Abs(metres - lastCreakMetres) >= stepDistance)
            {
                lastCreakMetres = metres;
                Creak(headWorldPosition);
            }
        }

        /// <summary>A sudden drop and a loud crack (a scripted scare partway across).</summary>
        public void Jolt(Vector3 headWorldPosition)
        {
            jolt = 1f;
            if (creakSource != null && crack != null)
            {
                MoveSourceTo(headWorldPosition);
                creakSource.pitch = 1f;
                creakSource.PlayOneShot(crack, 1f);
            }
            AcroHaptics.Pulse(0.9f, 0.22f);
        }

        void Creak(Vector3 headWorldPosition)
        {
            step = 1f;
            if (creakSource == null || creaks == null || creaks.Length == 0) return;

            int index = Random.Range(0, creaks.Length);
            if (index == lastCreakIndex) index = (index + 1) % creaks.Length;
            lastCreakIndex = index;

            MoveSourceTo(headWorldPosition);
            creakSource.pitch = Random.Range(0.86f, 1.14f);
            // Louder in the middle, where the plank flexes most.
            float flex = Mathf.Sin(loadPosition * Mathf.PI);
            creakSource.PlayOneShot(creaks[index], Mathf.Lerp(0.35f, 0.9f, flex));
            AcroHaptics.Pulse(Mathf.Lerp(0.08f, 0.22f, flex), 0.07f);
        }

        void MoveSourceTo(Vector3 headWorldPosition)
        {
            Vector3 p = headWorldPosition;
            p.y = transform.position.y;
            creakSource.transform.position = p;
        }

        void LateUpdate()
        {
            weight = Mathf.MoveTowards(weight, targetWeight, Time.deltaTime * 3f);
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 1.8f);
            step = Mathf.MoveTowards(step, 0f, Time.deltaTime * 4f);

            float sway = (Mathf.PerlinNoise(Time.time * 1.1f, 3.7f) - 0.5f) * 2f;
            float flutter = (Mathf.PerlinNoise(Time.time * 6.5f, 9.1f) - 0.5f) * 2f;
            float rollDegrees = maxRoll * (sway * (0.35f + 0.65f * weight) + flutter * 0.5f * Gust);
            float rollSlope = Mathf.Tan(rollDegrees * Mathf.Deg2Rad);
            float sag = maxSag * weight + 0.02f * Mathf.Sin(jolt * Mathf.PI) * jolt + stepBounce * Mathf.Sin(step * Mathf.PI) * weight;
            float bounce = Mathf.Sin(Time.time * 19f) * 0.0025f * (jolt + Gust * 0.3f);

            float p = loadPosition;
            for (int i = 0; i < rest.Length; i++)
            {
                Vector3 v = rest[i];
                float u = Mathf.Clamp01(v.z / length);
                float pinned = Mathf.Sin(u * Mathf.PI);          // 0 at both supports, 1 in the middle
                v.y -= (sag + bounce) * BeamShape(u, p);
                v.y += v.x * rollSlope * pinned;
                work[i] = v;
            }
            mesh.vertices = work;
        }

        /// <summary>
        /// Deflection of a simply supported beam with a point load at 'p', evaluated at 'u'
        /// (both 0..1 along the beam), scaled so a load in the middle gives 1 in the middle.
        /// </summary>
        static float BeamShape(float u, float p)
        {
            if (u > p)
            {
                u = 1f - u;
                p = 1f - p;
            }
            float b = 1f - p;
            return 8f * b * u * (1f - b * b - u * u);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
