using System.IO;
using System.Collections.Generic;
using GridboxGeneratorLite;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReBoxed.EditorTools
{
    /// <summary>
    /// Builds the playable levels as one continuous scene.
    /// Menu: ReBoxed > Build Levels  ->  Assets/Scenes/Levels.unity
    ///
    /// LOOK
    ///   Grid textures are generated with GridBox Architect Lite (1 m cells):
    ///   walls + ceiling white with black lines, floors dark gray with
    ///   white lines. Every surface is a box
    ///   mesh whose UVs are baked in WORLD metres, so the grid is always 1 m
    ///   and lines up across neighbouring surfaces. Grabbable objects are
    ///   PolyOne boxes (SM_Boxes_08 cubes, SM_Boxes_09 non-cubes). Doors are two orange sliding panels.
    ///
    /// LEVEL 1  (x -2..12, floor y -4.8)
    ///   14 x 14 m square pit. The exit door sits 7.2 m up the east wall (sill at
    ///   y 2.4, level with Level 2) with an orange arrow below it pointing up:
    ///   resize a box into a big step, climb up and walk to the door to open it.
    ///
    /// LEVEL 2  (floor y 2.4)
    ///   A red square button in the middle of the room holds the exit door
    ///   open only while the player or a box rests on it.
    ///
    /// LEVEL 3  (18 x 8 m, floor y 2.4)
    ///   Two red buttons must be pressed at the same time to open the exit
    ///   door in the south wall. A flat long box (plank) is provided.
    ///
    /// LEVEL 4  (11 x 10 m, floor y 2.4, south of Level 3)
    ///   A 0.6 m square hole 1 m up the east (left) wall leads into a short
    ///   tunnel with a small red button at the back. Shrink the 2 m box until it
    ///   fits in the hole and drop it on the button to open the south door.
    ///
    /// LEVEL 5  (11 x 12 m pit, floor y -2.4, south of Level 4)
    ///   Drop in from Level 4. The exit door sits 4.8 m up the south wall and only
    ///   opens while BOTH buttons are pressed: weigh them down with two boxes and
    ///   grow the third into a step to climb up to the door.
    ///
    /// After Level 5: empty placeholder corridor running south.
    ///
    /// Every doorway has an invisible barrier that stops boxes but not the
    /// player, so boxes can't be carried between rooms.
    /// </summary>
    public static class LevelBuilder
    {
        private const string ScenePath = "Assets/Scenes/Levels.unity";
        private const string GridFolder = "Assets/Materials/Grid";
        private const string MeshAssetPath = "Assets/Materials/Grid/LevelMeshes.asset";
        private const string BoxPrefabFolder = "Assets/PolyOne/Boxes/Prefabs/";
        private const string DoorAudioFolder = "Assets/ThirdParty/BigSoundBank/DoorAudio/";
        private const string LandingClipPath = "Assets/ThirdParty/Kenney/ImpactSounds/footstep_concrete_003.ogg";
        private const string FootstepFolder = "Assets/ThirdParty/Kenney/RpgAudio/";
        private const string CubeBox = "SM_Boxes_08";    // cube-shaped boxes
        private const string NonCubeBox = "SM_Boxes_09"; // non-cube boxes

        // Layout (metres).
        private const float T = 0.5f;            // wall / slab thickness
        private const float HalfWidth = 7f;      // rooms span z -7..7
        private const float CeilingY = 7f;
        private const float LedgeHeight = 2.4f;  // door sill / upper floor height (Level 2 onward)
        private const float L1FloorY = LedgeHeight - 3f * LedgeHeight; // level 1 pit: door sill 3x higher above its floor
        private const float DoorWidth = 2f;
        private const float DoorHeight = 2.6f;

        private const float L1MaxX = 12f, L1MinX = L1MaxX - 2f * HalfWidth; // level 1 interior: 14 x 14 m square
        private const float L2MinX = L1MaxX + T, L2MaxX = L2MinX + 13f; // level 2 interior
        private const float L3MinX = L2MaxX + T, L3MaxX = L3MinX + 18f; // level 3 interior: 18 x 8 m
        private const float L3HalfWidth = 4f;
        private const float L3ExitX = L3MinX + 13.5f;                     // exit door in the south wall
        private const float L4MinX = 33f, L4MaxX = 44f;                  // level 4 interior: 11 x 10 m
        private const float L4MaxZ = -L3HalfWidth - T, L4MinZ = L4MaxZ - 10f;
        private const float L4ExitX = 38.5f;                              // exit door in the south wall
        private const float HoleSize = 0.6f, HoleSill = 1f, HoleDepth = 1.5f; // button tunnel in the east wall
        private const float L5MaxZ = L4MinZ - T, L5MinZ = L5MaxZ - 12f;  // level 5 interior: 11 x 12 m (same x as level 4)
        private const float L5FloorY = LedgeHeight - 4.8f;                // exit door 4.8 m above the pit floor
        private const float L5ExitX = 38.5f;
        private const float CorridorLength = 8f, CorridorHalfWidth = 2f, CorridorHeight = 3f;
        private const string BarrierLayerName = "DoorBarrier";
        private static int barrierLayer;

        private static Material wallMat, floorMat, doorMat, lightPanelMat;
        private static Mesh meshContainer; // main asset that baked meshes are added to

        [MenuItem("ReBoxed/Build Levels")]
        public static void Build()
        {
            // Building replaces the open scene: let the user save it first.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PrototypeRoomBuilder.EnsureFolder(PrototypeRoomBuilder.MaterialsFolder);
            PrototypeRoomBuilder.EnsureFolder(GridFolder);
            PrototypeRoomBuilder.EnsureGrabbableLayer();
            PrototypeRoomBuilder.EnsureLayer(BarrierLayerName);
            barrierLayer = LayerMask.NameToLayer(BarrierLayerName);
            int grabbableLayer = LayerMask.NameToLayer(PrototypeRoomBuilder.GrabbableLayerName);

            wallMat = GridMaterial("M_Grid_Wall", new Color(0.97f, 0.97f, 0.97f), new Color(0.05f, 0.05f, 0.05f));  // white with black grid
            floorMat = GridMaterial("M_Grid_Floor", new Color(0.22f, 0.22f, 0.23f), new Color(0.95f, 0.95f, 0.95f)); // dark gray with white grid
            doorMat = PrototypeRoomBuilder.CreateMaterial("M_DoorOrange", new Color(1f, 0.5f, 0.1f));
            lightPanelMat = PrototypeRoomBuilder.CreateMaterial("M_LightPanel", Color.white);
            PrototypeRoomBuilder.MakeEmissive(lightPanelMat, new Color(3f, 3f, 2.85f));
            Material buttonBaseMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonBase", new Color(0.18f, 0.18f, 0.2f));
            Material buttonRedMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonRed", new Color(0.85f, 0.05f, 0.05f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BeginMeshAsset();

            GameUI gameUI = PrototypeRoomBuilder.BuildUI();
            Transform player = PrototypeRoomBuilder.BuildPlayer(gameUI,
                new Vector3(L1MinX + 1.5f, L1FloorY + 0.1f, 0f), Quaternion.LookRotation(Vector3.right)).transform;
            AddFootsteps(player.gameObject);

            BuildLevel1(player, grabbableLayer);
            BuildLevel2(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel3(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel4(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel5(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildPlaceholderCorridor(L5ExitX, L5MinZ - T);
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
            float y = L1FloorY;

            Box(root, "Floor", new Vector3(minX, y - T, -HalfWidth - T), new Vector3(maxX, y, HalfWidth + T), floorMat);
            Box(root, "Ceiling", new Vector3(minX, CeilingY, -HalfWidth - T), new Vector3(maxX, CeilingY + T, HalfWidth + T), wallMat);
            Box(root, "WallNorth", new Vector3(minX, y, HalfWidth), new Vector3(maxX, CeilingY, HalfWidth + T), wallMat);
            Box(root, "WallSouth", new Vector3(minX, y, -HalfWidth - T), new Vector3(maxX, CeilingY, -HalfWidth), wallMat);
            Box(root, "WallWest", new Vector3(minX, y, -HalfWidth), new Vector3(L1MinX, CeilingY, HalfWidth), wallMat);

            // East wall (shared with Level 2) with the exit door high above the pit floor.
            WallWithDoor(root, "WallEast", true, L1MaxX, L1MaxX + T, -HalfWidth, HalfWidth, y, CeilingY,
                         0f, LedgeHeight, LevelDoor.OpenMode.Proximity, player, null);

            // Orange arrow on the wall below the door, pointing up at it.
            WallArrowUp(root, "DoorArrow", new Vector3(L1MaxX, 0f, 0f), Vector3.left, LedgeHeight - 3.6f, LedgeHeight - 0.5f, 1.4f, 0.5f);

            // Starting boxes (0.5 / 1.0 / 1.5 m): one must be resized to ~1.2 m as a step.
            // Positions / yaw taken from the hand-tuned layout in Levels.unity.
            GrabbableBox(NonCubeBox, "Box_Long", root, new Vector3(4.10f, y, -1.79f), -47.716f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_Medium", root, new Vector3(5.28f, y, -4.46f), 13.995f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_Large", root, new Vector3(3.00f, y, 3.00f), 28.227f, 1.5f, grabbableLayer);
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

            WallWithDoor(root, "WallEast", true, L2MaxX, L2MaxX + T, -HalfWidth, HalfWidth, y, CeilingY,
                         0f, y, LevelDoor.OpenMode.Button, player, new[] { button });

            GrabbableBox(CubeBox, "Box", root, new Vector3(21.73f, y, -4.33f), -25.988f, 1.0f, grabbableLayer);
        }

        /// <summary>
        /// Level 3: two red buttons must be held down AT THE SAME TIME to open
        /// the exit door in the south wall. A flat long box (plank) is provided.
        /// Entered through Level 2's exit door (west wall).
        /// </summary>
        private static void BuildLevel3(Transform player, int grabbableLayer, Material buttonBaseMat, Material buttonRedMat)
        {
            Transform root = Group(null, "Level3");
            float y = LedgeHeight, hw = L3HalfWidth;
            float maxX = L3MaxX + T;

            Box(root, "Floor", new Vector3(L3MinX, y - T, -hw - T), new Vector3(maxX, y, hw + T), floorMat);
            Box(root, "Ceiling", new Vector3(L3MinX, CeilingY, -hw - T), new Vector3(maxX, CeilingY + T, hw + T), wallMat);
            Box(root, "WallNorth", new Vector3(L3MinX, y, hw), new Vector3(maxX, CeilingY, hw + T), wallMat);
            Box(root, "WallEast", new Vector3(L3MaxX, y, -hw), new Vector3(maxX, CeilingY, hw), wallMat);
            // West wall is Level 2's east wall.

            // Button positions from the hand-tuned layout in Levels.unity.
            PressureButton a = BuildButton(root, new Vector3(L3MinX + 3.1f, y, 0f), buttonBaseMat, buttonRedMat);
            PressureButton b = BuildButton(root, new Vector3(L3MinX + 11.65f, y, 0f), buttonBaseMat, buttonRedMat);
            a.name = "RedButton_A";
            b.name = "RedButton_B";

            WallWithDoor(root, "WallSouth", false, -hw - T, -hw, L3MinX, maxX, y, CeilingY,
                         L3ExitX, y, LevelDoor.OpenMode.Button, player, new[] { a, b });

            // Long flat box (door thickness) lying near the north wall.
            GrabbablePlank(NonCubeBox, "Box_Plank", root, new Vector3(L3MinX + 7.1f, y, 2.3f),
                           new Vector3(3.5f, 0.12f, 1.2f), grabbableLayer);
        }

        /// <summary>
        /// Level 4: a small square hole in the east (left) wall leads into a
        /// tunnel with a small button at the back. A 2 m box must be shrunk to
        /// fit through the hole and dropped on the button to open the exit.
        /// Entered through Level 3's exit door (north wall).
        /// </summary>
        private static void BuildLevel4(Transform player, int grabbableLayer, Material buttonBaseMat, Material buttonRedMat)
        {
            Transform root = Group(null, "Level4");
            float y = LedgeHeight, minX = L4MinX - T, maxX = L4MaxX + T;

            Box(root, "Floor", new Vector3(minX, y - T, L4MinZ), new Vector3(maxX, y, L4MaxZ), floorMat);
            Box(root, "Ceiling", new Vector3(minX, CeilingY, L4MinZ), new Vector3(maxX, CeilingY + T, L4MaxZ), wallMat);
            Box(root, "WallWest", new Vector3(minX, y, L4MinZ), new Vector3(L4MinX, CeilingY, L4MaxZ), wallMat);
            // North wall is Level 3's south wall.

            // East wall with a square hole leading into the button tunnel.
            float hz = (L4MinZ + L4MaxZ) / 2f, h = HoleSize / 2f;
            float hole0 = y + HoleSill, hole1 = hole0 + HoleSize;
            Transform east = Group(root, "WallEast");
            Box(east, "South", new Vector3(L4MaxX, y, L4MinZ), new Vector3(maxX, CeilingY, hz - h), wallMat);
            Box(east, "North", new Vector3(L4MaxX, y, hz + h), new Vector3(maxX, CeilingY, L4MaxZ), wallMat);
            Box(east, "BelowHole", new Vector3(L4MaxX, y, hz - h), new Vector3(maxX, hole0, hz + h), wallMat);
            Box(east, "AboveHole", new Vector3(L4MaxX, hole1, hz - h), new Vector3(maxX, CeilingY, hz + h), wallMat);

            // Tunnel behind the hole (too small for the player).
            Transform tunnel = Group(root, "ButtonTunnel");
            float tunnelEnd = L4MaxX + HoleDepth;
            Box(tunnel, "Floor", new Vector3(maxX, hole0 - T, hz - h - T), new Vector3(tunnelEnd + T, hole0, hz + h + T), floorMat);
            Box(tunnel, "Ceiling", new Vector3(maxX, hole1, hz - h - T), new Vector3(tunnelEnd + T, hole1 + T, hz + h + T), wallMat);
            Box(tunnel, "SideSouth", new Vector3(maxX, hole0, hz - h - T), new Vector3(tunnelEnd, hole1, hz - h), wallMat);
            Box(tunnel, "SideNorth", new Vector3(maxX, hole0, hz + h), new Vector3(tunnelEnd, hole1, hz + h + T), wallMat);
            Box(tunnel, "Back", new Vector3(tunnelEnd, hole0, hz - h), new Vector3(tunnelEnd + T, hole1, hz + h), wallMat);

            const float smallButton = 0.35f; // 0.56 m base: fits the 0.6 m tunnel
            PressureButton button = BuildButton(tunnel, new Vector3(tunnelEnd - 0.4f, hole0, hz), buttonBaseMat, buttonRedMat, smallButton);

            // South wall: exit door down into the Level 5 pit (the wall reaches the pit floor).
            WallWithDoor(root, "WallSouth", false, L5MaxZ, L4MinZ, minX, maxX, L5FloorY, CeilingY,
                         L4ExitX, y, LevelDoor.OpenMode.Button, player, new[] { button });

            GrabbableBox(CubeBox, "Box_Big", root, new Vector3(L4MinX + 3f, y, hz - 1f), 20f, 2.0f, grabbableLayer);
        }

        /// <summary>
        /// Level 5: a pit entered by dropping down from Level 4. The exit door is
        /// 4.8 m up the south wall and opens only while both buttons are pressed:
        /// two boxes hold the buttons, the third is grown into a step.
        /// </summary>
        private static void BuildLevel5(Transform player, int grabbableLayer, Material buttonBaseMat, Material buttonRedMat)
        {
            Transform root = Group(null, "Level5");
            float y = L5FloorY, minX = L4MinX - T, maxX = L4MaxX + T;

            Box(root, "Floor", new Vector3(minX, y - T, L5MinZ - T), new Vector3(maxX, y, L5MaxZ), floorMat);
            Box(root, "Ceiling", new Vector3(minX, CeilingY, L5MinZ - T), new Vector3(maxX, CeilingY + T, L5MaxZ), wallMat);
            Box(root, "WallWest", new Vector3(minX, y, L5MinZ), new Vector3(L4MinX, CeilingY, L5MaxZ), wallMat);
            Box(root, "WallEast", new Vector3(L4MaxX, y, L5MinZ), new Vector3(maxX, CeilingY, L5MaxZ), wallMat);
            // North wall is Level 4's south wall.

            PressureButton a = BuildButton(root, new Vector3(L4MinX + 2.5f, y, L5MaxZ - 4f), buttonBaseMat, buttonRedMat);
            PressureButton b = BuildButton(root, new Vector3(L4MaxX - 2.5f, y, L5MaxZ - 4f), buttonBaseMat, buttonRedMat);
            a.name = "RedButton_A";
            b.name = "RedButton_B";

            WallWithDoor(root, "WallSouth", false, L5MinZ - T, L5MinZ, minX, maxX, y, CeilingY,
                         L5ExitX, LedgeHeight, LevelDoor.OpenMode.Button, player, new[] { a, b });
            WallArrowUp(root, "DoorArrow", new Vector3(L5ExitX, 0f, L5MinZ), Vector3.forward,
                        LedgeHeight - 3.1f, LedgeHeight - 0.5f, 1.4f, 0.5f);

            GrabbableBox(CubeBox, "Box_A", root, new Vector3(L4MinX + 2.5f, y, L5MinZ + 3f), 15f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_B", root, new Vector3(L4MaxX - 2.5f, y, L5MinZ + 3f), -30f, 1.0f, grabbableLayer);
            GrabbableBox(CubeBox, "Box_C", root, new Vector3(L5ExitX + 1f, y, L5MaxZ - 7f), 40f, 1.0f, grabbableLayer);
        }

        /// <summary>Placeholder: empty corridor running south from a door at (x, startZ).</summary>
        private static void BuildPlaceholderCorridor(float x, float startZ)
        {
            Transform root = Group(null, "Corridor (placeholder)");
            float y = LedgeHeight, top = y + CorridorHeight;
            float hw = CorridorHalfWidth;
            float minX = x - hw, maxX = x + hw;
            float endZ = startZ - CorridorLength;

            Box(root, "Floor", new Vector3(minX - T, y - T, endZ - T), new Vector3(maxX + T, y, startZ), floorMat);
            Box(root, "Ceiling", new Vector3(minX - T, top, endZ - T), new Vector3(maxX + T, top + T, startZ), wallMat);
            Box(root, "WallWest", new Vector3(minX - T, y, endZ - T), new Vector3(minX, top, startZ), wallMat);
            Box(root, "WallEast", new Vector3(maxX, y, endZ - T), new Vector3(maxX + T, top, startZ), wallMat);
            Box(root, "WallEnd", new Vector3(minX, y, endZ - T), new Vector3(maxX, top, endZ), wallMat);
        }

        // ================================================================ pieces

        /// <summary>
        /// A wall with a door opening. alongZ = true: the wall runs along Z with
        /// thickness t0..t1 in X; false: it runs along X with thickness t0..t1 in Z.
        /// It spans a0..a1 along its length and y0..y1 in height; the opening is
        /// centred at doorCentre (along the wall) with its sill at doorBottom.
        /// </summary>
        private static LevelDoor WallWithDoor(Transform parent, string name, bool alongZ, float t0, float t1,
                                              float a0, float a1, float y0, float y1, float doorCentre, float doorBottom,
                                              LevelDoor.OpenMode mode, Transform player, PressureButton[] buttons)
        {
            Transform group = Group(parent, name);
            float hd = DoorWidth / 2f, doorTop = doorBottom + DoorHeight;
            float d0 = doorCentre - hd, d1 = doorCentre + hd;
            System.Func<float, float, float, Vector3> P = (along, thick, h) =>
                alongZ ? new Vector3(thick, h, along) : new Vector3(along, h, thick);

            Box(group, "Left", P(a0, t0, y0), P(d0, t1, y1), wallMat);
            Box(group, "Right", P(d1, t0, y0), P(a1, t1, y1), wallMat);
            if (doorBottom - y0 > 0.01f)
                Box(group, "BelowDoor", P(d0, t0, y0), P(d1, t1, doorBottom), wallMat);
            Box(group, "AboveDoor", P(d0, t0, doorTop), P(d1, t1, y1), wallMat);

            // Door: pivot at the bottom-centre of the opening, two orange panels.
            // Local Z of the door runs along the wall, local X is its thickness.
            var doorGo = new GameObject(name + "_Door");
            doorGo.transform.SetParent(group, false);
            doorGo.transform.SetPositionAndRotation(P(doorCentre, (t0 + t1) / 2f, doorBottom),
                                                    alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));

            // Invisible barrier in the doorway: stops boxes, lets the player through.
            var barrier = new GameObject("Barrier");
            barrier.transform.SetParent(doorGo.transform, false);
            if (barrierLayer >= 0) barrier.layer = barrierLayer;
            var barrierCol = barrier.AddComponent<BoxCollider>();
            barrierCol.center = new Vector3(0f, DoorHeight / 2f, 0f);
            barrierCol.size = new Vector3(0.1f, DoorHeight, DoorWidth);
            barrier.AddComponent<DoorBarrier>();

            const float panelThickness = 0.12f;
            Transform left = Panel(doorGo.transform, "Panel_L", new Vector3(0f, DoorHeight / 2f, -hd / 2f),
                                   new Vector3(panelThickness, DoorHeight, hd));
            Transform right = Panel(doorGo.transform, "Panel_R", new Vector3(0f, DoorHeight / 2f, hd / 2f),
                                    new Vector3(panelThickness, DoorHeight, hd));

            var door = doorGo.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("mode").enumValueIndex = (int)mode;
            so.FindProperty("player").objectReferenceValue = player;
            SerializedProperty list = so.FindProperty("buttons");
            list.arraySize = buttons != null ? buttons.Length : 0;
            for (int i = 0; i < list.arraySize; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            so.FindProperty("leftPanel").objectReferenceValue = left;
            so.FindProperty("rightPanel").objectReferenceValue = right;
            so.FindProperty("slideDistance").floatValue = hd + 0.15f; // slide fully into the wall so open panels are hidden
            so.FindProperty("doorHeight").floatValue = DoorHeight;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddSpatialAudio(doorGo, DoorAudioFolder + "DoorSlideOpen.wav", 0.32f, 18f);
            return door;
        }

        /// <summary>
        /// Flat orange arrow pointing up, laid on a wall face. facePoint is any
        /// point on the face (its height is ignored) at the arrow's centre line,
        /// normal points from the face into the room. Spans bottomY..tipY.
        /// Decoration only: no collider.
        /// </summary>
        private static void WallArrowUp(Transform parent, string name, Vector3 facePoint, Vector3 normal,
                                        float bottomY, float tipY, float headWidth, float shaftWidth)
        {
            const float inset = 0.01f; // just in front of the wall to avoid z-fighting
            Vector3 along = Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 o = new Vector3(facePoint.x, 0f, facePoint.z) + normal * inset;
            float headBaseY = tipY - headWidth * 0.75f;
            float hs = shaftWidth / 2f, hh = headWidth / 2f;
            System.Func<float, float, Vector3> P = (a, h) => o + along * a + Vector3.up * h;

            var verts = new[]
            {
                P(-hs, bottomY), P(hs, bottomY), P(hs, headBaseY), P(-hs, headBaseY), // shaft
                P(-hh, headBaseY), P(hh, headBaseY), P(0f, tipY),                     // head
            };
            var tris = new List<int> { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
            // Make every triangle face into the room.
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
                if (Vector3.Dot(n, normal) < 0f) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
            }

            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = normal;
            var mesh = new Mesh { name = parent.name + "_" + name, vertices = verts, normals = normals, triangles = tris.ToArray() };
            mesh.RecalculateBounds();
            AddMeshToAsset(mesh);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = doorMat;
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

        private static PressureButton BuildButton(Transform parent, Vector3 position, Material baseMat, Material redMat,
                                                  float scale = 1f)
        {
            var buttonGo = new GameObject("RedButton");
            buttonGo.transform.SetParent(parent, false);
            buttonGo.transform.position = position;
            buttonGo.transform.localScale = Vector3.one * scale;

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
            if (!Mathf.Approximately(scale, 1f))
            {
                // The detection zone is measured in world units: shrink it with the button.
                var so = new SerializedObject(button);
                so.FindProperty("zoneSize").vector3Value = so.FindProperty("zoneSize").vector3Value * scale;
                so.FindProperty("topHeight").floatValue *= scale;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AddSpatialAudio(buttonGo, DoorAudioFolder + "PressurePlateRelay.wav", 0.25f, 8f);
            return button;
        }

        private static void AddSpatialAudio(GameObject emitter, string clipPath, float volume, float range)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null)
            {
                Debug.LogWarning("[LevelBuilder] Audio clip is missing: " + clipPath);
                return;
            }

            var audio = emitter.AddComponent<AudioSource>();
            audio.clip = clip;
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.maxDistance = range;
            audio.volume = volume;
        }

        private static void AddFootsteps(GameObject player)
        {
            var clips = new[]
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepFolder + "footstep01.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepFolder + "footstep04.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepFolder + "footstep07.ogg")
            };

            if (System.Array.Exists(clips, clip => clip == null))
            {
                Debug.LogWarning("[LevelBuilder] Footstep clips are missing.");
                return;
            }

            var footsteps = player.AddComponent<PlayerFootsteps>();
            var audio = player.GetComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var settings = new SerializedObject(footsteps);
            var clipList = settings.FindProperty("clips");
            clipList.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++)
                clipList.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            var landingClip = AssetDatabase.LoadAssetAtPath<AudioClip>(LandingClipPath);
            if (landingClip == null)
                Debug.LogWarning("[LevelBuilder] Landing clip is missing.");
            settings.FindProperty("landingClip").objectReferenceValue = landingClip;
            settings.ApplyModifiedPropertiesWithoutUndo();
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

        /// <summary>
        /// Places a grabbable box squashed to an exact world size (x = length,
        /// y = thickness, z = width), lying flat with its bottom on floorPoint.
        /// The model is turned so its longest side runs along world X and its
        /// thinnest side points up, whatever the mesh's own axes are.
        /// </summary>
        private static void GrabbablePlank(string prefabName, string name, Transform parent, Vector3 floorPoint,
                                           Vector3 worldSize, int layer)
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
            go.transform.localScale = Vector3.one;
            Bounds b = RendererBounds(go);

            // Rank the mesh's local axes by size: longest -> X, middle -> Z, thinnest -> Y.
            Vector3 size = b.size;
            int[] order = { 0, 1, 2 };
            System.Array.Sort(order, (i, j) => size[j].CompareTo(size[i]));
            int longAxis = order[0], midAxis = order[1], thinAxis = order[2];

            Vector3 scale = Vector3.one;
            scale[longAxis] = worldSize.x / Mathf.Max(0.001f, size[longAxis]);
            scale[midAxis] = worldSize.z / Mathf.Max(0.001f, size[midAxis]);
            scale[thinAxis] = worldSize.y / Mathf.Max(0.001f, size[thinAxis]);

            Vector3 longDir = Vector3.zero, thinDir = Vector3.zero;
            longDir[longAxis] = 1f;
            thinDir[thinAxis] = 1f;
            // Rotation taking (long, thin) to (world X, world Y).
            Quaternion rot = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(longDir, thinDir), thinDir));

            go.transform.localScale = scale;
            Vector3 centreOffset = rot * Vector3.Scale(b.center, scale);
            go.transform.SetPositionAndRotation(
                floorPoint + Vector3.up * (worldSize.y / 2f + 0.01f) - centreOffset, rot);
            go.transform.SetParent(parent, true);

            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
            if (go.GetComponent<Rigidbody>() == null) go.AddComponent<Rigidbody>();
            if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
            if (go.GetComponent<ObjectGrabbable>() == null) go.AddComponent<ObjectGrabbable>();
            if (go.GetComponent<PerspectiveScaler>() == null) go.AddComponent<PerspectiveScaler>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        }

        private static void BuildLighting()
        {
            Transform lights = Group(null, "Lights");
            Vector2 big = new Vector2(2f, 1f), small = new Vector2(1.5f, 0.75f);
            CeilingLight(lights, "L1_Light_A", new Vector3(L1MinX + 4f, CeilingY, 0f), big, 22f); // taller pit room
            CeilingLight(lights, "L1_Light_B", new Vector3(L1MaxX - 3f, CeilingY, 0f), big, 22f);
            CeilingLight(lights, "L2_Light", new Vector3((L2MinX + L2MaxX) / 2f, CeilingY, 0f), big, 16f);
            CeilingLight(lights, "L3_Light_A", new Vector3(L3MinX + 5f, CeilingY, 0f), big, 14f);
            CeilingLight(lights, "L3_Light_B", new Vector3(L3MinX + 13f, CeilingY, 0f), big, 14f, castShadows: false);
            CeilingLight(lights, "L4_Light", new Vector3((L4MinX + L4MaxX) / 2f, CeilingY, (L4MinZ + L4MaxZ) / 2f), big, 14f, castShadows: false);
            CeilingLight(lights, "L5_Light", new Vector3((L4MinX + L4MaxX) / 2f, CeilingY, (L5MinZ + L5MaxZ) / 2f), big, 20f, castShadows: false);
            CeilingLight(lights, "Corridor_Light", new Vector3(L5ExitX, LedgeHeight + CorridorHeight, L5MinZ - T - CorridorLength / 2f), small, 8f,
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
