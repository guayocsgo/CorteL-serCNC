using System;
using System.Collections.Generic;
using UnityEngine;

namespace CorteLaserCNC.Patterns.Flyweight
{
    // Patrón Flyweight: Datos compartidos inmutables del material (estado intrínseco)
    public sealed class MaterialThermalFlyweight
    {
        public string MaterialName { get; }
        public float AbsorptionCoefficientEta { get; }
        public Color32 BaseMetalColor { get; }
        public string NominalAssistGas { get; }
        public float MeltingPointCelsius { get; }

        public MaterialThermalFlyweight(
            string materialName,
            float absorptionCoefficientEta,
            Color32 baseMetalColor,
            string nominalAssistGas,
            float meltingPointCelsius)
        {
            MaterialName = materialName;
            AbsorptionCoefficientEta = absorptionCoefficientEta;
            BaseMetalColor = baseMetalColor;
            NominalAssistGas = nominalAssistGas;
            MeltingPointCelsius = meltingPointCelsius;
        }

        // Patrón Flyweight: Calcula la energía efectiva combinando estado intrínseco y extrínseco
        public float CalculateEffectiveEnergyJmm2(in CutSegmentContext extrinsicContext, float gasFactor)
        {
            float safeSpeed = Mathf.Max(1.0f, extrinsicContext.AppliedSpeedMms);
            float safeThickness = Mathf.Max(0.1f, extrinsicContext.CurrentThicknessMm);
            return (extrinsicContext.AppliedPowerW * AbsorptionCoefficientEta * gasFactor) / (safeSpeed * safeThickness);
        }
    }

    // Patrón Flyweight: Contexto con los datos variables de cada tramo (estado extrínseco)
    [Serializable]
    public struct CutSegmentContext
    {
        public Vector2 CoordinateXYMm;
        public float CurrentThicknessMm;
        public float AppliedPowerW;
        public float AppliedSpeedMms;
        public float AppliedGasPressureBar;
        public string ActiveGasType;
        public floatMinMax WindowEnergyJmm2;
        public MaterialThermalFlyweight SharedMaterialFlyweight;

        public CutSegmentContext(
            Vector2 coordXYMm,
            float thicknessMm,
            float powerW,
            float speedMms,
            float pressureBar,
            string gasType,
            float minFusionEnergy,
            float maxOptimalEnergy,
            MaterialThermalFlyweight sharedFlyweight)
        {
            CoordinateXYMm = coordXYMm;
            CurrentThicknessMm = thicknessMm;
            AppliedPowerW = powerW;
            AppliedSpeedMms = speedMms;
            AppliedGasPressureBar = pressureBar;
            ActiveGasType = gasType;
            WindowEnergyJmm2 = new floatMinMax(minFusionEnergy, maxOptimalEnergy);
            SharedMaterialFlyweight = sharedFlyweight;
        }
    }

    // Rango mínimo y máximo de energía óptima
    [Serializable]
    public struct floatMinMax
    {
        public float Min;
        public float Max;
        public floatMinMax(float min, float max) { Min = min; Max = max; }
    }

    // Patrón Flyweight: Fábrica que administra el caché de materiales en memoria
    public static class MaterialFlyweightFactory
    {
        private static readonly Dictionary<string, MaterialThermalFlyweight> _flyweightPool =
            new Dictionary<string, MaterialThermalFlyweight>(StringComparer.OrdinalIgnoreCase);

        public static int TotalCacheHits { get; private set; }
        public static int PoolCount => _flyweightPool.Count;

        static MaterialFlyweightFactory()
        {
            EnsurePreloadedIndustrialMaterials();
        }

        // Precarga las tres aleaciones base en el diccionario compartido
        public static void EnsurePreloadedIndustrialMaterials()
        {
            if (_flyweightPool.Count > 0) return;

            _flyweightPool["Acero al Carbono SAE 1010"] = new MaterialThermalFlyweight(
                materialName: "Acero al Carbono SAE 1010",
                absorptionCoefficientEta: 0.38f,
                baseMetalColor: new Color32(0x4B, 0x55, 0x63, 0xFF),
                nominalAssistGas: "O2",
                meltingPointCelsius: 1510f);

            _flyweightPool["Acero Inoxidable AISI 304"] = new MaterialThermalFlyweight(
                materialName: "Acero Inoxidable AISI 304",
                absorptionCoefficientEta: 0.35f,
                baseMetalColor: new Color32(0x9C, 0xA3, 0xAF, 0xFF),
                nominalAssistGas: "N2",
                meltingPointCelsius: 1450f);

            _flyweightPool["Aluminio 5052"] = new MaterialThermalFlyweight(
                materialName: "Aluminio 5052",
                absorptionCoefficientEta: 0.22f,
                baseMetalColor: new Color32(0xAC, 0xB4, 0xC0, 0xFF),
                nominalAssistGas: "N2",
                meltingPointCelsius: 607f);
        }

        // Patrón Flyweight: Devuelve la instancia compartida del material desde el caché
        public static MaterialThermalFlyweight GetFlyweight(string materialName, float fallbackEta = 0.38f)
        {
            EnsurePreloadedIndustrialMaterials();

            if (string.IsNullOrWhiteSpace(materialName))
                materialName = "Acero al Carbono SAE 1010";

            if (_flyweightPool.TryGetValue(materialName, out MaterialThermalFlyweight existing))
            {
                TotalCacheHits++;
                return existing;
            }

            foreach (var kvp in _flyweightPool)
            {
                if (kvp.Key.IndexOf(materialName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    materialName.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    TotalCacheHits++;
                    return kvp.Value;
                }
            }

            Color32 defaultCol = new Color32(0x4B, 0x55, 0x63, 0xFF);
            var created = new MaterialThermalFlyweight(materialName, fallbackEta, defaultCol, "O2", 1480f);
            _flyweightPool[materialName] = created;
            return created;
        }
    }
}
