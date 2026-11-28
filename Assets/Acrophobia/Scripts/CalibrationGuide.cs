// Outlastaphobia - Acrophobia level: the glowing path shown before the level starts.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// With real walking the level has to fit inside the player's real room. Before the ride starts,
    /// this path (as long as the walk the level needs) follows the player, starting at their feet and
    /// pointing where they look. They turn until it fits inside their play space, then the level is
    /// lined up with it. After a fall it is shown again, fixed in place, to lead them back to the start.
    /// </summary>
    public class CalibrationGuide : MonoBehaviour
    {
        [Tooltip("How quickly the path catches up with the player while they look for a good spot.")]
        public float followSpeed = 7f;

        public void Show(bool visible)
        {
            gameObject.SetActive(visible);
        }

        /// <summary>Glides towards the player's feet, pointing the way their head faces.</summary>
        public void Follow(Transform head, float floorHeight, bool snap)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            Quaternion targetRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            Vector3 targetPosition = new Vector3(head.position.x, floorHeight, head.position.z);

            float blend = snap ? 1f : 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, targetPosition, blend),
                Quaternion.Slerp(transform.rotation, targetRotation, blend));
        }

        /// <summary>Puts the path exactly on a point of the level (the start point).</summary>
        public void SnapTo(Transform target)
        {
            transform.SetPositionAndRotation(target.position, Quaternion.LookRotation(
                Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized, Vector3.up));
        }
    }
}
