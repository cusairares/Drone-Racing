using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Controlul zborului dronei și înclinarea dinamică (Pitch & Roll).
    /// Controale:
    /// - W / S (sau Săgeți Sus/Jos): Înainte / Înapoi
    /// - A / D (sau Săgeți Stânga/Dreapta): Viraj (Yaw)
    /// - Q / E: Deplasare laterală (Strafe)
    /// - Space / Left Shift: Urcare / Coborâre
    /// </summary>
    public class DroneController : MonoBehaviour
    {
        [Header("Parametri de Zbor")]
        public float maxForwardSpeed = 22f;
        public float maxStrafeSpeed = 12f;
        public float maxVerticalSpeed = 10f;
        public float yawTurnSpeed = 110f;
        public float accelerationSmooth = 6f;

        [Header("Înclinare Vizuală (Tilt)")]
        [Tooltip("Copilul care conține mesh-ul 3D al dronei (se înclină separat de axa de zbor)")]
        public Transform visualModel;
        public float maxPitchAngle = 22f; // Înclinare față/spate
        public float maxRollAngle = 28f;  // Înclinare laterală la viraj/strafe
        public float tiltSmoothSpeed = 8f;

        [Header("Stare Control")]
        public bool inputEnabled = true;

        private Vector3 currentVelocity;
        private float currentYaw;

        /// <summary>
        /// Viteza normalizată [0..1], folosită de PropellerAnimator și CameraFollow.
        /// </summary>
        public float CurrentSpeedNormalized { get; private set; }

        /// <summary>
        /// Resetează poziția, orientarea și viteza dronei la startul cursei.
        /// </summary>
        public void ResetDrone(Vector3 position, Quaternion rotation)
        {
            transform.position = position;
            transform.rotation = rotation;
            currentYaw = rotation.eulerAngles.y;
            currentVelocity = Vector3.zero;
            CurrentSpeedNormalized = 0f;
            if (visualModel != null)
            {
                visualModel.localRotation = Quaternion.identity;
            }
        }

        void Start()
        {
            currentYaw = transform.eulerAngles.y;
        }

        void Update()
        {
            float moveForward = 0f, turnInput = 0f, strafeInput = 0f, verticalInput = 0f;
            if (inputEnabled)
            {
                moveForward = Input.GetAxis("Vertical");   // W / S
                turnInput   = Input.GetAxis("Horizontal"); // A / D
                if (Input.GetKey(KeyCode.Q)) strafeInput -= 1f;
                if (Input.GetKey(KeyCode.E)) strafeInput += 1f;
                if (Input.GetKey(KeyCode.Space)) verticalInput += 1f;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl)) verticalInput -= 1f;
            }

            HandleMovement(moveForward, turnInput, strafeInput, verticalInput);
            HandleVisualTilt(moveForward, turnInput, strafeInput);
        }

        private void HandleMovement(float moveForward, float turnInput, float strafeInput, float verticalInput)
        {
            // Rotație Yaw (stânga / dreapta)
            currentYaw += turnInput * yawTurnSpeed * Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);

            // Calcul viteză țintă în spațiul local transformat în World
            Vector3 targetVelocity =
                transform.forward * (moveForward * maxForwardSpeed) +
                transform.right   * (strafeInput * maxStrafeSpeed) +
                Vector3.up        * (verticalInput * maxVerticalSpeed);

            // Interpolare lină independentă de FPS pentru inerția de zbor
            float moveLerp = 1f - Mathf.Exp(-accelerationSmooth * Time.deltaTime);
            currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, moveLerp);
            transform.position += currentVelocity * Time.deltaTime;

            // Evităm coborârea sub nivelul solului (y = 0.5)
            if (transform.position.y < 0.5f)
            {
                Vector3 clampedPos = transform.position;
                clampedPos.y = 0.5f;
                transform.position = clampedPos;
                if (currentVelocity.y < 0f) currentVelocity.y = 0f;
            }

            // Actualizare factor viteză normalizată [0..1]
            CurrentSpeedNormalized = maxForwardSpeed > 0.01f
                ? Mathf.Clamp01(currentVelocity.magnitude / maxForwardSpeed)
                : 0f;
        }

        private void HandleVisualTilt(float moveForward, float turnInput, float strafeInput)
        {
            if (visualModel == null) return;

            // Când mergem înainte, botul dronei coboară (+Pitch pe axa X)
            float targetPitch = moveForward * maxPitchAngle;

            // Când virăm sau facem strafe spre dreapta, drona se înclină spre dreapta (-Roll pe axa Z)
            float combinedSide = Mathf.Clamp(turnInput + strafeInput, -1f, 1f);
            float targetRoll = -combinedSide * maxRollAngle;

            Quaternion targetTilt = Quaternion.Euler(targetPitch, 0f, targetRoll);
            float tiltLerp = 1f - Mathf.Exp(-tiltSmoothSpeed * Time.deltaTime);
            visualModel.localRotation = Quaternion.Slerp(visualModel.localRotation, targetTilt, tiltLerp);
        }
    }
}
