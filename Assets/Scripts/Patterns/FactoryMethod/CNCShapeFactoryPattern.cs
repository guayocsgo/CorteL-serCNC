using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CorteLaserCNC.CADCAM;
using UnityEngine;

namespace CorteLaserCNC.Patterns.FactoryMethod
{
    // Punto 2D de trayectoria con comando G-Code asociado
    [Serializable]
    public struct CNCWaypoint
    {
        public Vector2 PositionMm;
        public GCodeMotionType MotionType;
        public bool IsLaserOn;
        public string ContourName;
        public bool IsInternalContour;
        public string GCodeCommand;

        public CNCWaypoint(
            Vector2 positionMm,
            GCodeMotionType motionType,
            string contourName,
            bool isInternalContour,
            string gcodeCommand)
        {
            PositionMm = positionMm;
            MotionType = motionType;
            IsLaserOn = motionType != GCodeMotionType.G00_RapidPositioning;
            ContourName = contourName;
            IsInternalContour = isInternalContour;
            GCodeCommand = gcodeCommand;
        }
    }

    // Patrón Factory Method: Interfaz Producto común para todas las formas de corte
    public interface ICuttingShape
    {
        string ShapeName { get; }
        List<CNCWaypoint> GeneratePath();
    }

    // Clase base con primitivas geométricas para las piezas de corte
    public abstract class BaseCuttingShape : ICuttingShape
    {
        protected readonly CADGeometryParameters Params;
        protected readonly float SheetWidthMm;
        protected readonly float SheetHeightMm;

        public abstract string ShapeName { get; }

        protected BaseCuttingShape(CADGeometryParameters parameters, float sheetWidthMm = 420f, float sheetHeightMm = 280f)
        {
            Params = parameters ?? new CADGeometryParameters();
            SheetWidthMm = sheetWidthMm;
            SheetHeightMm = sheetHeightMm;
        }

        // Genera la lista de puntos que conforman la figura
        public abstract List<CNCWaypoint> GeneratePath();

        protected float ClampedWidth => Mathf.Clamp(Params.AnchoRectanguloMm, 50f, SheetWidthMm - 30f);
        protected float ClampedHeight => Mathf.Clamp(Params.LargoRectanguloMm, 50f, SheetHeightMm - 30f);
        protected int CircleResolution => Mathf.Clamp(Params.ResolucionCirculoSegmentos, 28, 96);

        protected static string Fmt(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        // Genera los puntos de un contorno circular G02
        protected static void AddCircleWaypoints(
            List<CNCWaypoint> waypoints,
            Vector2 centerMm,
            float radiusMm,
            int segmentsCount,
            string contourName,
            bool isInternal)
        {
            Vector2 startPt = centerMm + new Vector2(radiusMm, 0f);
            waypoints.Add(new CNCWaypoint(
                startPt,
                GCodeMotionType.G00_RapidPositioning,
                contourName,
                isInternal,
                $"G00 X{Fmt(startPt.x)} Y{Fmt(startPt.y)} ({contourName} - Posicionamiento Rápido)"));

            for (int i = 1; i <= segmentsCount; i++)
            {
                float angle = -((float)i / segmentsCount) * Mathf.PI * 2f;
                Vector2 nextPt = centerMm + new Vector2(Mathf.Cos(angle) * radiusMm, Mathf.Sin(angle) * radiusMm);
                waypoints.Add(new CNCWaypoint(
                    nextPt,
                    GCodeMotionType.G02_CircularCutCW,
                    contourName,
                    isInternal,
                    $"G02 X{Fmt(nextPt.x)} Y{Fmt(nextPt.y)} ({contourName} [{i}/{segmentsCount}])"));
            }
        }

        // Genera los puntos de un contorno rectangular G01
        protected static void AddRectangleWaypoints(
            List<CNCWaypoint> waypoints,
            Vector2 centerMm,
            float widthMm,
            float lengthMm,
            string contourName,
            bool isInternal)
        {
            float halfW = widthMm * 0.5f;
            float halfL = lengthMm * 0.5f;

            Vector2 p0 = centerMm + new Vector2(-halfW, -halfL);
            Vector2 p1 = centerMm + new Vector2(-halfW,  halfL);
            Vector2 p2 = centerMm + new Vector2( halfW,  halfL);
            Vector2 p3 = centerMm + new Vector2( halfW, -halfL);

            waypoints.Add(new CNCWaypoint(
                p0,
                GCodeMotionType.G00_RapidPositioning,
                contourName,
                isInternal,
                $"G00 X{Fmt(p0.x)} Y{Fmt(p0.y)} ({contourName} - Traslado Rápido)"));

            AddSubdividedEdgeWaypoints(waypoints, p0, p1, $"{contourName} (Cara Izquierda)", isInternal);
            AddSubdividedEdgeWaypoints(waypoints, p1, p2, $"{contourName} (Cara Superior)", isInternal);
            AddSubdividedEdgeWaypoints(waypoints, p2, p3, $"{contourName} (Cara Derecha)", isInternal);
            AddSubdividedEdgeWaypoints(waypoints, p3, p0, $"{contourName} (Cara Inferior)", isInternal);
        }

        // Genera los puntos de un polígono cerrado G01
        protected static void AddPolygonWaypoints(
            List<CNCWaypoint> waypoints,
            Vector2[] verticesMm,
            string contourName,
            bool isInternal)
        {
            if (verticesMm == null || verticesMm.Length < 3) return;

            Vector2 first = verticesMm[0];
            waypoints.Add(new CNCWaypoint(
                first,
                GCodeMotionType.G00_RapidPositioning,
                contourName,
                isInternal,
                $"G00 X{Fmt(first.x)} Y{Fmt(first.y)} ({contourName} - Posicionamiento Rápido)"));

            for (int i = 0; i < verticesMm.Length; i++)
            {
                Vector2 a = verticesMm[i];
                Vector2 b = verticesMm[(i + 1) % verticesMm.Length];
                AddSubdividedEdgeWaypoints(waypoints, a, b, $"{contourName} [Tramo {i + 1}]", isInternal);
            }
        }

        // Subdivide un tramo recto en pasos cortos de corte lineal
        protected static void AddSubdividedEdgeWaypoints(
            List<CNCWaypoint> waypoints,
            Vector2 edgeStart,
            Vector2 edgeEnd,
            string edgeLabel,
            bool isInternal)
        {
            float totalDist = Vector2.Distance(edgeStart, edgeEnd);
            int subSteps = Mathf.Clamp(Mathf.CeilToInt(totalDist / 6f), 4, 48);

            for (int i = 1; i <= subSteps; i++)
            {
                float t = (float)i / subSteps;
                Vector2 nextPt = Vector2.Lerp(edgeStart, edgeEnd, t);
                waypoints.Add(new CNCWaypoint(
                    nextPt,
                    GCodeMotionType.G01_LinearCut,
                    edgeLabel,
                    isInternal,
                    $"G01 X{Fmt(nextPt.x)} Y{Fmt(nextPt.y)} ({edgeLabel})"));
            }
        }
    }

    // Patrón Factory Method: Producto concreto para placa rectangular estándar
    public sealed class RectangleShape : BaseCuttingShape
    {
        public RectangleShape(CADGeometryParameters parameters, float sheetW = 420f, float sheetH = 280f)
            : base(parameters, sheetW, sheetH) { }

        public override string ShapeName => $"Placa Rectangular ({ClampedWidth:0}x{ClampedHeight:0} mm)";

        // Genera el perímetro exterior de la placa rectangular
        public override List<CNCWaypoint> GeneratePath()
        {
            List<CNCWaypoint> waypoints = new List<CNCWaypoint>();
            AddRectangleWaypoints(waypoints, Vector2.zero, ClampedWidth, ClampedHeight, "Perímetro Placa Rectangular", isInternal: false);
            return waypoints;
        }
    }

    // Patrón Factory Method: Producto concreto para brida con perforación central
    public sealed class FlangeWithHoleShape : BaseCuttingShape
    {
        public FlangeWithHoleShape(CADGeometryParameters parameters, float sheetW = 420f, float sheetH = 280f)
            : base(parameters, sheetW, sheetH) { }

        private float CentralRadius => Mathf.Clamp(Params.RadioCirculoInternoMm * 1.6f, 15f, Mathf.Min(ClampedWidth, ClampedHeight) * 0.36f);

        public override string ShapeName => $"Brida Perforación Central ({ClampedWidth:0}x{ClampedHeight:0} mm / Ø{CentralRadius * 2f:0} mm)";

        // Corta primero el círculo interno y luego el borde exterior
        public override List<CNCWaypoint> GeneratePath()
        {
            List<CNCWaypoint> waypoints = new List<CNCWaypoint>();
            AddCircleWaypoints(waypoints, Vector2.zero, CentralRadius, CircleResolution, "Perforación Central Circular", isInternal: true);
            AddRectangleWaypoints(waypoints, Vector2.zero, ClampedWidth, ClampedHeight, "Perímetro Exterior Brida", isInternal: false);
            return waypoints;
        }
    }

    // Patrón Factory Method: Producto concreto para chapa perforada de 4 agujeros
    public sealed class PerforatedPlateShape : BaseCuttingShape
    {
        public PerforatedPlateShape(CADGeometryParameters parameters, float sheetW = 420f, float sheetH = 280f)
            : base(parameters, sheetW, sheetH) { }

        private float HoleRadius => Mathf.Clamp(Params.RadioCirculoInternoMm, 6f, Mathf.Min(ClampedWidth, ClampedHeight) * 0.20f);

        public override string ShapeName => $"Chapa Perforada Multipunto ({ClampedWidth:0}x{ClampedHeight:0} mm / 4 Agujeros Ø{HoleRadius * 2f:0} mm)";

        // Corta los cuatro agujeros internos antes del perímetro exterior
        public override List<CNCWaypoint> GeneratePath()
        {
            List<CNCWaypoint> waypoints = new List<CNCWaypoint>();
            float r = HoleRadius;
            float dx = Mathf.Max(r * 1.5f, ClampedWidth * 0.31f);
            float dy = Mathf.Max(r * 1.5f, ClampedHeight * 0.29f);

            Vector2[] holeCenters =
            {
                new Vector2(-dx, -dy),
                new Vector2( dx, -dy),
                new Vector2( dx,  dy),
                new Vector2(-dx,  dy)
            };

            for (int i = 0; i < holeCenters.Length; i++)
            {
                AddCircleWaypoints(waypoints, holeCenters[i], r, CircleResolution, $"Agujero Anclaje #{i + 1}", isInternal: true);
            }

            AddRectangleWaypoints(waypoints, Vector2.zero, ClampedWidth, ClampedHeight, "Perímetro Exterior Placa Anclaje", isInternal: false);
            return waypoints;
        }
    }

    // Patrón Factory Method: Producto concreto para disco circular industrial
    public sealed class CircleDiscShape : BaseCuttingShape
    {
        public CircleDiscShape(CADGeometryParameters parameters, float sheetW = 420f, float sheetH = 280f)
            : base(parameters, sheetW, sheetH) { }

        private float OuterRadius => Mathf.Clamp(Params.DiametroDiscoMm * 0.5f, 25f, Mathf.Min(SheetWidthMm, SheetHeightMm) * 0.43f);

        public override string ShapeName => $"Disco Circular Industrial (Ø {OuterRadius * 2f:0} mm)";

        // Genera la circunferencia completa del disco
        public override List<CNCWaypoint> GeneratePath()
        {
            List<CNCWaypoint> waypoints = new List<CNCWaypoint>();
            AddCircleWaypoints(waypoints, Vector2.zero, OuterRadius, CircleResolution + 12, "Circunferencia Disco Industrial", isInternal: false);
            return waypoints;
        }
    }

    // Patrón Factory Method: Producto concreto para pieza con logo Diseños Vidoret
    public sealed class DVLogoShape : BaseCuttingShape
    {
        public DVLogoShape(CADGeometryParameters parameters, float sheetW = 420f, float sheetH = 280f)
            : base(parameters, sheetW, sheetH) { }

        private float PlateW => Mathf.Clamp(ClampedWidth, 180f, SheetWidthMm - 30f);
        private float PlateH => Mathf.Clamp(ClampedHeight, 130f, SheetHeightMm - 30f);

        public override string ShapeName => $"Pieza Corporativa 'DV' Diseños Vidoret ({PlateW:0}x{PlateH:0} mm)";

        // Corta taladros de esquina, monograma DV interno y marco exterior
        public override List<CNCWaypoint> GeneratePath()
        {
            List<CNCWaypoint> waypoints = new List<CNCWaypoint>();
            float plateW = PlateW;
            float plateH = PlateH;
            float cornerHoleR = Mathf.Clamp(Params.RadioCirculoInternoMm * 0.42f, 5f, 13f);

            float hx = plateW * 0.41f;
            float hy = plateH * 0.38f;
            Vector2[] mountingHoles =
            {
                new Vector2(-hx, -hy),
                new Vector2( hx, -hy),
                new Vector2( hx,  hy),
                new Vector2(-hx,  hy)
            };

            for (int i = 0; i < mountingHoles.Length; i++)
            {
                AddCircleWaypoints(waypoints, mountingHoles[i], cornerHoleR, 28, $"Taladro Esquina DV #{i + 1}", isInternal: true);
            }

            float sx = plateW / 260f;
            float sy = plateH / 180f;

            Vector2[] vUpperDiamondWing =
            {
                new Vector2(36f * sx,  2f * sy),
                new Vector2(54f * sx, 20f * sy),
                new Vector2(82f * sx, 20f * sy),
                new Vector2(64f * sx,  2f * sy)
            };
            AddPolygonWaypoints(waypoints, vUpperDiamondWing, "Ala Diagonal Superior 'v' (Logo Vidoret)", isInternal: true);

            Vector2[] dvMainBody =
            {
                new Vector2(-26f * sx,  20f * sy),
                new Vector2(-52f * sx,  20f * sy),
                new Vector2(-74f * sx,   4f * sy),
                new Vector2(-78f * sx, -24f * sy),
                new Vector2(-62f * sx, -46f * sy),
                new Vector2(-32f * sx, -52f * sy),
                new Vector2(-10f * sx, -36f * sy),
                new Vector2( -6f * sx,   2f * sy),
                new Vector2(  4f * sx,   2f * sy),
                new Vector2(  4f * sx, -52f * sy),
                new Vector2( 58f * sx,  -4f * sy),
                new Vector2( 32f * sx,  -4f * sy),
                new Vector2( 20f * sx, -18f * sy),
                new Vector2( 20f * sx,  20f * sy),
                new Vector2( -6f * sx,  20f * sy),
                new Vector2( -6f * sx,  54f * sy),
                new Vector2(-22f * sx,  54f * sy),
                new Vector2(-22f * sx, -28f * sy),
                new Vector2(-36f * sx, -36f * sy),
                new Vector2(-56f * sx, -30f * sy),
                new Vector2(-60f * sx, -10f * sy),
                new Vector2(-46f * sx,   4f * sy),
                new Vector2(-26f * sx,   4f * sy)
            };
            AddPolygonWaypoints(waypoints, dvMainBody, "Monograma Oficial 'dv' Diseños Vidoret", isInternal: true);

            AddRectangleWaypoints(waypoints, Vector2.zero, plateW, plateH, "Perímetro Exterior Placa Diseños Vidoret", isInternal: false);
            return waypoints;
        }
    }

    // Patrón Factory Method: Creador abstracto de formas de corte
    public abstract class ShapeFactory
    {
        protected CADGeometryParameters CurrentParameters = new CADGeometryParameters();
        protected float SheetWidthMm = 420f;
        protected float SheetHeightMm = 280f;

        // Actualiza las dimensiones de la pieza y de la chapa
        public void ConfigureParameters(CADGeometryParameters parameters, float sheetWidthMm = 420f, float sheetHeightMm = 280f)
        {
            CurrentParameters = parameters ?? new CADGeometryParameters();
            SheetWidthMm = sheetWidthMm;
            SheetHeightMm = sheetHeightMm;
        }

        // Patrón Factory Method: Método fábrica implementado por cada creador concreto
        protected abstract ICuttingShape CreateShape();

        // Patrón Factory Method: Construye la trayectoria y el código G de la pieza
        public List<CNCPathSegment> BuildTrajectory(Vector2 homePositionMm, out string fullGCodeProgram, out string shapeSummary)
        {
            ICuttingShape product = CreateShape();
            shapeSummary = product.ShapeName;
            List<CNCWaypoint> waypoints = product.GeneratePath();

            List<CNCPathSegment> segments = new List<CNCPathSegment>(waypoints.Count + 1);
            StringBuilder gcode = new StringBuilder();

            gcode.AppendLine("%");
            gcode.AppendLine("(DISEÑOS VIDORET - FIBER LASER CNC SYSTEM - FACTORY METHOD CAM)");
            gcode.AppendLine($"(PIEZA ACTIVA: {shapeSummary.ToUpperInvariant()})");
            gcode.AppendLine("G21 G90 G40 (Unidades en mm, Coordenadas Absolutas, Comp. Kerf Off)");
            gcode.AppendLine($"G00 X{homePositionMm.x.ToString("0.00", CultureInfo.InvariantCulture)} Y{homePositionMm.y.ToString("0.00", CultureInfo.InvariantCulture)} (Posición HOME)");

            Vector2 currentHeadPos = homePositionMm;
            int segIdx = 0;
            bool laserCurrentlyOn = false;

            for (int i = 0; i < waypoints.Count; i++)
            {
                CNCWaypoint wp = waypoints[i];
                if (Vector2.Distance(currentHeadPos, wp.PositionMm) < 0.001f && !wp.IsLaserOn)
                    continue;

                if (wp.IsLaserOn && !laserCurrentlyOn)
                {
                    gcode.AppendLine($"M03 (Láser ON - Inicio {wp.ContourName})");
                    laserCurrentlyOn = true;
                }
                else if (!wp.IsLaserOn && laserCurrentlyOn)
                {
                    gcode.AppendLine("M05 (Láser OFF)");
                    laserCurrentlyOn = false;
                }

                gcode.AppendLine(wp.GCodeCommand);
                segments.Add(new CNCPathSegment(
                    segIdx++,
                    wp.ContourName,
                    wp.IsInternalContour,
                    wp.MotionType,
                    currentHeadPos,
                    wp.PositionMm,
                    wp.GCodeCommand));

                currentHeadPos = wp.PositionMm;
            }

            if (laserCurrentlyOn)
            {
                gcode.AppendLine("M05 (Láser OFF)");
            }

            if (Vector2.Distance(currentHeadPos, homePositionMm) > 0.1f)
            {
                string returnGCode = $"G00 X{homePositionMm.x.ToString("0.00", CultureInfo.InvariantCulture)} Y{homePositionMm.y.ToString("0.00", CultureInfo.InvariantCulture)} (Retorno a HOME)";
                gcode.AppendLine(returnGCode);
                segments.Add(new CNCPathSegment(
                    segIdx++,
                    "Retorno a Home",
                    false,
                    GCodeMotionType.G00_RapidPositioning,
                    currentHeadPos,
                    homePositionMm,
                    returnGCode));
            }

            gcode.AppendLine("M30 (FIN DE PROGRAMA CNC - DISEÑOS VIDORET)");
            gcode.AppendLine("%");
            fullGCodeProgram = gcode.ToString();
            return segments;
        }
    }

    // Patrón Factory Method: Creador concreto para placa rectangular
    public sealed class RectangleShapeFactory : ShapeFactory
    {
        protected override ICuttingShape CreateShape() => new RectangleShape(CurrentParameters, SheetWidthMm, SheetHeightMm);
    }

    // Patrón Factory Method: Creador concreto para brida con perforación central
    public sealed class FlangeShapeFactory : ShapeFactory
    {
        protected override ICuttingShape CreateShape() => new FlangeWithHoleShape(CurrentParameters, SheetWidthMm, SheetHeightMm);
    }

    // Patrón Factory Method: Creador concreto para chapa perforada multipunto
    public sealed class PerforatedPlateFactory : ShapeFactory
    {
        protected override ICuttingShape CreateShape() => new PerforatedPlateShape(CurrentParameters, SheetWidthMm, SheetHeightMm);
    }

    // Patrón Factory Method: Creador concreto para disco circular
    public sealed class CircleShapeFactory : ShapeFactory
    {
        protected override ICuttingShape CreateShape() => new CircleDiscShape(CurrentParameters, SheetWidthMm, SheetHeightMm);
    }

    // Patrón Factory Method: Creador concreto para pieza con logo DV
    public sealed class DVLogoShapeFactory : ShapeFactory
    {
        protected override ICuttingShape CreateShape() => new DVLogoShape(CurrentParameters, SheetWidthMm, SheetHeightMm);
    }
}
