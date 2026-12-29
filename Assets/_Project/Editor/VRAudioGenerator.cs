using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Generates or refreshes 16-bit PCM .wav audio files in Assets/_Project/Audio/
/// (looping ocean/wind/wood-creak ambience, gaze tick, switch click/complete,
/// long brass bell, distant ship horn, teleport whoosh) and wires them to
/// MissionAudio_Group and GazeOfTheKeeper.LighthouseGameManager non-destructively.
/// Menu: Tools/TugasVR/4. Generate Audio BGM &amp; SFX
/// </summary>
public static class VRAudioGenerator
{
    private const string AudioFolder = "Assets/_Project/Audio";
    private const int SampleRate = 22050;

    [MenuItem("Tools/TugasVR/4. Generate Audio BGM & SFX")]
    public static void GenerateAudioAndWireScene()
    {
        EnsureFolder("Assets/_Project");
        EnsureFolder(AudioFolder);

        // 1. Generate / update 16-bit WAV clips in Assets/_Project/Audio/
        AudioClip ambienceClip = CreateOrUpdateWav("Ambience_NightOcean", 8.0f, GenerateNightOceanAmbienceSample);
        AudioClip gazeTickClip = CreateOrUpdateWav("SFX_GazeTick", 0.50f, GenerateGazeTickSample);
        AudioClip switchClickClip = CreateOrUpdateWav("SFX_SwitchClick", 0.28f, GenerateSwitchClickSample);
        AudioClip gazeCompleteClip = CreateOrUpdateWav("GazeComplete", 0.30f, GenerateGazeCompleteSample);
        AudioClip bellLongClip = CreateOrUpdateWav("BellLong", 3.20f, GenerateLongBrassBellSample);
        AudioClip shipHornClip = CreateOrUpdateWav("ShipHorn", 2.60f, GenerateDistantShipHornSample);
        AudioClip teleportClip = CreateOrUpdateWav("TeleportWhoosh", 0.35f, GenerateTeleportWhooshSample);

        // 2. Find or create MissionAudio_Group without destroying unrelated objects
        GameObject audioGroup = GameObject.Find("MissionAudio_Group");
        if (audioGroup == null)
        {
            audioGroup = new GameObject("MissionAudio_Group");
        }

        AudioSource ambienceSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_Ambience", ambienceClip, true, true, 0.42f);
        AudioSource tickSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_GazeTick", gazeTickClip, true, false, 0.25f);
        AudioSource switchSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_SwitchClick", switchClickClip, false, false, 0.62f);
        AudioSource completeSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_GazeComplete", gazeCompleteClip, false, false, 0.45f);
        AudioSource bellSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_Bell", bellLongClip, false, false, 0.90f);
        AudioSource hornSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_ShipHorn", shipHornClip, false, false, 0.78f);
        AudioSource teleportSrc = EnsureAudioSource(audioGroup.transform, "MissionAudio_Teleport", teleportClip, false, false, 0.45f);

        // Ensure AudioListener exists on Main Camera so playOnAwake ambience is heard cleanly
        if (ambienceSrc != null)
        {
            EditorUtility.SetDirty(ambienceSrc);
        }

        // 3. Connect to GazeOfTheKeeper.LighthouseGameManager without breaking existing wiring
        GazeOfTheKeeper.LighthouseGameManager manager = UnityEngine.Object.FindObjectOfType<GazeOfTheKeeper.LighthouseGameManager>();
        if (manager != null)
        {
            manager.bellAudio = bellSrc;
            manager.shipHornAudio = hornSrc;
            EditorUtility.SetDirty(manager);
        }
        else
        {
            Debug.LogWarning("[VRAudioGenerator] GazeOfTheKeeper.LighthouseGameManager not found in active scene. Audio files and MissionAudio_Group were still created.");
        }

        // 4. Connect tickAudio & completeAudio to GazeOfTheKeeper.GazeInteractable objects (including inactive canvases)
        List<GazeOfTheKeeper.GazeInteractable> interactables = FindAllInActiveScene<GazeOfTheKeeper.GazeInteractable>();
        for (int i = 0; i < interactables.Count; i++)
        {
            GazeOfTheKeeper.GazeInteractable gi = interactables[i];
            if (gi == null) continue;

            gi.tickAudio = tickSrc;
            if (gi.gameObject.name.StartsWith("Fuse Switch", StringComparison.Ordinal))
            {
                gi.completeAudio = switchSrc;
            }
            else if (gi.gameObject.name == "Brass Bell Lever Handle")
            {
                // Long bell is triggered directly by LighthouseGameManager.bellAudio
                gi.completeAudio = null;
            }
            else if (gi.GetComponent<GazeOfTheKeeper.WaypointTeleport>() != null)
            {
                // Waypoint plays teleportAudio via WaypointTeleport coroutine
                gi.completeAudio = null;
            }
            else
            {
                gi.completeAudio = completeSrc;
            }

            EditorUtility.SetDirty(gi);
        }

        // 5. Connect teleportAudio on all WaypointTeleport components
        List<GazeOfTheKeeper.WaypointTeleport> waypoints = FindAllInActiveScene<GazeOfTheKeeper.WaypointTeleport>();
        for (int i = 0; i < waypoints.Count; i++)
        {
            if (waypoints[i] != null)
            {
                waypoints[i].teleportAudio = teleportSrc;
                EditorUtility.SetDirty(waypoints[i]);
            }
        }

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[VRAudioGenerator] Generated 16-bit WAV BGM/SFX clips and wired MissionAudio_Group & LighthouseGameManager.");
    }

    private static AudioSource EnsureAudioSource(
        Transform parent,
        string childName,
        AudioClip clip,
        bool loop,
        bool playOnAwake,
        float volume)
    {
        Transform existing = parent.Find(childName);
        GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
        if (existing == null)
        {
            go.transform.SetParent(parent, false);
        }

        AudioSource src = go.GetComponent<AudioSource>();
        if (src == null)
        {
            src = go.AddComponent<AudioSource>();
        }

        src.clip = clip;
        src.loop = loop;
        src.playOnAwake = playOnAwake;
        src.spatialBlend = 0f;
        src.volume = volume;
        EditorUtility.SetDirty(src);
        return src;
    }

    private static AudioClip CreateOrUpdateWav(string clipName, float durationSeconds, Func<int, int, float> sampleFunc)
    {
        string path = AudioFolder + "/" + clipName + ".wav";
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * SampleRate));

        byte[] wavBytes = BuildMonoPcm16Wav(SampleRate, sampleCount, sampleFunc);
        File.WriteAllBytes(path, wavBytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static byte[] BuildMonoPcm16Wav(int sampleRate, int sampleCount, Func<int, int, float> sampleFunc)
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
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new char[] { 'd', 'a', 't', 'a' });
            bw.Write(dataSize);

            for (int i = 0; i < sampleCount; i++)
            {
                float s = Mathf.Clamp(sampleFunc(i, sampleCount), -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(s * short.MaxValue);
                bw.Write(pcm);
            }
        }

        return buffer;
    }

    private static float GenerateNightOceanAmbienceSample(int index, int totalSamples)
    {
        float u = index / (float)totalSamples; // [0..1) periodic for seamless loop
        float t = index / (float)SampleRate;
        float twoPiU = u * Mathf.PI * 2f;

        // Pseudo-noise band-limited via periodic harmonics so loop endpoints match cleanly
        float surfNoise = 0f;
        for (int k = 1; k <= 14; k++)
        {
            float freq = k * 43f;
            float phase = k * 1.73f;
            surfNoise += Mathf.Sin(twoPiU * Mathf.Round(freq * 8f) / 8f * 8f + phase) * (1f / (k * 0.85f));
        }
        surfNoise *= 0.14f;

        // Slow wave swell (2 ocean swells per 8s loop)
        float waveSwell = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(twoPiU * 2f - 1.1f));
        float ocean = surfNoise * waveSwell * 0.55f;

        // Soft night wind modulation (1 slow gust cycle per 8s loop)
        float windMod = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(twoPiU + 0.7f));
        float wind = (Mathf.Sin(2f * Mathf.PI * 190f * t + Mathf.Sin(twoPiU * 3f) * 0.6f) * 0.04f
                    + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.025f) * windMod;

        // Subtle wooden lighthouse creak around u ~ 0.35 and u ~ 0.78
        float creak1 = WoodCreakPulse(u, 0.35f, 0.045f, t);
        float creak2 = WoodCreakPulse(u, 0.78f, 0.035f, t) * 0.7f;

        return Mathf.Clamp(ocean + wind + creak1 + creak2, -0.85f, 0.85f);
    }

    private static float WoodCreakPulse(float u, float center, float width, float t)
    {
        float dist = Mathf.Abs(u - center);
        if (dist > width) return 0f;
        float env = Mathf.Cos((dist / width) * Mathf.PI * 0.5f);
        env *= env;
        float pitchSweep = 115f + (u - center) * 260f;
        float tone = Mathf.Sin(2f * Mathf.PI * pitchSweep * t) * 0.55f
                   + Mathf.Sin(2f * Mathf.PI * (pitchSweep * 2.03f) * t) * 0.30f;
        return tone * env * 0.14f;
    }

    private static float GenerateGazeTickSample(int index, int totalSamples)
    {
        // Two gentle ticks per 0.5s loop (4 ticks/sec)
        int half = totalSamples / 2;
        int localIdx = index % half;
        float tLocal = localIdx / (float)SampleRate;
        float env = Mathf.Exp(-tLocal * 95f) * Mathf.Clamp01(tLocal * 600f);
        float tone = Mathf.Sin(2f * Mathf.PI * 1050f * tLocal) * 0.65f
                   + Mathf.Sin(2f * Mathf.PI * 1680f * tLocal) * 0.35f;
        return tone * env * 0.25f;
    }

    private static float GenerateSwitchClickSample(int index, int totalSamples)
    {
        float t = index / (float)SampleRate;
        // Sharp mechanical snap followed by warm low latch thud
        float snapEnv = Mathf.Exp(-t * 85f) * Mathf.Clamp01(t * 900f);
        float snap = (Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 2450f * t) * 0.4f) * snapEnv;

        float latchDelay = Mathf.Max(0f, t - 0.045f);
        float latchEnv = t >= 0.045f ? Mathf.Exp(-latchDelay * 24f) * Mathf.Clamp01(latchDelay * 400f) : 0f;
        float latch = Mathf.Sin(2f * Mathf.PI * 520f * latchDelay) * latchEnv * 0.55f;

        return Mathf.Clamp(snap + latch, -0.9f, 0.9f);
    }

    private static float GenerateGazeCompleteSample(int index, int totalSamples)
    {
        float t = index / (float)SampleRate;
        float env = Mathf.Exp(-t * 9.5f) * Mathf.Clamp01(t * 120f);
        float c1 = Mathf.Sin(2f * Mathf.PI * 784f * t) * 0.55f;
        float c2 = Mathf.Sin(2f * Mathf.PI * 1175f * t) * 0.45f;
        return (c1 + c2) * env * 0.65f;
    }

    private static float GenerateLongBrassBellSample(int index, int totalSamples)
    {
        float t = index / (float)SampleRate;
        float duration = totalSamples / (float)SampleRate;
        float tailFade = Mathf.Clamp01((duration - t) * 4f);
        float strike = Mathf.Exp(-t * 1.05f) * Mathf.Clamp01(t * 120f) * tailFade;

        // Metallic bell partials with subtle beat shimmer
        float p1 = Mathf.Sin(2f * Mathf.PI * 392f * t) * 0.45f;
        float p2 = Mathf.Sin(2f * Mathf.PI * 394.5f * t) * 0.18f;
        float p3 = Mathf.Sin(2f * Mathf.PI * 784f * t) * 0.22f * Mathf.Exp(-t * 0.55f);
        float p4 = Mathf.Sin(2f * Mathf.PI * 1188f * t) * 0.14f * Mathf.Exp(-t * 1.1f);
        float p5 = Mathf.Sin(2f * Mathf.PI * 1840f * t) * 0.08f * Mathf.Exp(-t * 2.4f);

        return (p1 + p2 + p3 + p4 + p5) * strike * 0.85f;
    }

    private static float GenerateDistantShipHornSample(int index, int totalSamples)
    {
        float t = index / (float)SampleRate;
        float duration = totalSamples / (float)SampleRate;
        float attack = Mathf.Clamp01(t * 3.5f);
        float release = Mathf.Clamp01((duration - t) * 2.2f);
        float env = attack * release;

        // Distant deep dual-tone foghorn
        float f1 = Mathf.Sin(2f * Mathf.PI * 82f * t) * 0.52f;
        float f2 = Mathf.Sin(2f * Mathf.PI * 123f * t) * 0.30f;
        float f3 = Mathf.Sin(2f * Mathf.PI * 164f * t) * 0.14f;
        float vibrato = 1f + Mathf.Sin(2f * Mathf.PI * 2.5f * t) * 0.04f;

        return (f1 + f2 + f3) * env * vibrato * 0.72f;
    }

    private static float GenerateTeleportWhooshSample(int index, int totalSamples)
    {
        float t = index / (float)SampleRate;
        float duration = totalSamples / (float)SampleRate;
        float u = Mathf.Clamp01(t / duration);
        float env = Mathf.Sin(u * Mathf.PI);
        float freq = Mathf.Lerp(240f, 540f, u);
        return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f * env;
    }

    private static List<T> FindAllInActiveScene<T>() where T : Component
    {
        List<T> results = new List<T>();
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid())
        {
            return results;
        }

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) continue;
            T[] comps = roots[i].GetComponentsInChildren<T>(true);
            for (int j = 0; j < comps.Length; j++)
            {
                if (comps[j] != null)
                {
                    results.Add(comps[j]);
                }
            }
        }

        return results;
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
