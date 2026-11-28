// Outlastaphobia - Acrophobia level: an area the player can stand on.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// A flat rectangle (local X and Z) that counts as solid ground. The level checks the player's
    /// head against these every frame: if the head is over none of them, the player has stepped off.
    /// Make zones a little wider than the surface they cover, because a head sways while walking.
    /// </summary>
    public class WalkZone : MonoBehaviour
    {
        [Tooltip("Half the size of the area along local X and local Z, in metres.")]
        public Vector2 halfSize = new Vector2(0.5f, 0.5f);

        public Color gizmoColor = new Color(0.2f, 1f, 0.5f, 0.9f);

        /// <summary>True if the point is above (or below) this rectangle. Height is ignored.</summary>
        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            return Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.z) <= halfSize.y;
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(halfSize.x * 2f, 0.02f, halfSize.y * 2f));
        }
    }
}
