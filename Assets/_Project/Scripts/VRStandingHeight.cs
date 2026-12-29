using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace GazeOfTheKeeper
{
    /// <summary>
    /// Ensures Main Camera and UI Camera maintain a standing eye height (default 1.55m)
    /// above the floor even when GvrEditorEmulator or Cardboard XR overwrites camera localPosition.
    /// Also hosts persistent teleport fade coroutines so teleportation never halts if a waypoint hides.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class VRStandingHeight : MonoBehaviour
    {
        public float standingEyeHeight = 1.55f;
        public Transform mainCameraTransform;
        public Transform uiCameraTransform;

        public bool IsTeleporting { get; private set; }

        private void Awake()
        {
            IsTeleporting = false;
            ResolveCameras();
            ApplyStandingHeight();
        }

        private void LateUpdate()
        {
            ApplyStandingHeight();
        }

        public void ApplyStandingHeight()
        {
            ResolveCameras();
            if (mainCameraTransform == null)
            {
                return;
            }

            Vector3 camLocal = mainCameraTransform.localPosition;
            if (camLocal.y < standingEyeHeight * 0.5f)
            {
                camLocal.y += standingEyeHeight;
                mainCameraTransform.localPosition = camLocal;
            }

            if (uiCameraTransform != null)
            {
                if (uiCameraTransform.parent == mainCameraTransform)
                {
                    uiCameraTransform.localPosition = Vector3.zero;
                    uiCameraTransform.localRotation = Quaternion.identity;
                }
                else
                {
                    uiCameraTransform.localPosition = mainCameraTransform.localPosition;
                    uiCameraTransform.localRotation = mainCameraTransform.localRotation;
                }
            }
        }

        /// <summary>
        /// Runs the fade-to-black, PlayerRig X/Z relocation (preserving standing height),
        /// and fade-back-in sequence on this persistent PlayerRig component.
        /// </summary>
        public void ExecuteTeleport(
            Vector3 targetWorldPosition,
            Image fadeOverlayImage,
            float fadeDuration,
            AudioSource teleportAudio,
            Action onComplete)
        {
            if (IsTeleporting)
            {
                return;
            }

            StartCoroutine(TeleportSequence(targetWorldPosition, fadeOverlayImage, fadeDuration, teleportAudio, onComplete));
        }

        private IEnumerator TeleportSequence(
            Vector3 targetWorldPosition,
            Image fadeOverlayImage,
            float fadeDuration,
            AudioSource teleportAudio,
            Action onComplete)
        {
            IsTeleporting = true;

            yield return FadeOverlay(fadeOverlayImage, 1f, fadeDuration);

            ResolveCameras();
            float preservedRigY = transform.position.y;
            float preservedCamLocalY = (mainCameraTransform != null && mainCameraTransform.parent == transform && mainCameraTransform.localPosition.y > 0.5f)
                ? mainCameraTransform.localPosition.y
                : standingEyeHeight;

            transform.position = new Vector3(targetWorldPosition.x, preservedRigY, targetWorldPosition.z);

            if (mainCameraTransform != null && mainCameraTransform.parent == transform)
            {
                Vector3 camLocal = mainCameraTransform.localPosition;
                if (camLocal.y < 0.5f)
                {
                    camLocal.y = preservedCamLocalY;
                    mainCameraTransform.localPosition = camLocal;
                }
            }

            ApplyStandingHeight();

            if (teleportAudio != null)
            {
                teleportAudio.Play();
            }

            yield return null;
            yield return FadeOverlay(fadeOverlayImage, 0f, fadeDuration);

            IsTeleporting = false;

            if (onComplete != null)
            {
                onComplete.Invoke();
            }
        }

        private IEnumerator FadeOverlay(Image fadeOverlayImage, float targetAlpha, float fadeDuration)
        {
            if (fadeOverlayImage == null)
            {
                yield break;
            }

            float startAlpha = fadeOverlayImage.color.a;
            float duration = Mathf.Max(0.01f, fadeDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                Color c = fadeOverlayImage.color;
                c.a = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
                fadeOverlayImage.color = c;
                yield return null;
            }

            Color finalColor = fadeOverlayImage.color;
            finalColor.a = targetAlpha;
            fadeOverlayImage.color = finalColor;
        }

        private void ResolveCameras()
        {
            if (mainCameraTransform == null && Camera.main != null)
            {
                mainCameraTransform = Camera.main.transform;
            }

            if (uiCameraTransform == null)
            {
                Transform found = transform.Find("UI Camera");
                if (found == null && mainCameraTransform != null)
                {
                    found = mainCameraTransform.Find("UI Camera");
                }
                uiCameraTransform = found;
            }
        }
    }
}
