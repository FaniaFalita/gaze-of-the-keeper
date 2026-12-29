using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Upgrades 3D textures, Standard materials, lighthouse spotlight cone gradient,
/// floating lamp dust particles, moonlight/lantern lighting, cloudy night sky,
/// simple ocean wave animation, and static batching flags.
/// Menu: Tools/TugasVR/3. Upgrade Visual 3D &amp; Lighting
/// </summary>
public static class VREnvironmentPolish
{
    private const string MaterialsFolder = "Assets/_Project/Materials";

    private static readonly string[] NonStaticObjectNames = new string[]
    {
        "Fuse Switch 1",
        "Fuse Switch 2",
        "Fuse Switch 3",
        "Fuse Indicator 1",
        "Fuse Indicator 2",
        "Fuse Indicator 3",
        "IgnitionLantern",
        "Lantern Base",
        "Lantern Glass",
        "Ignition Lantern Core",
        "Lantern Cap",
        "CarriedLantern_PointLight",
        "Lighthouse Lens Core",
        "LighthouseBeamCone",
        "LighthouseSpotLight",
        "DirectionMarker_Left",
        "DirectionMarker_Center",
        "DirectionMarker_Right",
        "Brass Safety Bell Dome",
        "Brass Bell Lever Handle",
        "Distant Ocean",
        "Distant Ship Silhouette",
        "Ship Hull",
        "Ship Cabin",
        "Ship Mast",
        "Ship Light Red",
        "Ship Light Yellow"
    };

    [MenuItem("Tools/TugasVR/3. Upgrade Visual 3D & Lighting")]
    public static void UpgradeVisualsAndLighting()
    {
        GameObject envRoot = GameObject.Find("ENVIRONMENT_LanternRoom");
        if (envRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Prerequisite Missing",
                "ENVIRONMENT_LanternRoom not found.\nPlease run 'Tools -> TugasVR -> 1. Build VR Setup & Lantern Room' first.",
                "OK");
            return;
        }

        EnsureFolder("Assets/_Project");
        EnsureFolder(MaterialsFolder);

        // 1. Procedural textures (.png) & Standard materials (.mat) persisted in Assets/_Project/Materials
        Texture2D woodTex = CreateOrLoadTexture("T_WoodPlanks_Polish", 512, 512, SampleDarkWoodPlank, false);
        Texture2D brickTex = CreateOrLoadTexture("T_OldBrick_Polish", 512, 512, SampleOldBrick, false);
        Texture2D ironTex = CreateOrLoadTexture("T_CastIron_Polish", 256, 256, SampleMechanicIron, false);
        Texture2D seaWaveTex = CreateOrLoadTexture("T_SeaWaves", 256, 256, SampleSeaWave, false);
        Texture2D cloudSkyTex = CreateOrLoadTexture("T_CloudyNightSky", 512, 256, SampleCloudyNightSky, false);
        Texture2D beamGradTex = CreateOrLoadTexture("T_BeamGradient", 128, 128, SampleBeamGradient, true);
        Texture2D dustTex = CreateOrLoadTexture("T_DustParticle", 64, 64, SampleSoftParticle, true);

        UpdateStandardMaterial("M_Wood_Dark", new Color(0.28f, 0.18f, 0.12f, 1f), 0.0f, 0.25f, woodTex, new Vector2(4f, 4f));
        UpdateStandardMaterial("M_Brick_Old", new Color(0.42f, 0.38f, 0.37f, 1f), 0.0f, 0.14f, brickTex, new Vector2(1.5f, 1.5f));
        UpdateStandardMaterial("M_CastIron", new Color(0.22f, 0.24f, 0.28f, 1f), 0.78f, 0.46f, ironTex, new Vector2(2f, 2f));
        UpdateStandardMaterial("M_Sea_Night", new Color(0.03f, 0.09f, 0.18f, 1f), 0.12f, 0.68f, seaWaveTex, new Vector2(18f, 18f));

        // 2. Lightweight smooth-gradient lighthouse spotlight cone material + mesh
        Material beamMat = CreateOrLoadBeamMaterial("M_Lighthouse_Beam", beamGradTex);
        Mesh coneMesh = CreateOrLoadSmoothBeamConeMesh("LighthouseBeamCone", 28f, 3.2f, 24);
        UpgradeLighthouseBeamCone(envRoot.transform, coneMesh, beamMat);

        // 3. Floating dust motes near warm desk lamp & Fresnel lens
        Material dustMat = CreateOrLoadParticleMaterial("M_DustParticle", dustTex);
        BuildLampDustParticles(envRoot.transform, dustMat);

        // 4. Cool moonlight Directional Light + warm orange Point Light + cloudy night sky
        UpgradeLightingAndSky(cloudSkyTex);

        // 5. Simple ocean wave animation on Distant Ocean
        SetupOceanWaveAnimator(envRoot.transform);

        // 6. Mark stationary objects as static, keep moving/interactive objects non-static
        ApplyStaticFlags(envRoot);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[VREnvironmentPolish] Visual 3D, lighting, sky, dust particles, and static flags upgraded.");
    }

    private static void UpgradeLighthouseBeamCone(Transform envRoot, Mesh coneMesh, Material beamMat)
    {
        GameObject beamObj = FindChildByName(envRoot, "LighthouseBeamCone");
        if (beamObj == null)
        {
            Transform centerParent = FindChildByName(envRoot, "Central_FresnelMechanicTable") != null
                ? FindChildByName(envRoot, "Central_FresnelMechanicTable").transform
                : envRoot;
            GameObject lensCoreObj = FindChildByName(envRoot, "Lighthouse Lens Core");

            beamObj = new GameObject("LighthouseBeamCone");
            beamObj.transform.SetParent(centerParent, true);
            beamObj.transform.position = lensCoreObj != null ? lensCoreObj.transform.position : new Vector3(0f, 1.38f, 0f);
            beamObj.transform.rotation = Quaternion.identity;

            GazeOfTheKeeper.LighthouseGameManager manager = UnityEngine.Object.FindObjectOfType<GazeOfTheKeeper.LighthouseGameManager>();
            if (manager != null && manager.lighthouseBeam == null)
            {
                manager.lighthouseBeam = beamObj.transform;
                EditorUtility.SetDirty(manager);
            }

            beamObj.SetActive(false);
        }

        MeshFilter mf = beamObj.GetComponent<MeshFilter>();
        if (mf == null) mf = beamObj.AddComponent<MeshFilter>();
        mf.sharedMesh = coneMesh;

        MeshRenderer mr = beamObj.GetComponent<MeshRenderer>();
        if (mr == null) mr = beamObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = beamMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Light spot = beamObj.GetComponentInChildren<Light>(true);
        if (spot == null)
        {
            GameObject spotGo = new GameObject("LighthouseSpotLight");
            spotGo.transform.SetParent(beamObj.transform, false);
            spot = spotGo.AddComponent<Light>();
        }
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.88f, 0.35f, 1f);
        spot.range = 42f;
        spot.spotAngle = 38f;
        spot.intensity = 3.8f;
    }

    private static void BuildLampDustParticles(Transform envRoot, Material dustMat)
    {
        GameObject oldFx = FindChildByName(envRoot, "ENVIRONMENT_PolishedFX");
        if (oldFx != null)
        {
            UnityEngine.Object.DestroyImmediate(oldFx);
        }

        GameObject fxRoot = new GameObject("ENVIRONMENT_PolishedFX");
        fxRoot.transform.SetParent(envRoot, false);

        CreateDustEmitter(
            fxRoot.transform,
            "DustMotes_DeskLamp",
            new Vector3(1.75f, 1.15f, -1.40f),
            new Vector3(0.45f, 0.35f, 0.45f),
            new Color(1f, 0.72f, 0.34f, 0.42f),
            28,
            6f,
            dustMat);

        CreateDustEmitter(
            fxRoot.transform,
            "DustMotes_FresnelLens",
            new Vector3(0f, 1.45f, 0f),
            new Vector3(0.75f, 0.55f, 0.75f),
            new Color(1f, 0.84f, 0.48f, 0.35f),
            34,
            7f,
            dustMat);
    }

    private static void CreateDustEmitter(
        Transform parent,
        string name,
        Vector3 position,
        Vector3 boxSize,
        Color color,
        int maxParticles,
        float rate,
        Material dustMat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.isStatic = false;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 5.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
        main.startColor = color;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;

        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);
        vel.y = new ParticleSystem.MinMaxCurve(0.010f, 0.030f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.25f), new GradientAlphaKey(color.a, 0.75f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = dustMat;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    private static void UpgradeLightingAndSky(Texture2D cloudSkyTex)
    {
        GameObject moonObj = GameObject.Find("Moon Directional");
        if (moonObj != null)
        {
            Light moon = moonObj.GetComponent<Light>();
            if (moon != null)
            {
                moon.type = LightType.Directional;
                moon.color = new Color(0.28f, 0.45f, 0.85f, 1f);
                moon.intensity = 0.72f;
                moonObj.transform.rotation = Quaternion.Euler(32f, -35f, 0f);
            }
        }

        GameObject warmLampObj = GameObject.Find("Warm Oil Lamp");
        if (warmLampObj != null)
        {
            Light warmLamp = warmLampObj.GetComponent<Light>();
            if (warmLamp != null)
            {
                warmLamp.type = LightType.Point;
                warmLamp.color = new Color(1f, 0.50f, 0.14f, 1f);
                warmLamp.intensity = 2.45f;
                warmLamp.range = 7.5f;
            }
        }

        GameObject fillObj = GameObject.Find("Lantern Fill");
        if (fillObj != null)
        {
            Light fill = fillObj.GetComponent<Light>();
            if (fill != null)
            {
                fill.type = LightType.Point;
                fill.color = new Color(1f, 0.68f, 0.30f, 1f);
                fill.intensity = 1.0f;
                fill.range = 7.5f;
            }
        }

        Material skyboxMat = CreateOrLoadNightSkyboxMaterial("M_CloudyNightSkybox", cloudSkyTex);
        if (skyboxMat != null)
        {
            RenderSettings.skybox = skyboxMat;
            Camera[] cams = UnityEngine.Object.FindObjectsOfType<Camera>();
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].CompareTag("MainCamera"))
                {
                    cams[i].clearFlags = CameraClearFlags.Skybox;
                }
            }
        }

        RenderSettings.ambientLight = new Color(0.11f, 0.15f, 0.25f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.09f, 1f);
        RenderSettings.fogDensity = 0.010f;
    }

    private static void SetupOceanWaveAnimator(Transform envRoot)
    {
        GameObject oceanObj = FindChildByName(envRoot, "Distant Ocean");
        if (oceanObj == null)
        {
            return;
        }

        GazeOfTheKeeper.OceanWaveAnimator animator = oceanObj.GetComponent<GazeOfTheKeeper.OceanWaveAnimator>();
        if (animator == null)
        {
            animator = oceanObj.AddComponent<GazeOfTheKeeper.OceanWaveAnimator>();
        }
        animator.waveAmplitude = 0.06f;
        animator.waveFrequency = 0.55f;
        animator.uvScrollSpeed = new Vector2(0.012f, 0.008f);
        EditorUtility.SetDirty(animator);
    }

    private static void ApplyStaticFlags(GameObject envRoot)
    {
        Transform[] allTransforms = envRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            GameObject go = allTransforms[i].gameObject;
            bool shouldRemainDynamic = IsNonStaticObject(go);
            go.isStatic = !shouldRemainDynamic;
        }
    }

    private static bool IsNonStaticObject(GameObject go)
    {
        if (go.GetComponent<GazeOfTheKeeper.GazeInteractable>() != null ||
            go.GetComponent<GazeOfTheKeeper.OceanWaveAnimator>() != null ||
            go.GetComponent<ParticleSystem>() != null)
        {
            return true;
        }

        for (int i = 0; i < NonStaticObjectNames.Length; i++)
        {
            if (go.name == NonStaticObjectNames[i])
            {
                return true;
            }
        }

        return false;
    }

    private static Material UpdateStandardMaterial(string matName, Color color, float metallic, float smoothness, Texture2D mainTex, Vector2 texScale)
    {
        string path = MaterialsFolder + "/" + matName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);
        if (isNew)
        {
            mat = new Material(Shader.Find("Standard"));
            mat.name = matName;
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

    private static Material CreateOrLoadBeamMaterial(string matName, Texture2D gradientTex)
    {
        string path = MaterialsFolder + "/" + matName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);

        Shader mobileAdd = Shader.Find("Mobile/Particles/Additive");
        Shader fallbackAdd = Shader.Find("Particles/Standard Unlit");
        Shader chosen = mobileAdd != null ? mobileAdd : (fallbackAdd != null ? fallbackAdd : Shader.Find("Standard"));

        if (isNew)
        {
            mat = new Material(chosen);
            mat.name = matName;
        }
        else
        {
            mat.shader = chosen;
        }

        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", gradientTex);
        }
        if (mat.HasProperty("_TintColor"))
        {
            mat.SetColor("_TintColor", new Color(1f, 0.86f, 0.34f, 0.65f));
        }
        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", new Color(1f, 0.86f, 0.34f, 0.55f));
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

    private static Material CreateOrLoadParticleMaterial(string matName, Texture2D tex)
    {
        string path = MaterialsFolder + "/" + matName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);

        Shader mobileAlpha = Shader.Find("Mobile/Particles/Alpha Blended");
        Shader fallback = Shader.Find("Particles/Standard Unlit");
        Shader chosen = mobileAlpha != null ? mobileAlpha : (fallback != null ? fallback : Shader.Find("Standard"));

        if (isNew)
        {
            mat = new Material(chosen);
            mat.name = matName;
        }
        else
        {
            mat.shader = chosen;
        }

        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", tex);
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

    private static Material CreateOrLoadNightSkyboxMaterial(string matName, Texture2D panoTex)
    {
        Shader panoramicShader = Shader.Find("Skybox/Panoramic");
        Shader proceduralShader = Shader.Find("Skybox/Procedural");
        Shader chosen = panoramicShader != null ? panoramicShader : proceduralShader;
        if (chosen == null)
        {
            return null;
        }

        string path = MaterialsFolder + "/" + matName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);

        if (isNew)
        {
            mat = new Material(chosen);
            mat.name = matName;
        }
        else
        {
            mat.shader = chosen;
        }

        if (panoramicShader != null && chosen == panoramicShader)
        {
            mat.SetTexture("_MainTex", panoTex);
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(0.55f, 0.62f, 0.78f, 1f));
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1.0f);
            if (mat.HasProperty("_Mapping")) mat.SetFloat("_Mapping", 1f);
        }
        else if (chosen == proceduralShader)
        {
            if (mat.HasProperty("_SkyTint")) mat.SetColor("_SkyTint", new Color(0.03f, 0.06f, 0.14f, 1f));
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", new Color(0.01f, 0.02f, 0.05f, 1f));
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 0.35f);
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

    private static Mesh CreateOrLoadSmoothBeamConeMesh(string assetName, float length, float endRadius, int segments)
    {
        string path = MaterialsFolder + "/" + assetName + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = (mesh == null);
        if (isNew)
        {
            mesh = new Mesh();
            mesh.name = assetName;
        }

        // Single lightweight cone mesh with UV.y = 1 at apex and UV.y = 0 at far rim
        int vertCount = (segments + 1) * 2;
        Vector3[] vertices = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[segments * 12];

        for (int i = 0; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            float cosA = Mathf.Cos(angle);
            float sinA = Mathf.Sin(angle);

            // Small start radius near Fresnel lens for smooth volumetric look
            vertices[i * 2] = new Vector3(cosA * 0.14f, sinA * 0.14f, 0.08f);
            uvs[i * 2] = new Vector2(i / (float)segments, 1f);

            vertices[i * 2 + 1] = new Vector3(cosA * endRadius, sinA * endRadius, length);
            uvs[i * 2 + 1] = new Vector2(i / (float)segments, 0f);
        }

        for (int i = 0; i < segments; i++)
        {
            int v0 = i * 2;
            int v1 = v0 + 1;
            int v2 = v0 + 2;
            int v3 = v0 + 3;
            int t = i * 12;

            // Front face
            triangles[t] = v0;
            triangles[t + 1] = v1;
            triangles[t + 2] = v3;
            triangles[t + 3] = v0;
            triangles[t + 4] = v3;
            triangles[t + 5] = v2;

            // Back face
            triangles[t + 6] = v0;
            triangles[t + 7] = v3;
            triangles[t + 8] = v1;
            triangles[t + 9] = v0;
            triangles[t + 10] = v2;
            triangles[t + 11] = v3;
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
            importer.wrapMode = alphaTransparency ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Color SampleDarkWoodPlank(int x, int y, int width, int height)
    {
        int plankW = width / 8;
        int plankIdx = x / plankW;
        int jointY = (y + plankIdx * 97) % (height / 2);
        if ((x % plankW) < 3 || jointY < 3)
        {
            return new Color(0.06f, 0.04f, 0.025f, 1f);
        }

        float grain = Mathf.Sin(x * 0.42f + Mathf.Sin(y * 0.05f) * 3.0f) * 0.07f;
        float fine = Mathf.PerlinNoise(x * 0.08f + plankIdx * 3.1f, y * 0.018f) * 0.14f;
        float tone = ((plankIdx % 3) - 1) * 0.035f;

        return new Color(
            Mathf.Clamp01(0.38f + grain + fine + tone),
            Mathf.Clamp01(0.25f + (grain + fine) * 0.72f + tone),
            Mathf.Clamp01(0.16f + (grain + fine) * 0.50f + tone),
            1f);
    }

    private static Color SampleOldBrick(int x, int y, int width, int height)
    {
        int rowH = height / 10;
        int row = y / rowH;
        int brickW = width / 5;
        int shiftedX = (x + (row % 2) * (brickW / 2)) % width;
        int col = shiftedX / brickW;

        if ((y % rowH) < 4 || (shiftedX % brickW) < 4)
        {
            float mortarNoise = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.06f;
            return new Color(0.17f + mortarNoise, 0.18f + mortarNoise, 0.20f + mortarNoise, 1f);
        }

        float brickRand = Mathf.Abs(Mathf.Sin((row * 29 + col * 47) * 12.9898f) * 43758.5453f) % 1f;
        float wear = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.14f;
        return new Color(
            Mathf.Clamp01(0.36f + (brickRand - 0.5f) * 0.16f + wear),
            Mathf.Clamp01(0.30f + (brickRand - 0.5f) * 0.12f + wear),
            Mathf.Clamp01(0.28f + (brickRand - 0.5f) * 0.10f + wear),
            1f);
    }

    private static Color SampleMechanicIron(int x, int y, int width, int height)
    {
        float brush = Mathf.PerlinNoise(x * 0.04f, y * 0.22f) * 0.15f;
        float pitting = Mathf.PerlinNoise(x * 0.18f, y * 0.18f) * 0.10f;
        float val = Mathf.Clamp01(0.22f + brush + pitting);
        return new Color(val * 0.92f, val * 0.96f, val * 1.04f, 1f);
    }

    private static Color SampleSeaWave(int x, int y, int width, int height)
    {
        float u = (x / (float)width) * Mathf.PI * 2f;
        float v = (y / (float)height) * Mathf.PI * 2f;
        float ripple = Mathf.Sin(u * 3f + Mathf.Sin(v * 2f)) * 0.15f + Mathf.Cos(v * 4f - Mathf.Sin(u)) * 0.12f;
        float baseTone = 0.55f + ripple;
        return new Color(baseTone * 0.45f, baseTone * 0.65f, baseTone * 0.90f, 1f);
    }

    private static Color SampleCloudyNightSky(int x, int y, int width, int height)
    {
        float u = x / (float)width;
        float v = y / (float)height;

        Color horizon = new Color(0.03f, 0.06f, 0.13f, 1f);
        Color zenith = new Color(0.008f, 0.015f, 0.045f, 1f);
        Color baseSky = Color.Lerp(horizon, zenith, Mathf.Clamp01((v - 0.45f) * 2f));

        // Seamless horizontal cloud bands using circular trig coordinates
        float angle = u * Mathf.PI * 2f;
        float nx = Mathf.Cos(angle) * 1.8f + 3.0f;
        float nz = Mathf.Sin(angle) * 1.8f + 3.0f;
        float cloud = Mathf.PerlinNoise(nx + v * 1.5f, nz + v * 3.2f);
        float cloudMask = Mathf.SmoothStep(0.45f, 0.78f, cloud) * Mathf.SmoothStep(0.42f, 0.60f, v);
        Color cloudCol = new Color(0.10f, 0.15f, 0.26f, 1f);
        Color result = Color.Lerp(baseSky, cloudCol, cloudMask * 0.65f);

        // Subtle sparse stars above horizon in clearer patches
        if (v > 0.54f && cloud < 0.52f)
        {
            float starHash = Mathf.Abs(Mathf.Sin((x * 12.9898f + y * 78.233f)) * 43758.5453f) % 1f;
            if (starHash > 0.9965f)
            {
                result += new Color(0.65f, 0.72f, 0.90f, 0f) * (1f - cloudMask);
            }
        }

        result.a = 1f;
        return result;
    }

    private static Color SampleBeamGradient(int x, int y, int width, int height)
    {
        // v = 1 at apex (lens), v = 0 at far base
        float v = y / (float)(height - 1);
        float lengthFade = Mathf.Pow(v, 1.35f) * 0.52f;
        float warmR = 1.0f;
        float warmG = Mathf.Lerp(0.75f, 0.92f, v);
        float warmB = Mathf.Lerp(0.20f, 0.45f, v);
        return new Color(warmR * lengthFade, warmG * lengthFade, warmB * lengthFade, lengthFade);
    }

    private static Color SampleSoftParticle(int x, int y, int width, int height)
    {
        float nx = (x + 0.5f) / width * 2f - 1f;
        float ny = (y + 0.5f) / height * 2f - 1f;
        float r = Mathf.Sqrt(nx * nx + ny * ny);
        float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.15f, 0.95f, r));
        return new Color(1f, 1f, 1f, alpha);
    }

    private static GameObject FindChildByName(Transform parent, string targetName)
    {
        if (parent == null) return null;
        if (parent.name == targetName) return parent.gameObject;
        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject found = FindChildByName(parent.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string folderName = Path.GetFileName(assetPath);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
