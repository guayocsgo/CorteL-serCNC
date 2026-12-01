using System.Collections.Generic;
using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Core;
using CorteLaserCNC.Database;
using CorteLaserCNC.Patterns.Flyweight;
using UnityEngine;

namespace CorteLaserCNC.Machine
{
    // Pinta la trayectoria de corte sobre la textura dinámica de la chapa 3D
    public class SheetMetalTexturePainter : MonoBehaviour
    {
        [Header("Dimensiones Físicas de la Chapa (mm)")]
        public float SheetWidthMm = 420f;
        public float SheetHeightMm = 280f;

        [Header("Resolución de Textura Dinámica")]
        public int TextureWidth = 1024;
        public int TextureHeight = 682;

        [Header("Referencias de Escena")]
        public MeshRenderer SheetMeshRenderer;
        public Transform SheetTransform;
        public Collider SheetCollider;

        private Texture2D _dynamicTexture;
        private Color32[] _basePixels;
        private Color32[] _workingPixels;
        private bool _isDirty;

        private void Awake()
        {
            if (SheetTransform == null) SheetTransform = transform;
            if (SheetMeshRenderer == null) SheetMeshRenderer = GetComponent<MeshRenderer>();
            if (SheetCollider == null) SheetCollider = GetComponent<Collider>();

            VioreBrandAssetsGenerator.EnsureAlignedTopSurfaceCubeMesh(GetComponent<MeshFilter>());

            InitializeTexture("Acero al Carbono SAE 1010", 3.2f);
        }

        // Inicializa la textura metálica y ajusta el espesor visual de la chapa
        public void InitializeTexture(string materialName, float thicknessMm)
        {
            if (SheetTransform == null) SheetTransform = transform;
            VioreBrandAssetsGenerator.EnsureAlignedTopSurfaceCubeMesh(GetComponent<MeshFilter>());

            if (_dynamicTexture == null || _dynamicTexture.width != TextureWidth || _dynamicTexture.height != TextureHeight)
            {
                _dynamicTexture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _basePixels = new Color32[TextureWidth * TextureHeight];
                _workingPixels = new Color32[TextureWidth * TextureHeight];
            }

            if (SheetMeshRenderer != null && SheetMeshRenderer.sharedMaterial != null)
            {
                Material mat = SheetMeshRenderer.material;
                mat.mainTexture = _dynamicTexture;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _dynamicTexture);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.85f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.60f);
            }

            UpdateSheetVisualThickness(thicknessMm);
            GenerateBrushedMetalBase(materialName);
            ResetToCleanSheet();
        }

        // Escala verticalmente la malla de la chapa según su espesor en milímetros
        public void UpdateSheetVisualThickness(float thicknessMm)
        {
            if (SheetTransform == null) return;
            float visualY = Mathf.Lerp(0.025f, 0.16f, Mathf.InverseLerp(0.9f, 12.0f, thicknessMm));
            Vector3 s = SheetTransform.localScale;
            SheetTransform.localScale = new Vector3(s.x, visualY, s.z);
        }

        // Genera la textura base de metal cepillado usando el color del Flyweight
        private void GenerateBrushedMetalBase(string materialName)
        {
            // Patrón Flyweight: Obtiene el color base inmutable del material compartido
            MaterialThermalFlyweight flyweight = MaterialFlyweightFactory.GetFlyweight(materialName);
            Color baseMetal = flyweight.BaseMetalColor;

            for (int y = 0; y < TextureHeight; y++)
            {
                float streak = Mathf.Sin(y * 0.72f) * 0.018f + Mathf.Cos(y * 2.3f) * 0.009f;
                for (int x = 0; x < TextureWidth; x++)
                {
                    float microNoise = ((x * 41 + y * 17) % 23) * 0.0012f - 0.013f;
                    Color c = baseMetal + new Color(streak + microNoise, streak + microNoise, streak + microNoise, 0f);

                    if (x % 64 == 0 || y % 64 == 0)
                    {
                        c = Color.Lerp(c, new Color32(0x14, 0x16, 0x19, 0xFF), 0.18f);
                    }

                    if (x < 4 || x >= TextureWidth - 4 || y < 4 || y >= TextureHeight - 4)
                    {
                        c = new Color32(0x14, 0x16, 0x19, 0xFF);
                    }

                    _basePixels[y * TextureWidth + x] = c;
                }
            }
        }

        // Restaura la textura de la chapa a su estado limpio sin cortes
        public void ResetToCleanSheet()
        {
            if (_basePixels == null || _workingPixels == null) return;
            System.Array.Copy(_basePixels, _workingPixels, _basePixels.Length);
            _dynamicTexture.SetPixels32(_workingPixels);
            _dynamicTexture.Apply(false);
            _isDirty = false;
        }

        // Convierte coordenadas CAD en milímetros a posición mundial sobre la chapa
        public Vector3 MmToWorldPosition(Vector2 pointMm)
        {
            if (SheetTransform == null) SheetTransform = transform;

            float localX = pointMm.x / Mathf.Max(1f, SheetWidthMm);
            float localZ = pointMm.y / Mathf.Max(1f, SheetHeightMm);

            return SheetTransform.TransformPoint(new Vector3(localX, 0.5f, localZ));
        }

        // Proyecta verticalmente la posición de la boquilla sobre la superficie de la chapa
        public Vector3 ProjectNozzleTipToSheetWorld(Vector3 nozzleTipWorldPos)
        {
            if (SheetTransform == null) SheetTransform = transform;

            if (SheetCollider != null)
            {
                Ray verticalRay = new Ray(nozzleTipWorldPos + Vector3.up * 0.5f, Vector3.down);
                if (SheetCollider.Raycast(verticalRay, out RaycastHit hit, 2.0f))
                {
                    return hit.point;
                }
            }

            Vector3 localNozzle = SheetTransform.InverseTransformPoint(nozzleTipWorldPos);
            localNozzle.y = 0.5f;
            return SheetTransform.TransformPoint(localNozzle);
        }

        // Convierte un punto de impacto mundial a coordenadas de píxel en la textura
        public Vector2Int WorldToSheetPixel(Vector3 worldHitPos)
        {
            if (SheetTransform == null) SheetTransform = transform;

            Vector3 local = SheetTransform.InverseTransformPoint(worldHitPos);
            float u = local.x + 0.5f;
            float v = local.z + 0.5f;

            int px = Mathf.Clamp(Mathf.RoundToInt(u * (TextureWidth - 1)), 0, TextureWidth - 1);
            int py = Mathf.Clamp(Mathf.RoundToInt(v * (TextureHeight - 1)), 0, TextureHeight - 1);
            return new Vector2Int(px, py);
        }

        // Convierte una coordenada en milímetros directamente a píxel de textura
        public Vector2Int MmToPixel(Vector2 pointMm)
        {
            Vector3 worldPos = MmToWorldPosition(pointMm);
            return WorldToSheetPixel(worldPos);
        }

        // Dibuja en la chapa las líneas guía de previsualización CAD/CAM
        public void DrawCAMPreviewToolpath(List<CNCPathSegment> segments)
        {
            ResetToCleanSheet();
            if (segments == null) return;

            Color32 g00DashColor = new Color32(0x28, 0xD1, 0x2E, 255);
            Color32 internalGuideColor = new Color32(0x22, 0xC5, 0x5E, 195);
            Color32 externalGuideColor = new Color32(0x9C, 0xA3, 0xAF, 215);

            foreach (var seg in segments)
            {
                Vector3 w0 = MmToWorldPosition(seg.StartPointMm);
                Vector3 w1 = MmToWorldPosition(seg.EndPointMm);
                Vector2Int p0 = WorldToSheetPixel(w0);
                Vector2Int p1 = WorldToSheetPixel(w1);

                if (!seg.IsLaserOn)
                {
                    DrawDashedLinePixels(p0.x, p0.y, p1.x, p1.y, g00DashColor, dashLengthPx: 9, gapLengthPx: 8);
                }
                else
                {
                    Color32 guide = seg.IsInternalContour ? internalGuideColor : externalGuideColor;
                    DrawThickLinePixels(p0.x, p0.y, p1.x, p1.y, radiusPx: 1, coreColor: guide, haloColor: guide, drawHalo: false);
                }
            }

            _dynamicTexture.SetPixels32(_workingPixels);
            _dynamicTexture.Apply(false);
        }

        // Pinta un tramo de corte entre dos puntos mundiales proyectados bajo la boquilla
        public void PaintCutBetweenWorldPoints(Vector3 fromWorldHit, Vector3 toWorldHit, CutResultState state, float kerfMm)
        {
            Vector2Int p0 = WorldToSheetPixel(fromWorldHit);
            Vector2Int p1 = WorldToSheetPixel(toWorldHit);
            PaintCutPixels(p0, p1, state, kerfMm);
        }

        // Pinta un tramo de corte entre dos coordenadas expresadas en milímetros
        public void PaintCutSubSegment(Vector2 fromMm, Vector2 toMm, CutResultState state, float kerfMm)
        {
            Vector2Int p0 = MmToPixel(fromMm);
            Vector2Int p1 = MmToPixel(toMm);
            PaintCutPixels(p0, p1, state, kerfMm);
        }

        // Aplica el color y grosor del trazo según el estado termodinámico
        private void PaintCutPixels(Vector2Int p0, Vector2Int p1, CutResultState state, float kerfMm)
        {
            switch (state)
            {
                case CutResultState.SIN_PERFORACION:
                {
                    Color32 superficialGray = new Color32(215, 220, 226, 255);
                    Color32 warmScorch = new Color32(156, 163, 175, 255);
                    DrawThickLinePixels(p0.x, p0.y, p1.x, p1.y, radiusPx: 2, coreColor: superficialGray, haloColor: warmScorch, drawHalo: true);
                    break;
                }

                case CutResultState.CORTE_OPTIMO:
                {
                    int radiusPx = Mathf.Clamp(Mathf.RoundToInt(kerfMm * 10f), 2, 3);
                    Color32 deepBlackKerf = new Color32(0x10, 0x12, 0x14, 255);
                    Color32 cleanEdge = new Color32(0x37, 0x41, 0x51, 255);
                    DrawThickLinePixels(p0.x, p0.y, p1.x, p1.y, radiusPx: radiusPx, coreColor: deepBlackKerf, haloColor: cleanEdge, drawHalo: true);
                    break;
                }

                case CutResultState.SOBREQUEMADO_ESCORIA:
                {
                    int radiusPx = Mathf.Clamp(Mathf.RoundToInt(kerfMm * 11f), 4, 7);
                    Color32 burntCore = new Color32(24, 8, 6, 255);
                    Color32 incandescentHaz = new Color32(240, 65, 20, 255);
                    DrawThickLinePixels(p0.x, p0.y, p1.x, p1.y, radiusPx: radiusPx, coreColor: burntCore, haloColor: incandescentHaz, drawHalo: true);
                    break;
                }
            }

            _isDirty = true;
        }

        // Actualiza la textura en GPU cuando hubo cambios en el frame actual
        private void LateUpdate()
        {
            if (_isDirty && _dynamicTexture != null)
            {
                _dynamicTexture.SetPixels32(_workingPixels);
                _dynamicTexture.Apply(false);
                _isDirty = false;
            }
        }

        // Traza una línea punteada mediante el algoritmo de Bresenham
        private void DrawDashedLinePixels(int x0, int y0, int x1, int y1, Color32 color, int dashLengthPx, int gapLengthPx)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            int stepCounter = 0;
            int cycle = dashLengthPx + gapLengthPx;

            while (true)
            {
                if ((stepCounter % cycle) < dashLengthPx)
                {
                    SetPixelSafe(x0, y0, color);
                    SetPixelSafe(x0 + 1, y0, color);
                }
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
                stepCounter++;
            }
        }

        // Traza una línea con grosor de sangría y halo térmico opcional
        private void DrawThickLinePixels(int x0, int y0, int x1, int y1, int radiusPx, Color32 coreColor, Color32 haloColor, bool drawHalo)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            int outerR = drawHalo ? radiusPx + 2 : radiusPx;
            int rCoreSq = radiusPx * radiusPx;
            int rOuterSq = outerR * outerR;

            while (true)
            {
                for (int oy = -outerR; oy <= outerR; oy++)
                {
                    for (int ox = -outerR; ox <= outerR; ox++)
                    {
                        int dSq = ox * ox + oy * oy;
                        if (dSq <= rCoreSq)
                        {
                            SetPixelSafe(x0 + ox, y0 + oy, coreColor);
                        }
                        else if (drawHalo && dSq <= rOuterSq)
                        {
                            int px = x0 + ox;
                            int py = y0 + oy;
                            if (px >= 0 && px < TextureWidth && py >= 0 && py < TextureHeight)
                            {
                                Color32 existing = _workingPixels[py * TextureWidth + px];
                                if (existing.r > 35 || existing.g > 35)
                                {
                                    _workingPixels[py * TextureWidth + px] = haloColor;
                                }
                            }
                        }
                    }
                }

                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        private void SetPixelSafe(int x, int y, Color32 c)
        {
            if (x >= 0 && x < TextureWidth && y >= 0 && y < TextureHeight)
            {
                _workingPixels[y * TextureWidth + x] = c;
            }
        }
    }
}
