using System.IO;
using GridboxGeneratorLite;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Edgevision.EditorTools
{
    /// <summary>
    /// Builds the playable levels as one continuous scene.
    /// Menu: Edgevision > Build Levels  ->  Assets/Scenes/Levels.unity
    ///
    /// LOOK
    ///   Grid textures are generated with GridBox Architect Lite (1 m cells):
    ///   walls + ceiling white with black lines, floors dark gray with
    ///   white lines, ledges blueprint blue with white lines. Every surface is a box
    ///   mesh whose UVs are baked in WORLD metres, so the grid is always 1 m
    ///   and lines up across neighbouring surfaces. Grabbable objects are
    ///   PolyOne boxes (SM_Boxes_08 cubes, SM_Boxes_09 non-cubes). Doors are two orange sliding panels.
    ///
    /// LEVEL 1  (x -2..12, floor y 0)
    ///   14 x 14 m square room (ledge included). A 2.4 m ledge runs along the east wall with the
    ///   exit door on top of it: resize a box into a ~1.2 m step, climb up and
    ///   walk to the door to open it.
    ///
    /// LEVEL 2  (floor y 2.4)
    ///   A red square button in the middle of the room holds the exit door
    ///   open only while the player or a box rests on it.
    ///
    /// LEVEL 3: empty placeholder corridor.
    /// </summary>
    public static class LevelBuilder
    {
        private const string ScenePath = "Assets/Scenes/Levels.unity";
        private const string GridFolder = "Assets/Materials/Grid";
        private const string MeshAssetPath = "Assets/Materials/Grid/LevelMeshes.asset";
        private const string BoxPrefabFolder = "Assets/PolyOne/Boxes/Prefabs/";
        private const string CubeBox = "SM_Boxes_08";    // cube-shaped boxes
        private const string NonCubeBox = "SM_Boxes_09"; // non-cube boxes

        // Layout (metres).
        private const float T = 0.5f;            // wall / slab thickness
        private const float HalfWidth = 7f;      // rooms span z -7..7
        private const float CeilingY = 7f;
        private const float LedgeHeight = 2.4f;  // jump apex is 1.5 m -> needs a resized box as a step
        private const float LedgeDepth = 4f;
        private const float DoorWidth = 2f;
        private const float DoorHeight = 2.6f;

        private const float L1MaxX = 12f, L1MinX = L1MaxX - 2f * HalfWidth; // level 1 interior: 14 x 14 m square incl. ledge
        private const float L2MinX = L1MaxX + T, L2MaxX = L2MinX + 13f; // level 2 interior
        private const float CorridorLength = 8f, CorridorHalfWidth = 2f, CorridorHeight = 3f;

        private static Material wallMat, floorMat, ledgeMat, doorMat, lightPanelMat;
        private static Mesh meshContainer; // main asset that baked meshes are added to

        [MenuItem("Edgevision/Build Levels")]
        public static void Build()
        {
            // Building replaces the open scene: let the user save it first.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PrototypeRoomBuilder.EnsureFolder(PrototypeRoomBuilder.MaterialsFolder);
            PrototypeRoomBuilder.EnsureFolder(GridFolder);
            PrototypeRoomBuilder.EnsureGrabbableLayer();
            int grabbableLayer = LayerMask.NameToLayer(PrototypeRoomBuilder.GrabbableLayerName);

            wallMat = GridMaterial("M_Grid_Wall", new Color(0.97f, 0.97f, 0.97f), new Color(0.05f, 0.05f, 0.05f));  // white with black grid
            floorMat = GridMaterial("M_Grid_Floor", new Color(0.22f, 0.22f, 0.23f), new Color(0.95f, 0.95f, 0.95f)); // dark gray with white grid
            ledgeMat = GridMaterial("M_Grid_Ledge", new Color(0.13f, 0.33f, 0.62f), new Color(0.95f, 0.97f, 1f));    // blueprint: blue with white grid
            doorMat = PrototypeRoomBuilder.CreateMaterial("M_DoorOrange", new Color(1f, 0.5f, 0.1f));
            lightPanelMat = PrototypeRoomBuilder.CreateMaterial("M_LightPanel", Color.white);
            PrototypeRoomBuilder.MakeEmissive(lightPanelMat, new Color(3f, 3f, 2.85f));
            Material buttonBaseMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonBase", new Color(0.18f, 0.18f, 0.2f));
            Material buttonRedMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonRed", new Color(0.85f, 0.05f, 0.05f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BeginMeshAsset();

            GameUI gameUI = PrototypeRoomBuilder.BuildUI();
            Transform player = PrototypeRoomBuilder.BuildPlayer(gameUI,
                new Vector3(L1MinX + 1.5f, 0.1f, 0f), Quaternion.LookRotation(Vector3.right)).transform;

            BuildLevel1(player, grabbableLayer);
            BuildLevel2(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel3Corridor();
            BuildLighting();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            PrototypeRoomBuilder.AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log("[LevelBuilder] Built " + ScenePath + ". Press Play to test.");
        }

        // ================================================================ levels

        private static void BuildLevel1(Transform player, int grabbableLayer)
        {
            Transform root = Group(null, "Level1");
            float minX = L1MinX - T, maxX = L1MaxX + T; // include wall thickness for slabs

            Box(root, "Floor", new Vector3(minX, -T, -HalfWidth - T), new Vector3(maxX, 0f, HalfWidth + T), floorMat);
            Box(root, "Ceiling", new Vector3(minX, CeilingY, -HalfWidth - T), new Vector3(maxX, CeilingY + T, HalfWidth + T), wallMat);
            Box(root, "WallNorth", new Vector3(minX, 0f, HalfWidth), new Vector3(maxX, CeilingY, HalfWidth + T), wallMat);
            Box(root, "WallSouth", new Vector3(minX, 0f, -HalfWidth - T), new Vector3(maxX, CeilingY, -HalfWidth), wallMat);
            Box(root, "WallWest", new Vector3(minX, 0f, -HalfWidth), new Vector3(L1MinX, CeilingY, HalfWidth), wallMat);

            Box(root, "Ledge", new Vector3(L1MaxX - LedgeDepth, 0f, -HalfWidth), new Vector3(L1MaxX, LedgeHeight, HalfWidth), ledgeMat);

            // East wall (shared with Level 2) with the exit door up on the ledge.
            WallWithDoor(root, "WallEast", L1MaxX, L1MaxX + T, 0f, CeilingY, LedgeHeight,
                         LevelDoor.OpenMode.Proximity, player, null);

            // Starting boxes (0.5 / 1.0 / 1.5 m): one must be resized to ~1.2 m as a step.
            // Positions / yaw taken from the hand-tuned layout in Levels.unity.
            GrabbableBox(NonCubeBox, "Box_Long", root, new Vector3(4.10f, 0f, -1.79f), -47.716f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_Medium", root, new Vector3(5.28f, 0f, -4.46f), 13.995f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_Large", root, new Vector3(3.00f, 0f, 3.00f), 28.227f, 1.5f, grabbableLayer);
        }

        private static void BuildLevel2(Transform player, int grabbableLayer, Material buttonBaseMat, Material buttonRedMat)
        {
            Transform root = Group(null, "Level2");
            float y = LedgeHeight;
            float maxX = L2MaxX + T;

            Box(root, "Floor", new Vector3(L2MinX, y - T, -HalfWidth - T), new Vector3(maxX, y, HalfWidth + T), floorMat);
            Box(root, "Ceiling", new Vector3(L2MinX, CeilingY, -HalfWidth - T), new Vector3(maxX, CeilingY + T, HalfWidth + T), wallMat);
            Box(root, "WallNorth", new Vector3(L2MinX, y, HalfWidth), new Vector3(maxX, CeilingY, HalfWidth + T), wallMat);
            Box(root, "WallSouth", new Vector3(L2MinX, y, -HalfWidth - T), new Vector3(maxX, CeilingY, -HalfWidth), wallMat);
            // West wall is Level 1's east wall.

            PressureButton button = BuildButton(root, new Vector3((L2MinX + L2MaxX) / 2f, y, 0f), buttonBaseMat, buttonRedMat);

            WallWithDoor(root, "WallEast", L2MaxX, L2MaxX + T, y, CeilingY, y,
                         LevelDoor.OpenMode.Button, player, button);

            GrabbableBox(CubeBox, "Box", root, new Vector3(21.73f, y, -4.33f), -25.988f, 1.0f, grabbableLayer);
        }

        private static void BuildLevel3Corridor()
        {
            Transform root = Group(null, "Level3_Corridor (placeholder)");
            float y = LedgeHeight, top = y + CorridorHeight;
            float minX = L2MaxX + T, maxX = minX + CorridorLength;
            float hw = CorridorHalfWidth;

            Box(root, "Floor", new Vector3(minX, y - T, -hw - T), new Vector3(maxX + T, y, hw + T), floorMat);
            Box(root, "Ceiling", new Vector3(minX, top, -hw - T), new Vector3(maxX + T, top + T, hw + T), wallMat);
            Box(root, "WallNorth", new Vector3(minX, y, hw), new Vector3(maxX + T, top, hw + T), wallMat);
            Box(root, "WallSouth", new Vector3(minX, y, -hw - T), new Vector3(maxX + T, top, -hw), wallMat);
            Box(root, "WallEnd", new Vector3(maxX, y, -hw), new Vector3(maxX + T, top, hw), wallMat);
        }

        // ================================================================ pieces

        /// <summary>
        /// A wall spanning x0..x1 (thickness) and z -HalfWidth..HalfWidth, from y0 to y1,
        /// with a door opening centred at z = 0 whose sill is at doorBottom.
        /// </summary>
        private static LevelDoor WallWithDoor(Transform parent, string name, float x0, float x1, float y0, float y1,
                                              float doorBottom, LevelDoor.OpenMode mode, Transform player, PressureButton button)
        {
            Transform group = Group(parent, name);
            float hd = DoorWidth / 2f, doorTop = doorBottom + DoorHeight;

            Box(group, "Left", new Vector3(x0, y0, -HalfWidth), new Vector3(x1, y1, -hd), wallMat);
            Box(group, "Right", new Vector3(x0, y0, hd), new Vector3(x1, y1, HalfWidth), wallMat);
            if (doorBottom - y0 > 0.01f)
                Box(group, "BelowDoor", new Vector3(x0, y0, -hd), new Vector3(x1, doorBottom, hd), wallMat);
            Box(group, "AboveDoor", new Vector3(x0, doorTop, -hd), new Vector3(x1, y1, hd), wallMat);

            // Door: pivot at the bottom-centre of the opening, two orange panels.
            var doorGo = new GameObject(name + "_Door");
            doorGo.transform.SetParent(group, false);
            doorGo.transform.position = new Vector3((x0 + x1) / 2f, doorBottom, 0f);

            const float panelThickness = 0.12f;
            Transform left = Panel(doorGo.transform, "Panel_L", new Vector3(0f, DoorHeight / 2f, -hd / 2f),
                                   new Vector3(panelThickness, DoorHeight, hd));
            Transform right = Panel(doorGo.transform, "Panel_R", new Vector3(0f, DoorHeight / 2f, hd / 2f),
                                    new Vector3(panelThickness, DoorHeight, hd));

            var door = doorGo.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("mode").enumValueIndex = (int)mode;
            so.FindProperty("player").objectReferenceValue = player;
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("leftPanel").objectReferenceValue = left;
            so.FindProperty("rightPanel").objectReferenceValue = right;
            so.FindProperty("slideDistance").floatValue = hd + 0.15f; // slide fully into the wall so open panels are hidden
            so.FindProperty("doorHeight").floatValue = DoorHeight;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        private static Transform Panel(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube); // keeps its BoxCollider: blocks when closed
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = size;
            p.GetComponent<Renderer>().sharedMaterial = doorMat;
            return p.transform;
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

        /// <summary>
        /// Places a PolyOne box prefab as a grabbable object, scaled so its
        /// largest side is targetSize, resting with its bottom on floorPoint.
        /// SM_Boxes_08 for cubes, SM_Boxes_09 for non-cube boxes.
        /// </summary>
        private static void GrabbableBox(string prefabName, string name, Transform parent, Vector3 floorPoint,
                                         float yaw, float targetSize, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabFolder + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogError("[LevelBuilder] Missing box prefab: " + BoxPrefabFolder + prefabName + ".prefab");
                return;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds b = RendererBounds(go);
            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float s = largest > 0.001f ? targetSize / largest : 1f;
            go.transform.localScale = go.transform.localScale * s;

            // Turn it by yaw, then rest the scaled box's bottom-centre on floorPoint (+1 cm so it drops into place).
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 offset = rot * (b.center * s);
            go.transform.SetPositionAndRotation(new Vector3(floorPoint.x - offset.x,
                                                            floorPoint.y - (b.min.y * s) + 0.01f,
                                                            floorPoint.z - offset.z), rot);
            go.transform.SetParent(parent, true);

            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            if (go.GetComponent<Collider>() == null)
                go.AddComponent<BoxCollider>();
            if (go.GetComponent<ObjectGrabbable>() == null) go.AddComponent<ObjectGrabbable>();
            if (go.GetComponent<PerspectiveScaler>() == null) go.AddComponent<PerspectiveScaler>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        }

        private static void BuildLighting()
        {
            Transform lights = Group(null, "Lights");
            Vector2 big = new Vector2(2f, 1f), small = new Vector2(1.5f, 0.75f);
            CeilingLight(lights, "L1_Light_A", new Vector3(L1MinX + 4f, CeilingY, 0f), big, 16f);
            CeilingLight(lights, "L1_Light_B", new Vector3(L1MaxX - 3f, CeilingY, 0f), big, 16f);
            CeilingLight(lights, "L2_Light", new Vector3((L2MinX + L2MaxX) / 2f, CeilingY, 0f), big, 16f);
            CeilingLight(lights, "Corridor_Light", new Vector3(L2MaxX + T + CorridorLength / 2f, LedgeHeight + CorridorHeight, 0f), small, 8f,
                         castShadows: false); // keeps the shadow atlas from overflowing

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.52f);
        }

        /// <summary>
        /// Rectangular flat ceiling light: a thin glowing panel flush with the
        /// ceiling (size = x by z metres) with a real-time point light just below it.
        /// (URP has no real-time area lights, so the panel is emissive and the
        /// point light does the actual lighting.)
        /// </summary>
        private static void CeilingLight(Transform parent, string name, Vector3 ceilingPoint, Vector2 size, float range,
                                         bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = ceilingPoint;

            const float panelThickness = 0.06f;
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Panel";
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.transform.SetParent(go.transform, false);
            panel.transform.localPosition = new Vector3(0f, -panelThickness / 2f + 0.01f, 0f);
            panel.transform.localScale = new Vector3(size.x, panelThickness, size.y);
            var mr = panel.GetComponent<MeshRenderer>();
            mr.sharedMaterial = lightPanelMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            AddPointLight(lightGo, range, castShadows);
        }

        private static void AddPointLight(GameObject go, float range, bool castShadows)
        {
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.98f, 0.95f);
            l.intensity = 2.5f;
            l.range = range;
            l.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        }

        // ================================================================ gridded boxes

        /// <summary>
        /// Static box from world-space min to max corner, with a baked mesh whose
        /// UVs are world metres (1 texture tile = 1 m on every face).
        /// </summary>
        private static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, Material mat)
        {
            Vector3 centre = (min + max) * 0.5f;
            Vector3 size = max - min;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.isStatic = true;

            Mesh mesh = BakeBoxMesh(centre, size);
            mesh.name = (parent != null ? parent.name + "_" : "") + name;
            AddMeshToAsset(mesh);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static Mesh BakeBoxMesh(Vector3 centre, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            // For each face: normal n, and in-plane axes a (right) and b (up) seen from outside (a x b = -n).
            Vector3[,] faces =
            {
                { Vector3.right,   Vector3.forward, Vector3.up },
                { Vector3.left,    Vector3.back,    Vector3.up },
                { Vector3.up,      Vector3.right,   Vector3.forward },
                { Vector3.down,    Vector3.right,   Vector3.back },
                { Vector3.forward, Vector3.left,    Vector3.up },
                { Vector3.back,    Vector3.right,   Vector3.up },
            };

            var verts = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var tris = new int[36];
            float[,] corners = { { -1, -1 }, { -1, 1 }, { 1, 1 }, { 1, -1 } };

            for (int f = 0; f < 6; f++)
            {
                Vector3 n = faces[f, 0], a = faces[f, 1], b = faces[f, 2];
                for (int c = 0; c < 4; c++)
                {
                    Vector3 local = Vector3.Scale(n, h) + Vector3.Scale(a * corners[c, 0], h) + Vector3.Scale(b * corners[c, 1], h);
                    int i = f * 4 + c;
                    verts[i] = local;
                    normals[i] = n;
                    Vector3 w = centre + local; // world position -> UV in metres
                    uvs[i] = Mathf.Abs(n.x) > 0.5f ? new Vector2(w.z, w.y)
                           : Mathf.Abs(n.y) > 0.5f ? new Vector2(w.x, w.z)
                           : new Vector2(w.x, w.y);
                }
                int v = f * 4, t = f * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }

            var mesh = new Mesh { vertices = verts, normals = normals, uv = uvs, triangles = tris };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BeginMeshAsset()
        {
            AssetDatabase.DeleteAsset(MeshAssetPath);
            meshContainer = null;
        }

        private static void AddMeshToAsset(Mesh mesh)
        {
            if (meshContainer == null)
            {
                meshContainer = mesh;
                AssetDatabase.CreateAsset(mesh, MeshAssetPath);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, meshContainer);
            }
        }

        // ================================================================ GridBox materials

        /// <summary>
        /// Generates a 1 m grid tile with GridBox Architect Lite (plain grid, no
        /// labels or guides), saves it as a PNG and returns a URP Lit material using it.
        /// </summary>
        private static Material GridMaterial(string name, Color background, Color lines)
        {
            var settings = new GridGenerationSettings
            {
                resolution = 512,
                antiAliasing = true,
                gridPattern = GridPattern.Standard,
                gridSize = 1,           // one cell per texture tile = 1 m
                lineThickness = 3f,
                borderThickness = 3f,   // tile edges -> grid lines when tiled
                backgroundColor = background,
                gridLineColor = lines,
                borderColor = lines,
                showLabels = false,
                showCenterCross = false,
                showUVGuides = false,
            };

            string texPath = GridFolder + "/T_" + name.Substring(2) + ".png";
            Texture2D tex = GridboxTextureGenerator.GenerateTexture(settings);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8; // keeps floor lines crisp at grazing angles
                importer.SaveAndReimport();
            }
            Texture2D saved = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = GridFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", saved);
            mat.mainTexture = saved;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ================================================================ helpers

        private static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            if (parent != null) t.SetParent(parent, false);
            return t;
        }

        private static Bounds RendererBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}
