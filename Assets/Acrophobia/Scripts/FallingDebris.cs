// Outlastaphobia - Acrophobia level: loose things that go over the edge when the plank cracks.

using System.Collections;
using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// Drops a few loose objects off the edge and lets them fall all the way to the street.
    /// Watching something fall, and waiting for it to land, is the most direct way to feel how high up you are:
    /// from 200 m it takes more than six seconds. The pieces fall under plain gravity (no physics engine),
    /// tumble, shrink out of sight, and the clatter arrives from far below when the first one lands.
    /// </summary>
    public class FallingDebris : MonoBehaviour
    {
        [Tooltip("The objects to drop, in the order they go.")]
        public Transform[] pieces;
        [Tooltip("World height of the street. A piece disappears when it gets there.")]
        public float groundY = -200f;
        [Tooltip("How each piece leaves the edge, in metres per second (world space).")]
        public Vector3 push = new Vector3(0f, 0.7f, -1.2f);
        [Tooltip("Seconds between one piece going and the next.")]
        public float stagger = 0.22f;
        [Tooltip("Falling speed stops growing here, like air resistance (metres per second).")]
        public float terminalSpeed = 55f;

        [Header("Audio")]
        public AudioSource impactSource;
        public AudioClip impact;

        const float Gravity = 9.81f;

        public bool Dropped { get; private set; }

        /// <summary>Sends the pieces over the edge. Does nothing the second time.</summary>
        public void Drop()
        {
            if (Dropped || pieces == null || !isActiveAndEnabled) return;
            Dropped = true;
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i] != null) StartCoroutine(Fall(pieces[i], i));
        }

        IEnumerator Fall(Transform piece, int index)
        {
            if (index > 0) yield return new WaitForSeconds(index * stagger);

            Vector3 velocity = push + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0f, 0.3f), Random.Range(-0.3f, 0.1f));
            Vector3 spinAxis = Random.onUnitSphere;
            float spinSpeed = Random.Range(140f, 320f);

            while (piece.position.y > groundY)
            {
                float dt = Time.deltaTime;
                velocity.y = Mathf.Max(velocity.y - Gravity * dt, -terminalSpeed);
                piece.position += velocity * dt;
                piece.Rotate(spinAxis, spinSpeed * dt, Space.World);
                yield return null;
            }
            piece.gameObject.SetActive(false);

            if (index == 0 && impactSource != null && impact != null)
            {
                impactSource.pitch = Random.Range(0.7f, 0.9f);
                impactSource.PlayOneShot(impact, 0.6f);
            }
        }
    }
}
