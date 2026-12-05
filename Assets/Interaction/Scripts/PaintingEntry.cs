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

        const float InsideFront = 0.15f;
        const float InsideDepth = 0.3f;
        const float NearFront = 0.5f;
        const float InsideMargin = 0.15f;
        const float NearMargin = 0.3f;

        public static string LastLevel { get; private set; }

        public Painting[] paintings;
        public ResultScreen resultScreen;
        [Tooltip("A point inside the hall. The side of a painting facing it is the front.")]
        public Vector3 roomCentre = Vector3.zero;
        [Tooltip("Seconds a hand must stay inside the painting.")]
        public float holdSeconds = 1f;
        [Tooltip("Seconds a hand may drop out without restarting the hold.")]
        public float graceSeconds = 0.2f;
        public float fadeSeconds = 0.6f;
        [Tooltip("Metres in front of the painting where the player returns after a level.")]
        public float returnDistance = 1.75f;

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
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null)
            {
                Debug.LogError("[PaintingEntry] No OVRCameraRig in the scene.", this);
                enabled = false;
                return;
            }
            LeftHand = rig.leftHandAnchor;
            RightHand = rig.rightHandAnchor;
            fader = GetComponent<ScreenFader>();
            fader.AttachTo(rig.centerEyeAnchor);
            fader.SetImmediate(1f, Color.black);
            StartCoroutine(Arrive(rig));
        }

        IEnumerator Arrive(OVRCameraRig rig)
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

        void Update()
        {
            if (loading || resultScreen.IsOpen) return;
            foreach (Painting p in paintings)
            {
                Zone left = ZoneOf(p.canvas.transform, roomCentre, LeftHand.position);
                Zone right = ZoneOf(p.canvas.transform, roomCentre, RightHand.position);
                p.zone = left > right ? left : right;
                p.glow.SetActive(p.zone != Zone.Away);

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
