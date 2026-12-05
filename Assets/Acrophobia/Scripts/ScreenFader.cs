// Outlastaphobia - Acrophobia level: fades the whole view to a colour.

using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>
    /// A quad in front of the player's eyes drawn with the "Overlay Color" shader (no depth test),
    /// so it covers everything in both eyes. Call AttachTo(head) once, then FadeTo / SetImmediate.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        [Tooltip("Material using the 'Outlastaphobia/Overlay Color' shader.")]
        public Material fadeMaterial;

        [Tooltip("Distance of the fade quad from the eyes, in metres.")]
        public float distance = 0.4f;

        public float Alpha { get; private set; }

        static readonly int ColorId = Shader.PropertyToID("_Color");

        Renderer quadRenderer;
        Material instance;
        Color color = Color.black;
        Coroutine routine;

        public void AttachTo(Transform head)
        {
            if (quadRenderer == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Screen Fade";
                Destroy(quad.GetComponent<Collider>());
                quadRenderer = quad.GetComponent<Renderer>();
                quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                instance = new Material(fadeMaterial);
                quadRenderer.sharedMaterial = instance;
            }

            Transform t = quadRenderer.transform;
            t.SetParent(head, false);
            t.localPosition = new Vector3(0f, 0f, distance);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * (distance * 16f); // wide enough for any headset field of view
            Apply();
        }

        public void SetImmediate(float alpha)
        {
            SetImmediate(alpha, color);
        }

        public void SetImmediate(float alpha, Color fadeColor)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            color = fadeColor;
            Alpha = Mathf.Clamp01(alpha);
            Apply();
        }

        /// <summary>Starts a fade and returns it, so callers can "yield return fader.FadeTo(...)".</summary>
        public Coroutine FadeTo(float alpha, float seconds)
        {
            return FadeTo(alpha, seconds, color);
        }

        public Coroutine FadeTo(float alpha, float seconds, Color fadeColor)
        {
            if (routine != null) StopCoroutine(routine);
            color = fadeColor;
            routine = StartCoroutine(FadeRoutine(Mathf.Clamp01(alpha), seconds));
            return routine;
        }

        IEnumerator FadeRoutine(float target, float seconds)
        {
            float start = Alpha;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                Alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / seconds));
                Apply();
                yield return null;
            }
            Alpha = target;
            Apply();
            routine = null;
        }

        void Apply()
        {
            if (quadRenderer == null) return;
            instance.SetColor(ColorId, new Color(color.r, color.g, color.b, Alpha));
            quadRenderer.enabled = Alpha > 0.002f;
        }

        void OnDestroy()
        {
            if (instance != null) Destroy(instance);
        }
    }
}
