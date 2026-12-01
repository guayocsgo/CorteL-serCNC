using System;
using CorteLaserCNC.Audio;
using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Database;
using CorteLaserCNC.Machine;
using CorteLaserCNC.Patterns.Flyweight;
using CorteLaserCNC.Patterns.TemplateMethod;
using CorteLaserCNC.PhysicsEngine;
using UnityEngine;

namespace CorteLaserCNC.Patterns.Facade
{
    // Patrón Facade: Punto de entrada único entre la UI y los subsistemas CNC
    public class CNCMachineFacade : MonoBehaviour
    {
        public static CNCMachineFacade Instance { get; private set; }

        [Header("Subsistemas Internos Coordinados por la Fachada")]
        public CNCDatabaseManager DatabaseSubsystem;
        public CNCShapeGenerator ShapeGeneratorSubsystem;
        public LaserPhysicsEngine PhysicsSubsystem;
        public SheetMetalTexturePainter SheetPainterSubsystem;
        public CNCKinematicsController KinematicsSubsystem;
        public CNCAudioManager AudioSubsystem;

        private readonly CarbonSteelOxygenCut _carbonSteelProcess = new CarbonSteelOxygenCut();
        private readonly StainlessSteelNitrogenCut _stainlessSteelProcess = new StainlessSteelNitrogenCut();
        private readonly AluminumHighReflectivityCut _aluminumProcess = new AluminumHighReflectivityCut();

        public CuttingProcessTemplate ActiveProcessTemplate { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            AutoResolveSubsystemsIfNeeded();
        }

        // Busca y enlaza automáticamente las referencias a los subsistemas internos
        public void AutoResolveSubsystemsIfNeeded()
        {
            if (DatabaseSubsystem == null) DatabaseSubsystem = FindFirstObjectByType<CNCDatabaseManager>();
            if (ShapeGeneratorSubsystem == null) ShapeGeneratorSubsystem = FindFirstObjectByType<CNCShapeGenerator>();
            if (PhysicsSubsystem == null) PhysicsSubsystem = FindFirstObjectByType<LaserPhysicsEngine>();
            if (SheetPainterSubsystem == null) SheetPainterSubsystem = FindFirstObjectByType<SheetMetalTexturePainter>();
            if (KinematicsSubsystem == null) KinematicsSubsystem = FindFirstObjectByType<CNCKinematicsController>();
            if (AudioSubsystem == null) AudioSubsystem = FindFirstObjectByType<CNCAudioManager>();
        }

        // Patrón Facade: Inicia el corte o alterna la pausa de la máquina
        public void StartOrTogglePauseCuttingJob(CADGeometryParameters cadParams)
        {
            AutoResolveSubsystemsIfNeeded();
            AudioSubsystem?.PlayUIClick();

            if (KinematicsSubsystem == null) return;

            if (!KinematicsSubsystem.IsRunning)
            {
                StartCuttingJob(cadParams);
            }
            else
            {
                KinematicsSubsystem.TogglePause();
            }
        }

        // Patrón Facade: Selecciona y ejecuta el Template Method según el material activo
        public void StartCuttingJob(CADGeometryParameters cadParams)
        {
            AutoResolveSubsystemsIfNeeded();

            string matName = PhysicsSubsystem != null && PhysicsSubsystem.ActiveMaterialSpec != null
                ? PhysicsSubsystem.ActiveMaterialSpec.Material
                : "Acero al Carbono SAE 1010";

            ActiveProcessTemplate = ResolveProcessTemplateForMaterial(matName);
            ActiveProcessTemplate.BindSubsystems(
                KinematicsSubsystem,
                PhysicsSubsystem,
                DatabaseSubsystem,
                SheetPainterSubsystem);

            ActiveProcessTemplate.ExecuteCuttingCycle(cadParams);
        }

        // Devuelve la rutina de corte correspondiente a la aleación seleccionada
        private CuttingProcessTemplate ResolveProcessTemplateForMaterial(string materialName)
        {
            if (!string.IsNullOrEmpty(materialName))
            {
                if (materialName.IndexOf("304", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    materialName.IndexOf("Inoxidable", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _stainlessSteelProcess;
                }
                if (materialName.IndexOf("Aluminio", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _aluminumProcess;
                }
            }
            return _carbonSteelProcess;
        }

        // Patrón Facade: Detiene el cabezal láser y reinicia la chapa
        public void StopAndResetCuttingJob()
        {
            AutoResolveSubsystemsIfNeeded();
            AudioSubsystem?.PlayUIClick();
            KinematicsSubsystem?.StopMachining(resetSheet: true);
        }

        // Patrón Facade: Genera y dibuja la vista previa de la trayectoria CAD/CAM
        public void PreviewCADTrajectory(CADGeometryParameters cadParams)
        {
            AutoResolveSubsystemsIfNeeded();
            if (KinematicsSubsystem == null || KinematicsSubsystem.IsRunning) return;
            KinematicsSubsystem.LoadAndPreviewProgram(cadParams);
        }

        // Patrón Facade: Aplica el material seleccionado en chapa, física y Flyweight
        public void ApplyMaterialSpec(MaterialSpecRecord spec, bool loadFactoryPreset, CADGeometryParameters currentCadParams)
        {
            AutoResolveSubsystemsIfNeeded();
            if (spec == null) return;

            MaterialFlyweightFactory.GetFlyweight(spec.Material, spec.CoeficienteAbsorcion_Eta);

            if (SheetPainterSubsystem != null && (KinematicsSubsystem == null || !KinematicsSubsystem.IsRunning))
            {
                SheetPainterSubsystem.InitializeTexture(spec.Material, spec.Espesor_mm);
                PreviewCADTrajectory(currentCadParams);
            }
            else if (SheetPainterSubsystem != null)
            {
                SheetPainterSubsystem.UpdateSheetVisualThickness(spec.Espesor_mm);
            }

            if (PhysicsSubsystem != null)
            {
                PhysicsSubsystem.ActiveMaterialSpec = spec;
                if (loadFactoryPreset)
                    PhysicsSubsystem.ApplyFactoryPreset(spec);
                else
                    PhysicsSubsystem.EvaluateThermodynamics();
            }

            KinematicsSubsystem?.NotifyLiveParameterChangedByUser();
        }

        // Patrón Facade: Actualiza en vivo potencia, velocidad, presión y gas
        public void UpdateLiveCuttingParameters(float powerW, float speedMms, float pressureBar, string gasType)
        {
            AutoResolveSubsystemsIfNeeded();
            if (PhysicsSubsystem == null) return;

            PhysicsSubsystem.CurrentPowerW = powerW;
            PhysicsSubsystem.CurrentSpeedMms = speedMms;
            PhysicsSubsystem.CurrentGasPressureBar = pressureBar;
            PhysicsSubsystem.CurrentGasType = gasType;

            PhysicsSubsystem.EvaluateThermodynamics();
            KinematicsSubsystem?.NotifyLiveParameterChangedByUser();
        }

        // Patrón Facade: Exporta el respaldo CSV y SQLite a disco
        public string ExportDatabaseBackupCSV()
        {
            AutoResolveSubsystemsIfNeeded();
            AudioSubsystem?.PlayUIClick();
            return DatabaseSubsystem != null ? DatabaseSubsystem.ExportAllToCSV() : string.Empty;
        }

        // Patrón Facade: Genera y abre el reporte HTML de la base de datos
        public string OpenSQLHtmlReportInBrowser()
        {
            AutoResolveSubsystemsIfNeeded();
            AudioSubsystem?.PlayUIClick();
            return DatabaseSubsystem != null ? DatabaseSubsystem.GenerateAndOpenSQLHtmlReportInBrowser() : string.Empty;
        }

        // Patrón Facade: Borra el historial de ensayos en la base de datos
        public void ClearDatabaseHistory()
        {
            AutoResolveSubsystemsIfNeeded();
            AudioSubsystem?.PlayUIClick();
            DatabaseSubsystem?.ClearTrialHistory();
        }
    }
}
