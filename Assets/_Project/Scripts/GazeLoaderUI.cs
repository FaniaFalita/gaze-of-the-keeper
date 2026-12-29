using UnityEngine;
using UnityEngine.UI;

public class GazeLoaderUI : MonoBehaviour
{
    public static GazeLoaderUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField]
    private Image radialProgressImage;

    [SerializeField]
    private GameObject visualRoot;

    [SerializeField]
    private Transform targetCamera;

    [Header("Placement & Scale")]
    [SerializeField]
    private float defaultDistance = 1.8f;

    [SerializeField]
    private float minDistance = 0.65f;

    [SerializeField]
    private float maxDistance = 8.0f;

    [SerializeField]
    private float depthOffsetFactor = 0.92f;

    [SerializeField]
    private float scalePerMeter = 0.0008f;

    [SerializeField]
    private Vector3 localScreenOffset = Vector3.zero;

    [SerializeField]
    private LayerMask raycastMask = ~0;

    private bool hasExplicitTarget;
    private Vector3 explicitTargetPosition;
    private bool forceVisible;
    private Vector3 lastOwnerTargetPosition;
    private float lastProgressTime = -10f;

    public Image RadialProgressImage
    {
        get { return radialProgressImage; }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ConfigureRadialImage();
        ResolveCamera();
        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LateUpdate()
    {
        if (radialProgressImage == null)
        {
            return;
        }

        if (!forceVisible && Time.unscaledTime - lastProgressTime > 0.25f && radialProgressImage.fillAmount > 0f)
        {
            radialProgressImage.fillAmount = 0f;
            hasExplicitTarget = false;
        }

        float currentFill = radialProgressImage.fillAmount;
        bool shouldShow = forceVisible || currentFill > 0.001f;

        SetVisible(shouldShow);

        if (shouldShow)
        {
            UpdateTransformNearTarget();
        }
        else
        {
            hasExplicitTarget = false;
        }
    }

    public void SetProgress(float progress)
    {
        hasExplicitTarget = false;
        lastProgressTime = Time.unscaledTime;
        ApplyProgress(progress);
    }

    public void SetProgress(float progress, Vector3 targetWorldPosition)
    {
        hasExplicitTarget = true;
        explicitTargetPosition = targetWorldPosition;
        lastOwnerTargetPosition = targetWorldPosition;
        lastProgressTime = Time.unscaledTime;
        ApplyProgress(progress);
    }

    public void Show(Vector3 targetWorldPosition, float progress = 0f)
    {
        forceVisible = true;
        SetProgress(progress, targetWorldPosition);
        SetVisible(true);
        UpdateTransformNearTarget();
    }

    public void Hide()
    {
        if (Time.unscaledTime - lastProgressTime < 0.08f)
        {
            return;
        }

        forceVisible = false;
        hasExplicitTarget = false;
        if (radialProgressImage != null)
        {
            radialProgressImage.fillAmount = 0f;
        }
        SetVisible(false);
    }

    public void Configure(Image progressImage, GameObject rootVisual, Transform cameraTransform)
    {
        radialProgressImage = progressImage;
        visualRoot = rootVisual;
        targetCamera = cameraTransform;
        ConfigureRadialImage();
    }

    private void ApplyProgress(float progress)
    {
        if (radialProgressImage == null)
        {
            return;
        }

        float clamped = Mathf.Clamp01(progress);
        radialProgressImage.fillAmount = clamped;

        if (clamped <= 0.001f && !forceVisible)
        {
            SetVisible(false);
        }
        else
        {
            SetVisible(true);
            UpdateTransformNearTarget();
        }
    }

    private void ConfigureRadialImage()
    {
        if (radialProgressImage == null)
        {
            return;
        }

        radialProgressImage.type = Image.Type.Filled;
        radialProgressImage.fillMethod = Image.FillMethod.Radial360;
        radialProgressImage.fillOrigin = (int)Image.Origin360.Top;
        radialProgressImage.fillClockwise = true;
        radialProgressImage.raycastTarget = false;
    }

    private void ResolveCamera()
    {
        if (targetCamera == null && Camera.main != null)
        {
            targetCamera = Camera.main.transform;
        }
    }

    private void SetVisible(bool visible)
    {
        if (visualRoot != null)
        {
            if (visualRoot.activeSelf != visible)
            {
                visualRoot.SetActive(visible);
            }
        }
        else if (radialProgressImage != null)
        {
            if (radialProgressImage.enabled != visible)
            {
                radialProgressImage.enabled = visible;
            }
        }
    }

    private void UpdateTransformNearTarget()
    {
        ResolveCamera();
        if (targetCamera == null)
        {
            return;
        }

        Vector3 targetPoint = ResolveTargetWorldPosition();
        Vector3 toTarget = targetPoint - targetCamera.position;
        float distance = toTarget.magnitude;

        Vector3 direction;
        if (distance > 0.01f)
        {
            direction = toTarget / distance;
        }
        else
        {
            direction = targetCamera.forward;
            distance = defaultDistance;
        }

        float displayDistance = Mathf.Clamp(distance * depthOffsetFactor, minDistance, maxDistance);
        Vector3 basePosition = targetCamera.position + direction * displayDistance;
        Quaternion lookRotation = Quaternion.LookRotation(direction, targetCamera.up);

        transform.position = basePosition + (lookRotation * (localScreenOffset * displayDistance));
        transform.rotation = lookRotation;

        float scale = Mathf.Max(0.0001f, displayDistance * scalePerMeter);
        transform.localScale = new Vector3(scale, scale, scale);
    }

    private Vector3 ResolveTargetWorldPosition()
    {
        if (hasExplicitTarget)
        {
            return explicitTargetPosition;
        }

        UnityEngine.EventSystems.RaycastResult gvrRaycast = GvrPointerInputModule.CurrentRaycastResult;
        if (gvrRaycast.isValid && gvrRaycast.worldPosition != Vector3.zero)
        {
            return gvrRaycast.worldPosition;
        }

        Ray ray = new Ray(targetCamera.position, targetCamera.forward);
        RaycastHit hit;
        int uiLayer = LayerMask.NameToLayer("UI");
        int mask = uiLayer >= 0 ? (raycastMask.value & ~(1 << uiLayer)) : raycastMask.value;

        if (Physics.Raycast(ray, out hit, maxDistance, mask))
        {
            return hit.point;
        }

        return targetCamera.position + targetCamera.forward * defaultDistance;
    }
}