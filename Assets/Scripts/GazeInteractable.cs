using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GazeInteractable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Gaze")]
    public float gazeDuration = 1.5f;
    public bool interactable = true;
    public bool requireActiveStage = true;
    public UnityEvent onGazeComplete;

    [Header("Feedback")]
    public Image progressImage;
    public Renderer[] highlightRenderers;
    public Color highlightColor = new Color(1f, 0.72f, 0.2f, 1f);
    public AudioSource tickAudio;
    public AudioSource completeAudio;

    private float gazeTimer;
    private bool isLooking;
    private bool completed;
    private Color[] originalColors;

    private void Awake()
    {
        if (highlightRenderers == null || highlightRenderers.Length == 0)
            highlightRenderers = GetComponentsInChildren<Renderer>();

        originalColors = new Color[highlightRenderers.Length];
        for (int i = 0; i < highlightRenderers.Length; i++)
        {
            if (highlightRenderers[i] != null && highlightRenderers[i].material.HasProperty("_Color"))
                originalColors[i] = highlightRenderers[i].material.color;
        }
        SetProgress(0f);
        SetHighlight(false);
    }

    private void Update()
    {
        if (!isLooking || completed || !interactable) return;

        gazeTimer += Time.deltaTime;
        SetProgress(Mathf.Clamp01(gazeTimer / Mathf.Max(0.05f, gazeDuration)));

        if (tickAudio != null && !tickAudio.isPlaying && gazeTimer > 0.05f)
            tickAudio.Play();

        if (gazeTimer >= gazeDuration)
        {
            completed = true;
            isLooking = false;
            SetProgress(1f);
            if (completeAudio != null) completeAudio.Play();
            if (onGazeComplete != null) onGazeComplete.Invoke();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!interactable || completed) return;
        isLooking = true;
        SetHighlight(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isLooking = false;
        gazeTimer = 0f;
        SetProgress(0f);
        SetHighlight(false);
        if (tickAudio != null && tickAudio.isPlaying) tickAudio.Stop();
    }

    public void SetInteractable(bool value)
    {
        interactable = value;
        if (!value) OnPointerExit(null);
    }

    public void ResetInteraction()
    {
        completed = false;
        gazeTimer = 0f;
        isLooking = false;
        SetProgress(0f);
        SetHighlight(false);
    }

    private void SetProgress(float value)
    {
        if (progressImage != null) progressImage.fillAmount = value;
    }

    private void SetHighlight(bool active)
    {
        for (int i = 0; i < highlightRenderers.Length; i++)
        {
            Renderer r = highlightRenderers[i];
            if (r == null || !r.material.HasProperty("_Color")) continue;
            r.material.color = active ? highlightColor : originalColors[i];
        }
    }
}
