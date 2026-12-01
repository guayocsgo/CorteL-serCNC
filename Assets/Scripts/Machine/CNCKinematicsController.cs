using System;
using System.Collections.Generic;
using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Database;
using CorteLaserCNC.PhysicsEngine;
using UnityEngine;

namespace CorteLaserCNC.Machine
{
    // Controla el movimiento cinemático de los ejes X, Y y la boquilla láser
    public class CNCKinematicsController : MonoBehaviour
    {
        [Header("Jerarquía Mecánica de la Máquina CNC")]
        public Transform Puente_EjeX;
        public Transform Cabezal_EjeY;
        public Transform Boquilla_LaserTip;

        [Header("Módulos Conectados")]
        public CNCShapeGenerator ShapeGenerator;
        public LaserPhysicsEngine PhysicsEngine;
        public SheetMetalTexturePainter SheetPainter;

        [Header("Previsualización 3D de Traslados Rápidos G00")]
        public LineRenderer G00RapidPreviewRenderer;

        [Header("Velocidades y Escala de Simulación")]
        public float RapidTraverseSpeedMms = 190f;
        [Range(0.5f, 5f)] public float SimulationTimeScale = 1.5f;

        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        public int CurrentSegmentIndex { get; private set; }
        public float ProgramProgress01 { get; private set; }
        public float ElapsedCutTimeSec { get; private set; }
        public Vector2 CurrentHeadPositionMm { get; private set; }
        public CNCPathSegment CurrentSegment { get; private set; }
        public string ActiveGeometrySummary { get; private set; } = "Chapa Perforada Multipunto (260x180 mm)";
        public string ActiveFullGCode { get; private set; } = string.Empty;

        private List<CNCPathSegment> _programSegments = new List<CNCPathSegment>();
        private float _segmentDistanceTraveledMm;
        private float _totalProgramLengthMm;
        private float _accumulatedDistanceMm;
        private float _baseBridgeY;
        private float _baseHeadY;
        private bool _baseYInitialized;

        private int _optimalStepsCount;
        private int _noPierceStepsCount;
        private int _overburnStepsCount;
        private CutResultState _lastLoggedLiveState;
        private float _lastLiveLogTimestamp;

        public event Action<CNCPathSegment, float> OnTelemetryTick;
        public event Action<CutTrialRecord> OnCycleCompleted;

        // Guarda las alturas iniciales del puente y del cabezal
        private void EnsureBaseHeightsInitialized()
        {
            if (_baseYInitialized) return;
            if (Puente_EjeX != null) _baseBridgeY = Puente_EjeX.position.y;
            if (Cabezal_EjeY != null) _baseHeadY = Cabezal_EjeY.position.y;
            _baseYInitialized = true;
        }

        private void Start()
        {
            EnsureBaseHeightsInitialized();
            if (ShapeGenerator != null)
            {
                CurrentHeadPositionMm = ShapeGenerator.HomePositionMm;
                MoveMechanicsToMm(CurrentHeadPositionMm, isCutting: false, out _, out _);
            }
        }

        // Genera la trayectoria CAD/CAM y muestra su vista previa sobre la chapa
        public void LoadAndPreviewProgram(CADGeometryParameters cadParams)
        {
            EnsureBaseHeightsInitialized();
            StopMachining(resetSheet: false);

            if (ShapeGenerator == null) return;
            _programSegments = ShapeGenerator.GenerateToolpath(cadParams, out string gcode, out string summary);
            ActiveFullGCode = gcode;
            ActiveGeometrySummary = summary;

            _totalProgramLengthMm = 0f;
            foreach (var seg in _programSegments)
            {
                _totalProgramLengthMm += seg.LengthMm;
            }

            if (SheetPainter != null)
            {
                SheetPainter.DrawCAMPreviewToolpath(_programSegments);
            }

            Build3DRapidG00Preview(_programSegments);

            CurrentHeadPositionMm = ShapeGenerator.HomePositionMm;
            MoveMechanicsToMm(CurrentHeadPositionMm, isCutting: false, out _, out _);
            ProgramProgress01 = 0f;
            ElapsedCutTimeSec = 0f;
        }

        // Inicia un nuevo ciclo de mecanizado o reanuda uno pausado
        public void StartOrResumeMachining(CADGeometryParameters cadParams)
        {
            EnsureBaseHeightsInitialized();
            if (IsRunning && IsPaused)
            {
                IsPaused = false;
                return;
            }

            LoadAndPreviewProgram(cadParams);
            if (_programSegments == null || _programSegments.Count == 0) return;

            CurrentSegmentIndex = 0;
            _segmentDistanceTraveledMm = 0f;
            _accumulatedDistanceMm = 0f;
            ElapsedCutTimeSec = 0f;
            ProgramProgress01 = 0f;

            _optimalStepsCount = 0;
            _noPierceStepsCount = 0;
            _overburnStepsCount = 0;

            IsRunning = true;
            IsPaused = false;
            CurrentSegment = _programSegments[0];

            var eval = PhysicsEngine != null ? PhysicsEngine.EvaluateThermodynamics() : default;
            _lastLoggedLiveState = eval.Estado;
            _lastLiveLogTimestamp = Time.time;
        }

        // Alterna entre pausa y ejecución activa del corte
        public void TogglePause()
        {
            if (!IsRunning) return;
            IsPaused = !IsPaused;
            if (IsPaused && PhysicsEngine != null)
            {
                PhysicsEngine.SetLaserEmissionVisuals(false, Vector3.zero, PhysicsEngine.LastEvaluation);
            }
        }

        // Detiene el corte, apaga el láser y regresa el cabezal a Home
        public void StopMachining(bool resetSheet = true)
        {
            EnsureBaseHeightsInitialized();
            IsRunning = false;
            IsPaused = false;

            if (PhysicsEngine != null)
            {
                PhysicsEngine.SetLaserEmissionVisuals(false, Vector3.zero, PhysicsEngine.LastEvaluation);
            }

            if (ShapeGenerator != null)
            {
                CurrentHeadPositionMm = ShapeGenerator.HomePositionMm;
                MoveMechanicsToMm(CurrentHeadPositionMm, isCutting: false, out _, out _);
            }

            if (resetSheet && SheetPainter != null && _programSegments != null)
            {
                SheetPainter.DrawCAMPreviewToolpath(_programSegments);
            }
        }

        // Registra en base de datos cambios de parámetros realizados durante el corte
        public void NotifyLiveParameterChangedByUser()
        {
            if (PhysicsEngine == null) return;
            var eval = PhysicsEngine.EvaluateThermodynamics();

            if (IsRunning && !IsPaused && CurrentSegment != null && CurrentSegment.IsLaserOn)
            {
                if (eval.Estado != _lastLoggedLiveState || (Time.time - _lastLiveLogTimestamp) > 1.5f)
                {
                    _lastLoggedLiveState = eval.Estado;
                    _lastLiveLogTimestamp = Time.time;
                    RecordTrialToDatabase(
                        geometryLabel: $"{ActiveGeometrySummary} [En Vivo: {CurrentSegment.ContourName}]",
                        eval: eval,
                        finalState: eval.Estado.ToString(),
                        durationSec: ElapsedCutTimeSec);
                }
            }
        }

        // Interpola el movimiento del cabezal, pinta el corte y actualiza el láser
        private void Update()
        {
            if (!IsRunning || IsPaused || _programSegments == null || _programSegments.Count == 0)
                return;

            ElapsedCutTimeSec += Time.deltaTime;
            ThermodynamicEvaluation eval = PhysicsEngine != null ? PhysicsEngine.EvaluateThermodynamics() : default;

            if (CurrentSegmentIndex >= _programSegments.Count)
            {
                CompleteMachiningCycle(eval);
                return;
            }

            CurrentSegment = _programSegments[CurrentSegmentIndex];
            bool isCutting = CurrentSegment.IsLaserOn;

            float activeSpeedMms = isCutting
                ? Mathf.Max(2f, PhysicsEngine != null ? PhysicsEngine.CurrentSpeedMms : 40f)
                : RapidTraverseSpeedMms;

            float stepMm = activeSpeedMms * SimulationTimeScale * Time.deltaTime;
            float prevDist = _segmentDistanceTraveledMm;
            _segmentDistanceTraveledMm += stepMm;

            float segLen = Mathf.Max(0.001f, CurrentSegment.LengthMm);
            float tPrev = Mathf.Clamp01(prevDist / segLen);
            float tCurr = Mathf.Clamp01(_segmentDistanceTraveledMm / segLen);

            Vector2 prevPosMm = Vector2.Lerp(CurrentSegment.StartPointMm, CurrentSegment.EndPointMm, tPrev);
            Vector2 newPosMm = Vector2.Lerp(CurrentSegment.StartPointMm, CurrentSegment.EndPointMm, tCurr);
            CurrentHeadPositionMm = newPosMm;

            Vector3 prevSheetHitWorld = SheetPainter != null
                ? SheetPainter.MmToWorldPosition(prevPosMm)
                : new Vector3(prevPosMm.x * 0.01f, 0.05f, prevPosMm.y * 0.01f);

            MoveMechanicsToMm(CurrentHeadPositionMm, isCutting, out Vector3 nozzleTipWorld, out Vector3 currentSheetHitWorld);

            if (isCutting && SheetPainter != null)
            {
                SheetPainter.PaintCutBetweenWorldPoints(prevSheetHitWorld, currentSheetHitWorld, eval.Estado, eval.AnchoSangria_Kerf_mm);

                switch (eval.Estado)
                {
                    case CutResultState.CORTE_OPTIMO: _optimalStepsCount++; break;
                    case CutResultState.SIN_PERFORACION: _noPierceStepsCount++; break;
                    case CutResultState.SOBREQUEMADO_ESCORIA: _overburnStepsCount++; break;
                }
            }

            if (PhysicsEngine != null)
            {
                PhysicsEngine.UpdateLaserAndParticles(isCutting, nozzleTipWorld, currentSheetHitWorld, eval);
            }

            _accumulatedDistanceMm += (newPosMm - prevPosMm).magnitude;
            ProgramProgress01 = _totalProgramLengthMm > 0.01f
                ? Mathf.Clamp01(_accumulatedDistanceMm / _totalProgramLengthMm)
                : 1f;

            OnTelemetryTick?.Invoke(CurrentSegment, ProgramProgress01);

            if (_segmentDistanceTraveledMm >= segLen)
            {
                _segmentDistanceTraveledMm = 0f;
                CurrentSegmentIndex++;
            }
        }

        // Posiciona puente y cabezal y proyecta el punto de impacto bajo la boquilla
        private void MoveMechanicsToMm(Vector2 posMm, bool isCutting, out Vector3 nozzleTipWorldPos, out Vector3 sheetHitWorldPos)
        {
            EnsureBaseHeightsInitialized();

            Vector3 targetSheetSurfaceWorld = SheetPainter != null
                ? SheetPainter.MmToWorldPosition(posMm)
                : new Vector3(posMm.x * 0.01f, 0.0225f, posMm.y * 0.01f);

            if (Puente_EjeX != null)
            {
                Vector3 bridgePos = Puente_EjeX.position;
                bridgePos.x = targetSheetSurfaceWorld.x;
                bridgePos.y = _baseBridgeY;
                Puente_EjeX.position = bridgePos;
            }

            if (Cabezal_EjeY != null)
            {
                Vector3 headPos = Cabezal_EjeY.position;
                headPos.x = targetSheetSurfaceWorld.x;
                headPos.z = targetSheetSurfaceWorld.z;
                headPos.y = _baseHeadY + (isCutting ? -0.015f : 0.025f);
                Cabezal_EjeY.position = headPos;
            }

            if (Boquilla_LaserTip != null)
            {
                nozzleTipWorldPos = Boquilla_LaserTip.position;
            }
            else if (Cabezal_EjeY != null)
            {
                nozzleTipWorldPos = Cabezal_EjeY.position + Vector3.down * 0.175f;
            }
            else
            {
                nozzleTipWorldPos = targetSheetSurfaceWorld + Vector3.up * 0.16f;
            }

            if (SheetPainter != null)
            {
                sheetHitWorldPos = SheetPainter.ProjectNozzleTipToSheetWorld(nozzleTipWorldPos);
            }
            else
            {
                sheetHitWorldPos = new Vector3(nozzleTipWorldPos.x, targetSheetSurfaceWorld.y, nozzleTipWorldPos.z);
            }
        }

        // Dibuja en 3D las líneas guía de los desplazamientos rápidos G00
        private void Build3DRapidG00Preview(List<CNCPathSegment> segments)
        {
            if (G00RapidPreviewRenderer == null || SheetPainter == null || segments == null) return;

            G00RapidPreviewRenderer.useWorldSpace = true;
            List<Vector3> pts = new List<Vector3>();
            foreach (var seg in segments)
            {
                if (!seg.IsLaserOn)
                {
                    Vector3 w0 = SheetPainter.MmToWorldPosition(seg.StartPointMm) + Vector3.up * 0.018f;
                    Vector3 w1 = SheetPainter.MmToWorldPosition(seg.EndPointMm) + Vector3.up * 0.018f;
                    pts.Add(w0);
                    pts.Add(w1);
                }
            }

            G00RapidPreviewRenderer.positionCount = pts.Count;
            if (pts.Count > 0)
            {
                G00RapidPreviewRenderer.SetPositions(pts.ToArray());
            }
        }

        // Finaliza el ciclo de mecanizado y guarda el resultado en SQLite
        private void CompleteMachiningCycle(ThermodynamicEvaluation finalEval)
        {
            IsRunning = false;
            IsPaused = false;
            ProgramProgress01 = 1f;

            if (PhysicsEngine != null)
            {
                PhysicsEngine.SetLaserEmissionVisuals(false, Vector3.zero, finalEval);
            }

            string overallState = CutResultState.CORTE_OPTIMO.ToString();
            if (_noPierceStepsCount > 5)
                overallState = CutResultState.SIN_PERFORACION.ToString();
            else if (_overburnStepsCount > 5)
                overallState = CutResultState.SOBREQUEMADO_ESCORIA.ToString();

            var rec = RecordTrialToDatabase(ActiveGeometrySummary, finalEval, overallState, ElapsedCutTimeSec);
            OnCycleCompleted?.Invoke(rec);
        }

        // Inserta un registro de ensayo de corte en la base de datos
        private CutTrialRecord RecordTrialToDatabase(string geometryLabel, ThermodynamicEvaluation eval, string finalState, float durationSec)
        {
            if (CNCDatabaseManager.Instance == null) return null;

            var record = new CutTrialRecord
            {
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                GeometriaCortada = geometryLabel,
                Material = eval.Material,
                Espesor_mm = eval.Espesor_mm,
                Potencia_W = eval.Potencia_W,
                Velocidad_mms = eval.Velocidad_mms,
                GasAsistencia = eval.GasTipo,
                PresionGas_Bar = eval.PresionGas_Bar,
                EnergiaEfectiva_Jmm2 = eval.EnergiaEfectiva_Jmm2,
                AnchoSangria_Kerf_mm = eval.AnchoSangria_Kerf_mm,
                EstadoResultado = finalState,
                TiempoTotal_seg = durationSec
            };

            CNCDatabaseManager.Instance.InsertCutTrial(record);
            return record;
        }
    }
}
