using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class WaypointTeleport : MonoBehaviour
{
    public Transform playerRig;
    public Image fadeImage;
    public float fadeDuration = 0.2f;
    public AudioSource teleportAudio;
    private bool teleporting;

    public void TeleportTo(Transform destination)
    {
        if (destination == null || teleporting) return;
        StartCoroutine(TeleportRoutine(destination));
    }

    private IEnumerator TeleportRoutine(Transform destination)
    {
        teleporting = true;
        yield return Fade(1f);
        if (playerRig != null)
        {
            playerRig.position = destination.position;
            playerRig.rotation = Quaternion.Euler(0f, destination.eulerAngles.y, 0f);
        }
        if (teleportAudio != null) teleportAudio.Play();
        yield return new WaitForSeconds(0.05f);
        yield return Fade(0f);
        teleporting = false;
    }

    private IEnumerator Fade(float target)
    {
        if (fadeImage == null) yield break;
        float start = fadeImage.color.a;
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            Color c = fadeImage.color;
            c.a = Mathf.Lerp(start, target, timer / fadeDuration);
            fadeImage.color = c;
            yield return null;
        }
        Color end = fadeImage.color;
        end.a = target;
        fadeImage.color = end;
    }
}
