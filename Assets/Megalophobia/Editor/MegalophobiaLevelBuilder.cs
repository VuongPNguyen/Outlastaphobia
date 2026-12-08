// Outlastaphobia - Level 2: Megalophobia. Builds the whole level into Assets/Scenes/Megalophobia.unity.
// Menu: Tools > Outlastaphobia > Megalophobia > Build Megalophobia Level
// Rebuilding replaces only the "Megalophobia_Level" and "Megalophobia_Player" objects; anything else in
// the scene is left alone. Generated assets go to Assets/Scenes/Megalophobia/.
// Everything is generated: no third-party assets. The custom shaders come from the Acrophobia level
// (Outlastaphobia/Dusk Sky, City Building, City Ground, Soft Sprite, Overlay Color) and this level's own
// Outlastaphobia/Overlay Vignette.

using System.Collections.Generic;
using System.IO;
using Outlastaphobia.Acrophobia;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    public static partial class MegalophobiaLevelBuilder
    {
        const string ScenePath = "Assets/Scenes/Megalophobia.unity";
        const string SceneName = "Megalophobia";
        const string RootName = "Megalophobia_Level";
        const string PlayerName = "Megalophobia_Player";
        const string AssetDir = "Assets/Scenes/Megalophobia";
        const string MatDir = AssetDir + "/Materials";
        const string TexDir = AssetDir + "/Textures";
        const string MeshDir = AssetDir + "/Meshes";
        const string AudioDir = AssetDir + "/Audio";
        const string LogTag = "[Megalophobia] ";

        // ---- Layout (metres). The player starts at the origin facing +Z, at the near edge of a huge plaza.
        // Everything near the player is human-sized (bus stop, lamps, bollards); the city around is built for giants.
        const float PlazaHalfX = 75f;
        const float PlazaNearZ = -30f; // the block behind the start is left out: the hand that comes over the player needs the room
        const float PlazaFarZ = 150f;  // and the block beyond the far end: the back of its head needs it when it comes down to you
        const float BlockSize = 130f;
        const float StreetWidth = 40f;
        const float CityBlockZOffset = 60f;

        static readonly float[] BollardXs = { -1.2f, -0.2f, 0.8f, 1.8f };
        const float BollardZ = 3.4f;
        const float BollardHeight = 0.9f;

        // Patrol route of the Sentinel's head: over the rooftops beyond the far end of the plaza, and round
        // to the player's right flank and back, so it is sometimes in front and sometimes looming at the
        // side (about 170-330 m away). Only x and z matter: it rides on whatever roofs are below.
        static readonly Vector3[] PatrolPoints =
        {
            new Vector3(-100f, 0f, 240f),
            new Vector3(30f, 0f, 205f),
            new Vector3(150f, 0f, 245f),
            new Vector3(215f, 0f, 120f),
            new Vector3(150f, 0f, 300f),
            new Vector3(-40f, 0f, 320f),
            new Vector3(-200f, 0f, 190f),
        };

        // The part of the open plaza the player may use: round the start, under where the giant comes
        // down. An invisible wall (PlayAreaWall) keeps the head inside it.
        static readonly Vector2 WalkMin = new Vector2(-10f, -8f);
        static readonly Vector2 WalkMax = new Vector2(10f, 14f);

        // Sentinel model, in model units (scale 1). The level scales it to the player's height.
        const float SentinelBaseHeight = 1.78f;
        const float DefaultPlayerHeight = 1.75f;
        const float PatrolMultiplier = 130f;   // ~230 m: bigger than the buildings
        const float FinalMultiplier = 150f;

        // Sky and sun: a cold, overcast dusk. The low sun sits behind the patrol area, so the giant is backlit.
        static readonly Vector3 SunDir = new Vector3(0.18f, 0.07f, 1f).normalized; // towards the sun
        static readonly Color SunColor = new Color(1f, 0.55f, 0.36f);
        static readonly Color AmbientShader = new Color(0.17f, 0.18f, 0.27f);
        static readonly Color FogColor = new Color(0.27f, 0.22f, 0.27f);

        static Material mSky, mCity, mGround, mPaving, mSkin, mEye, mPupil, mMetal, mGlass, mWood,
            mLampOn, mHalo, mBollard, mConcrete, mSoil, mFade, mBackdrop, mTextOverlay;
        static Texture2D tSoft, tPaving;

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Outlastaphobia/Megalophobia/Build Megalophobia Level")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Megalophobia", "Exit Play mode before building the level.", "OK");
                return;
            }
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("Megalophobia",
                    "TextMeshPro's Essential Resources are missing.\nImport them (Window > TextMeshPro > Import TMP Essential Resources) and build again.", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                if (File.Exists(ScenePath))
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                else
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EnsureFolder("Assets/Scenes");
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
            }

            GameObject oldRoot = FindRootObject(scene, RootName);
            GameObject oldPlayer = FindRootObject(scene, PlayerName);
            if (oldRoot != null && !Application.isBatchMode &&
                !EditorUtility.DisplayDialog("Megalophobia",
                    "'" + RootName + "' already exists in this scene. Rebuild it?\n\n" +
                    "Everything under '" + RootName + "' and '" + PlayerName + "' is deleted and regenerated. Other objects are not touched.",
                    "Rebuild", "Cancel"))
                return;
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);
            if (oldPlayer != null) Object.DestroyImmediate(oldPlayer);

            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            EnsureFolder(MeshDir);
            EnsureFolder(AudioDir);

            Dictionary<string, AudioClip> clips = MegalophobiaAudioSynth.EnsureClips(AudioDir, false);
            CreateTextures();
            CreateMaterials();
            CreateAtmosphereMaterials();

            Transform root = new GameObject(RootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            CityHeightField cityHeights = BuildCity(root);
            StreetProps props = BuildStreetProps(root);
            Sentinel sentinel = BuildSentinel(root, cityHeights);
            BuildLighting(root);
            MegalophobiaLevel level = BuildLogic(root, sentinel, props);
            BuildAtmosphere(root, level, sentinel, props, clips);
            BuildPlayer(scene);

            ApplyEnvironment();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log(LogTag + "Level built into " + ScenePath + " (assets in " + AssetDir + "). Press Play to try it.");
        }

        /// <summary>
        /// Adds the level to the build's scene list. This changes ProjectSettings/EditorBuildSettings.asset,
        /// so it is only ever run by hand from the menu.
        /// </summary>
        [MenuItem("Tools/Outlastaphobia/Megalophobia/Add Level To Build Settings")]
        public static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath)
                {
                    Debug.Log(LogTag + ScenePath + " is already in the build settings.");
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log(LogTag + "Added " + ScenePath + " to the build settings.");
        }

        static GameObject FindRootObject(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        // ------------------------------------------------------------------ city

        // Rooftop heights, recorded while the buildings are generated (see AddBox).
        static CityHeightField heightField;

        static CityHeightField BuildCity(Transform root)
        {
            Transform city = Group("City", root);

            // The Sentinel rests its head and hands on the rooftops: it looks their heights up here.
            heightField = city.gameObject.AddComponent<CityHeightField>();
            heightField.Allocate(new Vector2(-650f, -150f), new Vector2(650f, 850f), 10f);
            Mesh cityMesh = SaveMesh("CityBuildings", BuildCityMesh());
            CityHeightField field = heightField;
            heightField = null;
            var buildings = new GameObject("Buildings");
            buildings.transform.SetParent(city, false);
            buildings.AddComponent<MeshFilter>().sharedMesh = cityMesh;
            var buildingRenderer = buildings.AddComponent<MeshRenderer>();
            buildingRenderer.sharedMaterial = mCity;
            buildingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            buildingRenderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(buildings, StaticEditorFlags.BatchingStatic);

            // Streets everywhere (procedural, no traffic: the city is empty), paving over the plaza.
            GameObject ground = Quad("Streets", city, new Vector3(0f, -0.03f, CityBlockZOffset), Quaternion.Euler(90f, 0f, 0f), new Vector2(4000f, 4000f), mGround, true);
            ground.GetComponent<Renderer>().receiveShadows = false;
            float plazaDepth = PlazaFarZ - PlazaNearZ + 4f;
            Quad("Plaza Paving", city, new Vector3(0f, 0f, (PlazaNearZ + PlazaFarZ) / 2f), Quaternion.Euler(90f, 0f, 0f),
                new Vector2(PlazaHalfX * 2f + 24f, plazaDepth), mPaving, true);
            return field;
        }

        /// <summary>All buildings as one mesh of boxes (no bottoms). Colour = wall tint, alpha = random seed.</summary>
        static Mesh BuildCityMesh()
        {
            var rng = new System.Random(1957);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            float lot = (BlockSize - StreetWidth) / 2f - 2f; // half-size of the buildable part of a block

            for (int i = -7; i <= 7; i++)
            {
                for (int j = -6; j <= 8; j++)
                {
                    var centre = new Vector2(i * BlockSize, CityBlockZOffset + j * BlockSize);
                    bool overlapsPlaza = Mathf.Abs(centre.x) - lot < PlazaHalfX && centre.y + lot > PlazaNearZ && centre.y - lot < PlazaFarZ;
                    if (overlapsPlaza) continue;
                    int ring = Mathf.Max(Mathf.Abs(i), Mathf.Abs(j));
                    if (ring > 4 && rng.NextDouble() < 0.35) continue;

                    double pick = rng.NextDouble();
                    if (pick < 0.45)
                    {
                        AddBuilding(rng, ring, centre, new Vector2(lot, lot), vertices, normals, colors, triangles);
                    }
                    else if (pick < 0.8)
                    {
                        float half = lot / 2f - 1.5f;
                        AddBuilding(rng, ring, centre + new Vector2(-lot / 2f, 0f), new Vector2(half, lot), vertices, normals, colors, triangles);
                        AddBuilding(rng, ring, centre + new Vector2(lot / 2f, 0f), new Vector2(half, lot), vertices, normals, colors, triangles);
                    }
                    else
                    {
                        float half = lot / 2f - 1.5f;
                        for (int q = 0; q < 4; q++)
                        {
                            var offset = new Vector2((q % 2 == 0 ? -1 : 1) * lot / 2f, (q < 2 ? -1 : 1) * lot / 2f);
                            AddBuilding(rng, ring, centre + offset, new Vector2(half, half), vertices, normals, colors, triangles);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "CityBuildings", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddBuilding(System.Random rng, int ring, Vector2 centre, Vector2 half,
            List<Vector3> vertices, List<Vector3> normals, List<Color32> colors, List<int> triangles)
        {
            // Giant-scale blocks: even the low ones are far taller than anything a person would build next to a plaza.
            float h = ring <= 1 ? Lerp(rng, 80f, 230f) : Lerp(rng, 60f, 260f);
            if (rng.NextDouble() < 0.1) h = Lerp(rng, 300f, 420f);
            float shrinkX = Lerp(rng, 0.78f, 1f), shrinkZ = Lerp(rng, 0.78f, 1f);
            half = new Vector2(half.x * shrinkX, half.y * shrinkZ);

            Color tint = Color.HSVToRGB(Lerp(rng, 0.58f, 0.72f), Lerp(rng, 0.04f, 0.18f), Lerp(rng, 0.2f, 0.42f));
            var color = new Color32((byte)(tint.r * 255), (byte)(tint.g * 255), (byte)(tint.b * 255), (byte)rng.Next(1, 255));
            AddBox(new Vector3(centre.x, h / 2f, centre.y), new Vector3(half.x * 2f, h, half.y * 2f), color, vertices, normals, colors, triangles);

            if (h > 120f && rng.NextDouble() < 0.4)
            {
                float crown = Lerp(rng, 12f, 40f);
                AddBox(new Vector3(centre.x, h + crown / 2f, centre.y), new Vector3(half.x * 1.1f, crown, half.y * 1.1f), color, vertices, normals, colors, triangles);
            }
        }

        static float Lerp(System.Random rng, float a, float b)
        {
            return a + (b - a) * (float)rng.NextDouble();
        }

        static void AddBox(Vector3 centre, Vector3 size, Color32 color,
            List<Vector3> vertices, List<Vector3> normals, List<Color32> colors, List<int> triangles)
        {
            Vector3 e = size / 2f;
            if (heightField != null) heightField.AddBox(new Vector2(centre.x, centre.z), new Vector2(e.x, e.z), centre.y + e.y);
            AddFace(centre + new Vector3(e.x, 0, 0), Vector3.right, Vector3.forward * e.z, Vector3.up * e.y, color, vertices, normals, colors, triangles);
            AddFace(centre - new Vector3(e.x, 0, 0), Vector3.left, Vector3.back * e.z, Vector3.up * e.y, color, vertices, normals, colors, triangles);
            AddFace(centre + new Vector3(0, 0, e.z), Vector3.forward, Vector3.left * e.x, Vector3.up * e.y, color, vertices, normals, colors, triangles);
            AddFace(centre - new Vector3(0, 0, e.z), Vector3.back, Vector3.right * e.x, Vector3.up * e.y, color, vertices, normals, colors, triangles);
            AddFace(centre + new Vector3(0, e.y, 0), Vector3.up, Vector3.right * e.x, Vector3.forward * e.z, color, vertices, normals, colors, triangles);
        }

        static void AddFace(Vector3 centre, Vector3 normal, Vector3 u, Vector3 v, Color32 color,
            List<Vector3> vertices, List<Vector3> normals, List<Color32> colors, List<int> triangles)
        {
            int start = vertices.Count;
            vertices.Add(centre - u - v);
            vertices.Add(centre + u - v);
            vertices.Add(centre + u + v);
            vertices.Add(centre - u + v);
            for (int i = 0; i < 4; i++)
            {
                normals.Add(normal);
                colors.Add(color);
            }
            bool flip = Vector3.Dot(Vector3.Cross(u, v), normal) > 0f;
            if (flip)
            {
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
            }
            else
            {
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }
        }

        // ------------------------------------------------------------------ street props (human scale)

        /// <summary>Things near the player that later shake and shed dust when the giant steps.</summary>
        class StreetProps
        {
            public readonly List<Transform> shakeable = new List<Transform>();
            public readonly List<Vector3> dustPoints = new List<Vector3>();
            /// <summary>Places a pigeon may land out on the plaza (benches, planters, bollards, a bin, a low wall).</summary>
            public readonly List<Transform> perches = new List<Transform>();
            /// <summary>Places right next to the start (bollard tops, the paving, the shelter bench), where the
            /// pigeons actually land: the first quick movement startles one.</summary>
            public readonly List<Transform> nearPerches = new List<Transform>();
        }

        static StreetProps BuildStreetProps(Transform root)
        {
            var props = new StreetProps();
            Transform street = Group("Street Props", root);

            // Bus shelter on the player's left.
            Transform shelter = Group("Bus Shelter", street);
            const float sx0 = -4.7f, sx1 = -2.1f, sz0 = -0.7f, sz1 = 1.3f, roofY = 2.55f;
            foreach (float x in new[] { sx0, sx1 })
                foreach (float z in new[] { sz0, sz1 })
                    Box("Post", shelter, new Vector3(x, roofY / 2f, z), new Vector3(0.08f, roofY, 0.08f), mMetal, true);
            Box("Roof", shelter, new Vector3((sx0 + sx1) / 2f, roofY + 0.04f, (sz0 + sz1) / 2f), new Vector3(sx1 - sx0 + 0.3f, 0.08f, sz1 - sz0 + 0.4f), mMetal, true);
            Box("Back Panel", shelter, new Vector3((sx0 + sx1) / 2f, 1.3f, sz0), new Vector3(sx1 - sx0 - 0.1f, 1.9f, 0.03f), mGlass, true);
            Box("Side Panel", shelter, new Vector3(sx0, 1.3f, (sz0 + sz1) / 2f), new Vector3(0.03f, 1.9f, sz1 - sz0 - 0.1f), mGlass, true);
            Box("Bench Seat", shelter, new Vector3((sx0 + sx1) / 2f, 0.47f, sz0 + 0.3f), new Vector3(2.0f, 0.06f, 0.42f), mWood, true);
            Box("Bench Leg", shelter, new Vector3(sx0 + 0.45f, 0.22f, sz0 + 0.3f), new Vector3(0.06f, 0.44f, 0.36f), mMetal, true);
            Box("Bench Leg", shelter, new Vector3(sx1 - 0.45f, 0.22f, sz0 + 0.3f), new Vector3(0.06f, 0.44f, 0.36f), mMetal, true);
            // The timetable sign hangs from the front edge of the roof and swings on its hinge.
            Transform signPivot = Group("Sign Pivot", shelter);
            signPivot.position = new Vector3((sx0 + sx1) / 2f + 0.5f, roofY, sz1 + 0.15f);
            Box("Hanger", signPivot, signPivot.position + new Vector3(0f, -0.1f, 0f), new Vector3(0.02f, 0.2f, 0.02f), mMetal, false);
            Box("Sign", signPivot, signPivot.position + new Vector3(0f, -0.42f, 0f), new Vector3(0.9f, 0.45f, 0.04f), mBollard, false);
            props.shakeable.Add(signPivot);
            props.dustPoints.Add(new Vector3((sx0 + sx1) / 2f, roofY - 0.05f, (sz0 + sz1) / 2f));

            // Litter bin.
            Cylinder("Bin", street, new Vector3(-5.3f, 0.45f, 1.1f), 0.26f, 0.9f, Quaternion.identity, mMetal, true);

            // Bollards across the front.
            Transform bollards = Group("Bollards", street);
            foreach (float x in BollardXs)
                Cylinder("Bollard", bollards, new Vector3(x, BollardHeight / 2f, BollardZ), 0.09f, BollardHeight, Quaternion.identity, mBollard, true);

            // Street lamps: one right next to the player, then two rows down the plaza.
            Transform lamps = Group("Street Lamps", street);
            props.shakeable.Add(Lamp(lamps, new Vector3(2.6f, 0f, 1.6f), -90f));
            props.dustPoints.Add(new Vector3(2.6f - 0.9f, 5.3f, 1.6f));
            for (int k = 0; k < 5; k++)
            {
                float z = 14f + k * 26f;
                Transform left = Lamp(lamps, new Vector3(-11f, 0f, z), 90f);
                Transform right = Lamp(lamps, new Vector3(11f, 0f, z), -90f);
                if (k == 0)
                {
                    props.shakeable.Add(left);
                    props.shakeable.Add(right);
                }
            }
            BuildPlazaFurniture(street, props);

            Transform near = Group("Pigeon Perches Near Start", street);
            foreach (Vector3 p in new[]
            {
                new Vector3(-0.2f, BollardHeight, BollardZ), new Vector3(0.8f, BollardHeight, BollardZ), new Vector3(1.8f, BollardHeight, BollardZ),
                new Vector3(0.9f, 0f, 1.7f), new Vector3(-1.1f, 0f, 1.9f), new Vector3(1.6f, 0f, 0.5f), new Vector3(-1.5f, 0f, 0.6f),
                new Vector3(0.3f, 0f, 2.5f), new Vector3(1.2f, 0f, -1.3f), new Vector3(-0.9f, 0f, -1.5f),
                new Vector3(-3.0f, 0.5f, -0.4f),
            })
            {
                Transform t = Group("Perch " + (props.nearPerches.Count + 1), near);
                t.position = p;
                props.nearPerches.Add(t);
            }
            return props;
        }

        /// <summary>
        /// Benches, planters, bollards, a bin and a low wall scattered over the plaza, all human-sized. Each
        /// has a perch for the pigeon; none is close to the start, so the player has room to move.
        /// </summary>
        static void BuildPlazaFurniture(Transform street, StreetProps props)
        {
            Transform furniture = Group("Plaza Furniture", street);
            Transform perches = Group("Pigeon Perches", furniture);
            void Perch(Vector3 p)
            {
                Transform t = Group("Perch " + (props.perches.Count + 1), perches);
                t.position = p;
                props.perches.Add(t);
            }

            Perch(Bench(furniture, new Vector3(-8f, 0f, 13f), 90f));
            Perch(Bench(furniture, new Vector3(10f, 0f, 21f), -75f));
            Perch(Bench(furniture, new Vector3(2f, 0f, 47f), 180f));
            Perch(Planter(furniture, new Vector3(6f, 0f, 9f)));
            Perch(Planter(furniture, new Vector3(-13f, 0f, 27f)));
            Perch(Planter(furniture, new Vector3(16f, 0f, 34f)));
            Perch(Planter(furniture, new Vector3(5f, 0f, -9f)));
            foreach (float x in new[] { 3f, 4.4f })
                Cylinder("Bollard", furniture, new Vector3(x, BollardHeight / 2f, 19f), 0.09f, BollardHeight, Quaternion.identity, mBollard, true);
            Perch(new Vector3(4.4f, BollardHeight, 19f));
            Cylinder("Bin", furniture, new Vector3(-5f, 0.45f, 31f), 0.26f, 0.9f, Quaternion.identity, mMetal, true);
            Perch(new Vector3(-5f + 0.2f, 0.9f, 31f));
            Box("Low Wall", furniture, new Vector3(-3f, 0.28f, 40f), new Vector3(5f, 0.56f, 0.45f), mConcrete, true);
            Perch(new Vector3(-4.6f, 0.56f, 40f));
            Perch(Planter(furniture, new Vector3(-19f, 0f, 8f)));

            // More places, all round the start (behind and to the sides too) but never close to it, so the
            // player has room to move and has to watch where they walk.
            Perch(Bench(furniture, new Vector3(-24f, 0f, 22f), 90f));
            Perch(Bench(furniture, new Vector3(22f, 0f, 6f), -90f));
            Perch(Bench(furniture, new Vector3(-12f, 0f, -12f), 30f));
            Perch(Bench(furniture, new Vector3(-20f, 0f, 50f), 120f));
            Perch(Planter(furniture, new Vector3(13f, 0f, -11f)));
            Perch(Planter(furniture, new Vector3(26f, 0f, 24f)));
            Perch(Planter(furniture, new Vector3(-28f, 0f, 38f)));
            Perch(Planter(furniture, new Vector3(18f, 0f, 52f)));
            Perch(Planter(furniture, new Vector3(-6f, 0f, 58f)));
            // High up on lamp heads: it watches from above, and still shrieks if the player hurries below.
            Perch(new Vector3(-11f + 0.9f, 5.36f, 40f));
            Perch(new Vector3(11f - 0.9f, 5.36f, 66f));
            // Pecking on the paving.
            foreach (Vector3 p in new[]
            {
                new Vector3(-10f, 0f, -4f), new Vector3(15f, 0f, 2f), new Vector3(-16f, 0f, 17f),
                new Vector3(19f, 0f, 14f), new Vector3(8f, 0f, 29f), new Vector3(-1f, 0f, 24f),
                new Vector3(24f, 0f, 40f), new Vector3(-15f, 0f, 43f), new Vector3(9f, 0f, 44f),
                new Vector3(-30f, 0f, 6f), new Vector3(30f, 0f, -6f), new Vector3(2f, 0f, -14f),
            })
                Perch(p);
        }

        /// <summary>A park bench; returns the pigeon's perch on top of its backrest.</summary>
        static Vector3 Bench(Transform parent, Vector3 foot, float yaw)
        {
            Transform bench = Group("Bench", parent);
            bench.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Vector3 W(float x, float y, float z) => bench.TransformPoint(new Vector3(x, y, z));
            GameObject seat = Box("Seat", bench, W(0f, 0.46f, 0f), new Vector3(1.8f, 0.06f, 0.45f), mWood, false);
            GameObject back = Box("Backrest", bench, W(0f, 0.8f, -0.24f), new Vector3(1.8f, 0.3f, 0.05f), mWood, false);
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                GameObject leg = Box("Leg", bench, W(x, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.4f), mMetal, false);
                leg.transform.rotation = bench.rotation;
                GameObject post = Box("Post", bench, W(x, 0.66f, -0.24f), new Vector3(0.05f, 0.5f, 0.05f), mMetal, false);
                post.transform.rotation = bench.rotation;
            }
            seat.transform.rotation = back.transform.rotation = bench.rotation;
            GameObjectUtility.SetStaticEditorFlags(bench.gameObject, StaticEditorFlags.BatchingStatic);
            return W(0.4f, 0.95f, -0.24f);
        }

        /// <summary>A square concrete planter with a dead shrub; returns the pigeon's perch on its rim.</summary>
        static Vector3 Planter(Transform parent, Vector3 foot)
        {
            Transform planter = Group("Planter", parent);
            planter.position = foot;
            Box("Box", planter, foot + new Vector3(0f, 0.3f, 0f), new Vector3(1.4f, 0.6f, 1.4f), mConcrete, true);
            Box("Soil", planter, foot + new Vector3(0f, 0.59f, 0f), new Vector3(1.24f, 0.04f, 1.24f), mSoil, true);
            Transform shrub = Group("Dead Shrub", planter);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Vector3 b = foot + new Vector3(0f, 0.6f, 0f);
                Beam("Twig", shrub, b, b + new Vector3(Mathf.Cos(a) * 0.25f, 0.45f + 0.1f * (i % 2), Mathf.Sin(a) * 0.25f), 0.025f, mSoil, true, true);
            }
            return foot + new Vector3(0.62f, 0.6f, -0.62f);
        }

        /// <summary>A 5.5 m street lamp whose pivot is at its foot, so it can rock when the ground shakes.</summary>
        static Transform Lamp(Transform parent, Vector3 foot, float armYaw)
        {
            Transform pivot = Group("Lamp", parent);
            pivot.position = foot;
            pivot.rotation = Quaternion.Euler(0f, armYaw, 0f);
            const float height = 5.5f;
            Cylinder("Pole", pivot, foot + Vector3.up * (height / 2f), 0.07f, height, Quaternion.identity, mMetal, false);
            Vector3 armEnd = foot + Vector3.up * (height - 0.1f) + pivot.forward * 0.9f;
            Beam("Arm", pivot, foot + Vector3.up * (height - 0.1f), armEnd, 0.06f, mMetal, false, true);
            GameObject head = Box("Lamp Head", pivot, armEnd + Vector3.down * 0.1f, new Vector3(0.28f, 0.12f, 0.45f), mLampOn, false, false);
            head.transform.rotation = pivot.rotation;
            Quad("Halo", pivot, armEnd + Vector3.down * 0.25f, Quaternion.identity, new Vector2(1.6f, 1.6f), mHalo, false);
            return pivot;
        }

        // ------------------------------------------------------------------ the Sentinel

        static Sentinel BuildSentinel(Transform root, CityHeightField cityHeights)
        {
            Transform waypointGroup = Group("Sentinel Waypoints", root);
            var waypoints = new List<Transform>();
            for (int i = 0; i < PatrolPoints.Length; i++)
            {
                Transform wp = Group("Waypoint " + (i + 1), waypointGroup);
                wp.position = PatrolPoints[i];
                waypoints.Add(wp);
            }

            var sentinelGo = new GameObject("Sentinel");
            sentinelGo.transform.SetParent(root, false);
            Transform t = sentinelGo.transform;
            Transform model = Group("Model", t);

            // Head: a sculpted, nearly human face (see SentinelSculpt), a jaw that drops open, teeth, and
            // eyeballs that turn in their sockets.
            Transform head = Group("Head", model);
            head.localPosition = new Vector3(0f, 1.25f, 0f);
            MeshPart("Face", head, Vector3.zero, SaveMesh("Sentinel_Head", SentinelSculpt.HeadUpper()), mSkin);
            MeshPart("Upper Teeth", head, Vector3.zero, SaveMesh("Sentinel_TeethUpper", SentinelSculpt.Teeth(true)), mSkin);
            Transform jaw = Group("Jaw", head);
            jaw.localPosition = SentinelSculpt.JawPivot;
            MeshPart("Jaw", jaw, Vector3.zero, SaveMesh("Sentinel_Jaw", SentinelSculpt.Jaw()), mSkin);
            MeshPart("Lower Teeth", jaw, Vector3.zero, SaveMesh("Sentinel_TeethLower", SentinelSculpt.Teeth(false)), mSkin);

            Mesh eyeMesh = SaveMesh("Sentinel_Eyeball", SentinelSculpt.Eyeball());
            var eyes = new List<Renderer>();
            var eyeballs = new List<Transform>();
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 c = SentinelSculpt.EyeCentre;
                Transform eye = Group(side < 0 ? "Eye_L" : "Eye_R", head);
                eye.localPosition = new Vector3(c.x * side, c.y, c.z);
                GameObject ball = MeshPart("Eyeball", eye, Vector3.zero, eyeMesh, mEye);
                eyes.Add(ball.GetComponent<Renderer>());
                eyeballs.Add(eye);
            }

            // Hands rest beside the jaw; the Sentinel moves them onto the roofs at once.
            var fingerMeshes = new Mesh[5, 3];
            for (int f = 0; f < 5; f++)
                for (int seg = 0; seg < 3; seg++)
                    fingerMeshes[f, seg] = SaveMesh("Sentinel_Finger" + f + "_" + seg, SentinelSculpt.FingerSegment(f, seg));
            SentinelHand left = BuildHand("Hand_L", model, -1f, new Vector3(-0.62f, 0.78f, 0.38f), Quaternion.LookRotation(new Vector3(1f, 0f, 0.7f), Vector3.up), fingerMeshes);
            SentinelHand right = BuildHand("Hand_R", model, 1f, new Vector3(0.62f, 0.78f, 0.38f), Quaternion.LookRotation(new Vector3(-1f, 0f, 0.7f), Vector3.up), fingerMeshes);

            var sentinel = sentinelGo.AddComponent<Sentinel>();
            sentinel.model = model;
            sentinel.head = head;
            sentinel.jaw = jaw;
            sentinel.eyeballs = eyeballs.ToArray();
            sentinel.leftHand = left;
            sentinel.rightHand = right;
            sentinel.eyes = eyes.ToArray();
            sentinel.waypoints = waypoints.ToArray();
            sentinel.baseHeight = SentinelBaseHeight;
            sentinel.patrolHeightMultiplier = PatrolMultiplier;
            sentinel.finalHeightMultiplier = FinalMultiplier;
            sentinel.headHalfHeight = (SentinelSculpt.HeadTop - SentinelSculpt.HeadBottom) / 2f;
            sentinel.city = cityHeights;
            left.relaxedCurl = right.relaxedCurl = 0.04f; // hands rest nearly flat on the roofs

            t.position = PatrolPoints[0];
            t.rotation = Quaternion.LookRotation((PatrolPoints[1] - PatrolPoints[0]).normalized, Vector3.up);
            t.localScale = Vector3.one * (DefaultPlayerHeight * PatrolMultiplier / SentinelBaseHeight);
            return sentinel;
        }

        /// <summary>
        /// A hand in model units: a sculpted palm (fingers along +Y, palm facing +Z), four three-joint fingers
        /// and a thumb. 'side' is -1 for the left hand and +1 for the right; the thumb is on the correct side
        /// for that hand.
        /// </summary>
        static SentinelHand BuildHand(string name, Transform parent, float side, Vector3 localPosition, Quaternion localRotation, Mesh[,] fingerMeshes)
        {
            Transform hand = Group(name, parent);
            hand.SetLocalPositionAndRotation(localPosition, localRotation);
            MeshPart("Palm", hand, Vector3.zero, SaveMesh(side < 0 ? "Sentinel_Palm_L" : "Sentinel_Palm_R", SentinelSculpt.Palm(side)), mSkin);

            float thumb = SentinelSculpt.ThumbSide(side);
            var bases = new Transform[5];
            var mids = new Transform[5];
            var tips = new Transform[5];
            for (int f = 0; f < 5; f++)
            {
                Vector3 basePosition;
                Quaternion baseRotation;
                if (f < 4)
                {
                    float x = SentinelSculpt.FingerX[f] * thumb;
                    basePosition = new Vector3(x, SentinelSculpt.KnuckleY, -0.005f);
                    baseRotation = Quaternion.Euler(0f, 0f, -x * 40f); // fingers fan out a little
                }
                else
                {
                    Vector3 b = SentinelSculpt.ThumbBase;
                    basePosition = new Vector3(b.x * thumb, b.y, b.z);
                    // Splayed out to the side and twisted so it curls in across the palm.
                    baseRotation = Quaternion.AngleAxis(-SentinelSculpt.ThumbSplay * thumb, Vector3.forward) * Quaternion.AngleAxis(-40f * thumb, Vector3.up);
                }
                string label = f < 4 ? new[] { "Index", "Middle", "Ring", "Little" }[f] : "Thumb";
                Transform b0 = Group(label, hand);
                b0.SetLocalPositionAndRotation(basePosition, baseRotation);
                MeshPart("Segment", b0, Vector3.zero, fingerMeshes[f, 0], mSkin);
                Transform b1 = Group("Middle Joint", b0);
                b1.localPosition = new Vector3(0f, SentinelSculpt.SegmentLength(f, 0), 0f);
                MeshPart("Segment", b1, Vector3.zero, fingerMeshes[f, 1], mSkin);
                Transform b2 = Group("Tip Joint", b1);
                b2.localPosition = new Vector3(0f, SentinelSculpt.SegmentLength(f, 1), 0f);
                MeshPart("Segment", b2, Vector3.zero, fingerMeshes[f, 2], mSkin);
                bases[f] = b0;
                mids[f] = b1;
                tips[f] = b2;
            }

            var h = hand.gameObject.AddComponent<SentinelHand>();
            h.baseJoints = bases;
            h.midJoints = mids;
            h.tipJoints = tips;
            return h;
        }

        /// <summary>A mesh renderer child with no shadows (the sun casts none in this level).</summary>
        static GameObject MeshPart(string name, Transform parent, Vector3 localPosition, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        // ------------------------------------------------------------------ lighting, sky, logic, player

        static void BuildLighting(Transform root)
        {
            Transform lighting = Group("Lighting", root);
            Light sun = NewLight("Sun", lighting, new Vector3(0f, 50f, 0f), LightType.Directional, SunColor, 1.1f, 0f);
            sun.transform.rotation = Quaternion.LookRotation(-SunDir);
            // No real-time shadows: at this low angle the mobile shadow map stripes every surface, and it saves a pass.
            sun.shadows = LightShadows.None;
            RenderSettings.sun = sun;
        }

        static void ApplyEnvironment()
        {
            RenderSettings.skybox = mSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.2f, 0.22f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.27f, 0.29f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.085f, 0.1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0032f; // the giant floats ~300 m away: hazy, but its silhouette must read
            RenderSettings.fogColor = FogColor;

            // A tiny flat cubemap for reflections, so nothing has to be baked.
            string path = TexDir + "/EnvReflection.asset";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null)
            {
                cube = new Cubemap(16, TextureFormat.RGBA32, false);
                AssetDatabase.CreateAsset(cube, path);
            }
            FillFace(cube, CubemapFace.PositiveY, new Color(0.12f, 0.13f, 0.22f));
            FillFace(cube, CubemapFace.NegativeY, new Color(0.08f, 0.075f, 0.09f));
            var side = new Color(0.3f, 0.24f, 0.27f);
            FillFace(cube, CubemapFace.PositiveX, side);
            FillFace(cube, CubemapFace.NegativeX, side);
            FillFace(cube, CubemapFace.PositiveZ, side * 1.3f);
            FillFace(cube, CubemapFace.NegativeZ, side * 0.7f);
            cube.Apply();
            EditorUtility.SetDirty(cube);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1f;
        }

        static void FillFace(Cubemap cube, CubemapFace face, Color color)
        {
            var pixels = new Color[cube.width * cube.width];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            cube.SetPixels(pixels, face);
        }

        static MegalophobiaLevel BuildLogic(Transform root, Sentinel sentinel, StreetProps props)
        {
            Transform logic = Group("Level Logic", root);
            var level = logic.gameObject.AddComponent<MegalophobiaLevel>();
            var fader = logic.gameObject.AddComponent<ScreenFader>(); // reused from the Acrophobia level
            fader.fadeMaterial = mFade;
            var detector = logic.gameObject.AddComponent<MotionDetector>();
            var debug = logic.gameObject.AddComponent<DesktopMotionDebug>();
            debug.detector = detector;
            var locomotion = logic.gameObject.AddComponent<StickLocomotion>();
            locomotion.boundsMin = WalkMin;
            locomotion.boundsMax = WalkMax;
            var wall = logic.gameObject.AddComponent<PlayAreaWall>();
            wall.min = WalkMin;
            wall.max = WalkMax;

            Transform start = Group("Start Point", logic);
            start.SetPositionAndRotation(Vector3.zero, Quaternion.identity);


            level.startPoint = start;
            level.sentinel = sentinel;
            sentinel.orbitCentre = start; // it prowls round the player
            level.detector = detector;
            level.fader = fader;
            level.locomotion = locomotion;
            level.wall = wall;
            return level;
        }

        static void BuildPlayer(Scene scene)
        {
            var player = new GameObject(PlayerName);
            SceneManager.MoveGameObjectToScene(player, scene);
            player.AddComponent<DesktopWalkRig>(); // reused from the Acrophobia level

            GameObject rigPrefab = FindPackagePrefab("OVRCameraRig");
            GameObject rigGo;
            if (rigPrefab != null)
            {
                rigGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, player.transform);
            }
            else
            {
                Debug.LogWarning(LogTag + "OVRCameraRig prefab not found in the Meta XR SDK; building the rig from components.");
                rigGo = new GameObject("OVRCameraRig");
                rigGo.transform.SetParent(player.transform, false);
                rigGo.AddComponent<OVRCameraRig>();
                rigGo.AddComponent<OVRManager>();
            }
            var rig = rigGo.GetComponent<OVRCameraRig>();
            rig.EnsureGameObjectIntegrity();

            // Floor-level tracking: the player's real height is their height in the level.
            var manager = rigGo.GetComponentInChildren<OVRManager>(true);
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                SerializedProperty origin = so.FindProperty("_trackingOriginType");
                if (origin != null && origin.propertyType == SerializedPropertyType.Enum)
                {
                    int index = System.Array.IndexOf(origin.enumNames, "FloorLevel");
                    if (index >= 0) origin.enumValueIndex = index;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            foreach (Camera cam in rigGo.GetComponentsInChildren<Camera>(true))
            {
                cam.nearClipPlane = 0.05f; // the giant's hands come very close at the end
                cam.farClipPlane = 3000f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(cam);
            }

            GameObject controllerPrefab = FindPackagePrefab("OVRControllerPrefab");
            if (controllerPrefab != null)
            {
                AddController(controllerPrefab, rig.leftControllerAnchor, "LTouch");
                AddController(controllerPrefab, rig.rightControllerAnchor, "RTouch");
            }
            else
            {
                Debug.LogWarning(LogTag + "OVRControllerPrefab not found; the player will have no visible controllers.");
            }
        }

        static void AddController(GameObject prefab, Transform anchor, string side)
        {
            if (anchor == null || anchor.GetComponentInChildren<Renderer>(true) != null) return;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            Component helper = model.GetComponent("OVRControllerHelper");
            if (helper == null) return;
            var so = new SerializedObject(helper);
            SerializedProperty controller = so.FindProperty("m_controller");
            if (controller == null || controller.propertyType != SerializedPropertyType.Enum) return;
            int index = System.Array.IndexOf(controller.enumNames, side);
            if (index < 0) return;
            controller.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject FindPackagePrefab(string name)
        {
            var direct = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/" + name + ".prefab");
            if (direct != null) return direct;
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Packages" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        // ------------------------------------------------------------------ textures, meshes, materials

        static void CreateTextures()
        {
            tSoft = SaveTexture("SoftBlob", MakeTexture(64, 64, true, (x, y) =>
            {
                float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }));
            // Paving slabs: one texture tile = 2 x 2 slabs of 1 m.
            tPaving = SaveTexture("Paving", MakeTexture(128, 128, false, (x, y) =>
            {
                float u = x / 128f, v = y / 128f;
                float n = Mathf.PerlinNoise(u * 9f, v * 9f) * 0.6f + Mathf.PerlinNoise(u * 40f, v * 40f) * 0.4f;
                float g = Mathf.Lerp(0.62f, 0.86f, n);
                int sx = x / 64, sy = y / 64;
                g *= 0.94f + 0.06f * ((sx * 7 + sy * 3) % 3) / 2f; // slabs differ slightly in tone
                bool joint = x % 64 < 2 || y % 64 < 2;
                if (joint) g *= 0.45f;
                return new Color(g, g * 0.98f, g * 0.97f, 1f);
            }));
        }

        delegate Color PixelFunc(int x, int y);

        static Texture2D MakeTexture(int width, int height, bool alpha, PixelFunc pixel)
        {
            var tex = new Texture2D(width, height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel(x, y);
            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            return tex;
        }

        static Texture2D SaveTexture(string name, Texture2D tex)
        {
            string path = TexDir + "/" + name + ".asset";
            tex.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(tex, existing);
                Object.DestroyImmediate(tex);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = MeshDir + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void CreateMaterials()
        {
            mSky = Custom("Sky_OvercastDusk", "Outlastaphobia/Dusk Sky");
            mSky.SetColor("_ZenithColor", new Color(0.03f, 0.04f, 0.09f));
            mSky.SetColor("_MidColor", new Color(0.15f, 0.14f, 0.23f));
            mSky.SetColor("_HorizonColor", new Color(0.62f, 0.36f, 0.3f));
            mSky.SetColor("_GroundColor", FogColor);
            mSky.SetVector("_SunDir", SunDir);
            mSky.SetColor("_SunColor", new Color(1f, 0.6f, 0.38f));
            mSky.SetFloat("_SunSize", 0.03f);
            mSky.SetColor("_CloudColor", new Color(0.33f, 0.24f, 0.29f));
            mSky.SetFloat("_CloudAmount", 0.75f);
            mSky.SetFloat("_StarBrightness", 0.35f);

            // Windows sized for giants: 7 m wide cells, 8 m floors. Few lit: the city is nearly deserted.
            mCity = Custom("City_GiantBuildings", "Outlastaphobia/City Building");
            mCity.SetVector("_WindowSize", new Vector4(7f, 8f, 0, 0));
            mCity.SetVector("_WindowFill", new Vector4(0.55f, 0.55f, 0, 0));
            mCity.SetFloat("_LitFraction", 0.1f);
            mCity.SetFloat("_LightBoost", 1.0f);
            mCity.SetColor("_RoofColor", new Color(0.05f, 0.05f, 0.06f));
            SetSun(mCity);

            mGround = Custom("City_Streets", "Outlastaphobia/Megalophobia City Ground");
            mGround.SetFloat("_BlockSize", BlockSize);
            mGround.SetFloat("_StreetWidth", StreetWidth);
            mGround.SetVector("_GridOffset", new Vector4(BlockSize / 2f, CityBlockZOffset + BlockSize / 2f, 0, 0));
            mGround.SetFloat("_CarDensity", 0f); // no traffic: nobody else is out
            mGround.SetVector("_SiteRect", new Vector4(0f, (PlazaNearZ + PlazaFarZ) / 2f, PlazaHalfX, (PlazaFarZ - PlazaNearZ) / 2f));
            mGround.SetColor("_SiteColor", new Color(0.1f, 0.1f, 0.11f));

            mPaving = Lit("Plaza_Paving", new Color(0.55f, 0.54f, 0.56f), 0.18f, 0f, null, tPaving);
            mPaving.SetTextureScale("_BaseMap", new Vector2((PlazaHalfX * 2f + 24f) / 2f, (PlazaFarZ - PlazaNearZ + 4f) / 2f));

            // The giant's skin, teeth and eyes: colour is painted into the sculpted meshes; this shader lights
            // them like waxy skin, backlit by the low sun. The eyes are wet and shiny; their irises glow when
            // it is alert (the Sentinel sets _EmissionColor per eye).
            mSkin = GiantSkin("Sentinel_Skin", 14f, 0.1f, 0.5f);
            mEye = GiantSkin("Sentinel_Eye", 110f, 1.3f, 0.25f);
            mEye.SetColor("_EmissionColor", new Color(0.35f, 0.33f, 0.28f) * 0.25f);
            mPupil = Lit("Sentinel_Pupil", new Color(0.02f, 0.02f, 0.02f), 0.8f);

            mMetal = Lit("Street_Metal", new Color(0.16f, 0.17f, 0.18f), 0.45f, 0.4f);
            mGlass = Lit("Shelter_Glass", new Color(0.16f, 0.2f, 0.24f), 0.9f, 0.1f);
            mWood = Lit("Bench_Wood", new Color(0.42f, 0.3f, 0.2f), 0.2f);
            mBollard = Lit("Bollard_Paint", new Color(0.72f, 0.62f, 0.2f), 0.3f);
            mConcrete = Lit("Plaza_Concrete", new Color(0.52f, 0.51f, 0.5f), 0.1f);
            mSoil = Lit("Planter_Soil", new Color(0.2f, 0.16f, 0.13f), 0.05f);
            mLampOn = Lit("Lamp_On", new Color(1f, 0.92f, 0.78f), 0.2f, 0f, new Color(1.6f, 1.3f, 0.9f));
            mHalo = Sprite("Sprite_LampHalo", tSoft, new Color(1f, 0.8f, 0.55f, 0.45f), true, true);

            mFade = Custom("Overlay_Fade", "Outlastaphobia/Overlay Color");
            mFade.SetColor("_Color", new Color(0, 0, 0, 0));
            mFade.renderQueue = 4000;
            mBackdrop = Custom("Overlay_MessageBackdrop", "Outlastaphobia/Overlay Color");
            mBackdrop.SetColor("_Color", new Color(0.02f, 0.02f, 0.04f, 0.8f));
            mBackdrop.renderQueue = 4003;

            string textPath = MatDir + "/Text_Overlay.mat";
            Material fontMaterial = TMP_Settings.defaultFontAsset.material;
            mTextOverlay = AssetDatabase.LoadAssetAtPath<Material>(textPath);
            if (mTextOverlay == null)
            {
                mTextOverlay = new Material(fontMaterial);
                AssetDatabase.CreateAsset(mTextOverlay, textPath);
            }
            else
            {
                mTextOverlay.CopyPropertiesFromMaterial(fontMaterial);
            }
            mTextOverlay.shader = Shader.Find("TextMeshPro/Distance Field Overlay");
            mTextOverlay.renderQueue = 4004;
            // No panel behind the text: a dark outline and a soft shadow keep it readable over the sky.
            mTextOverlay.EnableKeyword("OUTLINE_ON");
            mTextOverlay.SetFloat("_OutlineWidth", 0.28f);
            mTextOverlay.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0.95f));
            mTextOverlay.SetFloat("_FaceDilate", 0.12f);
            mTextOverlay.EnableKeyword("UNDERLAY_ON");
            mTextOverlay.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.7f));
            mTextOverlay.SetFloat("_UnderlaySoftness", 0.6f);
            mTextOverlay.SetFloat("_UnderlayDilate", 0.4f);
            EditorUtility.SetDirty(mTextOverlay);
        }

        static Material GiantSkin(string name, float gloss, float sheen, float wrap)
        {
            Material m = Custom(name, "Outlastaphobia/Giant Skin");
            SetSun(m);
            m.SetColor("_Tint", Color.white);
            m.SetColor("_AmbientColor", new Color(0.24f, 0.24f, 0.33f));
            m.SetColor("_GroundAmbient", new Color(0.17f, 0.13f, 0.13f));
            m.SetVector("_FillDir", new Vector4(-0.2f, 0.55f, -1f, 0f)); // from the sky over the player
            m.SetColor("_FillColor", new Color(0.36f, 0.35f, 0.42f));
            m.SetFloat("_Wrap", wrap);
            m.SetColor("_ScatterColor", new Color(0.8f, 0.28f, 0.22f));
            m.SetColor("_RimColor", new Color(1f, 0.6f, 0.45f));
            m.SetFloat("_RimPower", 3.5f);
            m.SetFloat("_Gloss", gloss);
            m.SetFloat("_SpecStrength", sheen);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.shaderKeywords = new string[0];
            return m;
        }

        static void SetSun(Material m)
        {
            m.SetVector("_SunDir", SunDir);
            m.SetColor("_SunColor", SunColor);
            m.SetColor("_AmbientColor", AmbientShader);
        }

        static Material Sprite(string name, Texture2D texture, Color color, bool additive, bool billboard)
        {
            Material m = Custom(name, "Outlastaphobia/Soft Sprite");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_Color", color);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.SetFloat("_Billboard", billboard ? 1f : 0f);
            m.SetVector("_Blink", new Vector4(0f, 0.5f, 0f, 0f));
            return m;
        }

        static Material Custom(string name, string shaderName)
        {
            string path = MatDir + "/" + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) Debug.LogError(LogTag + "Shader not found: " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null, Texture texture = null)
        {
            Material m = Custom(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BaseMap", texture);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            return m;
        }

        // ------------------------------------------------------------------ small building blocks
        // (Same idea as the Acrophobia builder's helpers, which are private to it.)

        static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>A cube with no collider. 'centre' is a world position.</summary>
        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material material, bool isStatic, bool shadows = true)
        {
            GameObject go = Primitive(PrimitiveType.Cube, name, parent);
            go.transform.position = centre;
            go.transform.localScale = size;
            Finish(go, material, isStatic, shadows);
            return go;
        }

        /// <summary>A cube with no collider, placed in the parent's local space.</summary>
        static GameObject LocalBox(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
        {
            GameObject go = Primitive(PrimitiveType.Cube, name, parent);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            Finish(go, material, false, true);
            return go;
        }

        static GameObject Sphere(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
        {
            GameObject go = Primitive(PrimitiveType.Sphere, name, parent);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            Finish(go, material, false, true);
            return go;
        }

        /// <summary>A capsule along the parent's local Y. 'length' includes the rounded ends.</summary>
        static GameObject Capsule(string name, Transform parent, Vector3 localCentre, float thickness, float length, Material material)
        {
            GameObject go = Primitive(PrimitiveType.Capsule, name, parent);
            go.transform.localPosition = localCentre;
            go.transform.localScale = new Vector3(thickness, length / 2f, thickness);
            Finish(go, material, false, true);
            return go;
        }

        static GameObject Beam(string name, Transform parent, Vector3 a, Vector3 b, float thickness, Material material, bool isStatic, bool shadows)
        {
            GameObject go = Box(name, parent, (a + b) / 2f, new Vector3(thickness, thickness, Vector3.Distance(a, b)), material, false, shadows);
            go.transform.rotation = Quaternion.LookRotation(b - a);
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Cylinder(string name, Transform parent, Vector3 centre, float radius, float height, Quaternion rotation, Material material, bool isStatic, bool shadows = true)
        {
            GameObject go = Primitive(PrimitiveType.Cylinder, name, parent); // 2 m tall, 1 m wide
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            Finish(go, material, isStatic, shadows);
            return go;
        }

        /// <summary>A flat quad. With an identity rotation it stands upright, facing -Z. No shadows.</summary>
        static GameObject Quad(string name, Transform parent, Vector3 centre, Quaternion rotation, Vector2 size, Material material, bool isStatic)
        {
            GameObject go = Primitive(PrimitiveType.Quad, name, parent);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Finish(go, material, isStatic, false);
            go.GetComponent<Renderer>().receiveShadows = false;
            return go;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            return go;
        }

        static void Finish(GameObject go, Material material, bool isStatic, bool shadows)
        {
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static TextMeshPro Text(string name, Transform parent, Vector3 position, Quaternion rotation, Vector2 size, string text, Color color, float maxFontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = size;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = maxFontSize;
            tmp.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return tmp;
        }

        static Light NewLight(string name, Transform parent, Vector3 position, LightType type, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            if (type != LightType.Directional) light.range = range;
            return light;
        }

        /// <summary>An AudioSource. spatialBlend 0 = plays in the head, 1 = comes from its position.</summary>
        static AudioSource Source(string name, Transform parent, Vector3 position, AudioClip clip, bool loop, float spatialBlend, float minDistance, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            source.dopplerLevel = 0f;
            if (spatialBlend > 0f)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = minDistance;
                source.maxDistance = Mathf.Max(minDistance + 1f, maxDistance);
            }
            return source;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
