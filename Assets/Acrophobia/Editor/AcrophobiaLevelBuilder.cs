// Outlastaphobia - Level 1: Acrophobia. Scene generator.
// Menu: Tools > Outlastaphobia > Acrophobia > Build Acrophobia Level
//
// Builds the whole level into Assets/Scenes/Acrophobia.unity under one "Acrophobia_Level" root
// (plus an "Acrophobia_Player" test rig). Rebuilding replaces only those two objects.
// Generated assets (materials, textures, meshes, sounds) go in Assets/Scenes/Acrophobia/.
//
// The setting: a construction hoist climbs the outside of an unfinished tower. At level 57 the
// landing bridge is missing; a single scaffold plank crosses the gap to the top slab, where a
// warning beacon marks the goal. Everything is built from primitives and procedural shaders.

using System.Collections.Generic;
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

        // ---- Layout, in metres. Origin = where the player stands in the hoist; +Z = along the plank. ----
        // The player really walks this, so the total (about 3 m) has to fit in the real room.
        // To use a smaller room, shorten PlankLength and rebuild.
        const float PlankLength = 2.0f;      // the open gap to cross
        const float PlankWidth = 0.30f;
        const float PlankThickness = 0.045f;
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
        static readonly Vector2 SiteCentre = new Vector2(0f, 10f);

        static float PlankZ0 => CageFront + SillDepth;                  // hoist edge of the gap
        static float PlankZ1 => PlankZ0 + PlankLength;                  // tower edge of the gap
        static float RequiredWalk => PlankZ1 + GoalInset + 0.15f;       // floor needed in front of the player
        static float CageCentreZ => (CageBack + CageFront) * 0.5f;
        static float CageDepth => CageFront - CageBack;

        static readonly Vector3 SunDir = new Vector3(-0.62f, 0.16f, 0.77f).normalized; // towards the sun
        static readonly Color SunColor = new Color(1f, 0.62f, 0.38f);
        static readonly Color AmbientShader = new Color(0.30f, 0.31f, 0.44f);
        static readonly Color FogColor = new Color(0.40f, 0.31f, 0.36f);

        // Lit materials
        static Material mSteelYellow, mSteelDark, mSheet, mMast, mConcrete, mInterior, mWood, mHazard, mPaintYellow,
            mPaintGreen, mLampOn, mBeaconLamp, mShroud, mPlywood, mBag, mBucket, mBird, mBlack, mButtonGreen, mButtonRed, mSignWhite, mRope;
        // Custom-shader materials
        static Material mSky, mCity, mTowerShell, mGround, mMeshSide, mMeshBack, mMeshGate, mFence, mTruss, mCraneMast, mCraneJib,
            mFlag, mTarp, mTape, mMist, mStreak, mBeam, mHaloWarm, mHaloRed, mHaloBeacon, mHaloWork,
            mFade, mBackdrop, mGuidePath, mGuideRing, mTextOverlay;

        static Texture2D tWood, tConcrete, tHazard, tShroud, tSoft, tStreak, tBeam;
        static Mesh plankMesh, clothMesh;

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
            CreateTextures();
            CreateMeshes();
            CreateMaterials();

            Transform root = new GameObject(RootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            HoistElevator hoist = BuildHoist(root, clips);
            PlankSway plank = BuildPlank(root, clips);
            BuildTower(root);
            GoalBeacon beacon = BuildGoal(root);
            BuildCity(root);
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
            Box("Floor Plate", cage, new Vector3(0, -0.03f, zc + 0.015f), new Vector3(2 * w + 0.12f, 0.06f, depth + 0.09f), mSteelDark, false);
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
            Light lamp = NewLight("Cage Light", cage, new Vector3(0, h - 0.25f, zc), LightType.Point, new Color(1f, 0.9f, 0.74f), 1.4f, 3.2f);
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
            Quad("Mast Warning Light", mast, new Vector3(cx, top + 0.75f, cz), Quaternion.identity, new Vector2(0.7f, 0.7f), mHaloRed, false);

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
            sway.creakSource = creak;
            sway.creaks = new[] { clips["creak_1"], clips["creak_2"], clips["creak_3"], clips["creak_4"] };
            sway.crack = clips["plank_crack"];
            return sway;
        }

        // ------------------------------------------------------------------ tower (the far side)

        static void BuildTower(Transform root)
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
            Box("Top Slab", structure, new Vector3(0, -0.15f, cz), new Vector3(TowerWidth, 0.3f, TowerDepth), mConcrete, true);
            Box("Slab Edge Paint", structure, new Vector3(0, 0.002f, fz + 0.07f), new Vector3(TowerWidth, 0.004f, 0.14f), mPaintYellow, true, false);
            for (int k = 1; k <= realFloors; k++)
                Box("Floor Slab " + k, structure, new Vector3(0, -k * FloorSpacing - 0.15f, cz), new Vector3(TowerWidth, 0.3f, TowerDepth), mConcrete, true, k <= 2);

            float colY = -0.3f - (realDepth - 0.3f) / 2;
            float colH = realDepth - 0.3f;
            float[] colX = { -halfW + 0.4f, -halfW / 2, 0f, halfW / 2, halfW - 0.4f };
            foreach (float x in colX)
            {
                Box("Column Front", structure, new Vector3(x, colY, fz + 0.4f), new Vector3(0.6f, colH, 0.6f), mConcrete, true);
                Box("Column Back", structure, new Vector3(x, colY, fz + TowerDepth - 0.4f), new Vector3(0.6f, colH, 0.6f), mConcrete, true, false);
            }
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 1; i <= 2; i++)
                    Box("Column Side", structure, new Vector3(sx * (halfW - 0.4f), colY, fz + i * TowerDepth / 3f), new Vector3(0.6f, colH, 0.6f), mConcrete, true, false);
            // Something dark inside so the open floors do not show the sky through the building.
            Box("Interior", structure, new Vector3(0, colY, cz + 0.4f), new Vector3(TowerWidth - 1.6f, colH, TowerDepth - 2.4f), mInterior, true, false);
            // Below the real floors: one box, with the floors drawn by the City Building shader.
            float shellH = Height - realDepth;
            Box("Tower Shell", structure, new Vector3(0, -realDepth - shellH / 2, cz), new Vector3(TowerWidth, shellH, TowerDepth), mTowerShell, true, false);

            // Column stubs with starter bars where the next floor will go.
            foreach (float x in new[] { -halfW + 0.4f, -halfW / 2, halfW / 2, halfW - 0.4f })
            {
                Box("Column Stub", structure, new Vector3(x, 0.5f, fz + 0.4f), new Vector3(0.6f, 1.0f, 0.6f), mConcrete, true);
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
            Quad("Work Light Glow", props, lightPos + lightRot * new Vector3(0, 0, 0.08f), Quaternion.identity, new Vector2(1.1f, 1.1f), mHaloWork, false);
            Light spot = NewLight("Work Light", head, lightPos, LightType.Spot, new Color(0.85f, 0.92f, 1f), 3.2f, 10f);
            spot.transform.rotation = lightRot;
            spot.spotAngle = 75f;
            spot.innerSpotAngle = 45f;
            spot.shadows = LightShadows.None;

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

        static void BuildCity(Transform root)
        {
            Transform city = Group("City", root);

            List<Vector3> towerTops;
            Mesh cityMesh = SaveMesh("CityBuildings", BuildCityMesh(out towerTops));
            var buildings = new GameObject("Buildings");
            buildings.transform.SetParent(city, false);
            buildings.AddComponent<MeshFilter>().sharedMesh = cityMesh;
            var buildingRenderer = buildings.AddComponent<MeshRenderer>();
            buildingRenderer.sharedMaterial = mCity;
            buildingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            buildingRenderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(buildings, StaticEditorFlags.BatchingStatic);

            GameObject ground = Quad("Ground", city, new Vector3(0, -Height, 0), Quaternion.Euler(90, 0, 0), new Vector2(4000, 4000), mGround, true);
            ground.GetComponent<Renderer>().receiveShadows = false;

            // Aircraft warning lights on the tallest towers.
            Transform lights = Group("Warning Lights", city);
            foreach (Vector3 top in towerTops)
                Quad("Warning Light", lights, top + Vector3.up * 2f, Quaternion.identity, new Vector2(9f, 9f), mHaloRed, false);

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
            Box("Crane Counterweight", crane, new Vector3(foot.x, mastTop + 0.2f, foot.z) + slew * new Vector3(-13f, 0, 0), new Vector3(4f, 2.4f, 2.2f), mInterior, true, false)
                .transform.rotation = slew;
            Vector3 jibTip = new Vector3(foot.x, mastTop + 1f, foot.z) + slew * new Vector3(60f, 0, 0);
            Beam("Crane Hook Line", crane, jibTip + slew * new Vector3(-18f, -1f, 0), jibTip + slew * new Vector3(-18f, -38f, 0), 0.12f, mInterior, true, false);
            Quad("Crane Light", crane, new Vector3(foot.x, mastTop + 6f, foot.z), Quaternion.identity, new Vector2(7f, 7f), mHaloRed, false);
            Quad("Crane Light", crane, jibTip + Vector3.up * 1.5f, Quaternion.identity, new Vector2(6f, 6f), mHaloRed, false);
            Beam("Crane Tower Top", crane, new Vector3(foot.x, mastTop, foot.z), new Vector3(foot.x, mastTop + 6f, foot.z), 0.5f, mInterior, true, false);
        }

        /// <summary>All the city's buildings as one mesh of boxes (no bottoms). Colour = wall tint, alpha = random seed.</summary>
        static Mesh BuildCityMesh(out List<Vector3> towerTops)
        {
            var rng = new System.Random(57);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            towerTops = new List<Vector3>();
            const int near = 6, far = 10;
            float lot = (BlockSize - StreetWidth) / 2 - 1.5f; // half-size of the buildable area of a block

            for (int i = -far; i <= far; i++)
            {
                for (int j = -far; j <= far; j++)
                {
                    if (i == 0 && j == 0) continue; // the construction site
                    int ring = Mathf.Max(Mathf.Abs(i), Mathf.Abs(j));
                    if (ring > near && rng.NextDouble() < 0.5) continue;
                    var centre = new Vector2(SiteCentre.x + i * BlockSize, SiteCentre.y + j * BlockSize);

                    double pick = ring > near ? 0.0 : rng.NextDouble();
                    if (pick < 0.3)
                    {
                        AddBuilding(rng, ring, centre, new Vector2(lot, lot), vertices, normals, colors, triangles, towerTops);
                    }
                    else if (pick < 0.65)
                    {
                        float half = lot / 2 - 1f;
                        AddBuilding(rng, ring, centre + new Vector2(-lot / 2, 0), new Vector2(half, lot), vertices, normals, colors, triangles, towerTops);
                        AddBuilding(rng, ring, centre + new Vector2(lot / 2, 0), new Vector2(half, lot), vertices, normals, colors, triangles, towerTops);
                    }
                    else
                    {
                        float half = lot / 2 - 1f;
                        for (int q = 0; q < 4; q++)
                        {
                            var offset = new Vector2((q % 2 == 0 ? -1 : 1) * lot / 2, (q < 2 ? -1 : 1) * lot / 2);
                            AddBuilding(rng, ring, centre + offset, new Vector2(half, half), vertices, normals, colors, triangles, towerTops);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "CityBuildings" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddBuilding(System.Random rng, int ring, Vector2 centre, Vector2 half,
            List<Vector3> vertices, List<Vector3> normals, List<Color32> colors, List<int> triangles, List<Vector3> towerTops)
        {
            // Neighbours stay well below the player so the view down is open; a few distant towers reach higher.
            float h;
            if (ring == 1) h = Lerp(rng, 28f, 118f);
            else
            {
                h = Lerp(rng, 18f, 150f);
                if (rng.NextDouble() < 0.12) h = Lerp(rng, 185f, 300f);
            }
            float shrinkX = Lerp(rng, 0.72f, 1f), shrinkZ = Lerp(rng, 0.72f, 1f);
            half = new Vector2(half.x * shrinkX, half.y * shrinkZ);

            Color tint = Color.HSVToRGB(Lerp(rng, 0.55f, 0.70f), Lerp(rng, 0.05f, 0.25f), Lerp(rng, 0.22f, 0.5f));
            var color = new Color32((byte)(tint.r * 255), (byte)(tint.g * 255), (byte)(tint.b * 255), (byte)rng.Next(1, 255));

            AddBox(new Vector3(centre.x, -Height + h / 2, centre.y), new Vector3(half.x * 2, h, half.y * 2), color, vertices, normals, colors, triangles);
            float top = -Height + h;

            // Some buildings get a narrower crown, which breaks up the skyline.
            if (h > 55f && rng.NextDouble() < 0.45)
            {
                float crown = Lerp(rng, 6f, 26f);
                AddBox(new Vector3(centre.x, top + crown / 2, centre.y), new Vector3(half.x * 1.2f, crown, half.y * 1.2f), color, vertices, normals, colors, triangles);
                top += crown;
            }
            if (h > 185f && towerTops.Count < 9) towerTops.Add(new Vector3(centre.x, top, centre.y));
        }

        static float Lerp(System.Random rng, float a, float b)
        {
            return a + (b - a) * (float)rng.NextDouble();
        }

        static void AddBox(Vector3 centre, Vector3 size, Color32 color,
            List<Vector3> vertices, List<Vector3> normals, List<Color32> colors, List<int> triangles)
        {
            Vector3 e = size / 2;
            // Four walls and a roof. Each face: normal, then its two in-plane axes.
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
            // Wind the triangles so they face along the normal.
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

        // ------------------------------------------------------------------ lighting and sky

        static void BuildLighting(Transform root)
        {
            Transform lighting = Group("Lighting", root);
            Light sun = NewLight("Sun", lighting, new Vector3(0, 20, 0), LightType.Directional, SunColor, 1.7f, 0f);
            sun.transform.rotation = Quaternion.LookRotation(-SunDir);
            // No real-time shadows. The sun is only 9 degrees above the horizon, and at that angle the mobile
            // shadow map (what the Quest uses) covers every lit surface in stripes. It also saves a render pass.
            sun.shadows = LightShadows.None;
            RenderSettings.sun = sun;
        }

        static void ApplyEnvironment()
        {
            RenderSettings.skybox = mSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.26f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.34f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.10f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0032f;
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
            FillFace(cube, CubemapFace.PositiveY, new Color(0.16f, 0.19f, 0.34f));
            FillFace(cube, CubemapFace.NegativeY, new Color(0.10f, 0.09f, 0.12f));
            var side = new Color(0.46f, 0.34f, 0.35f);
            FillFace(cube, CubemapFace.PositiveX, side);
            FillFace(cube, CubemapFace.NegativeX, side * 1.15f);
            FillFace(cube, CubemapFace.PositiveZ, side * 1.3f);
            FillFace(cube, CubemapFace.NegativeZ, side * 0.8f);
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

            // Mist drifting far below: a few very large, very faint sprites.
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
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.5f, 0.55f, 0.10f), new Color(0.5f, 0.45f, 0.58f, 0.17f));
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

            // Birds.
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

        static void CreateTextures()
        {
            tWood = SaveTexture("Wood", MakeTexture(128, 256, false, (x, y) =>
            {
                // Grain runs along the length (y). Stretched noise gives streaks; a sine adds growth rings.
                float u = x / 128f, v = y / 256f;
                float streak = Mathf.PerlinNoise(u * 22f, v * 2.2f) * 0.6f + Mathf.PerlinNoise(u * 70f, v * 5f) * 0.4f;
                float ring = 0.5f + 0.5f * Mathf.Sin(u * 38f + Mathf.PerlinNoise(u * 3f, v * 1.4f) * 9f);
                float t = Mathf.Clamp01(streak * 0.75f + ring * 0.25f);
                Color c = Color.Lerp(new Color(0.36f, 0.24f, 0.13f), new Color(0.72f, 0.55f, 0.34f), t);
                // Dirt and boot scuffs.
                c *= 0.82f + 0.18f * Mathf.PerlinNoise(u * 6f + 31f, v * 9f + 7f);
                return c;
            }));
            tConcrete = SaveTexture("Concrete", MakeTexture(128, 128, false, (x, y) =>
            {
                float u = x / 128f, v = y / 128f;
                float n = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.55f + Mathf.PerlinNoise(u * 24f, v * 24f) * 0.3f + Mathf.PerlinNoise(u * 64f, v * 64f) * 0.15f;
                float g = Mathf.Lerp(0.72f, 1.0f, n);
                return new Color(g, g, g * 0.985f, 1f);
            }));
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
            plankMesh = SaveMesh("Plank", BuildPlankMesh(PlankLength + 2 * PlankOverlap, PlankWidth, PlankThickness, 24));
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
            const float grainMetres = 1.1f; // one texture repeat per 1.1 m of board

            // Four long faces: top, bottom, left, right. Each gets its own vertices for crisp edges.
            var faces = new[]
            {
                new { a = new Vector3(-hw, thickness, 0), b = new Vector3(hw, thickness, 0), n = Vector3.up, u0 = 0f, u1 = 1f },
                new { a = new Vector3(hw, 0, 0), b = new Vector3(-hw, 0, 0), n = Vector3.down, u0 = 0f, u1 = 1f },
                new { a = new Vector3(-hw, 0, 0), b = new Vector3(-hw, thickness, 0), n = Vector3.left, u0 = 0f, u1 = 0.15f },
                new { a = new Vector3(hw, thickness, 0), b = new Vector3(hw, 0, 0), n = Vector3.right, u0 = 0f, u1 = 0.15f },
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
                    uvs.Add(new Vector2(face.u0, z / grainMetres));
                    uvs.Add(new Vector2(face.u1, z / grainMetres));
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
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 0.04f)); uvs.Add(new Vector2(0, 0.04f));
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
            mSteelYellow = Lit("Steel_Yellow", new Color(0.85f, 0.6f, 0.08f), 0.35f, 0.15f);
            mSteelDark = Lit("Steel_Dark", new Color(0.15f, 0.16f, 0.18f), 0.4f, 0.3f);
            mSheet = Lit("Sheet_Metal", new Color(0.42f, 0.44f, 0.47f), 0.4f, 0.3f);
            mMast = Lit("Mast_RedOxide", new Color(0.55f, 0.2f, 0.12f), 0.25f, 0.15f);
            mConcrete = Lit("Concrete", new Color(0.56f, 0.55f, 0.53f), 0.08f, 0f, null, tConcrete);
            mConcrete.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
            mInterior = Lit("Interior_Dark", new Color(0.02f, 0.02f, 0.025f), 0f);
            mWood = Lit("Plank_Wood", Color.white, 0.12f, 0f, null, tWood);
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

            mSky = Custom("Sky_Dusk", "Outlastaphobia/Dusk Sky");
            mSky.SetVector("_SunDir", SunDir);
            mSky.SetColor("_GroundColor", FogColor * 0.75f);

            mCity = Custom("City_Buildings", "Outlastaphobia/City Building");
            SetSun(mCity);
            mCity.SetColor("_AmbientColor", new Color(0.2f, 0.22f, 0.36f));

            mTowerShell = Custom("Tower_Shell", "Outlastaphobia/City Building");
            SetSun(mTowerShell);
            mTowerShell.SetColor("_AmbientColor", new Color(0.2f, 0.22f, 0.36f));
            mTowerShell.SetColor("_WallTint", new Color(0.5f, 0.49f, 0.47f));
            mTowerShell.SetVector("_WindowSize", new Vector4(5.8f, FloorSpacing, 0, 0));
            mTowerShell.SetVector("_WindowFill", new Vector4(0.86f, 0.86f, 0, 0));
            mTowerShell.SetFloat("_LitFraction", 0.05f);
            mTowerShell.SetColor("_GlassColor", new Color(0.015f, 0.015f, 0.02f));

            mGround = Custom("City_Ground", "Outlastaphobia/City Ground");
            mGround.SetFloat("_BlockSize", BlockSize);
            mGround.SetFloat("_StreetWidth", StreetWidth);
            // Street centre lines run half a block away from the block centres.
            mGround.SetVector("_GridOffset", new Vector4(SiteCentre.x + BlockSize / 2, SiteCentre.y + BlockSize / 2, 0, 0));
            float lot = (BlockSize - StreetWidth) / 2;
            mGround.SetVector("_SiteRect", new Vector4(SiteCentre.x, SiteCentre.y, lot, lot));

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
            mTarp = ClothMaterial("Cloth_Tarp", new Color(0.1f, 0.3f, 0.65f), 0f, 0.09f, 5f);
            mTape = ClothMaterial("Cloth_CautionTape", new Color(0.95f, 0.78f, 0.05f), 9f, 0.05f, 10f);

            mMist = Sprite("Sprite_Mist", tSoft, Color.white, false, false, 0f);
            mStreak = Sprite("Sprite_WindStreak", tStreak, Color.white, true, false, 0f);
            mBeam = Sprite("Sprite_BeaconBeam", tBeam, new Color(1f, 0.55f, 0.05f, 0.5f), true, false, 0f);
            mHaloBeacon = Sprite("Sprite_BeaconHalo", tSoft, new Color(1f, 0.55f, 0.05f, 0.55f), true, true, 0f);
            mHaloWarm = Sprite("Sprite_HaloWarm", tSoft, new Color(1f, 0.85f, 0.6f, 0.5f), true, true, 0f);
            mHaloWork = Sprite("Sprite_HaloWorkLight", tSoft, new Color(0.85f, 0.92f, 1f, 0.6f), true, true, 0f);
            mHaloRed = Sprite("Sprite_HaloWarningRed", tSoft, new Color(1f, 0.08f, 0.04f, 0.95f), true, true, 2.2f);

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
