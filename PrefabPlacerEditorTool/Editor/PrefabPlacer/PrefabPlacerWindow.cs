using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace PrefabPlacer
{
    public class PrefabPlacerWindow : EditorWindow
    {
        private PrefabCollection collection;
        private string collectionPath = "Assets/Editor/PrefabPlacer/DefaultPrefabCollection.asset";

        private Vector2 scrollPosition;
        private GameObject selectedPrefab;
        private int selectedFolderIndex = -1;
        private string newFolderName = "New Folder";
        private float gridIconSize = 64f;
        private bool showSettings = false;

        private PlacementPreview placementPreview;
        private bool isPlacementModeActive = false;
        private bool isPlacing = false;
        private Vector3 placementStartPoint;
        private Vector3 currentSurfaceNormal;
        private float currentYawAngle = 0f;
        private float currentScale = 1f;
        private float scaleStartMouseX = 0f;
        private float scaleAtShiftStart = 1f;
        private bool wasShiftHeld = false;
        private float rotationOffset = 0f;

        private bool useCollidersOnly = false;
        private LayerMask surfaceLayerMask = ~(1 << 2);
        private bool enableCollisionDetection = true;

        private GUIStyle gridButtonStyle;
        private GUIStyle selectedButtonStyle;
        private GUIStyle folderHeaderStyle;

        private SurfaceDetector.SurfaceHit lastValidHit;

        [MenuItem("Tools/Prefab Placer")]
        public static void ShowWindow()
        {
            var window = GetWindow<PrefabPlacerWindow>("Prefab Placer");
            window.minSize = new Vector2(250, 300);
        }

        private void OnEnable()
        {
            LoadOrCreateCollection();
            placementPreview = new PlacementPreview();

            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += Repaint;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= Repaint;

            DeactivatePlacementMode();
        }

        private void LoadOrCreateCollection()
        {
            collection = AssetDatabase.LoadAssetAtPath<PrefabCollection>(collectionPath);

            if (collection == null)
            {
                collection = CreateInstance<PrefabCollection>();
                AssetDatabase.CreateAsset(collection, collectionPath);
                AssetDatabase.SaveAssets();
            }
        }

        private void InitStyles()
        {
            if (gridButtonStyle == null)
            {
                gridButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    imagePosition = ImagePosition.ImageAbove,
                    alignment = TextAnchor.LowerCenter,
                    fixedHeight = gridIconSize + 20,
                    fixedWidth = gridIconSize + 10,
                    fontSize = 9,
                    wordWrap = true,
                    clipping = TextClipping.Clip
                };
            }

            if (selectedButtonStyle == null)
            {
                selectedButtonStyle = new GUIStyle(gridButtonStyle);
                selectedButtonStyle.normal.background = MakeColorTexture(new Color(0.3f, 0.5f, 0.8f, 0.5f));
            }

            if (folderHeaderStyle == null)
            {
                folderHeaderStyle = new GUIStyle(EditorStyles.foldoutHeader)
                {
                    fontStyle = FontStyle.Bold
                };
            }
        }

        private Texture2D MakeColorTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            InitStyles();

            EditorGUILayout.BeginVertical();

            DrawToolbar();
            DrawSettings();

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            DrawFolders();
            EditorGUILayout.EndScrollView();

            DrawStatusBar();

            EditorGUILayout.EndVertical();

            HandleDragAndDrop();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (GUILayout.Button("Add Folder", EditorStyles.toolbarButton, GUILayout.Width(70)))
            {
                Undo.RecordObject(collection, "Add Folder");
                collection.CreateFolder(newFolderName);
                EditorUtility.SetDirty(collection);
            }

            GUILayout.FlexibleSpace();

            showSettings = GUILayout.Toggle(showSettings, "Settings", EditorStyles.toolbarButton, GUILayout.Width(60));

            if (GUILayout.Button(isPlacementModeActive ? "Stop" : "Place", EditorStyles.toolbarButton, GUILayout.Width(50)))
            {
                if (isPlacementModeActive)
                    DeactivatePlacementMode();
                else if (selectedPrefab != null)
                    ActivatePlacementMode();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSettings()
        {
            if (!showSettings) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);

            gridIconSize = EditorGUILayout.Slider("Icon Size", gridIconSize, 32f, 128f);
            gridButtonStyle.fixedHeight = gridIconSize + 20;
            gridButtonStyle.fixedWidth = gridIconSize + 10;
            selectedButtonStyle.fixedHeight = gridIconSize + 20;
            selectedButtonStyle.fixedWidth = gridIconSize + 10;

            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Surface Detection", EditorStyles.boldLabel);
            useCollidersOnly = EditorGUILayout.Toggle("Colliders Only", useCollidersOnly);
            SurfaceDetector.useCollidersOnly = useCollidersOnly;

            surfaceLayerMask = EditorGUILayout.MaskField("Layer Mask", surfaceLayerMask, GetLayerNames());
            SurfaceDetector.layerMask = surfaceLayerMask;

            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Collision Detection", EditorStyles.boldLabel);
            enableCollisionDetection = EditorGUILayout.Toggle("Show Overlap Warning", enableCollisionDetection);
            if (placementPreview != null)
                placementPreview.CollisionDetectionEnabled = enableCollisionDetection;

            EditorGUILayout.Space();

            newFolderName = EditorGUILayout.TextField("New Folder Name", newFolderName);

            EditorGUILayout.EndVertical();
        }

        private string[] GetLayerNames()
        {
            string[] layers = new string[32];
            for (int i = 0; i < 32; i++)
            {
                string layerName = LayerMask.LayerToName(i);
                layers[i] = string.IsNullOrEmpty(layerName) ? $"Layer {i}" : layerName;
            }
            return layers;
        }

        private void DrawFolders()
        {
            if (collection == null || collection.folders == null) return;

            for (int folderIndex = 0; folderIndex < collection.folders.Count; folderIndex++)
            {
                var folder = collection.folders[folderIndex];
                DrawFolder(folder, folderIndex);
            }

            if (collection.folders.Count == 0)
                EditorGUILayout.HelpBox("Click 'Add Folder' to create a new folder, then drag prefabs into it.", MessageType.Info);
        }

        private void DrawFolder(PrefabFolder folder, int folderIndex)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();

            folder.isExpanded = EditorGUILayout.Foldout(folder.isExpanded, folder.name, true, folderHeaderStyle);

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("...", EditorStyles.miniButton, GUILayout.Width(25)))
                ShowFolderContextMenu(folder, folderIndex);

            EditorGUILayout.EndHorizontal();

            if (folder.isExpanded)
            {
                DrawPrefabGrid(folder, folderIndex);

                Rect dropRect = GUILayoutUtility.GetRect(0, 30, GUILayout.ExpandWidth(true));
                GUI.Box(dropRect, "Drop Prefabs Here", EditorStyles.helpBox);
                HandleFolderDrop(dropRect, folder);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawPrefabGrid(PrefabFolder folder, int folderIndex)
        {
            if (folder.prefabs == null || folder.prefabs.Count == 0) return;

            float windowWidth = position.width - 40;
            int columns = Mathf.Max(1, Mathf.FloorToInt(windowWidth / (gridIconSize + 15)));

            EditorGUILayout.BeginVertical();

            int currentColumn = 0;
            EditorGUILayout.BeginHorizontal();

            for (int i = 0; i < folder.prefabs.Count; i++)
            {
                var prefab = folder.prefabs[i];
                if (prefab == null) continue;

                if (currentColumn >= columns)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    currentColumn = 0;
                }

                DrawPrefabButton(prefab, folder, folderIndex);
                currentColumn++;
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawPrefabButton(GameObject prefab, PrefabFolder folder, int folderIndex)
        {
            Texture2D preview = AssetPreview.GetAssetPreview(prefab);
            if (preview == null)
                preview = AssetPreview.GetMiniThumbnail(prefab);

            GUIContent content = new GUIContent(prefab.name, preview);
            bool isSelected = selectedPrefab == prefab;

            GUIStyle style = isSelected ? selectedButtonStyle : gridButtonStyle;

            if (GUILayout.Button(content, style))
            {
                if (Event.current.button == 0)
                    SelectPrefab(prefab, folderIndex);
                else if (Event.current.button == 1)
                    ShowPrefabContextMenu(prefab, folder);
            }

            Rect lastRect = GUILayoutUtility.GetLastRect();
            if (Event.current.type == EventType.ContextClick && lastRect.Contains(Event.current.mousePosition))
            {
                ShowPrefabContextMenu(prefab, folder);
                Event.current.Use();
            }
        }

        private void SelectPrefab(GameObject prefab, int folderIndex)
        {
            selectedPrefab = prefab;
            selectedFolderIndex = folderIndex;

            if (isPlacementModeActive)
                placementPreview.CreatePreview(prefab);

            Repaint();
        }

        private void ShowFolderContextMenu(PrefabFolder folder, int folderIndex)
        {
            GenericMenu menu = new GenericMenu();

            menu.AddItem(new GUIContent("Rename"), false, () => RenameFolder(folder));

            menu.AddItem(new GUIContent("Clear All Prefabs"), false, () =>
            {
                Undo.RecordObject(collection, "Clear Folder");
                folder.prefabs.Clear();
                EditorUtility.SetDirty(collection);
            });

            menu.AddSeparator("");

            menu.AddItem(new GUIContent("Delete Folder"), false, () =>
            {
                Undo.RecordObject(collection, "Delete Folder");
                collection.RemoveFolder(folder);
                EditorUtility.SetDirty(collection);
            });

            menu.ShowAsContext();
        }

        private void ShowPrefabContextMenu(GameObject prefab, PrefabFolder folder)
        {
            GenericMenu menu = new GenericMenu();

            menu.AddItem(new GUIContent("Select in Project"), false, () =>
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            });

            menu.AddItem(new GUIContent("Remove from Folder"), false, () =>
            {
                Undo.RecordObject(collection, "Remove Prefab");
                collection.RemovePrefabFromFolder(folder, prefab);
                EditorUtility.SetDirty(collection);
            });

            menu.ShowAsContext();
        }

        private void RenameFolder(PrefabFolder folder)
        {
            string newName = folder.name;
            if (ShowRenameDialog(ref newName))
            {
                Undo.RecordObject(collection, "Rename Folder");
                folder.name = newName;
                EditorUtility.SetDirty(collection);
            }
        }

        private bool ShowRenameDialog(ref string name)
        {
            name = EditorInputDialog.Show("Rename Folder", "Enter new folder name:", name);
            return !string.IsNullOrEmpty(name);
        }

        private void HandleFolderDrop(Rect dropRect, PrefabFolder folder)
        {
            Event evt = Event.current;

            if (dropRect.Contains(evt.mousePosition))
            {
                if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
                {
                    bool hasValidPrefab = false;
                    foreach (var obj in DragAndDrop.objectReferences)
                    {
                        if (obj is GameObject go && PrefabUtility.GetPrefabAssetType(go) != PrefabAssetType.NotAPrefab)
                        {
                            hasValidPrefab = true;
                            break;
                        }
                    }

                    if (hasValidPrefab)
                    {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

                        if (evt.type == EventType.DragPerform)
                        {
                            DragAndDrop.AcceptDrag();

                            Undo.RecordObject(collection, "Add Prefabs");
                            foreach (var obj in DragAndDrop.objectReferences)
                            {
                                if (obj is GameObject go && PrefabUtility.GetPrefabAssetType(go) != PrefabAssetType.NotAPrefab)
                                    collection.AddPrefabToFolder(folder, go);
                            }
                            EditorUtility.SetDirty(collection);
                        }

                        evt.Use();
                    }
                }
            }
        }

        private void HandleDragAndDrop() { }

        private void DrawStatusBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (selectedPrefab != null)
                GUILayout.Label($"Selected: {selectedPrefab.name}");
            else
                GUILayout.Label("No prefab selected");

            GUILayout.FlexibleSpace();

            if (isPlacementModeActive)
                GUILayout.Label("PLACEMENT MODE | Click+Drag: Rotate | +Shift: Scale", EditorStyles.boldLabel);

            EditorGUILayout.EndHorizontal();
        }

        private void ActivatePlacementMode()
        {
            if (selectedPrefab == null) return;

            isPlacementModeActive = true;
            placementPreview.CreatePreview(selectedPrefab);
            SceneView.RepaintAll();

            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.Focus();
        }

        private void DeactivatePlacementMode()
        {
            isPlacementModeActive = false;
            isPlacing = false;
            placementPreview.DestroyPreview();
            SceneView.RepaintAll();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!isPlacementModeActive || selectedPrefab == null) return;

            Event evt = Event.current;
            Vector2 mousePos = evt.mousePosition;

            int controlId = GUIUtility.GetControlID(GetHashCode(), FocusType.Passive);

            if (evt.type == EventType.Layout)
                HandleUtility.AddDefaultControl(controlId);

            var hit = SurfaceDetector.DetectSurface(sceneView, mousePos);

            if (hit.didHit)
            {
                placementPreview.SetVisible(true);
                lastValidHit = hit;

                if (!isPlacing)
                {
                    currentSurfaceNormal = hit.normal;
                    currentYawAngle = 0f;
                    currentScale = 1f;
                    Quaternion rotation = SurfaceDetector.GetSurfaceAlignedRotation(hit.normal, currentYawAngle);
                    placementPreview.UpdateTransform(hit.point, rotation, currentScale, hit.normal);
                }
                else
                {
                    bool shiftHeld = evt.shift;

                    if (shiftHeld && !wasShiftHeld)
                    {
                        scaleStartMouseX = mousePos.x;
                        scaleAtShiftStart = currentScale;
                    }
                    else if (!shiftHeld && wasShiftHeld)
                    {
                        float rawRotation = SurfaceDetector.CalculateYawFromDrag(
                            placementStartPoint,
                            currentSurfaceNormal,
                            mousePos,
                            sceneView.camera
                        );
                        rotationOffset = currentYawAngle - rawRotation;
                    }
                    wasShiftHeld = shiftHeld;

                    if (shiftHeld)
                    {
                        float mouseDelta = mousePos.x - scaleStartMouseX;
                        float scaleFactor = mouseDelta * 0.005f;
                        currentScale = Mathf.Clamp(scaleAtShiftStart + scaleFactor, 0.1f, 10f);
                    }
                    else
                    {
                        float rawRotation = SurfaceDetector.CalculateYawFromDrag(
                            placementStartPoint,
                            currentSurfaceNormal,
                            mousePos,
                            sceneView.camera
                        );
                        currentYawAngle = rawRotation + rotationOffset;
                    }

                    Quaternion rotation = SurfaceDetector.GetSurfaceAlignedRotation(currentSurfaceNormal, currentYawAngle);
                    placementPreview.UpdateTransform(placementStartPoint, rotation, currentScale, currentSurfaceNormal);
                }

                Handles.color = isPlacing ? (evt.shift ? Color.blue : Color.yellow) : Color.green;
                Handles.DrawWireDisc(hit.point, hit.normal, 0.1f);

                if (isPlacing)
                {
                    Handles.BeginGUI();
                    Vector2 labelPos = HandleUtility.WorldToGUIPoint(placementStartPoint);
                    string mode = evt.shift ? $"SCALE: {currentScale:F2}x" : $"ROTATE: {currentYawAngle:F0}°";
                    GUI.Label(new Rect(labelPos.x + 20, labelPos.y - 10, 150, 20), mode, EditorStyles.boldLabel);
                    Handles.EndGUI();
                }
            }
            else
            {
                if (!isPlacing)
                    placementPreview.SetVisible(false);
            }

            switch (evt.type)
            {
                case EventType.MouseDown:
                    if (evt.button == 0 && hit.didHit)
                    {
                        isPlacing = true;
                        placementStartPoint = hit.point;
                        currentSurfaceNormal = hit.normal;
                        currentYawAngle = 0f;
                        currentScale = 1f;
                        scaleStartMouseX = mousePos.x;
                        rotationOffset = 0f;
                        wasShiftHeld = false;
                        GUIUtility.hotControl = controlId;
                        evt.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (evt.button == 0 && isPlacing)
                    {
                        PlacePrefab();
                        isPlacing = false;
                        currentYawAngle = 0f;
                        currentScale = 1f;
                        GUIUtility.hotControl = 0;
                        evt.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (isPlacing)
                        evt.Use();
                    break;

                case EventType.KeyDown:
                    if (evt.keyCode == KeyCode.Escape)
                    {
                        if (isPlacing)
                        {
                            isPlacing = false;
                            currentYawAngle = 0f;
                            currentScale = 1f;
                            GUIUtility.hotControl = 0;
                        }
                        else
                        {
                            DeactivatePlacementMode();
                            Repaint();
                        }
                        evt.Use();
                    }
                    break;
            }

            sceneView.Repaint();
        }

        private void PlacePrefab()
        {
            if (selectedPrefab == null) return;

            var (position, rotation, scale) = placementPreview.GetPlacementTransform();

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(selectedPrefab);
            instance.transform.position = position;
            instance.transform.rotation = rotation;
            instance.transform.localScale = scale;

            Undo.RegisterCreatedObjectUndo(instance, "Place Prefab");
            Selection.activeGameObject = instance;
        }
    }

    public class EditorInputDialog : EditorWindow
    {
        private string inputText;
        private string message;
        private bool confirmed;
        private bool initialized;

        public static string Show(string title, string message, string defaultValue = "")
        {
            var window = CreateInstance<EditorInputDialog>();
            window.titleContent = new GUIContent(title);
            window.message = message;
            window.inputText = defaultValue;
            window.minSize = new Vector2(300, 100);
            window.maxSize = new Vector2(300, 100);
            window.ShowModalUtility();

            return window.confirmed ? window.inputText : null;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(message);
            EditorGUILayout.Space(5);

            GUI.SetNextControlName("InputField");
            inputText = EditorGUILayout.TextField(inputText);

            if (!initialized)
            {
                EditorGUI.FocusTextInControl("InputField");
                initialized = true;
            }

            EditorGUILayout.Space(10);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Width(80)))
            {
                confirmed = false;
                Close();
            }

            if (GUILayout.Button("OK", GUILayout.Width(80)))
            {
                confirmed = true;
                Close();
            }

            EditorGUILayout.EndHorizontal();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
            {
                confirmed = true;
                Close();
            }
        }
    }
}
