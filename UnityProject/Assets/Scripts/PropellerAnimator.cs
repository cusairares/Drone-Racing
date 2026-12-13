using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Animația individuală a celor 4 elice (CW/CCW) comandată direct din mixer-ul Betaflight.
    /// </summary>
    public class PropellerAnimator : MonoBehaviour
    {
        [Header("Referințe Elice (4 rotoare)")]
        [Tooltip("Ordine: 0 = Stânga-Față, 1 = Dreapta-Față, 2 = Stânga-Spate, 3 = Dreapta-Spate")]
        public Transform[] propellers = new Transform[4];

        [Header("Parametri Rotație (grade/secundă)")]
        public float idleSpinSpeed = 950f;
        public float maxSpinSpeed = 4200f;

        private DroneController droneController;

        void Start()
        {
            droneController = GetComponent<DroneController>();
        }

        void Update()
        {
            for (int i = 0; i < propellers.Length; i++)
            {
                if (propellers[i] == null) continue;

                float motorNorm = droneController != null
                    ? droneController.GetMotorRpmNorm(i)
                    : 0f;
                float currentSpeed = Mathf.Lerp(idleSpinSpeed, maxSpinSpeed, motorNorm);

                // Rotoarele diagonale se învârt în același sens pentru anularea cuplului:
                // 0 (FL) și 3 (RR) -> sens orar (+1)
                // 1 (FR) și 2 (RL) -> sens antiorar (-1)
                float direction = (i == 0 || i == 3) ? 1f : -1f;
                propellers[i].Rotate(Vector3.up, direction * currentSpeed * Time.deltaTime, Space.Self);
            }
        }
    }
}
