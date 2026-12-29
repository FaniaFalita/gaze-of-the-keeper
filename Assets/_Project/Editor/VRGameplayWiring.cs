using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Idempotent editor script to wire GazeInteractable components, 4 glowing WaypointTeleport pads,
/// yellow spotlight cone, persisted WAV audio clips, Mission Complete World Space Canvas,
/// and LighthouseGameManager references.
/// Menu: Tools/TugasVR/2. Pasang Gameplay &amp; Waypoint
/// </summary>
public static class VRGameplayWiring
{
    private const string MaterialsFolder = "Assets/_Project/Materials";
    private const string AudioFolder = "Assets/_Project/Audio";

    private static readonly string[] ManagedGameplayRoots = new string[]
    {
        "GAMEPLAY_Waypoints",
        "LighthouseGameManager",
        "MissionCompleteCanvas",
        "MissionAudio_Group"
    };

    [MenuItem("Tools/TugasVR/2. Pasang Gameplay & Waypoint")]
    public static void SetupGameplayAndWaypoints()
    {
        GameObject playerRig = GameObject.Find("PlayerRig");
        GameObject envRoot = GameObject.Find("ENVIRONMENT_LanternRoom");
        if (playerRig == null || envRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Prerequisite Missing",
                "PlayerRig or ENVIRONMENT_LanternRoom not found.\nPlease run 'Tools -> TugasVR -> 1. Build VR Setup & Lantern Room' first.",
                "OK");
            return;
        }

        Camera mainCam = FindMainCamera(playerRig);
        if (mainCam == null)
        {
            Debug.LogError("[VRGameplayWiring] Main Camera not found under PlayerRig.");
            return;
        }

        EnsureStandingPlayerHeight(playerRig, mainCam);

        EnsureFolder("Assets/_Project");
        EnsureFolder(MaterialsFolder);
        EnsureFolder(AudioFolder);

        CleanupPreviousGameplayObjects(envRoot);

        // 1. Persisted materials, cone mesh, and WAV audio clips (Rule 5)
        Material waypointGlowMat = CreateOrLoadEmissiveMaterial("M_Waypoint_Glow", new Color(0.20f, 0.78f, 0.95f, 0.45f), new Color(0.18f, 0.72f, 0.95f, 1f), true);
        Material waypointRingMat = CreateOrLoadEmissiveMaterial("M_Waypoint_Ring", new Color(1f, 0.80f, 0.30f, 0.85f), new Color(1f, 0.76f, 0.25f, 1f), true);
        Material beamMat = CreateOrLoadEmissiveMaterial("M_Lighthouse_Beam", new Color(1f, 0.88f, 0.35f, 0.22f), new Color(1f, 0.84f, 0.28f, 1f), true);
        Material greenMat = CreateOrLoadEmissiveMaterial("M_Indicator_Green", new Color(0.12f, 0.92f, 0.30f, 1f), new Color(0.12f, 0.90f, 0.28f, 1f), false);
        Mesh coneMesh = CreateOrLoadBeamConeMesh("LighthouseBeamCone", 28f, 3.2f, 24);

        AudioClip bellClip = CreateOrLoadWavClip("BellLong", 2.8f, GenerateBellSample);
        AudioClip hornClip = CreateOrLoadWavClip("ShipHorn", 2.2f, GenerateShipHornSample);
        AudioClip teleportClip = CreateOrLoadWavClip("TeleportWhoosh", 0.35f, GenerateTeleportSample);
        AudioClip completeClip = CreateOrLoadWavClip("GazeComplete", 0.25f, GenerateChimeSample);

        // 2. Audio sources container
        GameObject audioGroup = new GameObject("MissionAudio_Group");
        AudioSource bellAudio = CreateAudioSource(audioGroup.transform, "MissionAudio_Bell", bellClip, 0.85f);
        AudioSource hornAudio = CreateAudioSource(audioGroup.transform, "MissionAudio_ShipHorn", hornClip, 0.75f);
        AudioSource teleportAudio = CreateAudioSource(audioGroup.transform, "MissionAudio_Teleport", teleportClip, 0.45f);
        AudioSource gazeChimeAudio = CreateAudioSource(audioGroup.transform, "MissionAudio_GazeComplete", completeClip, 0.35f);

        // 3. Locate FadeOverlay and GazeLoaderUI
        Image fadeOverlay = FindFadeOverlayImage(mainCam.transform);
        GazeLoaderUI gazeLoader = UnityEngine.Object.FindObjectOfType<GazeLoaderUI>();
        Image fallbackProgress = gazeLoader != null ? gazeLoader.RadialProgressImage : null;

        // Upgrade RecenterButton on FloorCanvas if it had legacy GazeInteractable
        UpgradeRecenterButton(playerRig, fallbackProgress);

        // 4. Locate & configure mission props in ENVIRONMENT_LanternRoom
        GazeOfTheKeeper.GazeInteractable[] fuseSwitches = new GazeOfTheKeeper.GazeInteractable[3];
        Renderer[] fuseIndicators = new Renderer[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject swObj = FindChildByName(envRoot.transform, "Fuse Switch " + (i + 1));
            if (swObj != null)
            {
                fuseSwitches[i] = EnsureGazeInteractable(swObj, 1.5f, new Color(1f, 0.65f, 0.18f, 1f), fallbackProgress, gazeChimeAudio);
            }

            GameObject indObj = FindChildByName(envRoot.transform, "Fuse Indicator " + (i + 1));
            if (indObj != null)
            {
                fuseIndicators[i] = indObj.GetComponent<Renderer>();
            }
        }

        GameObject lanternCoreObj = FindChildByName(envRoot.transform, "Ignition Lantern Core");
        GameObject carriedLanternObj = FindChildByName(envRoot.transform, "IgnitionLantern");
        GazeOfTheKeeper.GazeInteractable lanternPickup = lanternCoreObj != null
            ? EnsureGazeInteractable(lanternCoreObj, 1.5f, new Color(1f, 0.78f, 0.25f, 1f), fallbackProgress, gazeChimeAudio)
            : null;

        if (carriedLanternObj != null)
        {
            Light carriedLight = carriedLanternObj.GetComponentInChildren<Light>();
            if (carriedLight == null)
            {
                GameObject lightGo = new GameObject("CarriedLantern_PointLight");
                lightGo.transform.SetParent(carriedLanternObj.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                carriedLight = lightGo.AddComponent<Light>();
                carriedLight.type = LightType.Point;
                carriedLight.color = new Color(1f, 0.68f, 0.25f, 1f);
                carriedLight.intensity = 1.2f;
                carriedLight.range = 4.5f;
            }
        }

        GameObject lensCoreObj = FindChildByName(envRoot.transform, "Lighthouse Lens Core");
        GazeOfTheKeeper.GazeInteractable lensCore = lensCoreObj != null
            ? EnsureGazeInteractable(lensCoreObj, 2.0f, new Color(1f, 0.85f, 0.30f, 1f), fallbackProgress, gazeChimeAudio)
            : null;

        // Yellow spotlight cone anchored at Lighthouse Lens Core
        Transform beamTransform = BuildLighthouseBeamCone(envRoot.transform, lensCoreObj, coneMesh, beamMat);

        string[] markerNames = new string[] { "DirectionMarker_Left", "DirectionMarker_Center", "DirectionMarker_Right" };
        GazeOfTheKeeper.GazeInteractable[] directionMarkers = new GazeOfTheKeeper.GazeInteractable[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject markerObj = FindChildByName(envRoot.transform, markerNames[i]);
            if (markerObj != null)
            {
                directionMarkers[i] = EnsureGazeInteractable(markerObj, 1.5f, new Color(1f, 0.82f, 0.22f, 1f), fallbackProgress, gazeChimeAudio);
            }
        }

        GameObject bellHandleObj = FindChildByName(envRoot.transform, "Brass Bell Lever Handle");
        GameObject bellDomeObj = FindChildByName(envRoot.transform, "Brass Safety Bell Dome");
        GazeOfTheKeeper.GazeInteractable bellLever = bellHandleObj != null
            ? EnsureGazeInteractable(bellHandleObj, 1.5f, new Color(1f, 0.78f, 0.25f, 1f), fallbackProgress, gazeChimeAudio)
            : null;

        GameObject shipObj = FindChildByName(envRoot.transform, "Distant Ship Silhouette");

        Light[] roomLights = FindRoomLights();

        // 5. Build 4 glowing WaypointTeleport pads on the floor
        GazeOfTheKeeper.WaypointTeleport[] waypoints = BuildWaypoints(playerRig.transform, fadeOverlay, waypointGlowMat, waypointRingMat, fallbackProgress, teleportAudio);

        // 6. Create LighthouseGameManager & MissionCompleteCanvas (World Space, Default layer)
        GameObject managerGo = new GameObject("LighthouseGameManager");
        GazeOfTheKeeper.LighthouseGameManager manager = managerGo.AddComponent<GazeOfTheKeeper.LighthouseGameManager>();

        GameObject missionCompleteCanvas = BuildMissionCompleteCanvas(mainCam, manager, fallbackProgress, gazeChimeAudio);

        // 7. Wire all LighthouseGameManager references
        manager.waypoints = waypoints;
        manager.fuseSwitches = fuseSwitches;
        manager.fuseIndicators = fuseIndicators;
        manager.greenIndicatorMaterial = greenMat;
        manager.roomLights = roomLights;
        manager.lanternPickup = lanternPickup;
        manager.carriedLantern = carriedLanternObj != null ? carriedLanternObj.transform : null;
        manager.mainCameraTransform = mainCam.transform;
        manager.lensCore = lensCore;
        manager.lighthouseBeam = beamTransform;
        manager.directionMarkers = directionMarkers;
        manager.shipTarget = shipObj != null ? shipObj.transform : null;
        manager.bellLever = bellLever;
        manager.bellDome = bellDomeObj != null ? bellDomeObj.transform : null;
        manager.bellAudio = bellAudio;
        manager.shipHornAudio = hornAudio;
        manager.missionCompletePanel = missionCompleteCanvas;

        EditorUtility.SetDirty(manager);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
            EnsureSceneInBuildSettings(activeScene.path);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[VRGameplayWiring] Gameplay, 4 WaypointTeleports, audio WAVs, and MissionCompleteCanvas wired successfully.");
    }

    private static void CleanupPreviousGameplayObjects(GameObject envRoot)
    {
        for (int i = 0; i < ManagedGameplayRoots.Length; i++)
        {
            DestroyAllRootByName(ManagedGameplayRoots[i]);
        }

        GazeOfTheKeeper.LighthouseGameManager[] managers = UnityEngine.Object.FindObjectsOfType<GazeOfTheKeeper.LighthouseGameManager>();
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(managers[i].gameObject);
            }
        }

        GazeOfTheKeeper.WaypointTeleport[] oldWaypoints = UnityEngine.Object.FindObjectsOfType<GazeOfTheKeeper.WaypointTeleport>();
        for (int i = 0; i < oldWaypoints.Length; i++)
        {
            if (oldWaypoints[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(oldWaypoints[i].gameObject);
            }
        }

        if (envRoot != null)
        {
            GameObject oldBeam = FindChildByName(envRoot.transform, "LighthouseBeamCone");
            if (oldBeam != null)
            {
                UnityEngine.Object.DestroyImmediate(oldBeam);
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

    private static GazeOfTheKeeper.WaypointTeleport[] BuildWaypoints(
        Transform playerRig,
        Image fadeOverlay,
        Material glowMat,
        Material ringMat,
        Image fallbackProgress,
        AudioSource teleportAudio)
    {
        GameObject root = new GameObject("GAMEPLAY_Waypoints");

        string[] names = new string[]
        {
            "Waypoint_1_FusePanel",
            "Waypoint_2_ChartDesk",
            "Waypoint_3_LensTable",
            "Waypoint_4_WindowBell"
        };

        Vector3[] positions = new Vector3[]
        {
            new Vector3(-2.05f, 0.02f, 0.0f),
            new Vector3(1.10f, 0.02f, -1.00f),
            new Vector3(-1.45f, 0.02f, 0.35f),
            new Vector3(1.65f, 0.02f, 1.45f)
        };

        GazeOfTheKeeper.WaypointTeleport[] result = new GazeOfTheKeeper.WaypointTeleport[4];

        for (int i = 0; i < 4; i++)
        {
            GameObject wpGo = new GameObject(names[i]);
            wpGo.layer = 0;
            wpGo.transform.SetParent(root.transform, false);
            wpGo.transform.position = positions[i];

            GameObject visualRoot = new GameObject("Visual");
            visualRoot.layer = 0;
            visualRoot.transform.SetParent(wpGo.transform, false);

            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "GlowDisc";
            disc.layer = 0;
            disc.transform.SetParent(visualRoot.transform, false);
            disc.transform.localPosition = Vector3.zero;
            disc.transform.localScale = new Vector3(0.92f, 0.015f, 0.92f);
            disc.GetComponent<Renderer>().sharedMaterial = glowMat;
            UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());

            GameObject outerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerRing.name = "OuterRing";
            outerRing.layer = 0;
            outerRing.transform.SetParent(visualRoot.transform, false);
            outerRing.transform.localPosition = new Vector3(0f, -0.004f, 0f);
            outerRing.transform.localScale = new Vector3(1.04f, 0.010f, 1.04f);
            outerRing.GetComponent<Renderer>().sharedMaterial = ringMat;
            UnityEngine.Object.DestroyImmediate(outerRing.GetComponent<Collider>());

            BoxCollider col = wpGo.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.size = new Vector3(1.05f, 0.30f, 1.05f);
            col.center = new Vector3(0f, 0.16f, 0f);

            GazeOfTheKeeper.GazeInteractable gaze = EnsureGazeInteractable(wpGo, 1.2f, new Color(0.25f, 0.88f, 1f, 1f), fallbackProgress, null);
            gaze.pulseRenderers = new Renderer[] { disc.GetComponent<Renderer>(), outerRing.GetComponent<Renderer>() };

            GazeOfTheKeeper.WaypointTeleport wp = wpGo.AddComponent<GazeOfTheKeeper.WaypointTeleport>();
            wp.playerRig = playerRig;
            wp.fadeOverlayImage = fadeOverlay;
            wp.teleportDestination = wpGo.transform;
            wp.visualRoot = visualRoot;
            wp.teleportAudio = teleportAudio;
            wp.gazeDuration = 1.2f;
            wp.fadeDuration = 0.2f;
            wp.stageUnlocked = (i == 0);

            result[i] = wp;
        }

        return result;
    }

    private static Transform BuildLighthouseBeamCone(Transform envRoot, GameObject lensCoreObj, Mesh coneMesh, Material beamMat)
    {
        Transform centerParent = FindChildByName(envRoot, "Central_FresnelMechanicTable") != null
            ? FindChildByName(envRoot, "Central_FresnelMechanicTable").transform
            : envRoot;

        GameObject beamGo = new GameObject("LighthouseBeamCone");
        beamGo.transform.SetParent(centerParent, true);
        beamGo.transform.position = lensCoreObj != null ? lensCoreObj.transform.position : new Vector3(0f, 1.38f, 0f);
        beamGo.transform.rotation = Quaternion.identity;

        MeshFilter mf = beamGo.AddComponent<MeshFilter>();
        mf.sharedMesh = coneMesh;

        MeshRenderer mr = beamGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = beamMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        GameObject spotGo = new GameObject("LighthouseSpotLight");
        spotGo.transform.SetParent(beamGo.transform, false);
        spotGo.transform.localPosition = Vector3.zero;
        spotGo.transform.localRotation = Quaternion.identity;

        Light spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.88f, 0.35f, 1f);
        spot.range = 42f;
        spot.spotAngle = 38f;
        spot.intensity = 3.8f;

        beamGo.SetActive(false);
        return beamGo.transform;
    }

    private static GameObject BuildMissionCompleteCanvas(
        Camera mainCam,
        GazeOfTheKeeper.LighthouseGameManager manager,
        Image fallbackProgress,
        AudioSource completeAudio)
    {
        int defaultLayer = 0;

        GameObject canvasGo = new GameObject("MissionCompleteCanvas");
        canvasGo.layer = defaultLayer;

        Vector3 canvasPos = new Vector3(1.25f, 1.78f, 2.35f);
        Vector3 viewerPos = new Vector3(1.65f, 1.65f, 1.45f);
        canvasGo.transform.position = canvasPos;
        canvasGo.transform.rotation = Quaternion.LookRotation((canvasPos - viewerPos).normalized, Vector3.up);
        canvasGo.transform.localScale = new Vector3(0.0022f, 0.0022f, 0.0022f);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = mainCam;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;

        canvasGo.AddComponent<GvrPointerGraphicRaycaster>();

        RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(560f, 320f);

        // Background panel
        GameObject panelGo = new GameObject("Panel");
        panelGo.layer = defaultLayer;
        panelGo.transform.SetParent(canvasGo.transform, false);
        Image panelBg = panelGo.AddComponent<Image>();
        panelBg.color = new Color(0.03f, 0.07f, 0.13f, 0.94f);
        panelBg.raycastTarget = false;
        RectTransform panelRect = panelBg.rectTransform;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        // Title Text
        CreateCanvasText(
            panelGo.transform,
            "TitleText",
            "MISI SELESAI",
            38,
            FontStyle.Bold,
            new Color(1f, 0.84f, 0.30f, 1f),
            new Vector2(0f, 88f),
            new Vector2(500f, 60f));

        // Body Text
        CreateCanvasText(
            panelGo.transform,
            "MessageText",
            "MERCUSUAR KEMBALI MENYALA\nKAPAL TELAH MENERIMA SINYAL",
            24,
            FontStyle.Normal,
            Color.white,
            new Vector2(0f, 12f),
            new Vector2(500f, 95f));

        // Gaze-based Restart Button
        GameObject btnGo = new GameObject("RestartButton");
        btnGo.layer = defaultLayer;
        btnGo.transform.SetParent(panelGo.transform, false);

        RectTransform btnRect = btnGo.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = new Vector2(0f, -88f);
        btnRect.sizeDelta = new Vector2(260f, 76f);

        Image btnImage = btnGo.AddComponent<Image>();
        btnImage.color = new Color(0.16f, 0.32f, 0.22f, 0.96f);
        btnImage.raycastTarget = true;

        Button button = btnGo.AddComponent<Button>();
        button.targetGraphic = btnImage;
        ColorBlock cb = button.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 0.88f, 0.45f, 1f);
        cb.pressedColor = new Color(0.75f, 0.95f, 0.75f, 1f);
        button.colors = cb;
        if (button.onClick == null)
        {
            button.onClick = new Button.ButtonClickedEvent();
        }
        EditorUtility.SetDirty(button);
        AddVoidPersistentListenerSerialized(button, "m_OnClick", manager, "RestartMission");

        BoxCollider boxCollider = btnGo.AddComponent<BoxCollider>();
        boxCollider.center = Vector3.zero;
        boxCollider.size = new Vector3(260f, 76f, 4f);

        GazeOfTheKeeper.GazeInteractable gaze = EnsureGazeInteractable(btnGo, 1.5f, new Color(0.35f, 1f, 0.55f, 1f), fallbackProgress, completeAudio);
        gaze.requireActiveStage = false;
        AddVoidPersistentListenerSerialized(gaze, "onGazeComplete", manager, "RestartMission");

        CreateCanvasText(
            btnGo.transform,
            "Label",
            "RESTART MISI",
            26,
            FontStyle.Bold,
            new Color(1f, 0.92f, 0.55f, 1f),
            Vector2.zero,
            new Vector2(240f, 64f));

        canvasGo.SetActive(false);
        return canvasGo;
    }

    private static void UpgradeRecenterButton(GameObject playerRig, Image fallbackProgress)
    {
        Transform floorCanvas = playerRig.transform.Find("FloorCanvas");
        if (floorCanvas == null)
        {
            return;
        }

        Transform btnTransform = floorCanvas.Find("RecenterButton");
        if (btnTransform == null)
        {
            return;
        }

        VRRecenterHelper helper = floorCanvas.GetComponent<VRRecenterHelper>();
        GazeOfTheKeeper.GazeInteractable gaze = EnsureGazeInteractable(btnTransform.gameObject, 1.2f, new Color(1f, 0.78f, 0.25f, 1f), fallbackProgress, null);
        gaze.requireActiveStage = false;

        if (!HasPersistentListener(gaze, "onGazeComplete", "RecenterView") && helper != null)
        {
            AddVoidPersistentListenerSerialized(gaze, "onGazeComplete", helper, "RecenterView");
        }
        if (!HasPersistentListener(gaze, "onGazeComplete", "ResetInteraction"))
        {
            AddVoidPersistentListenerSerialized(gaze, "onGazeComplete", gaze, "ResetInteraction");
        }
    }

    private static GazeOfTheKeeper.GazeInteractable EnsureGazeInteractable(
        GameObject go,
        float duration,
        Color pulseColor,
        Image fallbackProgress,
        AudioSource completeAudio)
    {
        // Remove legacy global GazeInteractable if present
        Component[] allComponents = go.GetComponents<Component>();
        for (int i = 0; i < allComponents.Length; i++)
        {
            Component c = allComponents[i];
            if (c != null && c.GetType().FullName == "GazeInteractable")
            {
                UnityEngine.Object.DestroyImmediate(c);
            }
        }

        GazeOfTheKeeper.GazeInteractable gaze = go.GetComponent<GazeOfTheKeeper.GazeInteractable>();
        if (gaze == null)
        {
            gaze = go.AddComponent<GazeOfTheKeeper.GazeInteractable>();
        }

        gaze.gazeDuration = duration;
        gaze.interactable = true;
        gaze.pulseEmissionColor = pulseColor;
        gaze.progressImage = fallbackProgress;
        gaze.completeAudio = completeAudio;
        if (gaze.onGazeComplete == null)
        {
            gaze.onGazeComplete = new UnityEvent();
        }
        EditorUtility.SetDirty(gaze);
        return gaze;
    }

    private static bool HasPersistentListener(UnityEngine.Object ownerComponent, string eventPropertyName, string methodName)
    {
        if (ownerComponent == null)
        {
            return false;
        }

        SerializedObject so = new SerializedObject(ownerComponent);
        SerializedProperty callsProp = so.FindProperty(eventPropertyName + ".m_PersistentCalls.m_Calls");
        if (callsProp == null || !callsProp.isArray)
        {
            return false;
        }

        for (int i = 0; i < callsProp.arraySize; i++)
        {
            SerializedProperty callProp = callsProp.GetArrayElementAtIndex(i);
            SerializedProperty methodProp = callProp.FindPropertyRelative("m_MethodName");
            if (methodProp != null && methodProp.stringValue == methodName)
            {
                return true;
            }
        }
        return false;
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
            Debug.LogWarning("[VRGameplayWiring] Persistent calls property not found: " + eventPropertyName);
            return;
        }

        int newIndex = callsProp.arraySize;
        callsProp.InsertArrayElementAtIndex(newIndex);
        SerializedProperty callProp = callsProp.GetArrayElementAtIndex(newIndex);

        SerializedProperty targetProp = callProp.FindPropertyRelative("m_Target");
        if (targetProp != null) targetProp.objectReferenceValue = targetObject;

        SerializedProperty methodProp = callProp.FindPropertyRelative("m_MethodName");
        if (methodProp != null) methodProp.stringValue = methodName;

        SerializedProperty modeProp = callProp.FindPropertyRelative("m_Mode");
        if (modeProp != null) modeProp.enumValueIndex = (int)PersistentListenerMode.Void;

        SerializedProperty callStateProp = callProp.FindPropertyRelative("m_CallState");
        if (callStateProp != null) callStateProp.enumValueIndex = (int)UnityEventCallState.RuntimeOnly;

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

    private static void EnsureStandingPlayerHeight(GameObject playerRig, Camera mainCam)
    {
        if (playerRig == null || mainCam == null)
        {
            return;
        }

        Vector3 rigPos = playerRig.transform.position;
        playerRig.transform.position = new Vector3(rigPos.x, 0f, rigPos.z);

        mainCam.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        mainCam.transform.localRotation = Quaternion.identity;

        Transform uiCamTransform = playerRig.transform.Find("UI Camera");
        if (uiCamTransform == null)
        {
            uiCamTransform = mainCam.transform.Find("UI Camera");
        }
        if (uiCamTransform != null)
        {
            uiCamTransform.SetParent(playerRig.transform, false);
            uiCamTransform.localPosition = new Vector3(0f, 1.55f, 0f);
            uiCamTransform.localRotation = Quaternion.identity;
            uiCamTransform.localScale = Vector3.one;
        }

        GazeOfTheKeeper.VRStandingHeight standingHeight = playerRig.GetComponent<GazeOfTheKeeper.VRStandingHeight>();
        if (standingHeight == null)
        {
            standingHeight = playerRig.AddComponent<GazeOfTheKeeper.VRStandingHeight>();
        }
        standingHeight.standingEyeHeight = 1.55f;
        standingHeight.mainCameraTransform = mainCam.transform;
        standingHeight.uiCameraTransform = uiCamTransform;
        EditorUtility.SetDirty(standingHeight);

        GvrPointerPhysicsRaycaster raycaster = mainCam.GetComponent<GvrPointerPhysicsRaycaster>();
        if (raycaster == null)
        {
            raycaster = mainCam.gameObject.AddComponent<GvrPointerPhysicsRaycaster>();
        }
        raycaster.eventMask = ~0;
        EditorUtility.SetDirty(raycaster);

        Transform fadeCanvasTransform = mainCam.transform.Find("TeleportFadeCanvas");
        if (fadeCanvasTransform != null)
        {
            GraphicRaycaster[] graphicRaycasters = fadeCanvasTransform.GetComponentsInChildren<GraphicRaycaster>(true);
            for (int i = 0; i < graphicRaycasters.Length; i++)
            {
                if (graphicRaycasters[i] != null) UnityEngine.Object.DestroyImmediate(graphicRaycasters[i]);
            }

            GvrBasePointerRaycaster[] gvrRaycasters = fadeCanvasTransform.GetComponentsInChildren<GvrBasePointerRaycaster>(true);
            for (int i = 0; i < gvrRaycasters.Length; i++)
            {
                if (gvrRaycasters[i] != null) UnityEngine.Object.DestroyImmediate(gvrRaycasters[i]);
            }

            Collider[] fadeColliders = fadeCanvasTransform.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < fadeColliders.Length; i++)
            {
                if (fadeColliders[i] != null) UnityEngine.Object.DestroyImmediate(fadeColliders[i]);
            }

            Graphic[] fadeGraphics = fadeCanvasTransform.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < fadeGraphics.Length; i++)
            {
                if (fadeGraphics[i] != null) fadeGraphics[i].raycastTarget = false;
            }
        }
    }

    private static Camera FindMainCamera(GameObject playerRig)
    {
        Transform camTransform = playerRig.transform.Find("Main Camera");
        if (camTransform != null)
        {
            return camTransform.GetComponent<Camera>();
        }
        return Camera.main;
    }

    private static Image FindFadeOverlayImage(Transform mainCamTransform)
    {
        Transform fadeCanvas = mainCamTransform.Find("TeleportFadeCanvas");
        if (fadeCanvas == null)
        {
            return null;
        }

        Transform fadeImg = fadeCanvas.Find("FadeOverlay");
        return fadeImg != null ? fadeImg.GetComponent<Image>() : null;
    }

    private static Light[] FindRoomLights()
    {
        GameObject lamp = GameObject.Find("Warm Oil Lamp");
        GameObject fill = GameObject.Find("Lantern Fill");
        Light l1 = lamp != null ? lamp.GetComponent<Light>() : null;
        Light l2 = fill != null ? fill.GetComponent<Light>() : null;
        return new Light[] { l1, l2 };
    }

    private static GameObject FindChildByName(Transform parent, string targetName)
    {
        if (parent == null)
        {
            return null;
        }

        if (parent.name == targetName)
        {
            return parent.gameObject;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject found = FindChildByName(parent.GetChild(i), targetName);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    private static AudioSource CreateAudioSource(Transform parent, string name, AudioClip clip, float volume)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = volume;
        return src;
    }

    private static Text CreateCanvasText(
        Transform parent,
        string name,
        string textValue,
        int fontSize,
        FontStyle style,
        Color color,
        Vector2 anchoredPos,
        Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.layer = 0;
        go.transform.SetParent(parent, false);

        Text txt = go.AddComponent<Text>();
        txt.text = textValue;
        txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = color;
        txt.raycastTarget = false;

        RectTransform rt = txt.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return txt;
    }

    private static Material CreateOrLoadEmissiveMaterial(string name, Color color, Color emission, bool transparent)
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
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", 0.35f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);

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

    private static Mesh CreateOrLoadBeamConeMesh(string assetName, float length, float endRadius, int segments)
    {
        string path = MaterialsFolder + "/" + assetName + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = (mesh == null);
        if (isNew)
        {
            mesh = new Mesh();
            mesh.name = assetName;
        }

        int vertCount = segments + 2;
        Vector3[] vertices = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[segments * 6];

        // Apex at (0,0,0) pointing outward along +Z
        vertices[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 1f);

        for (int i = 0; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * endRadius;
            float y = Mathf.Sin(angle) * endRadius;
            vertices[i + 1] = new Vector3(x, y, length);
            uvs[i + 1] = new Vector2(i / (float)segments, 0f);
        }

        for (int i = 0; i < segments; i++)
        {
            int t = i * 6;
            // Outside & inside double-sided triangles so beam is visible from outside and inside
            triangles[t] = 0;
            triangles[t + 1] = i + 1;
            triangles[t + 2] = i + 2;

            triangles[t + 3] = 0;
            triangles[t + 4] = i + 2;
            triangles[t + 5] = i + 1;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew)
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        return mesh;
    }

    private static AudioClip CreateOrLoadWavClip(string name, float durationSeconds, Func<float, float> sampleFunc)
    {
        string path = AudioFolder + "/" + name + ".wav";
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * sampleRate));

        byte[] wavBytes = BuildMonoPcm16Wav(sampleRate, sampleCount, sampleFunc);
        File.WriteAllBytes(path, wavBytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static byte[] BuildMonoPcm16Wav(int sampleRate, int sampleCount, Func<float, float> sampleFunc)
    {
        int dataSize = sampleCount * 2;
        byte[] buffer = new byte[44 + dataSize];

        using (MemoryStream ms = new MemoryStream(buffer))
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            bw.Write(new char[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataSize);
            bw.Write(new char[] { 'W', 'A', 'V', 'E' });
            bw.Write(new char[] { 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new char[] { 'd', 'a', 't', 'a' });
            bw.Write(dataSize);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float s = Mathf.Clamp(sampleFunc(t), -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(s * short.MaxValue);
                bw.Write(pcm);
            }
        }

        return buffer;
    }

    private static float GenerateBellSample(float t)
    {
        float env = Mathf.Exp(-t * 1.15f) * Mathf.Clamp01(t * 60f);
        float p1 = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.50f;
        float p2 = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.25f * Mathf.Exp(-t * 0.6f);
        float p3 = Mathf.Sin(2f * Mathf.PI * 1318f * t) * 0.15f * Mathf.Exp(-t * 1.2f);
        float p4 = Mathf.Sin(2f * Mathf.PI * 2093f * t) * 0.10f * Mathf.Exp(-t * 2.5f);
        return (p1 + p2 + p3 + p4) * env;
    }

    private static float GenerateShipHornSample(float t)
    {
        float attack = Mathf.Clamp01(t * 4f);
        float release = Mathf.Clamp01((2.2f - t) * 2.5f);
        float env = attack * release;
        float low = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.55f;
        float fifth = Mathf.Sin(2f * Mathf.PI * 138f * t) * 0.30f;
        float overtone = Mathf.Sin(2f * Mathf.PI * 184f * t) * 0.15f;
        return (low + fifth + overtone) * env;
    }

    private static float GenerateTeleportSample(float t)
    {
        float env = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI);
        float freq = Mathf.Lerp(260f, 520f, t / 0.35f);
        return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f * env;
    }

    private static float GenerateChimeSample(float t)
    {
        float env = Mathf.Exp(-t * 10f) * Mathf.Clamp01(t * 80f);
        return (Mathf.Sin(2f * Mathf.PI * 784f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1175f * t) * 0.4f) * env;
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

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath))
        {
            return;
        }

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].path == scenePath)
            {
                if (!existing[i].enabled)
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                }
                return;
            }
        }

        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[existing.Length + 1];
        updated[0] = new EditorBuildSettingsScene(scenePath, true);
        for (int i = 0; i < existing.Length; i++)
        {
            updated[i + 1] = existing[i];
        }
        EditorBuildSettings.scenes = updated;
    }
}
