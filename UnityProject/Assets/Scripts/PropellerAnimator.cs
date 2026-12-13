using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Animația elicelor dronei.
    /// Rotește cele 4 elice în direcții alternate (CW/CCW) ca la un quadcopter real,
    /// variind viteza de rotație în funcție de accelerația dronei.
    /// </summary>
    public class PropellerAnimator : MonoBehaviour
    {
        [Header("Referințe Elice (4 rotoare)")]
        [Tooltip("Ordine: 0 = Stânga-Față, 1 = Dreapta-Față, 2 = Stânga-Spate, 3 = Dreapta-Spate")]
        public Transform[] propellers = new Transform[4];

        [Header("Parametri Rotație (grade/secundă)")]
        public float idleSpinSpeed = 900f;
        public float maxSpinSpeed = 2800f;

        private DroneController droneController;

        void Start()
        {
            droneController = GetComponent<DroneController>();
        }

        void Update()
        {
            // Calculăm turația în funcție de viteza curentă a dronei (0.0 -> 1.0)
            float throttleFactor = droneController != null ? droneController.CurrentSpeedNormalized : 0f;
            float currentSpeed = Mathf.Lerp(idleSpinSpeed, maxSpinSpeed, throttleFactor);

            for (int i = 0; i < propellers.Length; i++)
            {
                if (propellers[i] == null) continue;

                // Rotoarele diagonale se învârt în același sens pentru anularea cuplului:
                // 0 (FL) și 3 (RR) -> sens orar (+1)
                // 1 (FR) și 2 (RL) -> sens antiorar (-1)
                float direction = (i == 0 || i == 3) ? 1f : -1f;
                propellers[i].Rotate(Vector3.up, direction * currentSpeed * Time.deltaTime, Space.Self);
            }
        }
    }
}
