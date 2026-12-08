using System;
using System.Collections;
using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Interaction
{
    [RequireComponent(typeof(ScreenFader))]
    public class PaintingEntry : MonoBehaviour
    {
        [Serializable]
        public class Painting
        {
            public Renderer canvas;
            public string sceneName;
            public GameObject glow;
            [NonSerialized] public float held;
            [NonSerialized] public float lost;
            [NonSerialized] public Zone zone;
        }

        public enum Zone { Away, Near, Inside }

        const float InsideFront = 0.3f;
        const float InsideDepth = 0.3f;
        const float NearFront = 0.6f;
        const float InsideMargin = 0.15f;
        const float NearMargin = 0.3f;

        public static string LastLevel { get; private set; }

        public Painting[] paintings;
        public ResultScreen resultScreen;
        [Tooltip("A point inside the hall. The side of a painting facing it is the front.")]
        public Vector3 roomCentre = Vector3.zero;
        [Tooltip("Seconds a hand must stay inside the painting.")]
        public float holdSeconds = 0.5f;
        [Tooltip("Seconds a hand may drop out without restarting the hold.")]
        public float graceSeconds = 0.2f;
        public float fadeSeconds = 0.6f;
        [Tooltip("Metres in front of the painting where the player returns after a level.")]
        public float returnDistance = 1.75f;

        [Header("Controller rays")]
        public LineRenderer leftRay;
        public LineRenderer rightRay;
        [Tooltip("Ray length when it points at no painting, metres.")]
        public float rayLength = 3f;

        public Func<OVRInput.Controller, bool> Connected = side => OVRInput.IsControllerConnected(side);
        public Func<OVRInput.Controller, bool> TriggerDown = side =>
        {
            OVRInput.RawButton trigger = side == OVRInput.Controller.LTouch ? OVRInput.RawButton.LIndexTrigger : OVRInput.RawButton.RIndexTrigger;
            return OVRInput.GetDown(trigger, side) || OVRInput.GetDown(trigger, OVRInput.Controller.Touch);
        };

        OVRCameraRig rig;
        OVRHand leftTracked, rightTracked;

        ScreenFader fader;
        bool loading;

        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }

        public static Vector3 FrontOf(Transform canvas, Vector3 room)
        {
            Vector3 normal = canvas.forward;
            return Vector3.Dot(normal, room - canvas.position) < 0f ? -normal : normal;
        }

        static Vector3 Offsets(Transform canvas, Vector3 room, Vector3 point)
        {
            Vector3 local = canvas.InverseTransformPoint(point);
            Vector3 scale = canvas.lossyScale;
            return new Vector3(Mathf.Abs(local.x * scale.x) - Mathf.Abs(scale.x) * 0.5f,
                Mathf.Abs(local.y * scale.y) - Mathf.Abs(scale.y) * 0.5f,
                Vector3.Dot(point - canvas.position, FrontOf(canvas, room)));
        }

        public static Zone ZoneOf(Transform canvas, Vector3 room, Vector3 hand)
        {
            Vector3 o = Offsets(canvas, room, hand);
            float side = Mathf.Max(o.x, o.y);
            if (o.z < -InsideDepth || o.z > NearFront || side > NearMargin) return Zone.Away;
            return o.z <= InsideFront && side <= InsideMargin ? Zone.Inside : Zone.Near;
        }

        public static float DistanceTo(Transform canvas, Vector3 room, Vector3 point)
        {
            Vector3 o = Offsets(canvas, room, point);
            return new Vector3(Mathf.Max(o.x, 0f), Mathf.Max(o.y, 0f), o.z).magnitude;
        }

        public void EnterLevel(string sceneName)
        {
            if (!loading) StartCoroutine(Enter(sceneName));
        }

        void Start()
        {
            rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null)
            {
                Debug.LogError("[PaintingEntry] No OVRCameraRig in the scene.", this);
                enabled = false;
                return;
            }
            LeftHand = rig.leftHandAnchor;
            RightHand = rig.rightHandAnchor;
            leftTracked = LeftHand.GetComponentInChildren<OVRHand>(true);
            rightTracked = RightHand.GetComponentInChildren<OVRHand>(true);
            fader = GetComponent<ScreenFader>();
            fader.AttachTo(rig.centerEyeAnchor);
            fader.SetImmediate(1f, Color.black);
            StartCoroutine(Arrive());
        }

        IEnumerator Arrive()
        {
            loading = true;
            Transform head = rig.centerEyeAnchor;
            Painting last = Array.Find(paintings, p => p.sceneName == LastLevel);
            bool showResult = LevelResults.Pending != LevelResults.Outcome.None;
            if (last != null || showResult)
            {
                for (float t = 0f; t < 1f && head.localPosition == Vector3.zero; t += Time.deltaTime) yield return null;
                yield return null;
            }
            if (last != null) PlaceInFront(last.canvas.transform, head);
            if (showResult) resultScreen.Show(rig);
            fader.FadeTo(0f, fadeSeconds);
            loading = false;
        }

        void PlaceInFront(Transform canvas, Transform head)
        {
            PlayerRigRef player = PlayerRigRef.Find(head, transform);
            Vector3 front = FrontOf(canvas, roomCentre);
            var target = new GameObject("ReturnPoint").transform;
            Vector3 position = canvas.position + front * returnDistance;
            position.y = player.root.position.y;
            target.SetPositionAndRotation(position, Quaternion.LookRotation(-front));
            player.Align(head.position, head.forward, target);
            Destroy(target.gameObject);
        }

        public static bool RayHits(Transform canvas, Vector3 room, Ray ray, out float distance)
        {
            if (!new Plane(FrontOf(canvas, room), canvas.position).Raycast(ray, out distance)) return false;
            Vector3 local = canvas.InverseTransformPoint(ray.GetPoint(distance));
            return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f;
        }

        Painting Aim(OVRInput.Controller side, Transform controller, OVRHand hand, LineRenderer line)
        {
            line.enabled = !resultScreen.IsOpen && Connected(side) && (hand == null || !hand.IsTracked);
            Painting hit = null;
            if (line.enabled)
            {
                var ray = new Ray(controller.position, controller.forward);
                float length = rayLength;
                if (!loading)
                    foreach (Painting p in paintings)
                        if (RayHits(p.canvas.transform, roomCentre, ray, out float d))
                        {
                            hit = p;
                            length = d;
                        }
                line.SetPosition(0, ray.origin);
                line.SetPosition(1, ray.GetPoint(length));
            }
            return hit;
        }

        void Update()
        {
            Painting left = Aim(OVRInput.Controller.LTouch, rig.leftControllerAnchor, leftTracked, leftRay);
            Painting right = Aim(OVRInput.Controller.RTouch, rig.rightControllerAnchor, rightTracked, rightRay);
            if (loading || resultScreen.IsOpen) return;
            if (left != null && TriggerDown(OVRInput.Controller.LTouch)) { EnterLevel(left.sceneName); return; }
            if (right != null && TriggerDown(OVRInput.Controller.RTouch)) { EnterLevel(right.sceneName); return; }
            foreach (Painting p in paintings)
            {
                Zone a = ZoneOf(p.canvas.transform, roomCentre, LeftHand.position);
                Zone b = ZoneOf(p.canvas.transform, roomCentre, RightHand.position);
                p.zone = a > b ? a : b;
                p.glow.SetActive(p.zone != Zone.Away || p == left || p == right);

                if (p.zone == Zone.Inside)
                {
                    p.held += Time.deltaTime;
                    p.lost = 0f;
                }
                else
                {
                    p.lost += Time.deltaTime;
                    if (p.lost > graceSeconds) p.held = 0f;
                }

                if (p.held >= holdSeconds)
                {
                    EnterLevel(p.sceneName);
                    return;
                }
            }
        }

        IEnumerator Enter(string sceneName)
        {
            loading = true;
            LastLevel = sceneName;
            yield return fader.FadeTo(1f, fadeSeconds, Color.black);
            SceneManager.LoadScene(sceneName);
        }
    }
}
