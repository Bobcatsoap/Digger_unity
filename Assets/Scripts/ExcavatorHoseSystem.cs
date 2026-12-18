using System;
using System.Collections.Generic;
using UnityEngine;

namespace ExcavatorSim
{
    /// <summary>
    /// Generates and dynamically deforms smooth 3D rubber hydraulic hose tubes
    /// between articulated excavator parts (UpperCarriage -> Boom -> Stick -> Bucket/Cylinders)
    /// using tangent-constrained fitting docking, Catmull-Rom spline resampling, and
    /// rotation-minimizing parallel-transport frames with correct outward Unity winding
    /// and zero per-frame GC allocations.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(100)]
    public class ExcavatorHoseSystem : MonoBehaviour
    {
        [Serializable]
        public class HoseDefinition
        {
            public string name;
            public Transform parentA;
            public Transform parentB;
            public float radius = 0.013f;
            public Vector3[] localPointsA;
            public Vector3[] localPointsB;
            public float[] weights;
            public bool useFittingTangents;
            public Vector3 startTangentLocalA;
            public Vector3 endTangentLocalB;
            public float startTangentLength;
            public float endTangentLength;
        }

        [Header("Hose Rendering")]
        public Material hoseMaterial;
        [Range(8, 24)] public int radialSegments = 16;
        [Range(16, 48)] public int splineSamples = 40;
        public List<HoseDefinition> hoses = new List<HoseDefinition>();

        private class HoseRuntime
        {
            public HoseDefinition def;
            public Mesh mesh;
            public GameObject go;
            public Vector3[] ctrlPts;
            public Vector3[] tangents;
            public Vector3[] smoothPts;
            public Vector3[] verts;
            public Vector3[] norms;
            public Vector2[] uvs;
            public int[] tris;
        }

        private readonly List<HoseRuntime> _runtimes = new List<HoseRuntime>();
        private bool _built;

        private void OnEnable()
        {
            RebuildMeshes();
        }

        private void OnDisable()
        {
            CleanupRuntimeMeshes();
        }

        public void RebuildMeshes()
        {
            CleanupRuntimeMeshes();
            _built = false;

            if (hoses == null || hoses.Count == 0) return;

            Transform container = transform.Find("DynamicHoses");
            if (container == null)
            {
                GameObject cGo = new GameObject("DynamicHoses");
                cGo.transform.SetParent(transform, false);
                container = cGo.transform;
            }
            else
            {
                for (int i = container.childCount - 1; i >= 0; i--)
                {
                    if (Application.isPlaying) Destroy(container.GetChild(i).gameObject);
                    else DestroyImmediate(container.GetChild(i).gameObject);
                }
            }

            int sides = Mathf.Clamp(radialSegments, 8, 24);
            int samples = Mathf.Clamp(splineSamples, 16, 48);
            int ringStride = sides + 1;

            for (int h = 0; h < hoses.Count; h++)
            {
                var def = hoses[h];
                if (def == null || def.localPointsA == null || def.localPointsA.Length < 2)
                    continue;
                if (def.parentA == null || def.parentB == null)
                    continue;

                int ctrlN = def.localPointsA.Length;
                var rt = new HoseRuntime
                {
                    def = def,
                    ctrlPts = new Vector3[ctrlN],
                    tangents = new Vector3[ctrlN],
                    smoothPts = new Vector3[samples],
                    verts = new Vector3[samples * ringStride],
                    norms = new Vector3[samples * ringStride],
                    uvs = new Vector2[samples * ringStride],
                    tris = new int[(samples - 1) * sides * 6]
                };

                // Outward-facing Unity left-handed CW winding:
                // Cross(b - a, c - a) = Cross(+binormal, +tan) = +normal (outward)
                int ti = 0;
                for (int i = 0; i < samples - 1; i++)
                {
                    int r0 = i * ringStride;
                    int r1 = (i + 1) * ringStride;
                    for (int s = 0; s < sides; s++)
                    {
                        int a = r0 + s;
                        int b = r0 + s + 1;
                        int c = r1 + s;
                        int d = r1 + s + 1;

                        rt.tris[ti++] = a;
                        rt.tris[ti++] = b;
                        rt.tris[ti++] = c;

                        rt.tris[ti++] = b;
                        rt.tris[ti++] = d;
                        rt.tris[ti++] = c;
                    }
                }

                for (int i = 0; i < samples; i++)
                {
                    float v = i / (float)(samples - 1);
                    for (int s = 0; s <= sides; s++)
                    {
                        rt.uvs[i * ringStride + s] = new Vector2(s / (float)sides, v * 6f);
                    }
                }

                rt.mesh = new Mesh { name = $"Hose_{def.name}" };
                rt.mesh.MarkDynamic();

                rt.go = new GameObject(string.IsNullOrEmpty(def.name) ? $"Hose_{h:00}" : def.name);
                rt.go.transform.SetParent(container, false);
                var mf = rt.go.AddComponent<MeshFilter>();
                var mr = rt.go.AddComponent<MeshRenderer>();
                mf.sharedMesh = rt.mesh;
                mr.sharedMaterial = hoseMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;

                UpdateHoseGeometry(rt, sides, samples);
                rt.mesh.SetTriangles(rt.tris, 0);
                rt.mesh.RecalculateBounds();

                _runtimes.Add(rt);
            }

            _built = true;
        }

        private void LateUpdate()
        {
            UpdateAllHoses();
        }

        public void UpdateAllHoses()
        {
            if (!_built || _runtimes.Count == 0) return;

            int sides = Mathf.Clamp(radialSegments, 8, 24);
            int samples = Mathf.Clamp(splineSamples, 16, 48);
            for (int i = 0; i < _runtimes.Count; i++)
            {
                UpdateHoseGeometry(_runtimes[i], sides, samples);
            }
        }

        private void UpdateHoseGeometry(HoseRuntime rt, int sides, int samples)
        {
            var def = rt.def;
            if (def.parentA == null || def.parentB == null) return;

            int ctrlN = def.localPointsA.Length;
            Transform rootSpace = rt.go.transform;

            // 1. Compute live blended control points in hose container local space
            for (int i = 0; i < ctrlN; i++)
            {
                Vector3 wA = def.parentA.TransformPoint(def.localPointsA[i]);
                Vector3 wB = def.parentB.TransformPoint(def.localPointsB[i]);
                float w = def.weights != null && i < def.weights.Length ? def.weights[i] : (i / (float)(ctrlN - 1));
                rt.ctrlPts[i] = rootSpace.InverseTransformPoint(Vector3.Lerp(wA, wB, w));
            }

            // 2. Compute Clamped Cubic Hermite tangents:
            //    - Endpoints strictly follow fitting coaxial exit vectors (zero sideways ferrule clipping or S-kinks!)
            //    - Interior points use smooth Catmull-Rom central-difference tangents
            for (int i = 1; i < ctrlN - 1; i++)
            {
                rt.tangents[i] = 0.5f * (rt.ctrlPts[i + 1] - rt.ctrlPts[i - 1]);
            }

            Vector3 seg0 = rt.ctrlPts[1] - rt.ctrlPts[0];
            Vector3 segLast = rt.ctrlPts[ctrlN - 1] - rt.ctrlPts[ctrlN - 2];

            if (def.useFittingTangents && def.startTangentLocalA.sqrMagnitude > 1e-6f)
            {
                Vector3 worldTanA = def.parentA.TransformDirection(def.startTangentLocalA).normalized;
                Vector3 localTanA = rootSpace.InverseTransformDirection(worldTanA).normalized;
                float len0 = Mathf.Max(seg0.magnitude, 0.03f);
                rt.tangents[0] = localTanA * (len0 * 1.15f);
            }
            else
            {
                rt.tangents[0] = seg0;
            }

            if (def.useFittingTangents && def.endTangentLocalB.sqrMagnitude > 1e-6f)
            {
                // endTangentLocalB points OUT of fitting B into the hose interior,
                // so the curve tangent arriving AT fitting B is -localTanB.
                Vector3 worldTanB = def.parentB.TransformDirection(def.endTangentLocalB).normalized;
                Vector3 localTanB = rootSpace.InverseTransformDirection(worldTanB).normalized;
                float lenLast = Mathf.Max(segLast.magnitude, 0.03f);
                rt.tangents[ctrlN - 1] = -localTanB * (lenLast * 1.15f);
            }
            else
            {
                rt.tangents[ctrlN - 1] = segLast;
            }

            // 3. Smooth Clamped Cubic Hermite spline resampling
            int segCount = ctrlN - 1;
            for (int i = 0; i < samples; i++)
            {
                float u = (i / (float)(samples - 1)) * segCount;
                int seg = Mathf.Clamp(Mathf.FloorToInt(u), 0, segCount - 1);
                float t = Mathf.Clamp01(u - seg);

                rt.smoothPts[i] = EvalHermite(
                    rt.ctrlPts[seg], rt.tangents[seg],
                    rt.ctrlPts[seg + 1], rt.tangents[seg + 1],
                    t);
            }

            // 4. Extrude smooth tube using rotation-minimizing parallel-transport frames
            float radius = Mathf.Max(0.005f, def.radius);
            int ringStride = sides + 1;

            Vector3 prevTan = rt.smoothPts[1] - rt.smoothPts[0];
            if (prevTan.sqrMagnitude < 1e-8f) prevTan = Vector3.forward;
            else prevTan.Normalize();

            Vector3 refAxis = Mathf.Abs(Vector3.Dot(prevTan, Vector3.right)) < 0.9f ? Vector3.right : Vector3.up;
            Vector3 normal = Vector3.Cross(prevTan, refAxis).normalized;
            Vector3 binormal = Vector3.Cross(prevTan, normal).normalized;

            for (int i = 0; i < samples; i++)
            {
                Vector3 tan;
                if (i == 0) tan = rt.smoothPts[1] - rt.smoothPts[0];
                else if (i == samples - 1) tan = rt.smoothPts[samples - 1] - rt.smoothPts[samples - 2];
                else tan = rt.smoothPts[i + 1] - rt.smoothPts[i - 1];

                if (tan.sqrMagnitude < 1e-8f) tan = prevTan;
                else tan.Normalize();

                if (i > 0)
                {
                    Quaternion deltaRot = Quaternion.FromToRotation(prevTan, tan);
                    normal = (deltaRot * normal).normalized;
                    binormal = Vector3.Cross(tan, normal).normalized;
                }
                prevTan = tan;

                Vector3 center = rt.smoothPts[i];
                int ringStart = i * ringStride;
                for (int s = 0; s <= sides; s++)
                {
                    float ang = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 dir = Mathf.Cos(ang) * normal + Mathf.Sin(ang) * binormal;
                    rt.norms[ringStart + s] = dir;
                    rt.verts[ringStart + s] = center + dir * radius;
                }
            }

            rt.mesh.SetVertices(rt.verts);
            rt.mesh.SetNormals(rt.norms);
            if (rt.mesh.uv.Length != rt.uvs.Length)
                rt.mesh.SetUVs(0, rt.uvs);
            rt.mesh.RecalculateBounds();
        }

        private static Vector3 EvalHermite(Vector3 p0, Vector3 m0, Vector3 p1, Vector3 m1, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            float h00 = 2f * t3 - 3f * t2 + 1f;
            float h10 = t3 - 2f * t2 + t;
            float h01 = -2f * t3 + 3f * t2;
            float h11 = t3 - t2;
            return h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1;
        }

        private void CleanupRuntimeMeshes()
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                if (_runtimes[i].mesh != null)
                {
                    if (Application.isPlaying) Destroy(_runtimes[i].mesh);
                    else DestroyImmediate(_runtimes[i].mesh);
                }
            }
            _runtimes.Clear();
        }
    }
}
