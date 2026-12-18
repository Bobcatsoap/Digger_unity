using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ExcavatorSim
{
    /// <summary>
    /// Drives real-time URP RenderTexture cameras for:
    /// 1. Cab CAT Monitor dual CCD backup/side-blindspot screens (REAR -> ccd0, RIGHT -> ccd1)
    ///    composited directly underneath the existing radar guide overlays (monitor_guides0/1).
    /// 2. Live rear-view mirror reflections (Cab_Mirror_Glass & UpperCarriage_Mirror_Glass).
    /// </summary>
    public class ExcavatorVisionSystem : MonoBehaviour
    {
        [Header("CAT Monitor CCD Screens")]
        public MeshRenderer rearCcdRenderer;
        public MeshRenderer rightCcdRenderer;
        public MeshRenderer rearGuidesRenderer;
        public MeshRenderer rightGuidesRenderer;
        public Camera rearCcdCamera;
        public Camera rightCcdCamera;
        public int ccdWidth = 512;
        public int ccdHeight = 256;

        [Header("Live Rear-View Mirrors")]
        public MeshRenderer cabMirrorRenderer;
        public MeshRenderer hoodMirrorRenderer;
        public Camera cabMirrorCamera;
        public Camera hoodMirrorCamera;
        public int mirrorResolution = 384;

        private RenderTexture _rearRt;
        private RenderTexture _rightRt;
        private RenderTexture _cabMirrorRt;
        private RenderTexture _hoodMirrorRt;

        private Material _rearMat;
        private Material _rightMat;
        private Material _cabMirrorMat;
        private Material _hoodMirrorMat;

        private void Awake()
        {
            Shader screenShader = Shader.Find("ExcavatorSim/URP Live Screen");
            if (screenShader == null) screenShader = Shader.Find("Universal Render Pipeline/Unlit");

            SetupChannel(rearCcdCamera, rearCcdRenderer, ccdWidth, ccdHeight, false, screenShader, ref _rearRt, ref _rearMat, "Live_RearCCD", 3001);
            SetupChannel(rightCcdCamera, rightCcdRenderer, ccdWidth, ccdHeight, false, screenShader, ref _rightRt, ref _rightMat, "Live_RightCCD", 3001);
            SetupChannel(cabMirrorCamera, cabMirrorRenderer, mirrorResolution, mirrorResolution, true, screenShader, ref _cabMirrorRt, ref _cabMirrorMat, "Live_CabMirror", 2005);
            SetupChannel(hoodMirrorCamera, hoodMirrorRenderer, mirrorResolution, mirrorResolution, true, screenShader, ref _hoodMirrorRt, ref _hoodMirrorMat, "Live_HoodMirror", 2005);

            // Auto-wire radar guide overlays if not assigned in Inspector
            if (rearGuidesRenderer == null && rearCcdRenderer != null && rearCcdRenderer.transform.parent != null)
                rearGuidesRenderer = rearCcdRenderer.transform.parent.Find("Cab_Decal_monitor_guides0")?.GetComponent<MeshRenderer>();
            if (rightGuidesRenderer == null && rightCcdRenderer != null && rightCcdRenderer.transform.parent != null)
                rightGuidesRenderer = rightCcdRenderer.transform.parent.Find("Cab_Decal_monitor_guides1")?.GetComponent<MeshRenderer>();

            // Composite radar guide PNGs directly into the live CCD shader & hide the opaque guide quads
            AttachOverlay(_rearMat, rearGuidesRenderer);
            AttachOverlay(_rightMat, rightGuidesRenderer);

            // Physically order live CCD screens slightly toward driver eye (-Z) in front of monitor_dual
            NudgeTowardDriver(rearCcdRenderer, 0.0020f);
            NudgeTowardDriver(rightCcdRenderer, 0.0020f);
        }

        private static void AttachOverlay(Material screenMat, MeshRenderer guideMr)
        {
            if (screenMat == null || guideMr == null) return;
            Texture guideTex = null;
            if (guideMr.sharedMaterial != null)
            {
                if (guideMr.sharedMaterial.HasProperty("_BaseMap")) guideTex = guideMr.sharedMaterial.GetTexture("_BaseMap");
                if (guideTex == null && guideMr.sharedMaterial.HasProperty("_MainTex")) guideTex = guideMr.sharedMaterial.GetTexture("_MainTex");
            }
            if (guideTex != null && screenMat.HasProperty("_OverlayMap"))
            {
                screenMat.SetTexture("_OverlayMap", guideTex);
                screenMat.SetFloat("_HasOverlay", 1f);
            }
            guideMr.enabled = false;
        }

        private void NudgeTowardDriver(MeshRenderer mr, float meters)
        {
            if (mr == null) return;
            mr.transform.position -= transform.forward * meters;
        }

        private void OnDestroy()
        {
            ReleaseChannel(rearCcdCamera, ref _rearRt, ref _rearMat);
            ReleaseChannel(rightCcdCamera, ref _rightRt, ref _rightMat);
            ReleaseChannel(cabMirrorCamera, ref _cabMirrorRt, ref _cabMirrorMat);
            ReleaseChannel(hoodMirrorCamera, ref _hoodMirrorRt, ref _hoodMirrorMat);
        }

        private static void SetupChannel(Camera cam, MeshRenderer mr, int w, int h, bool mirrorFlipX, Shader shader,
            ref RenderTexture rt, ref Material mat, string name, int queue)
        {
            if (cam == null || mr == null || shader == null) return;

            rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32)
            {
                name = name + "_RT",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();

            cam.targetTexture = rt;
            cam.depth = -10;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.enabled = true; // native URP RenderTexture rendering!
            var ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null)
            {
                ucd.renderPostProcessing = false;
                ucd.renderShadows = false;
            }

            mat = new Material(shader) { name = name + "_Mat" };
            mat.renderQueue = queue;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", mirrorFlipX ? new Color(0.86f, 0.90f, 0.92f, 1f) : Color.white);
            if (mat.HasProperty("_FlipX")) mat.SetFloat("_FlipX", mirrorFlipX ? 1f : 0f);

            mr.sharedMaterial = mat;
        }

        private static void ReleaseChannel(Camera cam, ref RenderTexture rt, ref Material mat)
        {
            if (cam != null) { cam.enabled = false; cam.targetTexture = null; }
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            if (mat != null) { Destroy(mat); mat = null; }
        }
    }
}
