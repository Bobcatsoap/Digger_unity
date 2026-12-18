using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Dual-mode camera controller:
    /// - Orbit mode: right-click drag to orbit, scroll wheel to zoom, smooth target follow.
    /// - Cab mode: first-person operator view inside the excavator cab with right-click head-look.
    /// Toggle with V.
    /// </summary>
    public class ExcavatorCameraController : MonoBehaviour
    {
        public enum CameraMode { Orbit, Cab }

        [Header("Targets")]
        public ExcavatorController excavator;
        public Transform orbitTarget;
        public Transform cabAnchor;

        [Header("Orbit Settings")]
        public Vector3 orbitOffset = new Vector3(0f, 1.85f, 1.5f);
        public float defaultYaw = 132f;
        public float defaultPitch = 14f;
        public float defaultDistance = 12.8f;
        public float minDistance = 5.5f;
        public float maxDistance = 28f;
        public float minPitch = 6f;
        public float maxPitch = 78f;
        public float orbitSensitivity = 1.6f;
        public float zoomSensitivity = 2.2f;
        public float followSmooth = 8f;

        [Header("Cab Settings")]
        public float cabFov = 68f;
        public float orbitFov = 48f;
        public float maxCabLookYaw = 65f;
        public float minCabLookPitch = -22f;
        public float maxCabLookPitch = 30f;

        public CameraMode Mode { get; private set; } = CameraMode.Orbit;

        private Camera _cam;
        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _cabLookYaw;
        private float _cabLookPitch;
        private Vector3 _smoothedPivot;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _yaw = defaultYaw;
            _pitch = defaultPitch;
            _distance = defaultDistance;

            if (excavator == null)
                excavator = FindAnyObjectByType<ExcavatorController>();

            if (orbitTarget == null && excavator != null)
                orbitTarget = excavator.transform;

            if (orbitTarget != null)
                _smoothedPivot = orbitTarget.TransformPoint(orbitOffset);
        }

        public void SetMode(CameraMode mode)
        {
            Mode = mode;
            if (mode == CameraMode.Cab)
            {
                _cabLookYaw = 0f;
                _cabLookPitch = 0f;
            }
            if (_cam != null)
                _cam.fieldOfView = mode == CameraMode.Cab ? cabFov : orbitFov;
        }

        public void ToggleMode()
        {
            SetMode(Mode == CameraMode.Orbit ? CameraMode.Cab : CameraMode.Orbit);
        }

        private void LateUpdate()
        {
            if (ExcavatorInput.GetCameraToggleDown())
                ToggleMode();

            if (ExcavatorInput.GetResetDown())
            {
                _yaw = defaultYaw;
                _pitch = defaultPitch;
                _distance = defaultDistance;
                _cabLookYaw = 0f;
                _cabLookPitch = 0f;
            }

            bool paused = excavator != null && excavator.IsPaused;
            if (Mode == CameraMode.Cab && cabAnchor != null)
            {
                if (!paused && ExcavatorInput.GetRightMouseHeld())
                {
                    Vector2 d = ExcavatorInput.GetMouseDelta();
                    _cabLookYaw = Mathf.Clamp(_cabLookYaw + d.x * orbitSensitivity, -maxCabLookYaw, maxCabLookYaw);
                    _cabLookPitch = Mathf.Clamp(_cabLookPitch - d.y * orbitSensitivity, minCabLookPitch, maxCabLookPitch);
                }

                transform.position = cabAnchor.position;
                transform.rotation = cabAnchor.rotation * Quaternion.Euler(_cabLookPitch, _cabLookYaw, 0f);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, cabFov, Time.unscaledDeltaTime * 10f);
            }
            else if (orbitTarget != null)
            {
                if (!paused)
                {
                    if (ExcavatorInput.GetRightMouseHeld())
                    {
                        Vector2 d = ExcavatorInput.GetMouseDelta();
                        _yaw += d.x * orbitSensitivity;
                        _pitch = Mathf.Clamp(_pitch - d.y * orbitSensitivity, minPitch, maxPitch);
                    }

                    float scroll = ExcavatorInput.GetMouseScroll();
                    if (Mathf.Abs(scroll) > 0.001f)
                        _distance = Mathf.Clamp(_distance - scroll * zoomSensitivity, minDistance, maxDistance);
                }

                Vector3 desiredPivot = orbitTarget.TransformPoint(orbitOffset);
                float t = 1f - Mathf.Exp(-followSmooth * Time.unscaledDeltaTime);
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredPivot, t);

                Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
                Vector3 desiredPos = _smoothedPivot - rot * Vector3.forward * _distance;
                if (desiredPos.y < 0.6f) desiredPos.y = 0.6f;

                transform.position = desiredPos;
                transform.LookAt(_smoothedPivot);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, orbitFov, Time.unscaledDeltaTime * 10f);
            }
        }
    }
}
