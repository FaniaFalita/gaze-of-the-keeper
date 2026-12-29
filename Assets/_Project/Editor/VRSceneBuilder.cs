using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Idempotent editor builder for Gaze of the Keeper VR Cardboard setup and Lantern Room.
/// Menu: Tools/TugasVR/1. Build VR Setup &amp; Lantern Room
/// </summary>
public static class VRSceneBuilder
{
    private const string MaterialsFolder = "Assets/_Project/Materials";
    private const string ScenesFolder = "Assets/_Project/Scenes";
    private const string DefaultScenePath = "Assets/_Project/Scenes/LanternRoomVR.unity";

    private const string ReticlePrefabPath = "Assets/GoogleVR/Prefabs/Cardboard/GvrReticlePointer.prefab";
    private const string EditorEmulatorPrefabPath = "Assets/GoogleVR/Prefabs/GvrEditorEmulator.prefab";
    private const string ControllerMainPrefabPath = "Assets/GoogleVR/Prefabs/Controller/GvrControllerMain.prefab";
    private const string EventSystemPrefabPath = "Assets/GoogleVR/Prefabs/EventSystem/GvrEventSystem.prefab";

    private static readonly string[] ManagedRootNames = new string[]
    {
        "PlayerRig",
        "GvrEditorEmulator",
        "GvrControllerMain",
        "GvrEventSystem",
        "EventSystem",
        "GazeLoaderCanvas",
        "FloorCanvas",
        "TeleportFadeCanvas",
        "VRRecenterHelper",
        "ENVIRONMENT_LanternRoom",
        "RopeCoils_Group",
        "Moon Directional",
        "Warm Oil Lamp",
        "Lantern Fill",
        "Directional Light",
        "Main Camera",
        "HUD Canvas",
        "LighthouseGameManager",
        "Rotating Lighthouse Beam (visual proxy)"
    };

    private static readonly string[] ManagedRootPrefixes = new string[]
    {
        "Rope Coil",
        "Waypoint Position",
        "Waypoint Gaze"
    };

    private struct MaterialPalette
    {
        public Material WoodDark;
        public Material BrickOld;
        public Material CastIron;
        public Material Brass;
        public Material GlassWindow;
        public Material FresnelGlass;
        public Material LensCore;
        public Material SeaNight;
        public Material IndicatorRed;
        public Material IndicatorYellow;
        public Material IndicatorGold;
        public Material Rope;
        public Material SeaMap;
        public Material PaperWhite;
        public Material ShipSilhouette;
        public Sprite GazeRingSprite;
    }

    [MenuItem("Tools/TugasVR/1. Build VR Setup & Lantern Room")]
    public static void BuildVRSetupAndLanternRoom()
    {
        EnsureFolder("Assets/_Project");
        EnsureFolder(MaterialsFolder);
        EnsureFolder(ScenesFolder);

        CleanupExistingManagedObjects();

        MaterialPalette palette = BuildOrLoadPalette();

        // 1. GoogleVR core scene helpers
        SetupGvrEditorEmulator();
        SetupGvrControllerMain();
        SetupGvrEventSystem();

        // 2. PlayerRig, Main Camera, GvrReticlePointer, Fade Overlay, UI Camera
        Camera mainCam;
        Camera uiCam;
        GameObject playerRig = BuildPlayerRig(out mainCam, out uiCam);

        // 3. GazeLoaderCanvas (World Space, layer UI, no GraphicRaycaster)
        GazeLoaderUI gazeLoader = BuildGazeLoaderCanvas(uiCam, mainCam.transform, palette.GazeRingSprite);

        // 4. FloorCanvas (World Space, layer Default, X=90, BoxCollider + VRRecenterHelper)
        BuildFloorCanvas(playerRig.transform, mainCam, gazeLoader);

        // 5. Lantern Room 7m cylinder + props + outdoor sea & ship
        BuildLanternRoomEnvironment(palette, gazeLoader.RadialProgressImage);

        // 6. Night lighting & fog
        SetupLightingAndAtmosphere();

        // 7. Save / mark dirty safely
        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);

        string targetSavePath = activeScene.path;
        if (string.IsNullOrEmpty(targetSavePath) || targetSavePath == "Assets/Scenes/SampleScene.unity")
        {
            targetSavePath = DefaultScenePath;
        }

        EditorSceneManager.SaveScene(activeScene, targetSavePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[VRSceneBuilder] VR Setup & Lantern Room built successfully at: " + targetSavePath);
    }

    private static void CleanupExistingManagedObjects()
    {
        for (int i = 0; i < ManagedRootNames.Length; i++)
        {
            DestroyAllRootByName(ManagedRootNames[i]);
        }

        for (int i = 0; i < ManagedRootPrefixes.Length; i++)
        {
            DestroyAllRootByPrefix(ManagedRootPrefixes[i]);
        }

        DestroyAllObjectsOfComponent<GazeLoaderUI>();
        DestroyAllObjectsOfComponent<VRRecenterHelper>();
        DestroyAllObjectsOfComponent<GvrEditorEmulator>();
        DestroyAllObjectsOfComponent<GvrControllerInput>();
        DestroyAllObjectsOfComponent<EventSystem>();

        AudioListener[] listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>();
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(listeners[i]);
            }
        }
    }

    private static void DestroyAllObjectsOfComponent<T>() where T : Component
    {
        T[] found = UnityEngine.Object.FindObjectsOfType<T>();
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null && found[i].gameObject != null)
            {
                UnityEngine.Object.DestroyImmediate(found[i].gameObject);
            }
        }
    }

    private static void DestroyAllRootByName(string objectName)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid())
        {
            return;
        }

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == objectName)
            {
                UnityEngine.Object.DestroyImmediate(roots[i]);
            }
        }
    }

    private static void DestroyAllRootByPrefix(string namePrefix)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid())
        {
            return;
        }

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name.StartsWith(namePrefix, StringComparison.Ordinal))
            {
                UnityEngine.Object.DestroyImmediate(roots[i]);
            }
        }
    }

    private static void SetupGvrEditorEmulator()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EditorEmulatorPrefabPath);
        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "GvrEditorEmulator";
            instance.transform.position = Vector3.zero;
        }
        else
        {
            GameObject go = new GameObject("GvrEditorEmulator");
            go.AddComponent<GvrEditorEmulator>();
        }
    }

    private static void SetupGvrControllerMain()
    {
        if (GameObject.Find("GvrControllerMain") != null || UnityEngine.Object.FindObjectOfType<GvrControllerInput>() != null)
        {
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ControllerMainPrefabPath);
        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (instance != null)
            {
                instance.name = "GvrControllerMain";
                instance.transform.position = Vector3.zero;
            }
        }
        else
        {
            Debug.LogWarning("[VRSceneBuilder] Optional GvrControllerMain prefab not found at " + ControllerMainPrefabPath);
        }
    }

    private static void SetupGvrEventSystem()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EventSystemPrefabPath);
        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "GvrEventSystem";
            GvrPointerInputModule module = instance.GetComponent<GvrPointerInputModule>();
            if (module != null)
            {
                module.vrModeOnly = false;
            }
        }
        else
        {
            GameObject go = new GameObject("GvrEventSystem");
            go.AddComponent<EventSystem>();
            GvrPointerInputModule module = go.AddComponent<GvrPointerInputModule>();
            module.vrModeOnly = false;
        }
    }

    private static GameObject BuildPlayerRig(out Camera mainCam, out Camera uiCam)
    {
        int defaultLayer = 0;
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer < 0) uiLayer = 5;

        GameObject rig = new GameObject("PlayerRig");
        rig.layer = defaultLayer;
        rig.transform.position = new Vector3(0f, 0f, -2.1f);
        rig.transform.rotation = Quaternion.identity;

        // Main Camera
        GameObject mainCamGo = new GameObject("Main Camera");
        mainCamGo.tag = "MainCamera";
        mainCamGo.layer = defaultLayer;
        mainCamGo.transform.SetParent(rig.transform, false);
        mainCamGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        mainCamGo.transform.localRotation = Quaternion.identity;

        mainCam = mainCamGo.AddComponent<Camera>();
        mainCam.clearFlags = CameraClearFlags.SolidColor;
        mainCam.backgroundColor = new Color(0.015f, 0.025f, 0.055f, 1f);
        mainCam.cullingMask = ~(1 << uiLayer);
        mainCam.depth = 0f;
        mainCam.nearClipPlane = 0.08f;
        mainCam.farClipPlane = 200f;

        mainCamGo.AddComponent<AudioListener>();
        GvrPointerPhysicsRaycaster physicsRaycaster = mainCamGo.AddComponent<GvrPointerPhysicsRaycaster>();
        physicsRaycaster.eventMask = ~0;

        // GvrReticlePointer prefab from Assets/GoogleVR
        GameObject reticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReticlePrefabPath);
        if (reticlePrefab != null)
        {
            GameObject reticle = (GameObject)PrefabUtility.InstantiatePrefab(reticlePrefab, mainCamGo.transform);
            reticle.name = "GvrReticlePointer";
            reticle.transform.localPosition = Vector3.zero;
            reticle.transform.localRotation = Quaternion.identity;
            reticle.transform.localScale = Vector3.one;
        }
        else
        {
            Debug.LogWarning("[VRSceneBuilder] GvrReticlePointer prefab not found at " + ReticlePrefabPath);
        }

        // UI Camera (Depth Only, Culling Mask strictly UI, NO AudioListener, matches 1.55m eye height)
        GameObject uiCamGo = new GameObject("UI Camera");
        uiCamGo.tag = "Untagged";
        uiCamGo.layer = defaultLayer;
        uiCamGo.transform.SetParent(rig.transform, false);
        uiCamGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        uiCamGo.transform.localRotation = Quaternion.identity;
        uiCamGo.transform.localScale = Vector3.one;

        uiCam = uiCamGo.AddComponent<Camera>();
        uiCam.clearFlags = CameraClearFlags.Depth;
        uiCam.cullingMask = 1 << uiLayer;
        uiCam.depth = 1f;
        uiCam.nearClipPlane = 0.05f;
        uiCam.farClipPlane = 50f;

        GazeOfTheKeeper.VRStandingHeight standingHeight = rig.AddComponent<GazeOfTheKeeper.VRStandingHeight>();
        standingHeight.standingEyeHeight = 1.55f;
        standingHeight.mainCameraTransform = mainCamGo.transform;
        standingHeight.uiCameraTransform = uiCamGo.transform;

        // Black Fade Overlay for teleport transitions (World Space on UI layer, no GraphicRaycaster)
        GameObject fadeCanvasGo = new GameObject("TeleportFadeCanvas");
        fadeCanvasGo.layer = uiLayer;
        fadeCanvasGo.transform.SetParent(mainCamGo.transform, false);
        fadeCanvasGo.transform.localPosition = new Vector3(0f, 0f, 0.35f);
        fadeCanvasGo.transform.localRotation = Quaternion.identity;
        fadeCanvasGo.transform.localScale = new Vector3(0.002f, 0.002f, 0.002f);

        Canvas fadeCanvas = fadeCanvasGo.AddComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.WorldSpace;
        fadeCanvas.worldCamera = uiCam;
        fadeCanvas.sortingOrder = 100;

        RectTransform fadeCanvasRect = fadeCanvasGo.GetComponent<RectTransform>();
        fadeCanvasRect.sizeDelta = new Vector2(1000f, 1000f);

        GameObject fadeImgGo = new GameObject("FadeOverlay");
        fadeImgGo.layer = uiLayer;
        fadeImgGo.transform.SetParent(fadeCanvasGo.transform, false);
        Image fadeImg = fadeImgGo.AddComponent<Image>();
        fadeImg.color = new Color(0f, 0f, 0f, 0f);
        fadeImg.raycastTarget = false;

        RectTransform fadeImgRect = fadeImg.rectTransform;
        fadeImgRect.anchorMin = Vector2.zero;
        fadeImgRect.anchorMax = Vector2.one;
        fadeImgRect.offsetMin = Vector2.zero;
        fadeImgRect.offsetMax = Vector2.zero;

        return rig;
    }

    private static GazeLoaderUI BuildGazeLoaderCanvas(Camera uiCam, Transform mainCamTransform, Sprite ringSprite)
    {
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer < 0) uiLayer = 5;

        GameObject canvasGo = new GameObject("GazeLoaderCanvas");
        canvasGo.layer = uiLayer;
        canvasGo.transform.position = mainCamTransform.position + mainCamTransform.forward * 1.8f;
        canvasGo.transform.rotation = mainCamTransform.rotation;
        canvasGo.transform.localScale = new Vector3(0.0014f, 0.0014f, 0.0014f);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = uiCam;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;

        RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(120f, 120f);

        // Visual root child toggled by GazeLoaderUI
        GameObject visualRoot = new GameObject("VisualRoot");
        visualRoot.layer = uiLayer;
        visualRoot.transform.SetParent(canvasGo.transform, false);
        RectTransform visualRect = visualRoot.AddComponent<RectTransform>();
        visualRect.anchorMin = Vector2.zero;
        visualRect.anchorMax = Vector2.one;
        visualRect.offsetMin = Vector2.zero;
        visualRect.offsetMax = Vector2.zero;

        // Subtle dark backdrop ring
        GameObject bgGo = new GameObject("BackgroundRing");
        bgGo.layer = uiLayer;
        bgGo.transform.SetParent(visualRoot.transform, false);
        Image bgImg = bgGo.AddComponent<Image>();
        bgImg.sprite = ringSprite;
        bgImg.color = new Color(0.05f, 0.07f, 0.1f, 0.45f);
        bgImg.raycastTarget = false;
        bgImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        bgImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        bgImg.rectTransform.sizeDelta = new Vector2(104f, 104f);

        // Foreground Radial360 progress ring
        GameObject progressGo = new GameObject("RadialProgress");
        progressGo.layer = uiLayer;
        progressGo.transform.SetParent(visualRoot.transform, false);
        Image progressImg = progressGo.AddComponent<Image>();
        progressImg.sprite = ringSprite;
        progressImg.type = Image.Type.Filled;
        progressImg.fillMethod = Image.FillMethod.Radial360;
        progressImg.fillOrigin = (int)Image.Origin360.Top;
        progressImg.fillClockwise = true;
        progressImg.fillAmount = 0f;
        progressImg.color = new Color(1f, 0.78f, 0.25f, 0.95f);
        progressImg.raycastTarget = false;
        progressImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        progressImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        progressImg.rectTransform.sizeDelta = new Vector2(104f, 104f);

        GazeLoaderUI gazeLoader = canvasGo.AddComponent<GazeLoaderUI>();
        gazeLoader.Configure(progressImg, visualRoot, mainCamTransform);

        return gazeLoader;
    }

    private static void BuildFloorCanvas(Transform playerRig, Camera mainCam, GazeLoaderUI gazeLoader)
    {
        int defaultLayer = 0;

        GameObject floorCanvasGo = new GameObject("FloorCanvas");
        floorCanvasGo.layer = defaultLayer;
        floorCanvasGo.transform.SetParent(playerRig, false);
        floorCanvasGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        floorCanvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floorCanvasGo.transform.localScale = new Vector3(0.0025f, 0.0025f, 0.0025f);

        Canvas canvas = floorCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = mainCam;

        CanvasScaler scaler = floorCanvasGo.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;

        floorCanvasGo.AddComponent<GvrPointerGraphicRaycaster>();
        VRRecenterHelper recenterHelper = floorCanvasGo.GetComponent<VRRecenterHelper>();
        if (recenterHelper == null)
        {
            recenterHelper = floorCanvasGo.AddComponent<VRRecenterHelper>();
        }

        RectTransform canvasRect = floorCanvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(320f, 140f);

        // Recenter Button
        GameObject btnGo = new GameObject("RecenterButton");
        btnGo.layer = defaultLayer;
        btnGo.transform.SetParent(floorCanvasGo.transform, false);

        RectTransform btnRect = btnGo.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = Vector2.zero;
        btnRect.sizeDelta = new Vector2(280f, 110f);

        Image btnImage = btnGo.AddComponent<Image>();
        btnImage.color = new Color(0.11f, 0.16f, 0.24f, 0.92f);
        btnImage.raycastTarget = true;

        Button button = btnGo.GetComponent<Button>();
        if (button == null)
        {
            button = btnGo.AddComponent<Button>();
        }
        if (button != null)
        {
            button.targetGraphic = btnImage;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.85f, 0.45f, 1f);
            colors.pressedColor = new Color(0.85f, 0.65f, 0.25f, 1f);
            button.colors = colors;

            if (button.onClick == null)
            {
                button.onClick = new Button.ButtonClickedEvent();
            }
            EditorUtility.SetDirty(button);

            if (recenterHelper != null)
            {
                AddVoidPersistentListenerSerialized(button, "m_OnClick", recenterHelper, "RecenterView");
            }
        }

        // Thin BoxCollider on the button for gaze raycasting
        BoxCollider boxCollider = btnGo.AddComponent<BoxCollider>();
        boxCollider.center = Vector3.zero;
        boxCollider.size = new Vector3(280f, 110f, 4f);

        // GazeInteractable so gazing triggers RecenterView() without a controller/button
        GazeOfTheKeeper.GazeInteractable gaze = btnGo.GetComponent<GazeOfTheKeeper.GazeInteractable>();
        if (gaze == null)
        {
            gaze = btnGo.AddComponent<GazeOfTheKeeper.GazeInteractable>();
        }
        if (gaze != null)
        {
            gaze.gazeDuration = 1.2f;
            gaze.interactable = true;
            gaze.requireActiveStage = false;
            gaze.progressImage = gazeLoader != null ? gazeLoader.RadialProgressImage : null;
            if (gaze.onGazeComplete == null)
            {
                gaze.onGazeComplete = new UnityEvent();
            }
            EditorUtility.SetDirty(gaze);

            if (recenterHelper != null)
            {
                AddVoidPersistentListenerSerialized(gaze, "onGazeComplete", recenterHelper, "RecenterView");
            }
            AddVoidPersistentListenerSerialized(gaze, "onGazeComplete", gaze, "ResetInteraction");
        }

        // Button Label
        GameObject textGo = new GameObject("Label");
        textGo.layer = defaultLayer;
        textGo.transform.SetParent(btnGo.transform, false);

        Text label = textGo.AddComponent<Text>();
        label.text = "RECENTER VIEW";
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 30;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 0.86f, 0.42f, 1f);
        label.raycastTarget = false;

        RectTransform textRect = label.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
    }

    private static void BuildLanternRoomEnvironment(MaterialPalette palette, Image progressImage)
    {
        GameObject envRoot = new GameObject("ENVIRONMENT_LanternRoom");

        // 1. Cylindrical Wooden Floor (7m diameter -> radius 3.5m)
        GameObject floor = CreatePrimitive(PrimitiveType.Cylinder, "Wooden Floor", new Vector3(0f, -0.15f, 0f), new Vector3(7f, 0.15f, 7f), palette.WoodDark, envRoot.transform);
        floor.transform.localRotation = Quaternion.identity;

        // 2. Cylindrical Lower Old Brick Wall & 360-degree Curved Glass Windows + Mullions
        GameObject structureGroup = new GameObject("LanternRoom_Structure");
        structureGroup.transform.SetParent(envRoot.transform, false);

        const int segments = 24;
        const float wallRadius = 3.42f;
        for (int i = 0; i < segments; i++)
        {
            float angleDeg = i * (360f / segments);
            float angleRad = angleDeg * Mathf.Deg2Rad;
            float sinA = Mathf.Sin(angleRad);
            float cosA = Mathf.Cos(angleRad);
            Quaternion rotY = Quaternion.Euler(0f, angleDeg, 0f);

            // Lower old brick wall (height 1.15m so player can see ocean & ship over sill)
            Vector3 wallPos = new Vector3(sinA * wallRadius, 0.575f, cosA * wallRadius);
            GameObject wallSeg = CreatePrimitive(PrimitiveType.Cube, "Brick Wall Segment " + (i + 1), wallPos, new Vector3(0.92f, 1.15f, 0.28f), palette.BrickOld, structureGroup.transform);
            wallSeg.transform.rotation = rotY;

            // Cast-iron window sill
            Vector3 sillPos = new Vector3(sinA * (wallRadius - 0.02f), 1.18f, cosA * (wallRadius - 0.02f));
            GameObject sillSeg = CreatePrimitive(PrimitiveType.Cube, "Window Sill " + (i + 1), sillPos, new Vector3(0.93f, 0.07f, 0.34f), palette.CastIron, structureGroup.transform);
            sillSeg.transform.rotation = rotY;

            // 360-degree curved glass panel (height 1.95m)
            Vector3 winPos = new Vector3(sinA * wallRadius, 2.18f, cosA * wallRadius);
            GameObject winSeg = CreatePrimitive(PrimitiveType.Cube, "Curved Window Glass " + (i + 1), winPos, new Vector3(0.90f, 1.94f, 0.04f), palette.GlassWindow, structureGroup.transform);
            winSeg.transform.rotation = rotY;
            RemoveCollider(winSeg);

            // Vertical iron window mullion between segments
            float mullionAngle = (angleDeg + (180f / segments)) * Mathf.Deg2Rad;
            Vector3 mulPos = new Vector3(Mathf.Sin(mullionAngle) * (wallRadius - 0.02f), 2.18f, Mathf.Cos(mullionAngle) * (wallRadius - 0.02f));
            GameObject mullion = CreatePrimitive(PrimitiveType.Cube, "Window Mullion " + (i + 1), mulPos, new Vector3(0.08f, 1.98f, 0.12f), palette.CastIron, structureGroup.transform);
            mullion.transform.rotation = Quaternion.Euler(0f, angleDeg + (180f / segments), 0f);

            // Upper ring cornice
            Vector3 cornicePos = new Vector3(sinA * (wallRadius - 0.02f), 3.18f, cosA * (wallRadius - 0.02f));
            GameObject cornice = CreatePrimitive(PrimitiveType.Cube, "Upper Cornice " + (i + 1), cornicePos, new Vector3(0.95f, 0.12f, 0.30f), palette.CastIron, structureGroup.transform);
            cornice.transform.rotation = rotY;
        }

        // Radial roof beams and cupola cap
        for (int i = 0; i < 8; i++)
        {
            GameObject beam = CreatePrimitive(PrimitiveType.Cube, "Roof Radial Beam " + (i + 1), new Vector3(0f, 3.26f, 0f), new Vector3(0.10f, 0.10f, 6.85f), palette.CastIron, structureGroup.transform);
            beam.transform.rotation = Quaternion.Euler(0f, i * 22.5f, 0f);
            RemoveCollider(beam);
        }
        GameObject roofCap = CreatePrimitive(PrimitiveType.Cylinder, "Lantern Roof Cap", new Vector3(0f, 3.42f, 0f), new Vector3(7.1f, 0.10f, 7.1f), palette.CastIron, structureGroup.transform);
        RemoveCollider(roofCap);

        // 3. Central Cast-Iron Mechanic Table & Fresnel Lens
        GameObject centerGroup = new GameObject("Central_FresnelMechanicTable");
        centerGroup.transform.SetParent(envRoot.transform, false);

        CreatePrimitive(PrimitiveType.Cylinder, "Mechanic Pedestal Base", new Vector3(0f, 0.06f, 0f), new Vector3(1.55f, 0.06f, 1.55f), palette.CastIron, centerGroup.transform);
        CreatePrimitive(PrimitiveType.Cylinder, "Mechanic Central Column", new Vector3(0f, 0.38f, 0f), new Vector3(0.65f, 0.32f, 0.65f), palette.CastIron, centerGroup.transform);
        CreatePrimitive(PrimitiveType.Cube, "Mechanic Iron Table", new Vector3(0f, 0.72f, 0f), new Vector3(2.0f, 0.12f, 1.35f), palette.CastIron, centerGroup.transform);
        CreatePrimitive(PrimitiveType.Cylinder, "Fresnel Brass Base Collar", new Vector3(0f, 0.84f, 0f), new Vector3(1.05f, 0.06f, 1.05f), palette.Brass, centerGroup.transform);

        for (int i = 0; i < 5; i++)
        {
            float ringY = 1.02f + i * 0.17f;
            float ringDiameter = 0.92f - Mathf.Abs(i - 2) * 0.08f;
            GameObject ring = CreatePrimitive(PrimitiveType.Cylinder, "Fresnel Lens Ring " + (i + 1), new Vector3(0f, ringY, 0f), new Vector3(ringDiameter, 0.06f, ringDiameter), palette.FresnelGlass, centerGroup.transform);
            RemoveCollider(ring);
        }

        for (int i = 0; i < 4; i++)
        {
            float a = (45f + i * 90f) * Mathf.Deg2Rad;
            Vector3 postPos = new Vector3(Mathf.Sin(a) * 0.48f, 1.36f, Mathf.Cos(a) * 0.48f);
            GameObject post = CreatePrimitive(PrimitiveType.Cylinder, "Fresnel Brass Frame Post " + (i + 1), postPos, new Vector3(0.04f, 0.52f, 0.04f), palette.Brass, centerGroup.transform);
            RemoveCollider(post);
        }

        CreatePrimitive(PrimitiveType.Cylinder, "Fresnel Brass Top Cap", new Vector3(0f, 1.88f, 0f), new Vector3(0.86f, 0.05f, 0.86f), palette.Brass, centerGroup.transform);
        GameObject lensCore = CreatePrimitive(PrimitiveType.Sphere, "Lighthouse Lens Core", new Vector3(0f, 1.38f, 0f), new Vector3(0.38f, 0.38f, 0.38f), palette.LensCore, centerGroup.transform);
        AddGazeInteractable(lensCore, 1.8f, progressImage);

        // 4. Wall Fuse Panel with 3 Switches
        GameObject fuseGroup = new GameObject("Wall_FusePanel");
        fuseGroup.transform.SetParent(envRoot.transform, false);

        CreatePrimitive(PrimitiveType.Cube, "Fuse Panel Housing", new Vector3(-3.16f, 1.12f, 0f), new Vector3(0.14f, 0.85f, 1.35f), palette.CastIron, fuseGroup.transform);
        CreatePrimitive(PrimitiveType.Cube, "Fuse Panel Brass Trim", new Vector3(-3.10f, 1.12f, 0f), new Vector3(0.04f, 0.75f, 1.24f), palette.Brass, fuseGroup.transform);

        for (int i = 0; i < 3; i++)
        {
            float zOffset = -0.38f + i * 0.38f;
            GameObject sw = CreatePrimitive(PrimitiveType.Cube, "Fuse Switch " + (i + 1), new Vector3(-3.00f, 1.06f, zOffset), new Vector3(0.16f, 0.22f, 0.16f), palette.Brass, fuseGroup.transform);
            AddGazeInteractable(sw, 1.5f, progressImage);

            GameObject bulb = CreatePrimitive(PrimitiveType.Sphere, "Fuse Indicator " + (i + 1), new Vector3(-3.03f, 1.34f, zOffset), new Vector3(0.09f, 0.09f, 0.09f), palette.IndicatorRed, fuseGroup.transform);
            RemoveCollider(bulb);
        }

        // 5. Chart Work Desk with Sea Map, Log Book, and Ignition Lantern
        GameObject deskGroup = new GameObject("ChartWorkDesk_Group");
        deskGroup.transform.SetParent(envRoot.transform, false);
        deskGroup.transform.position = new Vector3(1.90f, 0f, -1.50f);
        deskGroup.transform.rotation = Quaternion.Euler(0f, -25f, 0f);

        CreatePrimitiveLocal(PrimitiveType.Cube, "Chart Work Desk Top", new Vector3(0f, 0.74f, 0f), new Vector3(1.75f, 0.08f, 1.05f), palette.WoodDark, deskGroup.transform);
        Vector3[] legOffsets = new Vector3[]
        {
            new Vector3(-0.78f, 0.36f, -0.44f),
            new Vector3(0.78f, 0.36f, -0.44f),
            new Vector3(-0.78f, 0.36f, 0.44f),
            new Vector3(0.78f, 0.36f, 0.44f)
        };
        for (int i = 0; i < legOffsets.Length; i++)
        {
            CreatePrimitiveLocal(PrimitiveType.Cube, "Desk Leg " + (i + 1), legOffsets[i], new Vector3(0.09f, 0.72f, 0.09f), palette.WoodDark, deskGroup.transform);
        }

        // Sea Map
        GameObject seaMap = CreatePrimitiveLocal(PrimitiveType.Cube, "Sea Map", new Vector3(-0.08f, 0.79f, -0.02f), new Vector3(0.95f, 0.015f, 0.65f), palette.SeaMap, deskGroup.transform);
        seaMap.transform.localRotation = Quaternion.Euler(0f, 6f, 0f);

        // Open Log Book
        GameObject logCover = CreatePrimitiveLocal(PrimitiveType.Cube, "Log Book Cover", new Vector3(0.56f, 0.80f, 0.12f), new Vector3(0.46f, 0.025f, 0.36f), palette.BrickOld, deskGroup.transform);
        logCover.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
        GameObject logPageL = CreatePrimitiveLocal(PrimitiveType.Cube, "Log Book Page Left", new Vector3(-0.10f, 0.02f, 0f), new Vector3(0.20f, 0.015f, 0.32f), palette.PaperWhite, logCover.transform);
        logPageL.transform.localRotation = Quaternion.Euler(0f, 0f, 5f);
        GameObject logPageR = CreatePrimitiveLocal(PrimitiveType.Cube, "Log Book Page Right", new Vector3(0.10f, 0.02f, 0f), new Vector3(0.20f, 0.015f, 0.32f), palette.PaperWhite, logCover.transform);
        logPageR.transform.localRotation = Quaternion.Euler(0f, 0f, -5f);

        // Ignition Lantern Pickup
        GameObject lanternGroup = new GameObject("IgnitionLantern");
        lanternGroup.transform.SetParent(deskGroup.transform, false);
        lanternGroup.transform.localPosition = new Vector3(-0.62f, 0.78f, 0.20f);
        CreatePrimitiveLocal(PrimitiveType.Cylinder, "Lantern Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.22f, 0.03f, 0.22f), palette.Brass, lanternGroup.transform);
        GameObject lanternGlass = CreatePrimitiveLocal(PrimitiveType.Cylinder, "Lantern Glass", new Vector3(0f, 0.14f, 0f), new Vector3(0.16f, 0.09f, 0.16f), palette.GlassWindow, lanternGroup.transform);
        RemoveCollider(lanternGlass);
        GameObject lanternCore = CreatePrimitiveLocal(PrimitiveType.Sphere, "Ignition Lantern Core", new Vector3(0f, 0.14f, 0f), new Vector3(0.12f, 0.12f, 0.12f), palette.LensCore, lanternGroup.transform);
        CreatePrimitiveLocal(PrimitiveType.Cylinder, "Lantern Cap", new Vector3(0f, 0.25f, 0f), new Vector3(0.20f, 0.025f, 0.20f), palette.Brass, lanternGroup.transform);
        AddGazeInteractable(lanternCore, 1.5f, progressImage);

        // 6. Rope Coils
        GameObject ropeGroup = new GameObject("RopeCoils_Group");
        ropeGroup.transform.SetParent(envRoot.transform, false);
        ropeGroup.transform.position = new Vector3(2.40f, 0f, 1.45f);
        for (int i = 0; i < 4; i++)
        {
            float scaleXZ = 0.52f - i * 0.04f;
            CreatePrimitiveLocal(PrimitiveType.Cylinder, "Rope Coil Ring " + (i + 1), new Vector3(0f, 0.04f + i * 0.075f, 0f), new Vector3(scaleXZ, 0.038f, scaleXZ), palette.Rope, ropeGroup.transform);
        }
        for (int i = 0; i < 2; i++)
        {
            CreatePrimitiveLocal(PrimitiveType.Cylinder, "Rope Coil Side " + (i + 1), new Vector3(-0.36f, 0.04f + i * 0.075f, 0.35f), new Vector3(0.38f - i * 0.04f, 0.038f, 0.38f - i * 0.04f), palette.Rope, ropeGroup.transform);
        }

        // 7. Three Window Direction Markers (Left, Center, Right)
        GameObject markerGroup = new GameObject("Window_DirectionMarkers");
        markerGroup.transform.SetParent(envRoot.transform, false);

        string[] markerNames = new string[] { "DirectionMarker_Left", "DirectionMarker_Center", "DirectionMarker_Right" };
        float[] markerAngles = new float[] { -35f, 0f, 35f };
        for (int i = 0; i < 3; i++)
        {
            float rad = markerAngles[i] * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * 3.18f, 2.15f, Mathf.Cos(rad) * 3.18f);
            GameObject markerBracket = CreatePrimitive(PrimitiveType.Cube, markerNames[i] + "_Bracket", pos + new Vector3(Mathf.Sin(rad) * 0.14f, 0f, Mathf.Cos(rad) * 0.14f), new Vector3(0.14f, 0.14f, 0.20f), palette.CastIron, markerGroup.transform);
            markerBracket.transform.rotation = Quaternion.Euler(0f, markerAngles[i], 0f);
            RemoveCollider(markerBracket);

            GameObject markerOrb = CreatePrimitive(PrimitiveType.Sphere, markerNames[i], pos, new Vector3(0.20f, 0.20f, 0.20f), palette.IndicatorGold, markerGroup.transform);
            AddGazeInteractable(markerOrb, 1.4f, progressImage);
        }

        // 8. Brass Safety Bell Lever
        GameObject bellGroup = new GameObject("BrassSafetyBellLever");
        bellGroup.transform.SetParent(envRoot.transform, false);
        bellGroup.transform.position = new Vector3(2.65f, 0f, 0.85f);
        bellGroup.transform.rotation = Quaternion.Euler(0f, -65f, 0f);

        CreatePrimitiveLocal(PrimitiveType.Cylinder, "Bell Stand Post", new Vector3(0f, 0.55f, 0f), new Vector3(0.08f, 0.55f, 0.08f), palette.CastIron, bellGroup.transform);
        CreatePrimitiveLocal(PrimitiveType.Cube, "Bell Cross Bracket", new Vector3(0f, 1.10f, 0.08f), new Vector3(0.22f, 0.08f, 0.30f), palette.CastIron, bellGroup.transform);
        CreatePrimitiveLocal(PrimitiveType.Sphere, "Brass Safety Bell Dome", new Vector3(0f, 1.25f, 0.12f), new Vector3(0.26f, 0.32f, 0.26f), palette.Brass, bellGroup.transform);
        GameObject leverHandle = CreatePrimitiveLocal(PrimitiveType.Cylinder, "Brass Bell Lever Handle", new Vector3(0f, 1.02f, -0.10f), new Vector3(0.06f, 0.22f, 0.06f), palette.Brass, bellGroup.transform);
        leverHandle.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
        AddGazeInteractable(leverHandle, 1.5f, progressImage);

        // 9. Outdoor Night Ocean, Moon & Distant Ship Silhouette with Red & Yellow Lights
        GameObject exteriorGroup = new GameObject("Outdoor_OceanAndShip");
        exteriorGroup.transform.SetParent(envRoot.transform, false);

        GameObject ocean = CreatePrimitive(PrimitiveType.Cube, "Distant Ocean", new Vector3(0f, -1.25f, 0f), new Vector3(180f, 0.2f, 180f), palette.SeaNight, exteriorGroup.transform);
        RemoveCollider(ocean);

        GameObject moon = CreatePrimitive(PrimitiveType.Sphere, "Moon", new Vector3(-18f, 14f, 36f), new Vector3(4.2f, 4.2f, 4.2f), palette.LensCore, exteriorGroup.transform);
        RemoveCollider(moon);

        GameObject ship = new GameObject("Distant Ship Silhouette");
        ship.transform.SetParent(exteriorGroup.transform, false);
        ship.transform.position = new Vector3(0f, -0.55f, 26f);

        GameObject hull = CreatePrimitiveLocal(PrimitiveType.Cube, "Ship Hull", new Vector3(0f, 0.30f, 0f), new Vector3(5.2f, 0.75f, 1.35f), palette.ShipSilhouette, ship.transform);
        RemoveCollider(hull);
        GameObject cabin = CreatePrimitiveLocal(PrimitiveType.Cube, "Ship Cabin", new Vector3(-0.35f, 0.88f, 0f), new Vector3(1.6f, 0.55f, 1.0f), palette.ShipSilhouette, ship.transform);
        RemoveCollider(cabin);
        GameObject mast = CreatePrimitiveLocal(PrimitiveType.Cube, "Ship Mast", new Vector3(0.45f, 1.95f, 0f), new Vector3(0.14f, 3.2f, 0.14f), palette.ShipSilhouette, ship.transform);
        RemoveCollider(mast);

        // 2 small lights (Red and Yellow)
        GameObject redLightSphere = CreatePrimitiveLocal(PrimitiveType.Sphere, "Ship Light Red", new Vector3(-2.15f, 0.92f, 0f), new Vector3(0.28f, 0.28f, 0.28f), palette.IndicatorRed, ship.transform);
        RemoveCollider(redLightSphere);
        GameObject yellowLightSphere = CreatePrimitiveLocal(PrimitiveType.Sphere, "Ship Light Yellow", new Vector3(2.15f, 0.92f, 0f), new Vector3(0.28f, 0.28f, 0.28f), palette.IndicatorYellow, ship.transform);
        RemoveCollider(yellowLightSphere);
    }

    private static void SetupLightingAndAtmosphere()
    {
        GameObject moonLightGo = new GameObject("Moon Directional");
        moonLightGo.transform.position = new Vector3(0f, 10f, 0f);
        moonLightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        Light moonLight = moonLightGo.AddComponent<Light>();
        moonLight.type = LightType.Directional;
        moonLight.color = new Color(0.36f, 0.50f, 0.82f, 1f);
        moonLight.intensity = 0.65f;

        CreatePointLight("Warm Oil Lamp", new Vector3(1.75f, 1.30f, -1.40f), new Color(1f, 0.54f, 0.18f, 1f), 2.1f, 7f);
        CreatePointLight("Lantern Fill", new Vector3(0f, 2.75f, 0f), new Color(1f, 0.72f, 0.35f, 1f), 1.1f, 7.5f);

        RenderSettings.ambientLight = new Color(0.12f, 0.15f, 0.23f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.08f, 1f);
        RenderSettings.fogDensity = 0.011f;
    }

    private static void CreatePointLight(string name, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.position = pos;
        Light lightComp = go.AddComponent<Light>();
        lightComp.type = LightType.Point;
        lightComp.color = color;
        lightComp.intensity = intensity;
        lightComp.range = range;
    }

    private static MaterialPalette BuildOrLoadPalette()
    {
        Texture2D woodTex = CreateOrLoadTexture("T_WoodPlanks", 256, 256, GenerateWoodPlankPixel, false);
        Texture2D brickTex = CreateOrLoadTexture("T_OldBrick", 256, 256, GenerateBrickPixel, false);
        Texture2D mapTex = CreateOrLoadTexture("T_SeaMap", 256, 256, GenerateSeaMapPixel, false);
        Sprite ringSprite = CreateOrLoadSprite("T_GazeRing", 256, 256, GenerateGazeRingPixel);

        MaterialPalette p = new MaterialPalette();
        p.WoodDark = CreateOrLoadMaterial("M_Wood_Dark", new Color(0.24f, 0.16f, 0.11f, 1f), 0f, 0.22f, woodTex, new Vector2(4f, 4f), false, null);
        p.BrickOld = CreateOrLoadMaterial("M_Brick_Old", new Color(0.36f, 0.34f, 0.35f, 1f), 0f, 0.15f, brickTex, new Vector2(1.5f, 1.5f), false, null);
        p.CastIron = CreateOrLoadMaterial("M_CastIron", new Color(0.14f, 0.16f, 0.19f, 1f), 0.72f, 0.42f, null, Vector2.one, false, null);
        p.Brass = CreateOrLoadMaterial("M_Brass", new Color(0.75f, 0.52f, 0.18f, 1f), 0.78f, 0.55f, null, Vector2.one, false, null);
        p.GlassWindow = CreateOrLoadMaterial("M_Glass_Window", new Color(0.30f, 0.52f, 0.72f, 0.20f), 0.10f, 0.85f, null, Vector2.one, true, null);
        p.FresnelGlass = CreateOrLoadMaterial("M_Fresnel_Glass", new Color(0.55f, 0.82f, 0.95f, 0.55f), 0.15f, 0.92f, null, Vector2.one, true, new Color(0.18f, 0.24f, 0.28f, 1f));
        p.LensCore = CreateOrLoadMaterial("M_Lens_Core", new Color(1f, 0.80f, 0.30f, 1f), 0.10f, 0.65f, null, Vector2.one, false, new Color(1f, 0.68f, 0.18f, 1f));
        p.SeaNight = CreateOrLoadMaterial("M_Sea_Night", new Color(0.015f, 0.055f, 0.12f, 1f), 0.15f, 0.65f, null, Vector2.one, false, null);
        p.IndicatorRed = CreateOrLoadMaterial("M_Indicator_Red", new Color(0.92f, 0.12f, 0.10f, 1f), 0f, 0.50f, null, Vector2.one, false, new Color(0.85f, 0.08f, 0.05f, 1f));
        p.IndicatorYellow = CreateOrLoadMaterial("M_Indicator_Yellow", new Color(1f, 0.85f, 0.18f, 1f), 0f, 0.50f, null, Vector2.one, false, new Color(0.95f, 0.72f, 0.10f, 1f));
        p.IndicatorGold = CreateOrLoadMaterial("M_Indicator_Gold", new Color(1f, 0.75f, 0.22f, 1f), 0.2f, 0.55f, null, Vector2.one, false, new Color(0.65f, 0.42f, 0.08f, 1f));
        p.Rope = CreateOrLoadMaterial("M_Rope", new Color(0.55f, 0.44f, 0.26f, 1f), 0f, 0.15f, null, Vector2.one, false, null);
        p.SeaMap = CreateOrLoadMaterial("M_Sea_Map", Color.white, 0f, 0.18f, mapTex, Vector2.one, false, null);
        p.PaperWhite = CreateOrLoadMaterial("M_Paper_White", new Color(0.86f, 0.82f, 0.72f, 1f), 0f, 0.12f, null, Vector2.one, false, null);
        p.ShipSilhouette = CreateOrLoadMaterial("M_Ship_Silhouette", new Color(0.05f, 0.06f, 0.08f, 1f), 0.1f, 0.2f, null, Vector2.one, false, null);
        p.GazeRingSprite = ringSprite;

        return p;
    }

    private static Texture2D CreateOrLoadTexture(string name, int width, int height, Func<int, int, int, int, Color> sampler, bool alphaTransparency)
    {
        string path = MaterialsFolder + "/" + name + ".png";
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = sampler(x, y, width, height);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        byte[] pngBytes = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        File.WriteAllBytes(path, pngBytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = alphaTransparency;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite CreateOrLoadSprite(string name, int width, int height, Func<int, int, int, int, Color> sampler)
    {
        string path = MaterialsFolder + "/" + name + ".png";
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = sampler(x, y, width, height);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        byte[] pngBytes = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        File.WriteAllBytes(path, pngBytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Material CreateOrLoadMaterial(
        string name,
        Color color,
        float metallic,
        float smoothness,
        Texture2D mainTex,
        Vector2 texScale,
        bool transparent,
        Color? emission)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);
        if (isNew)
        {
            mat = new Material(Shader.Find("Standard"));
            mat.name = name;
        }

        mat.shader = Shader.Find("Standard");
        mat.SetColor("_Color", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Glossiness", smoothness);

        if (mainTex != null)
        {
            mat.SetTexture("_MainTex", mainTex);
            mat.mainTextureScale = texScale;
        }

        if (transparent)
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Mode", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = -1;
        }

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        if (isNew)
        {
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static Color GenerateWoodPlankPixel(int x, int y, int width, int height)
    {
        int plankWidth = width / 6;
        int plankIdx = x / plankWidth;
        bool seamX = (x % plankWidth) < 2;
        bool seamY = ((y + plankIdx * 53) % (height / 2)) < 2;
        if (seamX || seamY)
        {
            return new Color(0.08f, 0.05f, 0.03f, 1f);
        }

        float grain = Mathf.Sin(x * 0.35f + Mathf.Sin(y * 0.08f) * 2.5f) * 0.06f;
        float shade = ((plankIdx % 3) - 1) * 0.04f;
        return new Color(
            Mathf.Clamp01(0.44f + grain + shade),
            Mathf.Clamp01(0.30f + grain * 0.7f + shade),
            Mathf.Clamp01(0.20f + grain * 0.5f + shade),
            1f);
    }

    private static Color GenerateBrickPixel(int x, int y, int width, int height)
    {
        int rowHeight = height / 8;
        int row = y / rowHeight;
        int brickWidth = width / 4;
        int shiftedX = (x + (row % 2) * (brickWidth / 2)) % width;
        int col = shiftedX / brickWidth;

        bool mortarY = (y % rowHeight) < 3;
        bool mortarX = (shiftedX % brickWidth) < 3;
        if (mortarX || mortarY)
        {
            return new Color(0.18f, 0.19f, 0.21f, 1f);
        }

        float hash = Mathf.Abs(Mathf.Sin((row * 17 + col * 31) * 12.9898f) * 43758.5453f) % 1f;
        float grit = Mathf.Sin(x * 0.45f) * Mathf.Cos(y * 0.45f) * 0.03f;
        return new Color(
            Mathf.Clamp01(0.42f + (hash - 0.5f) * 0.14f + grit),
            Mathf.Clamp01(0.36f + (hash - 0.5f) * 0.10f + grit),
            Mathf.Clamp01(0.34f + (hash - 0.5f) * 0.08f + grit),
            1f);
    }

    private static Color GenerateSeaMapPixel(int x, int y, int width, int height)
    {
        Color paper = new Color(0.82f, 0.74f, 0.56f, 1f);
        if (x < 6 || x >= width - 6 || y < 6 || y >= height - 6)
        {
            return new Color(0.28f, 0.20f, 0.12f, 1f);
        }

        if ((x % 32 == 0) || (y % 32 == 0))
        {
            return new Color(0.55f, 0.48f, 0.36f, 1f);
        }

        float dx = x - width * 0.65f;
        float dy = y - height * 0.55f;
        float dist = Mathf.Sqrt(dx * dx + dy * dy);
        if (Mathf.Abs(dist - 42f) < 2f || (dist < 18f && (Mathf.Abs(dx) < 2f || Mathf.Abs(dy) < 2f)))
        {
            return new Color(0.45f, 0.18f, 0.14f, 1f);
        }

        return paper;
    }

    private static Color GenerateGazeRingPixel(int x, int y, int width, int height)
    {
        float nx = (x + 0.5f) / width * 2f - 1f;
        float ny = (y + 0.5f) / height * 2f - 1f;
        float r = Mathf.Sqrt(nx * nx + ny * ny);

        const float inner = 0.68f;
        const float outer = 0.92f;
        const float feather = 0.03f;

        float alphaInner = Mathf.SmoothStep(inner - feather, inner + feather, r);
        float alphaOuter = 1f - Mathf.SmoothStep(outer - feather, outer + feather, r);
        float alpha = Mathf.Clamp01(alphaInner * alphaOuter);

        return new Color(1f, 1f, 1f, alpha);
    }

    private static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 worldPos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = worldPos;
        go.transform.localScale = scale;
        if (parent != null)
        {
            go.transform.SetParent(parent, true);
        }
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }
        return go;
    }

    private static GameObject CreatePrimitiveLocal(PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
        }
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }
        return go;
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            UnityEngine.Object.DestroyImmediate(col);
        }
    }

    private static GazeOfTheKeeper.GazeInteractable AddGazeInteractable(GameObject go, float duration, Image progressImage)
    {
        GazeOfTheKeeper.GazeInteractable gaze = go.AddComponent<GazeOfTheKeeper.GazeInteractable>();
        gaze.gazeDuration = duration;
        gaze.interactable = true;
        gaze.progressImage = progressImage;
        if (gaze.onGazeComplete == null)
        {
            gaze.onGazeComplete = new UnityEvent();
        }
        return gaze;
    }

    private static void AddVoidPersistentListenerSerialized(UnityEngine.Object ownerComponent, string eventPropertyName, UnityEngine.Object targetObject, string methodName)
    {
        if (ownerComponent == null || targetObject == null || string.IsNullOrEmpty(eventPropertyName) || string.IsNullOrEmpty(methodName))
        {
            return;
        }

        SerializedObject so = new SerializedObject(ownerComponent);
        so.Update();

        SerializedProperty callsProp = so.FindProperty(eventPropertyName + ".m_PersistentCalls.m_Calls");
        if (callsProp == null || !callsProp.isArray)
        {
            Debug.LogWarning("[VRSceneBuilder] Could not find persistent calls property '" + eventPropertyName + "' on " + ownerComponent.name);
            return;
        }

        int newIndex = callsProp.arraySize;
        callsProp.InsertArrayElementAtIndex(newIndex);
        SerializedProperty callProp = callsProp.GetArrayElementAtIndex(newIndex);

        SerializedProperty targetProp = callProp.FindPropertyRelative("m_Target");
        if (targetProp != null)
        {
            targetProp.objectReferenceValue = targetObject;
        }

        SerializedProperty methodProp = callProp.FindPropertyRelative("m_MethodName");
        if (methodProp != null)
        {
            methodProp.stringValue = methodName;
        }

        SerializedProperty modeProp = callProp.FindPropertyRelative("m_Mode");
        if (modeProp != null)
        {
            modeProp.enumValueIndex = (int)PersistentListenerMode.Void;
        }

        SerializedProperty callStateProp = callProp.FindPropertyRelative("m_CallState");
        if (callStateProp != null)
        {
            callStateProp.enumValueIndex = (int)UnityEventCallState.RuntimeOnly;
        }

        SerializedProperty argsProp = callProp.FindPropertyRelative("m_Arguments");
        if (argsProp != null)
        {
            SerializedProperty objArgProp = argsProp.FindPropertyRelative("m_ObjectArgument");
            if (objArgProp != null) objArgProp.objectReferenceValue = null;

            SerializedProperty objTypeProp = argsProp.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName");
            if (objTypeProp != null) objTypeProp.stringValue = typeof(UnityEngine.Object).AssemblyQualifiedName;

            SerializedProperty intArgProp = argsProp.FindPropertyRelative("m_IntArgument");
            if (intArgProp != null) intArgProp.intValue = 0;

            SerializedProperty floatArgProp = argsProp.FindPropertyRelative("m_FloatArgument");
            if (floatArgProp != null) floatArgProp.floatValue = 0f;

            SerializedProperty strArgProp = argsProp.FindPropertyRelative("m_StringArgument");
            if (strArgProp != null) strArgProp.stringValue = string.Empty;

            SerializedProperty boolArgProp = argsProp.FindPropertyRelative("m_BoolArgument");
            if (boolArgProp != null) boolArgProp.boolValue = false;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ownerComponent);
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
        {
            return;
        }

        string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string folderName = Path.GetFileName(assetPath);
        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
