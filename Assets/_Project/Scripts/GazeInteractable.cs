using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GazeOfTheKeeper
{
    public class GazeInteractable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static readonly List<GazeInteractable> ActiveList = new List<GazeInteractable>();
        private static int lastEvaluatedFrame = -1;
        private static GazeInteractable bestFrameTarget;
        private static GazeInteractable lastLoggedTarget;
        private static VRStandingHeight cachedStandingHeight;

        [Header("Gaze Settings")]
        public float gazeDuration = 1.5f;
        public bool interactable = true;
        public bool requireActiveStage = true;
        public bool externalTimerControl = false;
        public float maxGazeDistance = 12f;
        public float fallbackMaxAngle = 14f;
        public UnityEvent onGazeComplete = new UnityEvent();

        [Header("Optional Fallback UI")]
        public Image progressImage;

        [Header("Active Emission Pulse")]
        public Renderer[] pulseRenderers;
        public Color pulseEmissionColor = new Color(1f, 0.72f, 0.2f, 1f);
        public float pulseSpeed = 3.2f;
        public float minPulseIntensity = 0.22f;
        public float maxPulseIntensity = 1.05f;
        public float hoverEmissionIntensity = 1.45f;

        [Header("Optional Audio")]
        public AudioSource tickAudio;
        public AudioSource completeAudio;

        private float gazeTimer;
        private bool pointerLooking;
        private bool wasLooking;
        private bool completed;
        private Vector3 lastPointerWorldPos;
        private bool hasPointerWorldPos;
        private bool isWaypointObject;

        private Material[] runtimeMaterials;
        private Color[] originalEmissionColors;
        private bool[] originallyHadEmission;
        private bool emissionInitialized;

        public bool IsCompleted
        {
            get { return completed; }
        }

        public bool CanInteract
        {
            get { return interactable && !completed; }
        }

        private void OnEnable()
        {
            if (!ActiveList.Contains(this))
            {
                ActiveList.Add(this);
            }
        }

        private void Awake()
        {
            isWaypointObject = (GetComponent("WaypointTeleport") != null);

            if (gameObject.name.Contains("Recenter"))
            {
                maxGazeDistance = Mathf.Max(maxGazeDistance, 3.0f);
                fallbackMaxAngle = Mathf.Max(fallbackMaxAngle, 5.0f);
            }
            else if (gameObject.name.Contains("Fuse Switch"))
            {
                // Hanya bisa dinyalakan dari jarak dekat (sekitar Waypoint_1_FusePanel)
                maxGazeDistance = 2.5f;
                fallbackMaxAngle = 12.0f;
            }
            else if (fallbackMaxAngle < 10.0f)
            {
                fallbackMaxAngle = 10.0f;
            }

            InitializeEmissionCache();
            RefreshEmission(0f);
        }

        private void Start()
        {
            if (gameObject.name == "Fuse Switch 1")
            {
                Camera cam = ResolveViewerCamera();
                Debug.Log("[GazeInteractable] FIX tinggi mata aktif | Kamera=" + (cam != null ? cam.name : "NULL")
                    + " | interactable=" + interactable
                    + " | maxDist=" + maxGazeDistance);
            }
        }

        private void OnDisable()
        {
            ActiveList.Remove(this);
            if (bestFrameTarget == this)
            {
                bestFrameTarget = null;
            }
            if (wasLooking || pointerLooking)
            {
                CancelActiveGaze();
            }
            RestoreOriginalEmission();
        }

        private static Camera ResolveViewerCamera()
        {
            if (Camera.main != null && Camera.main.name != "UI Camera")
            {
                return Camera.main;
            }
            GameObject mainCamObj = GameObject.Find("Main Camera");
            if (mainCamObj != null)
            {
                Camera c = mainCamObj.GetComponent(typeof(Camera)) as Camera;
                if (c != null)
                {
                    return c;
                }
            }
            GameObject rigObj = GameObject.Find("PlayerRig");
            if (rigObj != null)
            {
                Camera[] cams = rigObj.GetComponentsInChildren<Camera>(true);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].name != "UI Camera")
                    {
                        return cams[i];
                    }
                }
            }
            return null;
        }

        private static void EnsureEyeHeightApplied()
        {
            // GvrEditorEmulator mereset localPosition kamera ke ~0 di Update(),
            // dan VRStandingHeight baru mengembalikan tinggi mata 1.55m di LateUpdate().
            // Panggil ApplyStandingHeight() lebih dulu supaya raycast selalu keluar dari tinggi mata.
            if (cachedStandingHeight == null)
            {
                cachedStandingHeight = FindObjectOfType<VRStandingHeight>();
            }
            if (cachedStandingHeight != null)
            {
                cachedStandingHeight.ApplyStandingHeight();
            }
        }

        private bool IsWithinGazeDistance(Camera cam)
        {
            if (cam == null)
            {
                return false;
            }
            EnsureEyeHeightApplied();
            float dist = Vector3.Distance(cam.transform.position, GetTargetCenter());
            return dist <= maxGazeDistance;
        }

        private static void EvaluateBestTargetThisFrame()
        {
            if (lastEvaluatedFrame == Time.frameCount)
            {
                return;
            }
            lastEvaluatedFrame = Time.frameCount;
            bestFrameTarget = null;

            Camera cam = ResolveViewerCamera();
            if (cam == null)
            {
                return;
            }

            EnsureEyeHeightApplied();

            Transform camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;

            float maxRayDist = 15f;
            for (int j = 0; j < ActiveList.Count; j++)
            {
                GazeInteractable item = ActiveList[j];
                if (item != null && !item.isWaypointObject && !item.externalTimerControl && item.CanInteract)
                {
                    if (item.maxGazeDistance > maxRayDist)
                    {
                        maxRayDist = item.maxGazeDistance;
                    }
                }
            }

            RaycastHit[] hits = Physics.RaycastAll(camPos, camFwd, maxRayDist);
            float bestHitDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null)
                {
                    continue;
                }

                for (int j = 0; j < ActiveList.Count; j++)
                {
                    GazeInteractable item = ActiveList[j];
                    if (item == null || item.isWaypointObject || item.externalTimerControl || !item.CanInteract)
                    {
                        continue;
                    }
                    if (hits[i].distance > item.maxGazeDistance)
                    {
                        continue;
                    }
                    if (col.transform == item.transform || col.transform.IsChildOf(item.transform))
                    {
                        if (hits[i].distance < bestHitDist)
                        {
                            bestHitDist = hits[i].distance;
                            bestFrameTarget = item;
                            item.hasPointerWorldPos = true;
                            item.lastPointerWorldPos = hits[i].point;
                        }
                    }
                }
            }

            if (bestFrameTarget == null)
            {
                float bestScore = float.MaxValue;
                for (int j = 0; j < ActiveList.Count; j++)
                {
                    GazeInteractable item = ActiveList[j];
                    if (item == null || item.isWaypointObject || item.externalTimerControl || !item.CanInteract)
                    {
                        continue;
                    }

                    Vector3 center = item.GetTargetCenter();
                    Vector3 toTarget = center - camPos;
                    float dist = toTarget.magnitude;
                    if (dist <= 0.08f || dist > item.maxGazeDistance)
                    {
                        continue;
                    }

                    float angle = Vector3.Angle(camFwd, toTarget / dist);
                    float score = angle + dist * 0.6f;
                    if (angle <= item.fallbackMaxAngle && score < bestScore)
                    {
                        bestScore = score;
                        bestFrameTarget = item;
                        item.hasPointerWorldPos = true;
                        item.lastPointerWorldPos = center;
                    }
                }
            }

            if (bestFrameTarget != lastLoggedTarget)
            {
                lastLoggedTarget = bestFrameTarget;
                if (bestFrameTarget != null)
                {
                    Debug.Log("[GazeInteractable] Target aktif: '" + bestFrameTarget.gameObject.name + "'");
                }
            }
        }

        private void LateUpdate()
        {
            UpdateEmissionPulse();

            if (isWaypointObject || externalTimerControl || !CanInteract)
            {
                if (wasLooking)
                {
                    CancelActiveGaze();
                }
                return;
            }

            Camera cam = ResolveViewerCamera();
            if (!IsWithinGazeDistance(cam))
            {
                pointerLooking = false;
                if (wasLooking)
                {
                    CancelActiveGaze();
                }
                return;
            }

            EvaluateBestTargetThisFrame();
            bool isLookingNow = (bestFrameTarget == this) || (bestFrameTarget == null && pointerLooking);

            if (isLookingNow)
            {
                if (!wasLooking)
                {
                    wasLooking = true;
                    gazeTimer = 0f;
                    Debug.Log("[GazeInteractable] Mulai menatap '" + gameObject.name + "'");
                }

                gazeTimer += Time.deltaTime;
                float duration = Mathf.Max(0.05f, gazeDuration);
                float progress = Mathf.Clamp01(gazeTimer / duration);

                UpdateLoaderProgress(Mathf.Max(0.01f, progress));

                if (tickAudio != null && !tickAudio.isPlaying && gazeTimer > 0.05f)
                {
                    tickAudio.Play();
                }

                if (gazeTimer >= duration)
                {
                    CompleteGaze();
                }
            }
            else if (wasLooking)
            {
                CancelActiveGaze();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (isWaypointObject || externalTimerControl || !CanInteract)
            {
                return;
            }

            if (!IsWithinGazeDistance(ResolveViewerCamera()))
            {
                pointerLooking = false;
                return;
            }

            pointerLooking = true;

            if (eventData != null && eventData.pointerCurrentRaycast.isValid && eventData.pointerCurrentRaycast.worldPosition != Vector3.zero)
            {
                hasPointerWorldPos = true;
                lastPointerWorldPos = eventData.pointerCurrentRaycast.worldPosition;
            }
            else
            {
                hasPointerWorldPos = false;
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (isWaypointObject || externalTimerControl)
            {
                return;
            }
            pointerLooking = false;
        }

        private Vector3 GetTargetCenter()
        {
            if (pulseRenderers != null && pulseRenderers.Length > 0 && pulseRenderers[0] != null)
            {
                return pulseRenderers[0].bounds.center;
            }
            return transform.position;
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (!value && (wasLooking || pointerLooking))
            {
                CancelActiveGaze();
            }
            if (!CanInteract)
            {
                RestoreOriginalEmission();
            }
        }

        public void ResetInteraction()
        {
            completed = false;
            gazeTimer = 0f;
            pointerLooking = false;
            wasLooking = false;
            hasPointerWorldPos = false;
            if (CanInteract)
            {
                UpdateEmissionPulse();
            }
            else
            {
                RestoreOriginalEmission();
            }
        }

        private void CompleteGaze()
        {
            Debug.Log("[GazeInteractable] Selesai menatap '" + gameObject.name + "'");
            completed = true;
            pointerLooking = false;
            wasLooking = false;
            gazeTimer = 0f;
            if (tickAudio != null && tickAudio.isPlaying)
            {
                tickAudio.Stop();
            }
            if (completeAudio != null)
            {
                completeAudio.Play();
            }
            HideLoader();
            RestoreOriginalEmission();
            if (onGazeComplete != null)
            {
                onGazeComplete.Invoke();
            }
        }

        private void CancelActiveGaze()
        {
            pointerLooking = false;
            wasLooking = false;
            gazeTimer = 0f;
            hasPointerWorldPos = false;
            HideLoader();
            if (tickAudio != null && tickAudio.isPlaying)
            {
                tickAudio.Stop();
            }
        }

        private void UpdateLoaderProgress(float progress)
        {
            Vector3 targetPos = hasPointerWorldPos ? lastPointerWorldPos : GetTargetCenter();
            if (GazeLoaderUI.Instance != null)
            {
                GazeLoaderUI.Instance.SetProgress(progress, targetPos);
            }
            else if (progressImage != null)
            {
                progressImage.fillAmount = progress;
            }
        }

        private void HideLoader()
        {
            if (GazeLoaderUI.Instance != null)
            {
                GazeLoaderUI.Instance.Hide();
            }
            if (progressImage != null)
            {
                progressImage.fillAmount = 0f;
            }
        }

        private void InitializeEmissionCache()
        {
            if (emissionInitialized)
            {
                return;
            }
            if (pulseRenderers == null || pulseRenderers.Length == 0)
            {
                Component[] found = GetComponentsInChildren(typeof(Renderer), true);
                pulseRenderers = new Renderer[found.Length];
                for (int i = 0; i < found.Length; i++)
                {
                    pulseRenderers[i] = found[i] as Renderer;
                }
            }
            int count = pulseRenderers != null ? pulseRenderers.Length : 0;
            runtimeMaterials = new Material[count];
            originalEmissionColors = new Color[count];
            originallyHadEmission = new bool[count];
            for (int i = 0; i < count; i++)
            {
                Renderer rend = pulseRenderers[i];
                if (rend == null)
                {
                    continue;
                }
                Material mat = rend.material;
                runtimeMaterials[i] = mat;
                if (mat != null)
                {
                    originallyHadEmission[i] = mat.IsKeywordEnabled("_EMISSION");
                    originalEmissionColors[i] = mat.HasProperty("_EmissionColor")
                        ? mat.GetColor("_EmissionColor")
                        : Color.black;
                }
            }
            emissionInitialized = true;
        }

        private void UpdateEmissionPulse()
        {
            if (!emissionInitialized)
            {
                InitializeEmissionCache();
            }
            if (!CanInteract)
            {
                RestoreOriginalEmission();
                return;
            }
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
            float intensity = wasLooking
                ? hoverEmissionIntensity
                : Mathf.Lerp(minPulseIntensity, maxPulseIntensity, wave);
            RefreshEmission(intensity);
        }

        private void RefreshEmission(float intensity)
        {
            if (runtimeMaterials == null)
            {
                return;
            }
            Color targetColor = pulseEmissionColor * intensity;
            for (int i = 0; i < runtimeMaterials.Length; i++)
            {
                Material mat = runtimeMaterials[i];
                if (mat == null || !mat.HasProperty("_EmissionColor"))
                {
                    continue;
                }
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", targetColor);
            }
        }

        private void RestoreOriginalEmission()
        {
            if (runtimeMaterials == null)
            {
                return;
            }
            for (int i = 0; i < runtimeMaterials.Length; i++)
            {
                Material mat = runtimeMaterials[i];
                if (mat == null || !mat.HasProperty("_EmissionColor"))
                {
                    continue;
                }
                mat.SetColor("_EmissionColor", originalEmissionColors[i]);
                if (!originallyHadEmission[i])
                {
                    mat.DisableKeyword("_EMISSION");
                }
            }
        }
    }
}