using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GazeOfTheKeeper
{
    [RequireComponent(typeof(GazeInteractable))]
    public class WaypointTeleport : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("References")]
        public Transform playerRig;
        public Image fadeOverlayImage;
        public Transform teleportDestination;
        public GameObject visualRoot;
        public AudioSource teleportAudio;

        [Header("Settings")]
        public float gazeDuration = 1.2f;
        public float fadeDuration = 0.2f;
        public float hideDistanceThreshold = 0.55f;
        public float maxGazeDistance = 20f;
        public float fallbackMaxDistance = 12f;
        public float fallbackMaxAngle = 14f;
        public bool stageUnlocked = false;
        public bool forceUnlockFirstWaypoint = true;

        private GazeInteractable gazeInteractable;
        private Renderer[] cachedRenderers;
        private Collider[] cachedColliders;
        private VRStandingHeight persistentRunner;
        private bool currentVisibilityState = true;

        private bool pointerHovering;
        private bool raycastHovering;
        private bool wasGazing;
        private bool wasRejectedLogged;
        private float gazeTimer;
        private Vector3 lastHitWorldPosition;
        private bool hasHitWorldPosition;

        private void Awake()
        {
            gazeInteractable = GetComponent(typeof(GazeInteractable)) as GazeInteractable;
            if (gazeInteractable != null)
            {
                gazeInteractable.gazeDuration = gazeDuration;
                gazeInteractable.externalTimerControl = true;
            }

            if (playerRig == null)
            {
                GameObject rigObj = GameObject.Find("PlayerRig");
                if (rigObj != null)
                {
                    playerRig = rigObj.transform;
                }
            }

            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            cachedColliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null)
                {
                    cachedColliders[i].isTrigger = false;
                }
            }

            EnsurePersistentRunner();
            RefreshState();
        }

        private void Start()
        {
            if (forceUnlockFirstWaypoint && !stageUnlocked && IsFirstWaypointName())
            {
                stageUnlocked = true;
                Debug.Log("[WaypointTeleport] Auto-unlock Waypoint 1 aktif pada '" + gameObject.name + "'.");
            }
            RefreshState();
        }

        private bool IsFirstWaypointName()
        {
            string lower = gameObject.name.ToLowerInvariant();
            return lower.Contains("wp1") ||
                   lower.Contains("waypoint1") ||
                   lower.Contains("waypoint 1") ||
                   lower.Contains("waypoint_1") ||
                   lower.Contains("fuse") ||
                   lower.Contains("sekring") ||
                   transform.GetSiblingIndex() == 0;
        }

        private void OnDisable()
        {
            ResetGazeProgress(wasGazing);
        }

        private void Update()
        {
            RefreshState();

            if (IsAnyTeleportRunning() || IsPlayerOnWaypoint())
            {
                ResetGazeProgress(wasGazing);
                wasRejectedLogged = false;
                return;
            }

            UpdateFallbackGazeDetection();

            bool isLookingAtWaypoint = pointerHovering || raycastHovering;

            if (!stageUnlocked)
            {
                if (isLookingAtWaypoint && !wasRejectedLogged)
                {
                    wasRejectedLogged = true;
                    Debug.Log("[WaypointTeleport] Tatapan masuk ke '" + gameObject.name + "' (stageUnlocked=false) - masih terkunci.");
                }
                else if (!isLookingAtWaypoint)
                {
                    wasRejectedLogged = false;
                }

                if (wasGazing)
                {
                    ResetGazeProgress(true);
                }
                return;
            }

            wasRejectedLogged = false;

            if (isLookingAtWaypoint)
            {
                if (!wasGazing)
                {
                    wasGazing = true;
                    Debug.Log("[WaypointTeleport] Tatapan mulai masuk ke '" + gameObject.name + "' | stageUnlocked=" + stageUnlocked);
                }

                gazeTimer += Time.deltaTime;
                float duration = Mathf.Max(0.05f, gazeDuration);
                float progress = Mathf.Clamp01(gazeTimer / duration);

                UpdateLoaderUI(Mathf.Max(0.01f, progress));

                if (gazeInteractable != null && gazeInteractable.tickAudio != null &&
                    !gazeInteractable.tickAudio.isPlaying && gazeTimer > 0.05f)
                {
                    gazeInteractable.tickAudio.Play();
                }

                if (gazeTimer >= duration)
                {
                    CompleteGazeTeleport();
                }
            }
            else if (wasGazing)
            {
                ResetGazeProgress(true);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (IsPlayerOnWaypoint() || IsAnyTeleportRunning())
            {
                return;
            }

            pointerHovering = true;
            if (eventData != null && eventData.pointerCurrentRaycast.isValid && eventData.pointerCurrentRaycast.worldPosition != Vector3.zero)
            {
                hasHitWorldPosition = true;
                lastHitWorldPosition = eventData.pointerCurrentRaycast.worldPosition;
            }

            if (!stageUnlocked)
            {
                if (!wasRejectedLogged)
                {
                    wasRejectedLogged = true;
                    Debug.Log("[WaypointTeleport] OnPointerEnter pada '" + gameObject.name + "' (stageUnlocked=false) - masih terkunci.");
                }
                return;
            }

            if (!wasGazing)
            {
                Debug.Log("[WaypointTeleport] OnPointerEnter pada '" + gameObject.name + "' | stageUnlocked=" + stageUnlocked);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pointerHovering = false;
        }

        public void SetUnlocked(bool unlocked)
        {
            stageUnlocked = unlocked;
            if (unlocked && gazeInteractable != null)
            {
                gazeInteractable.ResetInteraction();
            }
            if (!unlocked)
            {
                ResetGazeProgress(wasGazing);
            }
            RefreshState();
        }

        private void UpdateFallbackGazeDetection()
        {
            raycastHovering = false;

            Camera mainCam = GetActiveCamera();
            if (mainCam == null)
            {
                return;
            }

            Transform camTransform = mainCam.transform;

            RaycastHit[] hits = Physics.RaycastAll(camTransform.position, camTransform.forward, maxGazeDistance);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCol = hits[i].collider;
                if (hitCol != null && IsOwnOrRelatedCollider(hitCol))
                {
                    raycastHovering = true;
                    hasHitWorldPosition = true;
                    lastHitWorldPosition = hits[i].point;
                    return;
                }
            }

            if (stageUnlocked)
            {
                Vector3 targetCenter = transform.position + new Vector3(0f, 0.08f, 0f);
                Vector3 toTarget = targetCenter - camTransform.position;
                float dist = toTarget.magnitude;
                if (dist > 0.1f && dist < fallbackMaxDistance)
                {
                    float angle = Vector3.Angle(camTransform.forward, toTarget / dist);
                    if (angle < fallbackMaxAngle)
                    {
                        raycastHovering = true;
                        hasHitWorldPosition = true;
                        lastHitWorldPosition = targetCenter;
                    }
                }
            }
        }

        private Camera GetActiveCamera()
        {
            if (Camera.main != null)
            {
                return Camera.main;
            }
            if (playerRig != null)
            {
                return playerRig.GetComponentInChildren<Camera>();
            }
            return null;
        }

        private bool IsOwnOrRelatedCollider(Collider col)
        {
            Transform colTransform = col.transform;
            if (colTransform == transform || colTransform.IsChildOf(transform))
            {
                return true;
            }
            if (transform.parent != null && colTransform == transform.parent && colTransform.GetComponent(typeof(WaypointTeleport)) != null)
            {
                return true;
            }
            return false;
        }

        private void CompleteGazeTeleport()
        {
            Vector3 dest = teleportDestination != null ? teleportDestination.position : transform.position;
            Debug.Log("[WaypointTeleport] Teleport langsung dari '" + gameObject.name + "' ke X=" + dest.x + ", Z=" + dest.z);

            ResetGazeProgress(true);
            if (playerRig == null)
            {
                GameObject rigObj = GameObject.Find("PlayerRig");
                if (rigObj != null)
                {
                    playerRig = rigObj.transform;
                }
            }

            if (playerRig == null)
            {
Debug.LogWarning("[WaypointTeleport] playerRig tidak ditemukan.");
return;
}
if (teleportAudio != null)
{
teleportAudio.Play();
}
Vector3 nextPos = playerRig.position;
nextPos.x = dest.x;
nextPos.z = dest.z;
playerRig.position = nextPos;
OnTeleportCompleted();
}
private void OnTeleportCompleted()
{
if (gazeInteractable != null)
{
gazeInteractable.ResetInteraction();
}
RefreshState();
}
private VRStandingHeight EnsurePersistentRunner()
{
if (persistentRunner == null && playerRig != null)
{
persistentRunner = playerRig.GetComponent(typeof(VRStandingHeight)) as VRStandingHeight;
if (persistentRunner == null)
{
persistentRunner = playerRig.gameObject.AddComponent(typeof(VRStandingHeight)) as VRStandingHeight;
}
}
return persistentRunner;
}
private bool IsAnyTeleportRunning()
{
VRStandingHeight runner = EnsurePersistentRunner();
return runner != null && runner.IsTeleporting;
}
private void ResetGazeProgress(bool hideLoader)
{
pointerHovering = false;
raycastHovering = false;
wasGazing = false;
gazeTimer = 0f;
hasHitWorldPosition = false;
if (gazeInteractable != null && gazeInteractable.tickAudio != null && gazeInteractable.tickAudio.isPlaying)
{
gazeInteractable.tickAudio.Stop();
}
if (hideLoader)
{
if (GazeLoaderUI.Instance != null)
{
GazeLoaderUI.Instance.Hide();
}
if (gazeInteractable != null && gazeInteractable.progressImage != null)
{
gazeInteractable.progressImage.fillAmount = 0f;
}
}
}
private void UpdateLoaderUI(float progress)
{
Vector3 targetPos = hasHitWorldPosition ? lastHitWorldPosition : transform.position;
if (GazeLoaderUI.Instance != null)
{
GazeLoaderUI.Instance.SetProgress(progress, targetPos);
}
else if (gazeInteractable != null && gazeInteractable.progressImage != null)
{
gazeInteractable.progressImage.fillAmount = progress;
}
}
private void RefreshState()
{
bool playerOnWaypoint = IsPlayerOnWaypoint();
bool shouldBeActive = stageUnlocked && !playerOnWaypoint && !IsAnyTeleportRunning();
if (gazeInteractable != null && gazeInteractable.interactable != shouldBeActive)
{
gazeInteractable.SetInteractable(shouldBeActive);
}
if (currentVisibilityState != shouldBeActive)
{
ApplyVisualVisibility(shouldBeActive);
currentVisibilityState = shouldBeActive;
}
}
private bool IsPlayerOnWaypoint()
{
if (playerRig == null)
{
return false;
}
Vector3 targetPos = teleportDestination != null ? teleportDestination.position : transform.position;
float dx = playerRig.position.x - targetPos.x;
float dz = playerRig.position.z - targetPos.z;
return (dx * dx + dz * dz) <= (hideDistanceThreshold * hideDistanceThreshold);
}
private void ApplyVisualVisibility(bool visible)
{
if (visualRoot != null)
{
visualRoot.SetActive(visible);
}
else if (cachedRenderers != null)
{
for (int i = 0; i < cachedRenderers.Length; i++)
{
if (cachedRenderers[i] != null)
{
cachedRenderers[i].enabled = visible;
}
}
}
if (cachedColliders != null)
{
for (int i = 0; i < cachedColliders.Length; i++)
{
if (cachedColliders[i] != null)
{
cachedColliders[i].enabled = visible;
}
}
}
}
}
}