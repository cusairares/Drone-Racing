#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DroneRacing.EditorTools
{
    /// <summary>
    /// Script de Editor pentru configurarea automată a scenei jocului Drone Racing:
    /// Construiește drona (folosind modelul extern drone.fbx sau fallback procedural),
    /// traseul de 8 inele Torus, camera de urmărire, lumina și GameManager-ul cu RaceManager.
    /// </summary>
    public static class DroneSceneSetup
    {
        private const float GateMajorRadius = 3.6f;
        private const float GateMinorRadius = 0.28f;
        private static readonly Vector3 StartPosition = new Vector3(0f, 4f, 0f);

        [MenuItem("Drone Racing/Setup Complete Game")]
        public static void SetupCompleteGame()
        {
            DestroyIfExists("PlayerDrone");
            DestroyIfExists("RaceCourse");
            DestroyIfExists("GameManager");

            DroneController controller = BuildDrone();
            Transform[] gates = BuildRaceCourse(out Material activeMat, out Material passedMat, out Material upcomingMat);
            SetupGameManager(controller, gates, activeMat, passedMat, upcomingMat);
            SetupCamera(controller);
            SetupEnvironment();

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = controller.gameObject;
            Debug.Log("[Drone Racing] Scena jocului a fost configurată! Apasă PLAY și apoi 'Start Race'.");
        }

        private static DroneController BuildDrone()
        {
            GameObject droneRoot = new GameObject("PlayerDrone");
            droneRoot.transform.position = StartPosition;

            DroneController controller = droneRoot.AddComponent<DroneController>();
            PropellerAnimator propAnim = droneRoot.AddComponent<PropellerAnimator>();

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
            activeGateMat = CreateMaterial("ActiveGateMat", new Color(0.0f, 0.9f, 1.0f), true);
            passedGateMat = CreateMaterial("PassedGateMat", new Color(0.15f, 1.0f, 0.45f), true);
            upcomingGateMat = CreateMaterial("UpcomingGateMat", new Color(1.0f, 0.4f, 0.1f), true);

            Mesh torusMesh = SaveAsset(CreateTorusMesh(GateMajorRadius, GateMinorRadius, 48, 20), "RacingGateTorus.asset");
            GameObject courseRoot = new GameObject("RaceCourse");

            Vector3[] waypoints = new Vector3[]
            {
                new Vector3(  0f,  4.5f,  25f),
                new Vector3( 14f,  6.5f,  52f),
                new Vector3( 30f,  9.0f,  78f),
                new Vector3( 18f, 11.5f, 110f),
                new Vector3( -8f,  9.0f, 132f),
                new Vector3(-28f,  6.5f, 108f),
                new Vector3(-22f,  5.0f,  74f),
                new Vector3( -6f,  4.5f,  44f)
            };

            Transform[] gateTransforms = new Transform[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                GameObject gate = new GameObject($"Gate_{i + 1}");
                gate.transform.SetParent(courseRoot.transform, false);
                gate.transform.position = waypoints[i];

                // Orientare către următorul inel de pe traseu
                Vector3 nextTarget = (i + 1 < waypoints.Length) ? waypoints[i + 1] : StartPosition;
                Vector3 dir = nextTarget - waypoints[i];
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    gate.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }

                gate.AddComponent<MeshFilter>().sharedMesh = torusMesh;
                gate.AddComponent<MeshRenderer>().sharedMaterial = (i == 0) ? activeGateMat : upcomingGateMat;
                gateTransforms[i] = gate.transform;
            }
            return gateTransforms;
        }

        private static void SetupGameManager(DroneController controller, Transform[] gates, Material activeMat, Material passedMat, Material upcomingMat)
        {
            GameObject gmObj = new GameObject("GameManager");
            RaceManager raceManager = gmObj.AddComponent<RaceManager>();
            raceManager.drone = controller;
            raceManager.gates = gates;
            raceManager.startPosition = StartPosition;
            raceManager.startRotation = Quaternion.identity;
            raceManager.basePassRadius = GateMajorRadius - GateMinorRadius - 0.12f;
            raceManager.activeMaterial = activeMat;
            raceManager.passedMaterial = passedMat;
            raceManager.upcomingMaterial = upcomingMat;

            RaceHUD hud = gmObj.AddComponent<RaceHUD>();
            hud.raceManager = raceManager;
        }

        private static void SetupCamera(DroneController controller)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.04f, 0.06f, 0.12f);

            CameraFollow camFollow = mainCam.GetComponent<CameraFollow>();
            if (camFollow == null) camFollow = mainCam.gameObject.AddComponent<CameraFollow>();
            camFollow.target = controller.transform;
            camFollow.droneController = controller;
            mainCam.transform.position = controller.transform.TransformPoint(camFollow.offset);
            mainCam.transform.LookAt(controller.transform.position);
        }

        private static void SetupEnvironment()
        {
            if (Object.FindObjectOfType<Light>() == null)
            {
                GameObject lightObj = new GameObject("Directional Light");
                Light dirLight = lightObj.AddComponent<Light>();
                dirLight.type = LightType.Directional;
                dirLight.intensity = 1.2f;
                lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            if (GameObject.Find("GroundReference") == null)
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "GroundReference";
                ground.transform.position = Vector3.zero;
                ground.transform.localScale = new Vector3(45f, 1f, 45f);
                ground.GetComponent<Renderer>().sharedMaterial = CreateMaterial("GroundMat", new Color(0.1f, 0.12f, 0.17f), false);
            }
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

            // Căutăm 4 rotoare în ierarhia FBX; dacă nu sunt separate, adăugăm 4 rotoare vizuale curate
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

        private static T SaveAsset<T>(T asset, string fileName) where T : Object
        {
            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }
            string path = $"Assets/Generated/{fileName}";
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material CreateMaterial(string name, Color color, bool emissive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader) { name = name, color = color };
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.65f);
            }
            return SaveAsset(mat, $"{name}.mat");
        }
    }
}
#endif
