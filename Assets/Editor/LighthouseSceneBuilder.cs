using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.IO;

public class LighthouseSceneBuilder
{
    private static Material MakeMat(string name, Color color, float metallic)
    {
        Material m = new Material(Shader.Find("Standard"));
        m.name = name;
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", 0.28f);
        return m;
    }

    private static GameObject Cube(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name; go.transform.position = pos; go.transform.localScale = scale;
        if (parent != null) go.transform.SetParent(parent, true);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Sphere(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name; go.transform.position = pos; go.transform.localScale = scale;
        if (parent != null) go.transform.SetParent(parent, true);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GazeInteractable AddGaze(GameObject go, float duration)
    {
        GazeInteractable g = go.AddComponent<GazeInteractable>();
        g.gazeDuration = duration;
        return g;
    }

    [MenuItem("Gaze of the Keeper/Generate Lighthouse Scene")]
    public static void Generate()
    {
        if (!EditorUtility.DisplayDialog("Generate scene", "Create the low-poly lighthouse gameplay scene? Current open scene changes will be replaced.", "Generate", "Cancel")) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material wood = MakeMat("M_Wood_Dark", new Color(0.19f, 0.12f, 0.09f), 0f);
        Material stone = MakeMat("M_Old_Stone", new Color(0.25f, 0.28f, 0.31f), 0f);
        Material brass = MakeMat("M_Brass", new Color(0.72f, 0.48f, 0.16f), 0.7f);
        Material glass = MakeMat("M_Glass_Blue", new Color(0.12f, 0.28f, 0.4f), 0f);
        Material gold = MakeMat("M_Light_Gold", new Color(1f, 0.72f, 0.22f), 0.2f);
        Material red = MakeMat("M_Indicator_Red", new Color(0.8f, 0.08f, 0.06f), 0f);
        Material green = MakeMat("M_Indicator_Green", new Color(0.1f, 0.8f, 0.25f), 0f);
        Material sea = MakeMat("M_Sea", new Color(0.015f, 0.055f, 0.12f), 0f);

        GameObject environment = new GameObject("ENVIRONMENT_LanternRoom");
        Cube("Wooden Floor", new Vector3(0, -0.15f, 0), new Vector3(7, 0.3f, 7), wood, environment.transform);

        // Segmented circular stone wall and blue window band.
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.PI * 2f / 24f;
            Vector3 p = new Vector3(Mathf.Sin(a) * 3.35f, 1.05f, Mathf.Cos(a) * 3.35f);
            GameObject wall = Cube("Stone Wall Segment", p, new Vector3(0.9f, 2.1f, 0.35f), stone, environment.transform);
            wall.transform.rotation = Quaternion.Euler(0, i * 15f, 0);
            Vector3 wp = new Vector3(Mathf.Sin(a) * 3.35f, 2.65f, Mathf.Cos(a) * 3.35f);
            GameObject window = Cube("Curved Window Panel", wp, new Vector3(0.88f, 1.05f, 0.08f), glass, environment.transform);
            window.transform.rotation = Quaternion.Euler(0, i * 15f, 0);
        }

        // Ceiling beams.
        for (int i = 0; i < 8; i++)
        {
            GameObject beam = Cube("Roof Radial Beam", new Vector3(0, 3.35f, 0), new Vector3(0.12f, 0.12f, 3.3f), brass, environment.transform);
            beam.transform.rotation = Quaternion.Euler(0, i * 45f, 0);
        }

        // Night sea outside, moon, ship silhouette.
        Cube("Distant Ocean", new Vector3(0, -1.1f, 0), new Vector3(80, 0.2f, 80), sea, environment.transform);
        Sphere("Moon", new Vector3(-16, 11, 22), new Vector3(4, 4, 4), gold, environment.transform);
        GameObject ship = Cube("Distant Ship Silhouette", new Vector3(0, 0.2f, 24), new Vector3(4, 0.65f, 1.1f), wood, environment.transform);
        Cube("Ship Mast", new Vector3(0, 2f, 24), new Vector3(0.12f, 3.5f, 0.12f), wood, environment.transform);
        Sphere("Ship Red Light", new Vector3(-1.6f, 1.0f, 24), Vector3.one * 0.25f, red, environment.transform);
        Sphere("Ship Yellow Light", new Vector3(1.6f, 1.0f, 24), Vector3.one * 0.25f, gold, environment.transform);

        // Central lens table and Fresnel-like stacked rings.
        Cube("Mechanic Table", new Vector3(0, 0.65f, 0), new Vector3(2.3f, 0.25f, 1.5f), brass, environment.transform);
        for (int i = 0; i < 5; i++)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Fresnel Lens Ring";
            ring.transform.position = new Vector3(0, 1.55f + i * 0.22f, 0);
            ring.transform.localScale = new Vector3(0.85f - i * 0.1f, 0.08f, 0.85f - i * 0.1f);
            ring.GetComponent<Renderer>().sharedMaterial = glass;
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(environment.transform, true);
        }
        GameObject core = Sphere("Lighthouse Lens Core", new Vector3(0, 2.2f, 0), Vector3.one * 0.42f, gold, environment.transform);
        GazeInteractable lens = AddGaze(core, 2f);

        // Fuse panel with three gaze switches and indicator lights.
        Cube("Fuse Panel", new Vector3(-2.85f, 1.35f, 0), new Vector3(0.18f, 1.2f, 1.5f), brass, environment.transform);
        GazeInteractable[] fuses = new GazeInteractable[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject sw = Cube("Fuse Switch " + (i + 1), new Vector3(-2.7f, 1.35f, -0.42f + i * 0.42f), new Vector3(0.18f, 0.22f, 0.22f), red, environment.transform);
            fuses[i] = AddGaze(sw, 1.5f);
        }

        // Work table, map, log and pickup lantern.
        Cube("Chart Work Desk", new Vector3(1.9f, 0.55f, -1.6f), new Vector3(1.8f, 0.18f, 1.1f), wood, environment.transform);
        Cube("Sea Map", new Vector3(1.9f, 0.67f, -1.6f), new Vector3(1.1f, 0.025f, 0.72f), gold, environment.transform);
        Cube("Open Log Book", new Vector3(2.35f, 0.72f, -1.45f), new Vector3(0.55f, 0.04f, 0.45f), stone, environment.transform);
        GameObject lantern = Sphere("Ignition Lantern Pickup", new Vector3(1.5f, 0.9f, -1.5f), Vector3.one * 0.32f, gold, environment.transform);
        GazeInteractable pickup = AddGaze(lantern, 1.5f);

        // Decorative rope coils.
        for (int i = 0; i < 3; i++)
        {
            GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rope.name = "Rope Coil";
            rope.transform.position = new Vector3(2.5f, 0.22f, 1.4f + i * 0.28f);
            rope.transform.localScale = new Vector3(0.32f, 0.07f, 0.32f);
            rope.GetComponent<Renderer>().sharedMaterial = brass;
            Object.DestroyImmediate(rope.GetComponent<Collider>());
        }

        // Bell and direction markers.
        GameObject bell = Sphere("Brass Safety Bell Lever", new Vector3(2.75f, 1.25f, 1.2f), new Vector3(0.3f, 0.5f, 0.3f), brass, environment.transform);
        GazeInteractable bellGaze = AddGaze(bell, 1.5f);
        GazeInteractable[] markers = new GazeInteractable[3];
        for (int i = 0; i < 3; i++)
        {
            float angle = -35f + i * 35f;
            Vector3 p = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 2.85f, 2.5f, Mathf.Cos(angle * Mathf.Deg2Rad) * 2.85f);
            GameObject marker = Sphere("Window Direction Marker " + (i + 1), p, Vector3.one * 0.22f, gold, environment.transform);
            markers[i] = AddGaze(marker, 1.5f);
        }

        // Player rig and gaze ray.
        GameObject rig = new GameObject("PlayerRig");
        rig.transform.position = new Vector3(0, 0, -2.4f);
        GameObject cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        cam.transform.SetParent(rig.transform);
        cam.transform.localPosition = new Vector3(0, 1.65f, 0);
        cam.AddComponent<Camera>();
        cam.AddComponent<AudioListener>();
        cam.AddComponent<GazeRaycaster>();
        GameObject reticle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        reticle.name = "Gaze Reticle (editor fallback)";
        reticle.transform.SetParent(cam.transform);
        reticle.transform.localPosition = new Vector3(0, 0, 2f);
        reticle.transform.localScale = Vector3.one * 0.035f;
        reticle.GetComponent<Renderer>().sharedMaterial = gold;
        Object.DestroyImmediate(reticle.GetComponent<Collider>());

        // Event system retained for IPointer callbacks and optional GVR module.
        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();

        // Screen-space UI.
        GameObject canvasGo = new GameObject("HUD Canvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        Text mission = CreateText(canvasGo.transform, "Mission Label", "MISI 1 / 5", 26, new Vector2(0.5f, 0.92f), new Vector2(500, 55));
        Text hint = CreateText(canvasGo.transform, "Mission Hint", "Pulihkan listrik: tatap ketiga sakelar panel.", 20, new Vector2(0.5f, 0.84f), new Vector2(900, 70));
        GameObject progressGo = new GameObject("Gaze Progress Radial");
        progressGo.transform.SetParent(canvasGo.transform, false);
        Image progress = progressGo.AddComponent<Image>();
        progress.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        progress.type = Image.Type.Filled; progress.fillMethod = Image.FillMethod.Radial360;
        RectTransform pr = progress.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = new Vector2(0, -90); pr.sizeDelta = new Vector2(48, 48);
        progress.color = new Color(1f, 0.75f, 0.25f, 0.8f);

        GameObject fadeGo = new GameObject("Fade Overlay");
        fadeGo.transform.SetParent(canvasGo.transform, false);
        Image fade = fadeGo.AddComponent<Image>();
        fade.color = new Color(0, 0, 0, 0);
        RectTransform fr = fade.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;

        GameObject win = new GameObject("Mission Complete Panel");
        win.transform.SetParent(canvasGo.transform, false);
        Image winBg = win.AddComponent<Image>(); winBg.color = new Color(0.02f, 0.06f, 0.1f, 0.92f);
        RectTransform wr = win.GetComponent<RectTransform>();
        wr.anchorMin = new Vector2(0.15f, 0.35f); wr.anchorMax = new Vector2(0.85f, 0.65f); wr.offsetMin = wr.offsetMax = Vector2.zero;
        Text winText = CreateText(win.transform, "Complete Text", "MERCUSUAR KEMBALI MENYALA\nKAPAL TELAH MENERIMA SINYAL", 28, new Vector2(0.5f, 0.5f), new Vector2(800, 180));
        win.SetActive(false);

        // Attach progress UI to every gaze target.
        GazeInteractable[] allGaze = Object.FindObjectsOfType<GazeInteractable>();
        for (int i = 0; i < allGaze.Length; i++) allGaze[i].progressImage = progress;

        // Waypoints as gaze objects, activated in sequence.
        Transform[] waypointPos = new Transform[4];
        GazeInteractable[] waypointGaze = new GazeInteractable[4];
        Vector3[] positions = new Vector3[] {
            new Vector3(-1.9f, 0, -0.2f), new Vector3(1.3f, 0, -1.5f),
            new Vector3(0, 0, 1.3f), new Vector3(2.3f, 0, 1.2f)
        };
        for (int i = 0; i < 4; i++)
        {
            GameObject dest = new GameObject("Waypoint Position " + (i + 1));
            dest.transform.position = positions[i]; waypointPos[i] = dest.transform;
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Waypoint Gaze " + (i + 1); pad.transform.position = positions[i] + Vector3.up * 0.03f;
            pad.transform.localScale = new Vector3(0.55f, 0.04f, 0.55f);
            pad.GetComponent<Renderer>().sharedMaterial = gold;
            waypointGaze[i] = AddGaze(pad, 1.2f);
            waypointGaze[i].progressImage = progress;
        }

        WaypointTeleport tp = rig.AddComponent<WaypointTeleport>();
        tp.playerRig = rig.transform; tp.fadeImage = fade;

        GameObject managerGo = new GameObject("LighthouseGameManager");
        LighthouseGameManager manager = managerGo.AddComponent<LighthouseGameManager>();
        manager.missionText = mission; manager.hintText = hint; manager.winPanel = win;
        manager.waypointTargets = waypointGaze; manager.waypointPositions = waypointPos; manager.teleport = tp;
        manager.fuseSwitches = fuses; manager.lanternPickup = pickup; manager.carriedLantern = lantern.transform;
        manager.cameraTransform = cam.transform; manager.lensCore = lens; manager.lighthouseBeam = CreateBeam(environment.transform, gold).transform;
        manager.directionMarkers = markers; manager.shipTarget = ship.transform; manager.bellLever = bellGaze;
        manager.roomLights = new Light[] { CreateLight("Warm Oil Lamp", new Vector3(2.1f, 1.3f, -1.5f), new Color(1f, 0.48f, 0.16f), 3f, 8f), CreateLight("Lantern Fill", new Vector3(0, 2.8f, 0), new Color(1f, 0.68f, 0.3f), 1.2f, 6f) };

        Light moon = CreateLight("Moon Directional", new Vector3(0, 8, 0), new Color(0.35f, 0.5f, 1f), 0.65f, 30f);
        moon.type = LightType.Directional; moon.transform.rotation = Quaternion.Euler(35, -30, 0);

        RenderSettings.ambientLight = new Color(0.12f, 0.16f, 0.24f);
        RenderSettings.fog = true; RenderSettings.fogColor = new Color(0.025f, 0.045f, 0.09f); RenderSettings.fogDensity = 0.008f;

        string scenePath = "Assets/Scenes";
        if (!Directory.Exists(scenePath)) Directory.CreateDirectory(scenePath);
        EditorSceneManager.SaveScene(scene, scenePath + "/Lighthouse.unity");
        EditorBuildSettings.scenes = new EditorBuildSettingsScene[] { new EditorBuildSettingsScene(scenePath + "/Lighthouse.unity", true) };
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Done", "Lighthouse scene generated at Assets/Scenes/Lighthouse.unity", "OK");
    }

    private static GameObject CreateBeam(Transform parent, Material mat)
    {
        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "Rotating Lighthouse Beam (visual proxy)";
        beam.transform.position = new Vector3(0, 2.4f, 0);
        beam.transform.localScale = new Vector3(0.18f, 5f, 0.18f);
        beam.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(beam.GetComponent<Collider>());
        beam.SetActive(false);
        return beam;
    }

    private static Light CreateLight(string name, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name); go.transform.position = pos;
        Light l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range;
        return l;
    }

    private static Text CreateText(Transform parent, string name, string value, int size, Vector2 anchor, Vector2 dimensions)
    {
        GameObject go = new GameObject(name); go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>(); t.text = value; t.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
        RectTransform rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = dimensions;
        return t;
    }
}
