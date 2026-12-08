using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using UnityEngine;

namespace Outlastaphobia.Interaction
{
    [DefaultExecutionOrder(-10)]
    public class RigComfort : MonoBehaviour
    {
        [Tooltip("Its forward is the front the player faces after a recenter.")]
        public Transform facing;

        [Header("Lost floor")]
        [Tooltip("A head lower than this above the floor means the floor may be lost, metres.")]
        public float lowHeight = 0.6f;
        public float lowSeconds = 1f;
        [Tooltip("Seconds after start or a tracking change during which a low head counts.")]
        public float watchSeconds = 5f;
        public float standardEyeHeight = 1.6f;
        [Tooltip("The correction is removed once the tracked head is higher than this, metres.")]
        public float floorBackHeight = 1.2f;

        public float Offset { get; private set; }

        OVRCameraRig rig;
        Transform root, head;
        OVRDisplay display;
        AcrophobiaLevel level;
        MegalophobiaLevel city;
        Vector3 last, before;
        float watchUntil, lowSince = -1f, droppedUntil, originAt = float.NegativeInfinity;
        int recenterFrame = -1;

        void Start()
        {
            rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null)
            {
                Debug.LogError("[RigComfort] No OVRCameraRig in the scene.", this);
                enabled = false;
                return;
            }
            root = rig.transform.root;
            head = rig.centerEyeAnchor;
            last = before = head.position;
            level = FindAnyObjectByType<AcrophobiaLevel>();
            city = FindAnyObjectByType<MegalophobiaLevel>();
            if (level != null) level.onFell.AddListener(() => droppedUntil = Time.time + level.fallDropSeconds + 0.1f);
            OVRManager.TrackingAcquired += Regained;
            OVRManager.TrackingOriginChangePending += OriginChanging;
            display = OVRManager.display;
            if (display != null) display.RecenteredPose += Recentered;
            Regained();
        }

        void OnDestroy()
        {
            OVRManager.TrackingAcquired -= Regained;
            OVRManager.TrackingOriginChangePending -= OriginChanging;
            if (display != null) display.RecenteredPose -= Recentered;
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && rig != null) Regained();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused && rig != null) Regained();
        }

        void OriginChanging(OVRManager.TrackingOrigin origin, OVRPose? pose) => Regained();

        public void Regained()
        {
            watchUntil = Time.time + watchSeconds;
            if (OVRManager.instance != null && Time.unscaledTime - originAt > 1f)
            {
                originAt = Time.unscaledTime;
                OVRManager.instance.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            }
            Settle();
        }

        public void Recentered()
        {
            if (recenterFrame < 0) recenterFrame = Time.frameCount + 2;
            Regained();
        }

        void Settle()
        {
            if (level != null) level.ForgiveStep();
            if (city != null) city.Resettle(1f);
        }

        void Update()
        {
            if (recenterFrame >= 0)
            {
                Settle();
                if (Time.frameCount >= recenterFrame && Time.time >= droppedUntil) Face();
            }
            WatchFloor();
        }

        void LateUpdate()
        {
            if (recenterFrame >= 0) return;
            before = last;
            last = head.position;
        }

        void Face()
        {
            recenterFrame = -1;
            if (facing != null)
                root.RotateAround(head.position, Vector3.up,
                    Mathf.DeltaAngle(HubPlayer.HeadYaw(head, 78f), facing.eulerAngles.y));
            Vector3 back = before - head.position;
            back.y = 0f;
            root.position += back;
            last = before = head.position;
            Settle();
            ReplacePanels();
        }

        void WatchFloor()
        {
            if (head.localPosition == Vector3.zero)
            {
                lowSince = -1f;
                return;
            }
            float tracked = head.position.y - root.position.y - Offset;
            if (Offset != 0f)
            {
                if (tracked > floorBackHeight) Lift(-Offset);
                return;
            }
            if (tracked >= lowHeight)
            {
                lowSince = -1f;
                return;
            }
            if (lowSince < 0f)
            {
                if (Time.time > watchUntil) return;
                lowSince = Time.time;
            }
            if (Time.time - lowSince >= lowSeconds) Lift(standardEyeHeight - tracked);
        }

        void Lift(float metres)
        {
            rig.trackingSpace.position += Vector3.up * metres;
            Offset += metres;
            lowSince = -1f;
            Settle();
            if (city != null) city.Remeasure();
            ReplacePanels();
        }

        static void ReplacePanels()
        {
            foreach (PanelPointer panel in FindObjectsByType<PanelPointer>()) panel.Recentre();
        }
    }
}
