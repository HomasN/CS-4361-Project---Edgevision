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
    ///   walls blue (#0074D4) with white lines, ceilings white with black lines, floors dark gray with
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
    /// LEVEL 6  (grand finale, 11 x 35 m, south of Level 5, ceiling y 14)
    ///   1. An 8 m chasm splits the room: stretch the wide plank across it as a bridge.
    ///   2. Tilt the plank (right click + mouse up/down) into a ramp up the 3.3 m
    ///      ledge. A low roof 4 m over the ledge limits how big boxes can be made there.
    ///   3. A second 8 m chasm: lay the plank across it so its ends rest on BOTH red
    ///      buttons (one each side). That opens the exit door 3 m up the far wall.
    ///   4. Put the last box on the bridge / shelf, grow it into a step, climb out.
    ///   The chasms are deep white shafts fading into black fog. Falling in (black
    ///   wipe) restarts the level; a box that falls comes back on the platform
    ///   you last stood on.
    ///
    /// WIN ROOM: walking in shows "YOU WIN!" with a Restart button. Fireworks, sparkles and a cake.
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
        // Level 6 (same x as levels 4/5), listed north to south.
        private const float L6MaxZ = L5MinZ - T;                         // entrance (Level 5's exit)
        private const float L6GapLength = 8f;                              // both chasms
        private const float L6Gap1N = L6MaxZ - 6f, L6Gap1S = L6Gap1N - L6GapLength;
        private const float L6LedgeN = L6Gap1S - 4.5f;                     // floor between chasm 1 and the ledge
        private const float L6Gap2N = L6LedgeN - 6f, L6Gap2S = L6Gap2N - L6GapLength; // ledge top, then chasm 2
        private const float L6MinZ = L6Gap2S - 2.5f;                       // shelf with the second button
        private const float L6LedgeTop = LedgeHeight + 3.3f;               // ledge and shelf: too high to jump onto
        private const float L6LedgeRoofY = L6LedgeTop + 4f;                // low roof over the ledge only
        private const float L6ExitY = L6LedgeTop + 3f;                     // exit door sill, 3 m above the shelf
        private const float L6ChasmBottom = LedgeHeight - 60f;             // deep: the bottom is lost in black fog
        private const float L6CeilingY = 14f;
        private const float L6ExitX = 38.5f;
        private const bool StartAtLevel6 = false;                          // testing: spawn at Level 6's entrance
        private const float WinRoomDepth = 10f;
        private const string BarrierLayerName = "DoorBarrier";
        private static int barrierLayer;

        private static Material wallMat, ceilingMat, floorMat, doorMat, lightPanelMat, voidMat;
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

            wallMat = GridMaterial("M_Grid_Wall", new Color(0f, 116f / 255f, 212f / 255f), Color.white);            // #0074D4 blue with white grid
            ceilingMat = GridMaterial("M_Grid_Ceiling", new Color(0.97f, 0.97f, 0.97f), new Color(0.05f, 0.05f, 0.05f)); // white with black grid
            floorMat = GridMaterial("M_Grid_Floor", new Color(0.22f, 0.22f, 0.23f), new Color(0.95f, 0.95f, 0.95f)); // dark gray with white grid
            doorMat = PrototypeRoomBuilder.CreateMaterial("M_DoorOrange", new Color(1f, 0.5f, 0.1f));
            voidMat = VoidMaterial();
            lightPanelMat = PrototypeRoomBuilder.CreateMaterial("M_LightPanel", Color.white);
            PrototypeRoomBuilder.MakeEmissive(lightPanelMat, new Color(3f, 3f, 2.85f));
            Material buttonBaseMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonBase", new Color(0.18f, 0.18f, 0.2f));
            Material buttonRedMat = PrototypeRoomBuilder.CreateMaterial("M_ButtonRed", new Color(0.85f, 0.05f, 0.05f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BeginMeshAsset();

            GameUI gameUI = PrototypeRoomBuilder.BuildUI();
            Transform player = StartAtLevel6
                ? PrototypeRoomBuilder.BuildPlayer(gameUI, new Vector3(L6ExitX, LedgeHeight + 0.1f, L6MaxZ - 1.5f),
                                                   Quaternion.LookRotation(Vector3.back)).transform
                : PrototypeRoomBuilder.BuildPlayer(gameUI, new Vector3(L1MinX + 1.5f, L1FloorY + 0.1f, 0f),
                                                   Quaternion.LookRotation(Vector3.right)).transform;
            AddFootsteps(player.gameObject);

            BuildLevel1(player, grabbableLayer);
            BuildLevel2(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel3(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel4(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel5(player, grabbableLayer, buttonBaseMat, buttonRedMat);
            BuildLevel6(player, grabbableLayer, buttonBaseMat, buttonRedMat, gameUI);
            BuildWinRoom(gameUI);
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
            Box(root, "Ceiling", new Vector3(minX, CeilingY, -HalfWidth - T), new Vector3(maxX, CeilingY + T, HalfWidth + T), ceilingMat);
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
            Box(root, "Ceiling", new Vector3(L2MinX, CeilingY, -HalfWidth - T), new Vector3(maxX, CeilingY + T, HalfWidth + T), ceilingMat);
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
            Box(root, "Ceiling", new Vector3(L3MinX, CeilingY, -hw - T), new Vector3(maxX, CeilingY + T, hw + T), ceilingMat);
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
            Box(root, "Ceiling", new Vector3(minX, CeilingY, L4MinZ), new Vector3(maxX, CeilingY + T, L4MaxZ), ceilingMat);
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
            Box(tunnel, "Ceiling", new Vector3(maxX, hole1, hz - h - T), new Vector3(tunnelEnd + T, hole1 + T, hz + h + T), ceilingMat);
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
            Box(root, "Ceiling", new Vector3(minX, CeilingY, L5MinZ - T), new Vector3(maxX, CeilingY + T, L5MaxZ), ceilingMat);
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

        /// <summary>
        /// Level 6, the grand finale: bridge a chasm with the plank, tilt it into a
        /// ramp up the ledge, lay it across a second chasm onto two buttons, then
        /// grow the last box into a step up to the exit. Falling restarts the level.
        /// </summary>
        private static void BuildLevel6(Transform player, int grabbableLayer, Material buttonBaseMat, Material buttonRedMat,
                                        GameUI gameUI)
        {
            Transform root = Group(null, "Level6");
            float y = LedgeHeight, top = L6LedgeTop, bottom = L6ChasmBottom;
            float minX = L4MinX - T, maxX = L4MaxX + T, x0 = L4MinX, x1 = L4MaxX;

            // Shell. The north wall up to y 7 is Level 5's south wall.
            Box(root, "NorthWallTop", new Vector3(minX, CeilingY, L6MaxZ), new Vector3(maxX, L6CeilingY, L6MaxZ + T), wallMat);
            Box(root, "Ceiling", new Vector3(minX, L6CeilingY, L6MinZ - T), new Vector3(maxX, L6CeilingY + T, L6MaxZ + T), ceilingMat);
            Box(root, "WallWest", new Vector3(minX, bottom, L6MinZ), new Vector3(x0, L6CeilingY, L6MaxZ), wallMat);
            Box(root, "WallEast", new Vector3(x1, bottom, L6MinZ), new Vector3(maxX, L6CeilingY, L6MaxZ), wallMat);

            // Floors either side of chasm 1, the ledge and the shelf (all the same floor grid).
            // Walkable tops, in path order (the first is the entrance platform).
            var platforms = new Object[]
            {
                Box(root, "FloorStart", new Vector3(x0, y - T, L6Gap1N), new Vector3(x1, y, L6MaxZ), floorMat).GetComponent<Collider>(),
                Box(root, "FloorMiddle", new Vector3(x0, y - T, L6LedgeN), new Vector3(x1, y, L6Gap1S), floorMat).GetComponent<Collider>(),
                Box(root, "Ledge", new Vector3(x0, y, L6Gap2N), new Vector3(x1, top, L6LedgeN), floorMat).GetComponent<Collider>(),
                Box(root, "Shelf", new Vector3(x0, y, L6MinZ), new Vector3(x1, top, L6Gap2S), floorMat).GetComponent<Collider>(),
            };

            // Low roof over the ledge: limits how far (so how big) a box can be pushed there.
            Box(root, "LedgeRoof", new Vector3(x0, L6LedgeRoofY, L6Gap2N), new Vector3(x1, L6CeilingY, L6LedgeN), ceilingMat);

            // Chasms: walls down to a far-off bottom (boxes that fall in respawn).
            Transform chasms = Group(root, "Chasms");
            Box(chasms, "Chasm1_North", new Vector3(x0, bottom, L6Gap1N), new Vector3(x1, y - T, L6Gap1N + T), wallMat);
            Box(chasms, "Chasm1_South", new Vector3(x0, bottom, L6Gap1S - T), new Vector3(x1, y - T, L6Gap1S), wallMat);
            Box(chasms, "Chasm1_Bottom", new Vector3(x0, bottom - T, L6Gap1S), new Vector3(x1, bottom, L6Gap1N), voidMat);
            PitFog(chasms, "Chasm1_Fog", x0, x1, L6Gap1S, L6Gap1N, y - 2f, bottom);
            Box(chasms, "Chasm2_North", new Vector3(x0, bottom, L6Gap2N), new Vector3(x1, y, L6Gap2N + T), wallMat);
            Box(chasms, "Chasm2_South", new Vector3(x0, bottom, L6Gap2S - T), new Vector3(x1, y, L6Gap2S), wallMat);
            Box(chasms, "Chasm2_Bottom", new Vector3(x0, bottom - T, L6Gap2S), new Vector3(x1, bottom, L6Gap2N), voidMat);
            PitFog(chasms, "Chasm2_Fog", x0, x1, L6Gap2S, L6Gap2N, y - 2f, bottom);

            // One button each side of chasm 2: only a plank spanning the gap presses both.
            PressureButton a = BuildButton(root, new Vector3(L6ExitX, top, L6Gap2N + 0.8f), buttonBaseMat, buttonRedMat);
            PressureButton b = BuildButton(root, new Vector3(L6ExitX, top, L6Gap2S - 0.8f), buttonBaseMat, buttonRedMat);
            a.name = "RedButton_Ledge";
            b.name = "RedButton_Shelf";

            WallWithDoor(root, "WallSouth", false, L6MinZ - T, L6MinZ, minX, maxX, y, L6CeilingY,
                         L6ExitX, L6ExitY, LevelDoor.OpenMode.Button, player, new[] { a, b });

            ObjectGrabbable plank = GrabbablePlank(NonCubeBox, "Box_Plank", root, new Vector3(L6ExitX - 2f, y, L6MaxZ - 3f),
                                                   new Vector3(3f, 0.15f, 1.2f), grabbableLayer);
            ObjectGrabbable step = GrabbableBox(CubeBox, "Box_Step", root, new Vector3(x0 + 1.43f, top, L6LedgeN - 5.01f), // hand-placed in Levels.unity
                                                25f, 1.0f, grabbableLayer);

            // The pit: falling restarts the level (black wipe); a fallen box comes back to you.
            var respawn = new GameObject("PlayerRespawn").transform;
            respawn.SetParent(root, false);
            respawn.SetPositionAndRotation(new Vector3(L6ExitX, y + 0.1f, L6MaxZ - 1.5f), Quaternion.Euler(0f, 180f, 0f));
            var boxes = new Object[] { plank, step };
            AddPitZone(root, "Pit_Chasm1", new Vector3(x0, bottom, L6Gap1S), new Vector3(x1, y - 4f, L6Gap1N), respawn, gameUI, boxes, platforms);
            AddPitZone(root, "Pit_Chasm2", new Vector3(x0, bottom, L6Gap2S), new Vector3(x1, y - 4f, L6Gap2N), respawn, gameUI, boxes, platforms);
        }

        private static void AddPitZone(Transform parent, string name, Vector3 min, Vector3 max, Transform entrance,
                                       GameUI gameUI, Object[] boxes, Object[] platforms)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) / 2f;
            var col = go.AddComponent<BoxCollider>();
            col.size = max - min;
            col.isTrigger = true;
            var pit = go.AddComponent<PitZone>();
            var so = new SerializedObject(pit);
            so.FindProperty("entrance").objectReferenceValue = entrance;
            so.FindProperty("ui").objectReferenceValue = gameUI;
            so.FindProperty("boxRespawnY").floatValue = LedgeHeight - 50f; // ~3 s of falling into the fog (bottom is 60 m down)
            SetArray(so.FindProperty("boxes"), boxes);
            SetArray(so.FindProperty("platforms"), platforms);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty list, Object[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>
        /// Black fog filling a shaft: stacked see-through black layers (no colliders),
        /// so the white walls fade into darkness and the bottom is never seen.
        /// </summary>
        private static void PitFog(Transform parent, string name, float x0, float x1, float z0, float z1,
                                   float topY, float bottomY)
        {
            Material fog = FogMaterial();
            Transform group = Group(parent, name);
            const float spacing = 2.5f;
            int i = 0;
            for (float fy = topY; fy > bottomY + 0.5f; fy -= spacing, i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "FogLayer_" + i;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(group, false);
                q.transform.SetPositionAndRotation(new Vector3((x0 + x1) / 2f, fy, (z0 + z1) / 2f), Quaternion.Euler(90f, 0f, 0f)); // faces up
                q.transform.localScale = new Vector3(x1 - x0, z1 - z0, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = fog;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        /// <summary>
        /// Congratulation room behind Level 6's exit: entering it shows "YOU WIN!"
        /// and the Restart button. Fireworks, sparkles and a cake.
        /// </summary>
        private static void BuildWinRoom(GameUI gameUI)
        {
            Transform root = Group(null, "WinRoom");
            float y = L6ExitY, top = L6CeilingY;
            float minX = L4MinX - T, maxX = L4MaxX + T, x0 = L4MinX, x1 = L4MaxX;
            float z1 = L6MinZ - T, z0 = z1 - WinRoomDepth;  // north wall is Level 6's south wall
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;

            Box(root, "Floor", new Vector3(minX, y - T, z0 - T), new Vector3(maxX, y, z1), floorMat);
            Box(root, "Ceiling", new Vector3(minX, top, z0 - T), new Vector3(maxX, top + T, z1), ceilingMat);
            Box(root, "WallWest", new Vector3(minX, y, z0), new Vector3(x0, top, z1), wallMat);
            Box(root, "WallEast", new Vector3(x1, y, z0), new Vector3(maxX, top, z1), wallMat);
            Box(root, "WallSouth", new Vector3(minX, y, z0 - T), new Vector3(maxX, top, z0), wallMat);

            // Walking in wins the game.
            var goal = new GameObject("WinTrigger");
            goal.transform.SetParent(root, false);
            goal.transform.position = new Vector3(cx, y + 1.5f, (z0 + z1 - 1.5f) / 2f);
            var goalCol = goal.AddComponent<BoxCollider>();
            goalCol.size = new Vector3(x1 - x0, 3f, (z1 - 1.5f) - z0);
            goalCol.isTrigger = true;
            var goalTrigger = goal.AddComponent<GoalTrigger>();
            PrototypeRoomBuilder.SetObjectField(goalTrigger, "ui", gameUI);

            BuildCake(root, new Vector3(cx, y, cz - 1f));

            Material sparkMat = SparkleMaterial();
            Fireworks(root, "Fireworks_NW", new Vector3(x0 + 1.5f, y, z1 - 2f), sparkMat, 0f);
            Fireworks(root, "Fireworks_NE", new Vector3(x1 - 1.5f, y, z1 - 2f), sparkMat, 0.6f);
            Fireworks(root, "Fireworks_SW", new Vector3(x0 + 1.5f, y, z0 + 1.5f), sparkMat, 1.1f);
            Fireworks(root, "Fireworks_SE", new Vector3(x1 - 1.5f, y, z0 + 1.5f), sparkMat, 0.3f);
            Sparkles(root, new Vector3(cx, y + 1.6f, cz - 1f), sparkMat);
        }

        /// <summary>Two-tier cake on a round table, with lit candles (all primitives).</summary>
        private static void BuildCake(Transform parent, Vector3 floorPoint)
        {
            Material tableMat = PrototypeRoomBuilder.CreateMaterial("M_CakeTable", new Color(0.95f, 0.95f, 0.95f));
            Material spongeMat = PrototypeRoomBuilder.CreateMaterial("M_CakeSponge", new Color(0.82f, 0.55f, 0.3f));
            Material frostingMat = PrototypeRoomBuilder.CreateMaterial("M_CakeFrosting", new Color(1f, 0.78f, 0.86f));
            Material berryMat = PrototypeRoomBuilder.CreateMaterial("M_CakeBerry", new Color(0.85f, 0.05f, 0.1f));
            Material candleMat = PrototypeRoomBuilder.CreateMaterial("M_CakeCandle", new Color(0.3f, 0.6f, 1f));
            Material flameMat = PrototypeRoomBuilder.CreateMaterial("M_CakeFlame", new Color(1f, 0.75f, 0.2f));
            PrototypeRoomBuilder.MakeEmissive(flameMat, new Color(4f, 2.2f, 0.4f));

            Transform cake = Group(parent, "Cake");
            cake.position = floorPoint;
            float h = 0f;
            Cylinder(cake, "Table", 0f, 1.8f, 0.9f, tableMat, keepCollider: true); h = 0.9f;
            Cylinder(cake, "Tier1", h, 1.3f, 0.45f, spongeMat, keepCollider: true); h += 0.45f;
            Cylinder(cake, "Frosting1", h, 1.34f, 0.06f, frostingMat); h += 0.06f;
            Cylinder(cake, "Tier2", h, 0.9f, 0.4f, spongeMat, keepCollider: true); h += 0.4f;
            Cylinder(cake, "Frosting2", h, 0.94f, 0.06f, frostingMat); h += 0.06f;

            // Berries around the lower tier's top edge.
            for (int i = 0; i < 12; i++)
            {
                float ang = i * Mathf.PI * 2f / 12f;
                GameObject berry = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                berry.name = "Berry";
                Object.DestroyImmediate(berry.GetComponent<Collider>());
                berry.transform.SetParent(cake, false);
                berry.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.56f, 0.9f + 0.45f + 0.09f, Mathf.Sin(ang) * 0.56f);
                berry.transform.localScale = Vector3.one * 0.1f;
                berry.GetComponent<Renderer>().sharedMaterial = berryMat;
            }

            // Candles with glowing flames.
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI * 2f / 6f;
                Vector3 c = new Vector3(Mathf.Cos(ang) * 0.28f, 0f, Mathf.Sin(ang) * 0.28f);
                Transform candle = Cylinder(cake, "Candle", h, 0.05f, 0.25f, candleMat);
                candle.localPosition += c;
                GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = "Flame";
                Object.DestroyImmediate(flame.GetComponent<Collider>());
                flame.transform.SetParent(cake, false);
                flame.transform.localPosition = c + Vector3.up * (h + 0.29f);
                flame.transform.localScale = new Vector3(0.05f, 0.09f, 0.05f);
                var fr = flame.GetComponent<Renderer>();
                fr.sharedMaterial = flameMat;
                fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var glow = new GameObject("CandleGlow");
            glow.transform.SetParent(cake, false);
            glow.transform.localPosition = Vector3.up * (h + 0.5f);
            Light l = glow.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.35f);
            l.intensity = 1.5f;
            l.range = 4f;
        }

        /// <summary>Primitive cylinder of the given diameter/height whose base sits at local height baseY.</summary>
        private static Transform Cylinder(Transform parent, string name, float baseY, float diameter, float height,
                                          Material mat, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 1 wide, 2 tall
            go.name = name;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, baseY + height / 2f, 0f);
            go.transform.localScale = new Vector3(diameter, height / 2f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>Pure black unlit material: pit surfaces take no light, so the pit reads as a bottomless void.</summary>
        private static Material VoidMaterial()
        {
            string path = PrototypeRoomBuilder.MaterialsFolder + "/M_Void.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return PrototypeRoomBuilder.CreateMaterial("M_Void", Color.black);
            var mat = new Material(shader) { name = "M_Void" };
            mat.SetColor("_BaseColor", Color.black);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>See-through black (URP Unlit, alpha blended) for the pit fog layers.</summary>
        private static Material FogMaterial()
        {
            string path = PrototypeRoomBuilder.MaterialsFolder + "/M_PitFog.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader != null ? shader : Shader.Find("Unlit/Transparent")) { name = "M_PitFog" };
            mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.15f));
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 0f);   // alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Additive glowing particle material (URP Particles/Unlit with the default soft dot).</summary>
        private static Material SparkleMaterial()
        {
            string path = PrototypeRoomBuilder.MaterialsFolder + "/M_Sparkle.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                return AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");

            var mat = new Material(shader) { name = "M_Sparkle" };
            Texture2D dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (dot != null) mat.SetTexture("_BaseMap", dot);
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 2f);   // additive
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static ParticleSystem.MinMaxGradient RandomBrightColors()
        {
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.25f),
                new GradientColorKey(new Color(0.3f, 1f, 0.4f), 0.5f), new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.75f),
                new GradientColorKey(new Color(1f, 0.4f, 1f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }

        private static ParticleSystem.MinMaxGradient FadeOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Looping firework launcher: rockets shoot up and burst into coloured sparks.</summary>
        private static void Fireworks(Transform parent, string name, Vector3 floorPoint, Material mat, float delay)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floorPoint + Vector3.up * 0.1f, Quaternion.Euler(-90f, 0f, 0f)); // cone emits along +Z -> up

            var rocket = go.AddComponent<ParticleSystem>();
            rocket.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rocket.main;
            main.duration = 2f;
            main.loop = true;
            main.startDelay = delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7.5f, 9f);
            main.startSize = 0.18f;
            main.gravityModifier = 1f;
            main.startColor = RandomBrightColors();
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 20;
            var emission = rocket.emission;
            emission.rateOverTime = 0.9f;
            var shape = rocket.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.1f;
            var trails = rocket.trails;
            trails.enabled = true;
            trails.lifetime = 0.25f;
            trails.widthOverTrail = 0.5f;
            var rocketRenderer = go.GetComponent<ParticleSystemRenderer>();
            rocketRenderer.sharedMaterial = mat;
            rocketRenderer.trailMaterial = mat;

            // Burst of sparks when each rocket dies.
            var burstGo = new GameObject("Burst");
            burstGo.transform.SetParent(go.transform, false);
            var burst = burstGo.AddComponent<ParticleSystem>();
            burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var bMain = burst.main;
            bMain.duration = 1f;
            bMain.loop = false;
            bMain.playOnAwake = false;
            bMain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            bMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            bMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            bMain.gravityModifier = 0.35f;
            bMain.simulationSpace = ParticleSystemSimulationSpace.World;
            bMain.maxParticles = 400;
            var bEmission = burst.emission;
            bEmission.rateOverTime = 0f;
            bEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });
            var bShape = burst.shape;
            bShape.shapeType = ParticleSystemShapeType.Sphere;
            bShape.radius = 0.05f;
            var bColor = burst.colorOverLifetime;
            bColor.enabled = true;
            bColor.color = FadeOut();
            burstGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            var subs = rocket.subEmitters;
            subs.enabled = true;
            subs.AddSubEmitter(burst, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
        }

        /// <summary>Gentle golden twinkles floating around the cake.</summary>
        private static void Sparkles(Transform parent, Vector3 centre, Material mat)
        {
            var go = new GameObject("CakeSparkles");
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 0.8f));
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.rateOverTime = 30f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.1f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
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
        private static ObjectGrabbable GrabbableBox(string prefabName, string name, Transform parent, Vector3 floorPoint,
                                         float yaw, float targetSize, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabFolder + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogError("[LevelBuilder] Missing box prefab: " + BoxPrefabFolder + prefabName + ".prefab");
                return null;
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
            return go.GetComponent<ObjectGrabbable>();
        }

        /// <summary>
        /// Places a grabbable box squashed to an exact world size (x = length,
        /// y = thickness, z = width), lying flat with its bottom on floorPoint.
        /// The model is turned so its longest side runs along world X and its
        /// thinnest side points up, whatever the mesh's own axes are.
        /// </summary>
        private static ObjectGrabbable GrabbablePlank(string prefabName, string name, Transform parent, Vector3 floorPoint,
                                           Vector3 worldSize, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabFolder + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogError("[LevelBuilder] Missing box prefab: " + BoxPrefabFolder + prefabName + ".prefab");
                return null;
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
            return go.GetComponent<ObjectGrabbable>();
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
            // No shadows on the later lights: keeps the shadow atlas from overflowing.
            float l6x = (L4MinX + L4MaxX) / 2f;
            CeilingLight(lights, "L6_Light_A", new Vector3(l6x, L6CeilingY, (L6MaxZ + L6Gap1S) / 2f), big, 24f, castShadows: false);
            CeilingLight(lights, "L6_Light_B", new Vector3(l6x, L6CeilingY, (L6LedgeN + L6MinZ) / 2f), big, 24f, castShadows: false);
            CeilingLight(lights, "Win_Light", new Vector3(l6x, L6CeilingY, L6MinZ - T - WinRoomDepth / 2f), small, 16f, castShadows: false);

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
                                         bool castShadows = true, float intensity = 2.5f)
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
            AddPointLight(lightGo, range, castShadows, intensity);
        }

        private static void AddPointLight(GameObject go, float range, bool castShadows, float intensity = 2.5f)
        {
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.98f, 0.95f);
            l.intensity = intensity;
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
