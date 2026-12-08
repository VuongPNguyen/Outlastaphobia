// Outlastaphobia - Level 1: Acrophobia. Scene generator.
// Menu: Tools > Outlastaphobia > Acrophobia > Build Acrophobia Level
//
// Builds the whole level into Assets/Scenes/Acrophobia.unity under one "Acrophobia_Level" root
// (plus an "Acrophobia_Player" test rig). Rebuilding replaces only those two objects.
// Generated assets (materials, textures, meshes, sounds) go in Assets/Scenes/Acrophobia/.
//
// The setting: a construction hoist climbs the outside of an unfinished tower. At level 57 the
// landing bridge is missing; a single scaffold plank crosses the gap to the top slab, where a
// warning beacon marks the goal. The geometry is built from primitives; the sky, building fronts, road,
// concrete, steel and timber are CC0 photo textures in Assets/Acrophobia/Art (see CREDITS.md there).

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Acrophobia.EditorTools
{
    public static class AcrophobiaLevelBuilder
    {
        const string ScenePath = "Assets/Scenes/Acrophobia.unity";
        const string RootName = "Acrophobia_Level";
        const string PlayerName = "Acrophobia_Player";
        const string AssetDir = "Assets/Scenes/Acrophobia";
        const string MatDir = AssetDir + "/Materials";
        const string TexDir = AssetDir + "/Textures";
        const string MeshDir = AssetDir + "/Meshes";
        const string AudioDir = AssetDir + "/Audio";
        const string ArtDir = "Assets/Acrophobia/Art";

        // ---- Layout, in metres. Origin = where the player stands in the hoist; +Z = along the plank. ----
        // The plank is longer than most rooms. Players cross it with the thumbstick or by walking in place
        // (Assets/Interaction), and can really walk the first RoomWalk metres of it.
        const float PlankLength = 6.0f;      // the open gap to cross
        const float PlankWidth = 0.30f;
        const float PlankThickness = 0.05f;
        const float RoomWalk = 3.05f;        // clear floor the glowing path asks for at the start
        const float PlankOverlap = 0.14f;    // how far the plank rests on each side
        const float HeadTolerance = 0.18f;   // how far the head may stray past the plank's edge before falling
        const float GoalInset = 0.30f;       // how far onto the slab counts as "arrived"

        const float CageHalfWidth = 0.65f;
        const float CageBack = -0.60f;
        const float CageFront = 0.45f;
        const float CageHeight = 2.30f;
        const float SillDepth = 0.15f;

        const float Height = 200f;           // the street is this far below
        const float FloorSpacing = 3.5f;
        const float TowerWidth = 24f;
        const float TowerDepth = 20f;
        const float ShroudTravel = 42f;

        // City grid (must match the City Ground material).
        const float BlockSize = 60f;
        const float StreetWidth = 14f;
        const float Sidewalk = 3.2f;
        const int CityNear = 6;              // blocks out to here are fully built up
        const int CityFar = 16;              // beyond that the city thins out, and ends here (in the haze)
        const float ShadowArea = 1440f;      // side of the square around the site that gets baked shadows
        const int ShadowResolution = 2048;
        static readonly Vector2 SiteCentre = new Vector2(0f, 10f);

        static float PlankZ0 => CageFront + SillDepth;                  // hoist edge of the gap
        static float PlankZ1 => PlankZ0 + PlankLength;                  // tower edge of the gap
        static float RequiredWalk => Mathf.Min(PlankZ1 + GoalInset + 0.15f, RoomWalk); // real floor in front of the player
        static float CageCentreZ => (CageBack + CageFront) * 0.5f;
        static float CageDepth => CageFront - CageBack;

        // Daylight. The sun stands as high as it does in the sky photo, and the photo is turned so that
        // its sun is behind the player's right shoulder: that lights the tower and every wall ahead.
        const float SunElevation = 47.9f;    // degrees, measured in the sky photo
        const float SkySunU = 0.5952f;       // where the sun is across the sky photo, 0..1
        static readonly Vector3 SunDir = SunDirection(0.82f, -0.57f); // towards the sun
        static readonly Color SunColor = new Color(1f, 0.96f, 0.88f);
        static readonly Color AmbientSky = new Color(0.50f, 0.58f, 0.72f);
        static readonly Color AmbientGround = new Color(0.32f, 0.31f, 0.30f);
        static readonly Color AmbientShader = new Color(0.46f, 0.50f, 0.58f);
        static readonly Color FogColor = new Color(0.71f, 0.73f, 0.80f); // the sky photo's colour at the horizon
        static float SkyRotation => Mathf.Repeat(SkySunU - 0.5f - Mathf.Atan2(SunDir.x, SunDir.z) / (2f * Mathf.PI), 1f);

        static Vector3 SunDirection(float x, float z)
        {
            float elevation = SunElevation * Mathf.Deg2Rad;
            Vector2 flat = new Vector2(x, z).normalized * Mathf.Cos(elevation);
            return new Vector3(flat.x, Mathf.Sin(elevation), flat.y);
        }

        // Lit materials
        static Material mSteelYellow, mSteelDark, mSheet, mPlate, mMast, mConcrete, mInterior, mWood, mHazard, mPaintYellow,
            mPaintGreen, mLampOn, mBeaconLamp, mShroud, mPlywood, mBag, mBucket, mBird, mBlack, mButtonGreen, mButtonRed, mSignWhite, mRope;
        // Custom-shader materials
        static Material mSky, mRoof, mSteel, mGround, mMeshSide, mMeshBack, mMeshGate, mFence, mTruss, mCraneMast, mCraneJib,
            mFlag, mTarp, mTape, mMist, mStreak, mSpeck, mBeam, mHaloBeacon,
            mFade, mBackdrop, mGuidePath, mGuideRing, mTextOverlay;
        static Material[] mFacades;

        // Generated textures
        static Texture2D tHazard, tShroud, tSoft, tStreak, tBeam, tShadow, tBlocks;
        // Photo textures
        static Texture2D tSky, tRoad, tPave, tPaveNormal, tBoard, tBoardNormal, tPlate, tPlateNormal, tSteel, tSteelNormal;
        static Texture2D[] tFacades;
        static Mesh plankMesh, clothMesh;
        static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();
        static FallingDebris builtDebris;

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Outlastaphobia/Acrophobia/Build Acrophobia Level")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Acrophobia", "Exit Play mode before building the level.", "OK");
                return;
            }
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("Acrophobia",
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
                !EditorUtility.DisplayDialog("Acrophobia",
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

            Dictionary<string, AudioClip> clips = AcrophobiaAudioSynth.EnsureClips(AudioDir, false);
            if (!CreateTextures()) return;
            CreateMeshes();
            Mesh cityMesh = CreateCity();   // also bakes the shadow and block textures the materials use
            CreateMaterials();
            DeleteObsoleteAssets();

            Transform root = new GameObject(RootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            HoistElevator hoist = BuildHoist(root, clips);
            PlankSway plank = BuildPlank(root, clips);
            BuildTower(root, clips);
            GoalBeacon beacon = BuildGoal(root);
            BuildCity(root, cityMesh);
            BuildLighting(root);
            ParticleSystem streaks;
            BirdFlock birds = BuildAtmosphere(root, clips, out streaks);
            HeightAmbience ambience = BuildAudio(root, clips, streaks);
            BuildLogic(root, hoist, plank, ambience, beacon, birds);
            BuildPlayer(scene);

            ApplyEnvironment();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Acrophobia] Level built into " + ScenePath + " (assets in " + AssetDir + "). Press Play to try it.");
        }

        [MenuItem("Tools/Outlastaphobia/Acrophobia/Regenerate Sounds")]
        public static void RegenerateSounds()
        {
            EnsureFolder(AudioDir);
            AcrophobiaAudioSynth.EnsureClips(AudioDir, true);
            Debug.Log("[Acrophobia] Sounds regenerated in " + AudioDir + ".");
        }

        [MenuItem("Tools/Outlastaphobia/Acrophobia/Add Level To Build Settings")]
        public static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath)
                {
                    Debug.Log("[Acrophobia] " + ScenePath + " is already in the build's scene list.");
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Acrophobia] Added " + ScenePath + " to the build's scene list.");
        }

        static GameObject FindRootObject(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        // ------------------------------------------------------------------ hoist

        static HoistElevator BuildHoist(Transform root, Dictionary<string, AudioClip> clips)
        {
            Transform hoistRoot = Group("Hoist", root);
            Transform cage = Group("Cage", hoistRoot);            // trembles during the ride, so not static
            Transform gate = Group("Gate", hoistRoot);
            Transform shroud = Group("Shroud", hoistRoot);
            Transform fixedParts = Group("Rails And Sill", hoistRoot);
            Transform mast = Group("Mast", hoistRoot);

            float w = CageHalfWidth, zb = CageBack, zf = CageFront, h = CageHeight;
            float zc = CageCentreZ, depth = CageDepth;

            // Floor and roof.
            TexBox("Floor Plate", cage, new Vector3(0, -0.03f, zc + 0.015f), new Vector3(2 * w + 0.12f, 0.06f, depth + 0.09f), mPlate, false, 0.8f);
            Box("Floor Edge Left", cage, new Vector3(-w + 0.06f, 0.002f, zc), new Vector3(0.08f, 0.004f, depth - 0.1f), mHazard, false, false);
            Box("Floor Edge Right", cage, new Vector3(w - 0.06f, 0.002f, zc), new Vector3(0.08f, 0.004f, depth - 0.1f), mHazard, false, false);
            Box("Roof", cage, new Vector3(0, h + 0.03f, zc - 0.03f), new Vector3(2 * w + 0.12f, 0.06f, depth), mSheet, false);

            // Frame.
            foreach (float sx in new[] { -1f, 1f })
            {
                Box("Post Back", cage, new Vector3(sx * w, h / 2, zb), new Vector3(0.06f, h, 0.06f), mSteelYellow, false);
                Box("Post Front", cage, new Vector3(sx * w, h / 2, zf - 0.06f), new Vector3(0.06f, h, 0.06f), mSteelYellow, false);
                Box("Top Rail", cage, new Vector3(sx * w, h - 0.03f, zc), new Vector3(0.05f, 0.06f, depth), mSteelYellow, false);

                // Solid kick plate below, mesh above, with a hand rail between them.
                Box("Kick Plate", cage, new Vector3(sx * w, 0.45f, zc), new Vector3(0.02f, 0.9f, depth - 0.06f), mSheet, false);
                Box("Hand Rail", cage, new Vector3(sx * (w - 0.045f), 1.0f, zc), new Vector3(0.035f, 0.035f, depth - 0.12f), mSteelYellow, false);
                Quad("Mesh Panel", cage, new Vector3(sx * w, 0.9f + (h - 0.9f) / 2, zc), Quaternion.LookRotation(Vector3.right * sx),
                    new Vector2(depth - 0.06f, h - 0.9f), mMeshSide, false);
            }
            Box("Top Rail Back", cage, new Vector3(0, h - 0.03f, zb), new Vector3(2 * w, 0.06f, 0.05f), mSteelYellow, false);
            Box("Kick Plate Back", cage, new Vector3(0, 0.45f, zb), new Vector3(2 * w - 0.06f, 0.9f, 0.02f), mSheet, false);
            Box("Hand Rail Back", cage, new Vector3(0, 1.0f, zb + 0.045f), new Vector3(2 * w - 0.12f, 0.035f, 0.035f), mSteelYellow, false);
            Quad("Mesh Panel Back", cage, new Vector3(0, 0.9f + (h - 0.9f) / 2, zb), Quaternion.LookRotation(Vector3.back),
                new Vector2(2 * w - 0.06f, h - 0.9f), mMeshBack, false);
            Text("Load Sign", cage, new Vector3(0, 0.62f, zb + 0.012f), Quaternion.LookRotation(Vector3.back), new Vector2(1.16f, 0.1f),
                "HOIST 2 - MAX 2 PERSONS", new Color(0.12f, 0.12f, 0.12f), 0.6f).textWrappingMode = TextWrappingModes.NoWrap;

            // Header above the gate.
            Box("Header", cage, new Vector3(0, h - 0.1f, zf - 0.06f), new Vector3(2 * w, 0.2f, 0.05f), mSteelYellow, false);

            // Ceiling lamp.
            Box("Ceiling Lamp", cage, new Vector3(0, h - 0.015f, zc), new Vector3(0.5f, 0.03f, 0.16f), mLampOn, false, false);
            Light lamp = NewLight("Cage Light", cage, new Vector3(0, h - 0.25f, zc), LightType.Point, new Color(1f, 0.9f, 0.74f), 0.6f, 3.2f);
            lamp.shadows = LightShadows.None;

            // Control box with two buttons (decoration).
            Box("Control Box", cage, new Vector3(w - 0.05f, 1.3f, zf - 0.3f), new Vector3(0.06f, 0.3f, 0.2f), mSteelDark, false);
            Box("Button Up", cage, new Vector3(w - 0.085f, 1.37f, zf - 0.3f), new Vector3(0.012f, 0.05f, 0.05f), mButtonGreen, false, false);
            Box("Button Stop", cage, new Vector3(w - 0.085f, 1.24f, zf - 0.3f), new Vector3(0.012f, 0.05f, 0.05f), mButtonRed, false, false);

            // Guide brackets that hold the cage to the mast.
            Box("Guide Bracket Low", cage, new Vector3(-(w + 0.11f), 0.3f, zc), new Vector3(0.2f, 0.08f, 0.3f), mSteelDark, false);
            Box("Guide Bracket High", cage, new Vector3(-(w + 0.11f), 2.0f, zc), new Vector3(0.2f, 0.08f, 0.3f), mSteelDark, false);

            // Gate: a ribbed sheet that slides straight up along two rails. A mesh window at eye height lets the
            // player watch the shaft slide past during the ride, and the level counter sits just above it.
            float gateWidth = 2 * w - 0.08f;
            const float gateHeight = 2.1f, windowBottom = 1.45f, windowTop = 1.82f, windowHalf = 0.42f;
            float windowMid = (windowBottom + windowTop) / 2, windowHeight = windowTop - windowBottom;
            float sideWidth = gateWidth / 2 - windowHalf;
            Box("Gate Lower Panel", gate, new Vector3(0, windowBottom / 2, zf), new Vector3(gateWidth, windowBottom, 0.025f), mSheet, false);
            Box("Gate Upper Panel", gate, new Vector3(0, (windowTop + gateHeight) / 2, zf), new Vector3(gateWidth, gateHeight - windowTop, 0.025f), mSheet, false);
            foreach (float sx in new[] { -1f, 1f })
                Box("Gate Window Side", gate, new Vector3(sx * (windowHalf + sideWidth / 2), windowMid, zf), new Vector3(sideWidth, windowHeight, 0.025f), mSheet, false);
            Quad("Gate Window Mesh", gate, new Vector3(0, windowMid, zf), Quaternion.identity, new Vector2(2 * windowHalf, windowHeight), mMeshGate, false);
            Box("Gate Window Frame", gate, new Vector3(0, windowBottom - 0.015f, zf - 0.016f), new Vector3(2 * windowHalf + 0.06f, 0.03f, 0.012f), mSteelDark, false, false);
            Box("Gate Window Frame", gate, new Vector3(0, windowTop + 0.015f, zf - 0.016f), new Vector3(2 * windowHalf + 0.06f, 0.03f, 0.012f), mSteelDark, false, false);
            for (int i = 1; i <= 3; i++)
                Box("Gate Rib", gate, new Vector3(0, i * 0.3f, zf - 0.016f), new Vector3(gateWidth, 0.03f, 0.012f), mSteelDark, false, false);
            Box("Gate Hazard Band", gate, new Vector3(0, 0.14f, zf - 0.0145f), new Vector3(gateWidth - 0.02f, 0.2f, 0.004f), mHazard, false, false);
            Text("Gate Sign", gate, new Vector3(0, 1.2f, zf - 0.016f), Quaternion.identity, new Vector2(1.0f, 0.16f),
                "KEEP CLEAR OF GATE", new Color(0.95f, 0.78f, 0.1f), 0.8f);
            Box("Display Housing", gate, new Vector3(0, 1.96f, zf - 0.02f), new Vector3(0.52f, 0.15f, 0.02f), mBlack, false, false);
            TextMeshPro display = Text("Level Display", gate, new Vector3(0, 1.96f, zf - 0.032f), Quaternion.identity, new Vector2(0.48f, 0.12f),
                "LVL 01", new Color(1f, 0.22f, 0.12f), 1.2f);
            display.fontStyle = FontStyles.Bold;
            foreach (float sx in new[] { -1f, 1f })
                Box("Gate Rail", fixedParts, new Vector3(sx * (w + 0.01f), 2.2f, zf + 0.045f), new Vector3(0.05f, 4.4f, 0.05f), mSteelYellow, true);
            Box("Gate Rail Cap", fixedParts, new Vector3(0, 4.42f, zf + 0.045f), new Vector3(2 * w + 0.07f, 0.05f, 0.05f), mSteelYellow, true);

            // Landing sill: the last solid thing before the plank.
            Box("Landing Sill", fixedParts, new Vector3(0, -0.03f, zf + 0.06f + SillDepth / 2), new Vector3(1.1f, 0.06f, SillDepth + 0.04f), mHazard, true);

            // Shroud: slides down past the mesh walls during the ride. Built at its END position (top below the floor).
            float shroudHeight = ShroudTravel + 3f;
            float shroudTop = -0.35f;
            float shroudY = shroudTop - shroudHeight / 2;
            Box("Shroud Left", shroud, new Vector3(-(w + 0.07f), shroudY, zc), new Vector3(0.02f, shroudHeight, depth + 0.3f), mShroud, false, false);
            Box("Shroud Right", shroud, new Vector3(w + 0.07f, shroudY, zc), new Vector3(0.02f, shroudHeight, depth + 0.3f), mShroud, false, false);
            Box("Shroud Back", shroud, new Vector3(0, shroudY, zb - 0.07f), new Vector3(2 * w + 0.16f, shroudHeight, 0.02f), mShroud, false, false);
            Box("Shroud Front", shroud, new Vector3(0, shroudY, zf + 0.11f), new Vector3(2 * w + 0.16f, shroudHeight, 0.02f), mShroud, false, false);
            for (int i = 0; i < 7; i++)
            {
                // Work lights fixed inside the shaft: seeing them slide past is what sells the movement.
                float y = shroudTop - 2.5f - i * 6f;
                Box("Shaft Lamp", shroud, new Vector3(-(w + 0.055f), y, zc), new Vector3(0.012f, 0.1f, 0.55f), mLampOn, false, false);
                Box("Shaft Lamp", shroud, new Vector3(w + 0.055f, y - 3f, zc), new Vector3(0.012f, 0.1f, 0.55f), mLampOn, false, false);
                Box("Shaft Lamp", shroud, new Vector3(0, y - 1.5f, zb - 0.055f), new Vector3(0.55f, 0.1f, 0.012f), mLampOn, false, false);
                Box("Shaft Lamp", shroud, new Vector3(0, y - 4.5f, zf + 0.095f), new Vector3(0.6f, 0.1f, 0.012f), mLampOn, false, false);
            }

            BuildMast(mast);

            // Audio.
            AudioSource motor = Source("Motor Audio", hoistRoot, new Vector3(-0.9f, 2.4f, zc), clips["hoist_motor_loop"], true, 0.6f, 4f);
            AudioSource effects = Source("Gate Audio", hoistRoot, new Vector3(0, 1.6f, zf), null, false, 0.7f, 6f);

            var hoist = hoistRoot.gameObject.AddComponent<HoistElevator>();
            hoist.cage = cage;
            hoist.gate = gate;
            hoist.gateOpenOffset = new Vector3(0, 2.05f, 0);
            hoist.shroud = shroud;
            hoist.shroudTravel = ShroudTravel;
            hoist.levelDisplay = display;
            hoist.topLevel = Mathf.RoundToInt(Height / FloorSpacing);
            hoist.motor = motor;
            hoist.effects = effects;
            hoist.clunk = clips["hoist_clunk"];
            hoist.ding = clips["hoist_ding"];
            hoist.gateRattle = clips["gate_rattle"];
            return hoist;
        }

        // The lattice mast the hoist climbs, to the left of the cage.
        static void BuildMast(Transform mast)
        {
            float x1 = -(CageHalfWidth + 0.2f), x0 = x1 - 0.9f;
            float z0 = CageCentreZ - 0.45f, z1 = CageCentreZ + 0.45f;
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            const float top = 5f, realBottom = -12f, bay = 1.5f;

            // Near the player the mast is real geometry...
            var corners = new[] { new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1) };
            foreach (Vector3 c in corners)
                Box("Chord", mast, new Vector3(c.x, (top + realBottom) / 2, c.z), new Vector3(0.09f, top - realBottom, 0.09f), mMast, true);
            int bays = Mathf.RoundToInt((top - realBottom) / bay);
            for (int i = 0; i <= bays; i++)
            {
                float y = realBottom + i * bay;
                for (int f = 0; f < 4; f++)
                {
                    Vector3 a = corners[f], b = corners[(f + 1) % 4];
                    Beam("Strut", mast, new Vector3(a.x, y, a.z), new Vector3(b.x, y, b.z), 0.05f, mMast, true, false);
                    if (i < bays)
                    {
                        bool flip = (i + f) % 2 == 0;
                        Beam("Brace", mast, new Vector3(a.x, flip ? y : y + bay, a.z), new Vector3(b.x, flip ? y + bay : y, b.z), 0.04f, mMast, true, false);
                    }
                }
            }

            // ...and below that, four flat faces with the truss drawn by the Wire Mesh shader.
            float lowerHeight = Height + realBottom;
            float lowerY = realBottom - lowerHeight / 2;
            Quad("Mast Face Front", mast, new Vector3(cx, lowerY, z1), Quaternion.LookRotation(Vector3.forward), new Vector2(0.9f, lowerHeight), mTruss, true);
            Quad("Mast Face Back", mast, new Vector3(cx, lowerY, z0), Quaternion.LookRotation(Vector3.back), new Vector2(0.9f, lowerHeight), mTruss, true);
            Quad("Mast Face Left", mast, new Vector3(x0, lowerY, cz), Quaternion.LookRotation(Vector3.left), new Vector2(0.9f, lowerHeight), mTruss, true);
            Quad("Mast Face Right", mast, new Vector3(x1, lowerY, cz), Quaternion.LookRotation(Vector3.right), new Vector2(0.9f, lowerHeight), mTruss, true);

            Box("Mast Head", mast, new Vector3(cx, top + 0.1f, cz), new Vector3(1.3f, 0.2f, 1.2f), mMast, true);
            Cylinder("Sheave", mast, new Vector3(cx + 0.35f, top + 0.45f, cz), 0.22f, 0.08f, Quaternion.Euler(90, 0, 0), mSteelDark, true);

            // Ties from the mast to the tower every two floors: rungs of a ladder vanishing downwards.
            for (int i = 0; i < 14; i++)
            {
                float y = -FloorSpacing - i * FloorSpacing * 2f;
                Beam("Tie", mast, new Vector3(x0, y, z1), new Vector3(x0, y, PlankZ1), 0.07f, mMast, true, i < 3);
                Beam("Tie", mast, new Vector3(x1, y, z1), new Vector3(x1, y, PlankZ1), 0.07f, mMast, true, i < 3);
                Beam("Tie Brace", mast, new Vector3(x0, y, z1), new Vector3(x1, y, PlankZ1), 0.05f, mMast, true, false);
            }
        }

        // ------------------------------------------------------------------ plank

        static PlankSway BuildPlank(Transform root, Dictionary<string, AudioClip> clips)
        {
            float length = PlankLength + 2 * PlankOverlap;
            var go = new GameObject("Plank");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0, 0, PlankZ0 - PlankOverlap);
            go.AddComponent<MeshFilter>().sharedMesh = plankMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mWood;

            // Rope lashings at both ends.
            Box("Lashing Near", root, new Vector3(0, PlankThickness + 0.004f, PlankZ0 - 0.07f), new Vector3(PlankWidth + 0.04f, 0.012f, 0.03f), mRope, true, false);
            Box("Lashing Far", root, new Vector3(0, PlankThickness + 0.004f, PlankZ1 + 0.07f), new Vector3(PlankWidth + 0.04f, 0.012f, 0.03f), mRope, true, false);

            AudioSource creak = Source("Plank Creak Audio", go.transform, new Vector3(0, 0, PlankZ0 + PlankLength / 2), null, false, 1f, 6f);

            var sway = go.AddComponent<PlankSway>();
            sway.length = length;
            // A longer board gives more: sag and twist grow with the span (the 2 m board used 2.8 cm and 1.3 degrees).
            sway.maxSag = 0.028f * Mathf.Pow(length / 2.28f, 1.1f);
            sway.maxRoll = 1.3f + 0.12f * (length - 2.28f);
            sway.stepDistance = 0.38f;
            sway.stepBounce = 0.012f;
            sway.creakSource = creak;
            sway.creaks = new[] { clips["creak_1"], clips["creak_2"], clips["creak_3"], clips["creak_4"] };
            sway.crack = clips["plank_crack"];
            return sway;
        }

        // ------------------------------------------------------------------ tower (the far side)

        static void BuildTower(Transform root, Dictionary<string, AudioClip> clips)
        {
            Transform tower = Group("Tower", root);
            Transform structure = Group("Structure", tower);
            Transform edge = Group("Edge Protection", tower);
            Transform props = Group("Props", tower);

            float fz = PlankZ1;                       // the tower's front face
            float cz = fz + TowerDepth / 2;
            float halfW = TowerWidth / 2;
            const int realFloors = 12;
            float realDepth = realFloors * FloorSpacing; // 42 m of real geometry, then a shader-drawn shell

            // Top slab (the goal) and the open floors below it.
            TexBox("Top Slab", structure, new Vector3(0, -0.15f, cz), new Vector3(TowerWidth, 0.3f, TowerDepth), mConcrete, true, 3f);
            Box("Slab Edge Paint", structure, new Vector3(0, 0.002f, fz + 0.07f), new Vector3(TowerWidth, 0.004f, 0.14f), mPaintYellow, true, false);
            for (int k = 1; k <= realFloors; k++)
                TexBox("Floor Slab " + k, structure, new Vector3(0, -k * FloorSpacing - 0.15f, cz), new Vector3(TowerWidth, 0.3f, TowerDepth), mConcrete, true, 3f, k <= 2);

            float colY = -0.3f - (realDepth - 0.3f) / 2;
            float colH = realDepth - 0.3f;
            float[] colX = { -halfW + 0.4f, -halfW / 2, 0f, halfW / 2, halfW - 0.4f };
            foreach (float x in colX)
            {
                TexBox("Column Front", structure, new Vector3(x, colY, fz + 0.4f), new Vector3(0.6f, colH, 0.6f), mConcrete, true, 3f);
                TexBox("Column Back", structure, new Vector3(x, colY, fz + TowerDepth - 0.4f), new Vector3(0.6f, colH, 0.6f), mConcrete, true, 3f, false);
            }
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 1; i <= 2; i++)
                    TexBox("Column Side", structure, new Vector3(sx * (halfW - 0.4f), colY, fz + i * TowerDepth / 3f), new Vector3(0.6f, colH, 0.6f), mConcrete, true, 3f, false);
            // Something dark inside so the open floors do not show the sky through the building.
            Box("Interior", structure, new Vector3(0, colY, cz + 0.4f), new Vector3(TowerWidth - 1.6f, colH, TowerDepth - 2.4f), mInterior, true, false);
            // Below the real floors the tower is already clad; that part is drawn with the rest of the city (CreateCity).

            // Column stubs with starter bars where the next floor will go.
            foreach (float x in new[] { -halfW + 0.4f, -halfW / 2, halfW / 2, halfW - 0.4f })
            {
                TexBox("Column Stub", structure, new Vector3(x, 0.5f, fz + 0.4f), new Vector3(0.6f, 1.0f, 0.6f), mConcrete, true, 3f);
                foreach (float dx in new[] { -0.2f, 0.2f })
                    foreach (float dz in new[] { -0.2f, 0.2f })
                        Cylinder("Rebar", structure, new Vector3(x + dx, 1.3f, fz + 0.4f + dz), 0.012f, 0.6f, Quaternion.identity, mMast, true, false);
            }

            // Edge protection, with an opening where the plank lands.
            const float gap = 0.75f;
            foreach (float sx in new[] { -1f, 1f })
            {
                float inner = sx * gap, outer = sx * halfW;
                float mid = (inner + outer) / 2, len = Mathf.Abs(outer - inner);
                Box("Gap Post", edge, new Vector3(inner, 0.625f, fz + 0.06f), new Vector3(0.06f, 1.25f, 0.06f), mSteelYellow, true);
                for (float x = 3f; x <= halfW + 0.01f; x += 2.25f)
                    Box("Post", edge, new Vector3(sx * x, 0.55f, fz + 0.06f), new Vector3(0.05f, 1.1f, 0.05f), mSteelYellow, true);
                Box("Top Rail", edge, new Vector3(mid, 1.08f, fz + 0.06f), new Vector3(len, 0.04f, 0.04f), mSteelYellow, true);
                Box("Mid Rail", edge, new Vector3(mid, 0.55f, fz + 0.06f), new Vector3(len, 0.04f, 0.04f), mSteelYellow, true);
                Box("Toe Board", edge, new Vector3(mid, 0.075f, fz + 0.05f), new Vector3(len, 0.15f, 0.02f), mPlywood, true);
                Quad("Safety Mesh", edge, new Vector3(mid, 0.57f, fz + 0.045f), Quaternion.LookRotation(Vector3.back), new Vector2(len, 1.0f), mFence, true);
            }
            // Caution tape left over from the missing landing bridge, whipping in the wind.
            Cloth("Caution Tape", edge, new Vector3(-gap + 0.03f, 1.16f, fz + 0.06f), Quaternion.identity, new Vector2(0.5f, 0.07f), mTape);
            Cloth("Caution Tape", edge, new Vector3(gap + 0.03f, 1.16f, fz + 0.06f), Quaternion.identity, new Vector2(0.75f, 0.07f), mTape);

            // Flag on a pole and a tarp hanging down the face: both show the wind.
            Cylinder("Flag Pole", props, new Vector3(2.4f, 1.6f, fz + 0.35f), 0.02f, 3.2f, Quaternion.identity, mSteelDark, true);
            Cloth("Flag", props, new Vector3(2.42f, 2.86f, fz + 0.35f), Quaternion.identity, new Vector2(0.95f, 0.6f), mFlag);
            Cloth("Tarp", props, new Vector3(5.2f, -0.32f, fz - 0.04f), Quaternion.Euler(0, 0, -90f), new Vector2(3.0f, 4.2f), mTarp);

            // Site clutter on the slab.
            Box("Plywood Stack", props, new Vector3(-3.3f, 0.12f, fz + 2.3f), new Vector3(1.25f, 0.24f, 2.45f), mPlywood, true);
            GameObject sheet = Box("Plywood Sheet", props, new Vector3(-3.28f, 0.255f, fz + 2.33f), new Vector3(1.25f, 0.03f, 2.45f), mPlywood, true);
            sheet.transform.rotation = Quaternion.Euler(0, 7f, 0);
            for (int i = 0; i < 4; i++)
            {
                GameObject bag = Box("Cement Bag", props, new Vector3(3.4f + (i % 2) * 0.05f, 0.07f + i * 0.14f, fz + 2.7f), new Vector3(0.62f, 0.14f, 0.42f), mBag, true);
                bag.transform.rotation = Quaternion.Euler(0, i * 9f - 12f, 0);
            }
            Cylinder("Bucket", props, new Vector3(1.65f, 0.175f, fz + 1.15f), 0.15f, 0.35f, Quaternion.identity, mBucket, true);
            Cylinder("Bucket", props, new Vector3(2.0f, 0.175f, fz + 1.35f), 0.15f, 0.35f, Quaternion.identity, mBucket, true);
            Cylinder("Cable Drum", props, new Vector3(-1.95f, 0.45f, fz + 3.5f), 0.45f, 0.5f, Quaternion.Euler(0, 20f, 90f), mPlywood, true);
            Cylinder("Cable Drum Core", props, new Vector3(-1.95f, 0.45f, fz + 3.5f), 0.2f, 0.56f, Quaternion.Euler(0, 20f, 90f), mBlack, true);

            // A barrier that used to block the opening, pushed aside.
            Transform barrier = Group("Barrier", props);
            Box("Board", barrier, new Vector3(0, 0.9f, 0), new Vector3(1.2f, 0.18f, 0.03f), mHazard, true);
            Box("Leg", barrier, new Vector3(-0.5f, 0.45f, 0), new Vector3(0.05f, 0.9f, 0.4f), mSteelYellow, true);
            Box("Leg", barrier, new Vector3(0.5f, 0.45f, 0), new Vector3(0.05f, 0.9f, 0.4f), mSteelYellow, true);
            barrier.SetPositionAndRotation(new Vector3(-1.75f, 0, fz + 0.95f), Quaternion.Euler(0, 28f, 0));

            // Work light on a tripod, aimed at where the plank lands.
            Vector3 lightPos = new Vector3(-2.3f, 2.3f, fz + 1.8f);
            Vector3 aim = new Vector3(0f, 0f, fz + 0.2f);
            Cylinder("Work Light Pole", props, new Vector3(lightPos.x, lightPos.y / 2, lightPos.z), 0.025f, lightPos.y, Quaternion.identity, mSteelDark, true);
            Quaternion lightRot = Quaternion.LookRotation(aim - lightPos);
            Transform head = Group("Work Light Head", props);
            head.SetPositionAndRotation(lightPos, lightRot);
            GameObject housing = Box("Housing", head, Vector3.zero, new Vector3(0.36f, 0.26f, 0.1f), mSteelDark, false);
            housing.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            GameObject lens = Box("Lens", head, Vector3.zero, new Vector3(0.3f, 0.2f, 0.012f), mLampOn, false, false);
            lens.transform.SetLocalPositionAndRotation(new Vector3(0, 0, 0.052f), Quaternion.identity);

            // Loose things at the slab edge, either side of where the plank lands. When the plank cracks they
            // go over, and the player watches how long they take to reach the street.
            Transform loose = Group("Loose Debris", props);
            GameObject bucket = Cylinder("Loose Bucket", loose, new Vector3(0.5f, 0.175f, fz + 0.2f), 0.15f, 0.35f, Quaternion.identity, mBucket, false);
            GameObject offcut = Box("Loose Offcut", loose, new Vector3(-0.46f, 0.03f, fz + 0.17f), new Vector3(0.55f, 0.05f, 0.11f), mPlywood, false);
            offcut.transform.rotation = Quaternion.Euler(0, 24f, 0);
            GameObject brick = Box("Loose Block", loose, new Vector3(0.82f, 0.05f, fz + 0.14f), new Vector3(0.22f, 0.1f, 0.11f), mConcrete, false);
            brick.transform.rotation = Quaternion.Euler(0, -15f, 0);
            builtDebris = loose.gameObject.AddComponent<FallingDebris>();
            builtDebris.pieces = new[] { bucket.transform, offcut.transform, brick.transform };
            builtDebris.groundY = -Height;
            // The clatter comes from far below, long after the pieces have gone out of sight.
            builtDebris.impactSource = Source("Debris Impact Audio", loose, new Vector3(0, -30f, fz - 2f), null, false, 1f, 70f);
            builtDebris.impact = clips["hoist_clunk"];

            // Sign.
            Cylinder("Sign Post", props, new Vector3(1.75f, 0.6f, fz + 2.75f), 0.02f, 1.2f, Quaternion.identity, mSteelDark, true);
            Box("Sign Board", props, new Vector3(1.75f, 1.4f, fz + 2.75f), new Vector3(0.95f, 0.5f, 0.03f), mSignWhite, true);
            Text("Sign Text", props, new Vector3(1.75f, 1.4f, fz + 2.733f), Quaternion.identity, new Vector2(0.88f, 0.44f),
                "<b>LEVEL " + Mathf.RoundToInt(Height / FloorSpacing) + "</b>\n<size=60%>HARD HAT AREA</size>", new Color(0.1f, 0.1f, 0.12f), 1.6f);
        }

        // ------------------------------------------------------------------ goal

        static GoalBeacon BuildGoal(Transform root)
        {
            Transform goal = Group("Goal", root);
            float fz = PlankZ1;

            // Painted landing box on the slab.
            float z0 = fz + 0.2f, z1 = fz + 1.3f;
            const float hw = 0.6f;
            Box("Landing Mark", goal, new Vector3(0, 0.003f, z0), new Vector3(2 * hw, 0.005f, 0.06f), mPaintGreen, true, false);
            Box("Landing Mark", goal, new Vector3(0, 0.003f, z1), new Vector3(2 * hw, 0.005f, 0.06f), mPaintGreen, true, false);
            Box("Landing Mark", goal, new Vector3(-hw, 0.003f, (z0 + z1) / 2), new Vector3(0.06f, 0.005f, z1 - z0), mPaintGreen, true, false);
            Box("Landing Mark", goal, new Vector3(hw, 0.003f, (z0 + z1) / 2), new Vector3(0.06f, 0.005f, z1 - z0), mPaintGreen, true, false);

            // The beacon.
            Vector3 basePos = new Vector3(0, 0, fz + 1.95f);
            Transform beaconRoot = Group("Beacon", goal);
            beaconRoot.position = basePos;
            Box("Base", beaconRoot, basePos + new Vector3(0, 0.03f, 0), new Vector3(0.4f, 0.06f, 0.4f), mSteelDark, false);
            Cylinder("Post", beaconRoot, basePos + new Vector3(0, 0.66f, 0), 0.035f, 1.25f, Quaternion.identity, mSteelYellow, false);
            Cylinder("Housing", beaconRoot, basePos + new Vector3(0, 1.31f, 0), 0.1f, 0.08f, Quaternion.identity, mSteelDark, false);
            Vector3 lampPos = basePos + new Vector3(0, 1.43f, 0);
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Lamp";
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(beaconRoot, false);
            lamp.transform.position = lampPos;
            lamp.transform.localScale = Vector3.one * 0.22f;
            Renderer lampRenderer = lamp.GetComponent<Renderer>();
            lampRenderer.sharedMaterial = mBeaconLamp;
            lampRenderer.shadowCastingMode = ShadowCastingMode.Off;

            Transform rotor = Group("Rotor", beaconRoot);
            rotor.position = lampPos;
            var glows = new List<Renderer>();
            foreach (float dir in new[] { 0f, 180f })
            {
                // Two crossed quads per beam so it reads from above and from the side.
                Quaternion yaw = Quaternion.Euler(0, dir, 0);
                GameObject flat = Quad("Beam", rotor, lampPos + yaw * new Vector3(0.9f, 0, 0), yaw * Quaternion.Euler(90, 0, 0), new Vector2(1.8f, 0.34f), mBeam, false);
                GameObject upright = Quad("Beam", rotor, lampPos + yaw * new Vector3(0.9f, 0, 0), yaw, new Vector2(1.8f, 0.34f), mBeam, false);
                glows.Add(flat.GetComponent<Renderer>());
                glows.Add(upright.GetComponent<Renderer>());
            }
            GameObject halo = Quad("Halo", beaconRoot, lampPos, Quaternion.identity, new Vector2(1.0f, 1.0f), mHaloBeacon, false);
            glows.Add(halo.GetComponent<Renderer>());

            Light point = NewLight("Beacon Light", beaconRoot, lampPos + new Vector3(0, 0.15f, 0), LightType.Point, new Color(1f, 0.55f, 0.05f), 2.2f, 7f);
            point.shadows = LightShadows.None;

            var beacon = beaconRoot.gameObject.AddComponent<GoalBeacon>();
            beacon.rotor = rotor;
            beacon.lamp = lampRenderer;
            beacon.glows = glows.ToArray();
            beacon.pointLight = point;
            return beacon;
        }

        // ------------------------------------------------------------------ city

        /// <summary>How one facade photo maps onto a wall, in metres.</summary>
        struct Facade
        {
            public readonly string file;
            public readonly float tileWidth, tileHeight;      // what one repeat of the photo covers
            public readonly float bay, floor;                 // one window bay and one storey: walls end on whole windows
            public readonly float glassLevel, glassStrength;  // which part of the photo reflects the sky, and how much

            public Facade(string file, int bays, int floors, float bay, float floor, float glassLevel, float glassStrength)
            {
                this.file = file;
                this.bay = bay;
                this.floor = floor;
                tileWidth = bays * bay;
                tileHeight = floors * floor;
                this.glassLevel = glassLevel;
                this.glassStrength = glassStrength;
            }
        }

        static readonly Facade[] Facades =
        {
            new Facade("Facade001", 16, 5, 1.5f, 3.5f, 0.8f, 0.8f),     // dark glass curtain wall (two panes per storey)
            new Facade("Facade006", 14, 8, 2.0f, 3.5f, 0.55f, 0.65f),   // white banded office block
            new Facade("Facade018A", 6, 6, 3.5f, 3.5f, 0.4f, 0.55f),    // brick with punched windows
            new Facade("Facade019A", 6, 6, 3.5f, 3.5f, 0.38f, 0.5f),    // concrete frame
            new Facade("Facade020A", 6, 6, 3.5f, 3.5f, 0.38f, 0.5f),    // brick piers
        };
        const int SubRoof = 5, SubSteel = 6, SubCount = 7;   // sub-meshes after the facades

        /// <summary>Collects the city's boxes into one mesh (a sub-mesh per material) and remembers what casts a shadow.</summary>
        sealed class CityBuilder
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Color32> colors = new List<Color32>();
            public readonly List<int>[] triangles = new List<int>[SubCount];
            public readonly List<Vector4> casterRects = new List<Vector4>();   // centre x, centre z, half x, half z
            public readonly List<float> casterTops = new List<float>();        // metres above the street

            public CityBuilder()
            {
                for (int i = 0; i < SubCount; i++) triangles[i] = new List<int>();
            }

            public void Caster(Vector3 centre, Vector3 size)
            {
                casterRects.Add(new Vector4(centre.x, centre.z, size.x / 2, size.z / 2));
                casterTops.Add(centre.y + size.y / 2 + Height);
            }

            /// <summary>A rectangle: 'u' and 'v' are its half-extent vectors; the UVs run from uv0 to uv0 + uvSpan.</summary>
            public void Quad(int sub, Vector3 centre, Vector3 normal, Vector3 u, Vector3 v, Vector2 uv0, Vector2 uvSpan, Color32 color)
            {
                int start = vertices.Count;
                vertices.Add(centre - u - v);
                vertices.Add(centre + u - v);
                vertices.Add(centre + u + v);
                vertices.Add(centre - u + v);
                uvs.Add(uv0);
                uvs.Add(uv0 + new Vector2(uvSpan.x, 0));
                uvs.Add(uv0 + uvSpan);
                uvs.Add(uv0 + new Vector2(0, uvSpan.y));
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(normal);
                    colors.Add(color);
                }
                // Wind the triangles so they face along the normal.
                List<int> t = triangles[sub];
                if (Vector3.Dot(Vector3.Cross(u, v), normal) > 0f)
                {
                    t.Add(start); t.Add(start + 2); t.Add(start + 1);
                    t.Add(start); t.Add(start + 3); t.Add(start + 2);
                }
                else
                {
                    t.Add(start); t.Add(start + 1); t.Add(start + 2);
                    t.Add(start); t.Add(start + 2); t.Add(start + 3);
                }
            }

            /// <summary>A flat rectangle facing up, textured in world metres.</summary>
            public void Flat(int sub, Vector3 centre, float halfX, float halfZ, float tile, Color32 color)
            {
                Quad(sub, centre, Vector3.up, Vector3.right * halfX, Vector3.forward * halfZ,
                    new Vector2((centre.x - halfX) / tile, (centre.z - halfZ) / tile), new Vector2(2 * halfX / tile, 2 * halfZ / tile), color);
            }

            /// <summary>Four walls and a roof (no bottom). The tiles are the metres one repeat of each texture covers.</summary>
            public void Box(Vector3 centre, Vector3 size, int wallSub, Vector2 wallTile, Color32 wallColor, int roofSub, float roofTile, Color32 roofColor, bool casts = true)
            {
                Vector3 e = size / 2;
                // Walls: the photo starts at street level, so storeys line up on every building.
                var uv0 = new Vector2(0, (centre.y - e.y + Height) / wallTile.y);
                var spanX = new Vector2(size.x / wallTile.x, size.y / wallTile.y);
                var spanZ = new Vector2(size.z / wallTile.x, size.y / wallTile.y);
                Quad(wallSub, centre + new Vector3(e.x, 0, 0), Vector3.right, Vector3.forward * e.z, Vector3.up * e.y, uv0, spanZ, wallColor);
                Quad(wallSub, centre - new Vector3(e.x, 0, 0), Vector3.left, Vector3.back * e.z, Vector3.up * e.y, uv0, spanZ, wallColor);
                Quad(wallSub, centre + new Vector3(0, 0, e.z), Vector3.forward, Vector3.left * e.x, Vector3.up * e.y, uv0, spanX, wallColor);
                Quad(wallSub, centre - new Vector3(0, 0, e.z), Vector3.back, Vector3.right * e.x, Vector3.up * e.y, uv0, spanX, wallColor);
                Flat(roofSub, centre + new Vector3(0, e.y, 0), e.x, e.z, roofTile, roofColor);
                if (casts) Caster(centre, size);
            }

            /// <summary>A low wall round the edge of a roof.</summary>
            public void Parapet(Vector3 roofCentre, float halfX, float halfZ, float height, float thickness, Color32 color)
            {
                var tile = new Vector2(8f, 8f);
                float y = roofCentre.y + height / 2;
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(new Vector3(roofCentre.x, y, roofCentre.z + s * (halfZ - thickness / 2)), new Vector3(2 * halfX, height, thickness),
                        SubRoof, tile, color, SubRoof, 8f, color, false);
                    Box(new Vector3(roofCentre.x + s * (halfX - thickness / 2), y, roofCentre.z), new Vector3(thickness, height, 2 * (halfZ - thickness)),
                        SubRoof, tile, color, SubRoof, 8f, color, false);
                }
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "CityBuildings" };
                if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.subMeshCount = SubCount;
                for (int i = 0; i < SubCount; i++) mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>
        /// Generates the city: one mesh of textured boxes, the texture that tells the street shader what each
        /// block is (built, car park or park), and the baked shadows of every building.
        /// </summary>
        static Mesh CreateCity()
        {
            var rng = new System.Random(57);
            var city = new CityBuilder();
            int n = 2 * CityFar + 1;
            var kinds = new Color32[n * n];
            float lot = (BlockSize - StreetWidth) / 2 - Sidewalk - 0.3f;   // half-size of the buildable area of a block

            for (int i = -CityFar; i <= CityFar; i++)
            {
                for (int j = -CityFar; j <= CityFar; j++)
                {
                    if (i == 0 && j == 0) continue; // the construction site
                    int ring = Mathf.Max(Mathf.Abs(i), Mathf.Abs(j));
                    var centre = new Vector2(SiteCentre.x + i * BlockSize, SiteCentre.y + j * BlockSize);

                    // What is this block? Next to the site there is always one car park and one park in view:
                    // parked cars and trees are the things whose size everybody knows.
                    byte kind = 0;
                    if (i == 1 && j == 0) kind = 128;
                    else if (i == -1 && j == -1) kind = 255;
                    else if (ring > CityNear)
                    {
                        double r = rng.NextDouble();
                        kind = (byte)(r < 0.5 ? 0 : r < 0.72 ? 128 : 255);
                    }
                    else if (ring > 1)
                    {
                        double r = rng.NextDouble();
                        kind = (byte)(r < 0.07 ? 255 : r < 0.13 ? 128 : 0);
                    }
                    kinds[(j + CityFar) * n + (i + CityFar)] = new Color32(kind, kind, kind, 255);
                    if (kind != 0) continue;

                    double pick = ring > CityNear ? 0.0 : rng.NextDouble();
                    if (pick < 0.3)
                    {
                        AddBuilding(rng, ring, centre, new Vector2(lot, lot), city);
                    }
                    else if (pick < 0.65)
                    {
                        float half = lot / 2 - 1f;
                        AddBuilding(rng, ring, centre + new Vector2(-lot / 2, 0), new Vector2(half, lot), city);
                        AddBuilding(rng, ring, centre + new Vector2(lot / 2, 0), new Vector2(half, lot), city);
                    }
                    else
                    {
                        float half = lot / 2 - 1f;
                        for (int q = 0; q < 4; q++)
                        {
                            var offset = new Vector2((q % 2 == 0 ? -1 : 1) * lot / 2, (q < 2 ? -1 : 1) * lot / 2);
                            AddBuilding(rng, ring, centre + offset, new Vector2(half, half), city);
                        }
                    }
                }
            }

            // The player's own tower below its open top floors: already clad, like a finished office block.
            const float realDepth = 12 * FloorSpacing;
            float shellHeight = Height - realDepth;
            var towerCentre = new Vector3(0, -Height + shellHeight / 2, PlankZ1 + TowerDepth / 2);
            Facade cladding = Facades[1];
            city.Box(towerCentre, new Vector3(TowerWidth, shellHeight, TowerDepth), 1, new Vector2(cladding.tileWidth, cladding.tileHeight),
                new Color32(235, 235, 235, 255), SubRoof, 8f, new Color32(40, 40, 40, 255), false);
            city.Caster(new Vector3(0, -Height / 2, PlankZ1 + TowerDepth / 2), new Vector3(TowerWidth, Height, TowerDepth));

            AddSite(rng, city);

            var blocks = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            blocks.SetPixels32(kinds);
            blocks.filterMode = FilterMode.Point;
            blocks.wrapMode = TextureWrapMode.Clamp;
            blocks.Apply(false);
            tBlocks = SaveTexture("CityBlocks", blocks);

            tShadow = BakeCityShadows(city);
            Debug.Log("[Acrophobia] City: " + city.casterTops.Count + " shadow casters, " + city.vertices.Count + " vertices.");
            return SaveMesh("CityBuildings", city.ToMesh());
        }

        static void AddBuilding(System.Random rng, int ring, Vector2 centre, Vector2 half, CityBuilder city)
        {
            // Neighbours stay well below the player so the view down is open; a few distant towers reach higher.
            float h;
            if (ring == 1) h = Lerp(rng, 28f, 118f);
            else
            {
                h = Lerp(rng, 18f, 150f);
                if (rng.NextDouble() < 0.12) h = Lerp(rng, 185f, 300f);
            }
            half = new Vector2(half.x * Lerp(rng, 0.72f, 1f), half.y * Lerp(rng, 0.72f, 1f));

            // Tall buildings are mostly glass, low ones mostly brick and concrete.
            double f = rng.NextDouble();
            int style;
            if (h > 110f) style = f < 0.5 ? 0 : f < 0.85 ? 1 : 3;
            else if (h > 50f) style = f < 0.2 ? 0 : f < 0.45 ? 1 : f < 0.65 ? 2 : f < 0.85 ? 3 : 4;
            else style = f < 0.1 ? 1 : f < 0.45 ? 2 : f < 0.7 ? 3 : 4;
            Facade facade = Facades[style];
            var wallTile = new Vector2(facade.tileWidth, facade.tileHeight);

            // Whole storeys and whole window bays, so no wall ends halfway through a window.
            h = Mathf.Max(2f, Mathf.Round(h / facade.floor)) * facade.floor;
            half.x = Mathf.Max(2f, Mathf.Floor(half.x * 2 / facade.bay)) * facade.bay / 2;
            half.y = Mathf.Max(2f, Mathf.Floor(half.y * 2 / facade.bay)) * facade.bay / 2;

            Color32 wall = Color.HSVToRGB(Lerp(rng, 0f, 1f), Lerp(rng, 0f, 0.07f), Lerp(rng, 0.8f, 1f));
            float grey = Lerp(rng, 0.36f, 0.8f);
            Color32 roof = new Color(grey, grey, grey * 0.97f);

            city.Box(new Vector3(centre.x, -Height + h / 2, centre.y), new Vector3(half.x * 2, h, half.y * 2), style, wallTile, wall, SubRoof, 8f, roof);
            float top = -Height + h;
            bool detailed = ring <= 4;   // only roofs the player can make out get a parapet and plant

            // Some buildings get a narrower crown, which breaks up the skyline.
            bool crown = h > 55f && rng.NextDouble() < 0.45;
            if (crown)
            {
                float crownHeight = Mathf.Max(2f, Mathf.Round(Lerp(rng, 6f, 26f) / facade.floor)) * facade.floor;
                var crownHalf = new Vector2(Mathf.Max(2f, Mathf.Floor(half.x * 1.2f / facade.bay)) * facade.bay / 2,
                    Mathf.Max(2f, Mathf.Floor(half.y * 1.2f / facade.bay)) * facade.bay / 2);
                city.Box(new Vector3(centre.x, top + crownHeight / 2, centre.y), new Vector3(crownHalf.x * 2, crownHeight, crownHalf.y * 2),
                    style, wallTile, wall, SubRoof, 8f, roof);
            }
            if (!detailed) return;

            Color32 coping = new Color(grey * 0.9f + 0.1f, grey * 0.9f + 0.1f, grey * 0.9f + 0.08f);
            city.Parapet(new Vector3(centre.x, top, centre.y), half.x, half.y, 1.1f, 0.35f, coping);
            if (crown) return;

            // Roof plant: air handlers, a stair head, a tank. Each casts its own shadow on the roof.
            int count = rng.Next(2, 6);
            for (int k = 0; k < count; k++)
            {
                var size = new Vector3(Lerp(rng, 1.8f, 5.5f), Lerp(rng, 1.2f, 3.2f), Lerp(rng, 1.8f, 5.5f));
                float roomX = half.x - size.x / 2 - 1.6f, roomZ = half.y - size.z / 2 - 1.6f;
                if (roomX <= 0f || roomZ <= 0f) continue;
                var at = new Vector3(centre.x + Lerp(rng, -roomX, roomX), top + size.y / 2, centre.y + Lerp(rng, -roomZ, roomZ));
                if (rng.NextDouble() < 0.6)
                {
                    float v = Lerp(rng, 0.62f, 0.86f);
                    Color32 metal = new Color(v, v, v * 1.02f);
                    city.Box(at, size, SubSteel, new Vector2(3f, 3f), metal, SubSteel, 3f, metal);
                }
                else
                {
                    float v = Lerp(rng, 0.45f, 0.75f);
                    Color32 render = new Color(v, v * 0.98f, v * 0.94f);
                    city.Box(at, size, SubRoof, new Vector2(8f, 8f), render, SubRoof, 8f, render);
                }
            }
        }

        /// <summary>
        /// The building site at the foot of the tower, straight below the plank: containers, trucks, site cabins,
        /// stacks of material and a few people. Looking down, these are what tell the eye how far away the ground is.
        /// </summary>
        static void AddSite(System.Random rng, CityBuilder city)
        {
            float ground = -Height;
            var steelTile = new Vector2(3f, 3f);
            Color32[] paint =
            {
                new Color(0.55f, 0.16f, 0.1f), new Color(0.1f, 0.28f, 0.55f), new Color(0.13f, 0.4f, 0.24f),
                new Color(0.85f, 0.45f, 0.08f), new Color(0.75f, 0.76f, 0.78f),
            };

            // Shipping containers (6.1 x 2.6 x 2.4 m), some stacked two high.
            var containers = new[]
            {
                new Vector4(-17f, -9.5f, 0, 2), new Vector4(-10.2f, -9.5f, 0, 1), new Vector4(-3.4f, -9.5f, 0, 1),
                new Vector4(14f, -8f, 1, 2), new Vector4(17.2f, -8f, 1, 1), new Vector4(-19.5f, 20f, 1, 1), new Vector4(18.5f, 27f, 0, 2),
            };
            for (int k = 0; k < containers.Length; k++)
            {
                bool alongZ = containers[k].z > 0.5f;
                var size = alongZ ? new Vector3(2.44f, 2.59f, 6.06f) : new Vector3(6.06f, 2.59f, 2.44f);
                for (int level = 0; level < (int)containers[k].w; level++)
                {
                    Color32 c = paint[(k * 2 + level) % paint.Length];
                    city.Box(new Vector3(containers[k].x, ground + size.y * (level + 0.5f), containers[k].y), size, SubSteel, steelTile, c, SubSteel, 3f, c);
                }
            }

            // Site cabins: white, in a row by the gate.
            Color32 cabin = new Color(0.86f, 0.87f, 0.85f);
            for (int k = 0; k < 3; k++)
                city.Box(new Vector3(18f, ground + 1.35f, -1.5f + k * 3.3f), new Vector3(7.5f, 2.7f, 2.9f), SubSteel, steelTile, cabin, SubSteel, 3f, cabin);

            // Vehicles: body and cab are two boxes each.
            Color32 white = new Color(0.88f, 0.88f, 0.86f), yellow = new Color(0.92f, 0.68f, 0.08f), dark = new Color(0.12f, 0.12f, 0.13f),
                drum = new Color(0.7f, 0.7f, 0.68f), blue = new Color(0.1f, 0.25f, 0.5f), red = new Color(0.6f, 0.1f, 0.07f);
            var plain = new Vector2(8f, 8f);
            // Concrete mixer, parked under the gap the plank crosses.
            city.Box(new Vector3(5.2f, ground + 1.5f, -2.6f), new Vector3(2.4f, 3.0f, 2.5f), SubRoof, plain, white, SubRoof, 8f, white);
            city.Box(new Vector3(1.4f, ground + 1.9f, -2.6f), new Vector3(5.0f, 2.6f, 2.4f), SubRoof, plain, drum, SubRoof, 8f, drum);
            // Flatbed with a load of timber.
            city.Box(new Vector3(-7.5f, ground + 1.4f, 5.6f), new Vector3(2.4f, 2.8f, 2.3f), SubRoof, plain, blue, SubRoof, 8f, blue);
            city.Box(new Vector3(-7.5f, ground + 0.75f, 1.6f), new Vector3(2.4f, 1.5f, 5.6f), SubRoof, plain, dark, SubRoof, 8f, new Color32(190, 150, 95, 255));
            // Excavator.
            city.Box(new Vector3(9.5f, ground + 1.5f, 3.4f), new Vector3(2.9f, 3.0f, 3.6f), SubRoof, plain, yellow, SubRoof, 8f, yellow);
            city.Box(new Vector3(9.5f, ground + 2.6f, -0.2f), new Vector3(0.6f, 0.7f, 5.2f), SubRoof, plain, yellow, SubRoof, 8f, yellow, false);
            // Pickups and cars by the fence.
            Color32[] carPaint = { white, red, dark, blue, new Color(0.5f, 0.52f, 0.54f) };
            for (int k = 0; k < 5; k++)
            {
                Color32 c = carPaint[k];
                var at = new Vector3(-19.8f, ground, -5.5f + k * 3.1f);
                city.Box(at + new Vector3(0, 0.55f, 0), new Vector3(4.5f, 1.1f, 1.85f), SubRoof, plain, c, SubRoof, 8f, c);
                city.Box(at + new Vector3(-0.3f, 1.25f, 0), new Vector3(2.2f, 0.5f, 1.7f), SubRoof, plain, dark, SubRoof, 8f, c, false);
            }

            // Material: rebar bundles, timber, pallets of blocks, a spoil heap.
            Color32 rebar = new Color(0.36f, 0.2f, 0.14f), timber = new Color(0.78f, 0.62f, 0.4f), blocks = new Color(0.62f, 0.62f, 0.6f),
                spoil = new Color(0.5f, 0.41f, 0.3f);
            city.Box(new Vector3(2.8f, ground + 0.2f, 3.6f), new Vector3(1.1f, 0.4f, 9f), SubRoof, plain, rebar, SubRoof, 8f, rebar);
            city.Box(new Vector3(-2.6f, ground + 0.2f, 2.4f), new Vector3(1.1f, 0.4f, 6f), SubRoof, plain, rebar, SubRoof, 8f, rebar);
            city.Box(new Vector3(-13f, ground + 0.6f, -2f), new Vector3(1.3f, 1.2f, 4.8f), SubRoof, plain, timber, SubRoof, 8f, timber);
            city.Box(new Vector3(-13f, ground + 0.6f, 4.5f), new Vector3(1.3f, 1.2f, 4.8f), SubRoof, plain, timber, SubRoof, 8f, timber);
            for (int k = 0; k < 6; k++)
                city.Box(new Vector3(12.5f + (k % 3) * 1.5f, ground + 0.5f, -3.5f + (k / 3) * 1.6f), new Vector3(1.2f, 1.0f, 1.0f), SubRoof, plain, blocks, SubRoof, 8f, blocks);
            city.Box(new Vector3(-2f, ground + 0.5f, -6f), new Vector3(5f, 1.0f, 3.2f), SubRoof, plain, spoil, SubRoof, 8f, spoil);

            // People, in hi-vis. A person is the best yardstick there is.
            Color32 hiVisA = new Color(0.95f, 0.55f, 0.05f), hiVisB = new Color(0.8f, 0.9f, 0.1f);
            var people = new[]
            {
                new Vector2(0.6f, 0.9f), new Vector2(-0.9f, 1.6f), new Vector2(3.9f, -0.4f), new Vector2(-5f, -3.2f), new Vector2(7f, -5.6f),
                new Vector2(-10.5f, 0.5f), new Vector2(11.3f, 0.6f), new Vector2(15.5f, -5.6f), new Vector2(-16f, -5f), new Vector2(1.5f, -8.2f),
            };
            for (int k = 0; k < people.Length; k++)
            {
                Color32 c = k % 2 == 0 ? hiVisA : hiVisB;
                city.Box(new Vector3(people[k].x, ground + 0.85f, people[k].y), new Vector3(0.5f, 1.7f, 0.32f), SubRoof, plain, c, SubRoof, 8f, white);
            }
        }

        /// <summary>
        /// Bakes every building's shadow into one texture. A texel holds the height above the street below
        /// which that spot is in shadow, so the shaders can shade streets, roofs and walls with a single read.
        /// Saved as an EXR, because the heights need more than 8 bits.
        /// </summary>
        static Texture2D BakeCityShadows(CityBuilder city)
        {
            int n = ShadowResolution;
            float texel = ShadowArea / n;
            float minX = SiteCentre.x - ShadowArea / 2, minZ = SiteCentre.y - ShadowArea / 2;
            var heights = new float[n * n];
            Vector2 s = new Vector2(SunDir.x, SunDir.z).normalized;
            float rise = SunDir.y / Mathf.Sqrt(1f - SunDir.y * SunDir.y);   // how fast a shadow's top climbs towards its caster

            for (int k = 0; k < city.casterTops.Count; k++)
            {
                Vector4 r = city.casterRects[k];
                float top = city.casterTops[k];
                float x0 = r.x - r.z, x1 = r.x + r.z, z0 = r.y - r.w, z1 = r.y + r.w;
                float reach = top / rise;
                int ix0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(x0, x0 - s.x * reach) - minX) / texel), 0, n - 1);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(x1, x1 - s.x * reach) - minX) / texel), 0, n - 1);
                int iz0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(z0, z0 - s.y * reach) - minZ) / texel), 0, n - 1);
                int iz1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(z1, z1 - s.y * reach) - minZ) / texel), 0, n - 1);
                for (int iz = iz0; iz <= iz1; iz++)
                {
                    float qz = minZ + (iz + 0.5f) * texel;
                    float tz0 = (z0 - qz) / s.y, tz1 = (z1 - qz) / s.y;
                    if (tz0 > tz1) { float swap = tz0; tz0 = tz1; tz1 = swap; }
                    if (tz1 < 0f) continue;
                    int row = iz * n;
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        // Walk from this spot towards the sun: where does the ray cross the caster's footprint?
                        float qx = minX + (ix + 0.5f) * texel;
                        float tx0 = (x0 - qx) / s.x, tx1 = (x1 - qx) / s.x;
                        if (tx0 > tx1) { float swap = tx0; tx0 = tx1; tx1 = swap; }
                        float enter = tx0 > tz0 ? tx0 : tz0;
                        float leave = tx1 < tz1 ? tx1 : tz1;
                        if (leave < 0f || enter > leave) continue;
                        float h = top - (enter > 0f ? enter : 0f) * rise;
                        if (h > heights[row + ix]) heights[row + ix] = h;
                    }
                }
            }
            // Nothing outside the baked square is shaded: keep the border clear so the clamped edge reads as sunlit.
            for (int i = 0; i < n; i++)
            {
                heights[i] = heights[(n - 1) * n + i] = 0f;
                heights[i * n] = heights[i * n + n - 1] = 0f;
            }

            var tex = new Texture2D(n, n, TextureFormat.RFloat, false, true);
            tex.SetPixelData(heights, 0);
            tex.Apply(false);
            byte[] exr = tex.EncodeToEXR(Texture2D.EXRFlags.CompressZIP);
            Object.DestroyImmediate(tex);

            string path = TexDir + "/CityShadow.exr";
            File.WriteAllBytes(path, exr);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = n;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            foreach (string platform in new[] { "Standalone", "Android" })
            {
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = platform, overridden = true, maxTextureSize = n, format = TextureImporterFormat.RHalf,
                    textureCompression = TextureImporterCompression.Uncompressed,
                });
            }
            importer.SaveAndReimport();
            var baked = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Debug.Log("[Acrophobia] Baked city shadows: " + baked.width + " px, " + baked.format + ", " + (exr.Length / 1024) + " KB.");
            return baked;
        }

        static void BuildCity(Transform root, Mesh cityMesh)
        {
            Transform city = Group("City", root);

            var buildings = new GameObject("Buildings");
            buildings.transform.SetParent(city, false);
            buildings.AddComponent<MeshFilter>().sharedMesh = cityMesh;
            var buildingRenderer = buildings.AddComponent<MeshRenderer>();
            var materials = new Material[SubCount];
            for (int i = 0; i < Facades.Length; i++) materials[i] = mFacades[i];
            materials[SubRoof] = mRoof;
            materials[SubSteel] = mSteel;
            buildingRenderer.sharedMaterials = materials;
            buildingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            buildingRenderer.receiveShadows = false;

            GameObject ground = Quad("Ground", city, new Vector3(0, -Height, 0), Quaternion.Euler(90, 0, 0), new Vector2(4000, 4000), mGround, true);
            ground.GetComponent<Renderer>().receiveShadows = false;

            // A tower crane on the skyline: two crossed lattice planes for the mast and for the jib.
            Transform crane = Group("Tower Crane", city);
            Vector3 foot = new Vector3(-118f, -Height, 150f);
            float mastTop = 46f;
            float mastHeight = mastTop + Height;
            Vector3 mastMid = new Vector3(foot.x, -Height + mastHeight / 2, foot.z);
            Quad("Crane Mast", crane, mastMid, Quaternion.identity, new Vector2(2.4f, mastHeight), mCraneMast, true);
            Quad("Crane Mast", crane, mastMid, Quaternion.Euler(0, 90, 0), new Vector2(2.4f, mastHeight), mCraneMast, true);
            Quaternion slew = Quaternion.Euler(0, 35f, 0);
            Vector3 jibMid = new Vector3(foot.x, mastTop + 1f, foot.z) + slew * new Vector3(22f, 0, 0);
            Quad("Crane Jib", crane, jibMid, slew * Quaternion.Euler(0, 0, 90), new Vector2(2.0f, 76f), mCraneJib, true);
            Quad("Crane Jib", crane, jibMid, slew * Quaternion.Euler(90, 0, 90), new Vector2(2.0f, 76f), mCraneJib, true);
            Box("Crane Cab", crane, new Vector3(foot.x, mastTop - 0.5f, foot.z) + slew * new Vector3(2.2f, 0, 0), new Vector3(2.2f, 2.4f, 2.0f), mSteelYellow, true, false)
                .transform.rotation = slew;
            Box("Crane Counterweight", crane, new Vector3(foot.x, mastTop + 0.2f, foot.z) + slew * new Vector3(-13f, 0, 0), new Vector3(4f, 2.4f, 2.2f), mSteelDark, true, false)
                .transform.rotation = slew;
            Vector3 jibTip = new Vector3(foot.x, mastTop + 1f, foot.z) + slew * new Vector3(60f, 0, 0);
            Beam("Crane Hook Line", crane, jibTip + slew * new Vector3(-18f, -1f, 0), jibTip + slew * new Vector3(-18f, -38f, 0), 0.12f, mSteelDark, true, false);
            Beam("Crane Tower Top", crane, new Vector3(foot.x, mastTop, foot.z), new Vector3(foot.x, mastTop + 6f, foot.z), 0.5f, mSteelYellow, true, false);
        }

        static float Lerp(System.Random rng, float a, float b)
        {
            return a + (b - a) * (float)rng.NextDouble();
        }

        // ------------------------------------------------------------------ lighting and sky

        static void BuildLighting(Transform root)
        {
            Transform lighting = Group("Lighting", root);
            Light sun = NewLight("Sun", lighting, new Vector3(0, 20, 0), LightType.Directional, SunColor, 1.15f, 0f);
            sun.transform.rotation = Quaternion.LookRotation(-SunDir);
            // Real shadows near the player (the hoist, the slab and what stands on it). The city's shadows are
            // baked: it is far outside the shadow distance, and a Quest could not afford them anyway.
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = 0.82f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = sun;
        }

        static void ApplyEnvironment()
        {
            RenderSettings.skybox = mSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.62f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.53f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.29f, 0.27f);
            // A clear day: nothing near the player is hazy, the far end of the city fades into the horizon.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.fogColor = FogColor;

            // A tiny flat cubemap for reflections, so metal looks the same in the Editor and on the headset
            // without baking anything.
            string path = TexDir + "/EnvReflection.asset";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null)
            {
                cube = new Cubemap(16, TextureFormat.RGBA32, false);
                AssetDatabase.CreateAsset(cube, path);
            }
            FillFace(cube, CubemapFace.PositiveY, new Color(0.42f, 0.55f, 0.82f));
            FillFace(cube, CubemapFace.NegativeY, new Color(0.30f, 0.30f, 0.29f));
            var side = new Color(0.66f, 0.70f, 0.78f);
            FillFace(cube, CubemapFace.PositiveX, side * 1.1f);
            FillFace(cube, CubemapFace.NegativeX, side * 0.9f);
            FillFace(cube, CubemapFace.PositiveZ, side * 0.9f);
            FillFace(cube, CubemapFace.NegativeZ, side * 1.1f);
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

        // ------------------------------------------------------------------ atmosphere: mist, wind, birds

        static BirdFlock BuildAtmosphere(Transform root, Dictionary<string, AudioClip> clips, out ParticleSystem streaks)
        {
            Transform atmosphere = Group("Atmosphere", root);

            // Wisps of low cloud drifting far below: a few very large, very faint sprites between the player and the street.
            var mistGo = new GameObject("Mist");
            mistGo.transform.SetParent(atmosphere, false);
            mistGo.transform.position = new Vector3(0, -95f, 40f);
            var mist = mistGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule mm = mist.main;
            mm.loop = true;
            mm.prewarm = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(34f, 46f);
            mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(110f, 210f);
            mm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.05f), new Color(0.95f, 0.97f, 1f, 0.11f));
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.maxParticles = 30;
            ParticleSystem.EmissionModule me = mist.emission;
            me.rateOverTime = 0.7f;
            ParticleSystem.ShapeModule ms = mist.shape;
            ms.shapeType = ParticleSystemShapeType.Box;
            ms.scale = new Vector3(650f, 40f, 650f);
            ParticleSystem.VelocityOverLifetimeModule mv = mist.velocityOverLifetime;
            mv.enabled = true;
            mv.space = ParticleSystemSimulationSpace.World;
            mv.x = new ParticleSystem.MinMaxCurve(3f, 6f);
            mv.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            mv.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            FadeInOut(mist);
            var mistRenderer = mistGo.GetComponent<ParticleSystemRenderer>();
            mistRenderer.sharedMaterial = mMist;
            mistRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            mistRenderer.maxParticleSize = 4f;
            mistRenderer.shadowCastingMode = ShadowCastingMode.Off;
            mistRenderer.receiveShadows = false;

            // Wind streaks around the plank: sparse normally, thick during a gust (HeightAmbience drives the rate).
            var streakGo = new GameObject("Wind Streaks");
            streakGo.transform.SetParent(atmosphere, false);
            streakGo.transform.position = new Vector3(-3.5f, 1.1f, PlankZ0 + PlankLength / 2);
            streaks = streakGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule sm = streaks.main;
            sm.loop = true;
            sm.prewarm = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            sm.startSpeed = 0f;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.024f);
            sm.startColor = new Color(1f, 0.95f, 0.9f, 0.32f);
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.maxParticles = 160;
            ParticleSystem.EmissionModule se = streaks.emission;
            se.rateOverTime = 5f;
            ParticleSystem.ShapeModule ss = streaks.shape;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = new Vector3(2f, 3.2f, 5.5f);
            ParticleSystem.VelocityOverLifetimeModule sv = streaks.velocityOverLifetime;
            sv.enabled = true;
            sv.space = ParticleSystemSimulationSpace.World;
            sv.x = new ParticleSystem.MinMaxCurve(7f, 11f);
            sv.y = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            sv.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            FadeInOut(streaks);
            var streakRenderer = streakGo.GetComponent<ParticleSystemRenderer>();
            streakRenderer.sharedMaterial = mStreak;
            streakRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            streakRenderer.lengthScale = 5f;
            streakRenderer.velocityScale = 0.05f;
            streakRenderer.shadowCastingMode = ShadowCastingMode.Off;
            streakRenderer.receiveShadows = false;

            // Birds wheeling far below the plank: something alive in the space between the player and the street.
            var gliderGo = new GameObject("Distant Birds");
            gliderGo.transform.SetParent(atmosphere, false);
            gliderGo.transform.position = new Vector3(4f, -75f, PlankZ0 + PlankLength / 2);
            var gliders = gliderGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule gm = gliders.main;
            gm.loop = true;
            gm.duration = 900f;
            gm.startLifetime = 900f;
            gm.startSpeed = 0f;
            gm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            gm.startColor = Color.white;
            gm.simulationSpace = ParticleSystemSimulationSpace.Local;
            gm.maxParticles = 16;
            ParticleSystem.EmissionModule ge = gliders.emission;
            ge.rateOverTime = 0f;
            ge.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            ParticleSystem.ShapeModule gs = gliders.shape;
            gs.shapeType = ParticleSystemShapeType.Circle;
            gs.radius = 42f;
            gs.radiusThickness = 0.7f;
            gs.rotation = new Vector3(90f, 0f, 0f);
            gs.randomPositionAmount = 14f;
            ParticleSystem.VelocityOverLifetimeModule gv = gliders.velocityOverLifetime;
            gv.enabled = true;
            gv.space = ParticleSystemSimulationSpace.Local;
            gv.x = new ParticleSystem.MinMaxCurve(0f);
            gv.y = new ParticleSystem.MinMaxCurve(0f);
            gv.z = new ParticleSystem.MinMaxCurve(0f);
            gv.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            gv.orbitalY = new ParticleSystem.MinMaxCurve(0.16f);
            gv.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            gv.radial = new ParticleSystem.MinMaxCurve(0f);
            var gliderRenderer = gliderGo.GetComponent<ParticleSystemRenderer>();
            gliderRenderer.sharedMaterial = mSpeck;
            gliderRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            gliderRenderer.shadowCastingMode = ShadowCastingMode.Off;
            gliderRenderer.receiveShadows = false;

            // Birds that swoop past the player (one of the scripted moments).
            Transform flock = Group("Birds", atmosphere);
            var birdList = new List<Transform>();
            for (int i = 0; i < 7; i++)
            {
                Transform bird = Group("Bird " + (i + 1), flock);
                Box("Body", bird, Vector3.zero, new Vector3(0.06f, 0.05f, 0.3f), mBird, false, false);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Transform wing = Group(sx < 0 ? "WingL" : "WingR", bird);
                    wing.localPosition = new Vector3(sx * 0.03f, 0.01f, 0.02f);
                    GameObject panel = Box("Wing", wing, Vector3.zero, new Vector3(0.34f, 0.008f, 0.15f), mBird, false, false);
                    panel.transform.localPosition = new Vector3(sx * 0.17f, 0, 0);
                }
                bird.position = new Vector3(8f + i, -14f, 6f);
                birdList.Add(bird);
            }
            AudioSource flutter = Source("Flutter Audio", flock, new Vector3(0, -3f, PlankZ0 + PlankLength / 2), null, false, 1f, 30f);
            var birds = flock.gameObject.AddComponent<BirdFlock>();
            birds.birds = birdList.ToArray();
            birds.flutterSource = flutter;
            birds.flutter = clips["wing_flutter"];
            return birds;
        }

        static void FadeInOut(ParticleSystem ps)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        // ------------------------------------------------------------------ audio

        static HeightAmbience BuildAudio(Transform root, Dictionary<string, AudioClip> clips, ParticleSystem streaks)
        {
            Transform audio = Group("Audio", root);
            var ambience = audio.gameObject.AddComponent<HeightAmbience>();

            ambience.windLow = Source("Wind Low", audio, Vector3.zero, clips["wind_low_loop"], true, 0f, 0f);
            ambience.windWhistle = Source("Wind Whistle", audio, Vector3.zero, clips["wind_whistle_loop"], true, 0f, 0f);
            ambience.city = Source("City", audio, Vector3.zero, clips["city_loop"], true, 0f, 0f);
            // The low-pass filters are what make the closed cage sound enclosed.
            ambience.windLow.gameObject.AddComponent<AudioLowPassFilter>();
            ambience.windWhistle.gameObject.AddComponent<AudioLowPassFilter>();
            ambience.city.gameObject.AddComponent<AudioLowPassFilter>();
            ambience.heartbeat = Source("Heartbeat", audio, Vector3.zero, clips["heartbeat_loop"], true, 0f, 0f);
            ambience.heartbeat.priority = 64;
            ambience.oneShots = Source("One Shots", audio, Vector3.zero, null, false, 0f, 0f);
            ambience.mastSource = Source("Mast Groan", audio, new Vector3(-1.3f, -5f, CageCentreZ), null, false, 1f, 30f);
            ambience.gustClips = new[] { clips["gust_1"], clips["gust_2"] };
            ambience.metalGroan = clips["metal_groan"];
            ambience.fallWhoosh = clips["fall_whoosh"];
            ambience.successChime = clips["success_chime"];
            ambience.windStreaks = streaks;
            return ambience;
        }

        // ------------------------------------------------------------------ level logic

        static void BuildLogic(Transform root, HoistElevator hoist, PlankSway plank, HeightAmbience ambience, GoalBeacon beacon, BirdFlock birds)
        {
            Transform logic = Group("Level Logic", root);
            var level = logic.gameObject.AddComponent<AcrophobiaLevel>();
            var fader = logic.gameObject.AddComponent<ScreenFader>();
            fader.fadeMaterial = mFade;

            Transform start = Group("Start Point", logic);
            Transform plankStart = Group("Plank Start", logic);
            plankStart.position = new Vector3(0, 0, PlankZ0);
            Transform plankEnd = Group("Plank End", logic);
            plankEnd.position = new Vector3(0, 0, PlankZ1);

            // Walk zones. Each is a little larger than the surface, because a head leans past the feet.
            Transform zones = Group("Walk Zones", logic);
            float hoistZ0 = CageBack - 0.2f, hoistZ1 = PlankZ0 + 0.12f;
            WalkZone zoneHoist = Zone("Zone Hoist", zones, new Vector3(0, 0, (hoistZ0 + hoistZ1) / 2), new Vector2(CageHalfWidth + 0.2f, (hoistZ1 - hoistZ0) / 2));
            WalkZone zonePlank = Zone("Zone Plank", zones, new Vector3(0, 0, (PlankZ0 + PlankZ1) / 2), new Vector2(PlankWidth / 2 + HeadTolerance, PlankLength / 2 + 0.15f));
            float slabZ0 = PlankZ1 - 0.2f, slabZ1 = PlankZ1 + TowerDepth;
            WalkZone zoneSlab = Zone("Zone Slab", zones, new Vector3(0, 0, (slabZ0 + slabZ1) / 2), new Vector2(TowerWidth / 2, (slabZ1 - slabZ0) / 2));
            float goalZ0 = PlankZ1 + GoalInset;
            WalkZone zoneGoal = Zone("Zone Goal", zones, new Vector3(0, 0, (goalZ0 + slabZ1) / 2), new Vector2(TowerWidth / 2, (slabZ1 - goalZ0) / 2));
            zoneGoal.gizmoColor = new Color(1f, 0.8f, 0.1f, 0.9f);

            // Head-locked message panel.
            Transform messageRoot = Group("Head Message", logic);
            var message = messageRoot.gameObject.AddComponent<HeadMessage>();
            GameObject backdrop = Quad("Backdrop", messageRoot, new Vector3(0, 0, 0.02f), Quaternion.identity, new Vector2(1.3f, 0.86f), mBackdrop, false);
            TextMeshPro label = Text("Text", messageRoot, Vector3.zero, Quaternion.identity, new Vector2(1.16f, 0.74f), "", Color.white, 0.75f);
            label.fontSharedMaterial = mTextOverlay;
            label.richText = true;
            message.label = label;
            message.backdrop = backdrop.GetComponent<Renderer>();

            // The glowing path used to line the level up with the room, and to find the way back after a fall.
            Transform guideRoot = Group("Calibration Guide", logic);
            var guide = guideRoot.gameObject.AddComponent<CalibrationGuide>();
            float pathLength = RequiredWalk + 0.3f;
            Quad("Path", guideRoot, new Vector3(0, 0.012f, pathLength / 2 - 0.3f), Quaternion.Euler(90, 0, 0), new Vector2(0.5f, pathLength), mGuidePath, false);
            Quad("Stand Here", guideRoot, new Vector3(0, 0.014f, 0), Quaternion.Euler(90, 0, 0), new Vector2(0.75f, 0.75f), mGuideRing, false);

            GameObject marker = Quad("Return Marker", logic, new Vector3(0, 0.016f, 0), Quaternion.Euler(90, 0, 0), new Vector2(0.9f, 0.9f), mGuideRing, false);

            level.startPoint = start;
            level.plankStart = plankStart;
            level.plankEnd = plankEnd;
            level.walkZones = new[] { zoneHoist, zonePlank, zoneSlab };
            level.goalZone = zoneGoal;
            level.hoist = hoist;
            level.plank = plank;
            level.ambience = ambience;
            level.beacon = beacon;
            level.birds = birds;
            level.fader = fader;
            level.message = message;
            level.guide = guide;
            level.returnMarker = marker;
            level.requiredWalkMetres = RequiredWalk;
            // The team's shared screens (Assets/Interaction) show the result and take the player back to the hub.
            level.showResultMessages = false;
            level.returnDelaySeconds = 2f;

            var push = logic.gameObject.AddComponent<GustPush>();
            push.level = level;
            push.ambience = ambience;
            push.edgeHalfWidth = PlankWidth / 2;
            level.gustPush = push;
            level.debris = builtDebris;
        }

        static WalkZone Zone(string name, Transform parent, Vector3 centre, Vector2 halfSize)
        {
            Transform t = Group(name, parent);
            t.position = centre;
            var zone = t.gameObject.AddComponent<WalkZone>();
            zone.halfSize = halfSize;
            return zone;
        }

        // ------------------------------------------------------------------ player

        static void BuildPlayer(Scene scene)
        {
            var player = new GameObject(PlayerName);
            SceneManager.MoveGameObjectToScene(player, scene);
            player.AddComponent<DesktopWalkRig>();

            GameObject rigPrefab = FindPackagePrefab("OVRCameraRig");
            GameObject rigGo;
            if (rigPrefab != null)
            {
                rigGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, player.transform);
            }
            else
            {
                Debug.LogWarning("[Acrophobia] OVRCameraRig prefab not found in the Meta XR SDK; building the rig from components.");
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

            // The city is far away: push the far plane out.
            foreach (Camera cam in rigGo.GetComponentsInChildren<Camera>(true))
            {
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 2500f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(cam); // keep the change as a prefab override
            }

            // Controller models, so the player can see their hands.
            GameObject controllerPrefab = FindPackagePrefab("OVRControllerPrefab");
            if (controllerPrefab != null)
            {
                AddController(controllerPrefab, rig.leftControllerAnchor, "LTouch");
                AddController(controllerPrefab, rig.rightControllerAnchor, "RTouch");
            }
            else
            {
                Debug.LogWarning("[Acrophobia] OVRControllerPrefab not found; the player will have no visible controllers.");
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

        // ------------------------------------------------------------------ textures

        /// <summary>Loads the photo textures and generates the small procedural ones. False if the photos are missing.</summary>
        static bool CreateTextures()
        {
            tSky = Art("Sky_Kloofendal.jpg", 4096, false, TextureWrapMode.Repeat, TextureWrapMode.Clamp, true);
            tFacades = new Texture2D[Facades.Length];
            for (int i = 0; i < Facades.Length; i++) tFacades[i] = Art(Facades[i].file + ".jpg");
            tRoad = Art("Road007.jpg");
            tPave = Art("Concrete034.jpg");
            tPaveNormal = Art("Concrete034_Normal.jpg", 1024, true);
            tBoard = Art("ScaffoldBoard.jpg", 1024, false, TextureWrapMode.Mirror, TextureWrapMode.Clamp);
            tBoardNormal = Art("ScaffoldBoard_Normal.jpg", 1024, true, TextureWrapMode.Mirror, TextureWrapMode.Clamp);
            tPlate = Art("DiamondPlate008A.jpg");
            tPlateNormal = Art("DiamondPlate008A_Normal.jpg", 1024, true);
            tSteel = Art("CorrugatedSteel007A.jpg");
            tSteelNormal = Art("CorrugatedSteel007A_Normal.jpg", 1024, true);
            if (tSky == null || tRoad == null || tPave == null || tBoard == null || tPlate == null || tSteel == null ||
                System.Array.IndexOf(tFacades, null) >= 0)
            {
                EditorUtility.DisplayDialog("Acrophobia", "Photo textures are missing from " + ArtDir + ".\nPull the repository again (the images are stored with Git LFS: run 'git lfs pull').", "OK");
                return false;
            }

            tHazard = SaveTexture("Hazard", MakeTexture(64, 64, false, (x, y) =>
                ((x + y) / 16) % 2 == 0 ? new Color(0.95f, 0.76f, 0.05f) : new Color(0.06f, 0.06f, 0.06f)));
            tShroud = SaveTexture("Shroud", MakeTexture(32, 128, false, (x, y) =>
            {
                // One tile = 1.5 m of shaft wall: a bright seam at the bottom, rivets, and vertical streaks.
                float g = 0.10f + 0.05f * Mathf.PerlinNoise(x * 0.9f, y * 0.04f);
                if (y < 3) g = 0.34f;
                else if (y < 5) g = 0.04f;
                if ((y == 9 || y == 10) && (x % 8 == 3 || x % 8 == 4)) g = 0.3f;
                if (y > 60 && y < 66) g += 0.05f;
                return new Color(g, g * 1.02f, g * 1.08f, 1f);
            }));
            tSoft = SaveTexture("SoftBlob", MakeTexture(64, 64, true, (x, y) =>
            {
                float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }));
            tStreak = SaveTexture("Streak", MakeTexture(64, 16, true, (x, y) =>
            {
                float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 16f;
                float across = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f);
                return new Color(1f, 1f, 1f, across * across * Mathf.Sin(u * Mathf.PI));
            }));
            tBeam = SaveTexture("Beam", MakeTexture(64, 16, true, (x, y) =>
            {
                // Bright at the lamp (u = 0), fading out along the beam.
                float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 16f;
                float across = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f);
                return new Color(1f, 1f, 1f, Mathf.Pow(1f - u, 1.6f) * across * across);
            }));
            tSoft.wrapMode = TextureWrapMode.Clamp;
            tStreak.wrapMode = TextureWrapMode.Clamp;
            tBeam.wrapMode = TextureWrapMode.Clamp;
            return true;
        }

        /// <summary>
        /// A photo texture from the Art folder, with its import settings set the way the level needs them
        /// (so the settings live here in code, not in each person's Editor).
        /// </summary>
        static Texture2D Art(string file, int maxSize = 1024, bool normalMap = false,
            TextureWrapMode wrapU = TextureWrapMode.Repeat, TextureWrapMode wrapV = TextureWrapMode.Repeat, bool highQuality = false)
        {
            string path = ArtDir + "/" + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[Acrophobia] Missing texture: " + path);
                return null;
            }
            TextureImporterType type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            TextureImporterCompression compression = highQuality ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
            if (importer.textureType != type || importer.sRGBTexture == normalMap || !importer.mipmapEnabled || importer.maxTextureSize != maxSize ||
                importer.wrapModeU != wrapU || importer.wrapModeV != wrapV || importer.anisoLevel != 8 || importer.textureCompression != compression ||
                importer.filterMode != FilterMode.Trilinear)
            {
                importer.textureType = type;
                importer.sRGBTexture = !normalMap;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = maxSize;
                importer.wrapModeU = wrapU;
                importer.wrapModeV = wrapV;
                importer.anisoLevel = 8;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = compression;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D MakeTexture(int width, int height, bool alpha, System.Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(width, height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel(x, y);
            tex.SetPixels(pixels);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(true);
            return tex;
        }

        /// <summary>Saves (or overwrites in place, keeping references) a generated texture as an asset.</summary>
        static Texture2D SaveTexture(string name, Texture2D tex)
        {
            string path = TexDir + "/" + name + ".asset";
            tex.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(tex, path);
                return tex;
            }
            EditorUtility.CopySerialized(tex, existing);
            Object.DestroyImmediate(tex);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // ------------------------------------------------------------------ meshes

        static void CreateMeshes()
        {
            boxMeshes.Clear();
            plankMesh = SaveMesh("Plank", BuildPlankMesh(PlankLength + 2 * PlankOverlap, PlankWidth, PlankThickness, Mathf.CeilToInt((PlankLength + 2 * PlankOverlap) * 10)));
            clothMesh = SaveMesh("Cloth", BuildClothMesh(18, 6));
        }

        static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = MeshDir + "/" + name + ".asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>
        /// A board running along +Z from 0 to 'length', bottom at y = 0 and top at y = thickness,
        /// cut into segments so PlankSway can bend it.
        /// </summary>
        static Mesh BuildPlankMesh(float length, float width, float thickness, int segments)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float hw = width / 2;
            // The board photo runs along U (2.4 m per copy, mirrored at each repeat) with the board's width along V.
            const float grainMetres = 2.4f;

            // Four long faces: top, bottom, left, right. Each gets its own vertices for crisp edges.
            var faces = new[]
            {
                new { a = new Vector3(-hw, thickness, 0), b = new Vector3(hw, thickness, 0), n = Vector3.up, u0 = 0.03f, u1 = 0.97f },
                new { a = new Vector3(hw, 0, 0), b = new Vector3(-hw, 0, 0), n = Vector3.down, u0 = 0.03f, u1 = 0.97f },
                new { a = new Vector3(-hw, 0, 0), b = new Vector3(-hw, thickness, 0), n = Vector3.left, u0 = 0.03f, u1 = 0.18f },
                new { a = new Vector3(hw, thickness, 0), b = new Vector3(hw, 0, 0), n = Vector3.right, u0 = 0.03f, u1 = 0.18f },
            };
            foreach (var face in faces)
            {
                int start = vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float z = length * i / segments;
                    vertices.Add(face.a + Vector3.forward * z);
                    vertices.Add(face.b + Vector3.forward * z);
                    normals.Add(face.n);
                    normals.Add(face.n);
                    uvs.Add(new Vector2(z / grainMetres, face.u0));
                    uvs.Add(new Vector2(z / grainMetres, face.u1));
                }
                for (int i = 0; i < segments; i++)
                {
                    int v = start + i * 2;
                    triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 1);
                    triangles.Add(v + 1); triangles.Add(v + 2); triangles.Add(v + 3);
                }
            }

            // End caps.
            for (int end = 0; end < 2; end++)
            {
                float z = end == 0 ? 0f : length;
                int start = vertices.Count;
                vertices.Add(new Vector3(-hw, 0, z));
                vertices.Add(new Vector3(hw, 0, z));
                vertices.Add(new Vector3(hw, thickness, z));
                vertices.Add(new Vector3(-hw, thickness, z));
                Vector3 n = end == 0 ? Vector3.back : Vector3.forward;
                for (int i = 0; i < 4; i++) normals.Add(n);
                uvs.Add(new Vector2(0.4f, 0.03f)); uvs.Add(new Vector2(0.4f, 0.97f)); uvs.Add(new Vector2(0.42f, 0.97f)); uvs.Add(new Vector2(0.42f, 0.03f));
                if (end == 0)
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

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();   // for the normal map
            return mesh;
        }

        /// <summary>
        /// A box (centred on its origin) whose texture repeats every 'tile' metres on every face.
        /// Unity's own cube stretches one copy of the texture over each face, whatever its size.
        /// </summary>
        static Mesh BuildBoxMesh(Vector3 size, float tile)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Vector3 e = size / 2;
            // Each face: its normal and the two half-extent vectors that span it.
            var faces = new[]
            {
                new[] { Vector3.right, Vector3.forward * e.z, Vector3.up * e.y },
                new[] { Vector3.left, Vector3.back * e.z, Vector3.up * e.y },
                new[] { Vector3.forward, Vector3.left * e.x, Vector3.up * e.y },
                new[] { Vector3.back, Vector3.right * e.x, Vector3.up * e.y },
                new[] { Vector3.up, Vector3.right * e.x, Vector3.forward * e.z },
                new[] { Vector3.down, Vector3.right * e.x, Vector3.back * e.z },
            };
            foreach (Vector3[] face in faces)
            {
                Vector3 n = face[0], u = face[1], v = face[2];
                Vector3 centre = Vector3.Scale(n, e);
                float uSpan = 2 * u.magnitude / tile, vSpan = 2 * v.magnitude / tile;
                int start = vertices.Count;
                vertices.Add(centre - u - v); uvs.Add(new Vector2(0, 0));
                vertices.Add(centre + u - v); uvs.Add(new Vector2(uSpan, 0));
                vertices.Add(centre + u + v); uvs.Add(new Vector2(uSpan, vSpan));
                vertices.Add(centre - u + v); uvs.Add(new Vector2(0, vSpan));
                for (int i = 0; i < 4; i++) normals.Add(n);
                // Unity draws the side of a triangle whose corners run clockwise.
                if (Vector3.Dot(Vector3.Cross(u, v), n) > 0f)
                {
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
                else
                {
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                    triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>A flat grid in the XY plane: x from 0 (fixed edge) to 1 (free edge), y from -0.5 to 0.5.</summary>
        static Mesh BuildClothMesh(int columns, int rows)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= columns; c++)
                {
                    float u = (float)c / columns, v = (float)r / rows;
                    vertices.Add(new Vector3(u, v - 0.5f, 0));
                    normals.Add(Vector3.back);
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int i = r * (columns + 1) + c;
                    triangles.Add(i); triangles.Add(i + columns + 1); triangles.Add(i + 1);
                    triangles.Add(i + 1); triangles.Add(i + columns + 1); triangles.Add(i + columns + 2);
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            // The shader moves the vertices, so give the bounds room for the flutter.
            mesh.bounds = new Bounds(new Vector3(0.5f, 0, 0), new Vector3(1.2f, 1.3f, 0.8f));
            return mesh;
        }

        // ------------------------------------------------------------------ materials

        static void CreateMaterials()
        {
            // Painted steel: the photo is white paint with rust coming through, tinted to each paint colour.
            mSteelYellow = Lit("Steel_Yellow", new Color(0.93f, 0.66f, 0.09f), 0.4f, 0.1f);
            mSteelDark = Lit("Steel_Dark", new Color(0.15f, 0.16f, 0.18f), 0.4f, 0.3f);
            mSheet = Lit("Sheet_Metal", new Color(0.6f, 0.65f, 0.72f), 0.35f, 0.25f, null, tSteel, tSteelNormal);
            mPlate = Lit("Tread_Plate", new Color(0.62f, 0.63f, 0.66f), 0.45f, 0.6f, null, tPlate, tPlateNormal);
            mMast = Lit("Mast_RedOxide", new Color(0.62f, 0.22f, 0.13f), 0.3f, 0.1f);
            mConcrete = Lit("Concrete", new Color(0.8f, 0.79f, 0.77f), 0.1f, 0f, null, tPave, tPaveNormal);
            mConcrete.SetTextureScale("_BaseMap", Vector2.one);
            mInterior = Lit("Interior_Dark", new Color(0.05f, 0.05f, 0.055f), 0f);
            mWood = Lit("Plank_Wood", Color.white, 0.15f, 0f, null, tBoard, tBoardNormal);
            mHazard = Lit("Hazard_Stripes", Color.white, 0.25f, 0f, null, tHazard);
            mHazard.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
            mPaintYellow = Lit("Paint_Yellow", new Color(0.9f, 0.72f, 0.08f), 0.2f);
            mPaintGreen = Lit("Paint_Green", new Color(0.15f, 0.75f, 0.35f), 0.2f, 0f, new Color(0.05f, 0.35f, 0.14f));
            mLampOn = Lit("Lamp_On", new Color(1f, 0.95f, 0.85f), 0.2f, 0f, new Color(1.6f, 1.4f, 1.1f));
            mBeaconLamp = Lit("Beacon_Lamp", new Color(1f, 0.55f, 0.05f), 0.6f, 0f, new Color(1.5f, 0.8f, 0.08f));
            mShroud = Lit("Shaft_Shroud", Color.white, 0.2f, 0.2f, null, tShroud);
            mShroud.SetTextureScale("_BaseMap", new Vector2(1f, (ShroudTravel + 3f) / 1.5f));
            mPlywood = Lit("Plywood", new Color(0.68f, 0.53f, 0.34f), 0.1f);
            mBag = Lit("Cement_Bag", new Color(0.72f, 0.7f, 0.63f), 0.05f);
            mBucket = Lit("Bucket_Blue", new Color(0.1f, 0.25f, 0.6f), 0.5f);
            mBird = Lit("Bird", new Color(0.03f, 0.03f, 0.035f), 0.1f);
            mBlack = Lit("Black", new Color(0.02f, 0.02f, 0.02f), 0.3f);
            mButtonGreen = Lit("Button_Green", new Color(0.1f, 0.7f, 0.2f), 0.4f, 0f, new Color(0.05f, 0.5f, 0.1f));
            mButtonRed = Lit("Button_Red", new Color(0.8f, 0.08f, 0.05f), 0.4f, 0f, new Color(0.6f, 0.04f, 0.02f));
            mSignWhite = Lit("Sign_White", new Color(0.9f, 0.9f, 0.88f), 0.2f);
            mRope = Lit("Rope", new Color(0.55f, 0.45f, 0.28f), 0.05f);

            mSky = Custom("Sky_Day", "Outlastaphobia/Photo Sky");
            mSky.SetTexture("_SkyTex", tSky);
            mSky.SetFloat("_SkyRotation", SkyRotation);
            mSky.SetFloat("_Exposure", 1f);
            mSky.SetColor("_HorizonColor", FogColor);

            mFacades = new Material[Facades.Length];
            for (int i = 0; i < Facades.Length; i++)
                mFacades[i] = FacadeMaterial("City_" + Facades[i].file, tFacades[i], Facades[i].glassLevel, Facades[i].glassStrength);
            mRoof = FacadeMaterial("City_Roof", tPave, 0f, 0f);
            mSteel = FacadeMaterial("City_Steel", tSteel, 0f, 0f);

            mGround = Custom("City_Ground", "Outlastaphobia/City Ground");
            mGround.SetTexture("_RoadTex", tRoad);
            mGround.SetTexture("_PaveTex", tPave);
            mGround.SetTexture("_BlockTex", tBlocks);
            mGround.SetVector("_BlockTexInfo", new Vector4(CityFar + 0.5f, 1f / (2 * CityFar + 1), 0, 0));
            mGround.SetFloat("_BlockSize", BlockSize);
            mGround.SetFloat("_StreetWidth", StreetWidth);
            mGround.SetFloat("_Sidewalk", Sidewalk);
            // Street centre lines run half a block away from the block centres.
            mGround.SetVector("_GridOffset", new Vector4(SiteCentre.x + BlockSize / 2, SiteCentre.y + BlockSize / 2, 0, 0));
            float lot = (BlockSize - StreetWidth) / 2;
            mGround.SetVector("_SiteRect", new Vector4(SiteCentre.x, SiteCentre.y, lot, lot));
            // Set every colour here: a material that already exists keeps its old values otherwise.
            mGround.SetColor("_PaveColor", new Color(0.74f, 0.73f, 0.70f));
            mGround.SetColor("_LotColor", new Color(0.50f, 0.50f, 0.50f));
            mGround.SetColor("_GrassColor", new Color(0.30f, 0.42f, 0.17f));
            mGround.SetColor("_TreeColor", new Color(0.17f, 0.30f, 0.10f));
            mGround.SetColor("_SiteColor", new Color(0.56f, 0.47f, 0.36f));
            mGround.SetFloat("_CarSpacing", 26f);
            mGround.SetFloat("_CarSpeed", 11f);
            mGround.SetFloat("_CarDensity", 0.55f);
            SetCityLight(mGround);

            // Wire mesh: the cell counts are chosen so a cell is about 4 cm on each panel.
            mMeshSide = WireMaterial("Mesh_CageSide", new Color(0.62f, 0.64f, 0.68f), 1f, new Vector2((CageDepth - 0.06f) / 0.04f, (CageHeight - 0.9f) / 0.04f), 0.13f);
            mMeshBack = WireMaterial("Mesh_CageBack", new Color(0.62f, 0.64f, 0.68f), 1f, new Vector2((2 * CageHalfWidth - 0.06f) / 0.04f, (CageHeight - 0.9f) / 0.04f), 0.13f);
            mMeshGate = WireMaterial("Mesh_GateWindow", new Color(0.62f, 0.64f, 0.68f), 1f, new Vector2(0.84f / 0.04f, 0.37f / 0.04f), 0.13f);
            float fenceLength = TowerWidth / 2 - 0.75f;
            mFence = WireMaterial("Mesh_SafetyFence", new Color(1f, 0.42f, 0.08f), 0f, new Vector2(fenceLength / 0.08f, 1f / 0.08f), 0.16f);
            mTruss = WireMaterial("Mesh_MastTruss", new Color(0.55f, 0.2f, 0.12f), 2f, new Vector2(1f, (Height - 12f) / 1.5f), 0.09f);
            mCraneMast = WireMaterial("Mesh_CraneMast", new Color(0.75f, 0.55f, 0.1f), 2f, new Vector2(1f, (Height + 46f) / 2.4f), 0.12f);
            mCraneJib = WireMaterial("Mesh_CraneJib", new Color(0.75f, 0.55f, 0.1f), 2f, new Vector2(1f, 76f / 2f), 0.12f);

            mFlag = ClothMaterial("Cloth_Flag", new Color(1f, 0.38f, 0.04f), 0f, 0.07f, 7f);
            mTarp = ClothMaterial("Cloth_Tarp", new Color(0.20f, 0.36f, 0.28f), 0f, 0.09f, 5f);
            mTape = ClothMaterial("Cloth_CautionTape", new Color(0.95f, 0.78f, 0.05f), 9f, 0.05f, 10f);

            mMist = Sprite("Sprite_Mist", tSoft, Color.white, false, false, 0f);
            mStreak = Sprite("Sprite_WindStreak", tStreak, Color.white, true, false, 0f);
            mBeam = Sprite("Sprite_BeaconBeam", tBeam, new Color(1f, 0.55f, 0.05f, 0.5f), true, false, 0f);
            mHaloBeacon = Sprite("Sprite_BeaconHalo", tSoft, new Color(1f, 0.55f, 0.05f, 0.55f), true, true, 0f);
            mSpeck = Sprite("Sprite_BirdSpeck", tSoft, new Color(0.04f, 0.04f, 0.05f, 0.9f), false, false, 0f);

            mFade = Custom("Overlay_Fade", "Outlastaphobia/Overlay Color");
            mFade.SetColor("_Color", new Color(0, 0, 0, 0));
            mFade.renderQueue = 4000;
            mBackdrop = Custom("Overlay_MessageBackdrop", "Outlastaphobia/Overlay Color");
            mBackdrop.SetColor("_Color", new Color(0.02f, 0.03f, 0.06f, 0.82f));
            mBackdrop.renderQueue = 4003;
            mGuidePath = Custom("Overlay_GuidePath", "Outlastaphobia/Overlay Guide");
            mGuidePath.SetFloat("_Style", 0f);
            mGuidePath.SetFloat("_Length", RequiredWalk + 0.3f);
            mGuidePath.SetColor("_Color", new Color(0.2f, 0.9f, 1f, 1f));
            mGuidePath.renderQueue = 4001;
            mGuideRing = Custom("Overlay_GuideRing", "Outlastaphobia/Overlay Guide");
            mGuideRing.SetFloat("_Style", 1f);
            mGuideRing.SetColor("_Color", new Color(0.3f, 1f, 0.6f, 1f));
            mGuideRing.renderQueue = 4002;

            // Message text: TextMeshPro's overlay shader draws on top of the fade.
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
            EditorUtility.SetDirty(mTextOverlay);
        }

        static Material FacadeMaterial(string name, Texture2D texture, float glassLevel, float glassStrength)
        {
            Material m = Custom(name, "Outlastaphobia/City Facade");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_Tint", Color.white);
            m.SetFloat("_GlassLevel", glassLevel);
            m.SetFloat("_GlassStrength", glassStrength);
            m.SetTexture("_SkyTex", tSky);
            m.SetFloat("_SkyRotation", SkyRotation);
            m.SetFloat("_GroundY", -Height);
            m.SetColor("_AmbientGround", AmbientGround);
            SetCityLight(m);
            return m;
        }

        /// <summary>The fixed daylight and the baked shadows, for the shaders that draw the city.</summary>
        static void SetCityLight(Material m)
        {
            m.SetVector("_SunDir", SunDir);
            m.SetColor("_SunColor", SunColor);
            m.SetColor("_AmbientSky", AmbientSky);
            m.SetTexture("_ShadowTex", tShadow);
            m.SetVector("_ShadowRect", new Vector4(SiteCentre.x - ShadowArea / 2, SiteCentre.y - ShadowArea / 2, 1f / ShadowArea, 1f / ShadowArea));
        }

        /// <summary>Assets that earlier versions of the level generated and this one no longer uses.</summary>
        static void DeleteObsoleteAssets()
        {
            string[] obsolete =
            {
                MatDir + "/Sky_Dusk.mat", MatDir + "/City_Buildings.mat", MatDir + "/Tower_Shell.mat", MatDir + "/Sprite_HaloWarm.mat",
                MatDir + "/Sprite_HaloWorkLight.mat", MatDir + "/Sprite_HaloWarningRed.mat", TexDir + "/Wood.asset", TexDir + "/Concrete.asset",
            };
            foreach (string path in obsolete)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
        }

        static void SetSun(Material m)
        {
            m.SetVector("_SunDir", SunDir);
            m.SetColor("_SunColor", SunColor);
            m.SetColor("_AmbientColor", AmbientShader);
        }

        static Material WireMaterial(string name, Color color, float pattern, Vector2 cells, float thickness)
        {
            Material m = Custom(name, "Outlastaphobia/Wire Mesh");
            SetSun(m);
            m.SetColor("_Color", color);
            m.SetFloat("_Pattern", pattern);
            m.SetVector("_Cells", new Vector4(cells.x, cells.y, 0, 0));
            m.SetFloat("_Thickness", thickness);
            return m;
        }

        static Material ClothMaterial(string name, Color color, float stripes, float amplitude, float waves)
        {
            Material m = Custom(name, "Outlastaphobia/Wind Cloth");
            SetSun(m);
            m.SetColor("_Color", color);
            m.SetFloat("_Stripes", stripes);
            m.SetFloat("_Amplitude", amplitude);
            m.SetFloat("_Waves", waves);
            return m;
        }

        static Material Sprite(string name, Texture2D texture, Color color, bool additive, bool billboard, float blinkPeriod)
        {
            Material m = Custom(name, "Outlastaphobia/Soft Sprite");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_Color", color);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.SetFloat("_Billboard", billboard ? 1f : 0f);
            m.SetVector("_Blink", new Vector4(blinkPeriod, 0.35f, 0, 0));
            return m;
        }

        static Material Custom(string name, string shaderName)
        {
            string path = MatDir + "/" + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) Debug.LogError("[Acrophobia] Shader not found: " + shaderName);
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

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null, Texture texture = null, Texture normal = null)
        {
            Material m = Custom(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BaseMap", texture);
            m.SetTexture("_BumpMap", normal);
            if (normal != null) m.EnableKeyword("_NORMALMAP");
            else m.DisableKeyword("_NORMALMAP");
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

        static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>A cube with no collider. 'centre' is a world position.</summary>
        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material material, bool isStatic, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.transform.localScale = size;
            Finish(go, material, isStatic, shadows);
            return go;
        }

        /// <summary>
        /// Like Box, but the material's texture repeats every 'tile' metres instead of being stretched over each face.
        /// Use it for anything large enough for the stretching to show.
        /// </summary>
        static GameObject TexBox(string name, Transform parent, Vector3 centre, Vector3 size, Material material, bool isStatic, float tile, bool shadows = true)
        {
            string key = string.Format(CultureInfo.InvariantCulture, "Box_{0:0.###}x{1:0.###}x{2:0.###}_t{3:0.###}", size.x, size.y, size.z, tile).Replace('.', 'p');
            Mesh mesh;
            if (!boxMeshes.TryGetValue(key, out mesh) || mesh == null)
            {
                mesh = SaveMesh(key, BuildBoxMesh(size, tile));
                boxMeshes[key] = mesh;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            Finish(go, material, isStatic, shadows);
            return go;
        }

        /// <summary>A square bar from point a to point b.</summary>
        static GameObject Beam(string name, Transform parent, Vector3 a, Vector3 b, float thickness, Material material, bool isStatic, bool shadows)
        {
            GameObject go = Box(name, parent, (a + b) / 2, new Vector3(thickness, thickness, Vector3.Distance(a, b)), material, false, shadows);
            go.transform.rotation = Quaternion.LookRotation(b - a);
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Cylinder(string name, Transform parent, Vector3 centre, float radius, float height, Quaternion rotation, Material material, bool isStatic, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 2 m tall, 1 m wide
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = new Vector3(radius * 2, height / 2, radius * 2);
            Finish(go, material, isStatic, shadows);
            return go;
        }

        /// <summary>A flat quad. With an identity rotation it stands upright, facing -Z. No shadows.</summary>
        static GameObject Quad(string name, Transform parent, Vector3 centre, Quaternion rotation, Vector2 size, Material material, bool isStatic)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Finish(go, material, isStatic, false);
            go.GetComponent<Renderer>().receiveShadows = false;
            return go;
        }

        /// <summary>A piece of cloth. 'corner' is the middle of its fixed edge; it extends along the rotation's +X.</summary>
        static GameObject Cloth(string name, Transform parent, Vector3 corner, Quaternion rotation, Vector2 size, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(corner, rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = clothMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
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
            go.transform.SetPositionAndRotation(position, rotation); // TMP reads correctly from the object's -Z side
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
        static AudioSource Source(string name, Transform parent, Vector3 position, AudioClip clip, bool loop, float spatialBlend, float maxDistance)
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
                source.minDistance = 0.8f;
                source.maxDistance = Mathf.Max(2f, maxDistance);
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
