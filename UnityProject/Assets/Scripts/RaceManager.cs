using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Gestionează circuitul de porți, dificultatea adaptivă (DDA) și interfața HUD/Meniu.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public enum GameState { Menu, Racing, Finished }

        [Header("Referințe Scenă")]
        public DroneController drone;
        public Transform[] gates;
        public Vector3 startPosition = new Vector3(0f, 4f, 0f);
        public Quaternion startRotation = Quaternion.identity;

        [Header("Materiale Stări Poartă")]
        public Material activeMaterial;
        public Material passedMaterial;
        public Material upcomingMaterial;

        [Header("Parametri Cursă & Adaptivitate (DDA)")]
        public float basePassRadius = 3.2f;
        public float targetSplitTime = 4.0f;
        public float minGateScale = 0.75f;
        public float maxGateScale = 1.30f;
        public float assistTimeout = 8.0f;

        private GameState state = GameState.Menu;
        private int currentGateIndex;
        private float raceTime;
        private float lastGateTime;
        private float adaptiveScale = 1.0f;
        private bool assistAppliedForCurrentGate;
        private string adaptationStatus = "Normal (1.00x)";

        public GameState State => state;
        public int CurrentGateIndex => currentGateIndex;
        public int TotalGates => gates != null ? gates.Length : 0;
        public float RaceTime => raceTime;
        public string AdaptationStatus => adaptationStatus;
        public float DistanceToActiveGate =>
            (drone != null && gates != null && currentGateIndex < gates.Length && gates[currentGateIndex] != null)
                ? Vector3.Distance(drone.transform.position, gates[currentGateIndex].position)
                : 0f;

        void Start()
        {
            ResetRace(GameState.Menu);
        }

        void Update()
        {
            if (state == GameState.Racing)
            {
                UpdateRace();
            }
            if (state != GameState.Menu && Input.GetKeyDown(KeyCode.R))
            {
                StartRace();
            }
        }

        public void StartRace()
        {
            ResetRace(GameState.Racing);
        }

        private void ResetRace(GameState targetState)
        {
            state = targetState;
            adaptiveScale = 1.0f;
            currentGateIndex = 0;
            raceTime = 0f;
            lastGateTime = 0f;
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

        private void UpdateRace()
        {
            raceTime += Time.deltaTime;

            if (drone == null || gates == null || currentGateIndex >= gates.Length)
                return;

            Transform activeGate = gates[currentGateIndex];
            if (activeGate == null) return;

            // Pulsație subtilă pe inelul activ pentru ghidaj vizual
            float pulse = 1.0f + 0.03f * Mathf.Sin(Time.time * 4.0f);
            activeGate.localScale = Vector3.one * (adaptiveScale * pulse);

            // Asistență live dacă jucătorul întârzie peste pragul de timp pe inelul curent
            float elapsedOnGate = raceTime - lastGateTime;
            if (!assistAppliedForCurrentGate && elapsedOnGate > assistTimeout)
            {
                assistAppliedForCurrentGate = true;
                adaptiveScale = Mathf.Min(maxGateScale, adaptiveScale + 0.12f);
                ApplyScaleToRemainingGates(currentGateIndex);
                adaptationStatus = $"Asistat ({adaptiveScale:F2}x)";
            }

            // Detecție trecere prin planul inelului activ curent (coord. locale includ deja scalarea)
            Vector3 localPos = activeGate.InverseTransformPoint(drone.transform.position);
            if (new Vector2(localPos.x, localPos.y).magnitude <= basePassRadius && Mathf.Abs(localPos.z) <= 1.2f)
            {
                OnGatePassed(elapsedOnGate);
            }
        }

        private void OnGatePassed(float splitTime)
        {
            // Restaurăm scara fixă pe inelul tocmai parcurs
            if (gates[currentGateIndex] != null)
                gates[currentGateIndex].localScale = Vector3.one * adaptiveScale;

            // Adaptare dinamică a dimensiunii inelelor rămase (DDA)
            if (splitTime < targetSplitTime)
            {
                adaptiveScale = Mathf.Max(minGateScale, adaptiveScale - 0.08f);
                adaptationStatus = $"Ridicata ({adaptiveScale:F2}x)";
            }
            else if (splitTime > targetSplitTime * 1.4f && !assistAppliedForCurrentGate)
            {
                adaptiveScale = Mathf.Min(maxGateScale, adaptiveScale + 0.12f);
                adaptationStatus = $"Asistata ({adaptiveScale:F2}x)";
            }
            else if (!assistAppliedForCurrentGate)
            {
                adaptationStatus = $"Echilibrata ({adaptiveScale:F2}x)";
            }

            lastGateTime = raceTime;
            assistAppliedForCurrentGate = false;
            currentGateIndex++;

            if (currentGateIndex >= gates.Length)
            {
                state = GameState.Finished;
                if (drone != null) drone.inputEnabled = false;
                RefreshGateVisuals();
                return;
            }

            ApplyScaleToRemainingGates(currentGateIndex);
            RefreshGateVisuals();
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
                Renderer rend = gates[i].GetComponent<Renderer>();
                if (rend == null) continue;

                if (i < currentGateIndex)
                    rend.sharedMaterial = passedMaterial != null ? passedMaterial : rend.sharedMaterial;
                else if (i == currentGateIndex && state != GameState.Finished)
                    rend.sharedMaterial = activeMaterial != null ? activeMaterial : rend.sharedMaterial;
                else
                    rend.sharedMaterial = upcomingMaterial != null ? upcomingMaterial : rend.sharedMaterial;
            }
        }
    }
}
