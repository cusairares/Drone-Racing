using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Fizică quadcopter 6-DOF inspirată de Liftoff & Betaflight:
    /// moduri Angle / Horizon / Acro, rate Betaflight Actual, curbă de tracțiune brushless,
    /// drag aerodinamic, propwash, mixer individual pe 4 motoare și coliziuni swept SphereCast.
    /// </summary>
    public class DroneController : MonoBehaviour
    {
        public enum FlightMode
        {
            Angle,
            Horizon,
            Acro
        }

        public enum RateProfile
        {
            Beginner,
            Freestyle,
            Race
        }

        [Header("Mod Zbor & Rate Betaflight")]
        public FlightMode mode = FlightMode.Angle;
        public RateProfile rateProfile = RateProfile.Freestyle;

        [Header("Parametri Aerodinamici 6-DOF (5\" 6S Quad)")]
        public float gravity = 14.5f;
        public float maxThrustAccel = 96f;
        public float boostThrustAccel = 128f;
        public float airDragCoeff = 0.0115f;
        public float linearDrag = 0.28f;
        public float lateralGripDrag = 0.85f;
        public float collisionRadius = 0.42f;

        [Header("Limite Angle / Horizon & Mouse")]
        public float maxPitchAngle = 44f;
        public float maxRollAngle = 48f;
        public float angleYawSpeed = 165f;
        public float mouseYawSensitivity = 2.4f;
        public float acroMouseSensitivity = 0.085f;
        public float attitudeSmooth = 12f;

        [Header("Referințe & Stare")]
        public Transform visualModel;
        public bool inputEnabled = true;

        private Vector3 currentVelocity;
        private float headingYaw;
        private float currentPitchDeg;
        private float currentRollDeg;
        private float acroThrottle = 0.24f;
        private float baseBatteryVoltage = 25.2f; // 6S LiPo plină (6 x 4.2V)
        private float batterySag;
        private float prevThrottleNorm;
        private float[] motorMix = new float[4];
        private DroneAudio droneAudio;

        public FlightMode Mode => mode;
        public RateProfile ActiveRates => rateProfile;
        public float CurrentSpeedNormalized { get; private set; }
        public float CurrentSpeedKmh => currentVelocity.magnitude * 3.6f;
        public float Altitude => transform.position.y;
        public float ThrottlePercent { get; private set; }
        public bool IsBoosting { get; private set; }
        public bool IsProMode => mode != FlightMode.Angle;
        public float CurrentPitchDeg => currentPitchDeg;
        public float CurrentRollDeg => currentRollDeg;
        public float BatteryVoltage => Mathf.Max(18.0f, baseBatteryVoltage - batterySag);
        public float PropwashIntensity { get; private set; }
        public float LastImpactIntensity { get; private set; }
        public float AccelerationKick { get; private set; }

        // Telemetrie stick-uri pentru Overlay-ul dual-gimbal Liftoff (-1 .. +1)
        public float StickThrottle { get; private set; }
        public float StickYaw { get; private set; }
        public float StickPitch { get; private set; }
        public float StickRoll { get; private set; }

        public float GetMotorRpmNorm(int index)
        {
            if (index < 0 || index >= motorMix.Length) return 0f;
            return motorMix[index];
        }

        public void SetFlightMode(FlightMode newMode)
        {
            mode = newMode;
            headingYaw = transform.eulerAngles.y;
            if (mode == FlightMode.Acro)
            {
                acroThrottle = Mathf.Clamp(ThrottlePercent / 100f, 0.12f, 0.75f);
            }
        }

        public void CycleFlightMode()
        {
            int next = ((int)mode + 1) % 3;
            SetFlightMode((FlightMode)next);
        }

        public void SetRateProfile(RateProfile profile)
        {
            rateProfile = profile;
        }

        public string GetModeLabel()
        {
            switch (mode)
            {
                case FlightMode.Acro:    return "ACRO";
                case FlightMode.Horizon: return "HORIZON";
                default:                 return "ANGLE";
            }
        }

        public string GetRatesLabel()
        {
            switch (rateProfile)
            {
                case RateProfile.Beginner: return "BEGINNER";
                case RateProfile.Race:     return "RACE";
                default:                   return "FREESTYLE";
            }
        }

        /// <summary>
        /// Resetează poziția, orientarea 6-DOF, viteza, motoarele și bateria dronei la startul cursei.
        /// </summary>
        public void ResetDrone(Vector3 position, Quaternion rotation)
        {
            transform.position = position;
            transform.rotation = rotation;
            headingYaw = rotation.eulerAngles.y;
            currentVelocity = Vector3.zero;
            currentPitchDeg = 0f;
            currentRollDeg = 0f;
            acroThrottle = 0.24f;
            CurrentSpeedNormalized = 0f;
            ThrottlePercent = 0f;
            IsBoosting = false;
            PropwashIntensity = 0f;
            LastImpactIntensity = 0f;
            AccelerationKick = 0f;
            prevThrottleNorm = 0f;
            StickThrottle = -1f;
            StickYaw = 0f;
            StickPitch = 0f;
            StickRoll = 0f;
            baseBatteryVoltage = 25.2f;
            batterySag = 0f;
            for (int i = 0; i < motorMix.Length; i++) motorMix[i] = 0.02f;
            if (visualModel != null)
            {
                visualModel.localRotation = Quaternion.identity;
            }
        }

        void Start()
        {
            headingYaw = transform.eulerAngles.y;
            droneAudio = GetComponent<DroneAudio>();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F))
            {
                CycleFlightMode();
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            LastImpactIntensity = Mathf.MoveTowards(LastImpactIntensity, 0f, dt * 2.4f);

            if (!inputEnabled)
            {
                HandleIdleState(dt);
                return;
            }

            float throttleNorm;
            float pitchInput = 0f;
            float rollInput = 0f;
            float yawInput = 0f;
            Vector3 prevVelocity = currentVelocity;
            Vector3 accelDelta;

            if (mode == FlightMode.Angle)
            {
                throttleNorm = UpdateAngleFlight(dt, out pitchInput, out rollInput, out yawInput);
                accelDelta = currentVelocity - prevVelocity;
                ApplySweptCollision(dt);
            }
            else
            {
                throttleNorm = UpdateRateBasedFlight(dt, mode == FlightMode.Horizon, out pitchInput, out rollInput, out yawInput);
                ApplyQuadAerodynamics(dt, throttleNorm);
                accelDelta = currentVelocity - prevVelocity;
                ApplySweptCollision(dt);
                ExtractAttitudeAngles();
            }

            UpdateAccelerationKick(dt, accelDelta, throttleNorm);
            UpdatePropwash(dt, pitchInput, rollInput, yawInput);
            UpdateMotorMixer(dt, throttleNorm, pitchInput, rollInput, yawInput);
            UpdateBattery(dt, throttleNorm);
        }

        private void HandleIdleState(float dt)
        {
            IsBoosting = false;
            ThrottlePercent = 0f;
            PropwashIntensity = 0f;
            AccelerationKick = 0f;
            prevThrottleNorm = 0f;
            StickThrottle = -1f;
            StickYaw = 0f;
            StickPitch = 0f;
            StickRoll = 0f;
            currentVelocity = Vector3.Lerp(currentVelocity, Vector3.zero, dt * 6f);
            CurrentSpeedNormalized = 0f;
            batterySag = Mathf.Lerp(batterySag, 0f, dt * 2f);
            for (int i = 0; i < motorMix.Length; i++)
            {
                motorMix[i] = Mathf.Lerp(motorMix[i], 0.02f, dt * 8f);
            }
        }

        private float UpdateAngleFlight(float dt, out float pitchStick, out float rollStick, out float yawStick)
        {
            pitchStick = Input.GetAxis("Vertical"); // W / S
            yawStick = Input.GetAxis("Horizontal"); // A / D
            if (Input.GetMouseButton(1))
            {
                yawStick = Mathf.Clamp(yawStick + Input.GetAxis("Mouse X") * mouseYawSensitivity, -1f, 1f);
            }

            rollStick = 0f;
            if (Input.GetKey(KeyCode.Q)) rollStick -= 1f;
            if (Input.GetKey(KeyCode.E)) rollStick += 1f;

            float vertInput = 0f;
            if (Input.GetKey(KeyCode.Space)) vertInput += 1f;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl)) vertInput -= 1f;

            IsBoosting = Input.GetKey(KeyCode.LeftAlt) || Input.GetMouseButton(0);

            // Înclinare echilibrată cu camera FPV (12° uptilt) ca W/S să meargă drept înainte fără botul în jos
            float targetPitch = pitchStick >= 0f
                ? pitchStick * (IsBoosting ? 24f : 18f)
                : pitchStick * 12f;
            float targetRoll = rollStick * 32f;

            float yawRate = EvaluateActualRate(yawStick, angleYawSpeed * 0.65f, angleYawSpeed, 0.25f);
            headingYaw += yawRate * dt;

            float attLerp = 1f - Mathf.Exp(-attitudeSmooth * dt);
            currentPitchDeg = Mathf.Lerp(currentPitchDeg, targetPitch, attLerp);
            currentRollDeg = Mathf.Lerp(currentRollDeg, targetRoll, attLerp);

            Quaternion headingRot = Quaternion.Euler(0f, headingYaw, 0f);
            transform.rotation = headingRot * Quaternion.Euler(currentPitchDeg, 0f, -currentRollDeg);
            if (visualModel != null) visualModel.localRotation = Quaternion.identity;

            // Zbor stabilizat pe orizontală: W/S merge 100% drept înainte pe direcția dronei
            float forwardMax = IsBoosting ? 62f : 44f;
            Vector3 desiredVel =
                (headingRot * Vector3.forward) * (pitchStick * forwardMax) +
                (headingRot * Vector3.right)   * (rollStick * 20f) +
                Vector3.up                     * (vertInput * 20f);

            float velLerp = 1f - Mathf.Exp(-(IsBoosting ? 14.0f : 10.5f) * dt);
            currentVelocity = Vector3.Lerp(currentVelocity, desiredVel, velLerp);
            CurrentSpeedNormalized = Mathf.Clamp01(currentVelocity.magnitude / 62f);

            float effort = Mathf.Clamp01(new Vector3(rollStick, vertInput, pitchStick).magnitude);
            float throttleNorm = Mathf.Lerp(0.18f, IsBoosting ? 1.0f : 0.86f, Mathf.Max(effort, CurrentSpeedNormalized));
            ThrottlePercent = throttleNorm * 100f;

            StickThrottle = throttleNorm * 2f - 1f;
            StickYaw = yawStick;
            StickPitch = pitchStick;
            StickRoll = rollStick;
            return throttleNorm;
        }

        private float UpdateRateBasedFlight(float dt, bool autoLevelHorizon, out float pitchStick, out float rollStick, out float yawStick)
        {
            IsBoosting = Input.GetKey(KeyCode.LeftAlt) || Input.GetMouseButton(0);

            // Throttle continuu din W/S + punch instant pe Space / idle pe Shift
            float thrDelta = 0f;
            if (Input.GetKey(KeyCode.W)) thrDelta += 0.78f;
            if (Input.GetKey(KeyCode.S)) thrDelta -= 0.78f;
            acroThrottle = Mathf.Clamp(acroThrottle + thrDelta * dt, 0.06f, 1f);

            float throttleNorm = acroThrottle;
            if (Input.GetKey(KeyCode.Space)) throttleNorm = 1f;
            else if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl)) throttleNorm = 0.06f;
            if (IsBoosting) throttleNorm = Mathf.Max(throttleNorm, 0.92f);

            yawStick = 0f;
            if (Input.GetKey(KeyCode.A)) yawStick -= 1f;
            if (Input.GetKey(KeyCode.D)) yawStick += 1f;

            rollStick = 0f;
            if (Input.GetKey(KeyCode.Q)) rollStick -= 1f;
            if (Input.GetKey(KeyCode.E)) rollStick += 1f;

            pitchStick = 0f;
            if (Input.GetKey(KeyCode.UpArrow)) pitchStick += 1f;
            if (Input.GetKey(KeyCode.DownArrow)) pitchStick -= 1f;

            if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
            {
                rollStick = Mathf.Clamp(rollStick + Input.GetAxis("Mouse X") * acroMouseSensitivity * 14f, -1f, 1f);
                pitchStick = Mathf.Clamp(pitchStick - Input.GetAxis("Mouse Y") * acroMouseSensitivity * 14f, -1f, 1f);
            }

            GetRatesParams(out float centerRate, out float maxRate, out float expo);
            float pitchRate = EvaluateActualRate(pitchStick, centerRate, maxRate, expo);
            float rollRate = EvaluateActualRate(rollStick, centerRate, maxRate, expo);
            float yawRate = EvaluateActualRate(yawStick, centerRate * 0.85f, maxRate * 0.82f, expo);

            transform.rotation *= Quaternion.Euler(pitchRate * dt, yawRate * dt, -rollRate * dt);
            if (visualModel != null) visualModel.localRotation = Quaternion.identity;

            if (autoLevelHorizon)
            {
                float maxDeflect = Mathf.Max(Mathf.Abs(pitchStick), Mathf.Abs(rollStick));
                if (maxDeflect < 0.72f)
                {
                    float levelFactor = (1f - maxDeflect / 0.72f) * 6.5f * dt;
                    Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                    if (flatFwd.sqrMagnitude > 0.01f)
                    {
                        Quaternion horizonTarget = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, horizonTarget, levelFactor);
                    }
                }
            }

            StickThrottle = throttleNorm * 2f - 1f;
            StickYaw = yawStick;
            StickPitch = pitchStick;
            StickRoll = rollStick;
            return throttleNorm;
        }

        private void ApplyQuadAerodynamics(float dt, float throttleNorm)
        {
            float voltageFactor = Mathf.Clamp(BatteryVoltage / 25.2f, 0.78f, 1f);
            float activeMaxThrust = (IsBoosting ? boostThrustAccel : maxThrustAccel) * voltageFactor;
            float thrustAccel = Mathf.Pow(Mathf.Clamp01(throttleNorm), 1.35f) * activeMaxThrust;

            Vector3 thrustVec = transform.up * thrustAccel;
            Vector3 gravVec = Vector3.down * gravity;

            // Rezistență aerodinamică pătratică + rezistență laterală a cadrului la viraje strânse
            Vector3 localVel = transform.InverseTransformDirection(currentVelocity);
            Vector3 lateralResist = transform.right * (localVel.x * lateralGripDrag);
            Vector3 aeroDrag = -currentVelocity * (linearDrag + airDragCoeff * currentVelocity.magnitude) - lateralResist;

            currentVelocity += (thrustVec + gravVec + aeroDrag) * dt;
            currentVelocity = Vector3.ClampMagnitude(currentVelocity, 62f);

            ThrottlePercent = throttleNorm * 100f;
            CurrentSpeedNormalized = Mathf.Clamp01(currentVelocity.magnitude / 62f);
        }

        private void UpdateAccelerationKick(float dt, Vector3 accelDelta, float throttleNorm)
        {
            if (dt <= 0.0001f) return;

            float forwardAccel = Mathf.Max(0f, Vector3.Dot(accelDelta, transform.forward) / dt);
            float accelDrive = Mathf.Clamp01(forwardAccel / 42f);

            float throttleDelta = Mathf.Max(0f, (throttleNorm - prevThrottleNorm) / dt);
            prevThrottleNorm = throttleNorm;
            float throttlePunch = Mathf.Clamp01(throttleDelta * 0.22f) * 0.45f;

            float boostDrive = IsBoosting
                ? 0.34f * Mathf.Clamp01(CurrentSpeedNormalized + Mathf.Max(0f, throttleNorm - 0.35f))
                : 0f;

            float targetKick = Mathf.Clamp01(accelDrive + throttlePunch + boostDrive);
            float smoothRate = targetKick > AccelerationKick ? 16f : 4.5f;
            AccelerationKick = Mathf.Lerp(AccelerationKick, targetKick, 1f - Mathf.Exp(-smoothRate * dt));
        }

        private void ApplySweptCollision(float dt)
        {
            Vector3 step = currentVelocity * dt;
            float dist = step.magnitude;

            if (dist > 0.0005f && Physics.SphereCast(transform.position, collisionRadius, step / dist,
                out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float impactSpeed = currentVelocity.magnitude;
                transform.position = hit.point + hit.normal * (collisionRadius + 0.02f);

                Vector3 reflected = Vector3.Reflect(currentVelocity, hit.normal);
                currentVelocity = reflected * 0.28f;

                if (impactSpeed > 4.5f)
                {
                    float intensity = Mathf.Clamp01(impactSpeed / 26f);
                    LastImpactIntensity = Mathf.Max(LastImpactIntensity, intensity);
                    if (droneAudio != null) droneAudio.PlayCrash(intensity);
                }
            }
            else
            {
                transform.position += step;
            }

            // Gardă minimă la sol (0.45 m) ca elicele și camera să nu intre prin asfalt
            if (transform.position.y < 0.45f)
            {
                Vector3 pos = transform.position;
                pos.y = 0.45f;
                transform.position = pos;
                if (currentVelocity.y < 0f) currentVelocity.y = 0f;
            }
        }

        private void ExtractAttitudeAngles()
        {
            Vector3 fwd = transform.forward;
            Vector3 flatFwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
            if (flatFwd.sqrMagnitude > 0.001f)
            {
                flatFwd.Normalize();
                currentPitchDeg = Vector3.SignedAngle(flatFwd, fwd, transform.right);
            }
            currentRollDeg = Vector3.SignedAngle(transform.up, Vector3.up, fwd);
        }

        private void UpdatePropwash(float dt, float pitchStick, float rollStick, float yawStick)
        {
            float descent = Mathf.Clamp01((-currentVelocity.y - 3.5f) / 14f);
            float agi = Mathf.Clamp01(Mathf.Abs(pitchStick) + Mathf.Abs(rollStick) + Mathf.Abs(yawStick));
            float targetPropwash = descent * (0.35f + 0.65f * agi);
            PropwashIntensity = Mathf.Lerp(PropwashIntensity, targetPropwash, 1f - Mathf.Exp(-10f * dt));

            if (PropwashIntensity > 0.08f && (mode == FlightMode.Acro || mode == FlightMode.Horizon))
            {
                float flutter = Mathf.Sin(Time.time * 42f) * PropwashIntensity * 14f * dt;
                transform.rotation *= Quaternion.Euler(flutter * 0.6f, 0f, flutter);
            }
        }

        private void UpdateMotorMixer(float dt, float throttle, float pitch, float roll, float yaw)
        {
            // Mixer Betaflight clasic X-Quad (FL=0, FR=1, RL=2, RR=3)
            float[] targets = new float[4]
            {
                throttle + pitch * 0.20f + roll * 0.22f + yaw * 0.14f,
                throttle + pitch * 0.20f - roll * 0.22f - yaw * 0.14f,
                throttle - pitch * 0.20f + roll * 0.22f - yaw * 0.14f,
                throttle - pitch * 0.20f - roll * 0.22f + yaw * 0.14f
            };
            float lerp = 1f - Mathf.Exp(-18f * dt);
            for (int i = 0; i < 4; i++)
            {
                motorMix[i] = Mathf.Lerp(motorMix[i], Mathf.Clamp(targets[i], 0.06f, 1f), lerp);
            }
        }

        private void UpdateBattery(float dt, float throttleNorm)
        {
            float load = Mathf.Clamp01(throttleNorm);
            if (IsBoosting) load = 1.25f;

            // Descărcare progresivă 6S LiPo + voltage sag realistic sub sarcină mare
            baseBatteryVoltage = Mathf.Max(20.4f, baseBatteryVoltage - (0.015f + 0.045f * load) * dt);
            float targetSag = Mathf.Pow(load, 1.4f) * 1.85f;
            batterySag = Mathf.Lerp(batterySag, targetSag, dt * 3.0f);
        }

        private void GetRatesParams(out float centerDeg, out float maxDeg, out float expo)
        {
            switch (rateProfile)
            {
                case RateProfile.Beginner:
                    centerDeg = 140f; maxDeg = 420f; expo = 0.35f; break;
                case RateProfile.Race:
                    centerDeg = 240f; maxDeg = 560f; expo = 0.25f; break;
                default:
                    centerDeg = 200f; maxDeg = 670f; expo = 0.45f; break;
            }
        }

        private static float EvaluateActualRate(float stick, float centerDegPerSec, float maxDegPerSec, float expo)
        {
            float clamped = Mathf.Clamp(stick, -1f, 1f);
            float absS = Mathf.Abs(clamped);
            float curved = clamped * (Mathf.Pow(absS, 3f) * expo + absS * (1f - expo));
            return centerDegPerSec * clamped + (maxDegPerSec - centerDegPerSec) * curved;
        }
    }
}
