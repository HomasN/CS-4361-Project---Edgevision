using ModularSciFiPack;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Edgevision.EditorTools
{
    /// <summary>
    /// Builds the playable levels as one continuous scene from the
    /// Modular Sci-Fi Pack floor, wall (Wall2_2.007), ceiling and door prefabs,
    /// always in the Clean (white) style.
    /// Menu: Edgevision > Build Levels.
    ///
    /// LEVEL 1  (x -12..12, floor y 0)
    ///   Prototype-style room without the doorway wall. A 2.4 m ledge runs
    ///   along the east wall with the exit door on top of it. The player must
    ///   resize a box into a ~1.2 m step to climb up; walking up to the door
    ///   opens it.
    ///
    /// LEVEL 2  (x 12..28, floor y 2.4 = ledge height)
    ///   Introduces buttons: a red square button in the middle of the room
    ///   holds the exit door open only while something is on it. Standing on
    ///   it opens the door, stepping off closes it, so the player must leave a
    ///   box on it to get through.
    ///
    /// LEVEL 3 placeholder: an empty corridor behind the Level 2 door.
    ///
    /// Module sizes are MEASURED from the prefabs at build time, and tiles are
    /// stretched slightly where needed so walls, floors and ceilings always
    /// meet exactly regardless of the pack's exact dimensions.
    /// </summary>
    public static class LevelBuilder
    {
        private const string ScenePath = "Assets/Scenes/Levels.unity";
        // Always use the pack's CLEAN (white) style, never Metal.
        private const string PackRoot = "Assets/Modular_SciFi_Pack (146 Objects, LowPoly)/";
        private const string PackPath = PackRoot + "Prefabs/Clean/";
        private const string CleanMaterialPath = PackRoot + "Materials/Clean.mat";
        private const string CleanTransparentMaterialPath = PackRoot + "Materials/CleanTransparent.mat";
        private const string FloorPrefabPath = PackPath + "Floor/Floor4_4.prefab";
        private const string WallPrefabPath = PackPath + "Walls/Wall2_2.007.prefab";
        private const string CeilingPrefabPath = PackPath + "Ceiling/Ceiling4_4.prefab";
        private const string DoorPrefabPath = PackPath + "Door_Open/Door1_Open.prefab";

        // Shared layout.
        private const float HalfWidth = 7f;      // rooms span z -7..7
        private const float CeilingY = 7f;       // both rooms share the ceiling height
        private const float LedgeHeight = 2.4f;  // jump apex is 1.5 m -> needs a resized box as a step

        // Level 1.
        private const float L1MinX = -12f, L1MaxX = 12f;
        private const float LedgeDepth = 4f;     // ledge spans x 8..12

        // Level 2.
        private const float L2MaxX = 28f;

        // Level 3 placeholder corridor.
        private const float CorridorLength = 8f;
        private const float CorridorHalfWidth = 2f;

        private static GameObject floorPrefab, wallPrefab, ceilingPrefab, doorPrefab;
        private static Material cleanMaterial, cleanTransparentMaterial;
        private static Vector2 wallModule;   // (width, height) of one wall tile
        private static Vector2 floorModule;  // (x, z) of one floor tile
        private static Vector2 ceilingModule;
        private static Vector2 doorModule;   // (width, height) of the door frame

        [MenuItem("Edgevision/Build Levels")]
        public static void Build()
        {
            // Building replaces the open scene: let the user save it first.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PrototypeRoomBuilder.EnsureFolder(PrototypeRoomBuilder.MaterialsFolder);
            PrototypeRoomBuilder.EnsureGrabbableLayer();
            int grabbableLayer = LayerMask.NameToLayer(PrototypeRoomBuilder.GrabbableLayerName);

            Material[] cubeMats =
            {
                PrototypeRoomBuilder.CreateMaterial("M_Cube_Small",  new Color(0.85f, 0.55f, 0.35f)),
                PrototypeRoomBuilder.CreateMaterial("M_Cube_Medium", new Color(0.45f, 0.65f, 0.90f)),
                PrototypeRoomBuilder.CreateMaterial("M_Cube_Large",  new Color(0.75f, 0.45f, 0.70f)),
            };
            Material buttonBaseMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonBase", new Color(0.18f, 0.18f, 0.2f));
            Material buttonRedMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonRed", new Color(0.85f, 0.05f, 0.05f));
            PrototypeRoomBuilder.MakeEmissive(buttonRedMat, new Color(0.6f, 0.02f, 0.02f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!LoadPrefabs()) // measures the modules inside the new, empty scene
                return;

            GameUI gameUI = PrototypeRoomBuilder.BuildUI();
            GameObject player = PrototypeRoomBuilder.BuildPlayer(gameUI,
                new Vector3(-9f, 0.1f, 0f), Quaternion.LookRotation(Vector3.right));

            BuildLevel1(player.transform, cubeMats, grabbableLayer);
            BuildLevel2(player.transform, cubeMats[1], grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel3Corridor();
            BuildLighting();

            EditorSceneManager.SaveScene(scene, ScenePath);
            PrototypeRoomBuilder.AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log($"[LevelBuilder] Built {ScenePath}. Measured modules: wall {wallModule}, floor {floorModule}, " +
                      $"ceiling {ceilingModule}, door {doorModule}. Press Play to test.");
        }

        // ================================================================ levels

        private static LevelDoor BuildLevel1(Transform player, Material[] cubeMats, int grabbableLayer)
        {
            Transform root = new GameObject("Level1").transform;

            FloorArea(root, "Floor", L1MinX, L1MaxX, -HalfWidth, HalfWidth, 0f);
            CeilingArea(root, "Ceiling", L1MinX, L1MaxX, -HalfWidth, HalfWidth, CeilingY);

            WallAlongX(root, "WallNorth", L1MinX, L1MaxX, HalfWidth, 0f, CeilingY);
            WallAlongX(root, "WallSouth", L1MinX, L1MaxX, -HalfWidth, 0f, CeilingY);
            WallAlongZ(root, "WallWest", -HalfWidth, HalfWidth, L1MinX, 0f, CeilingY);

            // Ledge: floor tiles on top, wall tiles on the front face, one solid collider.
            float ledgeFront = L1MaxX - LedgeDepth;
            Transform ledge = new GameObject("Ledge").transform;
            ledge.SetParent(root, false);
            FloorArea(ledge, "LedgeTop", ledgeFront, L1MaxX, -HalfWidth, HalfWidth, LedgeHeight);
            WallAlongZ(ledge, "LedgeFront", -HalfWidth, HalfWidth, ledgeFront, 0f, LedgeHeight);
            var solid = new GameObject("LedgeCollider");
            solid.transform.SetParent(ledge, false);
            solid.transform.position = new Vector3(ledgeFront + LedgeDepth / 2f, LedgeHeight / 2f, 0f);
            solid.AddComponent<BoxCollider>().size = new Vector3(LedgeDepth, LedgeHeight, HalfWidth * 2f);

            // East wall, shared with Level 2, with the exit door up on the ledge.
            LevelDoor door = WallAlongZWithDoor(root, "WallEast_Door1", -HalfWidth, HalfWidth, L1MaxX, 0f, CeilingY,
                                                LedgeHeight, LevelDoor.OpenMode.Proximity, player, null);

            // Starting boxes (0.5 / 1.0 / 1.5 m): one must be resized to ~1.2 m as a step.
            PrototypeRoomBuilder.CreateGrabbableCube("L1_Cube_Small",  new Vector3(-6f, 0.25f, -3f), 0.5f, cubeMats[0], grabbableLayer);
            PrototypeRoomBuilder.CreateGrabbableCube("L1_Cube_Medium", new Vector3(-6f, 0.50f,  0f), 1.0f, cubeMats[1], grabbableLayer);
            PrototypeRoomBuilder.CreateGrabbableCube("L1_Cube_Large",  new Vector3(-6f, 0.75f,  3f), 1.5f, cubeMats[2], grabbableLayer);
            return door;
        }

        private static void BuildLevel2(Transform player, Material cubeMat, int grabbableLayer,
                                        Material buttonBaseMat, Material buttonRedMat)
        {
            Transform root = new GameObject("Level2").transform;
            float y = LedgeHeight;

            FloorArea(root, "Floor", L1MaxX, L2MaxX, -HalfWidth, HalfWidth, y);
            CeilingArea(root, "Ceiling", L1MaxX, L2MaxX, -HalfWidth, HalfWidth, CeilingY);
            WallAlongX(root, "WallNorth", L1MaxX, L2MaxX, HalfWidth, y, CeilingY);
            WallAlongX(root, "WallSouth", L1MaxX, L2MaxX, -HalfWidth, y, CeilingY);
            // West wall is Level 1's east wall (the modules are double-sided).

            PressureButton button = BuildButton(root, new Vector3((L1MaxX + L2MaxX) / 2f, y, 0f), buttonBaseMat, buttonRedMat);

            WallAlongZWithDoor(root, "WallEast_Door2", -HalfWidth, HalfWidth, L2MaxX, y, CeilingY,
                               y, LevelDoor.OpenMode.Button, player, button);

            // A box to leave on the button.
            PrototypeRoomBuilder.CreateGrabbableCube("L2_Cube", new Vector3(L1MaxX + 4f, y + 0.5f, -4f), 1.0f, cubeMat, grabbableLayer);
        }

        private static void BuildLevel3Corridor()
        {
            Transform root = new GameObject("Level3_Corridor (placeholder)").transform;
            float y = LedgeHeight;
            float halfW = Mathf.Max(CorridorHalfWidth, doorModule.x / 2f + 0.5f);
            float top = y + Mathf.Max(3.4f, doorModule.y + 0.4f);
            float endX = L2MaxX + CorridorLength;

            FloorArea(root, "Floor", L2MaxX, endX, -halfW, halfW, y);
            CeilingArea(root, "Ceiling", L2MaxX, endX, -halfW, halfW, top);
            WallAlongX(root, "WallNorth", L2MaxX, endX, halfW, y, top);
            WallAlongX(root, "WallSouth", L2MaxX, endX, -halfW, y, top);
            WallAlongZ(root, "WallEnd", -halfW, halfW, endX, y, top);
        }

        private static PressureButton BuildButton(Transform parent, Vector3 position, Material baseMat, Material redMat)
        {
            var buttonGo = new GameObject("RedButton");
            buttonGo.transform.SetParent(parent, false);
            buttonGo.transform.position = position;

            GameObject baseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseGo.name = "Base";
            baseGo.transform.SetParent(buttonGo.transform, false);
            baseGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            baseGo.transform.localScale = new Vector3(1.6f, 0.08f, 1.6f);
            baseGo.GetComponent<Renderer>().sharedMaterial = baseMat;

            // Red square plate: visual only, the base carries the collider.
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.SetParent(buttonGo.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            plate.transform.localScale = new Vector3(1.2f, 0.06f, 1.2f);
            plate.GetComponent<Renderer>().sharedMaterial = redMat;

            var button = buttonGo.AddComponent<PressureButton>();
            PrototypeRoomBuilder.SetObjectField(button, "plate", plate.transform);
            return button;
        }

        private static void BuildLighting()
        {
            var lights = new GameObject("Lights").transform;
            float ly = CeilingY - 0.6f;
            AddPointLight(lights, "L1_Light_A", new Vector3(-6f, ly, 0f), 16f);
            AddPointLight(lights, "L1_Light_B", new Vector3(5f, ly, 0f), 16f);
            AddPointLight(lights, "L2_Light", new Vector3((L1MaxX + L2MaxX) / 2f, ly, 0f), 16f);
            AddPointLight(lights, "Corridor_Light", new Vector3(L2MaxX + CorridorLength / 2f, LedgeHeight + 2.8f, 0f), 8f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
        }

        private static void AddPointLight(Transform parent, string name, Vector3 position, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.98f, 0.94f);
            l.intensity = 2.5f;
            l.range = range;
            l.shadows = LightShadows.Soft;
        }

        // ================================================================ modular building blocks

        private static void FloorArea(Transform parent, string name, float minX, float maxX, float minZ, float maxZ, float topY)
        {
            Transform group = Group(parent, name);
            TileArea(group, floorPrefab, floorModule, minX, maxX, minZ, maxZ, topY, true);
        }

        private static void CeilingArea(Transform parent, string name, float minX, float maxX, float minZ, float maxZ, float bottomY)
        {
            Transform group = Group(parent, name);
            TileArea(group, ceilingPrefab, ceilingModule, minX, maxX, minZ, maxZ, bottomY, false);
        }

        private static void TileArea(Transform parent, GameObject prefab, Vector2 module,
                                     float minX, float maxX, float minZ, float maxZ, float y, bool anchorTop)
        {
            int nx = Tiles(maxX - minX, module.x);
            int nz = Tiles(maxZ - minZ, module.y);
            float sx = (maxX - minX) / nx, sz = (maxZ - minZ) / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var anchor = new Vector3(minX + sx * (i + 0.5f), y, minZ + sz * (j + 0.5f));
                    PlaceModule(prefab, parent, anchor, false, new Vector3(sx, 0f, sz), anchorTop);
                }
        }

        /// <summary>Wall running along X at a fixed Z, from y0 to y1.</summary>
        private static void WallAlongX(Transform parent, string name, float minX, float maxX, float z, float y0, float y1)
        {
            Transform group = Group(parent, name);
            WallRun(group, minX, maxX, y0, y1, a => new Vector3(a, 0f, z), false);
        }

        /// <summary>Wall running along Z at a fixed X, from y0 to y1.</summary>
        private static void WallAlongZ(Transform parent, string name, float minZ, float maxZ, float x, float y0, float y1)
        {
            Transform group = Group(parent, name);
            WallRun(group, minZ, maxZ, y0, y1, a => new Vector3(x, 0f, a), true);
        }

        private static void WallRun(Transform parent, float min, float max, float y0, float y1,
                                    System.Func<float, Vector3> at, bool alongZ)
        {
            if (max - min < 0.05f || y1 - y0 < 0.05f)
                return;
            int cols = Tiles(max - min, wallModule.x);
            int rows = Tiles(y1 - y0, wallModule.y);
            float w = (max - min) / cols, h = (y1 - y0) / rows;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    Vector3 anchor = at(min + w * (c + 0.5f));
                    anchor.y = y0 + h * r;
                    PlaceModule(wallPrefab, parent, anchor, alongZ, new Vector3(alongZ ? 0f : w, h, alongZ ? w : 0f), false);
                }
        }

        /// <summary>
        /// Wall along Z at a fixed X with a door centred at z = 0 whose sill is
        /// at doorBottom. Wall tiles fill the space beside, below and above it.
        /// </summary>
        private static LevelDoor WallAlongZWithDoor(Transform parent, string name, float minZ, float maxZ, float x,
                                                    float y0, float y1, float doorBottom,
                                                    LevelDoor.OpenMode mode, Transform player, PressureButton button)
        {
            Transform group = Group(parent, name);
            float half = doorModule.x / 2f;
            System.Func<float, Vector3> at = a => new Vector3(x, 0f, a);

            WallRun(group, minZ, -half, y0, y1, at, true);
            WallRun(group, half, maxZ, y0, y1, at, true);
            WallRun(group, -half, half, y0, doorBottom, at, true);
            float doorTop = doorBottom + doorModule.y;
            WallRun(group, -half, half, doorTop, y1, at, true);

            GameObject doorGo = PlaceModule(doorPrefab, group, new Vector3(x, doorBottom, 0f), true, Vector3.zero, false);
            doorGo.name = name.Replace("WallEast_", "");
            doorGo.isStatic = false; // moving parts must not be static-batched

            // The pack's door leaves have no colliders; give each a box so a
            // closed door actually blocks the player and held objects.
            foreach (Transform t in doorGo.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToUpperInvariant();
                if (t != doorGo.transform && (n.EndsWith("_L") || n.EndsWith("_R")) &&
                    t.GetComponent<MeshFilter>() != null && t.GetComponent<Collider>() == null)
                    t.gameObject.AddComponent<BoxCollider>(); // auto-fits the leaf mesh
            }

            SimpleAutoDoor auto = doorGo.GetComponent<SimpleAutoDoor>();
            if (auto == null)
                auto = doorGo.AddComponent<SimpleAutoDoor>();
            auto.motion = SimpleAutoDoor.Motion.Slide;
            PrefabUtility.RecordPrefabInstancePropertyModifications(auto);

            var levelDoor = doorGo.AddComponent<LevelDoor>();
            var so = new SerializedObject(levelDoor);
            so.FindProperty("mode").enumValueIndex = (int)mode;
            so.FindProperty("player").objectReferenceValue = player;
            so.FindProperty("button").objectReferenceValue = button;
            so.ApplyModifiedPropertiesWithoutUndo();
            return levelDoor;
        }

        /// <summary>
        /// Instantiates a prefab (kept as a prefab instance), rotates it so its
        /// wide horizontal side runs along world X (alongZ = false) or Z, scales
        /// it to the requested world size (0 on an axis = keep), centres it on
        /// the anchor in XZ and puts its bottom (or top) at anchor.y.
        /// </summary>
        private static GameObject PlaceModule(GameObject prefab, Transform parent, Vector3 anchor, bool alongZ,
                                              Vector3 worldSize, bool anchorTop)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Bounds b = MeasureBounds(go);

            bool wideIsX = b.size.x >= b.size.z;
            bool yaw90 = wideIsX == alongZ; // rotate when the wide side points the wrong way
            Quaternion rot = Quaternion.Euler(0f, yaw90 ? 90f : 0f, 0f);

            Vector3 desiredLocal = yaw90 ? new Vector3(worldSize.z, worldSize.y, worldSize.x) : worldSize;
            Vector3 s = new Vector3(
                ScaleFor(desiredLocal.x, b.size.x),
                ScaleFor(desiredLocal.y, b.size.y),
                ScaleFor(desiredLocal.z, b.size.z));

            float halfHeight = b.extents.y * s.y;
            Vector3 worldCentre = new Vector3(anchor.x, anchor.y + (anchorTop ? -halfHeight : halfHeight), anchor.z);
            Vector3 pos = worldCentre - rot * Vector3.Scale(b.center, s);

            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = s;
            go.isStatic = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            ForceCleanMaterials(go);
            return go;
        }

        /// <summary>Swaps any Metal-style material on a module for its Clean equivalent.</summary>
        private static void ForceCleanMaterials(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name == "Metal" && cleanMaterial != null) { mats[i] = cleanMaterial; changed = true; }
                    else if (mats[i].name == "MetalTransparent" && cleanTransparentMaterial != null) { mats[i] = cleanTransparentMaterial; changed = true; }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
        }

        private static float ScaleFor(float desired, float actual) =>
            desired > 0f && actual > 0.01f ? desired / actual : 1f;

        private static int Tiles(float length, float module) =>
            Mathf.Max(1, Mathf.RoundToInt(length / Mathf.Max(0.1f, module)));

        private static Bounds MeasureBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static bool LoadPrefabs()
        {
            floorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FloorPrefabPath);
            wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefabPath);
            ceilingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CeilingPrefabPath);
            doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefabPath);
            cleanMaterial = AssetDatabase.LoadAssetAtPath<Material>(CleanMaterialPath);
            cleanTransparentMaterial = AssetDatabase.LoadAssetAtPath<Material>(CleanTransparentMaterialPath);
            if (floorPrefab == null || wallPrefab == null || ceilingPrefab == null || doorPrefab == null)
            {
                Debug.LogError("[LevelBuilder] Modular Sci-Fi Pack prefabs not found under '" + PackPath +
                               "'. Make sure the pack is imported.");
                return false;
            }

            floorModule = HorizontalSize(floorPrefab);
            ceilingModule = HorizontalSize(ceilingPrefab);
            Vector3 w = Size(wallPrefab);
            wallModule = new Vector2(Mathf.Max(w.x, w.z), w.y);
            Vector3 d = Size(doorPrefab);
            doorModule = new Vector2(Mathf.Max(d.x, d.z), d.y);
            return true;
        }

        private static Vector3 Size(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 size = MeasureBounds(go).size;
            Object.DestroyImmediate(go);
            return size;
        }

        private static Vector2 HorizontalSize(GameObject prefab)
        {
            Vector3 s = Size(prefab);
            return new Vector2(s.x, s.z);
        }
    }
}
