using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Managerul cursei Liftoff: flux Menu -> Countdown (3-2-1-GO!) -> Racing (3 Laps / Free Flight) -> Paused -> Finish,
    /// cu dificultate adaptivă (DDA), lumină dinamică pe poarta activă și gestionare cursor.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public enum GameState
        {
            Menu,
            Countdown,
            Racing,
            Paused,
            Finished
        }

        public enum RaceMode
        {
            Race3Laps,
            FreeFlight
        }

        [Header("Referințe")]
        public DroneController drone;
        public CameraFollow cameraFollow;
        public DroneAudio droneAudio;
        public Transform[] gates;
        public Light activeGateLight;
        public LineRenderer guideLine;

        [Header("Spawn & Reguli Cursă")]
        public Vector3 startPosition = new Vector3(0f, 4f, 0f);
        public Quaternion startRotation = Quaternion.identity;
        public float basePassRadius = 4.1f;
        public int totalLaps = 3;

        [Header("Materiale Porți")]
        public Material activeMaterial;
        public Material passedMaterial;
        public Material upcomingMaterial;

        [Header("Parametri Adaptare Dificultate (DDA)")]
        public float minGateScale = 0.78f;
        public float maxGateScale = 1.40f;
        public float targetSplitTime = 4.5f;
        public float assistTimeout = 9.0f;

        private GameState state = GameState.Menu;
        private GameState stateBeforePause = GameState.Racing;
        private int currentGateIndex;
        private float raceTime;
        private float lapStartTime;
        private float lastGateTime;
        private float bestTime = float.MaxValue;
        private float bestLapTime = float.MaxValue;
        private float adaptiveScale = 1.0f;
        private bool assistAppliedForCurrentGate;
        private string adaptationStatus = "Normal (1.00x)";
        private int lastCountdownInt;
        private readonly Vector3[] guideLinePoints = new Vector3[37];

        public GameState State => state;
        public RaceMode ActiveMode { get; private set; } = RaceMode.Race3Laps;
        public int CurrentLap { get; private set; } = 1;
        public int CurrentGateIndex => currentGateIndex;
        public int TotalGates => gates != null ? gates.Length : 0;
        public float RaceTime => raceTime;
        public float BestTime => bestTime;
        public float BestLapTime => bestLapTime;
        public float CountdownRemaining { get; private set; }
        public float AdaptiveScale => adaptiveScale;
        public float LastSplitTime { get; private set; }
        public string LastGateFeedback { get; private set; } = "";
        public float FeedbackTimer { get; private set; }
        public string AdaptationStatus => adaptationStatus;
        public DroneController Drone => drone;
        public CameraFollow CameraFollow => cameraFollow;
        public DroneAudio DroneAudio => droneAudio;

        public Vector3? ActiveGatePosition =>
            (gates != null && currentGateIndex < gates.Length && gates[currentGateIndex] != null)
                ? gates[currentGateIndex].position
                : (Vector3?)null;

        public float DistanceToActiveGate =>
            (drone != null && ActiveGatePosition.HasValue)
                ? Vector3.Distance(drone.transform.position, ActiveGatePosition.Value)
                : 0f;

        void Start()
        {
            if (drone != null && droneAudio == null)
                droneAudio = drone.GetComponent<DroneAudio>();
            if (cameraFollow == null && Camera.main != null)
                cameraFollow = Camera.main.GetComponent<CameraFollow>();

            EnsureActiveGateLight();
            EnsureGuideLine();
            ResetRace(GameState.Menu);
            UpdateGateGuideLine();
        }

        void Update()
        {
            if (FeedbackTimer > 0f)
                FeedbackTimer = Mathf.Max(0f, FeedbackTimer - Time.deltaTime);

            if (Input.GetKeyDown(KeyCode.P) && (state == GameState.Racing || state == GameState.Countdown || state == GameState.Paused))
            {
                TogglePause();
            }

            if (state != GameState.Menu && Input.GetKeyDown(KeyCode.R))
            {
                if (ActiveMode == RaceMode.FreeFlight)
                    StartFreeFlight();
                else
                    StartRace();
            }

            if (state == GameState.Countdown)
            {
                UpdateCountdown();
            }
            else if (state == GameState.Racing)
            {
                UpdateRace();
            }

            UpdateCursorState();
        }

        public void StartRace()
        {
            ActiveMode = RaceMode.Race3Laps;
            CurrentLap = 1;
            ResetRace(GameState.Countdown);
            CountdownRemaining = 3.0f;
            lastCountdownInt = 4;
            if (droneAudio != null) droneAudio.PlayArmChime();
        }

        public void StartFreeFlight()
        {
            ActiveMode = RaceMode.FreeFlight;
            CurrentLap = 1;
            ResetRace(GameState.Racing);
            if (droneAudio != null) droneAudio.PlayArmChime();
        }

        public void ReturnToMenu()
        {
            ResetRace(GameState.Menu);
        }

        public void TogglePause()
        {
            if (state == GameState.Paused)
            {
                state = stateBeforePause;
                if (drone != null) drone.inputEnabled = (state == GameState.Racing);
            }
            else if (state == GameState.Racing || state == GameState.Countdown)
            {
                stateBeforePause = state;
                state = GameState.Paused;
                if (drone != null) drone.inputEnabled = false;
            }
        }

        private void ResetRace(GameState targetState)
        {
            state = targetState;
            adaptiveScale = 1.0f;
            CurrentLap = 1;
            currentGateIndex = 0;
            raceTime = 0f;
            lapStartTime = 0f;
            lastGateTime = 0f;
            LastSplitTime = 0f;
            LastGateFeedback = "";
            FeedbackTimer = 0f;
            assistAppliedForCurrentGate = false;
            adaptationStatus = "Normal (1.00x)";

            if (drone != null)
            {
                drone.ResetDrone(startPosition, startRotation);
                drone.inputEnabled = (targetState == GameState.Racing);
            }

            ResetGateScales();
            RefreshGateVisuals();
        }

        private void UpdateCountdown()
        {
            CountdownRemaining -= Time.deltaTime;
            int ceilSec = Mathf.CeilToInt(CountdownRemaining);
            if (ceilSec >= 1 && ceilSec < lastCountdownInt)
            {
                lastCountdownInt = ceilSec;
                if (droneAudio != null) droneAudio.PlayCountdownBeep(false);
            }

            if (CountdownRemaining <= 0f)
            {
                CountdownRemaining = 0f;
                state = GameState.Racing;
                if (drone != null) drone.inputEnabled = true;
                if (droneAudio != null) droneAudio.PlayCountdownBeep(true);
                LastGateFeedback = "GO!";
                FeedbackTimer = 0.9f;
            }
        }

        private void UpdateRace()
        {
            raceTime += Time.deltaTime;

            if (drone == null || gates == null || currentGateIndex >= gates.Length)
                return;

            Transform activeGate = gates[currentGateIndex];
            if (activeGate == null) return;

            float pulse = 1.0f + 0.03f * Mathf.Sin(Time.time * 4.5f);
            activeGate.localScale = Vector3.one * (adaptiveScale * pulse);

            float elapsedOnGate = raceTime - lastGateTime;
            if (ActiveMode == RaceMode.Race3Laps && !assistAppliedForCurrentGate && elapsedOnGate > assistTimeout)
            {
                assistAppliedForCurrentGate = true;
                adaptiveScale = Mathf.Min(maxGateScale, adaptiveScale + 0.12f);
                ApplyScaleToRemainingGates(currentGateIndex);
                adaptationStatus = $"Asistat ({adaptiveScale:F2}x)";
                LastGateFeedback = "ASSIST +12%";
                FeedbackTimer = 1.8f;
            }

            // Toleranță Z de 2.2m previne ratările la viteze FPV (> 170 km/h)
            Vector3 localPos = activeGate.InverseTransformPoint(drone.transform.position);
            if (new Vector2(localPos.x, localPos.y).magnitude <= basePassRadius && Mathf.Abs(localPos.z) <= 2.2f)
            {
                OnGatePassed(elapsedOnGate);
            }
        }

        private void OnGatePassed(float splitTime)
        {
            if (gates[currentGateIndex] != null)
                gates[currentGateIndex].localScale = Vector3.one * adaptiveScale;

            LastSplitTime = splitTime;
            if (ActiveMode == RaceMode.Race3Laps)
            {
                if (splitTime < targetSplitTime)
                {
                    adaptiveScale = Mathf.Max(minGateScale, adaptiveScale - 0.06f);
                    adaptationStatus = $"Ridicată ({adaptiveScale:F2}x)";
                    LastGateFeedback = $"FAST {splitTime:F2}s";
                }
                else if (splitTime > targetSplitTime * 1.4f && !assistAppliedForCurrentGate)
                {
                    adaptiveScale = Mathf.Min(maxGateScale, adaptiveScale + 0.10f);
                    adaptationStatus = $"Asistată ({adaptiveScale:F2}x)";
                    LastGateFeedback = $"ASSIST {splitTime:F2}s";
                }
                else if (!assistAppliedForCurrentGate)
                {
                    adaptationStatus = $"Echilibrată ({adaptiveScale:F2}x)";
                    LastGateFeedback = $"SPLIT {splitTime:F2}s";
                }
            }
            else
            {
                LastGateFeedback = $"GATE {currentGateIndex + 1} · {splitTime:F2}s";
            }
            FeedbackTimer = 1.4f;

            lastGateTime = raceTime;
            assistAppliedForCurrentGate = false;
            currentGateIndex++;

            if (currentGateIndex >= gates.Length)
            {
                float lapTime = raceTime - lapStartTime;
                lapStartTime = raceTime;
                if (ActiveMode == RaceMode.Race3Laps && lapTime < bestLapTime)
                    bestLapTime = lapTime;

                if (ActiveMode == RaceMode.FreeFlight || CurrentLap < totalLaps)
                {
                    CurrentLap++;
                    currentGateIndex = 0;
                    LastGateFeedback = ActiveMode == RaceMode.FreeFlight
                        ? $"CIRCUIT {CurrentLap - 1}: {lapTime:F2}s"
                        : $"LAP {CurrentLap}/{totalLaps} · {lapTime:F2}s";
                    FeedbackTimer = 2.2f;
                    if (droneAudio != null) droneAudio.PlayLapComplete();
                    ApplyScaleToRemainingGates(0);
                    RefreshGateVisuals();
                    return;
                }

                state = GameState.Finished;
                if (raceTime < bestTime) bestTime = raceTime;
                if (drone != null) drone.inputEnabled = false;
                if (droneAudio != null) droneAudio.PlayRaceFinish();
                RefreshGateVisuals();
                return;
            }

            if (droneAudio != null) droneAudio.PlayGatePass();
            ApplyScaleToRemainingGates(currentGateIndex);
            RefreshGateVisuals();
        }

        private void EnsureActiveGateLight()
        {
            if (activeGateLight != null) return;
            GameObject lightObj = new GameObject("ActiveGateLight");
            lightObj.transform.SetParent(transform, false);
            activeGateLight = lightObj.AddComponent<Light>();
            activeGateLight.type = LightType.Point;
            activeGateLight.color = new Color(0.0f, 0.92f, 1.0f);
            activeGateLight.range = 24f;
            activeGateLight.intensity = 4.2f;
        }

        private void UpdateCursorState()
        {
            bool lockMouse = (state == GameState.Racing || state == GameState.Countdown)
                && drone != null
                && drone.Mode != DroneController.FlightMode.Angle;

            CursorLockMode desiredLock = lockMouse ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != desiredLock)
            {
                Cursor.lockState = desiredLock;
                Cursor.visible = !lockMouse;
            }
        }

        private void ResetGateScales()
        {
            if (gates == null) return;
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] != null) gates[i].localScale = Vector3.one;
            }
        }

        private void ApplyScaleToRemainingGates(int startIndex)
        {
            for (int j = startIndex; j < gates.Length; j++)
            {
                if (gates[j] != null) gates[j].localScale = Vector3.one * adaptiveScale;
            }
        }

        private void RefreshGateVisuals()
        {
            if (gates == null) return;
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] == null) continue;
                bool isActive = (i == currentGateIndex && state != GameState.Finished);

                Renderer rend = gates[i].GetComponent<Renderer>();
                if (rend != null)
                {
                    if (i < currentGateIndex)
                        rend.sharedMaterial = passedMaterial != null ? passedMaterial : rend.sharedMaterial;
                    else if (isActive)
                        rend.sharedMaterial = activeMaterial != null ? activeMaterial : rend.sharedMaterial;
                    else
                        rend.sharedMaterial = upcomingMaterial != null ? upcomingMaterial : rend.sharedMaterial;
                }

                Transform holo = gates[i].Find("HoloCurtain");
                if (holo != null)
                {
                    Renderer holoRend = holo.GetComponent<Renderer>();
                    if (holoRend != null) holoRend.enabled = isActive;
                }
            }

            if (activeGateLight != null)
            {
                if (ActiveGatePosition.HasValue && state != GameState.Finished)
                {
                    activeGateLight.enabled = true;
                    activeGateLight.transform.position = ActiveGatePosition.Value;
                }
                else
                {
                    activeGateLight.enabled = false;
                }
            }

            UpdateGateGuideLine();
        }

        private void EnsureGuideLine()
        {
            if (guideLine == null)
            {
                GameObject existing = GameObject.Find("GateGuideLine");
                if (existing != null) guideLine = existing.GetComponent<LineRenderer>();
            }

            if (guideLine == null)
            {
                GameObject lineObj = new GameObject("GateGuideLine");
                lineObj.transform.SetParent(transform, false);
                guideLine = lineObj.AddComponent<LineRenderer>();
                guideLine.useWorldSpace = true;
                guideLine.alignment = LineAlignment.View;
                guideLine.textureMode = LineTextureMode.Stretch;
                guideLine.loop = false;
                guideLine.numCornerVertices = 4;
                guideLine.numCapVertices = 4;
                guideLine.startWidth = 0.34f;
                guideLine.endWidth = 0.24f;
                guideLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                guideLine.receiveShadows = false;

                Shader lineShader = Shader.Find("DroneRacing/LiftoffRacingLine");
                if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
                if (lineShader != null)
                {
                    Material mat = new Material(lineShader) { name = "GateGuideLineRuntimeMat" };
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.16f, 1.0f, 0.42f, 0.92f));
                    if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", 2.6f);
                    if (mat.HasProperty("_GlowStrength")) mat.SetFloat("_GlowStrength", 1.4f);
                    guideLine.sharedMaterial = mat;
                }
            }

            // Dezactivează orice LineRenderer vechi de pe hartă dacă scena nu a fost regenerată
            GameObject mapEnv = GameObject.Find("MapEnvironment");
            if (mapEnv != null)
            {
                foreach (LineRenderer legacyLine in mapEnv.GetComponentsInChildren<LineRenderer>(true))
                {
                    if (legacyLine != null && legacyLine != guideLine)
                        legacyLine.enabled = false;
                }
            }

            guideLine.textureMode = LineTextureMode.Stretch;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(Color.white, 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.25f),
                    new GradientAlphaKey(0.92f, 0.72f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            guideLine.colorGradient = grad;
        }

        private void UpdateGateGuideLine()
        {
            if (guideLine == null) return;

            if (state == GameState.Finished || gates == null || gates.Length < 2)
            {
                guideLine.enabled = false;
                return;
            }

            int count = gates.Length;
            int idx = Mathf.Clamp(currentGateIndex, 0, count - 1);
            Transform activeTf = gates[idx];
            Transform nextTf = gates[(idx + 1) % count];
            if (activeTf == null || nextTf == null)
            {
                guideLine.enabled = false;
                return;
            }

            Vector3 startEntry = startPosition + startRotation * Vector3.forward * 2f;
            Vector3 prevPos = (idx == 0 || gates[idx - 1] == null) ? startEntry : gates[idx - 1].position;
            Vector3 activePos = activeTf.position;
            Vector3 nextPos = nextTf.position;

            Transform next2Tf = gates[(idx + 2) % count];
            Transform next3Tf = gates[(idx + 3) % count];
            Vector3 next2Pos = next2Tf != null ? next2Tf.position : (2f * nextPos - activePos);
            Vector3 next3Pos = next3Tf != null ? next3Tf.position : (2f * next2Pos - nextPos);

            Vector3 prePos;
            if (idx == 0)
                prePos = 2f * prevPos - activePos;
            else if (idx == 1 || gates[idx - 2] == null)
                prePos = startEntry;
            else
                prePos = gates[idx - 2].position;

            const int seg1 = 12;
            const int seg2 = 16;
            const int seg3 = 8; // 12 + 16 + 8 = 36 segmente (37 puncte)
            int writeIdx = 0;

            for (int i = 0; i < seg1; i++)
            {
                guideLinePoints[writeIdx++] = EvalCatmullRom(prePos, prevPos, activePos, nextPos, (float)i / seg1);
            }
            for (int i = 0; i < seg2; i++)
            {
                guideLinePoints[writeIdx++] = EvalCatmullRom(prevPos, activePos, nextPos, next2Pos, (float)i / seg2);
            }
            for (int i = 0; i <= seg3; i++)
            {
                float t = ((float)i / seg3) * 0.28f;
                guideLinePoints[writeIdx++] = EvalCatmullRom(activePos, nextPos, next2Pos, next3Pos, t);
            }

            guideLine.enabled = true;
            guideLine.positionCount = guideLinePoints.Length;
            guideLine.SetPositions(guideLinePoints);
        }

        private static Vector3 EvalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }
    }
}
