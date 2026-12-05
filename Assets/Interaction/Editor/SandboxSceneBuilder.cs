using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class SandboxSceneBuilder
    {
        const string SceneFolder = "Assets/Interaction/Scenes";
        const string ScenePath = SceneFolder + "/Sandbox_Interaction.unity";
        const string MisplacedPath = "Assets/Sandbox_Interaction.unity";

        [MenuItem("Tools/Outlastaphobia/Interaction/Build Sandbox Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets/Interaction", "Scenes");

            if (!File.Exists(ScenePath) && File.Exists(MisplacedPath))
            {
                string error = AssetDatabase.MoveAsset(MisplacedPath, ScenePath);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError("[Sandbox] Could not move the scene: " + error);
                    return;
                }
            }

            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Main Camera") Object.DestroyImmediate(root);

            if (Object.FindAnyObjectByType<Light>() == null)
            {
                var light = new GameObject("Directional Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            GameObject floor = FindRoot(scene, "Floor");
            if (floor == null)
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Floor";
            }
            floor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            GameObject spawn = FindRoot(scene, "PlayerSpawn") ?? new GameObject("PlayerSpawn");
            spawn.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Sandbox] Saved " + ScenePath + " with Floor, PlayerSpawn and Directional Light.");
        }

        static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return null;
        }
    }
}
