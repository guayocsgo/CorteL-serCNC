using System;
using System.Collections.Generic;
using System.IO;
using CorteLaserCNC.CADCAM;
using UnityEngine;

namespace CorteLaserCNC.Core
{
    // Genera y almacena los recursos visuales, logotipos, placas 3D y mallas
    public static class VioreBrandAssetsGenerator
    {
        public static readonly Color GraphiteBlack = new Color32(0x14, 0x16, 0x19, 0xFF);
        public static readonly Color GraphitePanelBg = new Color32(0x14, 0x16, 0x19, 0xF8);
        public static readonly Color DarkHeaderBg = new Color32(0x0E, 0x10, 0x13, 0xFF);
        public static readonly Color BrushedSteelDark = new Color32(0x4B, 0x55, 0x63, 0xFF);
        public static readonly Color GalvanizedSteelLight = new Color32(0x9C, 0xA3, 0xAF, 0xFF);
        public static readonly Color VioreCorporateGreen = new Color32(0x22, 0xC5, 0x5E, 0xFF);
        public static readonly Color VioreNeonGreen = new Color32(0x28, 0xD1, 0x2E, 0xFF);
        public static readonly Color FactoryFloorConcrete = new Color32(0x1F, 0x29, 0x37, 0xFF);
        public static readonly Color BevelBorderSteel = new Color32(0x37, 0x41, 0x51, 0xFF);

        public const string OfficialTextureAssetPath = "Assets/Textures/Logo_Disenos_Vidoret.png";
        public const string OfficialResourceName = "Logo_Disenos_Vidoret";

        private static Texture2D _cachedLogoTexture;
        private static Sprite _cachedLogoSprite;
        private static Texture2D _cachedChassisNameplateTexture;
        private static Mesh _cachedSerratedSlatMesh;
        private static readonly Dictionary<CNCGeometryType, Sprite> _cachedShapeSprites = new Dictionary<CNCGeometryType, Sprite>();

        // Carga o crea la textura del logotipo oficial de Diseños Vidoret
        public static Texture2D GetOrCreateVidoretLogoTexture()
        {
            if (_cachedLogoTexture != null) return _cachedLogoTexture;

            string diskPath = Path.Combine(Application.dataPath, "Textures", "Logo_Disenos_Vidoret.png");
            if (!File.Exists(diskPath))
            {
                diskPath = Path.Combine(Application.dataPath, "Resources", "Logo_Disenos_Vidoret.png");
            }

            if (File.Exists(diskPath))
            {
                byte[] pngBytes = File.ReadAllBytes(diskPath);
                Texture2D rawTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = OfficialResourceName,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (ImageConversion.LoadImage(rawTex, pngBytes, false))
                {
                    rawTex.filterMode = FilterMode.Bilinear;
                    rawTex.wrapMode = TextureWrapMode.Clamp;
                    _cachedLogoTexture = rawTex;
                    return _cachedLogoTexture;
                }
            }

#if UNITY_EDITOR
            Texture2D editorTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(OfficialTextureAssetPath);
            if (editorTex != null)
            {
                _cachedLogoTexture = editorTex;
                return _cachedLogoTexture;
            }
#endif

            Texture2D resTex = Resources.Load<Texture2D>(OfficialResourceName);
            if (resTex != null)
            {
                resTex.filterMode = FilterMode.Bilinear;
                _cachedLogoTexture = resTex;
                return _cachedLogoTexture;
            }

            _cachedLogoTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = OfficialResourceName,
                filterMode = FilterMode.Bilinear
            };
            return _cachedLogoTexture;
        }

        // Convierte el logotipo oficial PNG a cadena Base64 para reportes HTML
        public static string GetVidoretLogoBase64Png()
        {
            try
            {
                string diskPath = Path.Combine(Application.dataPath, "Textures", "Logo_Disenos_Vidoret.png");
                if (!File.Exists(diskPath))
                    diskPath = Path.Combine(Application.dataPath, "Resources", "Logo_Disenos_Vidoret.png");

                if (File.Exists(diskPath))
                {
                    byte[] bytes = File.ReadAllBytes(diskPath);
                    return Convert.ToBase64String(bytes);
                }

                Texture2D tex = GetOrCreateVidoretLogoTexture();
                if (tex != null && tex.isReadable)
                {
                    return Convert.ToBase64String(tex.EncodeToPNG());
                }
            }
            catch { }
            return string.Empty;
        }

        // Carga o crea el Sprite oficial del logotipo para la interfaz
        public static Sprite GetOrCreateVidoretLogoSprite()
        {
            if (_cachedLogoSprite != null) return _cachedLogoSprite;

#if UNITY_EDITOR
            Sprite editorSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(OfficialTextureAssetPath);
            if (editorSprite != null)
            {
                _cachedLogoSprite = editorSprite;
                return _cachedLogoSprite;
            }
#endif

            Sprite resSprite = Resources.Load<Sprite>(OfficialResourceName);
            if (resSprite != null)
            {
                _cachedLogoSprite = resSprite;
                return _cachedLogoSprite;
            }

            Texture2D tex = GetOrCreateVidoretLogoTexture();
            if (tex != null)
            {
                _cachedLogoSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                _cachedLogoSprite.name = OfficialResourceName;
            }
            return _cachedLogoSprite;
        }

        // Genera la textura de placa metálica 3D con logo y nombre de marca
        public static Texture2D GetOrCreateFlushChassisNameplateTexture()
        {
            if (_cachedChassisNameplateTexture != null) return _cachedChassisNameplateTexture;

            int width = 1024;
            int height = 256;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Placa_Chasis_3D_Disenos_Vidoret",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[width * height];
            Color32 borderSteel = new Color32(0x4B, 0x55, 0x63, 255);
            Color32 greenAccent = new Color32(0x22, 0xC5, 0x5E, 255);
            Color32 metallicWhite = new Color32(0xF3, 0xF4, 0xF6, 255);

            for (int y = 0; y < height; y++)
            {
                byte brushVal = (byte)Mathf.Clamp(20 + Mathf.RoundToInt(Mathf.Sin(y * 0.8f) * 3f), 16, 28);
                Color32 plateBg = new Color32(brushVal, (byte)(brushVal + 2), (byte)(brushVal + 5), 255);

                for (int x = 0; x < width; x++)
                {
                    bool isBorder = x < 6 || x >= width - 6 || y < 6 || y >= height - 6;
                    bool isBottomGreenBar = (y >= 12 && y <= 24 && x >= 16 && x < width - 16);
                    bool isLeftGreenBar = (x >= 16 && x <= 28 && y >= 12 && y < height - 12);

                    if (isBorder)
                        pixels[y * width + x] = borderSteel;
                    else if (isBottomGreenBar || isLeftGreenBar)
                        pixels[y * width + x] = greenAccent;
                    else
                        pixels[y * width + x] = plateBg;
                }
            }

            Texture2D logoTex = GetOrCreateVidoretLogoTexture();
            if (logoTex != null && logoTex.isReadable)
            {
                int targetBox = 192;
                int startX = 44;
                int startY = 36;
                for (int ty = 0; ty < targetBox; ty++)
                {
                    float v = ty / (float)(targetBox - 1);
                    for (int tx = 0; tx < targetBox; tx++)
                    {
                        float u = tx / (float)(targetBox - 1);
                        Color lc = logoTex.GetPixelBilinear(u, v);
                        if (lc.a > 0.05f)
                        {
                            int pxIdx = (startY + ty) * width + (startX + tx);
                            Color bgCol = pixels[pxIdx];
                            pixels[pxIdx] = Color.Lerp(bgCol, new Color(lc.r, lc.g, lc.b, 1f), lc.a);
                        }
                    }
                }
            }

            DrawBitmapString(pixels, width, height, "DISEÑOS VIDORET", startX: 256, startY: 130, scale: 8, color: metallicWhite);

            DrawBitmapString(pixels, width, height, "FIBER LASER CNC SYSTEM", startX: 258, startY: 54, scale: 5, color: greenAccent);

            tex.SetPixels32(pixels);
            tex.Apply(false);
            _cachedChassisNameplateTexture = tex;
            return _cachedChassisNameplateTexture;
        }

        // Dibuja texto matricial 5x7 dentro de un arreglo de píxeles
        private static void DrawBitmapString(Color32[] pixels, int texW, int texH, string text, int startX, int startY, int scale, Color32 color)
        {
            int cursorX = startX;
            foreach (char c in text)
            {
                string[] glyph = Get5x7Glyph(c);
                int rows = glyph.Length;
                for (int row = 0; row < rows; row++)
                {
                    string line = glyph[row];
                    for (int col = 0; col < 5; col++)
                    {
                        if (line[col] == '#')
                        {
                            int px0 = cursorX + col * scale;
                            int py0 = startY + (6 - row) * scale;
                            for (int dy = 0; dy < scale; dy++)
                            {
                                for (int dx = 0; dx < scale; dx++)
                                {
                                    int x = px0 + dx;
                                    int y = py0 + dy;
                                    if (x >= 0 && x < texW && y >= 0 && y < texH)
                                        pixels[y * texW + x] = color;
                                }
                            }
                        }
                    }
                }
                cursorX += 6 * scale;
            }
        }

        private static string[] Get5x7Glyph(char c)
        {
            return char.ToUpperInvariant(c) switch
            {
                'A' => new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
                'B' => new[] { "#### ", "#   #", "#   #", "#### ", "#   #", "#   #", "#### " },
                'C' => new[] { " ####", "#    ", "#    ", "#    ", "#    ", "#    ", " ####" },
                'D' => new[] { "#### ", "#   #", "#   #", "#   #", "#   #", "#   #", "#### " },
                'E' => new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" },
                'F' => new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " },
                'I' => new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "#####" },
                'L' => new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "#    ", "#####" },
                'M' => new[] { "#   #", "## ##", "# # #", "#   #", "#   #", "#   #", "#   #" },
                'N' => new[] { "#   #", "##  #", "# # #", "#  ##", "#   #", "#   #", "#   #" },
                'Ñ' => new[] { " ### ", "     ", "#   #", "##  #", "# # #", "#  ##", "#   #" },
                'O' => new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
                'R' => new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" },
                'S' => new[] { " ####", "#    ", "#    ", " ### ", "    #", "    #", "#### " },
                'T' => new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " },
                'V' => new[] { "#   #", "#   #", "#   #", "#   #", "#   #", " # # ", "  #  " },
                'Y' => new[] { "#   #", "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  " },
                '-' => new[] { "     ", "     ", "     ", "#####", "     ", "     ", "     " },
                _   => new[] { "     ", "     ", "     ", "     ", "     ", "     ", "     " }
            };
        }

        // Limpia las texturas y sprites almacenados en caché
        public static void ClearCache()
        {
            _cachedLogoTexture = null;
            _cachedLogoSprite = null;
            _cachedChassisNameplateTexture = null;
            _cachedShapeSprites.Clear();
        }

        // Alinea las coordenadas UV de la cara superior de la chapa
        public static void EnsureAlignedTopSurfaceCubeMesh(MeshFilter meshFilter)
        {
            if (meshFilter == null || meshFilter.sharedMesh == null) return;

            Mesh src = meshFilter.sharedMesh;
            Mesh alignedMesh = UnityEngine.Object.Instantiate(src);
            alignedMesh.name = "Mesh_Chapa_UV_Alineado_Vidoret";

            Vector3[] verts = alignedMesh.vertices;
            Vector3[] norms = alignedMesh.normals;
            Vector2[] uvs = alignedMesh.uv;

            for (int i = 0; i < verts.Length; i++)
            {
                if (norms[i].y > 0.5f)
                {
                    uvs[i] = new Vector2(verts[i].x + 0.5f, verts[i].z + 0.5f);
                }
            }

            alignedMesh.uv = uvs;
            meshFilter.sharedMesh = alignedMesh;
        }

        // Genera el icono esquemático de cada pieza para el catálogo UI
        public static Sprite GetOrCreateShapePreviewSprite(CNCGeometryType type)
        {
            if (_cachedShapeSprites.TryGetValue(type, out Sprite existing) && existing != null)
                return existing;

            if (type == CNCGeometryType.PiezaCorporativaLogoDV)
            {
                Sprite logoSpr = GetOrCreateVidoretLogoSprite();
                if (logoSpr != null)
                {
                    _cachedShapeSprites[type] = logoSpr;
                    return logoSpr;
                }
            }

            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Icon_CAD_{type}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] px = new Color32[size * size];
            Color32 bg = new Color32(0x11, 0x14, 0x18, 255);
            Color32 grid = new Color32(0x1F, 0x29, 0x37, 255);
            Color32 outerCol = new Color32(0x22, 0xC5, 0x5E, 255);
            Color32 innerCol = new Color32(0x38, 0xBD, 0xF8, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    px[y * size + x] = (x % 16 == 0 || y % 16 == 0) ? grid : bg;
                }
            }

            switch (type)
            {
                case CNCGeometryType.PlacaRectangularEstandar:
                    DrawRectIcon(px, size, 20, 28, 108, 100, 3, outerCol);
                    break;

                case CNCGeometryType.BridaPerforacionCentral:
                    DrawRectIcon(px, size, 20, 26, 108, 102, 3, outerCol);
                    DrawCircleIcon(px, size, 64, 64, 22, 3, innerCol);
                    break;

                case CNCGeometryType.ChapaPerforada4Agujeros:
                    DrawRectIcon(px, size, 18, 24, 110, 104, 3, outerCol);
                    DrawCircleIcon(px, size, 38, 44, 10, 3, innerCol);
                    DrawCircleIcon(px, size, 90, 44, 10, 3, innerCol);
                    DrawCircleIcon(px, size, 90, 84, 10, 3, innerCol);
                    DrawCircleIcon(px, size, 38, 84, 10, 3, innerCol);
                    break;

                case CNCGeometryType.DiscoEngranajeCircular:
                    DrawCircleIcon(px, size, 64, 64, 42, 4, outerCol);
                    DrawCircleIcon(px, size, 64, 64, 12, 3, innerCol);
                    break;

                case CNCGeometryType.PiezaCorporativaLogoDV:
                    DrawRectIcon(px, size, 18, 24, 110, 104, 3, outerCol);
                    DrawCircleIcon(px, size, 48, 60, 18, 3, innerCol);
                    break;
            }

            tex.SetPixels32(px);
            tex.Apply(false);

            Sprite spr = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _cachedShapeSprites[type] = spr;
            return spr;
        }

        private static void DrawRectIcon(Color32[] px, int size, int x0, int y0, int x1, int y1, int thick, Color32 col)
        {
            for (int t = 0; t < thick; t++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    SetPx(px, size, x, y0 + t, col);
                    SetPx(px, size, x, y1 - t, col);
                }
                for (int y = y0; y <= y1; y++)
                {
                    SetPx(px, size, x0 + t, y, col);
                    SetPx(px, size, x1 - t, y, col);
                }
            }
        }

        private static void DrawCircleIcon(Color32[] px, int size, int cx, int cy, int r, int thick, Color32 col)
        {
            int rMinSq = (r - thick) * (r - thick);
            int rMaxSq = (r + 1) * (r + 1);
            for (int y = cy - r - 2; y <= cy + r + 2; y++)
            {
                for (int x = cx - r - 2; x <= cx + r + 2; x++)
                {
                    int dSq = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (dSq >= rMinSq && dSq <= rMaxSq)
                        SetPx(px, size, x, y, col);
                }
            }
        }

        private static void SetPx(Color32[] px, int size, int x, int y, Color32 c)
        {
            if (x >= 0 && x < size && y >= 0 && y < size)
                px[y * size + x] = c;
        }

        // Genera la malla 3D de una cuchilla dentada de la cama de corte
        public static Mesh GetOrCreateSerratedSlatMesh(float lengthZ = 2.74f, float baseHeightY = 0.065f, float toothHeightY = 0.038f, float thicknessX = 0.016f, int teethCount = 28)
        {
            if (_cachedSerratedSlatMesh != null) return _cachedSerratedSlatMesh;

            Mesh mesh = new Mesh { name = "Mesh_Cuchilla_Dentada_Slat_Vidoret" };
            int segments = Mathf.Max(8, teethCount);
            float halfX = thicknessX * 0.5f;
            float startZ = -lengthZ * 0.5f;
            float stepZ = lengthZ / segments;
            float bottomY = -(baseHeightY + toothHeightY * 0.5f);
            float valleyY = bottomY + baseHeightY;
            float peakY = valleyY + toothHeightY;

            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                float z0 = startZ + i * stepZ;
                float zMid = z0 + stepZ * 0.5f;
                float z1 = z0 + stepZ;

                Vector3 b0L = new Vector3(-halfX, bottomY, z0);
                Vector3 v0L = new Vector3(-halfX, valleyY, z0);
                Vector3 pML = new Vector3(-halfX, peakY, zMid);
                Vector3 v1L = new Vector3(-halfX, valleyY, z1);
                Vector3 b1L = new Vector3(-halfX, bottomY, z1);

                Vector3 b0R = new Vector3(halfX, bottomY, z0);
                Vector3 v0R = new Vector3(halfX, valleyY, z0);
                Vector3 pMR = new Vector3(halfX, peakY, zMid);
                Vector3 v1R = new Vector3(halfX, valleyY, z1);
                Vector3 b1R = new Vector3(halfX, bottomY, z1);

                AddQuad(verts, tris, b0L, v0L, v1L, b1L);
                AddTriangle(verts, tris, v0L, pML, v1L);

                AddQuad(verts, tris, b1R, v1R, v0R, b0R);
                AddTriangle(verts, tris, v1R, pMR, v0R);

                AddQuad(verts, tris, v0L, v0R, pMR, pML);
                AddQuad(verts, tris, pML, pMR, v1R, v1L);

                AddQuad(verts, tris, b0R, b0L, b1L, b1R);

                if (i == 0) AddQuad(verts, tris, b0L, b0R, v0R, v0L);
                if (i == segments - 1) AddQuad(verts, tris, v1L, v1R, b1R, b1L);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cachedSerratedSlatMesh = mesh;
            return mesh;
        }

        private static void AddQuad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
            t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        private static void AddTriangle(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
        }
    }
}
