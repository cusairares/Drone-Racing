using UnityEngine;

namespace DroneRacing
{
    /// <summary>
    /// Audio Liftoff pe 6 straturi: pereche stereo motoare stânga/dreapta din mixerul Betaflight,
    /// armonică brushless 6S la turație mare, flux de aer aerodinamic, vibrație propwash,
    /// muzică discretă și efecte BLHeli32 / countdown / poartă / impact.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class DroneAudio : MonoBehaviour
    {
        [Header("Clipuri Audio")]
        public AudioClip motorLoopClip;
        public AudioClip musicClip;
        [Range(0f, 1f)] public float musicVolume = 0.13f;

        [Header("Parametri Acustici Motoare")]
        public float minPitch = 0.72f;
        public float maxPitch = 2.15f;
        public float boostPitch = 2.48f;
        public float minCutoffHz = 950f;
        public float maxCutoffHz = 15500f;

        private DroneController droneController;
        private AudioSource motorLeft;
        private AudioSource motorRight;
        private AudioLowPassFilter lpfLeft;
        private AudioLowPassFilter lpfRight;

        private AudioSource harmonicSource;
        private AudioSource windSource;
        private AudioLowPassFilter windLpf;
        private AudioSource musicSource;
        private AudioSource sfxSource;

        private AudioClip armChimeClip;
        private AudioClip countdownBeepClip;
        private AudioClip countdownGoClip;
        private AudioClip gatePassClip;
        private AudioClip lapCompleteClip;
        private AudioClip raceFinishClip;
        private AudioClip crashClip;
        private bool isMuted;

        public bool IsMuted => isMuted;

        void Start()
        {
            droneController = GetComponent<DroneController>();

            motorLeft = GetComponent<AudioSource>();
            ConfigureMotorSource(motorLeft, motorLoopClip, -0.35f, out lpfLeft);
            motorRight = CreateChildSource("MotorRightSource", motorLoopClip, true, 0.08f, +0.35f);
            lpfRight = SetupLowPass(motorRight.gameObject, minCutoffHz, 1.15f);

            AudioClip whineClip = BuildHarmonicWhineClip();
            harmonicSource = CreateChildSource("HarmonicWhineSource", whineClip, true, 0f, 0f);

            AudioClip windClip = BuildWindNoiseClip();
            windSource = CreateChildSource("WindSource", windClip, true, 0f, 0f);
            windLpf = SetupLowPass(windSource.gameObject, 400f, 0.9f);

            musicSource = CreateChildSource("MusicSource", musicClip, true, musicVolume, 0f);
            sfxSource = CreateChildSource("SfxSource", null, false, 0.50f, 0f);

            armChimeClip = BuildChimeClip(new float[] { 587.33f, 740.0f, 880.0f, 0f, 740.0f, 1174.66f }, 0.54f, 0.45f);
            countdownBeepClip = BuildChimeClip(new float[] { 660f }, 0.14f, 0.48f);
            countdownGoClip = BuildChimeClip(new float[] { 1318.5f, 1567.98f }, 0.28f, 0.55f);
            gatePassClip = BuildChimeClip(new float[] { 987.77f, 1480f }, 0.14f, 0.44f);
            lapCompleteClip = BuildChimeClip(new float[] { 783.99f, 987.77f, 1318.5f }, 0.34f, 0.52f);
            raceFinishClip = BuildChimeClip(new float[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.48f, 0.55f);
            crashClip = BuildCrashClip(0.32f);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                isMuted = !isMuted;
                ApplyMuteState();
            }

            if (droneController == null) return;

            float smooth = 1f - Mathf.Exp(-12f * Time.deltaTime);
            float propwash = droneController.PropwashIntensity;
            float accelKick = droneController.AccelerationKick;
            float flutter = propwash * 0.14f * Mathf.Sin(Time.time * 32f);

            float leftRpm = (droneController.GetMotorRpmNorm(0) + droneController.GetMotorRpmNorm(2)) * 0.5f;
            float rightRpm = (droneController.GetMotorRpmNorm(1) + droneController.GetMotorRpmNorm(3)) * 0.5f;

            UpdateMotorChannel(motorLeft, lpfLeft, leftRpm, 0.985f, flutter, accelKick, smooth);
            UpdateMotorChannel(motorRight, lpfRight, rightRpm, 1.015f, -flutter, accelKick, smooth);

            float thrNorm = Mathf.Clamp01(droneController.ThrottlePercent / 100f);
            if (harmonicSource != null)
            {
                float whineGain = droneController.inputEnabled
                    ? Mathf.SmoothStep(0.30f, 1f, thrNorm) * (0.14f + accelKick * 0.10f)
                    : 0f;
                float whinePitch = Mathf.Lerp(0.85f, droneController.IsBoosting ? 2.4f : 2.0f, thrNorm)
                    + accelKick * 0.22f + flutter * 0.5f;
                harmonicSource.volume = Mathf.Lerp(harmonicSource.volume, whineGain, smooth);
                harmonicSource.pitch = Mathf.Lerp(harmonicSource.pitch, whinePitch, smooth);
            }

            if (windSource != null && windLpf != null)
            {
                float speedNorm = droneController.CurrentSpeedNormalized;
                float windVol = droneController.inputEnabled
                    ? speedNorm * speedNorm * 0.32f + accelKick * 0.08f
                    : speedNorm * speedNorm * 0.24f;
                float windCutoff = Mathf.Lerp(350f, 5800f, Mathf.Clamp01(speedNorm + accelKick * 0.25f));
                windSource.volume = Mathf.Lerp(windSource.volume, windVol, smooth);
                windLpf.cutoffFrequency = Mathf.Lerp(windLpf.cutoffFrequency, windCutoff, smooth);
            }

            if (musicSource != null)
            {
                float targetMusic = droneController.inputEnabled ? musicVolume * 0.72f : musicVolume;
                musicSource.volume = Mathf.Lerp(musicSource.volume, targetMusic, smooth);
            }
        }

        public void PlayArmChime()       => PlayOneShotSafe(armChimeClip, 0.85f);
        public void PlayCountdownBeep(bool isGo) => PlayOneShotSafe(isGo ? countdownGoClip : countdownBeepClip, isGo ? 0.95f : 0.78f);
        public void PlayGatePass()       => PlayOneShotSafe(gatePassClip, 0.85f);
        public void PlayLapComplete()    => PlayOneShotSafe(lapCompleteClip, 0.95f);
        public void PlayRaceFinish()     => PlayOneShotSafe(raceFinishClip, 1.0f);

        public void PlayCrash(float intensity)
        {
            float vol = Mathf.Clamp(intensity * 0.95f, 0.2f, 1.0f);
            PlayOneShotSafe(crashClip, vol);
        }

        private void PlayOneShotSafe(AudioClip clip, float volumeScale)
        {
            if (!isMuted && sfxSource != null && clip != null)
                sfxSource.PlayOneShot(clip, volumeScale);
        }

        private void UpdateMotorChannel(AudioSource src, AudioLowPassFilter lpf, float rpmNorm, float detune, float wobble, float accelKick, float smooth)
        {
            if (src == null) return;
            bool active = droneController.inputEnabled;
            float peak = droneController.IsBoosting ? boostPitch : maxPitch;

            float targetPitch = active
                ? Mathf.Lerp(minPitch, peak, Mathf.Clamp01(rpmNorm)) * detune + wobble + 0.26f * accelKick
                : minPitch * 0.78f * detune;
            float targetVol = active
                ? Mathf.Lerp(0.22f, droneController.IsBoosting ? 0.68f : 0.54f, Mathf.Clamp01(rpmNorm + accelKick * 0.25f))
                : 0.08f;
            float targetCutoff = active
                ? Mathf.Lerp(minCutoffHz, maxCutoffHz, droneController.IsBoosting ? 1f : Mathf.Clamp01(Mathf.Pow(rpmNorm, 0.68f) + accelKick * 0.25f))
                : minCutoffHz;

            src.pitch = Mathf.Lerp(src.pitch, Mathf.Max(0.4f, targetPitch), smooth);
            src.volume = Mathf.Lerp(src.volume, targetVol, smooth);
            if (lpf != null)
            {
                lpf.cutoffFrequency = Mathf.Lerp(lpf.cutoffFrequency, targetCutoff, smooth);
            }
        }

        private void ApplyMuteState()
        {
            if (motorLeft != null) motorLeft.mute = isMuted;
            if (motorRight != null) motorRight.mute = isMuted;
            if (harmonicSource != null) harmonicSource.mute = isMuted;
            if (windSource != null) windSource.mute = isMuted;
            if (musicSource != null) musicSource.mute = isMuted;
            if (sfxSource != null) sfxSource.mute = isMuted;
        }

        private AudioSource CreateChildSource(string objName, AudioClip clip, bool loop, float volume, float pan)
        {
            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(transform, false);
            AudioSource src = obj.AddComponent<AudioSource>();
            src.loop = loop;
            src.spatialBlend = 0f;
            src.panStereo = pan;
            src.volume = volume;
            src.playOnAwake = false;
            if (clip != null)
            {
                src.clip = clip;
                if (loop) src.Play();
            }
            return src;
        }

        private void ConfigureMotorSource(AudioSource src, AudioClip clip, float pan, out AudioLowPassFilter lpf)
        {
            src.loop = true;
            src.spatialBlend = 0f;
            src.panStereo = pan;
            src.playOnAwake = false;
            src.volume = 0.08f;
            src.pitch = minPitch;
            lpf = SetupLowPass(src.gameObject, minCutoffHz, 1.15f);
            if (clip != null)
            {
                src.clip = clip;
                src.Play();
            }
        }

        private static AudioLowPassFilter SetupLowPass(GameObject target, float cutoff, float q)
        {
            AudioLowPassFilter lpf = target.GetComponent<AudioLowPassFilter>();
            if (lpf == null) lpf = target.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = cutoff;
            lpf.lowpassResonanceQ = q;
            return lpf;
        }

        private static AudioClip BuildHarmonicWhineClip()
        {
            const int sr = 44100;
            float[] samples = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (float)i / sr;
                float s = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * 1040f * t) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * 1560f * t) * 0.15f;
                samples[i] = s * 0.35f;
            }
            AudioClip clip = AudioClip.Create("BrushlessWhineLoop", sr, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildWindNoiseClip()
        {
            const int sr = 44100;
            const int len = sr * 2;
            const int fadeLen = 4096;
            float[] raw = new float[len];
            System.Random rng = new System.Random(42);
            float b0 = 0f, b1 = 0f, b2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                b0 = 0.997f * b0 + white * 0.029f;
                b1 = 0.985f * b1 + white * 0.032f;
                b2 = 0.950f * b2 + white * 0.048f;
                raw[i] = Mathf.Clamp((b0 + b1 + b2) * 1.4f, -1f, 1f);
            }

            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                samples[i] = raw[i];
                if (i < fadeLen)
                {
                    float alpha = (float)i / fadeLen;
                    samples[i] = Mathf.Lerp(raw[len - fadeLen + i], raw[i], alpha);
                }
            }

            AudioClip clip = AudioClip.Create("WindNoiseLoop", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildChimeClip(float[] notes, float durationSec, float amp)
        {
            const int sr = 44100;
            int totalSamples = Mathf.Max(1, Mathf.RoundToInt(sr * durationSec));
            float[] samples = new float[totalSamples];
            int noteLen = Mathf.Max(1, totalSamples / notes.Length);

            for (int i = 0; i < totalSamples; i++)
            {
                int noteIdx = Mathf.Min(i / noteLen, notes.Length - 1);
                float freq = notes[noteIdx];
                if (freq <= 1f) continue;

                float localT = (float)(i % noteLen) / noteLen;
                float env = Mathf.Sin(Mathf.Min(localT * 8f, 1f) * Mathf.PI * 0.5f) * Mathf.Exp(-localT * 3.8f);
                float t = (float)i / sr;
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }

            AudioClip clip = AudioClip.Create("ProceduralChime", totalSamples, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildCrashClip(float durationSec)
        {
            const int sr = 44100;
            int totalSamples = Mathf.Max(1, Mathf.RoundToInt(sr * durationSec));
            float[] samples = new float[totalSamples];
            System.Random rng = new System.Random(1337);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float norm = (float)i / totalSamples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.18f);
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 48f, norm) * ((float)i / sr));
                float env = Mathf.Exp(-norm * 9.5f);
                samples[i] = (lp * 0.65f + punch * 0.45f) * env;
            }

            AudioClip clip = AudioClip.Create("CrashImpact", totalSamples, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
