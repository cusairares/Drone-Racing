using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Post-procesare optică real-time pentru camera FPV (distorsiune lentile GoPro 2.1mm,
    /// aberație cromatică, blur radial de viteză, bloom HDR, tonemapping ACES și glitch la impact).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FpvCameraPostFX : MonoBehaviour
    {
        public enum CameraLensPreset
        {
            GoProHD,
            CleanDigital,
            AnalogFPV
        }

        public Shader postFxShader;
        public CameraLensPreset lensPreset = CameraLensPreset.GoProHD;
        public DroneController droneController;
        public CameraFollow cameraFollow;

        private Camera cam;
        private Material postFxMat;
        private float crashGlitch;

        void OnEnable()
        {
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;

            cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.allowMSAA = true;
                cam.allowHDR = true;
            }

            if (postFxShader == null)
                postFxShader = Shader.Find("Hidden/DroneRacing/FpvCameraPostFX");

            if (postFxShader != null && postFxShader.isSupported && postFxMat == null)
            {
                postFxMat = new Material(postFxShader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        void Start()
        {
            if (cameraFollow == null) cameraFollow = GetComponent<CameraFollow>();
            if (droneController == null && cameraFollow != null) droneController = cameraFollow.droneController;
        }

        void OnDisable()
        {
            if (postFxMat != null)
            {
                DestroyImmediate(postFxMat);
                postFxMat = null;
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.G))
            {
                CyclePreset();
            }

            if (droneController != null && droneController.LastImpactIntensity > crashGlitch)
            {
                crashGlitch = droneController.LastImpactIntensity;
            }
            crashGlitch = Mathf.MoveTowards(crashGlitch, 0f, Time.deltaTime * 2.8f);
        }

        public void CyclePreset()
        {
            int next = ((int)lensPreset + 1) % 3;
            lensPreset = (CameraLensPreset)next;
        }

        public string GetPresetLabel()
        {
            switch (lensPreset)
            {
                case CameraLensPreset.CleanDigital: return "CLEAN HD";
                case CameraLensPreset.AnalogFPV:    return "ANALOG";
                default:                            return "GOPRO HD";
            }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (postFxMat == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            bool isFpv = cameraFollow == null || cameraFollow.IsFpvMode;
            float speedNorm = droneController != null ? droneController.CurrentSpeedNormalized : 0f;
            float accelKick = droneController != null ? droneController.AccelerationKick : 0f;
            bool boosting = droneController != null && droneController.IsBoosting;

            float targetDist = lensPreset == CameraLensPreset.CleanDigital ? 0.05f : (lensPreset == CameraLensPreset.AnalogFPV ? 0.25f : 0.20f);
            if (!isFpv) targetDist *= 0.35f;

            float ca = lensPreset == CameraLensPreset.CleanDigital ? 0.0015f : (lensPreset == CameraLensPreset.AnalogFPV ? 0.007f : 0.0038f);
            float vignette = lensPreset == CameraLensPreset.CleanDigital ? 0.14f : (lensPreset == CameraLensPreset.AnalogFPV ? 0.40f : 0.24f);
            float analogMix = lensPreset == CameraLensPreset.AnalogFPV ? 0.72f : 0.0f;
            float blur = speedNorm * speedNorm * (boosting ? 0.032f : 0.016f) + accelKick * 0.022f;

            postFxMat.SetFloat("_Distortion", targetDist);
            postFxMat.SetFloat("_Chromatic", ca + speedNorm * 0.002f + accelKick * 0.003f);
            postFxMat.SetFloat("_SpeedBlur", blur);
            postFxMat.SetFloat("_Vignette", vignette);
            postFxMat.SetFloat("_BloomIntensity", boosting ? 0.52f : 0.32f);
            postFxMat.SetFloat("_Exposure", 1.06f);
            postFxMat.SetFloat("_Contrast", lensPreset == CameraLensPreset.AnalogFPV ? 1.16f : 1.08f);
            postFxMat.SetFloat("_Saturation", lensPreset == CameraLensPreset.AnalogFPV ? 0.92f : 1.12f);
            postFxMat.SetFloat("_AnalogMix", analogMix);
            postFxMat.SetFloat("_CrashGlitch", Mathf.Clamp01(crashGlitch));

            Graphics.Blit(src, dst, postFxMat);
        }
    }
}
