using System.IO;
using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class HubPlayerBuilder
    {
        const string ScenePath = "Assets/Scenes/MuseumHub.unity";
        public const string VignettePath = "Assets/Scenes/Megalophobia/Materials/Overlay_Vignette.mat";
        const string FadePath = "Assets/Scenes/Megalophobia/Materials/Overlay_Fade.mat";
        const string EmptyCanvasPath = "Assets/Scenes/MuseumHub/Materials/Canvas_Empty.mat";
        const string ComingSoonName = "Interaction_ComingSoon";
        const string PlayerName = "Interaction_HubPlayer";
        const string PreviewName = "Preview Player (replace with OVRCameraRig)";

        [MenuItem("Tools/Outlastaphobia/Interaction/Build Hub Player")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[HubPlayer] Exit Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject rigPrefab = FindPackagePrefab("OVRCameraRig");
            GameObject controllerPrefab = FindPackagePrefab("OVRControllerPrefab");
            var vignetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(VignettePath);
            Transform spawn = Find(scene, "PlayerSpawn");
            var fadeMaterial = AssetDatabase.LoadAssetAtPath<Material>(FadePath);
            var emptyCanvas = AssetDatabase.LoadAssetAtPath<Material>(EmptyCanvasPath);
            Transform feature = Find(scene, "Exhibit_Feature (Phobia 1)");
            Transform east = Find(scene, "Exhibit_East (Phobia 2)");
            Transform west = Find(scene, "Exhibit_West (Phobia 3)");
            Transform rope = Find(scene, "Rope Barrier Exhibit_West_ComingSoon");
            Transform ropeFrame = Find(scene, "Exhibit_West_ComingSoon");
            if (fadeMaterial == null || emptyCanvas == null || feature == null || east == null || west == null || rope == null || ropeFrame == null)
            {
                Debug.LogError("[HubPlayer] Nothing changed. A painting, rope barrier or material is missing.");
                return;
            }
            GameObject handPrefab = FindPackagePrefab("OVRHandPrefab");
            if (rigPrefab == null || handPrefab == null || controllerPrefab == null || vignetteMaterial == null || spawn == null)
            {
                Debug.LogError($"[HubPlayer] Nothing changed. Missing: rig {rigPrefab == null}, controller {controllerPrefab == null}, vignette material {vignetteMaterial == null}, PlayerSpawn {spawn == null}.");
                return;
            }

            Transform old = Find(scene, PlayerName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform preview = Find(scene, PreviewName);
            if (preview != null) preview.gameObject.SetActive(false);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Main Camera") root.SetActive(false);

            var player = new GameObject(PlayerName);
            player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            player.AddComponent<DesktopWalkRig>();
            player.AddComponent<HubPlayer>();
            var vignette = player.GetComponent<EdgeVignette>();
            vignette.vignetteMaterial = vignetteMaterial;
            vignette.baselineSpeed = 100f;

            var rigGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, player.transform);
            var rig = rigGo.GetComponent<OVRCameraRig>();
            rig.EnsureGameObjectIntegrity();

            var manager = rigGo.GetComponentInChildren<OVRManager>(true);
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                SerializedProperty origin = so.FindProperty("_trackingOriginType");
                int index = origin != null ? System.Array.IndexOf(origin.enumNames, "FloorLevel") : -1;
                if (index >= 0)
                {
                    origin.enumValueIndex = index;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else Debug.LogError("[HubPlayer] Could not set floor-level tracking.");
            }

            foreach (Camera cam in rigGo.GetComponentsInChildren<Camera>(true))
            {
                cam.nearClipPlane = 0.05f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                PrefabUtility.RecordPrefabInstancePropertyModifications(cam);
            }

            AddController(controllerPrefab, rig.leftControllerAnchor, "LTouch");
            AddController(controllerPrefab, rig.rightControllerAnchor, "RTouch");
            AddHand(handPrefab, rig.leftHandAnchor, "HandLeft");
            AddHand(handPrefab, rig.rightHandAnchor, "HandRight");

            WalkInPlaceBuilder.AddComfort(scene, player, feature.position - spawn.position);

            var entry = player.AddComponent<PaintingEntry>();
            entry.resultScreen = HubScreensBuilder.BuildResultScreen(scene);
            HubScreensBuilder.BuildSigns(scene, east.Find("Canvas"), feature.Find("Canvas"), entry.returnDistance);
            HubScreensBuilder.BuildStartSign(scene, spawn);
            entry.leftRay = HubScreensBuilder.BuildHubRay(player.transform, "Left");
            entry.rightRay = HubScreensBuilder.BuildHubRay(player.transform, "Right");
            entry.paintings = new[]
            {
                Door(scene, feature, "Megalophobia", entry.roomCentre),
                Door(scene, east, "Acrophobia", entry.roomCentre),
            };
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("TeleportPad (placeholder)")) t.gameObject.SetActive(false);
            player.GetComponent<ScreenFader>().fadeMaterial = fadeMaterial;

            Plaque(feature, "EXHIBIT I", "Megalophobia", "The fear of very large things");
            Plaque(east, "EXHIBIT II", "Acrophobia", "The fear of heights");
            Plaque(west, "EXHIBIT III", "Coming Soon", "This gallery is being prepared.");
            ComingSoon(scene, west, ropeFrame, rope, emptyCanvas);

            int listeners = Object.FindObjectsByType<AudioListener>().Length;
            if (listeners != 1) Debug.LogError($"[HubPlayer] Expected 1 active AudioListener, found {listeners}.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[HubPlayer] Built " + PlayerName + " in " + ScenePath + ".");
        }

        static PaintingEntry.Painting Door(Scene scene, Transform exhibit, string sceneName, Vector3 room)
        {
            var canvas = exhibit.Find("Canvas").GetComponent<Renderer>();
            return new PaintingEntry.Painting
            {
                canvas = canvas,
                sceneName = sceneName,
                glow = HubScreensBuilder.BuildGlow(scene, "Interaction_Glow_" + sceneName, canvas.transform, PaintingEntry.FrontOf(canvas.transform, room)),
            };
        }

        public static void AddHand(GameObject prefab, Transform anchor, string side)
        {
            if (anchor.GetComponentInChildren<OVRHand>(true) != null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            go.name = "OVR" + side;
            SetEnum(go.GetComponent<OVRHand>(), "HandType", side);
            var skeleton = new SerializedObject(go.GetComponent<OVRSkeleton>());
            skeleton.FindProperty("_updateRootPose").boolValue = false;
            skeleton.ApplyModifiedPropertiesWithoutUndo();
            SetEnum(go.GetComponent<OVRSkeleton>(), "_skeletonType", side);
            SetEnum(go.GetComponent<OVRMesh>(), "_meshType", side);
        }

        static void SetEnum(Component target, string property, string value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            int index = System.Array.IndexOf(p.enumNames, value);
            if (index < 0) { Debug.LogError($"[HubPlayer] {property} has no value {value}."); return; }
            p.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Plaque(Transform exhibit, string label, string title, string body)
        {
            var text = exhibit.Find("Plaque Text").GetComponent<TextMeshPro>();
            text.text = $"<size=55%><cspace=0.1em>{label}</cspace></size>\n<b>{title}</b>\n<size=50%>{body}</size>";
            EditorUtility.SetDirty(text);
            PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        }

        static void ComingSoon(Scene scene, Transform exhibit, Transform ropeFrame, Transform rope, Material emptyCanvas)
        {
            var canvas = exhibit.Find("Canvas").GetComponent<Renderer>();
            canvas.sharedMaterial = emptyCanvas;
            PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);

            Transform old = Find(scene, ComingSoonName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var copy = Object.Instantiate(rope.gameObject);
            copy.name = ComingSoonName;
            Vector3 offset = exhibit.position - ropeFrame.position;
            offset.y = 0f;
            copy.transform.SetPositionAndRotation(rope.position + offset, rope.rotation);

        }

        static Transform Find(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        static void AddController(GameObject prefab, Transform anchor, string side)
        {
            if (anchor == null || anchor.GetComponentInChildren<Renderer>(true) != null) return;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            Component helper = model.GetComponent("OVRControllerHelper");
            if (helper == null) return;
            var so = new SerializedObject(helper);
            SerializedProperty controller = so.FindProperty("m_controller");
            if (controller == null) return;
            int index = System.Array.IndexOf(controller.enumNames, side);
            if (index < 0) return;
            controller.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static GameObject FindPackagePrefab(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Packages" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }
    }
}
