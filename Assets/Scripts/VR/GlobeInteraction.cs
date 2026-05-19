using System.Collections;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.XR.Haptics;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRNewsGlobe.News;

namespace WPM
{

    public class GlobeInteraction : MonoBehaviour
    {
        private WorldMapGlobe Globe;
        private XRActions Actions;
        private bool DevicesFound = false;

        private bool isHovering = false;
        private bool isGrabbing = false;
        private bool isHoveringPanel = false;
        private bool isGrabbingPanel = false;
        private int HighlightedCountryIndex = -1;

        private float GripStartTime;
        private Vector2 PreviousPoint = Vector2.zero;

        public XRRayInteractor raycast;
        public float GrabThreshold = 0.15f;
        public float RaycastDistance = 30f;
        public float RotationSensitivity = 10f;
        public Color HighlightColor = Color.cyan;
        public float PanelSpawnDistance = 1.5f;

        private InputDevice rightHandDevice;

        private Vector3 panelGrabOffset;
        private Quaternion panelGrabRotationOffset;

        private NewsPanel panel;

        public GameObject PanelPrefab;

        [Tooltip("Optional spatial audio component. If assigned (or auto-found), the top headline will be read aloud from the country's position on the globe.")]
        public SpatialNewsAudio SpatialAudio;

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            Globe.enableCountryHighlight = false;
            Actions = new XRActions();
            Actions.XRIRightInteraction.Enable();
            if (SpatialAudio == null) SpatialAudio = FindAnyObjectByType<SpatialNewsAudio>();
        }
        private void Start()
        {
            StartCoroutine(InitialiseDevices());
        }
        private void Update()
        {
            isHovering = false;
            Transform origin = raycast.rayOriginTransform;
            Ray ray = new Ray(origin.position, origin.forward);
            isHovering = Physics.Raycast(ray, out RaycastHit hit, RaycastDistance, 1 << 3); // 3 is the rotation layer
            isHoveringPanel = Physics.Raycast(ray, out RaycastHit panelHit, RaycastDistance, 1 << 7); // 7 is the panel-grab layer
            Vector2 RotationPlaneHit = Vector2.zero;
            if (isHovering)
            {
                Vector3 local = hit.collider.transform.InverseTransformPoint(hit.point);
                RotationPlaneHit = new Vector2(local.x, local.z);
            }

            if (Actions.XRIRightInteraction.Activate.WasReleasedThisFrame())
            {
                isGrabbingPanel = false;
            }
            // Block other actions if hovering over UI + UI interaction logic
            if (raycast.TryGetCurrentUIRaycastResult(out RaycastResult UIHit))
            {
                isGrabbing = false;
                isHovering = false;
                if (isHoveringPanel && Actions.XRIRightInteraction.Activate.IsPressed() && !isGrabbingPanel)
                {
                    Transform hand = raycast.transform;
                    panelGrabOffset = Quaternion.Inverse(hand.rotation) * (panel.transform.position - hand.position);
                    panelGrabRotationOffset = Quaternion.Inverse(hand.rotation) * panel.transform.rotation;
                    isGrabbingPanel = true;
                }
                if (isGrabbingPanel)
                {
                    Transform hand = raycast.transform;
                    panel.transform.position = hand.position + hand.rotation * panelGrabOffset;
                    panel.transform.rotation = hand.rotation * panelGrabRotationOffset;
                }
            }
            else
            {
                //CountrySelection logic
                if (Actions.XRIRightInteraction.Activate.WasReleasedThisFrame() && !isGrabbing)
                {
                    Globe.GetCountryIndex(ray, out int countryIndex, out int regionIndex);
                    if (countryIndex != -1)
                    {
                        Physics.Raycast(ray, out RaycastHit globehit, RaycastDistance, 1 << 5);
                        Vector3 hitpoint = globehit.point;
                        if (HighlightedCountryIndex == -1 || !NewsPanel.panelActive)
                        {
                            Globe.ToggleCountrySurface(countryIndex, true, HighlightColor);
                            HighlightedCountryIndex = countryIndex;
                        }
                        if (HighlightedCountryIndex != countryIndex)
                        {
                            Globe.ToggleCountrySurface(countryIndex, true, HighlightColor);
                            Globe.ToggleCountrySurface(HighlightedCountryIndex, false, HighlightColor);
                            HighlightedCountryIndex = countryIndex;
                        }
                        if (!NewsPanel.panelActive)
                        {
                            InstantiateNewsPanel(Globe.countries[countryIndex].name, hitpoint);
                        }
                        panel.CountryIndex = countryIndex;
                        string countryName = Globe.countries[countryIndex].name;
                        panel.SetInformation("Loading news…", countryName);
                        // Spatial loading cue from the country's position; keeps
                        // looping until the article body is ready (handled inside
                        // SpatialNewsAudio.FetchAndPlayRoutine).
                        if (SpatialAudio != null) SpatialAudio.StartLoading(countryName);
                        LoadHeadlinesForPanel(panel, countryName);
                    }
                }

                //Country rotation logic
                GripStartTime = Actions.XRIRightInteraction.Activate.WasPressedThisFrame() ? Time.time : GripStartTime;
                if (Actions.XRIRightInteraction.Activate.IsPressed() && isHovering)
                {
                    if (Time.time - GripStartTime > GrabThreshold)
                    {
                        if (!isGrabbing)
                        {
                            PreviousPoint = RotationPlaneHit;
                            rightHandDevice.SendHapticImpulse(0u, 0.4f, 0.1f);
                        }
                        isGrabbing = true;
                        Rotate(RotationPlaneHit);
                    }
                }
                else
                {
                    isGrabbing = false;
                    PreviousPoint = Vector2.zero;
                }
            }
            
        }

        private void LoadHeadlinesForPanel(NewsPanel target, string countryName)
        {
            if (NewsManager.Instance == null)
            {
                target.SetInformation("News service unavailable.", countryName);
                if (SpatialAudio != null) SpatialAudio.StopLoading();
                return;
            }
            if (!CountryCodeMap.TryGet(countryName, out var lookup))
            {
                target.SetInformation("News for this country isn't available on the free tier.", countryName);
                if (SpatialAudio != null) SpatialAudio.StopLoading();
                return;
            }
            NewsManager.Instance.GetTopArticles(
                lookup.isoCode,
                entries =>
                {
                    if (target == null) return;
                    if (entries == null || entries.Count == 0)
                    {
                        target.SetInformation("No headlines found.", countryName);
                        if (SpatialAudio != null) SpatialAudio.StopLoading();
                        return;
                    }
                    target.SetHeadlines(entries);
                    // Loading clip keeps looping intentionally — it stops only when
                    // the user clicks a headline and the article body comes back.
                },
                err =>
                {
                    if (target == null) return;
                    target.SetInformation($"Failed to load news.\n{err}", countryName);
                    if (SpatialAudio != null) SpatialAudio.StopLoading();
                });
        }

        private void InstantiateNewsPanel(string country, Vector3 hitpoint)
        {
            Vector3 SpawnPoint = (hitpoint - Globe.transform.position).normalized * PanelSpawnDistance + Globe.transform.position;
            SpawnPoint.x = SpawnPoint.x > 0 ? 0.75f : -0.75f;
            panel = Instantiate(PanelPrefab, SpawnPoint, Quaternion.LookRotation(SpawnPoint - Camera.main.transform.position)).GetComponent<NewsPanel>();
            panel.CountryIndex = Globe.GetCountryIndex(country);
            NewsPanel.panelActive = true;
        }


        private void Rotate(Vector2 CurrPosition)
        {
            Transform GlobeTransform = Globe.transform;

            Vector2 delta = CurrPosition - PreviousPoint;
            PreviousPoint = CurrPosition;

            float yaw = -delta.x * RotationSensitivity;   // horizontal drag → rotate around Y
            float pitch = delta.y * RotationSensitivity;  // vertical drag → rotate around X

            // Build the rotation from the two axes
            Quaternion rotY = Quaternion.AngleAxis(yaw, Vector3.up);
            Quaternion rotX = Quaternion.AngleAxis(pitch, Vector3.right);

            // Combine them (order matters!)
            Quaternion deltaRotation = rotY * rotX;
            GlobeTransform.rotation = deltaRotation * GlobeTransform.rotation;
        }

        private void FindDevices()
        {
            List<InputDevice> rightDevices = new();
            InputDevices.GetDevicesAtXRNode(XRNode.RightHand, rightDevices);

            if (rightDevices.Count > 0)
            {
                rightHandDevice = rightDevices[0];
                Debug.Log("Right controller found");
                DevicesFound = true;
            }
            else
            {
                Debug.LogError("No devices found for haptic feedback");
            }
        }

        private IEnumerator InitialiseDevices()
        {
            while (!DevicesFound)
            {
                FindDevices();
                yield return new WaitForSeconds(0.2f);
            }
        }

        public void StraightenGlobe()
        {
            StartCoroutine(_StraightenGlobe(1f)); // Adjust duration as needed
        }

        public IEnumerator _StraightenGlobe(float duration)
        {
            float elapsed = 0f;

            Quaternion initialRotation = Globe.transform.rotation;
            Vector3 targetEuler = Globe.transform.eulerAngles;

            targetEuler.x = 0f;
            targetEuler.z = 0f;

            Quaternion targetRotation = Quaternion.Euler(targetEuler);

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                t = Mathf.SmoothStep(0f, 1f, t); // Smooth interpolation

                Globe.transform.rotation = Quaternion.Slerp(initialRotation, targetRotation, t);

                elapsed += Time.deltaTime;

                yield return null;
            }
            Globe.transform.rotation = targetRotation;
        }
    }
}
