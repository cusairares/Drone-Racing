# Setup Rapid Unity — Drone Racing 3D

## Import & Pornire în 3 Pași
1. Creează în Unity Hub un proiect nou **3D (Core)** (sau **3D URP**).
2. Copiază întregul folder `Assets/` din `UnityProject/` peste folderul `Assets/` al proiectului Unity creat (include scripturile C#, scriptul de Editor și modelul 3D `Assets/Models/Drone/drone.fbx`).
3. În Unity, din bara de sus, apasă **`Drone Racing -> Setup Complete Game`** și apoi apasă **Play** (`▶`).

## Controale în Joc
* **Start / Restart:** Click pe `Start Race` (sau tasta `R` la final).
* **Zbor:** `W / S` (Înainte/Înapoi), `A / D` (Viraj), `Q / E` (Strafe lateral), `Space / Shift` (Urcare/Coborâre).

## Dacă Unity Hub are erori de instalare pe Windows
1. **Spațiu / Permisiuni:** Asigură-te că ai minim 10 GB liberi pe partiție și pornește Unity Hub cu **Run as Administrator**.
2. **Instalare curată prin terminal:** Rulează `winget install Unity.UnityHub` în PowerShell, apoi descarcă doar **Unity Editor** (fără module Android/iOS/WebGL — debifează-le la instalare pentru a reduce dimensiunea la ~3 GB).
3. **Alternativă rapidă:** Poți copia folderul `UnityProject/Assets/` pe un stick USB și să rulezi direct pe calculatorul din laboratorul de la facultate (unde Unity este deja instalat).
