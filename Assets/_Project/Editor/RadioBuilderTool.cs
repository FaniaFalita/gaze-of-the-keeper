using UnityEditor;
using UnityEngine;

namespace GazeOfTheKeeper
{
    public static class RadioBuilderTool
    {
        [MenuItem("Gaze of the Keeper/Tambah Radio di Meja Peta")]
        public static void CreateRetroRadioOnChartDesk()
        {
            GameObject existing = GameObject.Find("RetroRadio");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject deskGroup = GameObject.Find("ChartWorkDesk_Group");
            GameObject radio = new GameObject("RetroRadio");
            Undo.RegisterCreatedObjectUndo(radio, "Create Retro Radio");

            if (deskGroup != null)
            {
                radio.transform.SetParent(deskGroup.transform, false);
                // Sisi kanan atas meja (permukaan meja y = 0.78), di sebelah kanan Sea Map
                radio.transform.localPosition = new Vector3(0.62f, 0.78f, 0.12f);
                radio.transform.localRotation = Quaternion.Euler(0f, -155f, 0f);
            }
            else
            {
                radio.transform.position = new Vector3(2.52f, 0.78f, -1.38f);
                radio.transform.rotation = Quaternion.Euler(0f, -155f, 0f);
            }

            // Palette selaras dengan ruang mercusuar (kayu gelap, kuningan, besi, amber)
            Material woodMat = CreateStandardMaterial("M_Radio_Wood", new Color(0.24f, 0.14f, 0.08f, 1f), 0.1f, 0.25f, Color.black);
            Material brassMat = CreateStandardMaterial("M_Radio_Brass", new Color(0.76f, 0.56f, 0.22f, 1f), 0.85f, 0.55f, Color.black);
            Material darkIronMat = CreateStandardMaterial("M_Radio_Iron", new Color(0.12f, 0.13f, 0.15f, 1f), 0.65f, 0.4f, Color.black);
            Material dialGlowMat = CreateStandardMaterial("M_Radio_Dial", new Color(0.95f, 0.72f, 0.30f, 1f), 0.1f, 0.6f, new Color(0.9f, 0.55f, 0.15f, 1f) * 0.65f);
            Material indicatorMat = CreateStandardMaterial("M_Radio_Indicator", new Color(0.9f, 0.15f, 0.15f, 1f), 0.1f, 0.7f, new Color(0.9f, 0.15f, 0.15f, 1f) * 0.4f);

            // Body utama kayu
            CreatePart(radio.transform, "RadioBody", PrimitiveType.Cube,
                new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.36f, 0.22f, 0.18f), woodMat);

            // Frame depan kuningan
            CreatePart(radio.transform, "FrontBrassFrame", PrimitiveType.Cube,
                new Vector3(0f, 0.11f, 0.088f), Vector3.zero, new Vector3(0.33f, 0.18f, 0.015f), brassMat);

            // Panel dalam besi gelap
            CreatePart(radio.transform, "FrontFace", PrimitiveType.Cube,
                new Vector3(0f, 0.11f, 0.094f), Vector3.zero, new Vector3(0.30f, 0.155f, 0.01f), darkIronMat);

            // Speaker grille kiri (4 garis kuningan)
            for (int i = 0; i < 4; i++)
            {
                float y = 0.072f + i * 0.025f;
                CreatePart(radio.transform, "SpeakerSlat_" + i, PrimitiveType.Cube,
                    new Vector3(-0.068f, y, 0.101f), Vector3.zero, new Vector3(0.125f, 0.01f, 0.008f), brassMat);
            }

            // Layar frekuensi amber di kanan atas
            CreatePart(radio.transform, "TuningDial", PrimitiveType.Cube,
                new Vector3(0.068f, 0.145f, 0.10f), Vector3.zero, new Vector3(0.12f, 0.048f, 0.008f), dialGlowMat);

            // Jarum frekuensi tipis
            CreatePart(radio.transform, "DialNeedle", PrimitiveType.Cube,
                new Vector3(0.062f, 0.145f, 0.105f), Vector3.zero, new Vector3(0.006f, 0.044f, 0.005f), darkIronMat);

            // 2 Kenop kuningan kanan bawah
            CreatePart(radio.transform, "Knob_Volume", PrimitiveType.Cylinder,
                new Vector3(0.038f, 0.075f, 0.106f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.014f, 0.036f), brassMat);
            CreatePart(radio.transform, "Knob_Tune", PrimitiveType.Cylinder,
                new Vector3(0.098f, 0.075f, 0.106f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.014f, 0.036f), brassMat);

            // Lampu indikator ON/OFF di kanan atas
            GameObject indicator = CreatePart(radio.transform, "RadioIndicator", PrimitiveType.Sphere,
                new Vector3(0.128f, 0.182f, 0.10f), Vector3.zero, new Vector3(0.024f, 0.024f, 0.024f), indicatorMat);

            // Antena kuningan di atas
            CreatePart(radio.transform, "AntennaBase", PrimitiveType.Cylinder,
                new Vector3(0.12f, 0.228f, -0.02f), Vector3.zero, new Vector3(0.028f, 0.012f, 0.028f), brassMat);
            CreatePart(radio.transform, "AntennaRod", PrimitiveType.Cylinder,
                new Vector3(0.135f, 0.35f, -0.02f), new Vector3(0f, 0f, -8f), new Vector3(0.008f, 0.13f, 0.008f), brassMat);

            // Kaki karet kecil
            float[] footX = { -0.14f, 0.14f };
            float[] footZ = { -0.06f, 0.06f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    CreatePart(radio.transform, "Foot_" + ix + "_" + iz, PrimitiveType.Cube,
                        new Vector3(footX[ix], 0.008f, footZ[iz]), Vector3.zero, new Vector3(0.04f, 0.016f, 0.04f), darkIronMat);
                }
            }

            // BoxCollider pada parent untuk target gaze yang nyaman
            BoxCollider col = radio.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.11f, 0f);
            col.size = new Vector3(0.42f, 0.28f, 0.24f);

            // Pasang GazeInteractable + AudioSource + RadioInteractable
            GazeInteractable gaze = radio.AddComponent<GazeInteractable>();
            gaze.gazeDuration = 1.2f;
            gaze.maxGazeDistance = 3.5f;
            gaze.fallbackMaxAngle = 12f;
            gaze.pulseEmissionColor = new Color(1f, 0.68f, 0.22f, 1f);
            gaze.minPulseIntensity = 0.08f;
            gaze.maxPulseIntensity = 0.35f;
            gaze.hoverEmissionIntensity = 0.85f;
            // Hanya pulse frame & dial agar body kayu tetap natural
            Renderer bodyRend = radio.transform.Find("FrontBrassFrame").GetComponent<Renderer>();
            gaze.pulseRenderers = new Renderer[] { bodyRend };

            AudioSource audio = radio.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = 0.75f;

            RadioInteractable radioScript = radio.AddComponent<RadioInteractable>();
            radioScript.indicatorRenderer = indicator.GetComponent<Renderer>();

            Selection.activeGameObject = radio;
            EditorUtility.DisplayDialog("Radio Selesai Dibuat!",
                "Objek 'RetroRadio' sudah terpasang di atas Meja Peta.\n\nTinggal drag file lagu kamu (.mp3/.wav/.ogg) ke kolom 'Music Clip' pada komponen Radio Interactable di Inspector!",
                "OK");
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;

            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                Object.DestroyImmediate(c);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
            return go;
        }

        private static Material CreateStandardMaterial(string name, Color albedo, float metallic, float smoothness, Color emission)
        {
            string folder = "Assets/_Project/Materials";
            string path = folder + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            Material mat = new Material(Shader.Find("Standard"));
            mat.name = name;
            mat.color = albedo;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);
            if (emission != Color.black)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            if (AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }
    }
}