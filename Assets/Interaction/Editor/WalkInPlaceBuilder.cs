using Outlastaphobia.Acrophobia;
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
            AddComfort(scene, walker, StartForward<AcrophobiaLevel>(scene, level => level.startPoint));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WalkInPlace] Added to " + ScenePath);

            scene = EditorSceneManager.OpenScene(SecondScenePath, OpenSceneMode.Single);
            walker = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == ObjectName) walker = root;
                foreach (var stick in root.GetComponentsInChildren<StickLocomotion>(true))
                {
                    stick.snapTurn = true;
                    stick.snapAngle = 45f;
                    EditorUtility.SetDirty(stick);
                }
            }
            if (walker == null) walker = new GameObject(ObjectName, typeof(WalkInPlace));
            AddComfort(scene, walker, StartForward<MegalophobiaLevel>(scene, level => level.startPoint));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WalkInPlace] Added to " + SecondScenePath);
        }

        public static void AddComfort(Scene scene, GameObject host, Vector3 front)
        {
            const string name = "Interaction_RecenterFacing";
            GameObject facing = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == name) facing = root;
            if (facing == null) facing = new GameObject(name);
            facing.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(front, Vector3.up));
            var comfort = host.GetComponent<RigComfort>();
            if (comfort == null) comfort = host.AddComponent<RigComfort>();
            comfort.facing = facing.transform;
            EditorUtility.SetDirty(comfort);
        }

        static Vector3 StartForward<T>(Scene scene, System.Func<T, Transform> startPoint) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var level = root.GetComponentInChildren<T>(true);
                if (level != null) return startPoint(level).forward;
            }
            Debug.LogError("[WalkInPlace] No level start point in " + scene.path);
            return Vector3.forward;
        }
    }
}
