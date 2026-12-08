// Outlastaphobia - Acrophobia level: what a gust is allowed to do to the player.

using UnityEngine;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// On the plank, a gust leans on the player: the play space slides a few centimetres downwind and comes
    /// back as the gust dies away. Two rules keep that fair:
    ///   1. The wind takes the player's head as far as the plank's edge and no further. If the player is
    ///      already past the edge, the wind does nothing.
    ///   2. While a gust is blowing, nothing else that moves the play space (thumbstick, walking in place)
    ///      can carry the head past the edge either. People look round when a gust hits, and both of those
    ///      walk where the head is pointing.
    /// So the only way to fall is to step or lean off with your own body.
    /// Runs late, after the other things that move the rig.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class GustPush : MonoBehaviour
    {
        public AcrophobiaLevel level;
        public HeightAmbience ambience;

        [Tooltip("How far a full gust slides the player sideways, metres. 0 turns the push off (the guard stays).")]
        public float pushMetres = 0.08f;
        [Tooltip("Fastest the push builds up or relaxes, metres per second.")]
        public float pushSpeed = 0.22f;
        [Tooltip("Half the plank's width: the furthest from the centre line the wind may take the head, metres.")]
        public float edgeHalfWidth = 0.15f;
        [Tooltip("+1 pushes towards the plank's right-hand side (seen walking out), -1 to the left.")]
        public float windSide = 1f;
        [Tooltip("A gust weaker than this does not switch the guard on, 0..1.")]
        public float guardThreshold = 0.05f;

        /// <summary>Sideways offset the wind is applying right now, metres (signed).</summary>
        public float Applied { get; private set; }

        Vector3 lastRoot;
        bool haveLast;

        /// <summary>Takes the wind's offset out again at once. The level calls this before it moves the rig itself.</summary>
        public void Release()
        {
            PlayerRigRef rig = level != null ? level.Rig : null;
            if (rig != null && Applied != 0f) rig.root.position -= Right() * Applied;
            Applied = 0f;
            haveLast = false;
        }

        Vector3 Right()
        {
            Vector3 along = level.plankEnd.position - level.plankStart.position;
            along.y = 0f;
            return Vector3.Cross(Vector3.up, along.normalized);
        }

        void LateUpdate()
        {
            PlayerRigRef rig = level != null ? level.Rig : null;
            if (rig == null || ambience == null) return;
            if (level.State != LevelState.Walking)
            {
                // Falling, winning and quitting release the push themselves; this covers everything else.
                if (Applied != 0f) Release();
                haveLast = false;
                return;
            }

            Vector3 a = level.plankStart.position;
            Vector3 span = level.plankEnd.position - a;
            Vector3 right = Right();
            Vector3 head = rig.head.position;
            float along01 = Vector3.Dot(head - a, span) / span.sqrMagnitude;
            bool onPlank = along01 > 0f && along01 < 1f;
            float lateral = Vector3.Dot(head - a, right);
            float gust = Mathf.Clamp01(ambience.Gust);

            // Rule 2: during a gust, undo any sideways movement of the play space that took the head past the edge.
            if (haveLast && onPlank && gust > guardThreshold)
            {
                float moved = Vector3.Dot(rig.root.position - lastRoot, right);
                float over = Mathf.Abs(lateral) - edgeHalfWidth;
                if (over > 0f && moved != 0f && Mathf.Sign(moved) == Mathf.Sign(lateral))
                {
                    float undo = Mathf.Min(over, Mathf.Abs(moved)) * Mathf.Sign(moved);
                    rig.root.position -= right * undo;
                    lateral -= undo;
                }
            }

            // Rule 1: the push itself, never past the downwind edge.
            float side = windSide >= 0f ? 1f : -1f;
            float want = onPlank ? pushMetres * gust : 0f;
            float room = Mathf.Max(0f, edgeHalfWidth - side * (lateral - Applied)); // space left before the edge, wind aside
            want = Mathf.Min(want, room);
            float size = Mathf.MoveTowards(Mathf.Abs(Applied), want, pushSpeed * Time.deltaTime);
            size = Mathf.Min(size, room);                                            // give way at once if the player leans out
            float next = side * size;
            rig.root.position += right * (next - Applied);
            Applied = next;

            lastRoot = rig.root.position;
            haveLast = true;
        }
    }
}
