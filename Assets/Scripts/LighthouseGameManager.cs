using UnityEngine;
using UnityEngine.UI;

public class LighthouseGameManager : MonoBehaviour
{
    [Header("UI")]
    public Text missionText;
    public Text hintText;
    public GameObject winPanel;

    [Header("Waypoints")]
    public GazeInteractable[] waypointTargets;
    public Transform[] waypointPositions;
    public WaypointTeleport teleport;

    [Header("Mission targets")]
    public GazeInteractable[] fuseSwitches;
    public GazeInteractable lanternPickup;
    public Transform carriedLantern;
    public Transform cameraTransform;
    public GazeInteractable lensCore;
    public Transform lighthouseBeam;
    public GazeInteractable[] directionMarkers;
    public Transform shipTarget;
    public GazeInteractable bellLever;
    public AudioSource bellAudio;
    public AudioSource shipHornAudio;
    public Light[] roomLights;

    private int stage;
    private int fuseCount;
    private int markerCount;
    private bool lanternTaken;
    private bool lensActivated;

    private void Start()
    {
        if (winPanel != null) winPanel.SetActive(false);
        SetStage(0);
        ConfigureTargets();
    }

    private void Update()
    {
        if (lensActivated && lighthouseBeam != null)
            lighthouseBeam.Rotate(Vector3.up, 8f * Time.deltaTime, Space.World);
    }

    private void ConfigureTargets()
    {
        for (int i = 0; i < fuseSwitches.Length; i++)
        {
            int index = i;
            fuseSwitches[i].SetInteractable(true);
            fuseSwitches[i].onGazeComplete.AddListener(delegate { OnFuseActivated(index); });
        }

        if (lanternPickup != null)
            lanternPickup.onGazeComplete.AddListener(PickupLantern);
        if (lensCore != null)
            lensCore.onGazeComplete.AddListener(ActivateLens);

        for (int i = 0; i < directionMarkers.Length; i++)
        {
            int index = i;
            directionMarkers[i].onGazeComplete.AddListener(delegate { LockDirection(index); });
        }

        if (bellLever != null)
            bellLever.onGazeComplete.AddListener(FinishMission);
    }

    private void SetStage(int value)
    {
        stage = value;
        for (int i = 0; i < waypointTargets.Length; i++)
        {
            bool active = (i == stage && stage < waypointTargets.Length);
            waypointTargets[i].SetInteractable(active);
            if (active) waypointTargets[i].ResetInteraction();
        }

        if (missionText != null)
            missionText.text = "MISI " + Mathf.Min(stage + 1, 5) + " / 5";
    }

    private void OnFuseActivated(int index)
    {
        fuseCount++;
        if (index < fuseSwitches.Length)
        {
            fuseSwitches[index].SetInteractable(false);
            fuseSwitches[index].transform.Rotate(0f, 0f, 35f);
        }

        if (roomLights != null)
            for (int i = 0; i < roomLights.Length; i++)
                if (roomLights[i] != null) roomLights[i].intensity += 0.35f;

        if (fuseCount >= fuseSwitches.Length)
        {
            SetHint("Listrik pulih. Ambil lentera pemantik di meja peta.");
            SetStage(1);
            lanternPickup.SetInteractable(true);
        }
    }

    private void PickupLantern()
    {
        if (lanternTaken) return;
        lanternTaken = true;
        if (carriedLantern != null && cameraTransform != null)
        {
            carriedLantern.SetParent(cameraTransform);
            carriedLantern.localPosition = new Vector3(0.25f, -0.22f, 0.55f);
            carriedLantern.localRotation = Quaternion.identity;
        }
        lanternPickup.SetInteractable(false);
        SetHint("Lentera siap. Nyalakan inti lensa mercusuar.");
        SetStage(2);
        lensCore.SetInteractable(true);
    }

    private void ActivateLens()
    {
        lensActivated = true;
        if (lighthouseBeam != null) lighthouseBeam.gameObject.SetActive(true);
        lensCore.SetInteractable(false);
        SetHint("Arahkan sorot ke kapal: kunci penanda kiri, tengah, dan kanan.");
        SetStage(3);
        for (int i = 0; i < directionMarkers.Length; i++)
            directionMarkers[i].SetInteractable(true);
    }

    private void LockDirection(int index)
    {
        markerCount++;
        directionMarkers[index].SetInteractable(false);
        if (shipTarget != null && lighthouseBeam != null)
        {
            Vector3 direction = shipTarget.position - lighthouseBeam.position;
            if (direction.sqrMagnitude > 0.01f)
                lighthouseBeam.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        if (markerCount >= directionMarkers.Length)
        {
            SetHint("Kapal sudah melihat sinyal. Bunyikan bel tanda aman.");
            SetStage(4);
            bellLever.SetInteractable(true);
        }
    }

    private void FinishMission()
    {
        if (bellAudio != null) bellAudio.Play();
        if (shipHornAudio != null) shipHornAudio.PlayDelayed(1.2f);
        if (winPanel != null) winPanel.SetActive(true);
        if (missionText != null) missionText.text = "MISI SELESAI";
        if (hintText != null) hintText.text = "Kapal telah menerima sinyal. Mercusuar kembali berjaga.";
        bellLever.SetInteractable(false);
        for (int i = 0; i < waypointTargets.Length; i++)
            waypointTargets[i].SetInteractable(false);
        stage = 5;
    }

    private void SetHint(string value)
    {
        if (hintText != null) hintText.text = value;
    }
}
