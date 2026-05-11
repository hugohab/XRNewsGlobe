using System.Net.NetworkInformation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR;
using Unity.VisualScripting;

namespace WPM
{

    public class GlobeInteraction : MonoBehaviour
    {
        private WorldMapGlobe Globe;
        private XRActions Actions;

        private bool isHovering = false;
        private bool grabbed = false;

        private float GripStartTime;
        private Vector2 PreviousPoint = Vector2.zero;

        public XRRayInteractor raycast;
        public float GrabThreshold = 0.15f;
        public float RaycastDistance = 30f;
        public float RotationSpeed = 3.5f;

        private UnityEngine.XR.InputDevice rightHandDevice;


        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            Globe.enableCountryHighlight = false;
            Actions = new XRActions();
            Actions.XRIRightInteraction.Enable();
        }
        private void Start()
        {
            rightHandDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }
        private void Update()
        {
            isHovering = false;
            Transform origin = raycast.rayOriginTransform;
            isHovering = Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, RaycastDistance, 1 << 3); // 3 is the rotation layer
            Vector2 RotationPlaneHit = Vector2.zero;
            if (isHovering)
            {
                Vector3 local = hit.collider.transform.InverseTransformPoint(hit.point);
                RotationPlaneHit = new Vector2(local.x, local.z);
            }
            if (Actions.XRIRightInteraction.Activate.IsPressed() && isHovering)
            {
                if (Actions.XRIRightInteraction.Activate.WasPressedThisFrame())
                {
                    GripStartTime = Time.time;
                    Debug.Log("Grip started at: " + GripStartTime);
                }
                if (Time.time - GripStartTime > GrabThreshold)
                {
                    if (!grabbed)
                    {
                        PreviousPoint = RotationPlaneHit;
                        rightHandDevice.SendHapticImpulse(0u, 0.4f, 0.1f);
                    }
                    grabbed = true;
                    Rotate(RotationPlaneHit);
                }
            }
            else {
                grabbed = false;
                PreviousPoint = Vector2.zero;
            }
        }


        private void Rotate(Vector2 CurrPosition)
        {
            Transform GlobeTransform = Globe.transform;

            Vector2 delta = CurrPosition - PreviousPoint;
            PreviousPoint = CurrPosition;
            Debug.Log("Delta: " + delta);

            float yaw = -delta.x * RotationSpeed;   // horizontal drag → rotate around Y
            float pitch = delta.y * RotationSpeed;  // vertical drag → rotate around X

            // Build the rotation from the two axes
            Quaternion rotY = Quaternion.AngleAxis(yaw, Vector3.up);
            Quaternion rotX = Quaternion.AngleAxis(pitch, Vector3.right);

            // Combine them (order matters!)
            Quaternion deltaRotation = rotY * rotX;
            GlobeTransform.rotation = deltaRotation * GlobeTransform.rotation;
        }
    }
}
