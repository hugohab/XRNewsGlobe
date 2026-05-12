using System.Collections;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem.XR.Haptics;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace WPM
{

    public class GlobeInteraction : MonoBehaviour
    {
        private WorldMapGlobe Globe;
        private XRActions Actions;
        private bool DevicesFound = false;

        private bool isHovering = false;
        private bool isGrabbing = false;
        private int HighlightedCountryIndex = -1;

        private float GripStartTime;
        private Vector2 PreviousPoint = Vector2.zero;

        public XRRayInteractor raycast;
        public float GrabThreshold = 0.15f;
        public float RaycastDistance = 30f;
        public float RotationSensitivity = 10f;
        public Color HighlightColor = Color.cyan;

        private InputDevice rightHandDevice;


        public NewsPanel panel;

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            Globe.enableCountryHighlight = false;
            Actions = new XRActions();
            Actions.XRIRightInteraction.Enable();
            foreach (Country country in Globe.countries)
            {
                Debug.Log("name: " + country.name + " index: " + Globe.GetCountryIndex(country.name));
            }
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
            Vector2 RotationPlaneHit = Vector2.zero;
            if (isHovering)
            {
                Vector3 local = hit.collider.transform.InverseTransformPoint(hit.point);
                RotationPlaneHit = new Vector2(local.x, local.z);
            }


            if (Actions.XRIRightInteraction.Activate.WasReleasedThisFrame() && !isGrabbing)
            {
                Globe.GetCountryIndex(ray, out int countryIndex, out int regionIndex);
                if (countryIndex != -1)
                {   
                    if (HighlightedCountryIndex == -1)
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
                    panel.CountryIndex = countryIndex;
                }
            }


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
            else {
                isGrabbing = false;
                PreviousPoint = Vector2.zero;
            }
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
