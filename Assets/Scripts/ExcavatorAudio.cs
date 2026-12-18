using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Procedural excavator soundscape (zero external audio asset dependencies):
    /// - Multi-harmonic diesel engine idle & RPM load response
    /// - Hydraulic pump whine when articulating boom, stick, bucket, or slew
    /// - Steel crawler track clank & rumble when driving/turning
    /// - Intermittent reverse backup safety alarm
    /// Toggle mute with [M].
    /// </summary>
    public class ExcavatorAudio : MonoBehaviour
    {
        public ExcavatorController excavator;
        [Range(0f, 1f)] public float masterVolume = 0.65f;
        public bool IsMuted { get; private set; }

        private AudioSource _engineSrc;
        private AudioSource _hydraulicSrc;
        private AudioSource _trackSrc;
        private AudioSource _backupSrc;

        private AudioClip _engineClip;
        private AudioClip _hydraulicClip;
        private AudioClip _trackClip;
        private AudioClip _backupClip;

        private float _engineLoad;
        private float _hydLoad;
        private float _trackLoad;
        private float _backupTimer;

        private float _prevSlew;
        private float _prevBoom;
        private float _prevStick;
        private float _prevBucket;
        private float _prevLeftTrack;
        private float _prevRightTrack;

        private void Awake()
        {
            if (excavator == null) excavator = GetComponent<ExcavatorController>();

            _engineClip = GenerateDieselClip(22050, 2.0f);
            _hydraulicClip = GenerateHydraulicClip(22050, 1.5f);
            _trackClip = GenerateTrackClip(22050, 1.5f);
            _backupClip = GenerateBackupBeepClip(22050, 0.8f);

            _engineSrc = CreateLoopSource("Audio_DieselEngine", _engineClip, 0.45f, 0.92f);
            _hydraulicSrc = CreateLoopSource("Audio_Hydraulics", _hydraulicClip, 0.0f, 1.0f);
            _trackSrc = CreateLoopSource("Audio_CrawlerTracks", _trackClip, 0.0f, 0.85f);
            _backupSrc = CreateLoopSource("Audio_BackupAlarm", _backupClip, 0.0f, 1.0f);
        }

        private void Start()
        {
            if (excavator != null)
            {
                _prevSlew = excavator.SlewAngleDeg;
                _prevBoom = excavator.BoomAngleDeg;
                _prevStick = excavator.StickAngleDeg;
                _prevBucket = excavator.BucketAngleDeg;
                _prevLeftTrack = excavator.LeftTrackTravelM;
                _prevRightTrack = excavator.RightTrackTravelM;
            }
            _engineSrc.Play();
            _hydraulicSrc.Play();
            _trackSrc.Play();
        }

        private void OnDestroy()
        {
            if (_engineClip != null) Destroy(_engineClip);
            if (_hydraulicClip != null) Destroy(_hydraulicClip);
            if (_trackClip != null) Destroy(_trackClip);
            if (_backupClip != null) Destroy(_backupClip);
        }

        private void Update()
        {
            if (ExcavatorInput.GetMuteToggleDown())
            {
                IsMuted = !IsMuted;
            }

            if (excavator == null || excavator.IsPaused || IsMuted)
            {
                float muteVol = 0f;
                if (_engineSrc != null) _engineSrc.volume = Mathf.Lerp(_engineSrc.volume, muteVol, Time.unscaledDeltaTime * 10f);
                if (_hydraulicSrc != null) _hydraulicSrc.volume = Mathf.Lerp(_hydraulicSrc.volume, muteVol, Time.unscaledDeltaTime * 10f);
                if (_trackSrc != null) _trackSrc.volume = Mathf.Lerp(_trackSrc.volume, muteVol, Time.unscaledDeltaTime * 10f);
                if (_backupSrc != null && _backupSrc.isPlaying) _backupSrc.Pause();
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.001f);

            float slewRate = Mathf.Abs(Mathf.DeltaAngle(_prevSlew, excavator.SlewAngleDeg)) / dt;
            float boomRate = Mathf.Abs(excavator.BoomAngleDeg - _prevBoom) / dt;
            float stickRate = Mathf.Abs(excavator.StickAngleDeg - _prevStick) / dt;
            float bucketRate = Mathf.Abs(excavator.BucketAngleDeg - _prevBucket) / dt;
            float trackRate = (Mathf.Abs(excavator.LeftTrackTravelM - _prevLeftTrack) + Mathf.Abs(excavator.RightTrackTravelM - _prevRightTrack)) * 0.5f / dt;

            _prevSlew = excavator.SlewAngleDeg;
            _prevBoom = excavator.BoomAngleDeg;
            _prevStick = excavator.StickAngleDeg;
            _prevBucket = excavator.BucketAngleDeg;
            _prevLeftTrack = excavator.LeftTrackTravelM;
            _prevRightTrack = excavator.RightTrackTravelM;

            float hydTarget = Mathf.Clamp01((slewRate / 35f) * 0.65f + (boomRate / 22f) * 0.85f + (stickRate / 30f) * 0.75f + (bucketRate / 46f) * 0.55f);
            float trackTarget = Mathf.Clamp01(trackRate / Mathf.Max(0.2f, excavator.maxDriveSpeed));
            float engineTarget = Mathf.Clamp01(Mathf.Max(hydTarget * 0.85f, trackTarget));

            float smooth = 1f - Mathf.Exp(-6f * dt);
            _engineLoad = Mathf.Lerp(_engineLoad, engineTarget, smooth);
            _hydLoad = Mathf.Lerp(_hydLoad, hydTarget, smooth * 1.4f);
            _trackLoad = Mathf.Lerp(_trackLoad, trackTarget, smooth * 1.3f);

            // Diesel engine: deep idle -> throaty loaded RPM
            _engineSrc.pitch = Mathf.Lerp(0.86f, 1.38f, _engineLoad);
            _engineSrc.volume = masterVolume * Mathf.Lerp(0.32f, 0.62f, _engineLoad);

            // Hydraulic pump whine + flow hiss
            _hydraulicSrc.pitch = Mathf.Lerp(0.88f, 1.28f, _hydLoad);
            _hydraulicSrc.volume = masterVolume * (_hydLoad * 0.30f);

            // Steel crawler tracks clank & ground rumble
            _trackSrc.pitch = Mathf.Lerp(0.75f, 1.35f, _trackLoad);
            _trackSrc.volume = masterVolume * (_trackLoad * 0.42f);

            // Reverse backup alarm (only when reversing)
            bool reversing = excavator.CurrentForwardSpeed < -0.08f;
            if (reversing)
            {
                if (!_backupSrc.isPlaying) _backupSrc.Play();
                _backupSrc.volume = masterVolume * 0.24f;
            }
            else if (_backupSrc.isPlaying)
            {
                _backupSrc.Stop();
            }
        }

        private AudioSource CreateLoopSource(string goName, AudioClip clip, float volume, float pitch)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f; // 2D cockpit/operator mix so always clear in both Orbit & Cab views
            src.volume = volume;
            src.pitch = pitch;
            return src;
        }

        private static AudioClip GenerateDieselClip(int sampleRate, float seconds)
        {
            int n = Mathf.RoundToInt(sampleRate * seconds);
            float[] data = new float[n];
            uint seed = 0x13579BDF;
            float lp = 0f;
            // Base firing frequency ~34 Hz (6-cyl diesel idle ~680 RPM -> 34 Hz firing)
            float f0 = 34f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                float s = 0f;
                s += 0.45f * Mathf.Sin(2f * Mathf.PI * f0 * t);
                s += 0.32f * Mathf.Sin(2f * Mathf.PI * (f0 * 2f) * t + 0.4f);
                s += 0.20f * Mathf.Sin(2f * Mathf.PI * (f0 * 3f) * t + 1.1f);
                s += 0.12f * Mathf.Sin(2f * Mathf.PI * (f0 * 4f) * t + 0.7f);
                s += 0.08f * Mathf.Sin(2f * Mathf.PI * (f0 * 0.5f) * t);
                // Filtered combustion noise
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                lp = lp * 0.90f + noise * 0.10f;
                float chug = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * (f0 * 0.5f) * t);
                data[i] = Mathf.Clamp((s * 0.55f + lp * 0.50f) * chug, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("Procedural_Diesel", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateHydraulicClip(int sampleRate, float seconds)
        {
            int n = Mathf.RoundToInt(sampleRate * seconds);
            float[] data = new float[n];
            uint seed = 0x2468ACE1;
            float lp = 0f, hpPrev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                // Smooth hydraulic pump gear whine + pressurized fluid flow hiss
                float whine = 0.24f * Mathf.Sin(2f * Mathf.PI * 260f * t)
                            + 0.14f * Mathf.Sin(2f * Mathf.PI * 520f * t + 0.5f)
                            + 0.06f * Mathf.Sin(2f * Mathf.PI * 780f * t);
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                lp = lp * 0.78f + noise * 0.22f;
                float band = lp - hpPrev * 0.65f;
                hpPrev = lp;
                data[i] = Mathf.Clamp(whine + band * 0.55f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("Procedural_Hydraulics", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateTrackClip(int sampleRate, float seconds)
        {
            int n = Mathf.RoundToInt(sampleRate * seconds);
            float[] data = new float[n];
            uint seed = 0x98765432;
            float lp = 0f;
            float clankFreq = 10f; // 10 shoes/sec clank cadence
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                float phase = (t * clankFreq) % 1f;
                float env = Mathf.Exp(-phase * 14f);
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                lp = lp * 0.86f + noise * 0.14f;
                float metallic = (0.35f * Mathf.Sin(2f * Mathf.PI * 195f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 410f * t)) * env;
                data[i] = Mathf.Clamp(lp * 0.65f + metallic * 0.55f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("Procedural_Tracks", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateBackupBeepClip(int sampleRate, float seconds)
        {
            int n = Mathf.RoundToInt(sampleRate * seconds);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                float env = t < 0.36f ? Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.36f - t) * 60f) : 0f;
                float tone = 0.75f * Mathf.Sin(2f * Mathf.PI * 1240f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 2480f * t);
                data[i] = tone * env * 0.7f;
            }
            var clip = AudioClip.Create("Procedural_BackupAlarm", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
