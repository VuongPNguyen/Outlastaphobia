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
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            Directory.CreateDirectory(dir);

            var sentinel = UnityEngine.Object.FindAnyObjectByType<Sentinel>();
            var player = GameObject.Find("Megalophobia_Player");
            if (player != null) player.SetActive(false); // its cameras would otherwise also render

            Vector3 eye = new Vector3(0f, 1.68f, 0f);
            Shot(dir, "street-view", eye, Quaternion.Euler(-4f, 0f, 0f), 80f);
            if (sentinel != null)
            {
                Vector3 head = sentinel.head != null ? sentinel.head.position : sentinel.transform.position;
                Shot(dir, "sentinel-far", eye, Quaternion.LookRotation(head - eye), 55f);
                Vector3 near = sentinel.transform.position + sentinel.transform.forward * 9f + Vector3.up * 3f;
                Shot(dir, "sentinel-close", near, Quaternion.LookRotation(head - near), 70f);

                // The moment it arrives: final size, at its stopping distance, seen from the player's eyes.
                Vector3 savedPosition = sentinel.transform.position;
                Quaternion savedRotation = sentinel.transform.rotation;
                Vector3 savedScale = sentinel.transform.localScale;
                float finalScale = 1.75f * sentinel.finalHeightMultiplier / sentinel.baseHeight;
                Vector3 toward = new Vector3(savedPosition.x, 0f, savedPosition.z).normalized;
                sentinel.transform.position = toward * (sentinel.stopDistance * finalScale);
                sentinel.transform.rotation = Quaternion.LookRotation(-toward, Vector3.up);
                sentinel.transform.localScale = Vector3.one * finalScale;
                Vector3 headNow = sentinel.head != null ? sentinel.head.position : sentinel.transform.position;
                Shot(dir, "sentinel-arrived", eye, Quaternion.LookRotation(headNow - eye), 90f);
                sentinel.transform.SetPositionAndRotation(savedPosition, savedRotation);
                sentinel.transform.localScale = savedScale;
            }
            Shot(dir, "bus-stop", eye, Quaternion.Euler(18f, 25f, 0f), 80f);

            if (player != null) player.SetActive(true);
            Debug.Log("[Megalophobia] Preview images written to " + dir);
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
