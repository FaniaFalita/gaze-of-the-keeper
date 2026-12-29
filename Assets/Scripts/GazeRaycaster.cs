using UnityEngine;
using UnityEngine.EventSystems;

// Head-gaze fallback raycaster. Works with Cardboard head rotation without a controller.
public class GazeRaycaster : MonoBehaviour
{
    public float maxDistance = 25f;
    public LayerMask raycastMask = ~0;
    private GameObject currentTarget;

    private void Update()
    {
        Ray ray = new Ray(transform.position, transform.forward);
        RaycastHit hit;
        GameObject nextTarget = null;

        if (Physics.Raycast(ray, out hit, maxDistance, raycastMask))
        {
            GazeInteractable gaze = hit.collider.GetComponentInParent<GazeInteractable>();
            if (gaze != null && gaze.interactable) nextTarget = gaze.gameObject;
        }

        if (nextTarget != currentTarget)
        {
            if (currentTarget != null)
                ExecuteEvents.Execute<IPointerExitHandler>(currentTarget, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);

            currentTarget = nextTarget;

            if (currentTarget != null)
                ExecuteEvents.Execute<IPointerEnterHandler>(currentTarget, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
        }
    }

    private void OnDisable()
    {
        if (currentTarget != null)
            ExecuteEvents.Execute<IPointerExitHandler>(currentTarget, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
        currentTarget = null;
    }
}
