using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Afișează meniul de start, HUD-ul live și ecranul de finalizare citind starea din RaceManager.
    /// </summary>
    public class RaceHUD : MonoBehaviour
    {
        public RaceManager raceManager;

        private GUIStyle titleStyle;
        private GUIStyle hudStyle;
        private GUIStyle buttonStyle;

        void Start()
        {
            if (raceManager == null)
            {
                raceManager = GetComponent<RaceManager>();
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(0.2f, 0.9f, 1.0f);

            hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            hudStyle.normal.textColor = Color.white;

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
        }

        void OnGUI()
        {
            if (raceManager == null) return;
            EnsureStyles();

            if (raceManager.State == RaceManager.GameState.Menu)
            {
                float w = 440f, h = 250f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), "");
                GUI.Label(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 18f, w, 45f), "DRONE RACING 3D", titleStyle);
                GUI.Label(new Rect((Screen.width - w) * 0.5f + 25f, (Screen.height - h) * 0.5f + 72f, w - 50f, 95f),
                    "Controale: W/S (Inainte/Inapoi), A/D (Viraj), Q/E (Strafe), Space/Shift (Altitudine), R (Restart).\nTreci prin toate inelele iluminate Cyan. Dificultatea se adapteaza dinamic!",
                    hudStyle);

                if (GUI.Button(new Rect(Screen.width * 0.5f - 100f, (Screen.height - h) * 0.5f + 182f, 200f, 45f), "Start Race", buttonStyle))
                {
                    raceManager.StartRace();
                }
            }
            else if (raceManager.State == RaceManager.GameState.Racing)
            {
                GUI.Box(new Rect(15f, 15f, 320f, 115f), "");
                GUI.Label(new Rect(28f, 24f, 295f, 26f), $"Timp: {raceManager.RaceTime:F2} s", hudStyle);
                GUI.Label(new Rect(28f, 50f, 295f, 26f), $"Inel: {Mathf.Min(raceManager.CurrentGateIndex + 1, raceManager.TotalGates)} / {raceManager.TotalGates}", hudStyle);
                GUI.Label(new Rect(28f, 76f, 295f, 26f), $"Distanta inel: {raceManager.DistanceToActiveGate:F1} m", hudStyle);
                GUI.Label(new Rect(28f, 102f, 295f, 26f), $"Dificultate: {raceManager.AdaptationStatus}", hudStyle);
            }
            else if (raceManager.State == RaceManager.GameState.Finished)
            {
                float w = 420f, h = 230f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), "");
                GUI.Label(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 18f, w, 45f), "CURSA FINALIZATA!", titleStyle);
                GUI.Label(new Rect((Screen.width - w) * 0.5f + 35f, (Screen.height - h) * 0.5f + 72f, w - 70f, 78f),
                    $"Timp final: {raceManager.RaceTime:F2} s\nDificultate finala: {raceManager.AdaptationStatus}\nApasa [R] sau butonul de mai jos pentru restart.",
                    hudStyle);

                if (GUI.Button(new Rect(Screen.width * 0.5f - 100f, (Screen.height - h) * 0.5f + 165f, 200f, 42f), "Restart", buttonStyle))
                {
                    raceManager.StartRace();
                }
            }
        }
    }
}
