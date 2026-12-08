using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class HubScreensBuilder
    {
        const string FontFolder = "Assets/Interaction/Fonts";
        const string MaterialFolder = "Assets/Interaction/Materials";

        static readonly Color Wood = Hex("#17120E");
        static readonly Color Gold = Hex("#B08D47");
        static readonly Color Cream = Hex("#EDE3CF");

        public static ResultScreen BuildResultScreen(Scene scene)
        {
            TMP_FontAsset titleFont = Font("CormorantGaramond-SemiBold");
            TMP_FontAsset bodyFont = Font("Inter-Regular");

            OVRInputModule input = Events(scene, "Interaction_EventSystem");
            Replace(scene, "Interaction_ResultScreen");
            RectTransform rect = Panel("Interaction_ResultScreen", new Vector2(900f, 560f));
            GameObject root = rect.gameObject;
            rect.position = new Vector3(0f, 1.45f, 0f);

            var screen = root.AddComponent<ResultScreen>();
            screen.title = Label("Title", rect, new Vector2(0f, 170f), new Vector2(820f, 110f), titleFont, 82f, Gold);
            screen.lead = Label("Lead", rect, new Vector2(0f, 55f), new Vector2(780f, 70f), bodyFont, 42f, Cream);
            screen.body = Label("Body", rect, new Vector2(0f, -45f), new Vector2(700f, 110f), bodyFont, 34f, Cream);
            screen.continueButton = PanelButton(rect, "Continue", -185f);
            screen.pointer = Pointer(rect, input);

            root.SetActive(false);
            return screen;
        }

        public static LevelIntro BuildLevelIntro(Scene scene, string[] lines)
        {
            TMP_FontAsset titleFont = Font("CormorantGaramond-SemiBold");
            TMP_FontAsset bodyFont = Font("Inter-Regular");

            Replace(scene, "Interaction_LevelIntro");
            var root = new GameObject("Interaction_LevelIntro");
            var intro = root.AddComponent<LevelIntro>();
            OVRInputModule input = Events(scene, null);
            input.transform.SetParent(root.transform, false);

            RectTransform rect = Panel("Panel", new Vector2(900f, 820f));
            rect.SetParent(root.transform, false);
            rect.position = new Vector3(0f, 1.5f, 1.5f);
            Label("Level", rect, new Vector2(0f, 340f), new Vector2(820f, 60f), bodyFont, 36f, Gold).text = lines[0];
            Label("Title", rect, new Vector2(0f, 255f), new Vector2(840f, 110f), titleFont, 90f, Gold).text = lines[1];
            Label("Fear", rect, new Vector2(0f, 165f), new Vector2(780f, 60f), bodyFont, 38f, Cream).text = lines[2];
            Label("Goal", rect, new Vector2(0f, 20f), new Vector2(760f, 200f), bodyFont, 40f, Cream).text = lines[3];
            Label("Leave", rect, new Vector2(0f, -150f), new Vector2(740f, 120f), bodyFont, 32f, Cream).text = lines[4];
            intro.panel = rect;
            intro.startButton = PanelButton(rect, "Start", -310f);
            Pointer(rect, input);
            if (lines[1] == "Acrophobia")
            {
                intro.setupPanel = Message(root.transform, input, "Setup Panel", "Acrophobia", "The fear of heights",
                    "Stand at one end of your play space.\nTurn your body until the glowing path (3 m) fits inside it.\nThen press Continue.",
                    out intro.setupButton);
                intro.setupPanel.GetComponent<PanelPointer>().followAngle = 20f;
                intro.fallPanel = Message(root.transform, input, "Fall Panel", "You fell.", "",
                    "Walk back to the glowing ring to try again.", out intro.fallButton);
                intro.fallPanel.GetComponent<PanelPointer>().moveWithRig = true;
            }

            GameObject handPrefab = HubPlayerBuilder.FindPackagePrefab("OVRHandPrefab");
            intro.leftHand = Hand(root.transform, handPrefab, "HandLeft");
            intro.rightHand = Hand(root.transform, handPrefab, "HandRight");
            return intro;
        }

        static RectTransform Message(Transform parent, OVRInputModule input, string name, string title, string lead, string body, out Button button)
        {
            TMP_FontAsset bodyFont = Font("Inter-Regular");
            RectTransform rect = Panel(name, new Vector2(900f, 720f));
            rect.SetParent(parent, false);
            Label("Title", rect, new Vector2(0f, 265f), new Vector2(840f, 110f), Font("CormorantGaramond-SemiBold"), 84f, Gold).text = title;
            Label("Lead", rect, new Vector2(0f, 175f), new Vector2(780f, 60f), bodyFont, 36f, Cream).text = lead;
            Label("Body", rect, new Vector2(0f, 45f), new Vector2(800f, 200f), bodyFont, 40f, Cream).text = body;
            Label("Leave", rect, new Vector2(0f, -120f), new Vector2(740f, 120f), bodyFont, 30f, Cream).text = LevelIntroBuilder.Leave;
            button = PanelButton(rect, "Continue", -265f);
            Pointer(rect, input);
            rect.gameObject.SetActive(false);
            return rect;
        }

        static Transform Hand(Transform parent, GameObject prefab, string side)
        {
            var holder = new GameObject("Intro " + side).transform;
            holder.SetParent(parent, false);
            HubPlayerBuilder.AddHand(prefab, holder, side);
            return holder;
        }

        static OVRInputModule Events(Scene scene, string name)
        {
            if (name != null) Replace(scene, name);
            var events = new GameObject(name ?? "EventSystem", typeof(EventSystem));
            var input = events.AddComponent<OVRInputModule>();
            input.allowActivationOnMobileDevice = true;
            input.joyPadClickButton = OVRInput.Button.PrimaryIndexTrigger | OVRInput.Button.SecondaryIndexTrigger;
            events.SetActive(false);
            return input;
        }

        static RectTransform Panel(string name, Vector2 size)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(OVRRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * 0.0006f;
            Box("Border", rect, Vector2.zero, size, Gold);
            Box("Panel", rect, Vector2.zero, size - Vector2.one * 14f, Wood);
            return rect;
        }

        static Button PanelButton(RectTransform rect, string label, float y)
        {
            Image image = Box(label, rect, new Vector2(0f, y), new Vector2(320f, 100f), Gold);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f);
            colors.normalColor = new Color(0.9f, 0.9f, 0.9f);
            button.colors = colors;
            Label("Text", image.rectTransform, Vector2.zero, new Vector2(300f, 90f), Font("Inter-Regular"), 40f, Wood).text = label;
            return button;
        }

        static PanelPointer Pointer(RectTransform rect, OVRInputModule input)
        {
            var pointer = rect.gameObject.AddComponent<PanelPointer>();
            pointer.input = input;
            pointer.controllerRay = Ray(rect, "Controller Ray");
            pointer.leftControllerRay = Ray(rect, "Left Controller Ray");
            pointer.leftHandRay = Ray(rect, "Left Hand Ray");
            pointer.rightHandRay = Ray(rect, "Right Hand Ray");
            return pointer;
        }

        static LineRenderer Ray(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.004f;
            line.sharedMaterial = Material("Interaction_Ray", Gold);
            line.enabled = false;
            return line;
        }

        public static GameObject BuildGlow(Scene scene, string name, Transform canvas, Vector3 front)
        {
            Material material = Material("Interaction_Glow", Hex("#FFE9A8"));
            Replace(scene, name);
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(canvas.position + front * 0.12f, canvas.rotation);
            float w = Mathf.Abs(canvas.lossyScale.x), h = Mathf.Abs(canvas.lossyScale.y);
            const float t = 0.06f;
            Part(PrimitiveType.Cube, "Top", root, new Vector3(0f, h / 2f, 0f), new Vector3(w + t, t, 0.02f), material);
            Part(PrimitiveType.Cube, "Bottom", root, new Vector3(0f, -h / 2f, 0f), new Vector3(w + t, t, 0.02f), material);
            Part(PrimitiveType.Cube, "Left", root, new Vector3(-w / 2f, 0f, 0f), new Vector3(t, h, 0.02f), material);
            Part(PrimitiveType.Cube, "Right", root, new Vector3(w / 2f, 0f, 0f), new Vector3(t, h, 0.02f), material);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        public static LineRenderer BuildHubRay(Transform parent, string side) => Ray(parent, side + " Hub Ray");

        public static void BuildStartSign(Scene scene, Transform spawn)
        {
            Vector3 position = spawn.position + spawn.forward * 1.8f + spawn.right * 0.75f;
            Transform top = Stand(scene, "Interaction_Sign_Start", position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(position - spawn.position, Vector3.up)));
            Line(top, "Prompt", 0f, 0.36f, Font("Inter-Regular"), 0.48f, Cream,
                "Reach into a painting, or point at it and pull the trigger, to face its fear.");
        }

        public static void BuildSigns(Scene scene, Transform acrophobiaCanvas, Transform megalophobiaCanvas, float returnDistance)
        {
            const string leave = LevelIntroBuilder.Leave;
            Sign(scene, "Interaction_Sign_Acrophobia", acrophobiaCanvas, returnDistance,
                "Level 1 · Easy", "Acrophobia", "The fear of heights",
                "Needs about 3 m of clear floor.\nGoal: Walk the plank to the beacon on the far side.", leave);
            Sign(scene, "Interaction_Sign_Megalophobia", megalophobiaCanvas, returnDistance,
                "Level 2 · Hard", "Megalophobia", "The fear of very large things",
                "Goal: Stay still. Once you're spotted, endure one minute.", leave);
        }

        static void Sign(Scene scene, string name, Transform canvas, float returnDistance,
            string level, string title, string fear, string goal, string leave)
        {
            TMP_FontAsset titleFont = Font("CormorantGaramond-SemiBold");
            TMP_FontAsset bodyFont = Font("Inter-Regular");
            Vector3 position = canvas.position - canvas.forward * 0.75f - canvas.right * (canvas.lossyScale.x * 0.5f + 0.2f);
            position.y = 0f;
            Vector3 viewer = canvas.position - canvas.forward * returnDistance;
            viewer.y = 0f;
            Vector3 look = Vector3.Slerp(canvas.forward, (position - viewer).normalized, 0.5f);
            Transform top = Stand(scene, name, position, Quaternion.LookRotation(Vector3.ProjectOnPlane(look, Vector3.up)));

            Line(top, "Level", 0.195f, 0.04f, bodyFont, 0.24f, Gold, level);
            Line(top, "Title", 0.13f, 0.085f, titleFont, 0.72f, Gold, title);
            Line(top, "Fear", 0.065f, 0.04f, bodyFont, 0.25f, Cream, fear);
            Line(top, "Goal", -0.045f, 0.15f, bodyFont, 0.27f, Cream, goal);
            Line(top, "Leave", -0.175f, 0.1f, bodyFont, 0.22f, Cream, leave);
        }

        static Transform Stand(Scene scene, string name, Vector3 position, Quaternion rotation)
        {
            Material wood = Material("Interaction_SignWood", Wood);
            Material gold = Material("Interaction_SignGold", Gold);

            Replace(scene, name);
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(position, rotation);

            Part(PrimitiveType.Cylinder, "Base", root, new Vector3(0f, 0.015f, 0f), new Vector3(0.36f, 0.015f, 0.36f), gold);
            Part(PrimitiveType.Cylinder, "Post", root, new Vector3(0f, 0.43f, 0f), new Vector3(0.05f, 0.42f, 0.05f), gold);

            var top = new GameObject("Top").transform;
            top.SetParent(root, false);
            top.localPosition = new Vector3(0f, 1f, 0f);
            top.localRotation = Quaternion.Euler(45f, 0f, 0f);
            Part(PrimitiveType.Cube, "Border", top, new Vector3(0f, 0f, 0.012f), new Vector3(0.62f, 0.5f, 0.02f), gold);
            Part(PrimitiveType.Cube, "Board", top, Vector3.zero, new Vector3(0.595f, 0.475f, 0.024f), wood);
            return top;
        }

        static void Line(Transform parent, string name, float y, float height, TMP_FontAsset font, float size, Color color, string text)
        {
            var tmp = new GameObject(name).AddComponent<TextMeshPro>();
            tmp.transform.SetParent(parent, false);
            tmp.transform.localPosition = new Vector3(0f, y, -0.014f);
            tmp.rectTransform.sizeDelta = new Vector2(0.55f, height);
            tmp.font = font;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = size * 0.6f;
            tmp.fontSizeMax = size;
            tmp.text = text;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Image Box(string name, RectTransform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TMP_Text Label(string name, RectTransform parent, Vector2 position, Vector2 size, TMP_FontAsset font, float fontSize, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        static TMP_FontAsset Font(string name)
        {
            string path = $"{FontFolder}/{name} SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            asset = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{name}.ttf"));
            asset.name = name + " SDF";
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTextures[0].name = name + " Atlas";
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static Material Material(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Interaction", "Materials");
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Replace(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == name) Object.DestroyImmediate(root);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }
    }
}
