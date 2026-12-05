using Outlastaphobia.Megalophobia;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class WalkInPlaceBuilder
    {
        const string ScenePath = "Assets/Scenes/Acrophobia.unity";
        const string SecondScenePath = "Assets/Scenes/Megalophobia.unity";
        const string ObjectName = "Interaction_WalkInPlace";

        [MenuItem("Tools/Outlastaphobia/Interaction/Add Walk In Place To Levels")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject walker = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == ObjectName) walker = root;
            if (walker == null) walker = new GameObject(ObjectName, typeof(WalkInPlace));
            if (walker.GetComponent<HubPlayer>() == null)
            {
                var stick = walker.AddComponent<HubPlayer>();
                stick.boundsMin = Vector2.one * -10000f;
                stick.boundsMax = Vector2.one * 10000f;
                var vignette = walker.GetComponent<EdgeVignette>();
                vignette.vignetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(HubPlayerBuilder.VignettePath);
                vignette.baselineSpeed = 100f;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WalkInPlace] Added to " + ScenePath);

            scene = EditorSceneManager.OpenScene(SecondScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == ObjectName) return;
            new GameObject(ObjectName, typeof(WalkInPlace));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WalkInPlace] Added to " + SecondScenePath);
        }
    }
}
