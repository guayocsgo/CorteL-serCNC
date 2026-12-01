using System;
using CorteLaserCNC.Database;
using CorteLaserCNC.Patterns.Flyweight;
using UnityEngine;

namespace CorteLaserCNC.PhysicsEngine
{
    // Resultado instantáneo del cálculo termodinámico del corte
    [Serializable]
    public struct ThermodynamicEvaluation
    {
        public string Material;
        public float Espesor_mm;
        public float CoeficienteAbsorcion_Eta;
        public float Potencia_W;
        public float Velocidad_mms;
        public string GasTipo;
        public float PresionGas_Bar;
        public float FactorGas;
        public float EnergiaEfectiva_Jmm2;
        public float EnergiaMinFusion_Jmm2;
        public float EnergiaMaxOptima_Jmm2;
        public float AnchoSangria_Kerf_mm;
        public float ZonaAfectadaCalor_HAZ_mm;
        public float TemperaturaEstimada_C;
        public CutResultState Estado;
        public string DiagnosticoTecnico;
    }

    // Calcula la energía de corte láser y controla el haz y las partículas
    public class LaserPhysicsEngine : MonoBehaviour
    {
        [Header("Parámetros Operativos en Tiempo Real (Conectados a HMI Sliders)")]
        [Range(500f, 6000f)] public float CurrentPowerW = 2200f;
        [Range(5f, 150f)] public float CurrentSpeedMms = 42f;
        [Range(1f, 20f)] public float CurrentGasPressureBar = 1.8f;
        public string CurrentGasType = "O2";

        [Header("Especificación de Chapa Activa (Desde Base de Datos)")]
        public MaterialSpecRecord ActiveMaterialSpec;

        [Header("Sistemas Visuales de Partículas y Haz Láser")]
        public LineRenderer LaserBeamRenderer;
        public Light LaserSpotLight;
        public ParticleSystem TopBounceSparksParticles;
        public ParticleSystem BottomPenetrationParticles;
        public ParticleSystem SlagOverburnParticles;

        public ThermodynamicEvaluation LastEvaluation { get; private set; }
        public CutSegmentContext LastSegmentContext { get; private set; }
        public event Action<ThermodynamicEvaluation> OnPhysicsEvaluated;

        private void Start()
        {
            SetLaserEmissionVisuals(false, Vector3.zero, LastEvaluation);
        }

        // Carga los parámetros recomendados de fábrica para la chapa actual
        public void ApplyFactoryPreset(MaterialSpecRecord spec)
        {
            if (spec == null) return;
            ActiveMaterialSpec = spec;
            CurrentPowerW = spec.PotenciaRecomendada_W;
            CurrentSpeedMms = spec.VelocidadRecomendada_mms;
            CurrentGasPressureBar = spec.PresionRecomendada_Bar;
            CurrentGasType = spec.GasRecomendado;
            EvaluateThermodynamics();
        }

        // Evalúa la ecuación termodinámica y determina el estado del corte
        public ThermodynamicEvaluation EvaluateThermodynamics()
        {
            if (ActiveMaterialSpec == null && CNCDatabaseManager.Instance != null)
            {
                var all = CNCDatabaseManager.Instance.GetAllMaterialSpecs();
                if (all.Count > 0) ActiveMaterialSpec = all[4];
            }

            float eta = ActiveMaterialSpec != null ? ActiveMaterialSpec.CoeficienteAbsorcion_Eta : 0.38f;
            float espesor = ActiveMaterialSpec != null ? Mathf.Max(0.1f, ActiveMaterialSpec.Espesor_mm) : 3.2f;
            float eMin = ActiveMaterialSpec != null ? ActiveMaterialSpec.EnergiaMinFusion_Jmm2 : 6.0f;
            float eMax = ActiveMaterialSpec != null ? ActiveMaterialSpec.EnergiaMaxOptima_Jmm2 : 9.8f;
            string matName = ActiveMaterialSpec != null ? ActiveMaterialSpec.Material : "Acero al Carbono SAE 1010";

            // Patrón Flyweight: Obtiene los datos compartidos del material desde el caché
            MaterialThermalFlyweight sharedFlyweight = MaterialFlyweightFactory.GetFlyweight(matName, eta);
            eta = sharedFlyweight.AbsorptionCoefficientEta;

            float velSafe = Mathf.Max(1.0f, CurrentSpeedMms);
            float factorGas = ComputeDynamicGasFactor(CurrentGasType, CurrentGasPressureBar, ActiveMaterialSpec);

            // Patrón Flyweight: Crea el contexto extrínseco del segmento actual
            var segmentCtx = new CutSegmentContext(
                coordXYMm: Vector2.zero,
                thicknessMm: espesor,
                powerW: CurrentPowerW,
                speedMms: velSafe,
                pressureBar: CurrentGasPressureBar,
                gasType: CurrentGasType,
                minFusionEnergy: eMin,
                maxOptimalEnergy: eMax,
                sharedFlyweight: sharedFlyweight);
            LastSegmentContext = segmentCtx;

            float eEfectiva = sharedFlyweight.CalculateEffectiveEnergyJmm2(in segmentCtx, factorGas);

            CutResultState estado;
            float kerfMm;
            float hazMm;
            float tempC;
            string diagnostico;

            bool gasBlowoutFailure = CurrentGasPressureBar < 0.9f;

            if (eEfectiva < eMin)
            {
                estado = CutResultState.SIN_PERFORACION;
                float ratio = Mathf.Clamp01(eEfectiva / Mathf.Max(0.01f, eMin));
                kerfMm = Mathf.Lerp(0.06f, 0.13f, ratio);
                hazMm = 0.05f;
                tempC = Mathf.Lerp(650f, 1380f, ratio);
                diagnostico = "FALLO - SIN PERFORACIÓN: Energía lineal insuficiente para atravesar el espesor. El haz rebota en la superficie.";
            }
            else if (eEfectiva <= eMax && !gasBlowoutFailure)
            {
                estado = CutResultState.CORTE_OPTIMO;
                float optNormalized = Mathf.InverseLerp(eMin, eMax, eEfectiva);
                kerfMm = Mathf.Lerp(0.15f, 0.25f, optNormalized);
                hazMm = Mathf.Lerp(0.08f, 0.18f, optNormalized);
                tempC = Mathf.Lerp(1580f, 1950f, optNormalized);
                diagnostico = "CORTE LIMPIO ÓPTIMO: Fusión completa y barrido laminar de sangría (Kerf 0.15-0.25 mm sin escoria).";
            }
            else
            {
                estado = CutResultState.SOBREQUEMADO_ESCORIA;
                float overRatio = Mathf.Clamp01((eEfectiva - eMax) / Mathf.Max(1f, eMax));
                kerfMm = Mathf.Lerp(0.32f, 0.68f, overRatio);
                hazMm = Mathf.Lerp(0.45f, 1.40f, overRatio);
                tempC = Mathf.Lerp(2150f, 3100f, overRatio);
                diagnostico = "ALERTA - SOBREQUEMADO / ESCORIA: Exceso térmico severo. Ensanchamiento de sangría, rebaba adherida y amplia zona HAZ.";
            }

            LastEvaluation = new ThermodynamicEvaluation
            {
                Material = matName,
                Espesor_mm = espesor,
                CoeficienteAbsorcion_Eta = eta,
                Potencia_W = CurrentPowerW,
                Velocidad_mms = CurrentSpeedMms,
                GasTipo = CurrentGasType,
                PresionGas_Bar = CurrentGasPressureBar,
                FactorGas = factorGas,
                EnergiaEfectiva_Jmm2 = eEfectiva,
                EnergiaMinFusion_Jmm2 = eMin,
                EnergiaMaxOptima_Jmm2 = eMax,
                AnchoSangria_Kerf_mm = kerfMm,
                ZonaAfectadaCalor_HAZ_mm = hazMm,
                TemperaturaEstimada_C = tempC,
                Estado = estado,
                DiagnosticoTecnico = diagnostico
            };

            OnPhysicsEvaluated?.Invoke(LastEvaluation);
            return LastEvaluation;
        }

        // Calcula el multiplicador térmico según el tipo y presión del gas
        private float ComputeDynamicGasFactor(string gasType, float pressureBar, MaterialSpecRecord spec)
        {
            float baseFactor = CNCDatabaseManager.ComputeNominalGasFactor(gasType, pressureBar);

            if (spec != null && !string.Equals(gasType, spec.GasRecomendado, StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(gasType, "O2", StringComparison.OrdinalIgnoreCase))
                    baseFactor *= 1.18f;
                else
                    baseFactor *= 0.85f;
            }

            return baseFactor;
        }

        // Actualiza la posición del rayo láser desde la boquilla hasta la chapa
        public void UpdateLaserAndParticles(bool isLaserCutting, Vector3 nozzleTipWorldPos, Vector3 sheetHitWorldPos, ThermodynamicEvaluation eval)
        {
            SetLaserEmissionVisuals(isLaserCutting, sheetHitWorldPos, eval);

            if (LaserBeamRenderer != null && isLaserCutting)
            {
                LaserBeamRenderer.useWorldSpace = true;
                LaserBeamRenderer.positionCount = 2;
                LaserBeamRenderer.SetPosition(0, nozzleTipWorldPos);
                LaserBeamRenderer.SetPosition(1, sheetHitWorldPos);
            }
        }

        // Controla el color del láser, la luz puntual y el sistema de chispas activo
        public void SetLaserEmissionVisuals(bool active, Vector3 hitWorldPos, ThermodynamicEvaluation eval)
        {
            if (LaserBeamRenderer != null)
            {
                LaserBeamRenderer.enabled = active;
                if (active)
                {
                    Color beamColor = eval.Estado switch
                    {
                        CutResultState.SIN_PERFORACION => new Color(1.0f, 0.75f, 0.25f, 0.9f),
                        CutResultState.CORTE_OPTIMO => new Color(0.16f, 0.82f, 0.18f, 0.98f),
                        _ => new Color(1.0f, 0.22f, 0.1f, 1.0f)
                    };
                    LaserBeamRenderer.startColor = beamColor;
                    LaserBeamRenderer.endColor = Color.white;
                }
            }

            if (LaserSpotLight != null)
            {
                LaserSpotLight.enabled = active;
                if (active)
                {
                    LaserSpotLight.transform.position = hitWorldPos + Vector3.up * 0.06f;
                    LaserSpotLight.color = eval.Estado switch
                    {
                        CutResultState.SIN_PERFORACION => new Color(1f, 0.65f, 0.2f),
                        CutResultState.CORTE_OPTIMO => new Color(0.16f, 0.85f, 0.35f),
                        _ => new Color(1f, 0.2f, 0.05f)
                    };
                    LaserSpotLight.intensity = eval.Estado == CutResultState.SOBREQUEMADO_ESCORIA ? 5.5f : 3.2f;
                }
            }

            if (!active)
            {
                StopParticleSystemIfPlaying(TopBounceSparksParticles);
                StopParticleSystemIfPlaying(BottomPenetrationParticles);
                StopParticleSystemIfPlaying(SlagOverburnParticles);
                return;
            }

            if (TopBounceSparksParticles != null)
                TopBounceSparksParticles.transform.position = hitWorldPos + Vector3.up * 0.008f;
            if (BottomPenetrationParticles != null)
                BottomPenetrationParticles.transform.position = hitWorldPos + Vector3.down * 0.025f;
            if (SlagOverburnParticles != null)
                SlagOverburnParticles.transform.position = hitWorldPos + Vector3.up * 0.01f;

            switch (eval.Estado)
            {
                case CutResultState.SIN_PERFORACION:
                    PlayParticleSystemIfStopped(TopBounceSparksParticles);
                    StopParticleSystemIfPlaying(BottomPenetrationParticles);
                    StopParticleSystemIfPlaying(SlagOverburnParticles);
                    break;

                case CutResultState.CORTE_OPTIMO:
                    StopParticleSystemIfPlaying(TopBounceSparksParticles);
                    PlayParticleSystemIfStopped(BottomPenetrationParticles);
                    StopParticleSystemIfPlaying(SlagOverburnParticles);
                    break;

                case CutResultState.SOBREQUEMADO_ESCORIA:
                    StopParticleSystemIfPlaying(TopBounceSparksParticles);
                    PlayParticleSystemIfStopped(BottomPenetrationParticles);
                    PlayParticleSystemIfStopped(SlagOverburnParticles);
                    break;
            }
        }

        private static void PlayParticleSystemIfStopped(ParticleSystem ps)
        {
            if (ps != null && !ps.isPlaying) ps.Play();
        }

        private static void StopParticleSystemIfPlaying(ParticleSystem ps)
        {
            if (ps != null && ps.isPlaying) ps.Stop();
        }
    }
}
