using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Cameră third-person care urmărește lin drona din spate,
    /// cu efect dinamic de Field of View (FOV) la viteză mare.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        [Header("Ținta de Urmărit")]
        public Transform target;
        public DroneController droneController;

        [Header("Poziționare și Netezire")]
        public Vector3 offset = new Vector3(0f, 2.2f, -5.8f);
        public float positionSmoothSpeed = 7f;
        public float rotationSmoothSpeed = 10f;
        public float lookAheadHeight = 0.6f;

        [Header("FOV Dinamic (Senzație de viteză)")]
        public float baseFOV = 60f;
        public float maxFOV = 74f;
        public float fovSmoothSpeed = 5f;

        private Camera cam;

        void Start()
        {
            cam = GetComponent<Camera>();
            if (target != null && droneController == null)
            {
                droneController = target.GetComponent<DroneController>();
            }
        }

        void LateUpdate()
        {
            if (target == null) return;

            // 1. Poziția dorită a camerei în spatele dronei (în spațiul orientării dronei)
            Vector3 desiredPosition = target.TransformPoint(offset);
            float posLerp = 1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, posLerp);

            // 2. Orientarea camerei către dronă (puțin deasupra centrului ei)
            Vector3 lookTarget = target.position + Vector3.up * lookAheadHeight;
            Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            float rotLerp = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotLerp);

            // 3. Ajustare dinamică FOV în funcție de viteza dronei
            if (cam != null && droneController != null)
            {
                float targetFOV = Mathf.Lerp(baseFOV, maxFOV, droneController.CurrentSpeedNormalized);
                float fovLerp = 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, fovLerp);
            }
        }
    }
}
