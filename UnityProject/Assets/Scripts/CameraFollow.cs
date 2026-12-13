using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Cameră Liftoff dedicată FPV: Orbit 3D Live în Meniu și cameră FPV montată rigid pe cadru cu uptilt [ / ],
    /// recul G-force la accelerație/Boost, FOV dinamic, particule periferice de viteză și atașare automată FpvCameraPostFX.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        [Header("Ținta de Urmărit")]
        public Transform target;
        public Transform visualModel;
        public DroneController droneController;
        public RaceManager raceManager;

        [Header("Cameră FPV")]
        public float fpvTiltAngle = 12f; // Uptilt reglabil între 0° și 45°
        public Vector3 fpvOffset = new Vector3(0f, 0.22f, 0.55f);
        public float fpvBaseFOV = 100f;
        public float fpvMaxFOV = 132f;
        public float fpvShakeAmplitude = 0.03f;
        public float fovSmoothSpeed = 9f;

        private Camera cam;
        private Renderer[] visualRenderers;
        private bool wasMenuOrbit;
        private ParticleSystem speedStreaks;
        private Material speedStreaksMat;
        private Texture2D speedStreaksTex;

        public bool IsFpvMode => true;
        public float FpvTiltAngle => fpvTiltAngle;
        public float BaseFov => fpvBaseFOV;

        public void AdjustTilt(float delta) => fpvTiltAngle = Mathf.Clamp(fpvTiltAngle + delta, 0f, 45f);

        public void AdjustFov(float delta)
        {
            fpvBaseFOV = Mathf.Clamp(fpvBaseFOV + delta, 80f, 120f);
            fpvMaxFOV = Mathf.Min(136f, fpvBaseFOV + 32f);
        }

        void Start()
        {
            cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.allowMSAA = true;
                cam.allowHDR = true;
            }

            if (raceManager == null) raceManager = FindFirstObjectByType<RaceManager>();
            if (target != null && droneController == null)
                droneController = target.GetComponent<DroneController>();
            if (visualModel == null && droneController != null)
                visualModel = droneController.visualModel;

            // Asigură efectele optice de cameră chiar dacă scena nu a fost regenerată încă
            FpvCameraPostFX postFx = GetComponent<FpvCameraPostFX>();
            if (postFx == null) postFx = gameObject.AddComponent<FpvCameraPostFX>();
            postFx.cameraFollow = this;
            postFx.droneController = droneController;

            CreateSpeedStreaksParticleSystem();

            CacheVisualRenderers();
            bool inMenu = raceManager != null && raceManager.State == RaceManager.GameState.Menu;
            wasMenuOrbit = inMenu;
            ApplyVisualVisibility(inMenu);
        }

        void OnDestroy()
        {
            if (speedStreaksMat != null) Destroy(speedStreaksMat);
            if (speedStreaksTex != null) Destroy(speedStreaksTex);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.LeftBracket)) AdjustTilt(-2.5f);
            if (Input.GetKeyDown(KeyCode.RightBracket)) AdjustTilt(+2.5f);
        }

        void LateUpdate()
        {
            if (target == null) return;

            bool inMenu = raceManager != null && raceManager.State == RaceManager.GameState.Menu;
            if (inMenu != wasMenuOrbit)
            {
                wasMenuOrbit = inMenu;
                ApplyVisualVisibility(inMenu);
            }

            if (inMenu)
            {
                UpdateMenuOrbitCamera();
                UpdateSpeedStreaks(true, 0f, 0f, false);
                return;
            }

            float speedNorm = droneController != null ? droneController.CurrentSpeedNormalized : 0f;
            float speedKmh = droneController != null ? droneController.CurrentSpeedKmh : 0f;
            float accelKick = droneController != null ? droneController.AccelerationKick : 0f;
            bool boosting = droneController != null && droneController.IsBoosting;

            UpdateFpvCamera(speedNorm, accelKick, boosting);
            UpdateSpeedStreaks(false, speedKmh, accelKick, boosting);

            if (cam != null)
            {
                float speedFov = Mathf.Lerp(fpvBaseFOV, fpvMaxFOV, speedNorm * speedNorm);
                float targetFov = Mathf.Min(136f, speedFov + accelKick * 9f + (boosting ? 7f : 0f));
                float fovLerp = 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, fovLerp);
            }
        }

        private void UpdateMenuOrbitCamera()
        {
            // Orbită lentă pe lângă drona pregătită pe pistă, privind spre prima poartă (Meniu Liftoff Live 3D)
            float angleDeg = Mathf.Sin(Time.time * 0.22f) * 32f - 16f;
            Vector3 offset = Quaternion.Euler(0f, angleDeg, 0f) * new Vector3(-2.6f, 1.35f, -4.6f);
            transform.position = target.position + offset;
            Vector3 lookPoint = target.position + target.forward * 8.5f + Vector3.up * 0.65f;
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);

            if (cam != null)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 62f, Time.deltaTime * 4f);
        }

        private void UpdateFpvCamera(float speedNorm, float accelKick, bool boosting)
        {
            Transform basis = visualModel != null ? visualModel : target;

            float propwash = droneController != null ? droneController.PropwashIntensity : 0f;
            float shakeIntensity = (speedNorm * speedNorm * 0.65f + propwash * 0.85f + accelKick * 0.35f) * fpvShakeAmplitude;
            if (boosting) shakeIntensity *= 1.65f;

            Vector3 shake = new Vector3(
                (Mathf.PerlinNoise(Time.time * 32f, 0f) - 0.5f) * shakeIntensity,
                (Mathf.PerlinNoise(0f, Time.time * 32f) - 0.5f) * shakeIntensity,
                0f
            );

            // Recul G-force spre spate (-Z) și ușoară ridicare a botului camerei la accelerații violente
            float recoilPull = -0.22f * accelKick - (boosting ? 0.04f : 0f);
            Vector3 dynamicOffset = fpvOffset + new Vector3(0f, 0f, recoilPull);

            transform.position = basis.TransformPoint(dynamicOffset) + shake;
            // Uptilt negativ pe axa X în Unity orientează camera în sus față de planul dronei
            transform.rotation = basis.rotation * Quaternion.Euler(-fpvTiltAngle - 3.2f * accelKick, 0f, 0f);
        }

        private void CreateSpeedStreaksParticleSystem()
        {
            Transform existing = transform.Find("SpeedStreaks");
            if (existing != null)
            {
                speedStreaks = existing.GetComponent<ParticleSystem>();
                if (speedStreaks != null) return;
            }

            GameObject streaksObj = new GameObject("SpeedStreaks");
            streaksObj.transform.SetParent(transform, false);
            streaksObj.transform.localPosition = new Vector3(0f, 0f, 6.0f);
            streaksObj.transform.localRotation = Quaternion.identity;

            speedStreaks = streaksObj.AddComponent<ParticleSystem>();
            speedStreaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = speedStreaks.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
            main.startColor = new Color(0.84f, 0.95f, 1.0f, 0.14f);
            main.maxParticles = 140;

            var emission = speedStreaks.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = speedStreaks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5.6f;
            shape.radiusThickness = 0.35f;
            shape.scale = new Vector3(1.65f, 1.0f, 1.0f);

            var vel = speedStreaks.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-34f, -24f);

            var col = speedStreaks.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.25f),
                    new GradientAlphaKey(0.8f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            col.color = grad;

            ParticleSystemRenderer renderer = streaksObj.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.cameraVelocityScale = 0f;
            renderer.velocityScale = 0.085f;
            renderer.lengthScale = 0.6f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader != null)
            {
                speedStreaksTex = BuildSoftStreakTexture();
                speedStreaksMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                speedStreaksMat.mainTexture = speedStreaksTex;
                if (shader.name == "Particles/Standard Unlit")
                {
                    speedStreaksMat.SetFloat("_Mode", 4f); // Additive
                    speedStreaksMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    speedStreaksMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    speedStreaksMat.SetInt("_ZWrite", 0);
                    speedStreaksMat.SetOverrideTag("RenderType", "Transparent");
                    speedStreaksMat.renderQueue = 3000;
                    speedStreaksMat.EnableKeyword("_ALPHABLEND_ON");
                }
                if (speedStreaksMat.HasProperty("_Color"))
                    speedStreaksMat.SetColor("_Color", Color.white);
                if (speedStreaksMat.HasProperty("_TintColor"))
                    speedStreaksMat.SetColor("_TintColor", Color.white);
                renderer.sharedMaterial = speedStreaksMat;
            }
        }

        private void UpdateSpeedStreaks(bool disableStreaks, float speedKmh, float accelKick, bool boosting)
        {
            if (speedStreaks == null) return;

            var emission = speedStreaks.emission;
            if (disableStreaks || speedKmh <= 65f)
            {
                emission.rateOverTime = 0f;
                if (disableStreaks && speedStreaks.isPlaying)
                    speedStreaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (!speedStreaks.isPlaying) speedStreaks.Play();

            float speedFactor = Mathf.Clamp01((speedKmh - 65f) / 155f);
            float intensity = Mathf.Clamp01(speedFactor * (boosting ? 1.35f : 0.85f) + accelKick * 0.35f);

            emission.rateOverTime = Mathf.Lerp(8f, boosting ? 76f : 44f, intensity);

            var main = speedStreaks.main;
            float alpha = Mathf.Lerp(0.06f, boosting ? 0.28f : 0.16f, intensity);
            main.startColor = new Color(0.84f, 0.95f, 1.0f, alpha);

            var vel = speedStreaks.velocityOverLifetime;
            vel.z = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(-36f, -66f, intensity),
                Mathf.Lerp(-24f, -48f, intensity)
            );
        }

        private static Texture2D BuildSoftStreakTexture()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a *= a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void CacheVisualRenderers()
        {
            if (visualModel != null)
                visualRenderers = visualModel.GetComponentsInChildren<Renderer>(true);
        }

        private void ApplyVisualVisibility(bool showBody)
        {
            if (visualRenderers == null || visualRenderers.Length == 0) CacheVisualRenderers();
            if (visualRenderers == null) return;

            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null) visualRenderers[i].enabled = showBody;
            }
        }
    }
}
