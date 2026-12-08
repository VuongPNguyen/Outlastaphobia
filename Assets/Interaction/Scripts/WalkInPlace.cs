using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using UnityEngine;

namespace Outlastaphobia.Interaction
{
    public class WalkInPlace : MonoBehaviour
    {
        [Tooltip("Head drop that starts a step, metres.")]
        public float dipDepth = 0.015f;
        [Tooltip("Head rise from the lowest point that completes a step, metres.")]
        public float riseHeight = 0.012f;
        [Tooltip("A bigger drop than this is a crouch, not a step, metres.")]
        public float maxDipDepth = 0.12f;
        [Tooltip("Longest time from the top of the bob to the completed step, seconds.")]
        public float maxStepSeconds = 0.6f;
        [Tooltip("If the head moved further than this sideways during the bob, the player is really walking, metres.")]
        public float maxRealMove = 0.12f;
        [Tooltip("Distance gained per step, metres.")]
        public float stepDistance = 0.4f;
        [Tooltip("Time to glide one step, seconds.")]
        public float glideSeconds = 0.3f;

        public int Steps { get; private set; }

        AcrophobiaLevel level;
        MegalophobiaLevel city;
        LevelIntro intro;
        PlayerRigRef rig;
        Vector3 peak;
        float peakTime, trough, remaining, speed, droppedUntil;
        bool dipping;

        bool PanelOpen => intro != null && intro.Blocking;

        bool OnFoot => level.State == LevelState.Fallen || (level.State == LevelState.Walking && !PanelOpen);

        bool Allowed => level != null
            ? OnFoot
            : city.enabled && city.locomotion != null && city.locomotion.AllowMove;

        void Start()
        {
            level = FindAnyObjectByType<AcrophobiaLevel>();
            city = FindAnyObjectByType<MegalophobiaLevel>();
            intro = FindAnyObjectByType<LevelIntro>();
            Transform head = level != null ? level.headOverride : city != null ? city.headOverride : null;
            Transform root = level != null ? level.rigRootOverride : city != null ? city.rigRootOverride : null;
            rig = PlayerRigRef.Find(head, root);
            if ((level == null && city == null) || rig == null)
            {
                Debug.LogError("[WalkInPlace] Needs a level and a player rig.", this);
                enabled = false;
                return;
            }
            var stick = GetComponent<HubPlayer>();
            if (stick != null)
            {
                stick.CanWalk = () => OnFoot;
                stick.CanTurn = () => Time.time >= droppedUntil;
                level.onFell.AddListener(() => droppedUntil = Time.time + level.fallDropSeconds + 0.1f);
            }
        }

        void LateUpdate()
        {
            Vector3 head = rig.root.InverseTransformPoint(rig.head.position);
            if (!Allowed)
            {
                remaining = 0f;
                Restart(head);
                return;
            }

            Detect(head);

            float pace = level != null ? speed : Mathf.Min(speed, city.locomotion.maxSpeed);
            float move = Mathf.Min(remaining, pace * Time.deltaTime);
            if (move <= 0f) return;
            remaining -= move;
            rig.root.position += Vector3.ProjectOnPlane(rig.head.forward, Vector3.up).normalized * move;
        }

        void Detect(Vector3 head)
        {
            bool late = Time.time - peakTime > maxStepSeconds;
            if (!dipping)
            {
                if (head.y >= peak.y || late) Restart(head);
                else if (peak.y - head.y >= dipDepth)
                {
                    dipping = true;
                    trough = head.y;
                }
                return;
            }

            trough = Mathf.Min(trough, head.y);
            if (late || peak.y - trough > maxDipDepth) Restart(head);
            else if (head.y - trough >= riseHeight)
            {
                if (Vector2.Distance(new Vector2(head.x, head.z), new Vector2(peak.x, peak.z)) <= maxRealMove)
                {
                    Steps++;
                    remaining += stepDistance;
                    speed = remaining / glideSeconds;
                }
                Restart(head);
            }
        }

        void Restart(Vector3 head)
        {
            peak = head;
            peakTime = Time.time;
            dipping = false;
        }
    }
}
