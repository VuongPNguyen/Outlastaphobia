using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class LevelIntroBuilder
    {
        public const string Leave = "Press A, B, X, Y or Menu to leave at any time. Taking off the headset is always okay.";

        [MenuItem("Tools/Outlastaphobia/Interaction/Add Intro Panels To Levels")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Add("Assets/Scenes/Acrophobia.unity", "Level 1 · Easy", "Acrophobia", "The fear of heights",
                "Needs about 3 m of clear floor.\nGoal: Walk the plank to the beacon on the far side.", Leave);
            Add("Assets/Scenes/Megalophobia.unity", "Level 2 · Hard", "Megalophobia", "The fear of very large things",
                "Goal: Stay still. Once you're spotted, endure one minute.", Leave);
        }

        static void Add(string path, params string[] lines)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            HubScreensBuilder.BuildLevelIntro(scene, lines);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[LevelIntro] Added to " + path);
        }
    }
}
