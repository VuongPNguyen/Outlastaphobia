// Outlastaphobia - Museum Hub mockup generator.
// Menu: Tools > Outlastaphobia > MuseumHub > Build Museum Hub Mockup / Rebake Museum Hub Lighting
// Builds the museum from ProBuilder shapes into the CURRENTLY OPEN scene, under a single
// "MuseumHub_Mockup" root object. Rebuilding replaces only that root object.
// Generated assets (materials, textures, lighting settings) go in <scene folder>/<scene name>/,
// next to the LightingData Unity writes there when baking.
// Everything is placeholder art; all geometry is editable ProBuilder meshes afterwards.

using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.EditorTools
{
    public static class MuseumHubMockupBuilder
    {
        const string RootObjectName = "MuseumHub_Mockup";

        // Set per build from the active scene's location.
        static string AssetDir, MatDir, TexDir, LightingSettingsPath;

        static void SetAssetDirs(Scene scene)
        {
            string dir = Path.GetDirectoryName(scene.path).Replace('\\', '/');
            AssetDir = $"{dir}/{scene.name}";
            MatDir = AssetDir + "/Materials";
            TexDir = AssetDir + "/Textures";
            LightingSettingsPath = $"{AssetDir}/{scene.name}_LightingSettings.lighting";
        }

        // Room dimensions (meters). Interior: x in [-W/2, W/2], z in [ZS, ZN].
        // North (feature) wall stays at z = 10; the hall extends south to the entrance at z = -10.
        const float W = 8f;
        const float ZS = -10f;              // south (entrance) wall, inner face
        const float ZN = 10f;               // north (feature) wall, inner face
        const float D = ZN - ZS;            // 20 m long
        const float ZC = (ZS + ZN) / 2f;    // hall center
        const float H = 5f;                 // wall height = vault springing line
        const float WallT = 0.3f;

        // Semicircular barrel vault on top of the walls: crown at H + W/2 = 9 m.
        const float VaultR = W / 2f;
        const float VaultT = 0.15f;
        const int VaultSegments = 24;
        const float GlazingHalfAngle = 23f; // degrees either side of the crown that are glazed
        const float GlassZ0 = -5f, GlassZ1 = 5f;
        static readonly float[] RibZ = { -5f, 0f, 5f }; // transverse ribs, aligned with pilasters

        struct Wall
        {
            public string name;
            public Vector3 mid;      // point on the floor at the middle of the wall's inner face
            public Vector3 tangent;  // along the wall
            public float length;
            public Vector3 inward;   // normal pointing into the room
        }

        static Material mFloor, mInlay, mWall, mAccent, mWainscot, mTrim, mWood, mGold, mBrass, mCeiling,
            mSkylight, mLeather, mVelvet, mChrome, mFixture, mPad, mPlinth, mBronze, mBacking, mEmptyCanvas, mPlaceholderCanvas;

        [MenuItem("Tools/Outlastaphobia/MuseumHub/Build Museum Hub Mockup")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Museum Hub", "Exit Play mode before building the museum.", "OK");
                return;
            }

            // Plaques use TextMeshPro, which needs its Essential Resources (default font + settings) in the project.
            if (!EnsureTmpResources())
                return;
            UpgradeOldFontMetas();

            var scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                // Untitled scene: it needs a location before assets can be placed next to it.
                string path = EditorUtility.SaveFilePanelInProject("Save scene before building the museum",
                    "MuseumHub", "unity", "The museum's materials and lighting data are stored in a folder next to the scene.");
                if (string.IsNullOrEmpty(path) || !EditorSceneManager.SaveScene(scene, path))
                    return;
                scene = SceneManager.GetActiveScene();
            }

            var existing = FindRoot(scene);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("Museum Hub Mockup",
                        $"'{RootObjectName}' already exists in {scene.name}. Rebuild it?\n\n" +
                        "Everything under that object is deleted and regenerated. Other objects in the scene are not touched.",
                        "Rebuild", "Cancel"))
                    return;
                Object.DestroyImmediate(existing);
            }

            SetAssetDirs(scene);
            EnsureFolder(AssetDir);
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);

            CreateMaterials();

            var root = new GameObject(RootObjectName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // geometry is built in world space at the origin

            var arch = Group("Architecture", root);
            var trim = Group("Trim", root);
            var exhibits = Group("Exhibits", root);
            var furniture = Group("Furniture", root);
            var lighting = Group("Lighting", root);
            var gameplay = Group("Gameplay Placeholders", root);

            var north = new Wall { name = "North", mid = new Vector3(0, 0, ZN), tangent = Vector3.right, length = W, inward = Vector3.back };
            var south = new Wall { name = "South", mid = new Vector3(0, 0, ZS), tangent = Vector3.right, length = W, inward = Vector3.forward };
            var east = new Wall { name = "East", mid = new Vector3(W / 2, 0, ZC), tangent = Vector3.forward, length = D, inward = Vector3.left };
            var west = new Wall { name = "West", mid = new Vector3(-W / 2, 0, ZC), tangent = Vector3.forward, length = D, inward = Vector3.right };
            var walls = new[] { north, south, east, west };

            BuildShell(arch, north, south, east, west);
            BuildVault(arch, trim);
            BuildTrim(trim, walls, north);
            BuildPilasters(trim, east, west);
            BuildDoor(trim, south);

            // Exhibits: feature wall + one per side wall, plus "coming soon" frames near the entrance.
            var texFeature = GradientTexture("Painting_Feature", new Color(0.55f, 0.05f, 0.08f), new Color(0.03f, 0.02f, 0.03f), new Color(1f, 0.45f, 0.2f));
            var texEast = GradientTexture("Painting_East", new Color(0.1f, 0.55f, 0.6f), new Color(0.02f, 0.05f, 0.15f), new Color(0.7f, 1f, 0.95f));
            var texWest = GradientTexture("Painting_West", new Color(0.85f, 0.6f, 0.2f), new Color(0.15f, 0.07f, 0.03f), new Color(1f, 0.95f, 0.6f));

            // Exhibit prefabs (created once, never overwritten). Instances are scaled uniformly:
            // 1.0 = 1.2 x 1.5 m canvas, 1.333 = 1.6 x 2.0 m (feature), 0.833 = 1.0 x 1.25 m (coming soon).
            EnsureExhibitPrefabs();

            // Paintings hang with the bottom of the frame just above the chair rail (top at 1.06 m), so the frames
            // sit flush against the wall: centerY >= 1.1 + scale * (frame 0.14 + half canvas height 0.75).
            PlaceExhibit(exhibitPrefab, exhibits, gameplay, "Exhibit_Feature (Phobia 1)", north, 0f, 2.3f, 4f / 3f, CanvasMat("Canvas_Feature", texFeature),
                "EXHIBIT I", "Phobia Name", "Placeholder description of this fear and how to conquer it.");
            // Side-wall exhibits sit centered in the bays between pilasters (bays are 5 m: centers at z = ±2.5, ±7.5).
            PlaceExhibit(exhibitPrefab, exhibits, gameplay, "Exhibit_East (Phobia 2)", east, 2.5f, 2.0f, 1f, CanvasMat("Canvas_East", texEast),
                "EXHIBIT II", "Phobia Name", "Placeholder description of this fear and how to conquer it.");
            PlaceExhibit(exhibitPrefab, exhibits, gameplay, "Exhibit_West (Phobia 3)", west, 2.5f, 2.0f, 1f, CanvasMat("Canvas_West", texWest),
                "EXHIBIT III", "Phobia Name", "Placeholder description of this fear and how to conquer it.");
            PlaceExhibit(comingSoonPrefab, exhibits, gameplay, "Exhibit_East_ComingSoon", east, -2.5f, 1.85f, 5f / 6f, null,
                "EXHIBIT IV", null, null);
            PlaceExhibit(comingSoonPrefab, exhibits, gameplay, "Exhibit_West_ComingSoon", west, -2.5f, 1.85f, 5f / 6f, null,
                "EXHIBIT V", null, null);

            BuildFurniture(furniture);
            BuildLighting(lighting);

            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(gameplay, false);
            spawn.transform.position = new Vector3(0, 0, ZS + 1.2f);

            var playerGo = BuildPreviewPlayer(root, spawn.transform.position, scene);

            // Environment: dim flat ambient, no skybox (the room is enclosed). Applies to the whole scene.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.21f, 0.2f);
            RenderSettings.fog = false;

            // Reflection probe for the polished floor.
            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.SetParent(lighting, false);
            probeGo.transform.position = new Vector3(0, 1.6f, ZC);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked; // baked together with the lightmaps
            float roomTop = H + VaultR;
            probe.size = new Vector3(W, roomTop, D);
            probe.center = new Vector3(0, roomTop / 2 - 1.6f, 0);
            probe.boxProjection = true;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            var sv = SceneView.lastActiveSceneView;
            var eye = playerGo.GetComponentInChildren<Camera>();
            if (sv != null && eye != null) sv.AlignViewToObject(eye.transform);

            Debug.Log($"[MuseumHub] Mockup built into {scene.path} (assets in {AssetDir}).");
            StartBake();
        }

        static GameObject FindRoot(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootObjectName) return go;
            return null;
        }

        // ---------- Preview player ----------

        // Capsule with a Rigidbody and an eye-height camera, driven by MuseumPreviewPlayer
        // (WASD + mouse look, Escape frees the cursor). Stand-in until the OVRCameraRig goes in.
        static GameObject BuildPreviewPlayer(Transform root, Vector3 feet, Scene scene)
        {
            const float height = 1.8f, radius = 0.3f, eyeHeight = 1.6f;

            var player = new GameObject("Preview Player (replace with OVRCameraRig)");
            player.transform.SetParent(root, false);
            player.transform.SetPositionAndRotation(feet, Quaternion.identity); // faces +Z, toward the feature wall

            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.height = height;
            capsule.radius = radius;
            capsule.center = new Vector3(0, height / 2f, 0);

            var rb = player.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var eye = new GameObject("Eye Camera");
            eye.transform.SetParent(player.transform, false);
            eye.transform.localPosition = new Vector3(0, eyeHeight, 0);
            eye.tag = "MainCamera";
            var cam = eye.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            // Only one AudioListener per scene: skip it if the scene already has one outside the museum.
            bool otherListener = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.transform != root && go.GetComponentInChildren<AudioListener>(true) != null) otherListener = true;
            if (!otherListener) eye.AddComponent<AudioListener>();
            else Debug.LogWarning("[MuseumHub] Scene already has an AudioListener; the preview player was built without one.");

            var controller = player.AddComponent<Outlastaphobia.MuseumPreviewPlayer>();
            controller.eye = eye.transform;
            return player;
        }

        // ---------- TextMeshPro ----------

        static bool EnsureTmpResources()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0 && TMP_Settings.defaultFontAsset != null)
                return true;

            if (!EditorUtility.DisplayDialog("Museum Hub Mockup",
                    "The plaque text uses TextMeshPro, which needs its Essential Resources (default font and settings) " +
                    "imported into the project.\n\nImport them now? When the import finishes, run Build Museum Hub Mockup again.",
                    "Import", "Cancel"))
                return false;

            TMP_PackageResourceImporter.ImportResources(true, false, false);
            return false; // the import finishes asynchronously; the user re-runs the build
        }

        // TMP's Essential Resources ship font .meta files in an old importer format, which makes Unity warn
        // "TrueTypeFontImporter object at version 2, below the supported minimum". Re-saving the metadata
        // upgrades them. Only touches fonts whose .meta is still in the old format.
        static void UpgradeOldFontMetas()
        {
            var outdated = new System.Collections.Generic.List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Font"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/")) continue;
                string meta = path + ".meta";
                if (!File.Exists(meta)) continue;
                string text = File.ReadAllText(meta);
                int importer = text.IndexOf("TrueTypeFontImporter:");
                if (importer < 0) continue;
                int version = text.IndexOf("serializedVersion: 2", importer);
                if (version > importer && version < importer + 80) // the line right after the importer header
                    outdated.Add(path);
            }
            if (outdated.Count == 0) return;
            AssetDatabase.ForceReserializeAssets(outdated, ForceReserializeAssetsOptions.ReserializeMetadata);
            Debug.Log("[MuseumHub] Upgraded font import settings: " + string.Join(", ", outdated));
        }

        // ---------- Architecture ----------

        static void BuildShell(Transform p, Wall north, Wall south, Wall east, Wall west)
        {
            float outerW = W + WallT * 2, outerD = D + WallT * 2;

            Box("Floor", p, new Vector3(0, -0.1f, ZC), new Vector3(outerW, 0.2f, outerD), mFloor, true);
            // Long inlaid runner down the center aisle.
            Box("Floor Inlay", p, new Vector3(0, 0.002f, ZC), new Vector3(4.2f, 0.004f, D - 4f), mInlay);
            Box("Floor Inlay Center", p, new Vector3(0, 0.003f, ZC), new Vector3(3.6f, 0.004f, D - 4.6f), mFloor);

            Box("Wall_North (accent)", p, new Vector3(0, H / 2, ZN + WallT / 2), new Vector3(outerW, H, WallT), mAccent, true);
            Box("Wall_South", p, new Vector3(0, H / 2, ZS - WallT / 2), new Vector3(outerW, H, WallT), mWall, true);
            Box("Wall_East", p, new Vector3(W / 2 + WallT / 2, H / 2, ZC), new Vector3(WallT, H, D), mWall, true);
            Box("Wall_West", p, new Vector3(-W / 2 - WallT / 2, H / 2, ZC), new Vector3(WallT, H, D), mWall, true);
        }

        // Barrel vault from faceted segments (each a thin box), a glazed band along the crown,
        // transverse ribs, and half-disc end walls ("lunettes") under the arch.
        static void BuildVault(Transform arch, Transform trim)
        {
            float dTheta = Mathf.PI / VaultSegments;
            float chord = 2f * VaultR * Mathf.Sin(dTheta / 2f) + 0.02f; // slight overlap hides seams
            float inner = VaultR * Mathf.Cos(dTheta / 2f);              // axis -> inner face of a segment
            float zMin = ZS - WallT, zMax = ZN + WallT;
            var axis = new Vector3(0, H, 0);
            const float ribDepth = 0.22f, ribWidth = 0.3f;
            var ribZs = new System.Collections.Generic.List<float>(RibZ) { ZS + ribWidth / 2, ZN - ribWidth / 2 };

            for (int i = 0; i < VaultSegments; i++)
            {
                float th = (i + 0.5f) * dTheta;
                var radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
                var rot = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg - 90f); // local +Y -> radial
                Vector3 At(float radius, float z) => axis + radial * radius + Vector3.forward * z;
                bool glazed = Mathf.Abs(th * Mathf.Rad2Deg - 90f) < GlazingHalfAngle;

                if (!glazed)
                {
                    BoxRot($"Vault_{i:00}", arch, At(inner + VaultT / 2, (zMin + zMax) / 2),
                        new Vector3(chord, VaultT, zMax - zMin), rot, mCeiling);
                }
                else
                {
                    BoxRot($"Vault_{i:00}_S", arch, At(inner + VaultT / 2, (zMin + GlassZ0) / 2),
                        new Vector3(chord, VaultT, GlassZ0 - zMin), rot, mCeiling);
                    BoxRot($"Vault_{i:00}_N", arch, At(inner + VaultT / 2, (GlassZ1 + zMax) / 2),
                        new Vector3(chord, VaultT, zMax - GlassZ1), rot, mCeiling);
                    // Glass lets the baked sun through (no shadows) and glows like daylight.
                    BoxRot($"Vault_{i:00}_Glass", arch, At(inner + 0.03f, (GlassZ0 + GlassZ1) / 2),
                        new Vector3(chord, 0.04f, GlassZ1 - GlassZ0), rot, mSkylight)
                        .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                foreach (float rz in ribZs)
                    BoxRot($"Rib_z{rz:0.#}_{i:00}", trim, At(inner - ribDepth / 2 + 0.01f, rz),
                        new Vector3(chord, ribDepth, ribWidth), rot, mTrim);
            }

            // Thin glazing bars along the edges of the glass band.
            foreach (float side in new[] { -1f, 1f })
            {
                float th = (90f + side * GlazingHalfAngle) * Mathf.Deg2Rad;
                var radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
                BoxRot("Glazing Bar", trim, axis + radial * (inner - 0.03f) + Vector3.forward * ((GlassZ0 + GlassZ1) / 2),
                    new Vector3(0.08f, 0.08f, GlassZ1 - GlassZ0), Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg - 90f), mTrim);
            }

            Lunette(arch, "Lunette_North", ZN, true);
            Lunette(arch, "Lunette_South", ZS, false);
        }

        // Half-disc end wall filling the arch above the wall top. Two single-sided fans (inner + outer face).
        static void Lunette(Transform p, string name, float zFace, bool north)
        {
            const int n = 48;
            float r = VaultR + VaultT + 0.05f;
            float zBack = zFace + (north ? WallT : -WallT);
            var pos = new System.Collections.Generic.List<Vector3>();
            pos.Add(new Vector3(0, H, zFace));
            for (int k = 0; k <= n; k++)
            {
                float th = Mathf.PI * k / n;
                pos.Add(new Vector3(Mathf.Cos(th) * r, H + Mathf.Sin(th) * r, zFace));
            }
            int backStart = pos.Count;
            for (int k = 0; k < backStart; k++)
                pos.Add(new Vector3(pos[k].x, pos[k].y, zBack));

            var front = new System.Collections.Generic.List<int>();
            var back = new System.Collections.Generic.List<int>();
            for (int k = 0; k < n; k++)
            {
                int a = 1 + k, b = 2 + k;
                // Unity front faces are clockwise as seen by the viewer. Viewed from inside the hall,
                // increasing angle runs counter-clockwise on the north wall and clockwise on the south wall.
                if (north) { front.AddRange(new[] { 0, b, a }); back.AddRange(new[] { backStart, backStart + a, backStart + b }); }
                else { front.AddRange(new[] { 0, a, b }); back.AddRange(new[] { backStart, backStart + b, backStart + a }); }
            }
            var pb = ProBuilderMesh.Create(pos, new[] { new Face(front), new Face(back) });
            Finish(pb, name, p, Vector3.zero, Quaternion.identity, mWall, false, false);
        }

        static void BuildTrim(Transform p, Wall[] walls, Wall accentWall)
        {
            foreach (var w in walls)
            {
                Strip(p, "Baseboard_" + w.name, w, 0f, 0.18f, 0.03f, mWood);
                Strip(p, "Wainscot_" + w.name, w, 0.18f, 0.82f, 0.015f, mWainscot);
                Strip(p, "ChairRail_" + w.name, w, 1.0f, 0.06f, 0.04f, mWood);
                Strip(p, "Crown_" + w.name, w, H - 0.22f, 0.14f, 0.05f, mTrim);
                Strip(p, "CrownLip_" + w.name, w, H - 0.08f, 0.08f, 0.1f, mTrim);
            }
        }

        static void BuildPilasters(Transform p, Wall east, Wall west)
        {
            // Corner pilasters plus one under each transverse rib (offsets are along the wall, from its middle).
            var offsetList = new System.Collections.Generic.List<float> { -D / 2 + 0.25f, D / 2 - 0.25f };
            foreach (float rz in RibZ) offsetList.Add(rz - ZC);
            float[] offsets = offsetList.ToArray();
            foreach (var w in new[] { east, west })
                for (int i = 0; i < offsets.Length; i++)
                {
                    Vector3 basePt = w.mid + w.tangent * offsets[i];
                    float shaftH = H - 0.22f;
                    Box($"Pilaster_{w.name}_{i}", p, basePt + w.inward * 0.06f + Vector3.up * (shaftH / 2),
                        Size(w, 0.4f, 0.12f, shaftH), mTrim);
                    Box($"Pilaster_{w.name}_{i}_Base", p, basePt + w.inward * 0.08f + Vector3.up * 0.15f,
                        Size(w, 0.5f, 0.16f, 0.3f), mTrim);
                    Box($"Pilaster_{w.name}_{i}_Capital", p, basePt + w.inward * 0.08f + Vector3.up * (shaftH - 0.08f),
                        Size(w, 0.5f, 0.16f, 0.16f), mTrim);
                }
        }

        static void BuildDoor(Transform p, Wall south)
        {
            float dw = 2.2f, dh = 3.0f, z = ZS;
            Box("Entrance Door_L", p, new Vector3(-dw / 4 - 0.005f, dh / 2, z + 0.03f), new Vector3(dw / 2 - 0.01f, dh, 0.06f), mWood);
            Box("Entrance Door_R", p, new Vector3(dw / 4 + 0.005f, dh / 2, z + 0.03f), new Vector3(dw / 2 - 0.01f, dh, 0.06f), mWood);
            Box("Door Casing_Top", p, new Vector3(0, dh + 0.09f, z + 0.05f), new Vector3(dw + 0.36f, 0.18f, 0.1f), mTrim);
            Box("Door Casing_L", p, new Vector3(-dw / 2 - 0.09f, dh / 2, z + 0.05f), new Vector3(0.18f, dh, 0.1f), mTrim);
            Box("Door Casing_R", p, new Vector3(dw / 2 + 0.09f, dh / 2, z + 0.05f), new Vector3(0.18f, dh, 0.1f), mTrim);
            Box("Door Handle_L", p, new Vector3(-0.12f, 1.05f, z + 0.08f), new Vector3(0.03f, 0.3f, 0.04f), mBrass);
            Box("Door Handle_R", p, new Vector3(0.12f, 1.05f, z + 0.08f), new Vector3(0.03f, 0.3f, 0.04f), mBrass);
        }

        // ---------- Exhibits ----------

        // ---------- Exhibit prefabs ----------
        //
        // Exhibit.prefab layout (root = wall surface at the canvas center, local -Z faces the room, scale 1 = 1.2 x 1.5 m):
        //   Canvas         Quad with MeshCollider (the touch surface; swap its material per exhibit)
        //   Backing, Frame_*, Frame_Lip_*   frame pieces, set 1 cm into the wall
        //   Plaque, Plaque Text             brass plaque + TextMeshPro (override the text per exhibit)
        //   Picture Light Arm/Lamp, Picture Light (baked spot light)
        // Exhibit_ComingSoon.prefab is a variant: blank canvas, dim light, "Coming Soon" plaque.
        // Built from Unity's built-in primitive meshes so the prefab holds no scene-owned mesh data.

        const float ExW = 1.2f, ExH = 1.5f, ExFrame = 0.14f, ExInset = 0.01f;
        const string ExCanvas = "Canvas", ExPlaqueText = "Plaque Text", ExLight = "Picture Light";
        static GameObject exhibitPrefab, comingSoonPrefab;

        static void EnsureExhibitPrefabs()
        {
            string dir = AssetDir + "/Prefabs";
            EnsureFolder(dir);
            string basePath = dir + "/Exhibit.prefab", variantPath = dir + "/Exhibit_ComingSoon.prefab";

            exhibitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            if (exhibitPrefab == null)
            {
                var template = BuildExhibitTemplate();
                exhibitPrefab = PrefabUtility.SaveAsPrefabAsset(template, basePath);
                Object.DestroyImmediate(template);
            }
            else Debug.Log($"[MuseumHub] Reusing existing {basePath} (delete it to regenerate).");

            comingSoonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath);
            if (comingSoonPrefab == null)
            {
                // Saving an instance of the base prefab creates a Prefab Variant.
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(exhibitPrefab);
                inst.name = "Exhibit_ComingSoon";
                var canvasR = inst.transform.Find(ExCanvas).GetComponent<MeshRenderer>();
                canvasR.sharedMaterial = mEmptyCanvas;
                var light = inst.transform.Find(ExLight).GetComponent<Light>();
                light.intensity = 1f;
                var text = inst.transform.Find(ExPlaqueText).GetComponent<TextMeshPro>();
                text.text = PlaqueRichText("EXHIBIT", "Coming Soon", "This gallery is being prepared.");
                // Record the changes as overrides so they are kept in the variant.
                PrefabUtility.RecordPrefabInstancePropertyModifications(canvasR);
                PrefabUtility.RecordPrefabInstancePropertyModifications(light);
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                comingSoonPrefab = PrefabUtility.SaveAsPrefabAsset(inst, variantPath);
                Object.DestroyImmediate(inst);
            }
            else Debug.Log($"[MuseumHub] Reusing existing {variantPath} (delete it to regenerate).");
        }

        static GameObject BuildExhibitTemplate()
        {
            var root = new GameObject("Exhibit");
            var t = root.transform;
            float w = ExW, h = ExH, fw = ExFrame, off = ExInset; // off > 0 = into the wall

            var canvas = GameObject.CreatePrimitive(PrimitiveType.Quad); // keeps its MeshCollider: the touch surface
            canvas.name = ExCanvas;
            canvas.transform.SetParent(t, false);
            canvas.transform.localPosition = new Vector3(0, 0, off - 0.035f);
            canvas.transform.localScale = new Vector3(w, h, 1f);
            canvas.GetComponent<MeshRenderer>().sharedMaterial = mPlaceholderCanvas;
            MakeStatic(canvas);

            PrimBox("Backing", t, new Vector3(0, 0, off - 0.015f), new Vector3(w, h, 0.03f), mBacking);
            PrimBox("Frame_Top", t, new Vector3(0, h / 2 + fw / 2, off - 0.04f), new Vector3(w + 2 * fw, fw, 0.08f), mGold);
            PrimBox("Frame_Bottom", t, new Vector3(0, -h / 2 - fw / 2, off - 0.04f), new Vector3(w + 2 * fw, fw, 0.08f), mGold);
            PrimBox("Frame_Left", t, new Vector3(-w / 2 - fw / 2, 0, off - 0.04f), new Vector3(fw, h, 0.08f), mGold);
            PrimBox("Frame_Right", t, new Vector3(w / 2 + fw / 2, 0, off - 0.04f), new Vector3(fw, h, 0.08f), mGold);
            const float lip = 0.03f;
            PrimBox("Frame_Lip_Top", t, new Vector3(0, h / 2 - lip / 2, off - 0.05f), new Vector3(w, lip, 0.03f), mGold);
            PrimBox("Frame_Lip_Bottom", t, new Vector3(0, -h / 2 + lip / 2, off - 0.05f), new Vector3(w, lip, 0.03f), mGold);
            PrimBox("Frame_Lip_Left", t, new Vector3(-w / 2 + lip / 2, 0, off - 0.05f), new Vector3(lip, h, 0.03f), mGold);
            PrimBox("Frame_Lip_Right", t, new Vector3(w / 2 - lip / 2, 0, off - 0.05f), new Vector3(lip, h, 0.03f), mGold);

            // Plaque right of the frame; at scale 1 and centerY 2.0 it sits at 1.4 m (reading height).
            const float plaqueW = 0.32f, plaqueH = 0.22f, plaqueD = 0.02f;
            var plaquePos = new Vector3(w / 2 + fw + 0.3f, -0.6f, off - plaqueD / 2);
            PrimBox("Plaque", t, plaquePos, new Vector3(plaqueW, plaqueH, plaqueD), mBrass);
            PlaqueText(t, plaquePos + new Vector3(0, 0, -plaqueD / 2 - 0.002f), plaqueW - 0.04f, plaqueH - 0.04f,
                PlaqueRichText("EXHIBIT", "Phobia Name", "Placeholder description of this fear and how to conquer it."));

            // Picture light: brass arm from the wall above the frame, lamp angled back down at the canvas.
            // Arm and lamp cast no shadows, otherwise they would block their own light in the bake.
            float lampY = h / 2 + fw + 0.2f, lampOut = 0.38f, lampLen = Mathf.Min(w * 0.6f, 0.9f);
            PrimBox("Picture Light Arm", t, new Vector3(0, lampY, off - lampOut / 2), new Vector3(0.03f, 0.03f, lampOut), mBrass)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 2 m tall, 1 m wide along Y
            lamp.name = "Picture Light Lamp";
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(0, lampY, off - lampOut);
            lamp.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            lamp.transform.localScale = new Vector3(0.07f, lampLen / 2f, 0.07f);
            var lampR = lamp.GetComponent<MeshRenderer>();
            lampR.sharedMaterial = mBrass;
            lampR.shadowCastingMode = ShadowCastingMode.Off;
            MakeStatic(lamp);

            var lightGo = new GameObject(ExLight);
            lightGo.transform.SetParent(t, false);
            var lightPos = new Vector3(0, lampY - 0.06f, off - lampOut + 0.02f);
            lightGo.transform.localPosition = lightPos;
            lightGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -h * 0.1f, off) - lightPos, Vector3.up);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 100f;
            l.innerSpotAngle = 60f;
            l.range = 4f;
            l.intensity = 3f;
            l.color = new Color(1f, 0.9f, 0.75f);
            l.shadows = LightShadows.Soft;
            l.lightmapBakeType = LightmapBakeType.Baked;

            return root;
        }

        // Instance of an exhibit prefab on a wall, plus floor-level props (kept outside the prefab because
        // instance scaling would move them off the floor): teleport pad for playable exhibits,
        // rope barrier for "coming soon" ones. Null material/title keeps the prefab's value.
        static void PlaceExhibit(GameObject prefab, Transform exhibits, Transform gameplay, string name, Wall wall,
            float alongOffset, float centerY, float scale, Material canvasMat, string label, string title, string body)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, exhibits);
            inst.name = name;
            var t = inst.transform;
            t.SetPositionAndRotation(wall.mid + wall.tangent * alongOffset + Vector3.up * centerY,
                Quaternion.LookRotation(-wall.inward, Vector3.up));
            t.localScale = Vector3.one * scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);

            if (canvasMat != null)
            {
                var r = t.Find(ExCanvas).GetComponent<MeshRenderer>();
                r.sharedMaterial = canvasMat;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }

            var tmp = t.Find(ExPlaqueText).GetComponent<TextMeshPro>();
            bool comingSoon = prefab == comingSoonPrefab;
            tmp.text = PlaqueRichText(label,
                title ?? (comingSoon ? "Coming Soon" : "Phobia Name"),
                body ?? (comingSoon ? "This gallery is being prepared." : "Placeholder description."));
            PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);

            Vector3 floorPt = new Vector3(t.position.x, 0, t.position.z);
            if (!comingSoon)
            {
                var pad = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 32, 0.35f, 0.01f, 0);
                Finish(pad, "TeleportPad (placeholder) " + name, gameplay, floorPt + wall.inward * 1.1f + Vector3.up * 0.006f,
                    Quaternion.identity, mPad, false, false);
            }
            else
            {
                var barrier = new GameObject("Rope Barrier " + name).transform;
                barrier.SetParent(exhibits, false);
                Vector3 a = floorPt + wall.inward * 0.7f - wall.tangent * 0.75f;
                Vector3 b = floorPt + wall.inward * 0.7f + wall.tangent * 0.75f;
                Stanchion(barrier, a);
                Stanchion(barrier, b);
                var rope = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 10, 0.022f, 1.5f, 0);
                Finish(rope, "Velvet Rope", barrier, (a + b) / 2 + Vector3.up * 0.86f,
                    Quaternion.FromToRotation(Vector3.up, wall.tangent), mVelvet, false, false);
            }
        }

        static string PlaqueRichText(string label, string title, string body) =>
            $"<size=55%><cspace=0.1em>{label}</cspace></size>\n<b>{title}</b>\n<size=50%>{body}</size>";

        // Built-in cube (has lightmap UVs, prefab-safe), no collider, static, local space.
        static GameObject PrimBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            MakeStatic(go);
            return go;
        }

        // World-space TextMeshPro on the plaque face. Auto-sizing keeps it inside the plaque whatever the text.
        static void PlaqueText(Transform parent, Vector3 localPos, float width, float height, string richText)
        {
            var go = new GameObject(ExPlaqueText);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity; // TMP reads correctly from local -Z, i.e. from the room

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            tmp.text = richText;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = 1.2f;
            tmp.color = new Color(0.12f, 0.08f, 0.04f); // dark "engraved" lettering on brass
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void Stanchion(Transform parent, Vector3 floorPos)
        {
            var baseCyl = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 24, 0.15f, 0.03f, 0);
            Finish(baseCyl, "Stanchion Base", parent, floorPos + Vector3.up * 0.015f, Quaternion.identity, mChrome, false, false);
            var post = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 12, 0.025f, 0.92f, 0);
            Finish(post, "Stanchion Post", parent, floorPos + Vector3.up * 0.46f, Quaternion.identity, mChrome, false, false);
            var cap = ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, 0.045f, 1);
            Finish(cap, "Stanchion Cap", parent, floorPos + Vector3.up * 0.95f, Quaternion.identity, mChrome, false, false);
        }

        // ---------- Furniture ----------

        static void BuildFurniture(Transform p)
        {
            // Benches down the center aisle: one under the skylight, one facing the feature wall.
            foreach (float bz in new[] { ZC, ZN - 4f })
            {
                Box("Bench Seat", p, new Vector3(0, 0.43f, bz), new Vector3(2.0f, 0.1f, 0.5f), mLeather, true);
                Box("Bench Leg_L", p, new Vector3(-0.85f, 0.19f, bz), new Vector3(0.1f, 0.38f, 0.45f), mWood);
                Box("Bench Leg_R", p, new Vector3(0.85f, 0.19f, bz), new Vector3(0.1f, 0.38f, 0.45f), mWood);
            }

            // Sculpture plinths in the north corners and flanking the entrance.
            foreach (float pz in new[] { ZN - 1.1f, ZS + 2.2f })
                foreach (float x in new[] { -2.9f, 2.9f })
                {
                    Box("Plinth", p, new Vector3(x, 0.5f, pz), new Vector3(0.5f, 1.0f, 0.5f), mPlinth, true);
                    Box("Plinth Cap", p, new Vector3(x, 1.01f, pz), new Vector3(0.56f, 0.03f, 0.56f), mPlinth);
                    var sculpt = ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, 0.2f, 0);
                    Finish(sculpt, "Sculpture (abstract)", p, new Vector3(x, 1.25f, pz), Quaternion.Euler(20, 35 + pz * 7, 10), mBronze, false, true);
                }
        }

        static void BuildLighting(Transform p)
        {
            // "Sun" through the skylight. The enclosed shell's shadows confine it to a patch on the floor.
            var sunGo = new GameObject("Skylight Sun");
            sunGo.transform.SetParent(p, false);
            sunGo.transform.rotation = Quaternion.Euler(72f, -25f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.shadowAngle = 1.5f; // soft baked shadow edges
            sun.lightmapBakeType = LightmapBakeType.Baked;

            // Soft fill so the ends of the hall aren't pitch black.
            foreach (float fz in new[] { ZC - 5f, ZC + 5f })
            {
                var fillGo = new GameObject("Ambient Fill");
                fillGo.transform.SetParent(p, false);
                fillGo.transform.position = new Vector3(0, 4.5f, fz);
                var fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Point;
                fill.range = 12f;
                fill.intensity = 0.8f;
                fill.color = new Color(0.95f, 0.92f, 0.9f);
                fill.shadows = LightShadows.None;
                fill.lightmapBakeType = LightmapBakeType.Baked;
            }

            // Light probes so dynamic objects (hands, controllers, grabbables) receive the baked light.
            var probesGo = new GameObject("Light Probes");
            probesGo.transform.SetParent(p, false);
            var group = probesGo.AddComponent<LightProbeGroup>();
            var positions = new System.Collections.Generic.List<Vector3>();
            float[] ys = { 0.4f, 1.4f, 2.6f, 4.5f, 7.0f };
            const int zCount = 11; // every 2 m along the hall
            for (int xi = 0; xi < 5; xi++)
                for (int zi = 0; zi < zCount; zi++)
                    foreach (float py in ys)
                        positions.Add(new Vector3(Mathf.Lerp(-W / 2 + 0.5f, W / 2 - 0.5f, xi / 4f), py,
                            Mathf.Lerp(ZS + 0.5f, ZN - 0.5f, zi / (zCount - 1f))));
            group.probePositions = positions.ToArray();
        }

        // ---------- Baking ----------

        static void ConfigureLightingSettings()
        {
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = Path.GetFileNameWithoutExtension(LightingSettingsPath) };
                AssetDatabase.CreateAsset(ls, LightingSettingsPath);
            }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 12f;      // texels per meter; plenty for a small room
            ls.lightmapPadding = 4;
            ls.lightmapMaxSize = 1024;
            ls.directionalityMode = LightmapsMode.NonDirectional; // cheaper on Quest
            ls.ao = true;
            ls.aoMaxDistance = 0.6f;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 256;
            ls.environmentSampleCount = 128;
            ls.maxBounces = 3;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        [MenuItem("Tools/Outlastaphobia/MuseumHub/Rebake Museum Hub Lighting")]
        public static void StartBake()
        {
            var scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path) || FindRoot(scene) == null)
            {
                EditorUtility.DisplayDialog("Museum Hub",
                    $"Open a saved scene that contains '{RootObjectName}' (use Build Museum Hub Mockup first).", "OK");
                return;
            }
            SetAssetDirs(scene);
            EnsureFolder(AssetDir);
            ConfigureLightingSettings();
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            Lightmapping.bakeCompleted += OnBakeCompleted;
            if (!Lightmapping.BakeAsync())
            {
                Lightmapping.bakeCompleted -= OnBakeCompleted;
                Debug.LogWarning("[MuseumHub] Lighting bake could not start. Use Window > Rendering > Lighting > Generate Lighting.");
            }
            else
                Debug.Log("[MuseumHub] Baking lighting (progress bar is at the bottom-right of the Editor)...");
        }

        static void OnBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            var scene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(scene.path) && FindRoot(scene) != null) EditorSceneManager.SaveScene(scene);
            Debug.Log("[MuseumHub] Lighting bake finished and scene saved.");
        }

        // ---------- Helpers ----------

        // Groups sit at the origin under the museum root, so their local space == world space.
        static Transform Group(string name, Transform root)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat,
            bool collider = false, bool rotatedParent = false)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            return Finish(pb, name, parent, localPos, Quaternion.identity, mat, collider, rotatedParent);
        }

        // World-space box with an arbitrary rotation (parent must be a top-level group at the origin).
        static GameObject BoxRot(string name, Transform parent, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            return Finish(pb, name, parent, pos, rot, mat, false, false);
        }

        // localToParent: pos/rot are relative to a (possibly rotated) parent; otherwise they are world space.
        static GameObject Finish(ProBuilderMesh pb, string name, Transform parent, Vector3 pos, Quaternion rot,
            Material mat, bool collider, bool localToParent)
        {
            var go = pb.gameObject;
            go.name = name;
            go.transform.SetParent(parent, false);
            if (localToParent)
            {
                go.transform.localPosition = pos;
                go.transform.localRotation = rot;
            }
            else
            {
                go.transform.position = pos;
                go.transform.rotation = rot;
            }
            pb.SetMaterial(pb.faces, mat);
            pb.ToMesh();
            pb.Refresh();
            MakeStatic(go);
            // Generates the UV2 channel lightmapping needs (fully qualified: UnityEditor.ProBuilder
            // has its own EditorUtility class that would clash with UnityEditor.EditorUtility).
            UnityEditor.ProBuilder.EditorMeshUtility.Optimize(pb, true);
            if (collider) go.AddComponent<MeshCollider>();
            return go;
        }

        static void MakeStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.ReflectionProbeStatic);
        }

        static void Strip(Transform p, string name, Wall w, float y0, float h, float t, Material m)
        {
            Vector3 pos = w.mid + w.inward * (t / 2f) + Vector3.up * (y0 + h / 2f);
            Box(name, p, pos, Size(w, w.length, t, h), m);
        }

        // Size vector for a box aligned with a wall: 'along' the wall, 'depth' out from it, 'height' up.
        static Vector3 Size(Wall w, float along, float depth, float height) =>
            Abs(w.tangent) * along + Abs(w.inward) * depth + Vector3.up * height;

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void CreateMaterials()
        {
            mFloor = Mat("Floor_Marble", new Color(0.9f, 0.88f, 0.84f), 0.78f);
            mInlay = Mat("Floor_Inlay", new Color(0.32f, 0.27f, 0.25f), 0.8f);
            mWall = Mat("Wall_Plaster", new Color(0.93f, 0.91f, 0.87f), 0.08f);
            mAccent = Mat("Wall_Accent", new Color(0.34f, 0.07f, 0.09f), 0.12f);
            mWainscot = Mat("Wall_Wainscot", new Color(0.78f, 0.75f, 0.7f), 0.2f);
            mTrim = Mat("Trim_White", new Color(0.96f, 0.95f, 0.92f), 0.35f);
            mWood = Mat("Wood_Dark", new Color(0.24f, 0.15f, 0.09f), 0.45f);
            mGold = Mat("Frame_Gold", new Color(0.83f, 0.66f, 0.3f), 0.65f, 0.9f);
            mBrass = Mat("Brass", new Color(0.7f, 0.55f, 0.3f), 0.5f, 0.8f);
            mCeiling = Mat("Ceiling", new Color(0.95f, 0.95f, 0.94f), 0.02f);
            mSkylight = Mat("Skylight_Glass", new Color(0.85f, 0.92f, 1f), 0.9f, 0f, new Color(0.85f, 0.92f, 1f) * 1.6f);
            mLeather = Mat("Bench_Leather", new Color(0.12f, 0.1f, 0.09f), 0.4f);
            mVelvet = Mat("Rope_Velvet", new Color(0.45f, 0.03f, 0.06f), 0.2f);
            mChrome = Mat("Chrome", new Color(0.8f, 0.8f, 0.8f), 0.85f, 1f);
            mFixture = Mat("Fixture_Black", new Color(0.05f, 0.05f, 0.05f), 0.5f, 0.3f);
            mPad = Mat("TeleportPad", new Color(0.1f, 0.7f, 0.7f), 0.3f, 0f, new Color(0.1f, 0.8f, 0.8f) * 0.8f);
            mPlinth = Mat("Plinth", new Color(0.92f, 0.92f, 0.9f), 0.3f);
            mBronze = Mat("Bronze", new Color(0.55f, 0.35f, 0.18f), 0.55f, 0.9f);
            mBacking = Mat("Canvas_Backing", new Color(0.08f, 0.07f, 0.07f), 0.1f);
            mEmptyCanvas = Mat("Canvas_Empty", new Color(0.16f, 0.16f, 0.16f), 0.05f);
            mPlaceholderCanvas = Mat("Canvas_Placeholder", new Color(0.45f, 0.4f, 0.36f), 0.1f);
        }

        static Material CanvasMat(string name, Texture2D tex) => Mat(name, Color.white, 0.1f, 0f, null, tex);

        static Material Mat(string name, Color c, float smooth, float metal = 0f, Color? emission = null, Texture tex = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;

            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", tex);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // Placeholder "painting": vertical gradient with a soft glowing shape.
        static Texture2D GradientTexture(string name, Color top, Color bottom, Color glow)
        {
            string path = $"{TexDir}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) AssetDatabase.DeleteAsset(path);

            const int size = 128;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name };
            var center = new Vector2(0.5f, 0.58f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (size - 1f), v = y / (size - 1f);
                    Color col = Color.Lerp(bottom, top, Mathf.SmoothStep(0, 1, v));
                    float d = Vector2.Distance(new Vector2(u, v * 1.25f), new Vector2(center.x, center.y * 1.25f));
                    float g = Mathf.Clamp01(1f - d / 0.28f);
                    col = Color.Lerp(col, glow, g * g * 0.85f);
                    float vig = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 0.9f);
                    col *= Mathf.Lerp(0.6f, 1f, vig);
                    col.a = 1f;
                    t.SetPixel(x, y, col);
                }
            t.Apply(true);
            AssetDatabase.CreateAsset(t, path);
            return t;
        }
    }
}
