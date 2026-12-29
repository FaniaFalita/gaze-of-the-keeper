using UnityEngine;

namespace GazeOfTheKeeper
{
    [RequireComponent(typeof(GazeInteractable))]
    [RequireComponent(typeof(AudioSource))]
    public class RadioInteractable : MonoBehaviour
    {
        [Header("Radio Audio")]
        public AudioClip musicClip;
        [Range(0f, 1f)]
        public float volume = 0.7f;
        public bool loopMusic = true;
        public bool pauseInsteadOfStop = false;
        [Range(0f, 1f)]
        public float spatialBlend = 0.85f;

        [Header("Gaze Settings")]
        public float gazeDuration = 1.2f;
        public float maxGazeDistance = 3.5f;

        [Header("Optional Indicator")]
        public Renderer indicatorRenderer;
        public Color onColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        public Color offColor = new Color(0.9f, 0.15f, 0.15f, 1f);

        private GazeInteractable gaze;
        private AudioSource audioSource;
        private bool isPlaying;

        private void Awake()
        {
            gaze = GetComponent<GazeInteractable>();
            audioSource = GetComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.loop = loopMusic;
            audioSource.volume = volume;
            audioSource.spatialBlend = spatialBlend;
            if (musicClip != null)
            {
                audioSource.clip = musicClip;
            }

            if (gaze != null)
            {
                gaze.gazeDuration = gazeDuration;
                gaze.maxGazeDistance = maxGazeDistance;
                gaze.fallbackMaxAngle = 12f;
                gaze.interactable = true;
                gaze.onGazeComplete.AddListener(ToggleRadio);
            }

            UpdateIndicator(false);
        }

        private void OnDestroy()
        {
            if (gaze != null)
            {
                gaze.onGazeComplete.RemoveListener(ToggleRadio);
            }
        }

        public void ToggleRadio()
        {
            if (audioSource == null)
            {
                return;
            }

            if (audioSource.clip == null && musicClip != null)
            {
                audioSource.clip = musicClip;
            }

            isPlaying = !isPlaying;

            if (isPlaying)
            {
                if (audioSource.clip != null)
                {
                    if (pauseInsteadOfStop && audioSource.time > 0f)
                    {
                        audioSource.UnPause();
                    }
                    else
                    {
                        audioSource.Play();
                    }
                }
                else
                {
                    Debug.LogWarning("[Radio] Belum ada Music Clip yang dipasang di Inspector!");
                }
                Debug.Log("[Radio] Musik ON");
            }
            else
            {
                if (pauseInsteadOfStop)
                {
                    audioSource.Pause();
                }
                else
                {
                    audioSource.Stop();
                }
                Debug.Log("[Radio] Musik OFF");
            }

            UpdateIndicator(isPlaying);

            // Reset supaya radio bisa terus ditatap untuk ON/OFF
            if (gaze != null)
            {
                gaze.ResetInteraction();
                gaze.SetInteractable(true);
            }
        }

        private void UpdateIndicator(bool active)
        {
            if (indicatorRenderer == null)
            {
                return;
            }
            Material mat = indicatorRenderer.material;
            if (mat == null)
            {
                return;
            }
            Color c = active ? onColor : offColor;
            if (mat.HasProperty("_Color"))
            {
                mat.color = c;
            }
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * (active ? 1.3f : 0.4f));
            }
        }
    }
}