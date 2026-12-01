using UnityEngine;
using UnityEngine.EventSystems;

namespace CorteLaserCNC.Machine
{
    // Controla la cámara orbital, el zoom y las vistas predefinidas de la máquina
    public class CNCIndustrialCameraController : MonoBehaviour
    {
        public Transform TargetPivot;
        public Transform NozzleFollowTarget;

        public float Distance = 4.6f;
        public float Yaw = -18f;
        public float Pitch = 50f;
        public bool FollowNozzle = false;
        public bool AutoOrbitInMenu = true;
        [Range(0.4f, 2.5f)] public float OrbitSensitivity = 1.0f;

        private Vector3 _desiredPivotPos = Vector3.zero;

        private void Start()
        {
            SetIsometricView(keepAutoOrbit: true);
        }

        // Coloca la cámara en vista isométrica 3D general
        public void SetIsometricView(bool keepAutoOrbit = false)
        {
            FollowNozzle = false;
            if (!keepAutoOrbit) AutoOrbitInMenu = false;
            Yaw = -18f;
            Pitch = 48f;
            Distance = 4.5f;
        }

        // Coloca la cámara en vista cenital 2D sobre la chapa
        public void SetTopDownCADView()
        {
            FollowNozzle = false;
            AutoOrbitInMenu = false;
            Yaw = 0f;
            Pitch = 88f;
            Distance = 4.1f;
        }

        // Coloca la cámara en vista lateral baja para observar las chispas
        public void SetSideSparksView()
        {
            FollowNozzle = false;
            AutoOrbitInMenu = false;
            Yaw = 0f;
            Pitch = 14f;
            Distance = 3.5f;
        }

        // Activa o desactiva el seguimiento automático de la boquilla láser
        public void ToggleNozzleFollowView()
        {
            AutoOrbitInMenu = false;
            FollowNozzle = !FollowNozzle;
            if (FollowNozzle)
            {
                Pitch = 36f;
                Distance = 2.1f;
            }
            else
            {
                SetIsometricView();
            }
        }

        // Actualiza la rotación y posición de la cámara en cada frame
        private void LateUpdate()
        {
            if (AutoOrbitInMenu)
            {
                Yaw += Time.deltaTime * 9.5f;
                Pitch = 38f + Mathf.Sin(Time.time * 0.45f) * 6f;
                Distance = 4.7f;
            }
            else
            {
                bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

                if (!pointerOverUI)
                {
                    if (Input.GetMouseButton(1))
                    {
                        Yaw += Input.GetAxis("Mouse X") * 4.2f * OrbitSensitivity;
                        Pitch = Mathf.Clamp(Pitch - Input.GetAxis("Mouse Y") * 3.5f * OrbitSensitivity, 6f, 89f);
                    }

                    float scroll = Input.mouseScrollDelta.y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        Distance = Mathf.Clamp(Distance - scroll * 0.35f * OrbitSensitivity, 1.2f, 8.5f);
                    }
                }
            }

            Vector3 targetPos = Vector3.zero;
            if (FollowNozzle && NozzleFollowTarget != null)
            {
                targetPos = NozzleFollowTarget.position;
            }
            else if (TargetPivot != null)
            {
                targetPos = TargetPivot.position;
            }

            _desiredPivotPos = Vector3.Lerp(_desiredPivotPos, targetPos, Time.deltaTime * 10f);

            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 camPos = _desiredPivotPos - (rot * Vector3.forward * Distance);
            transform.SetPositionAndRotation(camPos, rot);
        }
    }
}
