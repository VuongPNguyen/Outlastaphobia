// Outlastaphobia - Acrophobia level: finds the player's head and rig root, whatever rig the scene uses.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// The level only needs two transforms from the player: the head (to know where they are) and the
    /// rig root (to line the play space up with the level). This looks them up so the level keeps
    /// working when the test rig in this scene is replaced by the team's shared player prefab.
    /// </summary>
    public class PlayerRigRef
    {
        public Transform head;
        public Transform root;

        public static PlayerRigRef Find(Transform headOverride, Transform rootOverride)
        {
            Transform head = headOverride;
            Transform root = rootOverride;

            if (head == null)
            {
                var ovrRig = Object.FindAnyObjectByType<OVRCameraRig>();
                if (ovrRig != null)
                {
                    head = ovrRig.centerEyeAnchor;
                    if (root == null) root = ovrRig.transform.root;
                }
            }

            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (head == null) return null;
            if (root == null) root = head.root;

            return new PlayerRigRef { head = head, root = root };
        }

        /// <summary>
        /// Turns and moves the rig root so that the pose (position, forward) the player currently has in the
        /// world ends up exactly on 'target'. The player does not move physically; the level lands under them.
        /// </summary>
        public void Align(Vector3 fromPosition, Vector3 fromForward, Transform target)
        {
            fromForward = Vector3.ProjectOnPlane(fromForward, Vector3.up);
            Vector3 targetForward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (fromForward.sqrMagnitude > 0.0001f && targetForward.sqrMagnitude > 0.0001f)
            {
                float yaw = Vector3.SignedAngle(fromForward, targetForward, Vector3.up);
                root.RotateAround(fromPosition, Vector3.up, yaw);
            }

            Vector3 position = root.position;
            position.x += target.position.x - fromPosition.x;
            position.z += target.position.z - fromPosition.z;
            position.y = target.position.y; // the rig's floor sits on the level's walking surface
            root.position = position;
        }
    }
}
