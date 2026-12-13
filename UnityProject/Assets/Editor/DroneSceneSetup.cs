#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DroneRacing.EditorTools
{
    /// <summary>
    /// Script de Editor pentru configurarea completă a hărții Liftoff "AeroPark Airfield":
    /// dronă FPV cu loop audio real, muzică, 10 porți (Hangar Fly-Through + Dive Tower),
    /// texturi PBR Poly Haven, Skybox HDRI 360° și interfață UI Toolkit.
    /// </summary>
    public static class DroneSceneSetup
    {
        private const float GateMajorRadius = 4.5f;
        private const float GateMinorRadius = 0.32f;
        private static readonly Vector3 StartPosition = new Vector3(0f, 4f, 0f);

        [MenuItem("Drone Racing/Setup Complete Game")]
        public static void SetupCompleteGame()
        {
            DestroyIfExists("PlayerDrone");
            DestroyIfExists("RaceCourse");
            DestroyIfExists("GameManager");
            DestroyIfExists("MapEnvironment");
            DestroyIfExists("GroundReference");
            DestroyIfExists("GateGuideLine");

            EnsureGeneratedFolder();

            DroneController controller = BuildDrone();
            Transform[] gates = BuildRaceCourse(out Material activeMat, out Material passedMat, out Material upcomingMat);
            CameraFollow camFollow = SetupCamera(controller);
            SetupGameManager(controller, camFollow, gates, activeMat, passedMat, upcomingMat);
            SetupEnvironment(gates);

            AssetDatabase.SaveAssets();
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }
            const string scenePath = "Assets/Scenes/DroneRacing.unity";
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

            Selection.activeGameObject = controller.gameObject;
            Debug.Log("[Drone Racing] AeroPark Airfield (PBR + HDRI + Real Drone Audio + UI Toolkit) salvata in " + scenePath);
        }

        private static DroneController BuildDrone()
        {
            GameObject droneRoot = new GameObject("PlayerDrone");
            droneRoot.transform.position = StartPosition;

            DroneController controller = droneRoot.AddComponent<DroneController>();
            PropellerAnimator propAnim = droneRoot.AddComponent<PropellerAnimator>();
            DroneAudio droneAudio = droneRoot.AddComponent<DroneAudio>();

            AudioClip motorLoop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/DroneMotorLoop.wav");
            if (motorLoop != null) droneAudio.motorLoopClip = motorLoop;

            AudioClip music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/RacingMusic.mp3");
            if (music != null) droneAudio.musicClip = music;

            GameObject visualModel = new GameObject("VisualModel");
            visualModel.transform.SetParent(droneRoot.transform, false);
            controller.visualModel = visualModel.transform;

            GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Drone/drone.fbx");
            if (fbxPrefab != null)
                BuildFromExternalFbx(fbxPrefab, visualModel.transform, propAnim);
            else
                BuildProceduralDrone(visualModel.transform, propAnim);

            return controller;
        }

        private static Transform[] BuildRaceCourse(out Material activeGateMat, out Material passedGateMat, out Material upcomingGateMat)
        {
            activeGateMat = CreatePbrMaterial(
                "ActiveGateMat",
                "Assets/Textures/gate_active_diff.png",
                "Assets/Textures/fabric_pattern_05_nor_gl_1k.jpg",
                Color.white,
                new Vector2(12f, 1f),
                0.15f,
                0.42f,
                "Assets/Textures/gate_emissive_mask.png",
                new Color(0.0f, 1.35f, 1.65f));
            passedGateMat = CreatePbrMaterial(
                "PassedGateMat",
                "Assets/Textures/gate_passed_diff.png",
                "Assets/Textures/fabric_pattern_05_nor_gl_1k.jpg",
                Color.white,
                new Vector2(12f, 1f),
                0.15f,
                0.38f,
                "Assets/Textures/gate_emissive_mask.png",
                new Color(0.15f, 1.1f, 0.45f));
            upcomingGateMat = CreatePbrMaterial(
                "UpcomingGateMat",
                "Assets/Textures/gate_upcoming_diff.png",
                "Assets/Textures/fabric_pattern_05_nor_gl_1k.jpg",
                Color.white,
                new Vector2(12f, 1f),
                0.15f,
                0.40f,
                "Assets/Textures/gate_emissive_mask.png",
                new Color(1.25f, 0.48f, 0.08f));

            Mesh torusMesh = SaveAsset(CreateTorusMesh(GateMajorRadius, GateMinorRadius, 48, 20), "RacingGateTorus.asset");
            Material holoMat = CreateHoloGateMaterial();
            GameObject courseRoot = new GameObject("RaceCourse");

            // Circuit AeroPark în 10 porți: Launch, Hangar Fly-Through (Gate 3), Chicane, Dive Tower (Gate 6->7), Slalom
            Vector3[] waypoints = new Vector3[]
            {
                new Vector3(  0f,  5.0f,  35f), // 1: Launch Straight
                new Vector3( 28f,  8.0f,  78f), // 2: Sweeping Right
                new Vector3( 62f,  7.0f, 118f), // 3: Hangar Fly-Through
                new Vector3( 90f, 14.0f, 155f), // 4: High Turn Out
                new Vector3( 55f,  9.0f, 195f), // 5: Container Chicane
                new Vector3(  5f, 28.0f, 195f), // 6: Dive Tower Entry (High)
                new Vector3( -8f, 11.0f, 185f), // 7: Vertical Dive Gate (orizontală)
                new Vector3(-48f,  6.0f, 145f), // 8: Low Pullout
                new Vector3(-42f,  8.0f,  90f), // 9: Tree-Line Slalom
                new Vector3(-10f,  5.5f,  42f)  // 10: Final Sprint
            };

            Transform[] gateTransforms = new Transform[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                GameObject gate = new GameObject($"Gate_{i + 1}");
                gate.transform.SetParent(courseRoot.transform, false);
                gate.transform.position = waypoints[i];

                if (i == 6)
                {
                    gate.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                }
                else
                {
                    Vector3 nextTarget = (i + 1 < waypoints.Length) ? waypoints[i + 1] : StartPosition;
                    Vector3 dir = nextTarget - waypoints[i];
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        gate.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    }
                }

                gate.AddComponent<MeshFilter>().sharedMesh = torusMesh;
                gate.AddComponent<MeshRenderer>().sharedMaterial = (i == 0) ? activeGateMat : upcomingGateMat;

                // Perdea holografică interioară stil Liftoff (activă doar pe poarta curentă)
                if (holoMat != null)
                {
                    GameObject holo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    holo.name = "HoloCurtain";
                    Object.DestroyImmediate(holo.GetComponent<Collider>());
                    holo.transform.SetParent(gate.transform, false);
                    holo.transform.localScale = Vector3.one * (GateMajorRadius * 2.0f);
                    Renderer holoRend = holo.GetComponent<Renderer>();
                    holoRend.sharedMaterial = holoMat;
                    holoRend.enabled = (i == 0);
                }

                gateTransforms[i] = gate.transform;
            }
            return gateTransforms;
        }

        private static CameraFollow SetupCamera(DroneController controller)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.farClipPlane = 600f;
            mainCam.allowMSAA = true;
            mainCam.allowHDR = true;

            CameraFollow camFollow = mainCam.GetComponent<CameraFollow>();
            if (camFollow == null) camFollow = mainCam.gameObject.AddComponent<CameraFollow>();
            camFollow.target = controller.transform;
            camFollow.visualModel = controller.visualModel;
            camFollow.droneController = controller;
            camFollow.fpvTiltAngle = 12f;
            camFollow.fpvBaseFOV = 100f;

            FpvCameraPostFX postFx = mainCam.GetComponent<FpvCameraPostFX>();
            if (postFx == null) postFx = mainCam.gameObject.AddComponent<FpvCameraPostFX>();
            postFx.postFxShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/FpvCameraPostFX.shader");
            postFx.droneController = controller;
            postFx.cameraFollow = camFollow;

            mainCam.transform.position = controller.transform.TransformPoint(camFollow.fpvOffset);
            mainCam.transform.LookAt(controller.transform.position + controller.transform.forward * 10f);
            return camFollow;
        }

        private static void SetupGameManager(DroneController controller, CameraFollow camFollow, Transform[] gates,
            Material activeMat, Material passedMat, Material upcomingMat)
        {
            GameObject gmObj = new GameObject("GameManager");
            RaceManager raceManager = gmObj.AddComponent<RaceManager>();
            raceManager.drone = controller;
            raceManager.cameraFollow = camFollow;
            camFollow.raceManager = raceManager;
            raceManager.droneAudio = controller.GetComponent<DroneAudio>();
            raceManager.gates = gates;
            raceManager.startPosition = StartPosition;
            raceManager.startRotation = Quaternion.identity;
            raceManager.basePassRadius = GateMajorRadius - GateMinorRadius - 0.08f;
            raceManager.activeMaterial = activeMat;
            raceManager.passedMaterial = passedMat;
            raceManager.upcomingMaterial = upcomingMat;

            GameObject gateLightObj = new GameObject("ActiveGateLight");
            gateLightObj.transform.SetParent(gmObj.transform, false);
            Light gateLight = gateLightObj.AddComponent<Light>();
            gateLight.type = LightType.Point;
            gateLight.color = new Color(0.0f, 0.92f, 1.0f);
            gateLight.range = 24f;
            gateLight.intensity = 4.2f;
            raceManager.activeGateLight = gateLight;

            Transform courseRoot = (gates != null && gates.Length > 0 && gates[0] != null)
                ? gates[0].parent
                : GameObject.Find("RaceCourse")?.transform;
            raceManager.guideLine = BuildGateGuideLine(courseRoot);

            // Configurare UI Toolkit (PanelSettings + UXML/USS + RaceHUD)
            PanelSettings panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "RacePanelSettings";
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings = SaveAsset(panelSettings, "RacePanelSettings.asset");

            UIDocument uiDoc = gmObj.AddComponent<UIDocument>();
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/RaceHUD.uxml");

            RaceHUD hud = gmObj.AddComponent<RaceHUD>();
            hud.raceManager = raceManager;
        }

        private static void SetupEnvironment(Transform[] gates)
        {
            // 1. Skybox HDRI 360° Poly Haven (cu fallback procedural) + Lumină Ambientală Trilight & Ceață
            Texture2D hdrSky = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/autumn_field_puresky_2k.hdr");
            Shader panoShader = Shader.Find("Skybox/Panoramic");
            if (hdrSky != null && panoShader != null)
            {
                Material skyMat = new Material(panoShader) { name = "LiftoffSky" };
                skyMat.SetTexture("_MainTex", hdrSky);
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.15f);
                if (skyMat.HasProperty("_Mapping")) skyMat.SetFloat("_Mapping", 1f);
                if (skyMat.HasProperty("_ImageType")) skyMat.SetFloat("_ImageType", 0f);
                RenderSettings.skybox = SaveAsset(skyMat, "LiftoffSky.mat");
            }
            else
            {
                Shader procShader = Shader.Find("Skybox/Procedural");
                if (procShader != null)
                {
                    Material skyMat = new Material(procShader) { name = "LiftoffSky" };
                    if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 0.85f);
                    if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.25f);
                    RenderSettings.skybox = SaveAsset(skyMat, "LiftoffSky.mat");
                }
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.72f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.54f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.20f);
            DynamicGI.UpdateEnvironment();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0016f;
            RenderSettings.fogColor = new Color(0.64f, 0.74f, 0.84f);

            // 2. Lumină direcțională Golden-Hour cu umbre fine
            Light dirLight = Object.FindFirstObjectByType<Light>();
            if (dirLight == null)
            {
                GameObject lightObj = new GameObject("Directional Light");
                dirLight = lightObj.AddComponent<Light>();
            }
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.55f;
            dirLight.color = new Color(1.0f, 0.94f, 0.86f);
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowBias = 0.03f;
            dirLight.shadowNormalBias = 0.25f;
            dirLight.transform.rotation = Quaternion.Euler(28f, -35f, 0f);

            // 3. Teren aerodrom 260m x 260m cu material PBR Poly Haven (aerial_grass_rock)
            Material groundMat = CreatePbrMaterial(
                "GroundMat",
                "Assets/Textures/aerial_grass_rock_diff_1k.jpg",
                "Assets/Textures/aerial_grass_rock_nor_gl_1k.jpg",
                Color.white,
                new Vector2(24f, 24f),
                0.0f,
                0.15f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "GroundReference";
            ground.transform.position = new Vector3(20f, 0f, 110f);
            ground.transform.localScale = new Vector3(26f, 1f, 26f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // 4. Structuri PBR și prop-uri 3D
            GameObject envRoot = new GameObject("MapEnvironment");
            BuildMapProps(envRoot.transform, gates);
        }

        private static Material CreateHoloGateMaterial()
        {
            Shader holoShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/LiftoffGateHolo.shader");
            if (holoShader == null) holoShader = Shader.Find("DroneRacing/LiftoffGateHolo");
            if (holoShader == null) return null;

            Material mat = new Material(holoShader) { name = "GateHoloMat" };
            mat.SetColor("_Color", new Color(0.0f, 0.92f, 1.0f, 1.0f));
            mat.SetFloat("_LineDensity", 95f);
            mat.SetFloat("_ScrollSpeed", 3.5f);
            mat.SetFloat("_Alpha", 0.18f);
            return SaveAsset(mat, "GateHoloMat.mat");
        }

        private static LineRenderer BuildGateGuideLine(Transform courseRoot)
        {
            DestroyIfExists("GateGuideLine");

            GameObject lineObj = new GameObject("GateGuideLine");
            if (courseRoot != null)
                lineObj.transform.SetParent(courseRoot, false);

            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.loop = false;
            lr.numCornerVertices = 4;
            lr.numCapVertices = 4;
            lr.startWidth = 0.34f;
            lr.endWidth = 0.24f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;

            Shader lineShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/LiftoffRacingLine.shader")
                ?? Shader.Find("DroneRacing/LiftoffRacingLine")
                ?? Shader.Find("Sprites/Default");

            Material lineMat = new Material(lineShader) { name = "GateGuideLineMat" };
            if (lineMat.HasProperty("_Color")) lineMat.SetColor("_Color", new Color(0.16f, 1.0f, 0.42f, 0.92f));
            if (lineMat.HasProperty("_ScrollSpeed")) lineMat.SetFloat("_ScrollSpeed", 2.6f);
            if (lineMat.HasProperty("_GlowStrength")) lineMat.SetFloat("_GlowStrength", 1.4f);
            lr.sharedMaterial = SaveAsset(lineMat, "GateGuideLineMat.mat");

            return lr;
        }

        private static void BuildMapProps(Transform envRoot, Transform[] gates)
        {
            Material asphaltMat = CreatePbrMaterial("AsphaltMat", "Assets/Textures/asphalt_02_diff_1k.jpg", "Assets/Textures/asphalt_02_nor_gl_1k.jpg", Color.white, new Vector2(2f, 10f), 0.0f, 0.25f);
            Material concreteMat = CreatePbrMaterial("ConcreteMat", "Assets/Textures/concrete_layers_02_diff_1k.jpg", "Assets/Textures/concrete_layers_02_nor_gl_1k.jpg", Color.white, new Vector2(4f, 4f), 0.0f, 0.22f);
            Material hangarMat = CreatePbrMaterial("HangarMetalMat", "Assets/Textures/corrugated_iron_diff_1k.jpg", "Assets/Textures/corrugated_iron_nor_gl_1k.jpg", new Color(0.88f, 0.90f, 0.94f), new Vector2(4f, 2f), 0.65f, 0.45f);
            Material steelMat = CreatePbrMaterial("DiveSteelMat", "Assets/Textures/metal_grate_rusty_diff_1k.jpg", "Assets/Textures/metal_grate_rusty_nor_gl_1k.jpg", Color.white, new Vector2(1f, 8f), 0.70f, 0.40f);
            Material containerRedMat = CreatePbrMaterial("ContainerRedMat", "Assets/Textures/container_side_diff_1k.jpg", "Assets/Textures/container_side_nor_gl_1k.jpg", new Color(0.90f, 0.28f, 0.24f), new Vector2(2f, 1f), 0.45f, 0.38f);
            Material containerBlueMat = CreatePbrMaterial("ContainerBlueMat", "Assets/Textures/container_side_diff_1k.jpg", "Assets/Textures/container_side_nor_gl_1k.jpg", new Color(0.24f, 0.52f, 0.92f), new Vector2(2f, 1f), 0.45f, 0.38f);
            Material containerYellowMat = CreatePbrMaterial("ContainerYellowMat", "Assets/Textures/container_side_diff_1k.jpg", "Assets/Textures/container_side_nor_gl_1k.jpg", new Color(0.95f, 0.78f, 0.22f), new Vector2(2f, 1f), 0.45f, 0.38f);

            Material startPadMat = CreatePbrMaterial("StartPadMat", "Assets/Textures/startpad_diff.png", "Assets/Textures/concrete_layers_02_nor_gl_1k.jpg", Color.white, Vector2.one, 0.0f, 0.24f);
            Material finishLineMat = CreatePbrMaterial("FinishLineMat", "Assets/Textures/finishline_diff.png", "Assets/Textures/asphalt_02_nor_gl_1k.jpg", Color.white, Vector2.one, 0.0f, 0.28f);
            Material hazardBeamMat = CreatePbrMaterial("HazardBeamMat", "Assets/Textures/hazard_beam_diff.png", "Assets/Textures/metal_plate_nor_gl_1k.jpg", Color.white, new Vector2(4f, 1f), 0.40f, 0.42f);
            Material gateFootMat = CreatePbrMaterial("GateFootMat", "Assets/Textures/metal_plate_diff_1k.jpg", "Assets/Textures/metal_plate_nor_gl_1k.jpg", Color.white, new Vector2(2f, 2f), 0.65f, 0.42f);
            Material flagRedMat = CreatePbrMaterial("FlagRedMat", "Assets/Textures/flag_red_diff.png", "Assets/Textures/fabric_pattern_05_nor_gl_1k.jpg", Color.white, Vector2.one, 0.0f, 0.18f);
            Material flagBlueMat = CreatePbrMaterial("FlagBlueMat", "Assets/Textures/flag_blue_diff.png", "Assets/Textures/fabric_pattern_05_nor_gl_1k.jpg", Color.white, Vector2.one, 0.0f, 0.18f);
            Material coneMat = CreatePbrMaterial("ConeMat", "Assets/Textures/cone_diff.png", "Assets/Textures/concrete_layers_02_nor_gl_1k.jpg", Color.white, Vector2.one, 0.05f, 0.36f);
            Material barrelMat = CreatePbrMaterial("BarrelMat", "Assets/Textures/barrel_diff.png", "Assets/Textures/painted_metal_shutter_nor_gl_1k.jpg", Color.white, Vector2.one, 0.55f, 0.38f);
            Material pineMat = CreatePbrMaterial("PineLeafMat", "Assets/Textures/pine_foliage_diff.png", "Assets/Textures/leaves_forest_ground_nor_gl_1k.jpg", Color.white, new Vector2(3f, 3f), 0.0f, 0.08f);

            // A. Pistă Start/Finish asfalt PBR + StartPad & FinishLine texturate
            CreateBox("RunwayStrip", envRoot, new Vector3(-2f, 0.03f, 22f), Quaternion.identity, new Vector3(14f, 0.05f, 65f), asphaltMat);
            CreateBox("StartPad", envRoot, new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(4.5f, 0.04f, 4.5f), startPadMat);
            CreateBox("FinishLine", envRoot, new Vector3(-10f, 0.06f, 42f), Quaternion.identity, new Vector3(11f, 0.04f, 1.5f), finishLineMat);

            // B. Hangar Industrial PBR + Platformă Beton (Gate 3 la 62, 7, 118 — zbor direct prin el)
            if (gates.Length >= 3)
            {
                GameObject hangar = new GameObject("IndustrialHangar");
                hangar.transform.SetParent(envRoot, false);
                hangar.transform.position = new Vector3(gates[2].position.x, 0f, gates[2].position.z);
                hangar.transform.rotation = gates[2].rotation;

                CreateBox("HangarConcretePad", hangar.transform, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(22f, 0.08f, 32f), concreteMat);
                CreateBox("WallLeft", hangar.transform, new Vector3(-9.5f, 7f, 0f), Quaternion.identity, new Vector3(1.2f, 14f, 28f), hangarMat);
                CreateBox("WallRight", hangar.transform, new Vector3(9.5f, 7f, 0f), Quaternion.identity, new Vector3(1.2f, 14f, 28f), hangarMat);
                CreateBox("Roof", hangar.transform, new Vector3(0f, 14.2f, 0f), Quaternion.identity, new Vector3(20.5f, 0.9f, 28f), hangarMat);
                CreateBox("BannerBeam", hangar.transform, new Vector3(0f, 12.6f, -13.6f), Quaternion.identity, new Vector3(19f, 1.4f, 0.8f), hazardBeamMat);
            }

            // C. Dive Tower metal PBR + Bază Beton (flanchează coridorul de urcare/picaj la Gate 6 & Gate 7)
            Vector3 towerCenter = new Vector3(-1.5f, 0f, 190f);
            float tHalf = 9.5f;
            float tHeight = 32f;
            CreateBox("DiveConcretePad", envRoot, towerCenter + new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(22f, 0.08f, 22f), concreteMat);
            CreateBox("DivePillar_NW", envRoot, towerCenter + new Vector3(-tHalf, tHeight * 0.5f, tHalf), Quaternion.identity, new Vector3(1.2f, tHeight, 1.2f), steelMat);
            CreateBox("DivePillar_NE", envRoot, towerCenter + new Vector3(tHalf, tHeight * 0.5f, tHalf), Quaternion.identity, new Vector3(1.2f, tHeight, 1.2f), steelMat);
            CreateBox("DivePillar_SW", envRoot, towerCenter + new Vector3(-tHalf, tHeight * 0.5f, -tHalf), Quaternion.identity, new Vector3(1.2f, tHeight, 1.2f), steelMat);
            CreateBox("DivePillar_SE", envRoot, towerCenter + new Vector3(tHalf, tHeight * 0.5f, -tHalf), Quaternion.identity, new Vector3(1.2f, tHeight, 1.2f), steelMat);
            CreateBox("DiveTopBeam_N", envRoot, towerCenter + new Vector3(0f, tHeight, tHalf), Quaternion.identity, new Vector3(tHalf * 2f + 1.2f, 1.1f, 1.2f), hazardBeamMat);
            CreateBox("DiveTopBeam_S", envRoot, towerCenter + new Vector3(0f, tHeight, -tHalf), Quaternion.identity, new Vector3(tHalf * 2f + 1.2f, 1.1f, 1.2f), hazardBeamMat);

            // D. Containere maritime PBR & platformă beton lângă șicana Gate 5 și zona de pit
            CreateBox("PitConcretePad", envRoot, new Vector3(-16f, 0.04f, 14f), Quaternion.identity, new Vector3(12f, 0.08f, 14f), concreteMat);
            CreateBox("Container_Red", envRoot, new Vector3(44f, 1.6f, 184f), Quaternion.Euler(0f, 25f, 0f), new Vector3(3f, 3.2f, 8.5f), containerRedMat);
            CreateBox("Container_Blue", envRoot, new Vector3(68f, 1.6f, 204f), Quaternion.Euler(0f, -18f, 0f), new Vector3(3f, 3.2f, 8.5f), containerBlueMat);
            CreateBox("Container_Yellow", envRoot, new Vector3(68f, 4.8f, 204f), Quaternion.Euler(0f, -15f, 0f), new Vector3(3f, 3.2f, 8.5f), containerYellowMat);
            CreateBox("Container_Pit", envRoot, new Vector3(-16f, 1.6f, 14f), Quaternion.Euler(0f, 90f, 0f), new Vector3(3f, 3.2f, 9f), containerBlueMat);

            // E. Picioare de ancorare oțel + Steaguri de cursă lângă porți
            for (int i = 0; i < gates.Length; i++)
            {
                if (i == 6) continue;
                Vector3 rightOffset = gates[i].right * (GateMajorRadius + 1.4f);
                Vector3 flagPos = gates[i].position + rightOffset;
                flagPos.y = 3.0f;
                CreateBox($"Flag_{i + 1}", envRoot, flagPos, gates[i].rotation, new Vector3(0.25f, 6.0f, 1.2f), (i % 2 == 0) ? flagRedMat : flagBlueMat);

                float poleH = Mathf.Max(0.45f, gates[i].position.y - GateMajorRadius * 0.4f);
                Vector3 footL = new Vector3(gates[i].position.x - gates[i].right.x * GateMajorRadius * 0.85f, poleH * 0.5f, gates[i].position.z - gates[i].right.z * GateMajorRadius * 0.85f);
                Vector3 footR = new Vector3(gates[i].position.x + gates[i].right.x * GateMajorRadius * 0.85f, poleH * 0.5f, gates[i].position.z + gates[i].right.z * GateMajorRadius * 0.85f);
                CreateBox($"GateStandL_{i + 1}", envRoot, footL, gates[i].rotation, new Vector3(0.32f, poleH, 0.32f), gateFootMat);
                CreateBox($"GateStandR_{i + 1}", envRoot, footR, gates[i].rotation, new Vector3(0.32f, poleH, 0.32f), gateFootMat);
            }

            // F. Prop-uri CC0 descărcate (copaci, conuri, butoaie) cu materiale texturate complet
            GameObject pineFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/SM_Pine_Tree.fbx");
            GameObject roundTreeFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/SM_Tree_Rounded.fbx");
            GameObject coneFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/SM_TrafficCone.fbx");
            GameObject barrelFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/SM_OilBarrel.fbx");

            Vector3[] treePositions = new Vector3[]
            {
                new Vector3(-62f, 0f, 150f), new Vector3(-34f, 0f, 128f), new Vector3(-60f, 0f, 112f),
                new Vector3(-56f, 0f,  84f), new Vector3(-28f, 0f,  72f), new Vector3(-52f, 0f,  52f),
                new Vector3( 22f, 0f,  25f), new Vector3( 45f, 0f,  60f), new Vector3( 98f, 0f, 110f),
                new Vector3(110f, 0f, 175f), new Vector3( 26f, 0f, 225f), new Vector3(-35f, 0f, 218f)
            };
            for (int i = 0; i < treePositions.Length; i++)
            {
                GameObject prefab = (i % 2 == 0) ? pineFbx : roundTreeFbx;
                float scale = (i % 3 == 0) ? 2.4f : 1.9f;
                SpawnPropOrFallback(prefab, $"Tree_{i}", envRoot, treePositions[i], scale, pineMat, PrimitiveType.Capsule, new Vector3(2.5f, 5f, 2.5f));
            }

            for (int i = 0; i < 6; i++)
            {
                float z = 4f + i * 9f;
                SpawnPropOrFallback(coneFbx, $"Cone_L_{i}", envRoot, new Vector3(-8.5f, 0f, z), 1.4f, coneMat, PrimitiveType.Cylinder, new Vector3(0.5f, 0.8f, 0.5f));
                SpawnPropOrFallback(coneFbx, $"Cone_R_{i}", envRoot, new Vector3(5.5f, 0f, z), 1.4f, coneMat, PrimitiveType.Cylinder, new Vector3(0.5f, 0.8f, 0.5f));
            }

            Vector3[] barrelPositions = new Vector3[]
            {
                new Vector3(-11f, 0f, 10f), new Vector3(-12.2f, 0f, 11.2f),
                new Vector3(50f, 0f, 104f), new Vector3(74f, 0f, 130f)
            };
            for (int i = 0; i < barrelPositions.Length; i++)
            {
                SpawnPropOrFallback(barrelFbx, $"Barrel_{i}", envRoot, barrelPositions[i], 1.5f, barrelMat, PrimitiveType.Cylinder, new Vector3(0.8f, 1.1f, 0.8f));
            }
        }

        private static void SpawnPropOrFallback(GameObject prefab, string name, Transform parent, Vector3 pos, float uniformScale,
            Material mat, PrimitiveType fallbackType, Vector3 fallbackScale)
        {
            if (prefab != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = name;
                inst.transform.SetParent(parent, false);
                inst.transform.position = pos;
                inst.transform.localScale = Vector3.one * uniformScale;
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = mat;
                }
            }
            else
            {
                GameObject prim = GameObject.CreatePrimitive(fallbackType);
                prim.name = name;
                prim.transform.SetParent(parent, false);
                prim.transform.position = pos + Vector3.up * (fallbackScale.y * 0.5f);
                prim.transform.localScale = fallbackScale;
                prim.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        private static void CreateBox(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = localRot;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void BuildFromExternalFbx(GameObject fbxPrefab, Transform visualModel, PropellerAnimator propAnim)
        {
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            modelInstance.name = "DroneFBX";
            modelInstance.transform.SetParent(visualModel, false);
            modelInstance.transform.localScale = Vector3.one * 1.8f;

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/Drone/Hodaka-ver1.png");
            Material fbxMat = CreateMaterial("DroneFbxMat", Color.white, false);
            if (tex != null) fbxMat.mainTexture = tex;
            EditorUtility.SetDirty(fbxMat);

            foreach (Renderer r in modelInstance.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = fbxMat;
            }

            List<Transform> foundProps = new List<Transform>();
            foreach (Transform t in modelInstance.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("prop") || n.Contains("rotor") || n.Contains("wing"))
                    foundProps.Add(t);
            }

            if (foundProps.Count >= 4)
            {
                for (int i = 0; i < 4; i++) propAnim.propellers[i] = foundProps[i];
            }
            else
            {
                AddPropellerPivots(visualModel, propAnim);
            }
        }

        private static void BuildProceduralDrone(Transform visualModel, PropellerAnimator propAnim)
        {
            Material bodyMat = CreateMaterial("DroneBodyMat", new Color(0.15f, 0.17f, 0.22f), false);
            Material accentMat = CreateMaterial("DroneAccentMat", new Color(0.0f, 0.85f, 1.0f), true);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(visualModel, false);
            body.transform.localScale = new Vector3(0.55f, 0.2f, 0.9f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "FrontVisor";
            visor.transform.SetParent(visualModel, false);
            visor.transform.localPosition = new Vector3(0f, 0.04f, 0.42f);
            visor.transform.localScale = new Vector3(0.4f, 0.1f, 0.14f);
            visor.GetComponent<Renderer>().sharedMaterial = accentMat;

            Vector3[] motorOffsets = GetMotorOffsets();
            float[] armAngles = new float[] { -45f, 45f, 45f, -45f };

            for (int i = 0; i < 4; i++)
            {
                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.name = $"Arm_{i}";
                arm.transform.SetParent(visualModel, false);
                arm.transform.localPosition = motorOffsets[i] * 0.5f;
                arm.transform.localRotation = Quaternion.Euler(0f, armAngles[i], 0f);
                arm.transform.localScale = new Vector3(0.1f, 0.07f, 0.95f);
                arm.GetComponent<Renderer>().sharedMaterial = bodyMat;

                GameObject motor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                motor.name = $"Motor_{i}";
                motor.transform.SetParent(visualModel, false);
                motor.transform.localPosition = motorOffsets[i];
                motor.transform.localScale = new Vector3(0.18f, 0.09f, 0.18f);
                motor.GetComponent<Renderer>().sharedMaterial = accentMat;
            }

            AddPropellerPivots(visualModel, propAnim);
        }

        private static Vector3[] GetMotorOffsets()
        {
            return new Vector3[]
            {
                new Vector3(-0.65f, 0.05f,  0.65f),
                new Vector3( 0.65f, 0.05f,  0.65f),
                new Vector3(-0.65f, 0.05f, -0.65f),
                new Vector3( 0.65f, 0.05f, -0.65f)
            };
        }

        private static void AddPropellerPivots(Transform visualModel, PropellerAnimator propAnim)
        {
            Material propMat = CreateMaterial("DronePropMat", new Color(0.95f, 0.35f, 0.1f), true);
            Vector3[] motorOffsets = GetMotorOffsets();
            for (int i = 0; i < 4; i++)
            {
                GameObject propPivot = new GameObject($"PropellerPivot_{i}");
                propPivot.transform.SetParent(visualModel, false);
                propPivot.transform.localPosition = motorOffsets[i] + new Vector3(0f, 0.11f, 0f);

                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Blade";
                blade.transform.SetParent(propPivot.transform, false);
                blade.transform.localScale = new Vector3(0.75f, 0.02f, 0.08f);
                blade.GetComponent<Renderer>().sharedMaterial = propMat;

                propAnim.propellers[i] = propPivot.transform;
            }
        }

        /// <summary>
        /// Generează parametric un mesh Torus 3D identic matematic cu RingGeometry.h din OpenGL.
        /// </summary>
        private static Mesh CreateTorusMesh(float majorRadius, float minorRadius, int mainSegments, int tubeSegments)
        {
            Mesh mesh = new Mesh { name = "RacingGateTorus" };
            int vertCount = (mainSegments + 1) * (tubeSegments + 1);
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] triangles = new int[mainSegments * tubeSegments * 6];

            int vIdx = 0;
            for (int i = 0; i <= mainSegments; i++)
            {
                float uNorm = (float)i / mainSegments;
                float u = uNorm * Mathf.PI * 2f;
                float cosU = Mathf.Cos(u), sinU = Mathf.Sin(u);

                for (int j = 0; j <= tubeSegments; j++)
                {
                    float vNorm = (float)j / tubeSegments;
                    float v = vNorm * Mathf.PI * 2f;
                    float cosV = Mathf.Cos(v), sinV = Mathf.Sin(v);

                    vertices[vIdx] = new Vector3((majorRadius + minorRadius * cosV) * cosU, (majorRadius + minorRadius * cosV) * sinU, minorRadius * sinV);
                    normals[vIdx] = new Vector3(cosV * cosU, cosV * sinU, sinV);
                    uvs[vIdx] = new Vector2(uNorm, vNorm);
                    vIdx++;
                }
            }

            int tIdx = 0;
            for (int i = 0; i < mainSegments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int first = i * (tubeSegments + 1) + j;
                    int second = first + tubeSegments + 1;

                    triangles[tIdx++] = first;
                    triangles[tIdx++] = second;
                    triangles[tIdx++] = first + 1;

                    triangles[tIdx++] = second;
                    triangles[tIdx++] = second + 1;
                    triangles[tIdx++] = first + 1;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyIfExists(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        private static void EnsureGeneratedFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }
        }

        private static T SaveAsset<T>(T asset, string fileName) where T : Object
        {
            EnsureGeneratedFolder();
            string path = $"Assets/Generated/{fileName}";
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Shader FindLitShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            return shader != null ? shader : Shader.Find("Standard");
        }

        private static Material CreateMaterial(string name, Color color, bool emissive, float smoothness = 0.35f)
        {
            Material mat = new Material(FindLitShader()) { name = name, color = color };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.65f);
            }
            return SaveAsset(mat, $"{name}.mat");
        }

        private static Texture2D LoadConfiguredTexture(string relPath, bool isNormalMap)
        {
            if (string.IsNullOrEmpty(relPath)) return null;

            TextureImporter ti = AssetImporter.GetAtPath(relPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (isNormalMap && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                if (ti.anisoLevel != 16 || ti.filterMode != FilterMode.Trilinear || !ti.mipmapEnabled)
                {
                    ti.anisoLevel = 16;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.mipmapEnabled = true;
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(relPath);
        }

        private static Material CreatePbrMaterial(string name, string diffRelPath, string normRelPath, Color tint,
            Vector2 tiling, float metallic, float smoothness, string emissionMaskRelPath = null, Color? emissionColor = null)
        {
            Material mat = new Material(FindLitShader()) { name = name, color = tint };

            Texture2D diffTex = LoadConfiguredTexture(diffRelPath, false);
            if (diffTex != null)
            {
                mat.mainTexture = diffTex;
                mat.mainTextureScale = tiling;
            }

            Texture2D normTex = LoadConfiguredTexture(normRelPath, true);
            if (normTex != null)
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (!string.IsNullOrEmpty(emissionMaskRelPath) && emissionColor.HasValue)
            {
                Texture2D emisTex = LoadConfiguredTexture(emissionMaskRelPath, false);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor.Value);
                if (emisTex != null)
                {
                    mat.SetTexture("_EmissionMap", emisTex);
                    mat.SetTextureScale("_EmissionMap", tiling);
                }
            }

            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return SaveAsset(mat, $"{name}.mat");
        }
    }
}
#endif
