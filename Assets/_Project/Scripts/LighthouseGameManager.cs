using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GazeOfTheKeeper
{
    public class LighthouseGameManager : MonoBehaviour
    {
        [Header("Waypoints (4 Sequential Pads)")]
        public WaypointTeleport[] waypoints;

        [Header("Stage 1: Fuse Panel")]
        public GazeInteractable[] fuseSwitches;
        public Renderer[] fuseIndicators;
        public Material greenIndicatorMaterial;
        public Light[] roomLights;
        public float lightBoostPerFuse = 0.45f;

        [Header("Stage 2: Chart Desk Lantern")]
        public GazeInteractable lanternPickup;
        public Transform carriedLantern;
        public Transform mainCameraTransform;
        public Vector3 carriedLocalPosition = new Vector3(0.26f, -0.24f, 0.55f);
        public Vector3 carriedLocalEuler = new Vector3(5f, -15f, 0f);
        public float carriedLocalScale = 0.72f;

        [Header("Stage 3: Fresnel Lens & Beam")]
        public GazeInteractable lensCore;
        public Transform lighthouseBeam;
        public float beamRotateSpeed = 12f;

        [Header("Stage 4: Direction Markers & Ship")]
        public GazeInteractable[] directionMarkers;
        public Transform shipTarget;

        [Header("Stage 5: Brass Bell & Completion")]
        public GazeInteractable bellLever;
        public Transform bellDome;
        public AudioSource bellAudio;
        public AudioSource shipHornAudio;
        public float shipHornDelay = 1.4f;
        public GameObject missionCompletePanel;

        private int currentStage = 1;
        private int activatedFuseCount;
        private bool[] fuseStates;
        private Material[] originalIndicatorMaterials;
        private int lockedMarkerCount;
        private bool lanternPickedUp;
        private bool beamActive;
        private bool beamLockedOnShip;
        private bool missionCompleted;

        private void Start()
        {
            CacheFuseIndicators();
            InitializeMissionState();
            BindListeners();
            EnterStage(1);
        }

        private void OnDestroy()
        {
            UnbindListeners();
        }

        private void Update()
        {
            if (beamActive && !beamLockedOnShip && lighthouseBeam != null)
            {
                lighthouseBeam.Rotate(Vector3.up, beamRotateSpeed * Time.deltaTime, Space.World);
            }
        }

        public void RestartMission()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid())
            {
                return;
            }

            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
            }
            else if (!string.IsNullOrEmpty(active.name))
            {
                SceneManager.LoadScene(active.name);
            }
        }

        private void CacheFuseIndicators()
        {
            int count = fuseSwitches != null ? fuseSwitches.Length : 0;
            fuseStates = new bool[count];

            if (fuseIndicators != null)
            {
                originalIndicatorMaterials = new Material[fuseIndicators.Length];
                for (int i = 0; i < fuseIndicators.Length; i++)
                {
                    if (fuseIndicators[i] != null)
                    {
                        originalIndicatorMaterials[i] = fuseIndicators[i].sharedMaterial;
                    }
                }
            }
        }

        private void InitializeMissionState()
        {
            if (missionCompletePanel != null)
            {
                missionCompletePanel.SetActive(false);
            }

            if (lighthouseBeam != null)
            {
                lighthouseBeam.gameObject.SetActive(false);
            }

            SetGroupInteractable(fuseSwitches, false);
            if (lanternPickup != null)
            {
                lanternPickup.gazeDuration = 1.5f;
                lanternPickup.SetInteractable(false);
            }
            if (lensCore != null)
            {
                lensCore.gazeDuration = 2.0f;
                lensCore.SetInteractable(false);
            }
            SetGroupInteractable(directionMarkers, false);
            if (bellLever != null)
            {
                bellLever.gazeDuration = 1.5f;
                bellLever.SetInteractable(false);
            }

            if (waypoints != null)
            {
                for (int i = 0; i < waypoints.Length; i++)
                {
                    if (waypoints[i] != null)
                    {
                        waypoints[i].SetUnlocked(true);
                    }
                }
            }
        }

        private void BindListeners()
        {
            if (fuseSwitches != null)
            {
                for (int i = 0; i < fuseSwitches.Length; i++)
                {
                    if (fuseSwitches[i] == null) continue;
                    int index = i;
                    fuseSwitches[i].gazeDuration = 1.5f;
                    fuseSwitches[i].onGazeComplete.AddListener(delegate { OnFuseSwitchGazed(index); });
                }
            }

            if (lanternPickup != null)
            {
                lanternPickup.onGazeComplete.AddListener(OnLanternPickedUp);
            }

            if (lensCore != null)
            {
                lensCore.onGazeComplete.AddListener(OnLensCoreActivated);
            }

            if (directionMarkers != null)
            {
                for (int i = 0; i < directionMarkers.Length; i++)
                {
                    if (directionMarkers[i] == null) continue;
                    int index = i;
                    directionMarkers[i].gazeDuration = 1.5f;
                    directionMarkers[i].onGazeComplete.AddListener(delegate { OnDirectionMarkerLocked(index); });
                }
            }

            if (bellLever != null)
            {
                bellLever.onGazeComplete.AddListener(OnBellLeverPulled);
            }
        }

        private void UnbindListeners()
        {
            if (fuseSwitches != null)
            {
                for (int i = 0; i < fuseSwitches.Length; i++)
                {
                    if (fuseSwitches[i] != null) fuseSwitches[i].onGazeComplete.RemoveAllListeners();
                }
            }
            if (lanternPickup != null) lanternPickup.onGazeComplete.RemoveListener(OnLanternPickedUp);
            if (lensCore != null) lensCore.onGazeComplete.RemoveListener(OnLensCoreActivated);
            if (directionMarkers != null)
            {
                for (int i = 0; i < directionMarkers.Length; i++)
                {
                    if (directionMarkers[i] != null) directionMarkers[i].onGazeComplete.RemoveAllListeners();
                }
            }
            if (bellLever != null) bellLever.onGazeComplete.RemoveListener(OnBellLeverPulled);
        }

        private void EnterStage(int stage)
        {
            currentStage = stage;

            int waypointToUnlock = Mathf.Clamp(stage - 1, 0, 3);
            if (waypoints != null && waypointToUnlock < waypoints.Length && waypoints[waypointToUnlock] != null)
            {
                waypoints[waypointToUnlock].SetUnlocked(true);
            }

            if (stage == 1)
            {
                SetGroupInteractable(fuseSwitches, true);
            }
            else if (stage == 2)
            {
                if (lanternPickup != null)
                {
                    lanternPickup.ResetInteraction();
                    lanternPickup.SetInteractable(true);
                }
            }
            else if (stage == 3)
            {
                if (lensCore != null)
                {
                    lensCore.ResetInteraction();
                    lensCore.SetInteractable(true);
                }
            }
            else if (stage == 4)
            {
                SetGroupInteractable(directionMarkers, true);
            }
            else if (stage == 5)
            {
                if (bellLever != null)
                {
                    bellLever.ResetInteraction();
                    bellLever.SetInteractable(true);
                }
            }
        }

        private void OnFuseSwitchGazed(int index)
        {
            if (fuseSwitches == null || index < 0 || index >= fuseSwitches.Length)
            {
                return;
            }

            if (fuseStates == null || fuseStates.Length != fuseSwitches.Length)
            {
                CacheFuseIndicators();
            }

            bool turnOn = !fuseStates[index];
            fuseStates[index] = turnOn;

            GazeInteractable sw = fuseSwitches[index];
            if (sw != null)
            {
                sw.transform.Rotate(0f, 0f, turnOn ? 40f : -40f, Space.Self);
                // Reset agar sakelar selalu bisa ditatap lagi untuk ON/OFF
                sw.ResetInteraction();
                sw.SetInteractable(true);
            }

            if (fuseIndicators != null && index < fuseIndicators.Length && fuseIndicators[index] != null)
            {
                if (turnOn)
                {
                    SetIndicatorGreen(fuseIndicators[index]);
                }
                else
                {
                    SetIndicatorOff(fuseIndicators[index], index);
                }
            }

            if (roomLights != null)
            {
                float delta = turnOn ? lightBoostPerFuse : -lightBoostPerFuse;
                for (int i = 0; i < roomLights.Length; i++)
                {
                    if (roomLights[i] != null)
                    {
                        roomLights[i].intensity = Mathf.Max(0f, roomLights[i].intensity + delta);
                    }
                }
            }

            activatedFuseCount = Mathf.Clamp(activatedFuseCount + (turnOn ? 1 : -1), 0, fuseSwitches.Length);
            Debug.Log("[FusePanel] Fuse Switch " + (index + 1) + (turnOn ? " ON" : " OFF") + " | aktif=" + activatedFuseCount + "/" + fuseSwitches.Length);

            if (currentStage == 1 && activatedFuseCount >= fuseSwitches.Length)
            {
                EnterStage(2);
            }
        }

        private void OnLanternPickedUp()
        {
            if (currentStage != 2 || lanternPickedUp)
            {
                return;
            }

            lanternPickedUp = true;
            if (lanternPickup != null)
            {
                lanternPickup.SetInteractable(false);
            }

            if (carriedLantern != null && mainCameraTransform != null)
            {
                Collider[] cols = carriedLantern.GetComponentsInChildren(typeof(Collider), true) as Collider[];
                if (cols != null)
                {
                    for (int i = 0; i < cols.Length; i++)
                    {
                        if (cols[i] != null) cols[i].enabled = false;
                    }
                }

                carriedLantern.SetParent(mainCameraTransform, false);
                carriedLantern.localPosition = carriedLocalPosition;
                carriedLantern.localRotation = Quaternion.Euler(carriedLocalEuler);
                carriedLantern.localScale = Vector3.one * carriedLocalScale;
            }

            EnterStage(3);
        }

        private void OnLensCoreActivated()
        {
            if (currentStage != 3 || beamActive)
            {
                return;
            }

            beamActive = true;
            beamLockedOnShip = false;
            if (lensCore != null)
            {
                lensCore.SetInteractable(false);
            }
            if (lighthouseBeam != null)
            {
                lighthouseBeam.gameObject.SetActive(true);
            }
            EnterStage(4);
        }

        private void OnDirectionMarkerLocked(int index)
        {
            if (currentStage != 4 || directionMarkers == null || index < 0 || index >= directionMarkers.Length)
            {
                return;
            }
            GazeInteractable marker = directionMarkers[index];
            if (marker != null)
            {
                marker.SetInteractable(false);
                Renderer rend = marker.GetComponent(typeof(Renderer)) as Renderer;
                if (rend != null)
                {
                    SetIndicatorGreen(rend);
                }
            }
            lockedMarkerCount++;
            if (lockedMarkerCount >= directionMarkers.Length)
            {
                LockBeamOnShip();
                EnterStage(5);
            }
        }

        private void LockBeamOnShip()
        {
            beamLockedOnShip = true;
            if (lighthouseBeam == null || shipTarget == null)
            {
                return;
            }
            Vector3 dir = shipTarget.position - lighthouseBeam.position;
            if (dir.sqrMagnitude > 0.001f)
            {
                lighthouseBeam.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private void OnBellLeverPulled()
        {
            if (currentStage != 5 || missionCompleted)
            {
                return;
            }
            missionCompleted = true;
            if (bellLever != null)
            {
                bellLever.SetInteractable(false);
                bellLever.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            }
            if (bellDome != null)
            {
                StartCoroutine(SwingBellRoutine());
            }
            if (bellAudio != null)
            {
                bellAudio.Play();
            }
            if (shipHornAudio != null)
            {
                shipHornAudio.PlayDelayed(shipHornDelay);
            }
            if (waypoints != null)
            {
                for (int i = 0; i < waypoints.Length; i++)
                {
                    if (waypoints[i] != null)
                    {
                        waypoints[i].SetUnlocked(true);
                    }
                }
            }
            if (missionCompletePanel != null)
            {
                missionCompletePanel.SetActive(true);
            }
        }

        private IEnumerator SwingBellRoutine()
        {
            float elapsed = 0f;
            Quaternion originalRot = bellDome.localRotation;
            while (elapsed < 2.2f)
            {
                elapsed += Time.deltaTime;
                float damp = Mathf.Exp(-elapsed * 1.4f);
                float angle = Mathf.Sin(elapsed * 14f) * 14f * damp;
                bellDome.localRotation = originalRot * Quaternion.Euler(0f, 0f, angle);
                yield return null;
            }
            bellDome.localRotation = originalRot;
        }

        private void SetGroupInteractable(GazeInteractable[] group, bool value)
        {
            if (group == null)
            {
                return;
            }
            for (int i = 0; i < group.Length; i++)
            {
                if (group[i] != null)
                {
                    if (value)
                    {
                        group[i].ResetInteraction();
                    }
                    group[i].SetInteractable(value);
                }
            }
        }

        private void SetIndicatorGreen(Renderer rend)
        {
            if (rend == null)
            {
                return;
            }
            if (greenIndicatorMaterial != null)
            {
                rend.sharedMaterial = greenIndicatorMaterial;
                return;
            }
            Material mat = rend.material;
            if (mat != null)
            {
                Color green = new Color(0.12f, 0.9f, 0.3f, 1f);
                if (mat.HasProperty("_Color")) mat.color = green;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", green * 1.2f);
                }
            }
        }

        private void SetIndicatorOff(Renderer rend, int index)
        {
            if (rend == null)
            {
                return;
            }
            if (originalIndicatorMaterials != null && index < originalIndicatorMaterials.Length && originalIndicatorMaterials[index] != null)
            {
                rend.sharedMaterial = originalIndicatorMaterials[index];
                return;
            }
            Material mat = rend.material;
            if (mat != null)
            {
                Color red = new Color(0.95f, 0.15f, 0.15f, 1f);
                if (mat.HasProperty("_Color")) mat.color = red;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", red * 0.8f);
                }
            }
        }
    }
}