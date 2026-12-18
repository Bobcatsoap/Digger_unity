using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Controls all CAT 320 Next Gen exterior lights:
    /// - 2 Cab roof LED work spotlights + 2 Boom side LED work spotlights ([L] toggle)
    /// - Horizontally rotating amber roof safety beacon ([B] toggle)
    /// - Rear counterweight deep-red tail / brake lights (follows [L], brightens on brake/reverse)
    /// Syncs real URP lights with HDR emissive material intensities.
    /// </summary>
    public class ExcavatorLighting : MonoBehaviour
    {
        public ExcavatorController excavator;

        [Header("Work Lights [L]")]
        public bool workLightsOn = true;
        public Light[] workSpotLights;
        public float cabLightIntensity = 18f;
        public float boomLightIntensity = 16f;

        [Header("Amber Roof Safety Beacon [B] (Horizontal 360° Spin)")]
        public bool beaconActive = true;
        public Transform beaconLampTransform;
        public Light beaconPointLight;
        public Light beaconSpotLight;
        public float beaconSpinDegPerSec = 320f;
        public float beaconBaseIntensity = 2.8f;

        [Header("Rear Tail / Brake Lights (Follows [L], Brightens on Brake)")]
        public Light[] tailPointLights;
        public float tailIdleIntensity = 2.2f;
        public float tailBrakeIntensity = 5.5f;

        [Header("Emissive Materials (HDR Bloom sync)")]
        public Material ledWorkMaterial;
        public Material beaconLensMaterial;
        public Material tailLightMaterial;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private float _beaconAngle;
        private Vector3 _beaconLampRestLocalPos;
        private Quaternion _beaconLampRestLocalRot;
        private Vector3 _beaconCenterInCabLocal;
        private Vector3 _beaconSpinAxisInCabLocal;
        private bool _beaconLampCached;

        private void Awake()
        {
            if (excavator == null) excavator = GetComponent<ExcavatorController>();
            if (beaconLampTransform == null)
            {
                var t = transform.Find("ExcavatorModel/UpperCarriage/Cab/Cab_Beacon_AmberLens");
                if (t != null) beaconLampTransform = t;
            }
            CacheBeaconLampPivot();
            ApplyWorkLightsState();
        }

        private void CacheBeaconLampPivot()
        {
            if (_beaconLampCached || beaconLampTransform == null || beaconLampTransform.parent == null) return;
            _beaconLampRestLocalPos = beaconLampTransform.localPosition;
            _beaconLampRestLocalRot = beaconLampTransform.localRotation;
            var mr = beaconLampTransform.GetComponent<MeshRenderer>();
            Vector3 worldCenter = mr != null ? mr.bounds.center : beaconLampTransform.position;
            _beaconCenterInCabLocal = beaconLampTransform.parent.InverseTransformPoint(worldCenter);
            _beaconSpinAxisInCabLocal = beaconLampTransform.parent.InverseTransformDirection(transform.up).normalized;
            _beaconLampCached = true;
        }

        private void Update()
        {
            if (ExcavatorInput.GetLightsToggleDown())
            {
                workLightsOn = !workLightsOn;
                ApplyWorkLightsState();
            }

            if (ExcavatorInput.GetBeaconToggleDown())
            {
                beaconActive = !beaconActive;
            }

            float dt = Time.deltaTime;

            // Horizontally rotating amber roof safety beacon (lamp body + sweeping beam)
            if (beaconActive)
            {
                _beaconAngle = Mathf.Repeat(_beaconAngle + beaconSpinDegPerSec * dt, 360f);
                float pulse = 0.60f + 0.40f * Mathf.Sin(_beaconAngle * Mathf.Deg2Rad * 2f);
                Vector3 up = transform.up;
                Vector3 fwd = transform.forward;
                Vector3 horizDir = Quaternion.AngleAxis(_beaconAngle, up) * fwd;

                if (beaconLampTransform != null)
                {
                    CacheBeaconLampPivot();
                    Quaternion spinLocal = Quaternion.AngleAxis(_beaconAngle, _beaconSpinAxisInCabLocal);
                    beaconLampTransform.localPosition = _beaconCenterInCabLocal + spinLocal * (_beaconLampRestLocalPos - _beaconCenterInCabLocal);
                    beaconLampTransform.localRotation = spinLocal * _beaconLampRestLocalRot;
                }
                if (beaconSpotLight != null)
                {
                    beaconSpotLight.enabled = true;
                    Vector3 beamDir = (horizDir - up * 0.14f).normalized;
                    beaconSpotLight.transform.rotation = Quaternion.LookRotation(beamDir, up);
                    beaconSpotLight.intensity = beaconBaseIntensity * 4.0f;
                }
                if (beaconPointLight != null)
                {
                    beaconPointLight.enabled = true;
                    beaconPointLight.intensity = beaconBaseIntensity * pulse;
                }
                if (beaconLensMaterial != null)
                {
                    beaconLensMaterial.EnableKeyword("_EMISSION");
                    beaconLensMaterial.SetColor(EmissionColorId, new Color(1.0f, 0.38f, 0.01f) * (2.2f + 3.8f * pulse));
                }
            }
            else
            {
                if (beaconSpotLight != null) beaconSpotLight.enabled = false;
                if (beaconPointLight != null) beaconPointLight.enabled = false;
                if (beaconLensMaterial != null) beaconLensMaterial.SetColor(EmissionColorId, Color.black);
            }

            // Rear tail / brake lights: pure deep crimson red, turns 100% OFF when workLightsOn is false and not braking/reversing
            bool brakingOrReverse = excavator != null && (excavator.IsBraking || excavator.CurrentForwardSpeed < -0.05f);
            bool tailOn = workLightsOn || brakingOrReverse;
            float tailInt = brakingOrReverse ? tailBrakeIntensity : (workLightsOn ? tailIdleIntensity : 0f);
            if (tailPointLights != null)
            {
                for (int i = 0; i < tailPointLights.Length; i++)
                {
                    if (tailPointLights[i] == null) continue;
                    tailPointLights[i].enabled = tailOn;
                    tailPointLights[i].intensity = tailInt;
                    tailPointLights[i].color = new Color(1.0f, 0.015f, 0.008f);
                }
            }
            if (tailLightMaterial != null)
            {
                if (tailOn)
                {
                    tailLightMaterial.EnableKeyword("_EMISSION");
                    float em = brakingOrReverse ? 4.2f : 1.9f;
                    tailLightMaterial.SetColor(EmissionColorId, new Color(1.0f, 0.006f, 0.003f) * em);
                }
                else
                {
                    tailLightMaterial.SetColor(EmissionColorId, Color.black);
                }
            }
        }

        public void ApplyWorkLightsState()
        {
            if (workSpotLights != null)
            {
                for (int i = 0; i < workSpotLights.Length; i++)
                {
                    if (workSpotLights[i] == null) continue;
                    workSpotLights[i].enabled = workLightsOn;
                    bool isBoom = workSpotLights[i].name.Contains("Boom");
                    workSpotLights[i].intensity = isBoom ? boomLightIntensity : cabLightIntensity;
                }
            }

            if (ledWorkMaterial != null)
            {
                ledWorkMaterial.EnableKeyword("_EMISSION");
                ledWorkMaterial.SetColor(EmissionColorId, workLightsOn
                    ? new Color(0.95f, 0.98f, 1.0f) * 6.5f
                    : Color.black);
            }
        }
    }
}
