using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Database;
using CorteLaserCNC.Machine;
using CorteLaserCNC.Patterns.Flyweight;
using CorteLaserCNC.PhysicsEngine;
using UnityEngine;

namespace CorteLaserCNC.Patterns.TemplateMethod
{
    // Patrón Template Method: Clase abstracta que define el esqueleto del ciclo de corte
    public abstract class CuttingProcessTemplate
    {
        protected CNCKinematicsController Kinematics;
        protected LaserPhysicsEngine Physics;
        protected CNCDatabaseManager Database;
        protected SheetMetalTexturePainter SheetPainter;

        protected CADGeometryParameters ActiveGeometryParams;
        protected MaterialSpecRecord LoadedSpecFromDB;
        protected MaterialThermalFlyweight SharedMaterialFlyweight;

        public string ProcessName { get; protected set; } = "Ciclo Estándar CNC";

        // Vincula los subsistemas necesarios para ejecutar el proceso de corte
        public void BindSubsystems(
            CNCKinematicsController kinematics,
            LaserPhysicsEngine physics,
            CNCDatabaseManager database,
            SheetMetalTexturePainter sheetPainter)
        {
            Kinematics = kinematics;
            Physics = physics;
            Database = database;
            SheetPainter = sheetPainter;
        }

        // Patrón Template Method: Define el orden fijo de los 5 pasos del ciclo de corte
        public void ExecuteCuttingCycle(CADGeometryParameters cadParams)
        {
            ActiveGeometryParams = cadParams ?? new CADGeometryParameters();

            HomeMachine();
            LoadMaterialParameters();
            ConfigureGasAndPower();
            RunTrajectory();
            OnCutFinishedHook();
        }

        // Paso 1 fijo: Lleva el cabezal a la posición Home con láser apagado
        protected void HomeMachine()
        {
            if (Kinematics != null && !Kinematics.IsPaused)
            {
                Kinematics.StopMachining(resetSheet: false);
            }
        }

        // Paso 2 fijo: Carga los datos del material y su instancia Flyweight
        protected void LoadMaterialParameters()
        {
            if (Physics != null && Physics.ActiveMaterialSpec != null)
            {
                LoadedSpecFromDB = Physics.ActiveMaterialSpec;
            }
            else if (Database != null)
            {
                var all = Database.GetAllMaterialSpecs();
                if (all.Count > 0) LoadedSpecFromDB = all[4];
            }

            if (LoadedSpecFromDB != null)
            {
                SharedMaterialFlyweight = MaterialFlyweightFactory.GetFlyweight(
                    LoadedSpecFromDB.Material,
                    LoadedSpecFromDB.CoeficienteAbsorcion_Eta);
            }
        }

        // Patrón Template Method: Paso abstracto personalizado por cada tipo de material
        protected abstract void ConfigureGasAndPower();

        // Paso 4 fijo: Inicia el recorrido cinemático de la trayectoria CAD/CAM
        protected void RunTrajectory()
        {
            if (Kinematics != null)
            {
                Kinematics.StartOrResumeMachining(ActiveGeometryParams);
            }
        }

        // Patrón Template Method: Hook opcional ejecutado al iniciar o cerrar el ciclo
        protected virtual void OnCutFinishedHook()
        {
            if (Physics != null)
            {
                Physics.EvaluateThermodynamics();
            }
        }
    }

    // Patrón Template Method: Subclase concreta para corte de acero al carbono con oxígeno
    public sealed class CarbonSteelOxygenCut : CuttingProcessTemplate
    {
        public CarbonSteelOxygenCut()
        {
            ProcessName = "Corte Exotérmico O2 — Acero al Carbono SAE 1010";
        }

        // Configura gas oxígeno exotérmico y evalúa la termodinámica
        protected override void ConfigureGasAndPower()
        {
            if (Physics == null) return;
            if (string.IsNullOrEmpty(Physics.CurrentGasType))
                Physics.CurrentGasType = "O2";
            Physics.EvaluateThermodynamics();
        }

        protected override void OnCutFinishedHook()
        {
            base.OnCutFinishedHook();
            Debug.Log($"[TemplateMethod: {ProcessName}] Ciclo iniciado con Flyweight '{SharedMaterialFlyweight?.MaterialName}' (η={SharedMaterialFlyweight?.AbsorptionCoefficientEta:0.00}).");
        }
    }

    // Patrón Template Method: Subclase concreta para corte de acero inoxidable con nitrógeno
    public sealed class StainlessSteelNitrogenCut : CuttingProcessTemplate
    {
        public StainlessSteelNitrogenCut()
        {
            ProcessName = "Corte Inerte N2 Alta Presión — Acero Inoxidable AISI 304";
        }

        // Configura gas nitrógeno inerte a alta presión y evalúa la termodinámica
        protected override void ConfigureGasAndPower()
        {
            if (Physics == null) return;
            if (string.IsNullOrEmpty(Physics.CurrentGasType))
                Physics.CurrentGasType = "N2";
            Physics.EvaluateThermodynamics();
        }

        protected override void OnCutFinishedHook()
        {
            base.OnCutFinishedHook();
            Debug.Log($"[TemplateMethod: {ProcessName}] Ciclo libre de óxido activo con Flyweight '{SharedMaterialFlyweight?.MaterialName}' (η={SharedMaterialFlyweight?.AbsorptionCoefficientEta:0.00}).");
        }
    }

    // Patrón Template Method: Subclase concreta para corte de aluminio de alta reflectividad
    public sealed class AluminumHighReflectivityCut : CuttingProcessTemplate
    {
        public AluminumHighReflectivityCut()
        {
            ProcessName = "Corte Alta Reflectividad N2 — Aluminio 5052";
        }

        // Configura gas nitrógeno para aleación reflectiva y evalúa la termodinámica
        protected override void ConfigureGasAndPower()
        {
            if (Physics == null) return;
            if (string.IsNullOrEmpty(Physics.CurrentGasType))
                Physics.CurrentGasType = "N2";
            Physics.EvaluateThermodynamics();
        }

        protected override void OnCutFinishedHook()
        {
            base.OnCutFinishedHook();
            Debug.Log($"[TemplateMethod: {ProcessName}] Régimen anti-reflexión activo con Flyweight '{SharedMaterialFlyweight?.MaterialName}' (η={SharedMaterialFlyweight?.AbsorptionCoefficientEta:0.00}).");
        }
    }
}
