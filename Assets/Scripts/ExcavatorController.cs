using System;
using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Full kinematic & vehicle controller for the CAT 320 Next Gen excavator FBX rig:
    /// - Crawler drive & differential turn with brake & creep
    /// - 49-shoe closed-loop track animation + sprocket/idler rotation
    /// - 360-degree continuous upper carriage slew
    /// - Articulated boom, stick, and bucket with joint limits & ground clearance
    /// - Exact 4-bar bucket linkage (BucketRocker + BucketHLink)
    /// - 4 hydraulic cylinder barrel/rod tracking pairs
    /// </summary>
    public class ExcavatorController : MonoBehaviour
    {
        [Header("Articulated Rig Transforms")]
        public Transform undercarriage;
        public Transform upperCarriage;
        public Transform boom;
        public Transform stick;
        public Transform bucket;
        public Transform bucketRocker;
        public Transform bucketHLink;

        [Header("Hydraulic Cylinders")]
        public Transform boomCylLBarrel;
        public Transform boomCylLRod;
        public Transform boomCylRBarrel;
        public Transform boomCylRRod;
        public Transform stickCylBarrel;
        public Transform stickCylRod;
        public Transform bucketCylBarrel;
        public Transform bucketCylRod;

        [Header("Track System")]
        public Transform sprocketL;
        public Transform sprocketR;
        public Transform idlerL;
        public Transform idlerR;
        public Transform trackLRoot;
        public Transform trackRRoot;
        public float shoePitchMeters = 0.19f;
        public float trackGaugeMeters = 2.38f;
        public float sprocketRadiusMeters = 0.365f;

        [Header("Drive Tuning")]
        public float maxDriveSpeed = 2.2f;
        public float maxTurnSpeedDeg = 42f;
        public float driveAccel = 4.5f;
        public float turnAccel = 95f;
        public float brakeDecel = 10f;
        public float creepMultiplier = 0.35f;
        public float yardHalfExtent = 42f;

        [Header("Arm & Slew Tuning (deg/s)")]
        public float slewSpeedDeg = 38f;
        public float boomSpeedDeg = 22f;
        public float stickSpeedDeg = 30f;
        public float bucketSpeedDeg = 46f;
        public float jointSmoothing = 10f;

        [Header("Joint Limits (CAT 320 07H AEXQ3757, deg delta from rest pose)")]
        public float boomMinDeg = -39f;   // Up
        public float boomMaxDeg = 37f;    // Down
        public float stickMinDeg = -78f;  // Out
        public float stickMaxDeg = 64f;   // In
        public float bucketMinDeg = -90f; // Dump
        public float bucketMaxDeg = 79f;  // Curl

        [Header("Hydraulic Cylinder Stroke Limits (CAT 320 07H, meters)")]
        public float liftCylMinLen = 1.94f;
        public float liftCylMaxLen = 2.99f;
        public float stickCylMinLen = 2.065f;
        public float stickCylMaxLen = 3.53f;
        public float toolCylMinLen = 1.618f;
        public float toolCylMaxLen = 2.715f;

        [Header("Ground & Cab Clearance")]
        public float groundY = 0f;
        public float minGroundGap = 0.01f;
        public float cabKeepOutForwardZ = 1.78f;
        public float cabKeepOutHeightY = 2.45f;

        // Live state (readable by HUD & QA)
        public float CurrentForwardSpeed { get; private set; }
        public float CurrentTurnSpeedDeg { get; private set; }
        public float SlewAngleDeg { get; private set; }
        public float BoomAngleDeg { get; private set; }
        public float StickAngleDeg { get; private set; }
        public float BucketAngleDeg { get; private set; }
        public float LeftTrackTravelM { get; private set; }
        public float RightTrackTravelM { get; private set; }
        public bool IsBraking { get; private set; }
        public bool IsCreeping { get; private set; }
        public bool IsPaused { get; private set; }

        // Smooth velocities
        private float _slewVel;
        private float _boomVel;
        private float _stickVel;
        private float _bucketVel;

        // Spawn pose
        private Vector3 _initialPos;
        private Quaternion _initialRot;

        // Rest joint rotations & auto-detected local axes
        private Quaternion _restUpperRot;
        private Quaternion _restBoomRot;
        private Quaternion _restStickRot;
        private Quaternion _restBucketRot;
        private Quaternion _restRockerRot;
        private Quaternion _restHLinkRot;
        private Quaternion _restSprocketLRot, _restSprocketRRot;
        private Quaternion _restIdlerLRot, _restIdlerRRot;
        private Vector3 _slewAxis = Vector3.up;
        private Vector3 _boomAxis = Vector3.right;
        private Vector3 _stickAxis = Vector3.right;
        private Vector3 _bucketAxis = Vector3.right;
        private Vector3 _wheelAxis = Vector3.right;

        // 4-bar bucket linkage rest geometry (in Stick local YZ)
        private bool _hasLinkage;
        private Vector2 _rockerPinYZ;
        private float _rockerLen;
        private float _hLinkLen;
        private float _linkageCrossSign = 1f;
        private Vector2 _restRockerToRodYZ;
        private Vector2 _restHLinkToRodInBucketYZ;

        // Cylinder rest tracking data
        private struct CylinderPair
        {
            public Transform barrel;
            public Transform rod;
            public Quaternion barrelRestRot;
            public Quaternion rodRestRot;
            public Vector3 barrelRestDir;
            public Vector3 rodRestDir;
            public bool valid;
        }
        private CylinderPair[] _cylinders;
        private Vector3[] _bucketHullLocal;
        private float _effectiveMinGroundY;
        private ExcavatorHoseSystem _hoseSystem;

        // Track shoe loops
        private Transform[] _shoesL;
        private Vector3[] _wpPosL;
        private Quaternion[] _wpRotL;
        private Transform[] _shoesR;
        private Vector3[] _wpPosR;
        private Quaternion[] _wpRotR;

        private bool _initialized;

        private void Awake()
        {
            AutoBindIfNeeded();
            CacheRestPose();
        }

        public void AutoBindIfNeeded()
        {
            Transform root = transform.Find("ExcavatorModel") ?? transform.Find("ExcavatorRoot") ?? transform;

            if (undercarriage == null) undercarriage = root.Find("Undercarriage");
            if (undercarriage != null)
            {
                if (sprocketL == null) sprocketL = undercarriage.Find("Sprocket_L");
                if (sprocketR == null) sprocketR = undercarriage.Find("Sprocket_R");
                if (idlerL == null) idlerL = undercarriage.Find("Idler_L");
                if (idlerR == null) idlerR = undercarriage.Find("Idler_R");
                if (trackLRoot == null) trackLRoot = undercarriage.Find("Track_L");
                if (trackRRoot == null) trackRRoot = undercarriage.Find("Track_R");
            }

            if (upperCarriage == null) upperCarriage = root.Find("UpperCarriage");
            if (upperCarriage != null)
            {
                if (boomCylLBarrel == null) boomCylLBarrel = upperCarriage.Find("BoomCyl_L_Barrel");
                if (boomCylRBarrel == null) boomCylRBarrel = upperCarriage.Find("BoomCyl_R_Barrel");
                if (boom == null) boom = upperCarriage.Find("Boom");
            }

            if (boom != null)
            {
                if (boomCylLRod == null) boomCylLRod = boom.Find("BoomCyl_L_Rod");
                if (boomCylRRod == null) boomCylRRod = boom.Find("BoomCyl_R_Rod");
                if (stickCylBarrel == null) stickCylBarrel = boom.Find("StickCyl_Barrel");
                if (stick == null) stick = boom.Find("Stick");
            }

            if (stick != null)
            {
                if (stickCylRod == null) stickCylRod = stick.Find("StickCyl_Rod");
                if (bucketCylBarrel == null) bucketCylBarrel = stick.Find("BucketCyl_Barrel");
                if (bucketRocker == null) bucketRocker = stick.Find("BucketRocker");
                if (bucket == null) bucket = stick.Find("Bucket");
            }

            if (bucketRocker != null && bucketCylRod == null)
                bucketCylRod = bucketRocker.Find("BucketCyl_Rod");

            if (bucket != null && bucketHLink == null)
                bucketHLink = bucket.Find("BucketHLink");
        }

        private void CacheRestPose()
        {
            if (_initialized) return;
            _initialized = true;

            _initialPos = transform.position;
            _initialRot = transform.rotation;

            if (upperCarriage != null)
            {
                _restUpperRot = upperCarriage.localRotation;
                _slewAxis = upperCarriage.InverseTransformDirection(transform.up).normalized;
            }
            if (boom != null)
            {
                _restBoomRot = boom.localRotation;
                _boomAxis = boom.InverseTransformDirection(transform.right).normalized;
            }
            if (stick != null)
            {
                _restStickRot = stick.localRotation;
                _stickAxis = stick.InverseTransformDirection(transform.right).normalized;
            }
            if (bucket != null)
            {
                _restBucketRot = bucket.localRotation;
                _bucketAxis = bucket.InverseTransformDirection(transform.right).normalized;
            }
            if (bucketRocker != null) _restRockerRot = bucketRocker.localRotation;
            if (bucketHLink != null) _restHLinkRot = bucketHLink.localRotation;

            if (sprocketL != null)
            {
                _restSprocketLRot = sprocketL.localRotation;
                _wheelAxis = sprocketL.InverseTransformDirection(transform.right).normalized;
            }
            if (sprocketR != null) _restSprocketRRot = sprocketR.localRotation;
            if (idlerL != null) _restIdlerLRot = idlerL.localRotation;
            if (idlerR != null) _restIdlerRRot = idlerR.localRotation;

            // Cache 4-bar linkage geometry in Stick local YZ plane
            if (stick != null && bucket != null && bucketRocker != null && bucketHLink != null && bucketCylRod != null)
            {
                Vector3 pRocker = bucketRocker.localPosition;
                Vector3 pHLink = stick.InverseTransformPoint(bucketHLink.position);
                Vector3 pRod = stick.InverseTransformPoint(bucketCylRod.position);

                _rockerPinYZ = new Vector2(pRocker.y, pRocker.z);
                Vector2 hLinkYZ = new Vector2(pHLink.y, pHLink.z);
                Vector2 rodYZ = new Vector2(pRod.y, pRod.z);

                _rockerLen = Vector2.Distance(_rockerPinYZ, rodYZ);
                _hLinkLen = Vector2.Distance(hLinkYZ, rodYZ);
                _restRockerToRodYZ = (rodYZ - _rockerPinYZ).normalized;

                Vector2 d = hLinkYZ - _rockerPinYZ;
                Vector2 r = rodYZ - _rockerPinYZ;
                float cross = d.x * r.y - d.y * r.x;
                _linkageCrossSign = cross >= 0f ? 1f : -1f;

                Vector3 rodInBucket = bucket.InverseTransformPoint(bucketCylRod.position);
                Vector3 hLinkInBucket = bucketHLink.localPosition;
                _restHLinkToRodInBucketYZ = new Vector2(rodInBucket.y - hLinkInBucket.y, rodInBucket.z - hLinkInBucket.z).normalized;

                _hasLinkage = _rockerLen > 0.05f && _hLinkLen > 0.05f;
            }

            // Cache hydraulic cylinder rest directions
            _cylinders = new[]
            {
                CreateCylinderPair(boomCylLBarrel, boomCylLRod),
                CreateCylinderPair(boomCylRBarrel, boomCylRRod),
                CreateCylinderPair(stickCylBarrel, stickCylRod),
                CreateCylinderPair(bucketCylBarrel, bucketCylRod)
            };

            // Add seamless coaxial sliding chrome rod extensions so rods never pull out of barrels at full CAT 320 stroke
            EnsureChromeRodExtensions();

            // Build exact 2D bucket convex hull in bucket local space for accurate ground & cab clearance
            BuildBucketHull();

            _hoseSystem = GetComponent<ExcavatorHoseSystem>();

            // Cache 49-shoe track loops
            CacheTrackLoop(trackLRoot, out _shoesL, out _wpPosL, out _wpRotL);
            CacheTrackLoop(trackRRoot, out _shoesR, out _wpPosR, out _wpRotR);
        }

        private void BuildBucketHull()
        {
            if (bucket == null)
            {
                _bucketHullLocal = Array.Empty<Vector3>();
                return;
            }

            var pts2D = new System.Collections.Generic.List<Vector2>(128);
            var mfs = bucket.GetComponentsInChildren<MeshFilter>(false);
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                if (mf.transform.name.IndexOf("HLink", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Matrix4x4 toBucket = bucket.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 mn = b.min, mx = b.max;
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 corner = new Vector3(ix == 0 ? mn.x : mx.x, iy == 0 ? mn.y : mx.y, iz == 0 ? mn.z : mx.z);
                    Vector3 p = toBucket.MultiplyPoint3x4(corner);
                    pts2D.Add(new Vector2(p.y, p.z));
                }
            }

            if (pts2D.Count < 3)
            {
                _bucketHullLocal = new[] { Vector3.zero };
                return;
            }

            // Andrew's monotone chain 2D convex hull in bucket local YZ plane
            pts2D.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var hull = new System.Collections.Generic.List<Vector2>(32);
            foreach (var p in pts2D)
            {
                while (hull.Count >= 2 && Cross2D(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            int lowerCount = hull.Count + 1;
            for (int i = pts2D.Count - 2; i >= 0; i--)
            {
                var p = pts2D[i];
                while (hull.Count >= lowerCount && Cross2D(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            if (hull.Count > 1) hull.RemoveAt(hull.Count - 1);

            _bucketHullLocal = new Vector3[hull.Count];
            float restMinY = float.PositiveInfinity;
            for (int i = 0; i < hull.Count; i++)
            {
                _bucketHullLocal[i] = new Vector3(0f, hull[i].x, hull[i].y);
                float wy = bucket.TransformPoint(_bucketHullLocal[i]).y;
                if (wy < restMinY) restMinY = wy;
            }
            // Account for AABB-corner overhang below the curved bucket shell so rest pose is always strictly feasible
            _effectiveMinGroundY = Mathf.Min(groundY + minGroundGap, restMinY - 0.01f);
        }

        private static float Cross2D(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        private void EnsureChromeRodExtensions()
        {
            if (_cylinders == null) return;
            for (int i = 0; i < _cylinders.Length; i++)
            {
                var c = _cylinders[i];
                if (!c.valid || c.rod == null) continue;
                if (c.rod.Find("ChromeRodExtension") != null) continue;

                MeshRenderer chromeMr = null;
                MeshFilter chromeMf = null;
                for (int k = 0; k < c.rod.childCount; k++)
                {
                    var child = c.rod.GetChild(k);
                    if (child.name.IndexOf("ChromeRod", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        chromeMr = child.GetComponent<MeshRenderer>();
                        chromeMf = child.GetComponent<MeshFilter>();
                        break;
                    }
                }
                if (chromeMr == null || chromeMf == null || chromeMf.sharedMesh == null) continue;

                // Measure existing chrome rod extent along rodRestDir using bounds (isReadable-safe!)
                Vector3 axisLocal = c.rod.InverseTransformDirection(c.rod.parent.TransformDirection(c.rodRestDir)).normalized;
                Matrix4x4 toRod = c.rod.worldToLocalMatrix * chromeMf.transform.localToWorldMatrix;
                Bounds b = chromeMf.sharedMesh.bounds;
                Vector3 centerInRod = toRod.MultiplyPoint3x4(b.center);
                float minProj = float.PositiveInfinity, maxProj = float.NegativeInfinity;
                Vector3 mn = b.min, mx = b.max;
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 corner = toRod.MultiplyPoint3x4(new Vector3(ix == 0 ? mn.x : mx.x, iy == 0 ? mn.y : mx.y, iz == 0 ? mn.z : mx.z));
                    float proj = Vector3.Dot(corner, axisLocal);
                    if (proj < minProj) minProj = proj;
                    if (proj > maxProj) maxProj = proj;
                }
                Vector3 avgCenterOff = centerInRod - axisLocal * Vector3.Dot(centerInRod, axisLocal);
                float rad = Mathf.Clamp(b.extents.x * 0.985f, 0.025f, 0.055f);

                // Start 0.25m inside existing rod end and extend 0.75m deeper into the barrel
                float startProj = Mathf.Max(minProj + 0.10f, maxProj - 0.25f);
                float endProj = maxProj + 0.75f;

                Mesh extMesh = BuildCylinderTubeMesh("ChromeRodExtension", avgCenterOff + axisLocal * startProj, avgCenterOff + axisLocal * endProj, rad, 24);
                var go = new GameObject("ChromeRodExtension");
                go.transform.SetParent(c.rod, false);
                go.AddComponent<MeshFilter>().sharedMesh = extMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = chromeMr.sharedMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
        }

        private static Mesh BuildCylinderTubeMesh(string name, Vector3 a, Vector3 b, float radius, int sides)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 refAxis = Mathf.Abs(Vector3.Dot(dir, Vector3.right)) < 0.9f ? Vector3.right : Vector3.up;
            Vector3 u = Vector3.Cross(dir, refAxis).normalized;
            Vector3 v = Vector3.Cross(dir, u).normalized;

            int stride = sides + 1;
            var verts = new Vector3[stride * 2];
            var norms = new Vector3[stride * 2];
            var uvs = new Vector2[stride * 2];
            var tris = new int[sides * 6];

            for (int s = 0; s <= sides; s++)
            {
                float ang = (s / (float)sides) * Mathf.PI * 2f;
                Vector3 n = Mathf.Cos(ang) * u + Mathf.Sin(ang) * v;
                verts[s] = a + n * radius;
                norms[s] = n;
                uvs[s] = new Vector2(s / (float)sides, 0f);

                verts[stride + s] = b + n * radius;
                norms[stride + s] = n;
                uvs[stride + s] = new Vector2(s / (float)sides, 1f);
            }

            int ti = 0;
            for (int s = 0; s < sides; s++)
            {
                int i0 = s, i1 = s + 1, i2 = stride + s, i3 = stride + s + 1;
                tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static CylinderPair CreateCylinderPair(Transform barrel, Transform rod)
        {
            var pair = new CylinderPair { barrel = barrel, rod = rod, valid = false };
            if (barrel == null || rod == null || barrel.parent == null || rod.parent == null)
                return pair;

            pair.barrelRestRot = barrel.localRotation;
            pair.rodRestRot = rod.localRotation;

            Vector3 rodInBarrelParent = barrel.parent.InverseTransformPoint(rod.position);
            Vector3 bDir = rodInBarrelParent - barrel.localPosition;
            bDir.x = 0f;
            pair.barrelRestDir = bDir.sqrMagnitude > 1e-6f ? bDir.normalized : Vector3.up;

            Vector3 barrelInRodParent = rod.parent.InverseTransformPoint(barrel.position);
            Vector3 rDir = barrelInRodParent - rod.localPosition;
            rDir.x = 0f;
            pair.rodRestDir = rDir.sqrMagnitude > 1e-6f ? rDir.normalized : Vector3.down;

            pair.valid = true;
            return pair;
        }

        private static void CacheTrackLoop(Transform trackRoot, out Transform[] shoes, out Vector3[] pos, out Quaternion[] rot)
        {
            if (trackRoot == null || trackRoot.childCount == 0)
            {
                shoes = Array.Empty<Transform>();
                pos = Array.Empty<Vector3>();
                rot = Array.Empty<Quaternion>();
                return;
            }

            int count = trackRoot.childCount;
            shoes = new Transform[count];
            for (int i = 0; i < count; i++)
                shoes[i] = trackRoot.GetChild(i);

            Array.Sort(shoes, (a, b) => string.CompareOrdinal(a.name, b.name));

            pos = new Vector3[count];
            rot = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                pos[i] = shoes[i].localPosition;
                rot[i] = shoes[i].localRotation;
            }
        }

        private void Update()
        {
            if (ExcavatorInput.GetPauseDown())
            {
                SetPaused(!IsPaused);
            }

            if (ExcavatorInput.GetResetDown())
            {
                ResetExcavator();
                return;
            }

            if (IsPaused) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateDriveAndTracks(dt);
            UpdateArticulation(dt);
            SolveBucketLinkage();
            UpdateCylinders();
            if (_hoseSystem != null) _hoseSystem.UpdateAllHoses();
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        public void ResetExcavator()
        {
            SetPaused(false);
            transform.SetPositionAndRotation(_initialPos, _initialRot);
            CurrentForwardSpeed = 0f;
            CurrentTurnSpeedDeg = 0f;
            SlewAngleDeg = 0f;
            BoomAngleDeg = 0f;
            StickAngleDeg = 0f;
            BucketAngleDeg = 0f;
            _slewVel = _boomVel = _stickVel = _bucketVel = 0f;
            LeftTrackTravelM = 0f;
            RightTrackTravelM = 0f;

            ApplyJointTransforms();
            SolveBucketLinkage();
            UpdateCylinders();
            UpdateTrackMeshes();
            if (_hoseSystem != null) _hoseSystem.UpdateAllHoses();
        }

        private void UpdateDriveAndTracks(float dt)
        {
            IsBraking = ExcavatorInput.GetBrake();
            IsCreeping = ExcavatorInput.GetCreep();
            float speedScale = IsCreeping ? creepMultiplier : 1f;

            float driveIn = IsBraking ? 0f : ExcavatorInput.GetDriveAxis();
            float turnIn = IsBraking ? 0f : ExcavatorInput.GetTurnAxis();

            float targetFwd = driveIn * maxDriveSpeed * speedScale;
            float targetTurn = turnIn * maxTurnSpeedDeg * speedScale;

            float fAccel = IsBraking ? brakeDecel : driveAccel;
            float tAccel = IsBraking ? brakeDecel * 25f : turnAccel;

            CurrentForwardSpeed = Mathf.MoveTowards(CurrentForwardSpeed, targetFwd, fAccel * dt);
            CurrentTurnSpeedDeg = Mathf.MoveTowards(CurrentTurnSpeedDeg, targetTurn, tAccel * dt);

            // Apply planar crawler motion
            float dYaw = CurrentTurnSpeedDeg * dt;
            if (Mathf.Abs(dYaw) > 1e-5f)
                transform.Rotate(0f, dYaw, 0f, Space.Self);

            float dFwd = CurrentForwardSpeed * dt;
            if (Mathf.Abs(dFwd) > 1e-5f)
            {
                Vector3 pos = transform.position + transform.forward * dFwd;
                pos.x = Mathf.Clamp(pos.x, -yardHalfExtent, yardHalfExtent);
                pos.z = Mathf.Clamp(pos.z, -yardHalfExtent, yardHalfExtent);
                pos.y = groundY;
                transform.position = pos;
            }

            // Differential track travel
            float halfGauge = trackGaugeMeters * 0.5f;
            float yawRadPerSec = CurrentTurnSpeedDeg * Mathf.Deg2Rad;
            float leftSpeed = CurrentForwardSpeed + yawRadPerSec * halfGauge;
            float rightSpeed = CurrentForwardSpeed - yawRadPerSec * halfGauge;

            LeftTrackTravelM += leftSpeed * dt;
            RightTrackTravelM += rightSpeed * dt;

            UpdateTrackMeshes();
        }

        private void UpdateTrackMeshes()
        {
            AnimateTrackLoop(_shoesL, _wpPosL, _wpRotL, LeftTrackTravelM);
            AnimateTrackLoop(_shoesR, _wpPosR, _wpRotR, RightTrackTravelM);

            float radToDeg = Mathf.Rad2Deg / Mathf.Max(0.05f, sprocketRadiusMeters);
            float leftWheelDeg = LeftTrackTravelM * radToDeg;
            float rightWheelDeg = RightTrackTravelM * radToDeg;

            if (sprocketL != null) sprocketL.localRotation = _restSprocketLRot * Quaternion.AngleAxis(leftWheelDeg, _wheelAxis);
            if (idlerL != null) idlerL.localRotation = _restIdlerLRot * Quaternion.AngleAxis(leftWheelDeg, _wheelAxis);
            if (sprocketR != null) sprocketR.localRotation = _restSprocketRRot * Quaternion.AngleAxis(rightWheelDeg, _wheelAxis);
            if (idlerR != null) idlerR.localRotation = _restIdlerRRot * Quaternion.AngleAxis(rightWheelDeg, _wheelAxis);
        }

        private void AnimateTrackLoop(Transform[] shoes, Vector3[] wpPos, Quaternion[] wpRot, float travelMeters)
        {
            int count = shoes != null ? shoes.Length : 0;
            if (count < 2) return;

            float phase = Mathf.Repeat(-travelMeters / Mathf.Max(0.01f, shoePitchMeters), count);
            for (int i = 0; i < count; i++)
            {
                float fIdx = i + phase;
                if (fIdx >= count) fIdx -= count;
                int i0 = (int)fIdx;
                int i1 = (i0 + 1) % count;
                float t = fIdx - i0;

                shoes[i].localPosition = Vector3.Lerp(wpPos[i0], wpPos[i1], t);
                shoes[i].localRotation = Quaternion.Slerp(wpRot[i0], wpRot[i1], t);
            }
        }

        private void UpdateArticulation(float dt)
        {
            float speedScale = IsCreeping ? creepMultiplier : 1f;
            float smoothT = 1f - Mathf.Exp(-jointSmoothing * dt);

            float targetSlewVel = ExcavatorInput.GetSlewAxis() * slewSpeedDeg * speedScale;
            // Boom: R (+1) lifts UP (negative local X), F (-1) lowers DOWN (positive local X)
            float targetBoomVel = -ExcavatorInput.GetBoomAxis() * boomSpeedDeg * speedScale;
            // Stick: T (+1) extends OUT (negative local X), G (-1) crowds IN (positive local X)
            float targetStickVel = -ExcavatorInput.GetStickAxis() * stickSpeedDeg * speedScale;
            // Bucket: H (+1) curls IN (positive local X), Y (-1) dumps OUT (negative local X)
            float targetBucketVel = ExcavatorInput.GetBucketAxis() * bucketSpeedDeg * speedScale;

            _slewVel = Mathf.Lerp(_slewVel, targetSlewVel, smoothT);
            _boomVel = Mathf.Lerp(_boomVel, targetBoomVel, smoothT);
            _stickVel = Mathf.Lerp(_stickVel, targetStickVel, smoothT);
            _bucketVel = Mathf.Lerp(_bucketVel, targetBucketVel, smoothT);

            SlewAngleDeg = Mathf.Repeat(SlewAngleDeg + _slewVel * dt + 180f, 360f) - 180f;

            float prevBoom = BoomAngleDeg;
            float prevStick = StickAngleDeg;
            float prevBucket = BucketAngleDeg;
            float prevViolation = ComputePoseViolation();

            float targetBoom = Mathf.Clamp(prevBoom + _boomVel * dt, boomMinDeg, boomMaxDeg);
            float targetStick = Mathf.Clamp(prevStick + _stickVel * dt, stickMinDeg, stickMaxDeg);
            float targetBucket = Mathf.Clamp(prevBucket + _bucketVel * dt, bucketMinDeg, bucketMaxDeg);

            if (TryApplyFeasiblePose(targetBoom, targetStick, targetBucket, prevViolation))
            {
                return;
            }

            // Per-axis binary search (so hitting a stop on one axis never locks the other two axes)
            float curBoom = StepAxis(prevBoom, targetBoom, 0, prevBoom, prevStick, prevBucket, prevViolation);
            float curStick = StepAxis(prevStick, targetStick, 1, curBoom, prevStick, prevBucket, prevViolation);
            float curBucket = StepAxis(prevBucket, targetBucket, 2, curBoom, curStick, prevBucket, prevViolation);

            if (Mathf.Abs(curBoom - targetBoom) > 1e-3f) _boomVel = 0f;
            if (Mathf.Abs(curStick - targetStick) > 1e-3f) _stickVel = 0f;
            if (Mathf.Abs(curBucket - targetBucket) > 1e-3f) _bucketVel = 0f;

            BoomAngleDeg = curBoom;
            StickAngleDeg = curStick;
            BucketAngleDeg = curBucket;
            ApplyJointTransforms();
        }

        private float StepAxis(float fromVal, float toVal, int axisIdx, float b, float s, float k, float prevViolation)
        {
            if (Mathf.Abs(toVal - fromVal) < 1e-5f) return fromVal;
            float tb = axisIdx == 0 ? toVal : b;
            float ts = axisIdx == 1 ? toVal : s;
            float tk = axisIdx == 2 ? toVal : k;
            if (TryApplyFeasiblePose(tb, ts, tk, prevViolation)) return toVal;

            float lo = 0f, hi = 1f;
            for (int iter = 0; iter < 7; iter++)
            {
                float mid = (lo + hi) * 0.5f;
                float v = Mathf.Lerp(fromVal, toVal, mid);
                tb = axisIdx == 0 ? v : b;
                ts = axisIdx == 1 ? v : s;
                tk = axisIdx == 2 ? v : k;
                if (TryApplyFeasiblePose(tb, ts, tk, prevViolation)) lo = mid;
                else hi = mid;
            }
            return Mathf.Lerp(fromVal, toVal, lo);
        }

        private bool TryApplyFeasiblePose(float candBoom, float candStick, float candBucket, float prevViolation)
        {
            BoomAngleDeg = candBoom;
            StickAngleDeg = candStick;
            BucketAngleDeg = candBucket;
            ApplyJointTransforms();
            SolveBucketLinkage();
            float v = ComputePoseViolation();
            return v <= 0f || (prevViolation > 0f && v < prevViolation - 1e-5f);
        }

        private bool IsCurrentPoseFeasible()
        {
            return ComputePoseViolation() <= 0f;
        }

        private float ComputePoseViolation()
        {
            float violation = 0f;

            // 1. Check 4-bar linkage feasibility
            if (_hasLinkage && stick != null && bucketHLink != null)
            {
                Vector3 pHLink3 = stick.InverseTransformPoint(bucketHLink.position);
                float d = Vector2.Distance(new Vector2(pHLink3.y, pHLink3.z), _rockerPinYZ);
                float minD = Mathf.Abs(_rockerLen - _hLinkLen) + 0.015f;
                float maxD = (_rockerLen + _hLinkLen) - 0.015f;
                if (d < minD) violation = Mathf.Max(violation, minD - d);
                if (d > maxD) violation = Mathf.Max(violation, d - maxD);
            }

            // 2. Check CAT 320 07H hydraulic cylinder stroke limits
            if (boomCylLBarrel != null && boomCylLRod != null)
            {
                float liftLen = Vector3.Distance(boomCylLBarrel.position, boomCylLRod.position);
                if (liftLen < liftCylMinLen) violation = Mathf.Max(violation, liftCylMinLen - liftLen);
                if (liftLen > liftCylMaxLen) violation = Mathf.Max(violation, liftLen - liftCylMaxLen);
            }
            if (stickCylBarrel != null && stickCylRod != null)
            {
                float stickLen = Vector3.Distance(stickCylBarrel.position, stickCylRod.position);
                if (stickLen < stickCylMinLen) violation = Mathf.Max(violation, stickCylMinLen - stickLen);
                if (stickLen > stickCylMaxLen) violation = Mathf.Max(violation, stickLen - stickCylMaxLen);
            }
            if (bucketCylBarrel != null && bucketCylRod != null)
            {
                float toolLen = Vector3.Distance(bucketCylBarrel.position, bucketCylRod.position);
                if (toolLen < toolCylMinLen) violation = Mathf.Max(violation, toolCylMinLen - toolLen);
                if (toolLen > toolCylMaxLen) violation = Mathf.Max(violation, toolLen - toolCylMaxLen);
            }

            // 3. Check full bucket convex hull against ground & cab/undercarriage keep-out zone
            if (bucket != null && _bucketHullLocal != null && _bucketHullLocal.Length > 0)
            {
                Transform slewRef = upperCarriage != null ? upperCarriage : transform;
                Vector3 fwdAxis = slewRef.TransformDirection(Vector3.down); // Blender -Y = Unity +Z forward
                Vector3 slewOrigin = slewRef.position;

                for (int i = 0; i < _bucketHullLocal.Length; i++)
                {
                    Vector3 wp = bucket.TransformPoint(_bucketHullLocal[i]);
                    if (wp.y < _effectiveMinGroundY)
                        violation = Mathf.Max(violation, _effectiveMinGroundY - wp.y);

                    // Keep bucket clear of cab & undercarriage front
                    Vector3 rel = wp - slewOrigin;
                    float fwd = Vector3.Dot(rel, fwdAxis);
                    float up = wp.y - groundY;
                    if (fwd < cabKeepOutForwardZ && up < cabKeepOutHeightY)
                        violation = Mathf.Max(violation, Mathf.Min(cabKeepOutForwardZ - fwd, cabKeepOutHeightY - up));
                }
            }

            return violation;
        }

        private void ApplyJointTransforms()
        {
            if (upperCarriage != null)
                upperCarriage.localRotation = _restUpperRot * Quaternion.AngleAxis(SlewAngleDeg, _slewAxis);
            if (boom != null)
                boom.localRotation = _restBoomRot * Quaternion.AngleAxis(BoomAngleDeg, _boomAxis);
            if (stick != null)
                stick.localRotation = _restStickRot * Quaternion.AngleAxis(StickAngleDeg, _stickAxis);
            if (bucket != null)
                bucket.localRotation = _restBucketRot * Quaternion.AngleAxis(BucketAngleDeg, _bucketAxis);
        }

        private void SolveBucketLinkage()
        {
            if (!_hasLinkage || stick == null || bucket == null || bucketRocker == null || bucketHLink == null)
                return;

            Vector3 pHLink3 = stick.InverseTransformPoint(bucketHLink.position);
            Vector2 pHLink = new Vector2(pHLink3.y, pHLink3.z);

            Vector2 diff = pHLink - _rockerPinYZ;
            float dist = diff.magnitude;
            if (dist < 1e-4f) return;

            float minD = Mathf.Abs(_rockerLen - _hLinkLen) + 0.002f;
            float maxD = (_rockerLen + _hLinkLen) - 0.002f;
            float clampedDist = Mathf.Clamp(dist, minD, maxD);

            float a = (_rockerLen * _rockerLen - _hLinkLen * _hLinkLen + clampedDist * clampedDist) / (2f * clampedDist);
            float hSq = Mathf.Max(0f, _rockerLen * _rockerLen - a * a);
            float h = Mathf.Sqrt(hSq);

            Vector2 dir = diff / dist;
            Vector2 perp = new Vector2(-dir.y, dir.x) * _linkageCrossSign;
            Vector2 pRod = _rockerPinYZ + dir * a + perp * h;

            // Rotate BucketRocker around local X
            Vector2 curRockerToRod = (pRod - _rockerPinYZ).normalized;
            float rockerDelta = SignedAngleYZ(_restRockerToRodYZ, curRockerToRod);
            bucketRocker.localRotation = _restRockerRot * Quaternion.AngleAxis(rockerDelta, Vector3.right);

            // Rotate BucketHLink around local X
            Vector3 pRodWorld = stick.TransformPoint(new Vector3(bucketRocker.localPosition.x, pRod.x, pRod.y));
            Vector3 rodInBucket = bucket.InverseTransformPoint(pRodWorld);
            Vector3 hLinkInBucket = bucketHLink.localPosition;
            Vector2 curHLinkToRod = new Vector2(rodInBucket.y - hLinkInBucket.y, rodInBucket.z - hLinkInBucket.z).normalized;
            float hLinkDelta = SignedAngleYZ(_restHLinkToRodInBucketYZ, curHLinkToRod);
            bucketHLink.localRotation = _restHLinkRot * Quaternion.AngleAxis(hLinkDelta, Vector3.right);
        }

        private static float SignedAngleYZ(Vector2 fromYZ, Vector2 toYZ)
        {
            Vector3 a = new Vector3(0f, fromYZ.x, fromYZ.y);
            Vector3 b = new Vector3(0f, toYZ.x, toYZ.y);
            return Vector3.SignedAngle(a, b, Vector3.right);
        }

        private void UpdateCylinders()
        {
            if (_cylinders == null) return;
            for (int i = 0; i < _cylinders.Length; i++)
            {
                var c = _cylinders[i];
                if (!c.valid) continue;

                // Aim barrel toward rod pivot in barrel's parent space
                Vector3 rodInBarrelParent = c.barrel.parent.InverseTransformPoint(c.rod.position);
                Vector3 bDir = rodInBarrelParent - c.barrel.localPosition;
                bDir.x = 0f;
                if (bDir.sqrMagnitude > 1e-6f)
                {
                    float bAngle = Vector3.SignedAngle(c.barrelRestDir, bDir.normalized, Vector3.right);
                    c.barrel.localRotation = Quaternion.AngleAxis(bAngle, Vector3.right) * c.barrelRestRot;
                }

                // Aim rod toward barrel pivot in rod's parent space
                Vector3 barrelInRodParent = c.rod.parent.InverseTransformPoint(c.barrel.position);
                Vector3 rDir = barrelInRodParent - c.rod.localPosition;
                rDir.x = 0f;
                if (rDir.sqrMagnitude > 1e-6f)
                {
                    float rAngle = Vector3.SignedAngle(c.rodRestDir, rDir.normalized, Vector3.right);
                    c.rod.localRotation = Quaternion.AngleAxis(rAngle, Vector3.right) * c.rodRestRot;
                }
            }
        }
    }
}
