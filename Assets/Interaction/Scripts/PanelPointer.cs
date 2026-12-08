using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Outlastaphobia.Interaction
{
    public class PanelPointer : MonoBehaviour
    {
        public OVRInputModule input;
        public LineRenderer controllerRay;
        public LineRenderer leftControllerRay;
        public LineRenderer leftHandRay;
        public LineRenderer rightHandRay;
        [Tooltip("Metres in front of the player. Close enough to touch.")]
        public float distance = 0.6f;
        [Tooltip("Metres below eye height.")]
        public float drop = 0.15f;
        [Tooltip("The panel comes back in front once the player faces this far away from it, degrees.")]
        public float followAngle = 40f;
        [Tooltip("The panel travels with the player when the stick or walking in place moves the rig.")]
        public bool moveWithRig;
        [Tooltip("Metres a fingertip or controller tip must push through the button face.")]
        public float pressDepth = 0.015f;
        public float cooldownSeconds = 0.5f;
        [Tooltip("Tip of the controller, in controller anchor space.")]
        public Vector3 controllerTip = new Vector3(0f, 0f, 0.05f);

        OVRCameraRig rig;
        OVRHand left, right;
        Button[] buttons;
        readonly bool[] armed = new bool[2];
        bool useLeft, recentring;
        float yaw;
        Vector3 origin;

        static float lastPress = float.NegativeInfinity;

        public void Open(OVRCameraRig cameraRig)
        {
            rig = cameraRig;
            GetComponent<Canvas>().worldCamera = rig.centerEyeAnchor.GetComponent<Camera>();
            left = Prepare(rig.leftHandAnchor);
            right = Prepare(rig.rightHandAnchor);
            buttons = GetComponentsInChildren<Button>(true);
            armed[0] = armed[1] = false;
            recentring = false;
            yaw = HeadYaw();
            origin = rig.trackingSpace.position;
            Place();
            input.rayTransform = rig.rightControllerAnchor;
            input.gameObject.SetActive(true);
        }

        public void Close() => input.gameObject.SetActive(false);

        public void Recentre()
        {
            if (rig == null || !input.gameObject.activeSelf) return;
            yaw = HeadYaw();
            recentring = false;
            origin = rig.trackingSpace.position;
            Place();
        }

        OVRHand Prepare(Transform anchor)
        {
            var hand = anchor.GetComponentInChildren<OVRHand>();
            if (hand != null) hand.PointerPose.SetParent(rig.trackingSpace, false);
            return hand;
        }

        void LateUpdate()
        {
            if (!moveWithRig || rig == null) return;
            transform.position += rig.trackingSpace.position - origin;
            origin = rig.trackingSpace.position;
        }

        float HeadYaw() => HubPlayer.HeadYaw(rig.centerEyeAnchor, 78f);

        void Place()
        {
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(
                rig.centerEyeAnchor.position + facing * Vector3.forward * distance + Vector3.down * drop, facing);
        }

        void Follow()
        {
            float head = HeadYaw();
            Vector3 away = transform.position - rig.centerEyeAnchor.position;
            away.y = 0f;
            float off = Mathf.Abs(Mathf.DeltaAngle(yaw, head));
            if (off > followAngle || Mathf.Abs(away.magnitude - distance) > 0.4f) recentring = true;
            if (!recentring) return;
            yaw = Mathf.MoveTowardsAngle(yaw, head, 120f * Time.deltaTime);
            Place();
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, head)) < 3f) recentring = false;
        }

        void Touch(int side, Vector3 tip)
        {
            bool near = false;
            foreach (Button button in buttons)
            {
                var rect = (RectTransform)button.transform;
                Vector3 local = rect.InverseTransformPoint(tip);
                float depth = local.z * rect.lossyScale.z;
                Rect area = rect.rect;
                bool over = local.x > area.xMin && local.x < area.xMax && local.y > area.yMin && local.y < area.yMax;
                if (!over || depth < -0.15f || depth > 0.12f) continue;
                near = true;
                if (depth < 0f) armed[side] = true;
                else if (armed[side] && depth >= pressDepth)
                {
                    armed[side] = false;
                    if (!button.IsInteractable() || Time.unscaledTime - lastPress < cooldownSeconds) continue;
                    lastPress = Time.unscaledTime;
                    button.onClick.Invoke();
                    return;
                }
            }
            if (!near) armed[side] = false;
        }

        Vector3 Tip(OVRHand hand, Transform controller)
        {
            if (hand != null && hand.IsTracked)
            {
                var skeleton = hand.GetComponent<OVRSkeleton>();
                if (skeleton != null && skeleton.IsInitialized)
                {
                    bool xr = skeleton.GetSkeletonType().ToString().StartsWith("XR");
                    OVRSkeleton.BoneId id = xr ? OVRSkeleton.BoneId.XRHand_IndexTip : OVRSkeleton.BoneId.Hand_IndexTip;
                    foreach (OVRBone bone in skeleton.Bones)
                        if (bone.Id == id) return bone.Transform.position;
                }
            }
            return controller.TransformPoint(controllerTip);
        }

        bool NearButton(Vector3 tip)
        {
            foreach (Button button in buttons)
                if (Vector3.Distance(tip, button.transform.position) < 0.25f) return true;
            return false;
        }

        void Update()
        {
            if (rig == null || !input.gameObject.activeSelf) return;
            Vector3 leftTip = Tip(left, rig.leftControllerAnchor);
            Vector3 rightTip = Tip(right, rig.rightControllerAnchor);
            if (!NearButton(leftTip) && !NearButton(rightTip)) Follow();
            Touch(0, leftTip);
            if (!isActiveAndEnabled || !input.gameObject.activeSelf) return;
            Touch(1, rightTip);
            if (!isActiveAndEnabled || !input.gameObject.activeSelf) return;
            leftControllerRay.enabled = !DrawHand(leftHandRay, left);
            if (leftControllerRay.enabled) Draw(leftControllerRay, rig.leftControllerAnchor);
            controllerRay.enabled = !DrawHand(rightHandRay, right);
            if (controllerRay.enabled) Draw(controllerRay, rig.rightControllerAnchor);

            if (OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger) > 0.1f) useLeft = true;
            else if (OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger) > 0.1f) useLeft = false;
            input.rayTransform = useLeft ? rig.leftControllerAnchor : rig.rightControllerAnchor;
        }

        bool DrawHand(LineRenderer line, OVRHand hand)
        {
            bool tracked = hand != null && hand.IsTracked;
            line.enabled = tracked && hand.IsPointerPoseValid;
            if (line.enabled) Draw(line, hand.PointerPose);
            return tracked;
        }

        void Draw(LineRenderer line, Transform from)
        {
            var ray = new Ray(from.position, from.forward);
            float length = new Plane(transform.forward, transform.position).Raycast(ray, out float d) ? Mathf.Min(d, 3f) : 3f;
            line.SetPosition(0, ray.origin);
            line.SetPosition(1, ray.GetPoint(length));
        }
    }
}
