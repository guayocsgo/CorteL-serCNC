using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using CorteLaserCNC.Core;
using UnityEngine;

namespace CorteLaserCNC.Database
{
    // Estados posibles del resultado termodinámico del corte
    public enum CutResultState
    {
        CORTE_OPTIMO,
        SIN_PERFORACION,
        SOBREQUEMADO_ESCORIA
    }

    // Registro de parámetros técnicos de una chapa del catálogo SQLite
    [Serializable]
    public class MaterialSpecRecord
    {
        public int ID;
        public string Material;
        public float Espesor_mm;
        public string CalibreBWG;
        public float CoeficienteAbsorcion_Eta;
        public float EnergiaMinFusion_Jmm2;
        public float EnergiaMaxOptima_Jmm2;
        public float PotenciaRecomendada_W;
        public float VelocidadRecomendada_mms;
        public string GasRecomendado;
        public float PresionRecomendada_Bar;

        public string DisplayLabel => $"{Material} | {Espesor_mm:0.00} mm ({CalibreBWG}) [{GasRecomendado}]";
    }

    // Registro histórico de un ensayo de corte ejecutado en el simulador
    [Serializable]
    public class CutTrialRecord
    {
        public int ID_Ensayo;
        public string Timestamp;
        public string GeometriaCortada;
        public string Material;
        public float Espesor_mm;
        public float Potencia_W;
        public float Velocidad_mms;
        public string GasAsistencia;
        public float PresionGas_Bar;
        public float EnergiaEfectiva_Jmm2;
        public float AnchoSangria_Kerf_mm;
        public string EstadoResultado;
        public float TiempoTotal_seg;
    }

    // Interfaz del repositorio de acceso a datos SQLite y CSV
    public interface ICNCDatabaseRepository
    {
        void InitializeDatabase();
        List<MaterialSpecRecord> GetAllMaterialSpecs();
        List<string> GetDistinctMaterials();
        List<MaterialSpecRecord> GetSpecsByMaterial(string materialName);
        MaterialSpecRecord GetSpec(string materialName, float espesorMm);
        int InsertCutTrial(CutTrialRecord record);
        List<CutTrialRecord> GetRecentTrials(int limit = 50);
        void ClearTrialHistory();
        string ExportAllToCSV();
        string GenerateAndOpenSQLHtmlReportInBrowser();
        string GetDatabaseFilePath();
        string GetCSVDirectoryPath();
        bool IsNativeSQLiteActive { get; }
    }

    // Enlace nativo P/Invoke con la librería winsqlite3.dll del sistema
    internal static class NativeWinSQLite
    {
        private const string DllName = "winsqlite3.dll";
        public const int SQLITE_OK = 0;
        public const int SQLITE_ROW = 100;
        public const int SQLITE_DONE = 101;

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
        public static extern int sqlite3_open(byte[] filename, out IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_close(IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, out IntPtr errMsg);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_step(IntPtr stmt);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern int sqlite3_column_int(IntPtr stmt, int iCol);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern double sqlite3_column_double(IntPtr stmt, int iCol);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern IntPtr sqlite3_column_text(IntPtr stmt, int iCol);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        public static extern long sqlite3_last_insert_rowid(IntPtr db);

        public static byte[] ToUtf8NullTerminated(string text)
        {
            if (string.IsNullOrEmpty(text)) return new byte[] { 0 };
            int count = Encoding.UTF8.GetByteCount(text);
            byte[] bytes = new byte[count + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            bytes[count] = 0;
            return bytes;
        }

        public static string PtrToStringUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return string.Empty;
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0) len++;
            if (len == 0) return string.Empty;
            byte[] buffer = new byte[len];
            Marshal.Copy(ptr, buffer, 0, len);
            return Encoding.UTF8.GetString(buffer);
        }
    }

    // Gestiona la base de datos relacional SQLite, respaldos CSV y reportes HTML
    public class CNCDatabaseManager : MonoBehaviour, ICNCDatabaseRepository
    {
        public static CNCDatabaseManager Instance { get; private set; }

        [Header("Configuración de Persistencia SQLite (Diseños Vidoret)")]
        [SerializeField] private string databaseFileName = "DisenosVidoret_CNC.db";

        private string _persistentDbPath;
        private string _projectMirrorDir;
        private string _catalogCsvPath;
        private string _historyCsvPath;
        private string _htmlReportPath;
        private bool _nativeSqliteAvailable = false;

        private readonly List<MaterialSpecRecord> _catalogCache = new List<MaterialSpecRecord>();
        private readonly List<CutTrialRecord> _historyCache = new List<CutTrialRecord>();
        private int _nextTrialId = 1;

        public bool IsNativeSQLiteActive => _nativeSqliteAvailable;
        public event Action<CutTrialRecord> OnNewTrialLogged;
        public event Action OnHistoryCleared;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeDatabase();
        }

        public string GetDatabaseFilePath() => _persistentDbPath;
        public string GetCSVDirectoryPath() => _projectMirrorDir;

        // Inicializa las tablas SQLite, carga los datos y exporta copias CSV
        public void InitializeDatabase()
        {
            string persistentDir = Application.persistentDataPath;
            if (!Directory.Exists(persistentDir))
                Directory.CreateDirectory(persistentDir);

            _persistentDbPath = Path.Combine(persistentDir, databaseFileName);
            _htmlReportPath = Path.Combine(persistentDir, "Reporte_SQL_Disenos_Vidoret.html");

            _projectMirrorDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Database_CNC");
            if (!Directory.Exists(_projectMirrorDir))
                Directory.CreateDirectory(_projectMirrorDir);

            _catalogCsvPath = Path.Combine(_projectMirrorDir, "Catalogo_Materiales_Espesores.csv");
            _historyCsvPath = Path.Combine(_projectMirrorDir, "Historial_Ensayos_Corte.csv");

            _catalogCache.Clear();
            _historyCache.Clear();

            List<MaterialSpecRecord> factorySeed = BuildFactoryCatalogSeed();
            _nativeSqliteAvailable = TryInitializeSQLiteTables(factorySeed);

            if (_nativeSqliteAvailable)
            {
                LoadCatalogFromSQLite();
                LoadHistoryFromSQLite();
                MirrorSqliteDbToProjectFolder();
                Debug.Log($"[Diseños Vidoret SQL] Base de datos SQLite activa en: {_persistentDbPath} ({_catalogCache.Count} materiales, {_historyCache.Count} ensayos).");
            }
            else
            {
                _catalogCache.AddRange(factorySeed);
                LoadHistoryFromCSVFallback();
            }

            ExportCatalogToCSV();
            ExportHistoryToCSV();
        }

        // Copia el archivo SQLite a la carpeta espejo del proyecto
        private void MirrorSqliteDbToProjectFolder()
        {
            try
            {
                if (File.Exists(_persistentDbPath))
                {
                    string mirrorDb = Path.Combine(_projectMirrorDir, databaseFileName);
                    File.Copy(_persistentDbPath, mirrorDb, overwrite: true);
                }
            }
            catch { }
        }

        // Crea las tablas SQLite y precarga el catálogo si está vacío
        private bool TryInitializeSQLiteTables(List<MaterialSpecRecord> seedData)
        {
            IntPtr db = IntPtr.Zero;
            try
            {
                if (NativeWinSQLite.sqlite3_open(NativeWinSQLite.ToUtf8NullTerminated(_persistentDbPath), out db) != NativeWinSQLite.SQLITE_OK)
                    return false;

                string createCatalogSql = @"
                    CREATE TABLE IF NOT EXISTS Catalogo_Materiales_Espesores (
                        ID INTEGER PRIMARY KEY,
                        Material TEXT NOT NULL,
                        Espesor_mm REAL NOT NULL,
                        CalibreBWG TEXT NOT NULL,
                        CoeficienteAbsorcion_Eta REAL NOT NULL,
                        EnergiaMinFusion_Jmm2 REAL NOT NULL,
                        EnergiaMaxOptima_Jmm2 REAL NOT NULL,
                        PotenciaRecomendada_W REAL NOT NULL,
                        VelocidadRecomendada_mms REAL NOT NULL,
                        GasRecomendado TEXT NOT NULL,
                        PresionRecomendada_Bar REAL NOT NULL
                    );";

                string createHistorySql = @"
                    CREATE TABLE IF NOT EXISTS Historial_Ensayos_Corte (
                        ID_Ensayo INTEGER PRIMARY KEY AUTOINCREMENT,
                        Timestamp TEXT NOT NULL,
                        GeometriaCortada TEXT NOT NULL,
                        Material TEXT NOT NULL,
                        Espesor_mm REAL NOT NULL,
                        Potencia_W REAL NOT NULL,
                        Velocidad_mms REAL NOT NULL,
                        GasAsistencia TEXT NOT NULL,
                        PresionGas_Bar REAL NOT NULL,
                        EnergiaEfectiva_Jmm2 REAL NOT NULL,
                        AnchoSangria_Kerf_mm REAL NOT NULL,
                        EstadoResultado TEXT NOT NULL,
                        TiempoTotal_seg REAL NOT NULL
                    );";

                ExecuteNonQuery(db, createCatalogSql);
                ExecuteNonQuery(db, createHistorySql);

                int existingCount = ExecuteScalarInt(db, "SELECT COUNT(*) FROM Catalogo_Materiales_Espesores;");
                if (existingCount < seedData.Count)
                {
                    ExecuteNonQuery(db, "DELETE FROM Catalogo_Materiales_Espesores;");
                    ExecuteNonQuery(db, "BEGIN TRANSACTION;");
                    foreach (var item in seedData)
                    {
                        string insertSql = string.Format(CultureInfo.InvariantCulture,
                            "INSERT INTO Catalogo_Materiales_Espesores (ID, Material, Espesor_mm, CalibreBWG, CoeficienteAbsorcion_Eta, EnergiaMinFusion_Jmm2, EnergiaMaxOptima_Jmm2, PotenciaRecomendada_W, VelocidadRecomendada_mms, GasRecomendado, PresionRecomendada_Bar) " +
                            "VALUES ({0}, '{1}', {2:F2}, '{3}', {4:F3}, {5:F3}, {6:F3}, {7:F1}, {8:F1}, '{9}', {10:F1});",
                            item.ID, item.Material, item.Espesor_mm, item.CalibreBWG,
                            item.CoeficienteAbsorcion_Eta, item.EnergiaMinFusion_Jmm2, item.EnergiaMaxOptima_Jmm2,
                            item.PotenciaRecomendada_W, item.VelocidadRecomendada_mms, item.GasRecomendado, item.PresionRecomendada_Bar);
                        ExecuteNonQuery(db, insertSql);
                    }
                    ExecuteNonQuery(db, "COMMIT;");
                }

                int historyCount = ExecuteScalarInt(db, "SELECT COUNT(*) FROM Historial_Ensayos_Corte;");
                if (historyCount == 0)
                {
                    string now1 = DateTime.Now.AddMinutes(-12).ToString("yyyy-MM-dd HH:mm:ss");
                    string now2 = DateTime.Now.AddMinutes(-7).ToString("yyyy-MM-dd HH:mm:ss");
                    string now3 = DateTime.Now.AddMinutes(-3).ToString("yyyy-MM-dd HH:mm:ss");

                    ExecuteNonQuery(db, $"INSERT INTO Historial_Ensayos_Corte (Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg) VALUES ('{now1}', 'Chapa Perforada Multipunto (260x180 mm / 4 Agujeros)', 'Acero al Carbono SAE 1010', 3.20, 2200, 42.0, 'O2', 1.8, 8.105, 0.198, 'CORTE_OPTIMO', 18.4);");
                    ExecuteNonQuery(db, $"INSERT INTO Historial_Ensayos_Corte (Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg) VALUES ('{now2}', 'Pieza Corporativa DV Diseños Vidoret (260x180 mm)', 'Acero Inoxidable AISI 304', 2.00, 1150, 78.0, 'N2', 13.0, 2.771, 0.089, 'SIN_PERFORACION', 11.2);");
                    ExecuteNonQuery(db, $"INSERT INTO Historial_Ensayos_Corte (Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg) VALUES ('{now3}', 'Brida Perforación Central (260x180 mm / Ø76 mm)', 'Acero al Carbono SAE 1010', 3.20, 3850, 22.0, 'O2', 2.4, 28.910, 0.540, 'SOBREQUEMADO_ESCORIA', 15.6);");
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CNCDatabaseManager] Fallback CSV activado: {ex.Message}");
                return false;
            }
            finally
            {
                if (db != IntPtr.Zero) NativeWinSQLite.sqlite3_close(db);
            }
        }

        private void ExecuteNonQuery(IntPtr db, string sql)
        {
            NativeWinSQLite.sqlite3_exec(db, NativeWinSQLite.ToUtf8NullTerminated(sql), IntPtr.Zero, IntPtr.Zero, out _);
        }

        private int ExecuteScalarInt(IntPtr db, string sql)
        {
            int result = 0;
            if (NativeWinSQLite.sqlite3_prepare_v2(db, NativeWinSQLite.ToUtf8NullTerminated(sql), -1, out IntPtr stmt, IntPtr.Zero) == NativeWinSQLite.SQLITE_OK)
            {
                if (NativeWinSQLite.sqlite3_step(stmt) == NativeWinSQLite.SQLITE_ROW)
                {
                    result = NativeWinSQLite.sqlite3_column_int(stmt, 0);
                }
                NativeWinSQLite.sqlite3_finalize(stmt);
            }
            return result;
        }

        // Lee todos los materiales del catálogo desde la tabla SQLite
        private void LoadCatalogFromSQLite()
        {
            _catalogCache.Clear();
            if (NativeWinSQLite.sqlite3_open(NativeWinSQLite.ToUtf8NullTerminated(_persistentDbPath), out IntPtr db) != NativeWinSQLite.SQLITE_OK)
                return;

            string sql = "SELECT ID, Material, Espesor_mm, CalibreBWG, CoeficienteAbsorcion_Eta, EnergiaMinFusion_Jmm2, EnergiaMaxOptima_Jmm2, PotenciaRecomendada_W, VelocidadRecomendada_mms, GasRecomendado, PresionRecomendada_Bar FROM Catalogo_Materiales_Espesores ORDER BY ID ASC;";
            if (NativeWinSQLite.sqlite3_prepare_v2(db, NativeWinSQLite.ToUtf8NullTerminated(sql), -1, out IntPtr stmt, IntPtr.Zero) == NativeWinSQLite.SQLITE_OK)
            {
                while (NativeWinSQLite.sqlite3_step(stmt) == NativeWinSQLite.SQLITE_ROW)
                {
                    _catalogCache.Add(new MaterialSpecRecord
                    {
                        ID = NativeWinSQLite.sqlite3_column_int(stmt, 0),
                        Material = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 1)),
                        Espesor_mm = (float)NativeWinSQLite.sqlite3_column_double(stmt, 2),
                        CalibreBWG = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 3)),
                        CoeficienteAbsorcion_Eta = (float)NativeWinSQLite.sqlite3_column_double(stmt, 4),
                        EnergiaMinFusion_Jmm2 = (float)NativeWinSQLite.sqlite3_column_double(stmt, 5),
                        EnergiaMaxOptima_Jmm2 = (float)NativeWinSQLite.sqlite3_column_double(stmt, 6),
                        PotenciaRecomendada_W = (float)NativeWinSQLite.sqlite3_column_double(stmt, 7),
                        VelocidadRecomendada_mms = (float)NativeWinSQLite.sqlite3_column_double(stmt, 8),
                        GasRecomendado = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 9)),
                        PresionRecomendada_Bar = (float)NativeWinSQLite.sqlite3_column_double(stmt, 10)
                    });
                }
                NativeWinSQLite.sqlite3_finalize(stmt);
            }
            NativeWinSQLite.sqlite3_close(db);
        }

        // Lee el historial reciente de ensayos desde la tabla SQLite
        private void LoadHistoryFromSQLite()
        {
            _historyCache.Clear();
            if (NativeWinSQLite.sqlite3_open(NativeWinSQLite.ToUtf8NullTerminated(_persistentDbPath), out IntPtr db) != NativeWinSQLite.SQLITE_OK)
                return;

            string sql = "SELECT ID_Ensayo, Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg FROM Historial_Ensayos_Corte ORDER BY ID_Ensayo DESC LIMIT 250;";
            if (NativeWinSQLite.sqlite3_prepare_v2(db, NativeWinSQLite.ToUtf8NullTerminated(sql), -1, out IntPtr stmt, IntPtr.Zero) == NativeWinSQLite.SQLITE_OK)
            {
                while (NativeWinSQLite.sqlite3_step(stmt) == NativeWinSQLite.SQLITE_ROW)
                {
                    var rec = new CutTrialRecord
                    {
                        ID_Ensayo = NativeWinSQLite.sqlite3_column_int(stmt, 0),
                        Timestamp = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 1)),
                        GeometriaCortada = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 2)),
                        Material = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 3)),
                        Espesor_mm = (float)NativeWinSQLite.sqlite3_column_double(stmt, 4),
                        Potencia_W = (float)NativeWinSQLite.sqlite3_column_double(stmt, 5),
                        Velocidad_mms = (float)NativeWinSQLite.sqlite3_column_double(stmt, 6),
                        GasAsistencia = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 7)),
                        PresionGas_Bar = (float)NativeWinSQLite.sqlite3_column_double(stmt, 8),
                        EnergiaEfectiva_Jmm2 = (float)NativeWinSQLite.sqlite3_column_double(stmt, 9),
                        AnchoSangria_Kerf_mm = (float)NativeWinSQLite.sqlite3_column_double(stmt, 10),
                        EstadoResultado = NativeWinSQLite.PtrToStringUtf8(NativeWinSQLite.sqlite3_column_text(stmt, 11)),
                        TiempoTotal_seg = (float)NativeWinSQLite.sqlite3_column_double(stmt, 12)
                    };
                    _historyCache.Add(rec);
                    if (rec.ID_Ensayo >= _nextTrialId) _nextTrialId = rec.ID_Ensayo + 1;
                }
                NativeWinSQLite.sqlite3_finalize(stmt);
            }
            NativeWinSQLite.sqlite3_close(db);
        }

        public List<MaterialSpecRecord> GetAllMaterialSpecs() => new List<MaterialSpecRecord>(_catalogCache);

        public List<string> GetDistinctMaterials()
        {
            List<string> list = new List<string>();
            foreach (var item in _catalogCache)
            {
                if (!list.Contains(item.Material)) list.Add(item.Material);
            }
            return list;
        }

        public List<MaterialSpecRecord> GetSpecsByMaterial(string materialName)
        {
            return _catalogCache.FindAll(m => string.Equals(m.Material, materialName, StringComparison.OrdinalIgnoreCase));
        }

        public MaterialSpecRecord GetSpec(string materialName, float espesorMm)
        {
            MaterialSpecRecord best = null;
            float minDiff = float.MaxValue;
            foreach (var item in _catalogCache)
            {
                if (string.Equals(item.Material, materialName, StringComparison.OrdinalIgnoreCase))
                {
                    float diff = Mathf.Abs(item.Espesor_mm - espesorMm);
                    if (diff < minDiff)
                    {
                        minDiff = diff;
                        best = item;
                    }
                }
            }
            return best ?? (_catalogCache.Count > 0 ? _catalogCache[0] : null);
        }

        // Inserta un nuevo ensayo de corte en SQLite y actualiza el CSV
        public int InsertCutTrial(CutTrialRecord record)
        {
            if (string.IsNullOrEmpty(record.Timestamp))
                record.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            if (_nativeSqliteAvailable)
            {
                if (NativeWinSQLite.sqlite3_open(NativeWinSQLite.ToUtf8NullTerminated(_persistentDbPath), out IntPtr db) == NativeWinSQLite.SQLITE_OK)
                {
                    string safeGeo = (record.GeometriaCortada ?? "Pieza").Replace("'", "");
                    string safeMat = (record.Material ?? "SAE 1010").Replace("'", "");
                    string safeGas = (record.GasAsistencia ?? "O2").Replace("'", "");
                    string safeState = (record.EstadoResultado ?? "CORTE_OPTIMO").Replace("'", "");

                    string sql = string.Format(CultureInfo.InvariantCulture,
                        "INSERT INTO Historial_Ensayos_Corte (Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg) " +
                        "VALUES ('{0}', '{1}', '{2}', {3:F2}, {4:F1}, {5:F1}, '{6}', {7:F1}, {8:F3}, {9:F3}, '{10}', {11:F2});",
                        record.Timestamp, safeGeo, safeMat, record.Espesor_mm, record.Potencia_W,
                        record.Velocidad_mms, safeGas, record.PresionGas_Bar,
                        record.EnergiaEfectiva_Jmm2, record.AnchoSangria_Kerf_mm, safeState, record.TiempoTotal_seg);

                    ExecuteNonQuery(db, sql);
                    record.ID_Ensayo = (int)NativeWinSQLite.sqlite3_last_insert_rowid(db);
                    NativeWinSQLite.sqlite3_close(db);
                    MirrorSqliteDbToProjectFolder();
                }
            }
            else
            {
                record.ID_Ensayo = _nextTrialId++;
            }

            _historyCache.Insert(0, record);
            ExportHistoryToCSV();
            OnNewTrialLogged?.Invoke(record);
            return record.ID_Ensayo;
        }

        public List<CutTrialRecord> GetRecentTrials(int limit = 50)
        {
            int count = Mathf.Min(limit, _historyCache.Count);
            return _historyCache.GetRange(0, count);
        }

        // Elimina todos los registros del historial de ensayos en SQLite y CSV
        public void ClearTrialHistory()
        {
            _historyCache.Clear();
            _nextTrialId = 1;
            if (_nativeSqliteAvailable && NativeWinSQLite.sqlite3_open(NativeWinSQLite.ToUtf8NullTerminated(_persistentDbPath), out IntPtr db) == NativeWinSQLite.SQLITE_OK)
            {
                ExecuteNonQuery(db, "DELETE FROM Historial_Ensayos_Corte;");
                NativeWinSQLite.sqlite3_close(db);
                MirrorSqliteDbToProjectFolder();
            }
            ExportHistoryToCSV();
            OnHistoryCleared?.Invoke();
        }

        // Exporta las tablas de catálogo e historial a archivos CSV
        public string ExportAllToCSV()
        {
            ExportCatalogToCSV();
            ExportHistoryToCSV();
            MirrorSqliteDbToProjectFolder();
            return _projectMirrorDir;
        }

        // Genera el reporte HTML con las tablas SQLite y lo abre en el navegador
        public string GenerateAndOpenSQLHtmlReportInBrowser()
        {
            if (_nativeSqliteAvailable)
            {
                LoadHistoryFromSQLite();
                LoadCatalogFromSQLite();
            }

            int totalCount = _historyCache.Count;
            int optimosCount = 0;
            int sinPerforarCount = 0;
            int sobrequemadosCount = 0;

            foreach (var r in _historyCache)
            {
                if (r.EstadoResultado == "CORTE_OPTIMO") optimosCount++;
                else if (r.EstadoResultado == "SIN_PERFORACION") sinPerforarCount++;
                else sobrequemadosCount++;
            }

            float pctOptimo = totalCount > 0 ? (optimosCount * 100f / totalCount) : 0f;
            string logoBase64 = VioreBrandAssetsGenerator.GetVidoretLogoBase64Png();
            string logoImgTag = !string.IsNullOrEmpty(logoBase64)
                ? $"<img src=\"data:image/png;base64,{logoBase64}\" alt=\"Logo DV\" style=\"width:62px;height:62px;object-fit:contain;\" />"
                : "<div style=\"width:56px;height:56px;background:#22C55E;border-radius:10px;display:flex;align-items:center;justify-content:center;font-weight:900;color:#0F172A;font-size:24px;\">dv</div>";

            StringBuilder html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"es\">");
            html.AppendLine("<head>");
            html.AppendLine("<meta charset=\"UTF-8\">");
            html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            html.AppendLine("<title>DISEÑOS VIDORET | Reporte Oficial de Base de Datos SQLite CNC</title>");
            html.AppendLine("<style>");
            html.AppendLine("  :root { --bg:#0F172A; --card:#1E293B; --border:#334155; --green:#22C55E; --green-bright:#28D12E; --text:#F8FAFC; --muted:#94A3B8; }");
            html.AppendLine("  * { box-sizing:border-box; margin:0; padding:0; font-family:'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif; }");
            html.AppendLine("  body { background-color:var(--bg); color:var(--text); padding:28px 36px; line-height:1.5; }");
            html.AppendLine("  .header { display:flex; align-items:center; justify-content:space-between; background:#141619; border:1px solid var(--border); border-bottom:3px solid var(--green); border-radius:12px; padding:18px 26px; margin-bottom:24px; box-shadow:0 10px 25px rgba(0,0,0,0.45); }");
            html.AppendLine("  .brand { display:flex; align-items:center; gap:18px; }");
            html.AppendLine("  .brand-title { font-size:24px; font-weight:800; letter-spacing:3px; color:#FFFFFF; }");
            html.AppendLine("  .brand-sub { font-size:13px; font-weight:700; letter-spacing:2px; color:var(--green); margin-top:2px; }");
            html.AppendLine("  .db-meta { text-align:right; font-family:'Consolas', monospace; font-size:12.5px; color:var(--muted); background:#0B0F17; padding:10px 16px; border-radius:8px; border:1px solid #263042; }");
            html.AppendLine("  .db-meta b { color:var(--green); }");
            html.AppendLine("  .kpi-grid { display:grid; grid-template-columns:repeat(4, 1fr); gap:16px; margin-bottom:24px; }");
            html.AppendLine("  .kpi-card { background:var(--card); border:1px solid var(--border); border-left:5px solid var(--green); border-radius:10px; padding:16px 20px; box-shadow:0 4px 12px rgba(0,0,0,0.25); }");
            html.AppendLine("  .kpi-label { font-size:12px; font-weight:700; text-transform:uppercase; letter-spacing:1.2px; color:var(--muted); }");
            html.AppendLine("  .kpi-val { font-size:28px; font-weight:800; font-family:'Consolas', monospace; margin-top:4px; }");
            html.AppendLine("  .toolbar { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:12px; background:var(--card); border:1px solid var(--border); border-radius:10px; padding:14px 20px; margin-bottom:18px; }");
            html.AppendLine("  .filter-group { display:flex; gap:8px; }");
            html.AppendLine("  .btn { background:#0F172A; color:var(--text); border:1px solid var(--border); padding:8px 16px; border-radius:6px; font-size:13.5px; font-weight:700; cursor:pointer; transition:all 0.15s; }");
            html.AppendLine("  .btn:hover, .btn.active { background:var(--green); color:#0B0F17; border-color:var(--green); }");
            html.AppendLine("  .search-box { background:#0F172A; color:var(--text); border:1px solid var(--border); padding:8px 14px; border-radius:6px; width:280px; font-size:13.5px; }");
            html.AppendLine("  .sql-banner { font-family:'Consolas', monospace; font-size:13px; background:#090D14; color:#A7F3D0; border:1px solid #1E3A2F; padding:10px 16px; border-radius:8px; margin-bottom:16px; }");
            html.AppendLine("  table { width:100%; border-collapse:collapse; background:var(--card); border-radius:10px; overflow:hidden; border:1px solid var(--border); box-shadow:0 8px 20px rgba(0,0,0,0.35); margin-bottom:32px; }");
            html.AppendLine("  thead th { background:#111827; color:var(--green); font-size:12.5px; font-weight:800; text-transform:uppercase; letter-spacing:1px; padding:14px 14px; text-align:left; border-bottom:2px solid var(--green); }");
            html.AppendLine("  tbody tr { border-bottom:1px solid #263143; transition:background 0.12s; }");
            html.AppendLine("  tbody tr:nth-child(even) { background:#182234; }");
            html.AppendLine("  tbody tr:hover { background:#233047; }");
            html.AppendLine("  td { padding:12px 14px; font-size:13.5px; }");
            html.AppendLine("  td.mono { font-family:'Consolas', monospace; font-size:14px; }");
            html.AppendLine("  .badge { display:inline-block; padding:5px 11px; border-radius:6px; font-size:12px; font-weight:800; font-family:'Consolas', monospace; letter-spacing:0.5px; }");
            html.AppendLine("  .badge-optimo { background:#14532D; color:#4ADE80; border:1px solid #22C55E; }");
            html.AppendLine("  .badge-sin { background:#713F12; color:#FDE047; border:1px solid #EAB308; }");
            html.AppendLine("  .badge-sobre { background:#7F1D1D; color:#FCA5A5; border:1px solid #EF4444; }");
            html.AppendLine("  .section-title { font-size:18px; font-weight:800; letter-spacing:1.5px; color:var(--green); margin:24px 0 12px 0; text-transform:uppercase; }");
            html.AppendLine("</style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            html.AppendLine("<div class=\"header\">");
            html.AppendLine("  <div class=\"brand\">");
            html.AppendLine($"    {logoImgTag}");
            html.AppendLine("    <div>");
            html.AppendLine("      <div class=\"brand-title\">DISEÑOS VIDORET</div>");
            html.AppendLine("      <div class=\"brand-sub\">FIBER LASER CNC SYSTEM v2.6 — REPORTE OFICIAL DE BASE DE DATOS SQLITE</div>");
            html.AppendLine("    </div>");
            html.AppendLine("  </div>");
            html.AppendLine("  <div class=\"db-meta\">");
            html.AppendLine($"    <div><b>Base de Datos SQLite:</b> {databaseFileName}</div>");
            html.AppendLine($"    <div><b>Ruta Local:</b> {_persistentDbPath.Replace("\\", "/")}</div>");
            html.AppendLine($"    <div><b>Generado:</b> {DateTime.Now:yyyy-MM-dd HH:mm:ss}</div>");
            html.AppendLine("  </div>");
            html.AppendLine("</div>");

            html.AppendLine("<div class=\"kpi-grid\">");
            html.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-label\">Total Ensayos SQL</div><div class=\"kpi-val\" style=\"color:#FFFFFF;\">{totalCount}</div></div>");
            html.AppendLine($"  <div class=\"kpi-card\" style=\"border-left-color:#22C55E;\"><div class=\"kpi-label\">Cortes Óptimos ({pctOptimo:0.0}%)</div><div class=\"kpi-val\" style=\"color:#4ADE80;\">{optimosCount}</div></div>");
            html.AppendLine($"  <div class=\"kpi-card\" style=\"border-left-color:#EAB308;\"><div class=\"kpi-label\">Fallo Sin Perforación</div><div class=\"kpi-val\" style=\"color:#FACC15;\">{sinPerforarCount}</div></div>");
            html.AppendLine($"  <div class=\"kpi-card\" style=\"border-left-color:#EF4444;\"><div class=\"kpi-label\">Alerta Sobrequemado (HAZ)</div><div class=\"kpi-val\" style=\"color:#F87171;\">{sobrequemadosCount}</div></div>");
            html.AppendLine("</div>");

            html.AppendLine("<div class=\"sql-banner\"><b>SQL QUERY EJECUTADA &gt;</b> SELECT ID_Ensayo, Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, EstadoResultado, TiempoTotal_seg FROM Historial_Ensayos_Corte ORDER BY ID_Ensayo DESC;</div>");

            html.AppendLine("<div class=\"toolbar\">");
            html.AppendLine("  <div class=\"filter-group\">");
            html.AppendLine("    <button class=\"btn active\" onclick=\"filterRows('ALL', this)\">TODOS LOS REGISTROS</button>");
            html.AppendLine("    <button class=\"btn\" onclick=\"filterRows('CORTE_OPTIMO', this)\">● SOLO ÓPTIMOS</button>");
            html.AppendLine("    <button class=\"btn\" onclick=\"filterRows('SIN_PERFORACION', this)\">▲ SIN PERFORACIÓN</button>");
            html.AppendLine("    <button class=\"btn\" onclick=\"filterRows('SOBREQUEMADO_ESCORIA', this)\">■ SOBREQUEMADO</button>");
            html.AppendLine("  </div>");
            html.AppendLine("  <div style=\"display:flex;gap:10px;align-items:center;\">");
            html.AppendLine("    <input type=\"text\" id=\"searchInput\" class=\"search-box\" placeholder=\"Buscar pieza, material o espesor...\" onkeyup=\"searchTable()\" />");
            html.AppendLine("    <button class=\"btn\" onclick=\"window.print()\">🖨 Imprimir / PDF</button>");
            html.AppendLine("  </div>");
            html.AppendLine("</div>");

            html.AppendLine("<div class=\"section-title\">TABLA SQL 1: Historial_Ensayos_Corte (Registro en Tiempo Real)</div>");
            html.AppendLine("<table id=\"trialsTable\">");
            html.AppendLine("  <thead>");
            html.AppendLine("    <tr>");
            html.AppendLine("      <th>#ID</th>");
            html.AppendLine("      <th>Fecha / Hora</th>");
            html.AppendLine("      <th>Pieza / Geometría Cortada</th>");
            html.AppendLine("      <th>Material y Espesor</th>");
            html.AppendLine("      <th>Potencia (W)</th>");
            html.AppendLine("      <th>Velocidad (mm/s)</th>");
            html.AppendLine("      <th>Gas / Presión</th>");
            html.AppendLine("      <th>Energía (J/mm²)</th>");
            html.AppendLine("      <th>Kerf (mm)</th>");
            html.AppendLine("      <th>Tiempo (s)</th>");
            html.AppendLine("      <th>Estado Resultado</th>");
            html.AppendLine("    </tr>");
            html.AppendLine("  </thead>");
            html.AppendLine("  <tbody>");

            foreach (var r in _historyCache)
            {
                string badgeClass = r.EstadoResultado switch
                {
                    "CORTE_OPTIMO" => "badge-optimo",
                    "SIN_PERFORACION" => "badge-sin",
                    _ => "badge-sobre"
                };

                string badgeText = r.EstadoResultado switch
                {
                    "CORTE_OPTIMO" => "● CORTE ÓPTIMO",
                    "SIN_PERFORACION" => "▲ SIN PERFORACIÓN",
                    _ => "■ SOBREQUEMADO"
                };

                html.AppendLine($"    <tr data-state=\"{r.EstadoResultado}\">");
                html.AppendLine($"      <td class=\"mono\" style=\"color:#22C55E;font-weight:800;\">#{r.ID_Ensayo}</td>");
                html.AppendLine($"      <td class=\"mono\" style=\"color:#94A3B8;\">{r.Timestamp}</td>");
                html.AppendLine($"      <td><b>{r.GeometriaCortada}</b></td>");
                html.AppendLine($"      <td>{r.Material} <span class=\"mono\" style=\"color:#38BDF8;font-weight:700;\">({r.Espesor_mm.ToString("0.00", CultureInfo.InvariantCulture)} mm)</span></td>");
                html.AppendLine($"      <td class=\"mono\"><b>{r.Potencia_W.ToString("0", CultureInfo.InvariantCulture)} W</b></td>");
                html.AppendLine($"      <td class=\"mono\">{r.Velocidad_mms.ToString("0.0", CultureInfo.InvariantCulture)} mm/s</td>");
                html.AppendLine($"      <td class=\"mono\">{r.GasAsistencia} @ {r.PresionGas_Bar.ToString("0.0", CultureInfo.InvariantCulture)} Bar</td>");
                html.AppendLine($"      <td class=\"mono\" style=\"color:#28D12E;font-weight:800;\">{r.EnergiaEfectiva_Jmm2.ToString("0.000", CultureInfo.InvariantCulture)} J/mm²</td>");
                html.AppendLine($"      <td class=\"mono\">{r.AnchoSangria_Kerf_mm.ToString("0.000", CultureInfo.InvariantCulture)} mm</td>");
                html.AppendLine($"      <td class=\"mono\">{r.TiempoTotal_seg.ToString("0.0", CultureInfo.InvariantCulture)} s</td>");
                html.AppendLine($"      <td><span class=\"badge {badgeClass}\">{badgeText}</span></td>");
                html.AppendLine("    </tr>");
            }

            html.AppendLine("  </tbody>");
            html.AppendLine("</table>");

            html.AppendLine("<div class=\"section-title\">TABLA SQL 2: Catalogo_Materiales_Espesores (27 Parámetros Industriales BWG Precargados)</div>");
            html.AppendLine("<table>");
            html.AppendLine("  <thead>");
            html.AppendLine("    <tr>");
            html.AppendLine("      <th>ID</th><th>Material</th><th>Espesor (mm)</th><th>Calibre BWG</th><th>Absorción (η)</th><th>E_Mín Fusión (J/mm²)</th><th>E_Máx Óptima (J/mm²)</th><th>Potencia Rec. (W)</th><th>Velocidad Rec. (mm/s)</th><th>Gas / Presión Rec.</th>");
            html.AppendLine("    </tr>");
            html.AppendLine("  </thead>");
            html.AppendLine("  <tbody>");
            foreach (var c in _catalogCache)
            {
                html.AppendLine("    <tr>");
                html.AppendLine($"      <td class=\"mono\" style=\"color:#22C55E;font-weight:700;\">#{c.ID}</td>");
                html.AppendLine($"      <td><b>{c.Material}</b></td>");
                html.AppendLine($"      <td class=\"mono\">{c.Espesor_mm.ToString("0.00", CultureInfo.InvariantCulture)} mm</td>");
                html.AppendLine($"      <td class=\"mono\">{c.CalibreBWG}</td>");
                html.AppendLine($"      <td class=\"mono\">{c.CoeficienteAbsorcion_Eta.ToString("0.00", CultureInfo.InvariantCulture)}</td>");
                html.AppendLine($"      <td class=\"mono\">{c.EnergiaMinFusion_Jmm2.ToString("0.00", CultureInfo.InvariantCulture)}</td>");
                html.AppendLine($"      <td class=\"mono\">{c.EnergiaMaxOptima_Jmm2.ToString("0.00", CultureInfo.InvariantCulture)}</td>");
                html.AppendLine($"      <td class=\"mono\"><b>{c.PotenciaRecomendada_W.ToString("0", CultureInfo.InvariantCulture)} W</b></td>");
                html.AppendLine($"      <td class=\"mono\">{c.VelocidadRecomendada_mms.ToString("0.0", CultureInfo.InvariantCulture)} mm/s</td>");
                html.AppendLine($"      <td class=\"mono\">{c.GasRecomendado} ({c.PresionRecomendada_Bar.ToString("0.0", CultureInfo.InvariantCulture)} Bar)</td>");
                html.AppendLine("    </tr>");
            }
            html.AppendLine("  </tbody>");
            html.AppendLine("</table>");

            html.AppendLine("<script>");
            html.AppendLine("  let currentStateFilter = 'ALL';");
            html.AppendLine("  function filterRows(state, btnEl) {");
            html.AppendLine("    currentStateFilter = state;");
            html.AppendLine("    document.querySelectorAll('.filter-group .btn').forEach(b => b.classList.remove('active'));");
            html.AppendLine("    btnEl.classList.add('active');");
            html.AppendLine("    applyFilters();");
            html.AppendLine("  }");
            html.AppendLine("  function searchTable() { applyFilters(); }");
            html.AppendLine("  function applyFilters() {");
            html.AppendLine("    const q = document.getElementById('searchInput').value.toLowerCase();");
            html.AppendLine("    const rows = document.querySelectorAll('#trialsTable tbody tr');");
            html.AppendLine("    rows.forEach(r => {");
            html.AppendLine("      const st = r.getAttribute('data-state');");
            html.AppendLine("      const txt = r.innerText.toLowerCase();");
            html.AppendLine("      const matchState = (currentStateFilter === 'ALL' || st === currentStateFilter);");
            html.AppendLine("      const matchText = (!q || txt.includes(q));");
            html.AppendLine("      r.style.display = (matchState && matchText) ? '' : 'none';");
            html.AppendLine("    });");
            html.AppendLine("  }");
            html.AppendLine("</script>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            string htmlContent = html.ToString();
            File.WriteAllText(_htmlReportPath, htmlContent, Encoding.UTF8);

            try
            {
                string mirrorHtml = Path.Combine(_projectMirrorDir, "Reporte_SQL_Disenos_Vidoret.html");
                File.WriteAllText(mirrorHtml, htmlContent, Encoding.UTF8);
            }
            catch { }

            string browserUrl = "file:///" + _htmlReportPath.Replace("\\", "/");
            Application.OpenURL(browserUrl);
            Debug.Log($"[Diseños Vidoret SQL] Reporte Web SQLite generado y abierto en navegador: {browserUrl}");
            return _htmlReportPath;
        }

        // Exporta el catálogo de materiales a un archivo CSV
        private void ExportCatalogToCSV()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("ID,Material,Espesor_mm,Calibre_BWG,CoeficienteAbsorcion_Eta,EnergiaMinFusion_Jmm2,EnergiaMaxOptima_Jmm2,PotenciaRecomendada_W,VelocidadRecomendada_mms,GasRecomendado,PresionRecomendada_Bar");
                foreach (var r in _catalogCache)
                {
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},\"{1}\",{2:F2},\"{3}\",{4:F3},{5:F2},{6:F2},{7:F0},{8:F1},{9},{10:F1}\n",
                        r.ID, r.Material, r.Espesor_mm, r.CalibreBWG, r.CoeficienteAbsorcion_Eta,
                        r.EnergiaMinFusion_Jmm2, r.EnergiaMaxOptima_Jmm2, r.PotenciaRecomendada_W,
                        r.VelocidadRecomendada_mms, r.GasRecomendado, r.PresionRecomendada_Bar);
                }
                File.WriteAllText(_catalogCsvPath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CNCDatabaseManager] Error exportando catálogo CSV: {e.Message}");
            }
        }

        // Exporta el historial de ensayos a un archivo CSV
        private void ExportHistoryToCSV()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("ID_Ensayo,Timestamp,GeometriaCortada,Material,Espesor_mm,Potencia_W,Velocidad_mms,GasAsistencia,PresionGas_Bar,EnergiaEfectiva_Jmm2,AnchoSangria_Kerf_mm,EstadoResultado,TiempoTotal_seg,Empresa");
                foreach (var h in _historyCache)
                {
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},\"{1}\",\"{2}\",\"{3}\",{4:F2},{5:F0},{6:F1},{7},{8:F1},{9:F3},{10:F3},{11},{12:F2},\"Diseños Vidoret\"\n",
                        h.ID_Ensayo, h.Timestamp, h.GeometriaCortada, h.Material, h.Espesor_mm,
                        h.Potencia_W, h.Velocidad_mms, h.GasAsistencia, h.PresionGas_Bar,
                        h.EnergiaEfectiva_Jmm2, h.AnchoSangria_Kerf_mm, h.EstadoResultado, h.TiempoTotal_seg);
                }
                File.WriteAllText(_historyCsvPath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CNCDatabaseManager] Error exportando historial CSV: {e.Message}");
            }
        }

        private void LoadHistoryFromCSVFallback()
        {
            if (!File.Exists(_historyCsvPath)) return;
            try
            {
                string[] lines = File.ReadAllLines(_historyCsvPath, Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] cols = lines[i].Replace("\"", "").Split(',');
                    if (cols.Length < 13) continue;
                    var rec = new CutTrialRecord
                    {
                        ID_Ensayo = int.Parse(cols[0], CultureInfo.InvariantCulture),
                        Timestamp = cols[1],
                        GeometriaCortada = cols[2],
                        Material = cols[3],
                        Espesor_mm = float.Parse(cols[4], CultureInfo.InvariantCulture),
                        Potencia_W = float.Parse(cols[5], CultureInfo.InvariantCulture),
                        Velocidad_mms = float.Parse(cols[6], CultureInfo.InvariantCulture),
                        GasAsistencia = cols[7],
                        PresionGas_Bar = float.Parse(cols[8], CultureInfo.InvariantCulture),
                        EnergiaEfectiva_Jmm2 = float.Parse(cols[9], CultureInfo.InvariantCulture),
                        AnchoSangria_Kerf_mm = float.Parse(cols[10], CultureInfo.InvariantCulture),
                        EstadoResultado = cols[11],
                        TiempoTotal_seg = float.Parse(cols[12], CultureInfo.InvariantCulture)
                    };
                    _historyCache.Add(rec);
                    if (rec.ID_Ensayo >= _nextTrialId) _nextTrialId = rec.ID_Ensayo + 1;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CNCDatabaseManager] Error leyendo CSV fallback: {e.Message}");
            }
        }

        // Construye los 27 registros industriales iniciales del catálogo
        private List<MaterialSpecRecord> BuildFactoryCatalogSeed()
        {
            List<MaterialSpecRecord> list = new List<MaterialSpecRecord>();
            int id = 1;

            float[] espesores = { 0.9f, 1.25f, 1.6f, 2.0f, 3.2f, 4.75f, 6.35f, 9.5f, 12.0f };
            string[] calibres = { "BWG 20", "BWG 18", "BWG 16", "BWG 14", "1/8\" (BWG 11)", "3/16\" (BWG 7)", "1/4\" (BWG 3)", "3/8\"", "1/2\"" };

            float[] potSae1010 = { 1000f, 1200f, 1500f, 1800f, 2200f, 2800f, 3300f, 4500f, 5500f };
            float[] velSae1010 = { 115f,  95f,   80f,   65f,   42f,   30f,   22f,   14f,   10f };
            float[] presSae1010 = { 4.0f,  3.5f,  3.0f,  2.5f,  1.8f,  1.4f,  1.2f,  1.0f,  1.0f };

            for (int i = 0; i < espesores.Length; i++)
            {
                list.Add(CreateCalibratedSpec(
                    id++, "Acero al Carbono SAE 1010", espesores[i], calibres[i],
                    eta: 0.38f, potenciaW: potSae1010[i], velocidadMms: velSae1010[i],
                    gas: "O2", presionBar: presSae1010[i]));
            }

            float[] potAisi304 = { 1200f, 1500f, 1800f, 2200f, 3000f, 3800f, 4500f, 5400f, 6000f };
            float[] velAisi304 = { 105f,  85f,   70f,   55f,   35f,   24f,   17f,   11f,   8f };
            float[] presAisi304 = { 10.0f, 11.0f, 12.0f, 13.0f, 14.0f, 15.0f, 16.0f, 18.0f, 20.0f };

            for (int i = 0; i < espesores.Length; i++)
            {
                list.Add(CreateCalibratedSpec(
                    id++, "Acero Inoxidable AISI 304", espesores[i], calibres[i],
                    eta: 0.35f, potenciaW: potAisi304[i], velocidadMms: velAisi304[i],
                    gas: "N2", presionBar: presAisi304[i]));
            }

            float[] potAlu5052 = { 1500f, 1800f, 2200f, 2600f, 3500f, 4400f, 5200f, 5800f, 6000f };
            float[] velAlu5052 = { 95f,   75f,   60f,   46f,   28f,   18f,   13f,   8f,    5.5f };
            float[] presAlu5052 = { 11.0f, 12.0f, 13.0f, 14.0f, 15.0f, 16.0f, 17.0f, 19.0f, 20.0f };

            for (int i = 0; i < espesores.Length; i++)
            {
                list.Add(CreateCalibratedSpec(
                    id++, "Aluminio 5052", espesores[i], calibres[i],
                    eta: 0.22f, potenciaW: potAlu5052[i], velocidadMms: velAlu5052[i],
                    gas: "N2", presionBar: presAlu5052[i]));
            }

            return list;
        }

        private MaterialSpecRecord CreateCalibratedSpec(
            int id, string material, float espesor, string calibre,
            float eta, float potenciaW, float velocidadMms, string gas, float presionBar)
        {
            float factorGas = ComputeNominalGasFactor(gas, presionBar);
            float eNominal = (potenciaW * eta * factorGas) / (velocidadMms * espesor);
            float eMin = Mathf.Round(eNominal * 0.78f * 100f) / 100f;
            float eMax = Mathf.Round(eNominal * 1.24f * 100f) / 100f;

            return new MaterialSpecRecord
            {
                ID = id,
                Material = material,
                Espesor_mm = espesor,
                CalibreBWG = calibre,
                CoeficienteAbsorcion_Eta = eta,
                EnergiaMinFusion_Jmm2 = eMin,
                EnergiaMaxOptima_Jmm2 = eMax,
                PotenciaRecomendada_W = potenciaW,
                VelocidadRecomendada_mms = velocidadMms,
                GasRecomendado = gas,
                PresionRecomendada_Bar = presionBar
            };
        }

        // Calcula el factor térmico nominal según el gas y la presión
        public static float ComputeNominalGasFactor(string gasType, float pressureBar)
        {
            if (string.Equals(gasType, "O2", StringComparison.OrdinalIgnoreCase))
            {
                return 1.22f + Mathf.Clamp(pressureBar, 0.5f, 10f) * 0.045f;
            }
            else
            {
                return 0.88f + Mathf.Clamp(pressureBar, 1f, 20f) * 0.015f;
            }
        }
    }
}
