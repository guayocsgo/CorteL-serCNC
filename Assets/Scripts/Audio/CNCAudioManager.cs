using CorteLaserCNC.Database;
using CorteLaserCNC.Machine;
using CorteLaserCNC.PhysicsEngine;
using UnityEngine;

namespace CorteLaserCNC.Audio
{
    // Gestiona el audio industrial de ambiente, servomotores, corte láser e interfaz
    public class CNCAudioManager : MonoBehaviour
    {
        public static CNCAudioManager Instance { get; private set; }

        private const string PrefMasterVol = "Viore_Audio_MasterVol";
        private const string PrefLaserVol = "Viore_Audio_LaserVol";
        private const string PrefAmbientVol = "Viore_Audio_AmbientVol";
        private const string PrefMuted = "Viore_Audio_Muted";

        [Header("Clips de Audio Opcionales (Si están vacíos se sintetizan automáticamente)")]
        [SerializeField] private AudioClip factoryAmbientClip;
        [SerializeField] private AudioClip servoMotorLoopClip;
        [SerializeField] private AudioClip laserCuttingLoopClip;
        [SerializeField] private AudioClip uiButtonClickClip;

        [Header("Fuentes de Audio Dedicadas")]
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioSource servoMotorSource;
        [SerializeField] private AudioSource laserCutSource;
        [SerializeField] private AudioSource uiSfxSource;

        [Header("Referencias del Simulador")]
        public CNCKinematicsController KinematicsController;
        public LaserPhysicsEngine PhysicsEngine;

        [Range(0f, 1f)] public float MasterVolume = 0.85f;
        [Range(0f, 1f)] public float LaserAndMotorsVolume = 0.80f;
        [Range(0f, 1f)] public float AmbientFactoryVolume = 0.45f;
        public bool IsMuted = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadVolumePreferences();
            EnsureAudioSourcesAndClips();
            ApplyVolumesToSources();
        }

        private void Start()
        {
            if (ambientSource != null && !ambientSource.isPlaying)
            {
                ambientSource.Play();
            }
        }

        // Carga las preferencias de volumen guardadas en PlayerPrefs
        private void LoadVolumePreferences()
        {
            MasterVolume = PlayerPrefs.GetFloat(PrefMasterVol, 0.85f);
            LaserAndMotorsVolume = PlayerPrefs.GetFloat(PrefLaserVol, 0.80f);
            AmbientFactoryVolume = PlayerPrefs.GetFloat(PrefAmbientVol, 0.45f);
            IsMuted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
        }

        // Guarda la configuración actual de volumen y actualiza las fuentes de audio
        public void SaveVolumePreferences()
        {
            PlayerPrefs.SetFloat(PrefMasterVol, MasterVolume);
            PlayerPrefs.SetFloat(PrefLaserVol, LaserAndMotorsVolume);
            PlayerPrefs.SetFloat(PrefAmbientVol, AmbientFactoryVolume);
            PlayerPrefs.SetInt(PrefMuted, IsMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyVolumesToSources();
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            SaveVolumePreferences();
        }

        public void SetLaserAndMotorsVolume(float value)
        {
            LaserAndMotorsVolume = Mathf.Clamp01(value);
            SaveVolumePreferences();
        }

        public void SetAmbientFactoryVolume(float value)
        {
            AmbientFactoryVolume = Mathf.Clamp01(value);
            SaveVolumePreferences();
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            SaveVolumePreferences();
        }

        // Reproduce el sonido de clic al presionar un botón de la interfaz
        public void PlayUIClick()
        {
            if (IsMuted || uiSfxSource == null || uiButtonClickClip == null) return;
            uiSfxSource.volume = MasterVolume * 0.65f;
            uiSfxSource.PlayOneShot(uiButtonClickClip);
        }

        // Aplica los niveles de volumen y silencio a cada AudioSource
        private void ApplyVolumesToSources()
        {
            float master = IsMuted ? 0f : MasterVolume;
            if (ambientSource != null)
            {
                ambientSource.volume = master * AmbientFactoryVolume * 0.55f;
                ambientSource.mute = IsMuted;
            }
            if (servoMotorSource != null)
            {
                servoMotorSource.mute = IsMuted;
            }
            if (laserCutSource != null)
            {
                laserCutSource.mute = IsMuted;
            }
            if (uiSfxSource != null)
            {
                uiSfxSource.mute = IsMuted;
            }
        }

        // Modula en tiempo real el tono de los servomotores y del corte láser
        private void Update()
        {
            if (KinematicsController == null) return;

            float master = IsMuted ? 0f : MasterVolume;
            bool machineMoving = KinematicsController.IsRunning && !KinematicsController.IsPaused;
            var currentSeg = KinematicsController.CurrentSegment;
            bool isLaserActive = machineMoving && currentSeg != null && currentSeg.IsLaserOn;

            if (servoMotorSource != null)
            {
                if (machineMoving)
                {
                    if (!servoMotorSource.isPlaying) servoMotorSource.Play();

                    float activeSpeed = isLaserActive
                        ? (PhysicsEngine != null ? PhysicsEngine.CurrentSpeedMms : 45f)
                        : KinematicsController.RapidTraverseSpeedMms;

                    float targetPitch = Mathf.Lerp(0.75f, 1.65f, Mathf.InverseLerp(5f, 190f, activeSpeed));
                    servoMotorSource.pitch = Mathf.Lerp(servoMotorSource.pitch, targetPitch, Time.deltaTime * 10f);
                    servoMotorSource.volume = master * LaserAndMotorsVolume * 0.38f;
                }
                else
                {
                    if (servoMotorSource.isPlaying) servoMotorSource.Stop();
                }
            }

            if (laserCutSource != null)
            {
                if (isLaserActive)
                {
                    if (!laserCutSource.isPlaying) laserCutSource.Play();

                    CutResultState state = PhysicsEngine != null
                        ? PhysicsEngine.LastEvaluation.Estado
                        : CutResultState.CORTE_OPTIMO;

                    float pressureBar = PhysicsEngine != null ? PhysicsEngine.CurrentGasPressureBar : 3f;
                    float pressureBoost = Mathf.Lerp(0.85f, 1.15f, Mathf.InverseLerp(1f, 20f, pressureBar));

                    switch (state)
                    {
                        case CutResultState.CORTE_OPTIMO:
                            laserCutSource.pitch = Mathf.Lerp(laserCutSource.pitch, 1.02f * pressureBoost, Time.deltaTime * 12f);
                            laserCutSource.volume = master * LaserAndMotorsVolume * 0.72f;
                            break;

                        case CutResultState.SIN_PERFORACION:
                            float jitter = Mathf.Sin(Time.time * 48f) * 0.14f;
                            laserCutSource.pitch = Mathf.Lerp(laserCutSource.pitch, 1.42f + jitter, Time.deltaTime * 15f);
                            laserCutSource.volume = master * LaserAndMotorsVolume * 0.65f;
                            break;

                        case CutResultState.SOBREQUEMADO_ESCORIA:
                            float rumble = Mathf.Sin(Time.time * 24f) * 0.08f;
                            laserCutSource.pitch = Mathf.Lerp(laserCutSource.pitch, 0.68f + rumble, Time.deltaTime * 12f);
                            laserCutSource.volume = master * LaserAndMotorsVolume * 0.90f;
                            break;
                    }
                }
                else
                {
                    if (laserCutSource.isPlaying) laserCutSource.Stop();
                }
            }
        }

        // Crea las fuentes de audio y sintetiza los clips si no están asignados
        private void EnsureAudioSourcesAndClips()
        {
            if (ambientSource == null)
            {
                ambientSource = CreateChildAudioSource("AudioSource_Ambiente_Fabrica", loop: true);
            }
            if (servoMotorSource == null)
            {
                servoMotorSource = CreateChildAudioSource("AudioSource_Servomotores_CNC", loop: true);
            }
            if (laserCutSource == null)
            {
                laserCutSource = CreateChildAudioSource("AudioSource_Corte_Laser_Gas", loop: true);
            }
            if (uiSfxSource == null)
            {
                uiSfxSource = CreateChildAudioSource("AudioSource_UI_HMI", loop: false);
            }

            if (factoryAmbientClip == null)
                factoryAmbientClip = SynthesizeFactoryAmbientClip();
            if (servoMotorLoopClip == null)
                servoMotorLoopClip = SynthesizeServoMotorClip();
            if (laserCuttingLoopClip == null)
                laserCuttingLoopClip = SynthesizeLaserCuttingClip();
            if (uiButtonClickClip == null)
                uiButtonClickClip = SynthesizeUIClickClip();

            ambientSource.clip = factoryAmbientClip;
            servoMotorSource.clip = servoMotorLoopClip;
            laserCutSource.clip = laserCuttingLoopClip;
        }

        private AudioSource CreateChildAudioSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        // Sintetiza el sonido ambiente de ventilación y turbinas de fábrica
        private static AudioClip SynthesizeFactoryAmbientClip()
        {
            int sampleRate = 22050;
            int lengthSamples = sampleRate * 4;
            float[] data = new float[lengthSamples];

            float lowPassState = 0f;
            System.Random rng = new System.Random(1010);

            for (int i = 0; i < lengthSamples; i++)
            {
                float t = i / (float)sampleRate;
                float hum = Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.18f
                          + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.12f
                          + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.06f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lowPassState = lowPassState * 0.94f + white * 0.06f;

                data[i] = Mathf.Clamp((hum + lowPassState * 0.35f) * 0.5f, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("Viore_Factory_Ambient_Synth", lengthSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Sintetiza el sonido de los servomotores CNC en movimiento
        private static AudioClip SynthesizeServoMotorClip()
        {
            int sampleRate = 22050;
            int lengthSamples = sampleRate * 2;
            float[] data = new float[lengthSamples];

            for (int i = 0; i < lengthSamples; i++)
            {
                float t = i / (float)sampleRate;
                float s1 = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.25f;
                float s2 = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.18f;
                float s3 = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.10f;
                float pulse = Mathf.Sin(2f * Mathf.PI * 18f * t) * 0.15f + 0.85f;
                data[i] = (s1 + s2 + s3) * pulse * 0.55f;
            }

            AudioClip clip = AudioClip.Create("Viore_Servo_Motors_Synth", lengthSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Sintetiza el sonido del haz láser y el soplido del gas a presión
        private static AudioClip SynthesizeLaserCuttingClip()
        {
            int sampleRate = 22050;
            int lengthSamples = sampleRate * 2;
            float[] data = new float[lengthSamples];
            System.Random rng = new System.Random(304);

            float prev = 0f;
            for (int i = 0; i < lengthSamples; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float highFreq = noise - prev * 0.55f;
                prev = noise;

                float plasmaCarrier = Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.18f
                                    + Mathf.Sin(2f * Mathf.PI * 2900f * t) * 0.10f;
                float crackleEnv = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 37f * t);

                data[i] = Mathf.Clamp((highFreq * 0.38f + plasmaCarrier) * crackleEnv * 0.65f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Viore_Laser_Plasma_Gas_Synth", lengthSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Sintetiza el tono breve de clic para los botones de la interfaz
        private static AudioClip SynthesizeUIClickClip()
        {
            int sampleRate = 22050;
            int lengthSamples = Mathf.RoundToInt(sampleRate * 0.045f);
            float[] data = new float[lengthSamples];

            for (int i = 0; i < lengthSamples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 85f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1250f * t) * env * 0.6f;
            }

            AudioClip clip = AudioClip.Create("Viore_HMI_Click_Synth", lengthSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
