using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;

namespace GridboxGeneratorLite
{
    public class GridboxGeneratorWindow : EditorWindow
    {
        private const string WindowTitle = "GridBox Architect Lite";
        private const float ControlPaneWidth = 400f;
        private const float LegacyPreviewMaxSize = 300f;

        private readonly Color headerTop = new Color(0.1f, 0.17f, 0.23f, 1f);
        private readonly Color headerBottom = new Color(0.04f, 0.07f, 0.1f, 1f);

        // Tabs
        private int currentTab = 0;
        private readonly string[] tabNames = { "Grid", "Colors", "Material" };

        // Resolution
        private int resolution = 512;
        private int[] resolutionOptions = { 64, 128, 256, 512, 1024 };
        private int resolutionIndex = 3;

        // Grid
        private GridPattern gridPattern = GridPattern.Standard;
        private int gridSize = 8;
        private float lineThickness = 2f;
        private float borderThickness = 4f;
        private bool antiAliasing = true;

        // Colors
        private Color backgroundColor = new Color(0.3f, 0.3f, 0.3f, 1f);
        private Color gridLineColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        private Color borderColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        private Color accentColor = new Color(0.2f, 0.6f, 1f, 1f);
        private Color centerLineColor = new Color(1f, 0.5f, 0.2f, 1f);

        // Labels
        private bool showLabels = true;
        private string labelText = "1m";
        private LabelPosition labelPosition = LabelPosition.TopCenter;
        private int fontSize = 32;

        // Guides
        private bool showCenterCross = true;
        private float centerCrossSize = 0.15f;
        private bool showUVGuides = true;

        // Material
        private float smoothness = 0.2f;
        private float metallic = 0f;

        // Preview
        private Texture2D previewTexture;
        private Vector2 scrollPosition;
        private bool autoPreview = true;
        private float previewZoom = 1f;
        private bool tilePreview = false;
        private bool useLegacyPreview = false;
        private bool previewDirty = true;

        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle sectionTitleStyle;
        private GUIStyle previewLabelStyle;
        private GUIStyle previewEmptyStyle;

        [MenuItem("Tools/Gridbox Generator Lite")]
        public static void ShowWindow()
        {
            var window = GetWindow<GridboxGeneratorWindow>(WindowTitle);
            window.minSize = new Vector2(980f, 640f);
            window.GeneratePreview();
            window.Show();
        }

        private void OnEnable()
        {
            previewDirty = true;
            GeneratePreview();
        }

        private void OnDisable()
        {
            DestroyPreviewTexture();
        }

        private void OnGUI()
        {
            EnsureStyles();
            DrawHeader(
                "GridBox Architect Lite",
                "Use the streamlined controls on the left and a larger live preview pane on the right. Upgrade to Pro for presets, effects, and the material library.");

            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawControlsPane();
                DrawPreviewPane();
            }

            if (autoPreview && previewDirty && Event.current.type == EventType.Repaint)
            {
                GeneratePreview();
            }
        }

        private void DrawGridTab()
        {
            DrawSection("Resolution", () =>
            {
                resolutionIndex = EditorGUILayout.Popup("Texture Size", resolutionIndex,
                    resolutionOptions.Select(x => $"{x}x{x}").ToArray());
                resolution = resolutionOptions[resolutionIndex];
                antiAliasing = EditorGUILayout.Toggle("Anti-Aliasing", antiAliasing);
            });

            DrawSection("Grid Pattern", () =>
            {
                gridPattern = (GridPattern)EditorGUILayout.EnumPopup("Pattern", gridPattern);
                gridSize = EditorGUILayout.IntSlider("Divisions", gridSize, 1, 16);
                lineThickness = EditorGUILayout.Slider("Line Thickness", lineThickness, 0.5f, 8f);
            });

            DrawSection("Border", () =>
            {
                borderThickness = EditorGUILayout.Slider("Thickness", borderThickness, 0f, 16f);
            });

            DrawSection("Guides", () =>
            {
                showCenterCross = EditorGUILayout.Toggle("Center Cross", showCenterCross);
                if (showCenterCross)
                {
                    EditorGUI.indentLevel++;
                    centerCrossSize = EditorGUILayout.Slider("Size", centerCrossSize, 0.05f, 0.5f);
                    EditorGUI.indentLevel--;
                }
                showUVGuides = EditorGUILayout.Toggle("UV Corner Guides", showUVGuides);
            });

            DrawSection("Labels", () =>
            {
                showLabels = EditorGUILayout.Toggle("Show Label", showLabels);
                if (showLabels)
                {
                    labelText = EditorGUILayout.TextField("Text", labelText);
                    labelPosition = (LabelPosition)EditorGUILayout.EnumPopup("Position", labelPosition);
                    fontSize = EditorGUILayout.IntSlider("Font Size", fontSize, 8, 48);
                }
            });
        }

        private void DrawColorsTab()
        {
            DrawSection("Background", () =>
            {
                backgroundColor = EditorGUILayout.ColorField("Color", backgroundColor);
            });

            DrawSection("Grid", () =>
            {
                gridLineColor = EditorGUILayout.ColorField("Grid Lines", gridLineColor);
                borderColor = EditorGUILayout.ColorField("Border", borderColor);
                accentColor = EditorGUILayout.ColorField("Accent / Labels", accentColor);
                if (showCenterCross)
                    centerLineColor = EditorGUILayout.ColorField("Center Cross", centerLineColor);
            });
        }

        private void DrawMaterialTab()
        {
            DrawSection("Surface", () =>
            {
                smoothness = EditorGUILayout.Slider("Smoothness", smoothness, 0f, 1f);
                metallic = EditorGUILayout.Slider("Metallic", metallic, 0f, 1f);
            });
        }

        private void DrawControlsPane()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(ControlPaneWidth)))
            {
                scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
                EditorGUI.BeginChangeCheck();

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label("Quick Styles", sectionTitleStyle);
                    EditorGUILayout.LabelField("Start from a preset look, then tune the asset in the focused tabs below.", EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.Space(4f);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Orange", GUILayout.Height(24f))) ApplyQuickPreset(QuickPreset.OrangeDev);
                        if (GUILayout.Button("Blue", GUILayout.Height(24f))) ApplyQuickPreset(QuickPreset.BlueGrid);
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Green", GUILayout.Height(24f))) ApplyQuickPreset(QuickPreset.GreenGrass);
                        if (GUILayout.Button("Dark", GUILayout.Height(24f))) ApplyQuickPreset(QuickPreset.DarkPro);
                    }
                }

                EditorGUILayout.Space(4f);
                DrawTabBar();

                switch (currentTab)
                {
                    case 0: DrawGridTab(); break;
                    case 1: DrawColorsTab(); break;
                    case 2: DrawMaterialTab(); break;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    previewDirty = true;
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawTabBar()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Workspace", sectionTitleStyle);
                currentTab = GUILayout.Toolbar(currentTab, tabNames, GUILayout.Height(28f));
            }

            EditorGUILayout.Space(6f);
        }

        private void DrawPreviewPane()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Label("Live Preview", sectionTitleStyle);
                EditorGUILayout.LabelField(GetPreviewStatusText(), EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(6f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    autoPreview = EditorGUILayout.ToggleLeft("Auto Refresh", autoPreview, GUILayout.Width(110f));
                    tilePreview = EditorGUILayout.ToggleLeft("Tile", tilePreview, GUILayout.Width(55f));
                    useLegacyPreview = EditorGUILayout.ToggleLeft("Legacy", useLegacyPreview, GUILayout.Width(70f));
                    GUILayout.FlexibleSpace();

                    if (!autoPreview && GUILayout.Button("Rebuild Preview", GUILayout.Width(120f), GUILayout.Height(24f)))
                    {
                        GeneratePreview();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Zoom", GUILayout.Width(40f));
                    previewZoom = EditorGUILayout.Slider(previewZoom, 0.5f, 2.5f);
                }

                EditorGUILayout.Space(6f);
                Rect previewRect = GUILayoutUtility.GetRect(10f, 10000f, 340f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                if (useLegacyPreview)
                {
                    DrawLegacyPreviewBackground(previewRect);
                }
                else
                {
                    DrawPreviewBackground(previewRect);
                }

                if (previewTexture != null)
                {
                    DrawPreviewTexture(previewRect);
                    GUI.Label(new Rect(previewRect.x + 18f, previewRect.y + 12f, 220f, 18f),
                        $"Preview {previewTexture.width} x {previewTexture.height}",
                        previewLabelStyle);
                }
                else
                {
                    GUI.Label(previewRect,
                        autoPreview ? "Preview will appear here." : "Preview is paused. Press Rebuild Preview.",
                        previewEmptyStyle);
                }

                EditorGUILayout.Space(10f);
                DrawActionButtons();
            }
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("Actions", sectionTitleStyle);

            Color originalColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.26f, 0.72f, 0.46f, 1f);
            if (GUILayout.Button("Generate And Apply To Selected", GUILayout.Height(32f)))
                GenerateAndApply();
            GUI.backgroundColor = originalColor;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Export PNG", GUILayout.Height(26f)))
                ExportTexture();
            if (GUILayout.Button("Create Material Asset", GUILayout.Height(26f)))
                CreateMaterialAsset();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Upgrade to GridBox Architect Pro", EditorStyles.linkLabel, GUILayout.Height(18)))
            {
                Application.OpenURL("https://assetstore.unity.com/packages/tools/level-design/gridbox-architect-353436");
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawSection(string title, System.Action content)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            try
            {
                EditorGUILayout.LabelField(title, sectionTitleStyle);
                content();
            }
            finally
            {
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.Space(4f);
        }

        private void DrawHeader(string title, string subtitle)
        {
            Rect headerRect = GUILayoutUtility.GetRect(10f, 88f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(headerRect, headerBottom);

            Rect topGlowRect = new Rect(headerRect.x, headerRect.y, headerRect.width, headerRect.height * 0.58f);
            EditorGUI.DrawRect(topGlowRect, headerTop);

            GUILayout.BeginArea(headerRect);
            GUILayout.Space(16f);
            GUILayout.BeginHorizontal();
            GUILayout.Space(20f);
            GUILayout.BeginVertical();
            GUILayout.Label(title, titleStyle);
            GUILayout.Label(subtitle, subtitleStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawPreviewBackground(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.06f, 0.08f, 0.11f, 1f));

            const float tileSize = 18f;
            Color dark = new Color(0.11f, 0.13f, 0.16f, 1f);
            Color light = new Color(0.16f, 0.18f, 0.22f, 1f);

            int columns = Mathf.CeilToInt(rect.width / tileSize);
            int rows = Mathf.CeilToInt(rect.height / tileSize);

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    Rect tileRect = new Rect(rect.x + column * tileSize, rect.y + row * tileSize, tileSize, tileSize);
                    EditorGUI.DrawRect(tileRect, (column + row) % 2 == 0 ? dark : light);
                }
            }
        }

        private void DrawPreviewTexture(Rect previewRect)
        {
            if (useLegacyPreview)
            {
                DrawLegacyPreviewTexture(previewRect);
                return;
            }

            DrawStylizedPreviewTexture(previewRect);
        }

        private void DrawStylizedPreviewTexture(Rect previewRect)
        {
            Rect drawRect = ScaleRectAroundCenter(FitRect(previewRect, previewTexture.width, previewTexture.height, 18f), previewZoom);
            DrawPreviewTextureClipped(previewRect, drawRect, false);
        }

        private void DrawLegacyPreviewTexture(Rect previewRect)
        {
            Rect fittedRect = FitRect(previewRect, previewTexture.width, previewTexture.height, 18f);
            float baseSize = Mathf.Min(Mathf.Min(fittedRect.width, fittedRect.height), LegacyPreviewMaxSize);
            Rect legacyBaseRect = new Rect(
                fittedRect.center.x - baseSize * 0.5f,
                fittedRect.center.y - baseSize * 0.5f,
                baseSize,
                baseSize);
            Rect drawRect = ScaleRectAroundCenter(legacyBaseRect, previewZoom);
            DrawPreviewTextureClipped(previewRect, drawRect, true);
        }

        private void DrawPreviewTextureClipped(Rect previewRect, Rect drawRect, bool legacyMode)
        {
            GUI.BeginGroup(previewRect);
            Rect localRect = new Rect(drawRect.x - previewRect.x, drawRect.y - previewRect.y, drawRect.width, drawRect.height);

            if (tilePreview)
            {
                GUI.DrawTextureWithTexCoords(localRect, previewTexture, new Rect(0f, 0f, 2f, 2f));
            }
            else
            {
                EditorGUI.DrawPreviewTexture(localRect, previewTexture, null, legacyMode ? ScaleMode.ScaleToFit : ScaleMode.StretchToFill);
            }

            GUI.EndGroup();
        }

        private void DrawLegacyPreviewBackground(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.1f, 0.11f, 0.14f, 1f));

            Rect fittedRect = FitRect(rect, 1, 1, 18f);
            float baseSize = Mathf.Min(Mathf.Min(fittedRect.width, fittedRect.height), LegacyPreviewMaxSize);
            Rect frameRect = new Rect(
                fittedRect.center.x - baseSize * 0.5f,
                fittedRect.center.y - baseSize * 0.5f,
                baseSize,
                baseSize);

            EditorGUI.DrawRect(frameRect, new Color(0.18f, 0.19f, 0.22f, 1f));
            EditorGUI.DrawRect(new Rect(frameRect.x, frameRect.y, frameRect.width, 1f), new Color(0.32f, 0.34f, 0.38f, 1f));
            EditorGUI.DrawRect(new Rect(frameRect.x, frameRect.yMax - 1f, frameRect.width, 1f), new Color(0.05f, 0.05f, 0.06f, 1f));
            EditorGUI.DrawRect(new Rect(frameRect.x, frameRect.y, 1f, frameRect.height), new Color(0.32f, 0.34f, 0.38f, 1f));
            EditorGUI.DrawRect(new Rect(frameRect.xMax - 1f, frameRect.y, 1f, frameRect.height), new Color(0.05f, 0.05f, 0.06f, 1f));
        }

        private string GetPreviewStatusText()
        {
            string previewMode = useLegacyPreview ? "Legacy preview." : "Stylized preview.";
            string baseText = $"Export {resolution} x {resolution} using {gridPattern} with {gridSize} divisions. {previewMode}";

            if (previewDirty)
            {
                return autoPreview ? baseText + " Refreshing preview on the next repaint." : baseText + " Preview is dirty.";
            }

            return baseText;
        }

        private Rect FitRect(Rect outerRect, int width, int height, float padding)
        {
            Rect innerRect = new Rect(
                outerRect.x + padding,
                outerRect.y + padding,
                outerRect.width - padding * 2f,
                outerRect.height - padding * 2f);

            float targetAspect = width / (float)Mathf.Max(1, height);
            float innerAspect = innerRect.width / Mathf.Max(1f, innerRect.height);

            if (targetAspect > innerAspect)
            {
                float fittedHeight = innerRect.width / targetAspect;
                float offsetY = (innerRect.height - fittedHeight) * 0.5f;
                return new Rect(innerRect.x, innerRect.y + offsetY, innerRect.width, fittedHeight);
            }

            float fittedWidth = innerRect.height * targetAspect;
            float offsetX = (innerRect.width - fittedWidth) * 0.5f;
            return new Rect(innerRect.x + offsetX, innerRect.y, fittedWidth, innerRect.height);
        }

        private Rect ScaleRectAroundCenter(Rect rect, float scale)
        {
            Vector2 center = rect.center;
            float width = rect.width * scale;
            float height = rect.height * scale;
            return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
        }

        private void DestroyPreviewTexture()
        {
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
                previewTexture = null;
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 18,
                normal = { textColor = Color.white }
            };

            subtitleStyle = new GUIStyle(EditorStyles.label)
            {
                wordWrap = true,
                normal = { textColor = new Color(0.82f, 0.89f, 0.95f, 1f) }
            };

            sectionTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12
            };

            previewLabelStyle = new GUIStyle(EditorStyles.whiteMiniLabel)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            previewEmptyStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                wordWrap = true,
                normal = { textColor = new Color(0.88f, 0.92f, 0.96f, 1f) }
            };
        }

        #region Generation

        private void GeneratePreview()
        {
            DestroyPreviewTexture();

            try
            {
                var settings = CreateSettings(Mathf.Min(resolution, 512));
                previewTexture = GridboxTextureGenerator.GenerateTexture(settings);
                previewDirty = false;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to generate preview: {e.Message}");
                previewTexture = new Texture2D(64, 64);
                Color[] fallback = new Color[64 * 64];
                for (int i = 0; i < fallback.Length; i++)
                    fallback[i] = new Color(0.3f, 0.3f, 0.3f, 1f);
                previewTexture.SetPixels(fallback);
                previewTexture.Apply();
                previewDirty = false;
            }
        }

        private GridGenerationSettings CreateSettings(int res)
        {
            return new GridGenerationSettings
            {
                resolution = res,
                antiAliasing = antiAliasing,
                gridPattern = gridPattern,
                gridSize = gridSize,
                lineThickness = lineThickness,
                borderThickness = borderThickness,
                backgroundColor = backgroundColor,
                gridLineColor = gridLineColor,
                borderColor = borderColor,
                accentColor = accentColor,
                centerLineColor = centerLineColor,
                showLabels = showLabels,
                labelText = labelText,
                labelPosition = labelPosition,
                fontSize = fontSize,
                showCenterCross = showCenterCross,
                centerCrossSize = centerCrossSize,
                showUVGuides = showUVGuides
            };
        }

        private void GenerateAndApply()
        {
            var settings = CreateSettings(resolution);
            Texture2D texture = GridboxTextureGenerator.GenerateTexture(settings);
            Material material = CreateMaterialWithSettings();
            material.mainTexture = texture;
            ApplyToSelected(material);
        }

        private void ApplyToSelected(Material material)
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected.Length == 0)
            {
                EditorUtility.DisplayDialog("No Selection", "Please select one or more objects.", "OK");
                return;
            }

            Undo.RecordObjects(selected, "Apply Gridbox Material");
            foreach (GameObject go in selected)
            {
                Renderer renderer = go.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.sharedMaterial = material;
            }
            Debug.Log($"Applied gridbox material to {selected.Length} object(s).");
        }

        private void ExportTexture()
        {
            string path = EditorUtility.SaveFilePanel("Export Texture", "", "gridbox_texture", "png");
            if (string.IsNullOrEmpty(path)) return;

            var settings = CreateSettings(resolution);
            Texture2D texture = GridboxTextureGenerator.GenerateTexture(settings);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            DestroyImmediate(texture);
            AssetDatabase.Refresh();
            Debug.Log($"Exported: {path}");
        }

        private void CreateMaterialAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Material", "GridboxMaterial", "mat", "Save material");
            if (string.IsNullOrEmpty(path)) return;

            string texPath = Path.ChangeExtension(path, "png");
            var settings = CreateSettings(resolution);
            Texture2D texture = GridboxTextureGenerator.GenerateTexture(settings);
            File.WriteAllBytes(texPath, texture.EncodeToPNG());
            DestroyImmediate(texture);
            AssetDatabase.Refresh();

            Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Material material = CreateMaterialWithSettings();
            material.mainTexture = savedTex;
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = material;
        }

        private Material CreateMaterialWithSettings()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Texture");

            Material mat = new Material(shader);

            if (shader.name.Contains("Universal") || shader.name.Contains("URP"))
            {
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", metallic);
            }
            else if (shader.name.Contains("Standard"))
            {
                mat.SetFloat("_Glossiness", smoothness);
                mat.SetFloat("_Metallic", metallic);
            }

            return mat;
        }

        #endregion

        #region Quick Presets

        private void ApplyQuickPreset(QuickPreset preset)
        {
            switch (preset)
            {
                case QuickPreset.OrangeDev:
                    backgroundColor = new Color(0.9f, 0.5f, 0.2f);
                    gridLineColor = new Color(1f, 0.7f, 0.4f);
                    borderColor = accentColor = Color.white;
                    break;
                case QuickPreset.BlueGrid:
                    backgroundColor = new Color(0.2f, 0.4f, 0.7f);
                    gridLineColor = new Color(0.4f, 0.6f, 0.9f);
                    borderColor = Color.white;
                    accentColor = new Color(0.8f, 0.9f, 1f);
                    break;
                case QuickPreset.GreenGrass:
                    backgroundColor = new Color(0.3f, 0.6f, 0.3f);
                    gridLineColor = new Color(0.5f, 0.8f, 0.5f);
                    borderColor = Color.white;
                    accentColor = new Color(0.9f, 1f, 0.9f);
                    break;
                case QuickPreset.DarkPro:
                    backgroundColor = new Color(0.15f, 0.15f, 0.15f);
                    gridLineColor = new Color(0.3f, 0.3f, 0.3f);
                    borderColor = new Color(0.5f, 0.5f, 0.5f);
                    accentColor = new Color(0.8f, 0.8f, 0.8f);
                    break;
            }
            GeneratePreview();
        }

        #endregion
    }
}
