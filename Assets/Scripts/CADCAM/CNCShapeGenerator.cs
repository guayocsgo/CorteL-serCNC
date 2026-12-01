using System;
using System.Collections.Generic;
using CorteLaserCNC.Patterns.FactoryMethod;
using UnityEngine;

namespace CorteLaserCNC.CADCAM
{
    // Tipos de piezas disponibles en el catálogo de formas
    public enum CNCGeometryType
    {
        PlacaRectangularEstandar = 0,
        BridaPerforacionCentral = 1,
        ChapaPerforada4Agujeros = 2,
        DiscoEngranajeCircular = 3,
        PiezaCorporativaLogoDV = 4
    }

    // Tipos de movimiento CNC según código G estándar
    public enum GCodeMotionType
    {
        G00_RapidPositioning,
        G01_LinearCut,
        G02_CircularCutCW
    }

    // Representa un segmento individual de la trayectoria de corte
    [Serializable]
    public class CNCPathSegment
    {
        public int SegmentIndex;
        public string ContourName;
        public bool IsInternalContour;
        public GCodeMotionType MotionType;
        public bool IsLaserOn;
        public Vector2 StartPointMm;
        public Vector2 EndPointMm;
        public float LengthMm;
        public string GCodeLine;

        public CNCPathSegment(
            int index,
            string contourName,
            bool isInternal,
            GCodeMotionType motion,
            Vector2 startMm,
            Vector2 endMm,
            string gcodeLine)
        {
            SegmentIndex = index;
            ContourName = contourName;
            IsInternalContour = isInternal;
            MotionType = motion;
            IsLaserOn = motion != GCodeMotionType.G00_RapidPositioning;
            StartPointMm = startMm;
            EndPointMm = endMm;
            LengthMm = Vector2.Distance(startMm, endMm);
            GCodeLine = gcodeLine;
        }
    }

    // Parámetros dimensionales configurables para las piezas CAD/CAM
    [Serializable]
    public class CADGeometryParameters
    {
        public CNCGeometryType GeometryType = CNCGeometryType.ChapaPerforada4Agujeros;
        public float AnchoRectanguloMm = 260f;
        public float LargoRectanguloMm = 180f;
        public float RadioCirculoInternoMm = 24f;
        public float DiametroDiscoMm = 200f;
        public int CantidadAgujeros = 4;
        public int ResolucionCirculoSegmentos = 56;
    }

    // Patrón Factory Method: Cliente que delega la creación de trayectorias a ShapeFactory
    public class CNCShapeGenerator : MonoBehaviour
    {
        [Header("Dimensiones Máximas de Chapa en Bancada (mm)")]
        public float SheetWidthMm = 420f;
        public float SheetHeightMm = 280f;

        [Header("Punto Home del Cabezal (Esquina Inferior Izquierda en mm)")]
        public Vector2 HomePositionMm = new Vector2(-195f, -125f);

        private readonly Dictionary<CNCGeometryType, ShapeFactory> _shapeFactories =
            new Dictionary<CNCGeometryType, ShapeFactory>
            {
                { CNCGeometryType.PlacaRectangularEstandar, new RectangleShapeFactory() },
                { CNCGeometryType.BridaPerforacionCentral,  new FlangeShapeFactory() },
                { CNCGeometryType.ChapaPerforada4Agujeros,  new PerforatedPlateFactory() },
                { CNCGeometryType.DiscoEngranajeCircular,   new CircleShapeFactory() },
                { CNCGeometryType.PiezaCorporativaLogoDV,   new DVLogoShapeFactory() }
            };

        // Patrón Factory Method: Obtiene la fábrica concreta según la pieza elegida
        public ShapeFactory ResolveFactory(CNCGeometryType geometryType)
        {
            if (_shapeFactories.TryGetValue(geometryType, out ShapeFactory factory))
                return factory;
            return _shapeFactories[CNCGeometryType.ChapaPerforada4Agujeros];
        }

        // Genera la trayectoria completa de corte usando la fábrica seleccionada
        public List<CNCPathSegment> GenerateToolpath(CADGeometryParameters parms, out string fullGCodeProgram, out string geometrySummary)
        {
            CADGeometryParameters safeParams = parms ?? new CADGeometryParameters();
            ShapeFactory factory = ResolveFactory(safeParams.GeometryType);
            factory.ConfigureParameters(safeParams, SheetWidthMm, SheetHeightMm);
            return factory.BuildTrajectory(HomePositionMm, out fullGCodeProgram, out geometrySummary);
        }
    }
}
