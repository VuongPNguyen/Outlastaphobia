// Outlastaphobia - Megalophobia level: an invisible wall round the part of the plaza the player may use.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Keeps the player's head inside a rectangle of the plaza (world x and z), whatever moves it: walking
    /// with the stick, the keyboard preview, or walking in the room. When the head reaches the edge the
    /// play space is shifted back, so it feels like walking into a wall nobody can see.
    /// Runs after everything else each frame (the rig has already moved the head).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PlayAreaWall : MonoBehaviour
    {
        [Tooltip("Corner of the area with the smallest x and z.")]
        public Vector2 min = new Vector2(-10f, -8f);
        [Tooltip("Corner of the area with the largest x and z.")]
        public Vector2 max = new Vector2(10f, 14f);

        /// <summary>True on frames when the wall had to push the player back (for tests and effects).</summary>
        public bool Pushing { get; private set; }

        Transform head, rigRoot;

        public void Bind(Transform playerHead, Transform playerRigRoot)
        {
            head = playerHead;
            rigRoot = playerRigRoot;
        }

        void LateUpdate()
        {
            Pushing = false;
            if (head == null || rigRoot == null) return;
            Vector3 p = head.position;
            float x = Mathf.Clamp(p.x, min.x, max.x);
            float z = Mathf.Clamp(p.z, min.y, max.y);
            if (Mathf.Approximately(x, p.x) && Mathf.Approximately(z, p.z)) return;
            rigRoot.position += new Vector3(x - p.x, 0f, z - p.z);
            Pushing = true;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Vector3 c = new Vector3((min.x + max.x) / 2f, 1f, (min.y + max.y) / 2f);
            Gizmos.DrawWireCube(c, new Vector3(max.x - min.x, 2f, max.y - min.y));
        }
    }
}
