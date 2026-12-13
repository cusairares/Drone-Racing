using System.Collections.Generic;
using System.Globalization;
#if UNITY_EDITOR
using System.Reflection;
#endif
using UnityEngine;
using UnityEngine.UIElements;

namespace DroneRacing
{
    /// <summary>
    /// Controller UI Toolkit: meniu minimalist pe stânga, meniu Pauză,
    /// OSD transparent stil cameră FPV (busolă, pitch ladder, telemetrie) și true borderless fullscreen.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class RaceHUD : MonoBehaviour
    {
        private const float CompassWindowWidth = 320f;
        private const float CompassPixelsPerDeg = 2.0f;

        public RaceManager raceManager;

        private UIDocument uiDoc;
        private VisualElement root;
        private VisualElement hudLayer;
        private VisualElement menuOverlay;
        private VisualElement pauseOverlay;
        private VisualElement finishOverlay;

        private VisualElement ladderPivot;
        private VisualElement compassTrack;
        private VisualElement gateMarker;
        private Label gateDistLabel;
        private Label countdownLabel;
        private Label timerLabel;
        private Label gateLabel;
        private Label splitToast;
        private Label hintsLabel;

        private Label batteryLabel;
        private Label throttleLabel;
        private Label camBadge;
        private Label modeBadge;

        private Label boostBadge;
        private Label speedValue;
        private Label altLabel;
        private Label ddaLabel;

        private Label menuBestLabel;
        private Label tiltValLabel;
        private Label fovValLabel;
        private Label finishTimeLabel;
        private Label bestLapLabel;
        private Label bestTimeLabel;
        private Label finishDdaLabel;

        private Button startBtn;
        private Button freeFlightBtn;
        private Button modeAngleBtn;
        private Button modeHorizonBtn;
        private Button modeAcroBtn;
        private Button ratesBegBtn;
        private Button ratesFreeBtn;
        private Button ratesRaceBtn;
        private Button tiltDownBtn;
        private Button tiltUpBtn;
        private Button fovDownBtn;
        private Button fovUpBtn;
        private Button lensCycleBtn;
        private Button fullscreenBtn;
        private Button hudFullscreenBtn;

        private Button pauseResumeBtn;
        private Button pauseRestartBtn;
        private Button pauseModeBtn;
        private Button pauseMenuBtn;
        private Button restartBtn;
        private Button finishMenuBtn;

        private bool isFullscreen;
        private FpvCameraPostFX cachedPostFx;
        private readonly List<(Button btn, System.Action handler)> buttonBindings =
            new List<(Button, System.Action)>();

#if UNITY_EDITOR
        private UnityEditor.EditorWindow fullscreenPopup;
#endif

        void OnEnable()
        {
            if (raceManager == null) raceManager = GetComponent<RaceManager>();

            uiDoc = GetComponent<UIDocument>();
            if (uiDoc == null || uiDoc.rootVisualElement == null) return;

            root = uiDoc.rootVisualElement;
            QueryElements();
            BindAllButtons();

            BuildCompassTape();
            ClearFocus();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            isFullscreen = fullscreenPopup != null;
#else
            isFullscreen = Screen.fullScreen;
#endif
            RefreshFullscreenLabels();
        }

        void OnDisable()
        {
            UnbindAllButtons();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            CloseEditorFullscreenPopup();
#endif
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            CloseEditorFullscreenPopup();
#endif
        }

        private void QueryElements()
        {
            hudLayer = root.Q<VisualElement>("hud-layer");
            menuOverlay = root.Q<VisualElement>("menu-overlay");
            pauseOverlay = root.Q<VisualElement>("pause-overlay");
            finishOverlay = root.Q<VisualElement>("finish-overlay");

            ladderPivot = root.Q<VisualElement>("ladder-pivot");
            compassTrack = root.Q<VisualElement>("compass-track");
            gateMarker = root.Q<VisualElement>("gate-marker");
            gateDistLabel = root.Q<Label>("gate-dist-label");
            countdownLabel = root.Q<Label>("countdown-label");
            timerLabel = root.Q<Label>("timer-label");
            gateLabel = root.Q<Label>("gate-label");
            splitToast = root.Q<Label>("split-toast");
            hintsLabel = root.Q<Label>("hints-label");

            batteryLabel = root.Q<Label>("battery-label");
            throttleLabel = root.Q<Label>("throttle-label");
            camBadge = root.Q<Label>("cam-badge");
            modeBadge = root.Q<Label>("mode-badge");

            boostBadge = root.Q<Label>("boost-badge");
            speedValue = root.Q<Label>("speed-value");
            altLabel = root.Q<Label>("alt-label");
            ddaLabel = root.Q<Label>("dda-label");

            menuBestLabel = root.Q<Label>("menu-best-label");
            tiltValLabel = root.Q<Label>("tilt-val-label");
            fovValLabel = root.Q<Label>("fov-val-label");
            finishTimeLabel = root.Q<Label>("finish-time");
            bestLapLabel = root.Q<Label>("best-lap-time");
            bestTimeLabel = root.Q<Label>("best-time");
            finishDdaLabel = root.Q<Label>("finish-dda");

            startBtn = root.Q<Button>("start-btn");
            freeFlightBtn = root.Q<Button>("freeflight-btn");
            modeAngleBtn = root.Q<Button>("mode-angle-btn");
            modeHorizonBtn = root.Q<Button>("mode-horizon-btn");
            modeAcroBtn = root.Q<Button>("mode-acro-btn");
            ratesBegBtn = root.Q<Button>("rates-beg-btn");
            ratesFreeBtn = root.Q<Button>("rates-free-btn");
            ratesRaceBtn = root.Q<Button>("rates-race-btn");
            tiltDownBtn = root.Q<Button>("tilt-down-btn");
            tiltUpBtn = root.Q<Button>("tilt-up-btn");
            fovDownBtn = root.Q<Button>("fov-down-btn");
            fovUpBtn = root.Q<Button>("fov-up-btn");
            lensCycleBtn = root.Q<Button>("lens-cycle-btn");
            fullscreenBtn = root.Q<Button>("fullscreen-btn");
            hudFullscreenBtn = root.Q<Button>("hud-fullscreen-btn");

            pauseResumeBtn = root.Q<Button>("pause-resume-btn");
            pauseRestartBtn = root.Q<Button>("pause-restart-btn");
            pauseModeBtn = root.Q<Button>("pause-mode-btn");
            pauseMenuBtn = root.Q<Button>("pause-menu-btn");
            restartBtn = root.Q<Button>("restart-btn");
            finishMenuBtn = root.Q<Button>("finish-menu-btn");
        }

        private void BindAllButtons()
        {
            UnbindAllButtons();
            BindButton(startBtn, OnStartClicked);
            BindButton(freeFlightBtn, OnFreeFlightClicked);
            BindButton(modeAngleBtn, () => SetMode(DroneController.FlightMode.Angle));
            BindButton(modeHorizonBtn, () => SetMode(DroneController.FlightMode.Horizon));
            BindButton(modeAcroBtn, () => SetMode(DroneController.FlightMode.Acro));
            BindButton(ratesBegBtn, () => SetRates(DroneController.RateProfile.Beginner));
            BindButton(ratesFreeBtn, () => SetRates(DroneController.RateProfile.Freestyle));
            BindButton(ratesRaceBtn, () => SetRates(DroneController.RateProfile.Race));
            BindButton(tiltDownBtn, () => AdjustTilt(-2.5f));
            BindButton(tiltUpBtn, () => AdjustTilt(+2.5f));
            BindButton(fovDownBtn, () => AdjustFov(-5f));
            BindButton(fovUpBtn, () => AdjustFov(+5f));
            BindButton(lensCycleBtn, CycleLensPreset);
            BindButton(fullscreenBtn, ToggleFullscreen);
            BindButton(hudFullscreenBtn, ToggleFullscreen);

            BindButton(pauseResumeBtn, OnPauseResumeClicked);
            BindButton(pauseRestartBtn, OnStartClicked);
            BindButton(pauseModeBtn, OnCycleModeClicked);
            BindButton(pauseMenuBtn, OnReturnMenuClicked);
            BindButton(restartBtn, OnStartClicked);
            BindButton(finishMenuBtn, OnReturnMenuClicked);
        }

        private void UnbindAllButtons()
        {
            foreach (var pair in buttonBindings)
            {
                if (pair.btn != null && pair.handler != null)
                    pair.btn.clicked -= pair.handler;
            }
            buttonBindings.Clear();
        }

        private void BindButton(Button btn, System.Action handler)
        {
            if (btn == null || handler == null) return;
            // Previne activarea butonului cu Space când drona urcă vertical
            btn.focusable = false;
            btn.clicked += handler;
            buttonBindings.Add((btn, handler));
        }

        private void ClearFocus() => root?.focusController?.focusedElement?.Blur();

        private void OnStartClicked()
        {
            ClearFocus();
            if (raceManager == null) return;
            if (raceManager.ActiveMode == RaceManager.RaceMode.FreeFlight && raceManager.State == RaceManager.GameState.Paused)
                raceManager.StartFreeFlight();
            else
                raceManager.StartRace();
        }

        private void OnFreeFlightClicked()
        {
            ClearFocus();
            if (raceManager != null) raceManager.StartFreeFlight();
        }

        private void OnPauseResumeClicked()
        {
            ClearFocus();
            if (raceManager != null) raceManager.TogglePause();
        }

        private void OnReturnMenuClicked()
        {
            ClearFocus();
            if (raceManager != null) raceManager.ReturnToMenu();
        }

        private void OnCycleModeClicked()
        {
            ClearFocus();
            if (raceManager?.Drone != null) raceManager.Drone.CycleFlightMode();
        }

        private void SetMode(DroneController.FlightMode m)
        {
            ClearFocus();
            if (raceManager?.Drone != null) raceManager.Drone.SetFlightMode(m);
        }

        private void SetRates(DroneController.RateProfile p)
        {
            ClearFocus();
            if (raceManager?.Drone != null) raceManager.Drone.SetRateProfile(p);
        }

        private void AdjustTilt(float delta)
        {
            ClearFocus();
            if (raceManager?.CameraFollow != null) raceManager.CameraFollow.AdjustTilt(delta);
        }

        private void AdjustFov(float delta)
        {
            ClearFocus();
            if (raceManager?.CameraFollow != null) raceManager.CameraFollow.AdjustFov(delta);
        }

        private void CycleLensPreset()
        {
            ClearFocus();
            ResolvePostFx()?.CyclePreset();
        }

        private FpvCameraPostFX ResolvePostFx()
        {
            if (cachedPostFx == null && Camera.main != null)
                cachedPostFx = Camera.main.GetComponent<FpvCameraPostFX>();
            return cachedPostFx;
        }

        private void ToggleFullscreen()
        {
            ClearFocus();
            isFullscreen = !isFullscreen;

#if UNITY_EDITOR
            if (isFullscreen) OpenEditorFullscreenPopup();
            else CloseEditorFullscreenPopup();
#else
            Screen.SetResolution(
                isFullscreen ? 1920 : 1280,
                isFullscreen ? 1080 : 720,
                isFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed
            );
#endif
            RefreshFullscreenLabels();
        }

        private void RefreshFullscreenLabels()
        {
            if (fullscreenBtn != null)
                fullscreenBtn.text = isFullscreen ? "Exit 1080p [F11]" : "1080p Fullscreen";
            if (hudFullscreenBtn != null)
                hudFullscreenBtn.text = isFullscreen ? "[F11] EXIT" : "[F11] FULL";
        }

#if UNITY_EDITOR
        private void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                CloseEditorFullscreenPopup();
                isFullscreen = false;
                RefreshFullscreenLabels();
            }
        }

        private void OpenEditorFullscreenPopup()
        {
            CloseEditorFullscreenPopup();

            System.Type gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gvType == null) return;

            fullscreenPopup = ScriptableObject.CreateInstance(gvType) as UnityEditor.EditorWindow;
            if (fullscreenPopup == null) return;

            bool hidToolbar = TryHideGameViewToolbar(gvType, fullscreenPopup);
            fullscreenPopup.ShowPopup();

            float dpiScale = UnityEditor.EditorGUIUtility.pixelsPerPoint;
            if (dpiScale <= 0f) dpiScale = 1f;
            float w = Screen.currentResolution.width / dpiScale;
            float h = Screen.currentResolution.height / dpiScale;
            float topOffset = hidToolbar ? 0f : 22f;

            fullscreenPopup.minSize = new Vector2(320f, 180f);
            fullscreenPopup.maxSize = new Vector2(w + 100f, h + 100f);
            fullscreenPopup.position = new Rect(0f, -topOffset, w, h + topOffset);
            fullscreenPopup.Focus();
        }

        private void CloseEditorFullscreenPopup()
        {
            if (fullscreenPopup != null)
            {
                fullscreenPopup.Close();
                fullscreenPopup = null;
            }
        }

        private static bool TryHideGameViewToolbar(System.Type gvType, UnityEditor.EditorWindow window)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            System.Type[] types = { gvType, gvType.BaseType };
            foreach (System.Type t in types)
            {
                if (t == null) continue;
                PropertyInfo prop = t.GetProperty("showToolbar", flags);
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(window, false);
                    return true;
                }
            }
            foreach (System.Type t in types)
            {
                if (t == null) continue;
                FieldInfo field = t.GetField("m_ShowToolbar", flags);
                if (field != null)
                {
                    field.SetValue(window, false);
                    return true;
                }
            }
            return false;
        }
#endif

        private void BuildCompassTape()
        {
            if (compassTrack == null || compassTrack.childCount > 0) return;

            for (int deg = -180; deg <= 540; deg += 15)
            {
                float xPos = (deg + 180f) * CompassPixelsPerDeg;
                int norm = ((deg % 360) + 360) % 360;

                if (norm % 90 == 0)
                {
                    string letter = norm == 0 ? "N" : norm == 90 ? "E" : norm == 180 ? "S" : "W";
                    Label lbl = new Label(letter) { pickingMode = PickingMode.Ignore };
                    lbl.AddToClassList("compass-cardinal");
                    lbl.style.left = xPos - 14f;
                    compassTrack.Add(lbl);
                }
                else if (norm % 45 == 0)
                {
                    VisualElement tick = new VisualElement { pickingMode = PickingMode.Ignore };
                    tick.AddToClassList("compass-tick-major");
                    tick.style.left = xPos - 1f;
                    compassTrack.Add(tick);
                }
                else
                {
                    VisualElement tick = new VisualElement { pickingMode = PickingMode.Ignore };
                    tick.AddToClassList("compass-tick-minor");
                    tick.style.left = xPos - 0.5f;
                    compassTrack.Add(tick);
                }
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F11) || (isFullscreen && Input.GetKeyDown(KeyCode.Escape)))
                ToggleFullscreen();

            if (raceManager == null || root == null) return;

            var state = raceManager.State;
            SetVisible(menuOverlay, state == RaceManager.GameState.Menu);
            SetVisible(hudLayer, state == RaceManager.GameState.Racing || state == RaceManager.GameState.Countdown);
            SetVisible(pauseOverlay, state == RaceManager.GameState.Paused);
            SetVisible(finishOverlay, state == RaceManager.GameState.Finished);

            if (state == RaceManager.GameState.Menu)
                UpdateMenuOverlay();
            else if (state == RaceManager.GameState.Racing || state == RaceManager.GameState.Countdown)
                UpdateFlightOSD(state);
            else if (state == RaceManager.GameState.Paused)
                UpdatePauseOverlay();
            else if (state == RaceManager.GameState.Finished)
                UpdateFinishOverlay();
        }

        private void UpdateMenuOverlay()
        {
            DroneController drone = raceManager.Drone;
            CameraFollow camFollow = raceManager.CameraFollow;
            FpvCameraPostFX postFx = ResolvePostFx();

            if (drone != null)
            {
                modeAngleBtn?.EnableInClassList("selected", drone.Mode == DroneController.FlightMode.Angle);
                modeHorizonBtn?.EnableInClassList("selected", drone.Mode == DroneController.FlightMode.Horizon);
                modeAcroBtn?.EnableInClassList("selected", drone.Mode == DroneController.FlightMode.Acro);

                ratesBegBtn?.EnableInClassList("selected", drone.ActiveRates == DroneController.RateProfile.Beginner);
                ratesFreeBtn?.EnableInClassList("selected", drone.ActiveRates == DroneController.RateProfile.Freestyle);
                ratesRaceBtn?.EnableInClassList("selected", drone.ActiveRates == DroneController.RateProfile.Race);
            }

            if (camFollow != null)
            {
                if (tiltValLabel != null) tiltValLabel.text = $"{camFollow.FpvTiltAngle:F0}°";
                if (fovValLabel != null) fovValLabel.text = $"{camFollow.BaseFov:F0}°";
            }

            if (lensCycleBtn != null && postFx != null)
                lensCycleBtn.text = postFx.GetPresetLabel();

            if (menuBestLabel != null)
            {
                string bestR = raceManager.BestTime < float.MaxValue ? $"{raceManager.BestTime:F2}s" : "--";
                string bestL = raceManager.BestLapTime < float.MaxValue ? $"{raceManager.BestLapTime:F2}s" : "--";
                menuBestLabel.text = $"Best {bestR}  ·  Best Lap {bestL}";
            }
        }

        private void UpdatePauseOverlay()
        {
            if (pauseModeBtn != null && raceManager.Drone != null)
                pauseModeBtn.text = $"MODE: {raceManager.Drone.GetModeLabel()} [F]";
        }

        private void UpdateFlightOSD(RaceManager.GameState state)
        {
            DroneController drone = raceManager.Drone;
            CameraFollow camFollow = raceManager.CameraFollow;
            FpvCameraPostFX postFx = ResolvePostFx();

            bool inCountdown = state == RaceManager.GameState.Countdown;
            SetVisible(countdownLabel, inCountdown);
            if (inCountdown && countdownLabel != null)
            {
                int secLeft = Mathf.Clamp(Mathf.CeilToInt(raceManager.CountdownRemaining), 1, 3);
                countdownLabel.text = secLeft.ToString(CultureInfo.InvariantCulture);
            }

            int min = Mathf.FloorToInt(raceManager.RaceTime / 60f);
            float sec = Mathf.Min(raceManager.RaceTime % 60f, 59.99f);
            if (timerLabel != null)
            {
                string secStr = sec.ToString("00.00", CultureInfo.InvariantCulture);
                timerLabel.text = $"{min:00}:{secStr}";
            }

            int gateShow = Mathf.Min(raceManager.CurrentGateIndex + 1, raceManager.TotalGates);
            if (gateLabel != null)
            {
                gateLabel.text = raceManager.ActiveMode == RaceManager.RaceMode.FreeFlight
                    ? $"FREE FLIGHT · GATE {gateShow}/{raceManager.TotalGates}"
                    : $"LAP {raceManager.CurrentLap}/{raceManager.totalLaps} · GATE {gateShow}/{raceManager.TotalGates}";
            }

            if (splitToast != null)
            {
                bool showToast = raceManager.FeedbackTimer > 0f && !string.IsNullOrEmpty(raceManager.LastGateFeedback);
                SetVisible(splitToast, showToast);
                if (showToast)
                {
                    splitToast.text = raceManager.LastGateFeedback;
                    splitToast.EnableInClassList("assist", raceManager.LastGateFeedback.Contains("ASSIST"));
                }
            }

            if (hintsLabel != null)
            {
                string audioState = (raceManager.DroneAudio != null && raceManager.DroneAudio.IsMuted) ? "OFF" : "ON";
                hintsLabel.text = $"[P] PAUSE  [G] LENS  [F] MODE  [M] AUDIO:{audioState}  [R] RESET";
            }

            if (drone != null)
            {
                float bat = drone.BatteryVoltage;
                if (batteryLabel != null)
                {
                    batteryLabel.text = $"{bat:F1}V  6S";
                    batteryLabel.EnableInClassList("warn", bat < 22.8f);
                }

                if (throttleLabel != null) throttleLabel.text = $"THR {drone.ThrottlePercent:F0}%";

                if (camBadge != null)
                {
                    string lensStr = postFx != null ? postFx.GetPresetLabel() : "GOPRO HD";
                    camBadge.text = camFollow != null
                        ? $"FPV {camFollow.FpvTiltAngle:F0}° · {lensStr}"
                        : $"FPV 12° · {lensStr}";
                }
                if (modeBadge != null) modeBadge.text = drone.GetModeLabel();

                SetVisible(boostBadge, drone.IsBoosting);
                if (speedValue != null)
                {
                    speedValue.text = $"{drone.CurrentSpeedKmh:F0}";
                    speedValue.EnableInClassList("boost", drone.IsBoosting);
                }
                if (altLabel != null) altLabel.text = $"{drone.Altitude:F0}";
                if (ddaLabel != null) ddaLabel.text = $"DDA {raceManager.AdaptationStatus}";

                if (compassTrack != null)
                {
                    float yaw = Mathf.Repeat(drone.transform.eulerAngles.y, 360f);
                    float trackX = (CompassWindowWidth * 0.5f) - (yaw + 180f) * CompassPixelsPerDeg;
                    compassTrack.style.translate = new Translate(trackX, 0f);
                }

                if (ladderPivot != null)
                {
                    float pitchY = Mathf.Clamp(drone.CurrentPitchDeg * 1.1f, -45f, 45f);
                    ladderPivot.style.translate = new Translate(0f, pitchY);
                }
            }

            UpdateGateWaypointMarker();
        }

        private void UpdateGateWaypointMarker()
        {
            if (gateMarker == null) return;
            if (!raceManager.ActiveGatePosition.HasValue || Camera.main == null || root.panel == null)
            {
                SetVisible(gateMarker, false);
                return;
            }

            Vector3 screenPos = Camera.main.WorldToScreenPoint(raceManager.ActiveGatePosition.Value);
            bool inFront = screenPos.z > 0f;
            if (!inFront)
            {
                screenPos.x = Screen.width - screenPos.x;
                screenPos.y = Screen.height - screenPos.y;
            }

            Vector2 topOriginScreen = new Vector2(screenPos.x, Screen.height - screenPos.y);
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, topOriginScreen);

            float panelW = root.layout.width > 10f ? root.layout.width : 1920f;
            float panelH = root.layout.height > 10f ? root.layout.height : 1080f;

            Vector2 screenCenter = new Vector2(panelW * 0.5f, panelH * 0.5f);
            bool nearCenterAndClose = inFront
                && raceManager.DistanceToActiveGate < 22f
                && Vector2.Distance(panelPos, screenCenter) < 220f;

            if (nearCenterAndClose)
            {
                SetVisible(gateMarker, false);
                return;
            }

            SetVisible(gateMarker, true);
            float x = Mathf.Clamp(panelPos.x, 48f, panelW - 48f) - 28f;
            float y = Mathf.Clamp(panelPos.y, 92f, panelH - 80f) - 14f;

            gateMarker.style.left = x;
            gateMarker.style.top = y;
            if (gateDistLabel != null) gateDistLabel.text = $"{raceManager.DistanceToActiveGate:F0}m";
        }

        private void UpdateFinishOverlay()
        {
            if (finishTimeLabel != null) finishTimeLabel.text = $"{raceManager.RaceTime:F2} s";
            string bestLapStr = raceManager.BestLapTime < float.MaxValue ? $"{raceManager.BestLapTime:F2} s" : $"{raceManager.RaceTime:F2} s";
            if (bestLapLabel != null) bestLapLabel.text = bestLapStr;
            string bestStr = raceManager.BestTime < float.MaxValue ? $"{raceManager.BestTime:F2} s" : $"{raceManager.RaceTime:F2} s";
            if (bestTimeLabel != null) bestTimeLabel.text = bestStr;
            if (finishDdaLabel != null) finishDdaLabel.text = raceManager.AdaptationStatus;
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el != null) el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
