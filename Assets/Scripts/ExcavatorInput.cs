using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ExcavatorSim
{
    /// <summary>
    /// Unified input helper supporting both Unity Input System and Legacy Input Manager,
    /// plus programmatic overrides for automated QA/testing.
    /// </summary>
    public static class ExcavatorInput
    {
        public struct OverrideState
        {
            public bool active;
            public float drive;
            public float turn;
            public float slew;
            public float boom;
            public float stick;
            public float bucket;
            public bool brake;
            public bool creep;
        }

        private static OverrideState _override;

        public static void SetOverride(OverrideState state)
        {
            _override = state;
        }

        public static void ClearOverride()
        {
            _override = default;
        }

        public static bool IsOverrideActive => _override.active;

        public static float GetDriveAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.drive, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.W)) v += 1f;
            if (GetKey(KeyCode.S)) v -= 1f;
            return v;
        }

        public static float GetTurnAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.turn, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.D)) v += 1f;
            if (GetKey(KeyCode.A)) v -= 1f;
            return v;
        }

        public static float GetSlewAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.slew, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.E)) v += 1f;
            if (GetKey(KeyCode.Q)) v -= 1f;
            return v;
        }

        /// <summary>+1 = Boom Up (R), -1 = Boom Down (F)</summary>
        public static float GetBoomAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.boom, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.R)) v += 1f;
            if (GetKey(KeyCode.F)) v -= 1f;
            return v;
        }

        /// <summary>+1 = Stick Out (T), -1 = Stick In (G)</summary>
        public static float GetStickAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.stick, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.T)) v += 1f;
            if (GetKey(KeyCode.G)) v -= 1f;
            return v;
        }

        /// <summary>+1 = Bucket Curl/In (H), -1 = Bucket Dump/Out (Y)</summary>
        public static float GetBucketAxis()
        {
            if (_override.active) return Mathf.Clamp(_override.bucket, -1f, 1f);
            float v = 0f;
            if (GetKey(KeyCode.H)) v += 1f;
            if (GetKey(KeyCode.Y)) v -= 1f;
            return v;
        }

        public static bool GetBrake() => _override.active ? _override.brake : GetKey(KeyCode.Space);

        public static bool GetCreep() => _override.active ? _override.creep : (GetKey(KeyCode.LeftShift) || GetKey(KeyCode.RightShift));

        public static bool GetCameraToggleDown() => GetKeyDown(KeyCode.V);
        public static bool GetResetDown() => GetKeyDown(KeyCode.Backspace);
        public static bool GetPauseDown() => GetKeyDown(KeyCode.Escape);
        public static bool GetHelpToggleDown() => GetKeyDown(KeyCode.F1);
        public static bool GetDiagnosticsToggleDown() => GetKeyDown(KeyCode.F3);

        public static bool GetRightMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1))
                return true;
#endif
            return false;
        }

        public static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                Vector2 d = Mouse.current.delta.ReadValue();
                if (d.sqrMagnitude > 0.0001f)
                    return d * 0.25f;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 4f;
#else
            return Vector2.zero;
#endif
        }

        public static float GetMouseScroll()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                float s = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.001f)
                    return s * 0.01f;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mouseScrollDelta.y;
#else
            return 0f;
#endif
        }

        public static bool GetLightsToggleDown() => GetKeyDown(KeyCode.L);
        public static bool GetBeaconToggleDown() => GetKeyDown(KeyCode.B);
        public static bool GetMuteToggleDown() => GetKeyDown(KeyCode.M);

        public static bool GetKey(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && TryMapKey(code, out Key key) && kb[key].isPressed)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(code))
                return true;
#endif
            return false;
        }

        public static bool GetKeyDown(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && TryMapKey(code, out Key key) && kb[key].wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(code))
                return true;
#endif
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        private static bool TryMapKey(KeyCode code, out Key key)
        {
            switch (code)
            {
                case KeyCode.W: key = Key.W; return true;
                case KeyCode.S: key = Key.S; return true;
                case KeyCode.A: key = Key.A; return true;
                case KeyCode.D: key = Key.D; return true;
                case KeyCode.Q: key = Key.Q; return true;
                case KeyCode.E: key = Key.E; return true;
                case KeyCode.R: key = Key.R; return true;
                case KeyCode.F: key = Key.F; return true;
                case KeyCode.T: key = Key.T; return true;
                case KeyCode.G: key = Key.G; return true;
                case KeyCode.Y: key = Key.Y; return true;
                case KeyCode.H: key = Key.H; return true;
                case KeyCode.V: key = Key.V; return true;
                case KeyCode.L: key = Key.L; return true;
                case KeyCode.B: key = Key.B; return true;
                case KeyCode.M: key = Key.M; return true;
                case KeyCode.Space: key = Key.Space; return true;
                case KeyCode.LeftShift: key = Key.LeftShift; return true;
                case KeyCode.RightShift: key = Key.RightShift; return true;
                case KeyCode.Backspace: key = Key.Backspace; return true;
                case KeyCode.Escape: key = Key.Escape; return true;
                case KeyCode.F1: key = Key.F1; return true;
                case KeyCode.F3: key = Key.F3; return true;
                default: key = Key.None; return false;
            }
        }
#endif
    }
}
