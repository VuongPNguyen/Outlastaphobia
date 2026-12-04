// Outlastaphobia - Megalophobia level: renders still images of the level from fixed viewpoints,
// for the README and for checking the layout without a headset.
// Menu: Tools > Outlastaphobia > Megalophobia > Capture Preview Images
// Command line: -executeMethod Outlastaphobia.Megalophobia.EditorTools.MegalophobiaPreviewCapture.CaptureFromCommandLine -captureDir <folder>

using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    public static class MegalophobiaPreviewCapture
    {
        const string ScenePath = "Assets/Scenes/Megalophobia.unity";
        const string DefaultDir = "Assets/Megalophobia/Docs~";
        const int Width = 1280, Height = 720;

        [MenuItem("Tools/Outlastaphobia/Megalophobia/Capture Preview Images")]
        public static void CaptureMenu()
        {
            Capture(DefaultDir);
        }

        public static void CaptureFromCommandLine()
        {
            string dir = DefaultDir;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-captureDir") dir = args[i + 1];
            Capture(dir);
        }

        static void Capture(string dir)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Megalophobia] Exit Play mode before capturing preview images.");
                return;
            }
            // The scene is posed for the shots and then reloaded from disk, so save any edits first.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(dir);

            var sentinel = UnityEngine.Object.FindAnyObjectByType<Sentinel>();
            var player = GameObject.Find("Megalophobia_Player");
            if (player != null) player.SetActive(false); // its cameras would otherwise also render

            Vector3 eye = new Vector3(0f, 1.68f, 0f);
            Shot(dir, "street-view", eye, Quaternion.Euler(-4f, 0f, 0f), 80f);
            // The text as the player sees it: a subtitle, then the big text in the middle at the end.
            var level = UnityEngine.Object.FindAnyObjectByType<MegalophobiaLevel>();
            if (level != null && level.subtitle != null && level.message != null)
            {
                PoseCaption(level.subtitle, eye, "Pigeons peck around the plaza.\nStartle one, and the giant will hear it.");
                Shot(dir, "subtitle", eye, Quaternion.Euler(-4f, 0f, 0f), 90f);
                level.subtitle.label.gameObject.SetActive(false);
                PoseCaption(level.message, eye, "<size=130%><b>TIME'S UP</b></size>\n<b>YOU OUTLASTED IT</b>\n<size=60%>You stood your ground for 2:00.\nIt noticed you 1 time.</size>");
                Shot(dir, "result-text", eye, Quaternion.Euler(-4f, 0f, 0f), 90f);
                level.message.label.gameObject.SetActive(false);
            }
            if (sentinel != null)
            {
                // The scene is reloaded from disk afterwards, so posing the Sentinel here changes nothing.
                sentinel.ResetToPatrol();
                Vector3 head = sentinel.HeadPosition;
                Shot(dir, "sentinel-far", eye, Quaternion.LookRotation(head - eye), 60f);

                // Seen from a rooftop nearby: the head riding over the roofs, the hands resting on them.
                float size = sentinel.CurrentHeight;
                Vector3 toPlayer = Flat(eye - head).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toPlayer);
                Vector3 vantage = head + toPlayer * (size * 1.5f) + side * (size * 0.6f);
                Shot(dir, "sentinel-rooftops", vantage, Quaternion.LookRotation(head + Vector3.down * (size * 0.25f) - vantage), 65f);

                // Staring at the player, head tilted, lips parted: seen from the player (zoomed in), then up close.
                sentinel.PoseStaring(eye, 20f, 7f);
                Shot(dir, "sentinel-stare", eye, Quaternion.LookRotation(sentinel.HeadPosition - eye), 22f);
                if (sentinel.rightHand != null)
                {
                    Transform hand = sentinel.rightHand.transform;
                    Vector3 handView = hand.position + (Vector3.up * 0.7f + Flat(eye - hand.position).normalized) * (size * 0.35f);
                    Shot(dir, "hand-on-roof", handView, Quaternion.LookRotation(hand.position - handView), 55f);
                }

                // It has arrived, then three moments of the grab, all from the player's eyes.
                sentinel.PoseArrived(eye);
                Shot(dir, "sentinel-arrived", eye, Quaternion.LookRotation(sentinel.HeadPosition - eye), 90f);
                // Its face up close (the hands are spread wide here, out of the way).
                float big = sentinel.CurrentHeight;
                Vector3 face = sentinel.HeadPosition;
                Vector3 front = sentinel.head.forward;
                Vector3 close = face + front * (big * 0.9f);
                Shot(dir, "face-close", close, Quaternion.LookRotation(face - close), 50f);
                sentinel.PoseGrab(eye, 0.45f);
                Shot(dir, "grab-face", eye, Quaternion.LookRotation(sentinel.HeadPosition - eye), 100f);
                sentinel.PoseGrab(eye, 0.62f);
                Shot(dir, "grab-hand-above", eye, Quaternion.Euler(-35f, 0f, 0f) * Quaternion.LookRotation(Flat(sentinel.HeadPosition - eye)), 100f);
                sentinel.PoseGrab(eye, 0.84f);
                Shot(dir, "grab-closing", eye, Quaternion.LookRotation(Flat(sentinel.HeadPosition - eye)), 100f);
            }
            Shot(dir, "bus-stop", eye, Quaternion.Euler(18f, 25f, 0f), 80f);

            if (player != null) player.SetActive(true);
            // Throw away the posing: reload the saved scene.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[Megalophobia] Preview images written to " + dir);
        }

        static void PoseCaption(HeadCaption caption, Vector3 eye, string text)
        {
            caption.transform.SetPositionAndRotation(eye + Vector3.forward * caption.distance + Vector3.up * caption.verticalOffset, Quaternion.identity);
            caption.label.text = text;
            caption.label.alpha = 1f;
            caption.label.gameObject.SetActive(true);
            caption.label.ForceMeshUpdate();
        }

        static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        static void Shot(string dir, string name, Vector3 position, Quaternion rotation, float fov)
        {
            var go = new GameObject("Preview Camera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(position, rotation);
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 3000f;
                cam.clearFlags = CameraClearFlags.Skybox;

                var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
