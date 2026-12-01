using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CorteLaserCNC.Audio;
using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Core;
using CorteLaserCNC.Database;
using CorteLaserCNC.Machine;
using CorteLaserCNC.Patterns.Facade;
using CorteLaserCNC.PhysicsEngine;
using UnityEngine;

namespace CorteLaserCNC.UI
{
    // Controlador principal de la interfaz de usuario HMI y visor SQL
    public class CNCHMIController : MonoBehaviour
    {
        public enum SqlFilterMode
        {
            Todos = 0,
            Optimos = 1,
            Fallidos = 2
        }

        [Header("Fachada Estructural de Máquina CNC (Patrón GoF Facade)")]
        public CNCMachineFacade MachineFacade;

        [Header("Módulos Principales del Simulador Diseños Vidoret")]
        public CNCDatabaseManager DatabaseManager;
        public CNCShapeGenerator ShapeGenerator;
        public LaserPhysicsEngine PhysicsEngine;
        public SheetMetalTexturePainter SheetPainter;
        public CNCKinematicsController KinematicsController;
        public CNCIndustrialCameraController CameraController;
        public CNCAudioManager AudioManager;
        public TutorialManager TutorialController;

        [Header("Barra Superior Corporativa Diseños Vidoret y Acceso Directo a Tabla SQL")]
        public UnityEngine.UI.Image LogoVidoretHeaderImage;
        public UnityEngine.UI.Text TxtMachineConnectionStatus;
        public UnityEngine.UI.Button BtnOpenMainMenu;
        public UnityEngine.UI.Button BtnTopOpenFullSqlModal;
        public UnityEngine.UI.Button BtnToggleFreeView;
        public UnityEngine.UI.Text TxtToggleFreeViewLabel;

        [Header("Botones de Vistas de Cámara (Barra Superior)")]
        public UnityEngine.UI.Button BtnCamIso;
        public UnityEngine.UI.Button BtnCamTop2D;
        public UnityEngine.UI.Button BtnCamSideSparks;
        public UnityEngine.UI.Button BtnCamFollowNozzle;

        [Header("Panel Lateral Derecho por Pestañas")]
        public GameObject RightTabbedPanelRoot;
        public UnityEngine.UI.Button BtnTab1PiezaChapa;
        public UnityEngine.UI.Button BtnTab2ParametrosLaser;
        public UnityEngine.UI.Button BtnTab3RegistroDB;
        public GameObject Tab1ContentRoot;
        public GameObject Tab2ContentRoot;
        public GameObject Tab3ContentRoot;

        [Header("Pestaña 1: [FORMAS DE CORTE] (5 Botones Visuales Grandes + Chapa SQLite)")]
        public UnityEngine.UI.Dropdown MaterialDropdown;
        public UnityEngine.UI.Dropdown ThicknessDropdown;
        public UnityEngine.UI.Button BtnLoadFactoryParams;

        public UnityEngine.UI.Button[] ShapeCatalogButtons = new UnityEngine.UI.Button[5];
        public UnityEngine.UI.Image[] ShapeCatalogButtonBgs = new UnityEngine.UI.Image[5];
        public CNCGeometryType SelectedGeometryType = CNCGeometryType.ChapaPerforada4Agujeros;

        public UnityEngine.UI.InputField InputAnchoRectMm;
        public UnityEngine.UI.InputField InputLargoRectMm;
        public UnityEngine.UI.InputField InputRadioInternoMm;
        public UnityEngine.UI.Button BtnPreviewCAD;

        [Header("Pestaña 2: [PARÁMETROS LÁSER] (Sliders Grandes + Botones +/-)")]
        public UnityEngine.UI.Slider SliderPotenciaW;
        public UnityEngine.UI.Text TxtPotenciaValue;
        public UnityEngine.UI.Button BtnPotenciaMinus;
        public UnityEngine.UI.Button BtnPotenciaPlus;

        public UnityEngine.UI.Slider SliderVelocidadMms;
        public UnityEngine.UI.Text TxtVelocidadValue;
        public UnityEngine.UI.Button BtnVelocidadMinus;
        public UnityEngine.UI.Button BtnVelocidadPlus;

        public UnityEngine.UI.Slider SliderPresionBar;
        public UnityEngine.UI.Text TxtPresionValue;
        public UnityEngine.UI.Button BtnPresionMinus;
        public UnityEngine.UI.Button BtnPresionPlus;

        public UnityEngine.UI.Dropdown GasTypeDropdown;
        public UnityEngine.UI.Slider SliderSimSpeed;
        public UnityEngine.UI.Text TxtSimSpeedValue;

        public UnityEngine.UI.Button BtnPresetSinPerforacion;
        public UnityEngine.UI.Button BtnPresetOptimo;
        public UnityEngine.UI.Button BtnPresetSobrequemado;

        [Header("Pestaña 3: [BASE DE DATOS SQL] (Resumen Lateral + Botón Abrir Ventana SQL Completa)")]
        public UnityEngine.UI.Button BtnFilterAll;
        public UnityEngine.UI.Button BtnFilterOptimal;
        public UnityEngine.UI.Button BtnFilterFailed;
        public UnityEngine.UI.Text TxtSqlCountSummary;
        public RectTransform SqlTableRowsContainer;
        public UnityEngine.UI.Button BtnOpenSqlWebReport;
        public UnityEngine.UI.Button BtnExportCSV;
        public UnityEngine.UI.Button BtnClearHistory;
        public GameObject ExportToastBannerRoot;
        public UnityEngine.UI.Text TxtExportToastBanner;

        [Header("Ventana Completa de Base de Datos SQL DENTRO del Simulador (FullScreenSqlModal)")]
        public GameObject FullScreenSqlModalRoot;
        public UnityEngine.UI.Image LogoVidoretFullSqlImage;
        public UnityEngine.UI.Button BtnCloseFullScreenSql;
        public UnityEngine.UI.Button BtnFullSqlTable1History;
        public UnityEngine.UI.Button BtnFullSqlTable2Catalog;
        public UnityEngine.UI.Button BtnFullSqlFilterAll;
        public UnityEngine.UI.Button BtnFullSqlFilterOptimos;
        public UnityEngine.UI.Button BtnFullSqlFilterFallidos;
        public UnityEngine.UI.Button BtnFullSqlExportCsv;
        public UnityEngine.UI.Button BtnFullSqlClearHistory;
        public UnityEngine.UI.Text TxtFullSqlQueryBanner;
        public UnityEngine.UI.Text TxtFullSqlKpiTotal;
        public UnityEngine.UI.Text TxtFullSqlKpiOptimos;
        public UnityEngine.UI.Text TxtFullSqlKpiSinPerforar;
        public UnityEngine.UI.Text TxtFullSqlKpiSobrequemado;
        public UnityEngine.UI.Text TxtFullSqlColumnHeader;
        public RectTransform FullSqlRowsContainer;

        [Header("Barra Inferior de Telemetría Grande (4 Tarjetas Espaciadas)")]
        public GameObject BottomTelemetryBarRoot;
        public UnityEngine.UI.Image Card1StatusIndicatorBg;
        public UnityEngine.UI.Text TxtCard1StatusMain;
        public UnityEngine.UI.Text TxtCard1StatusSub;

        public UnityEngine.UI.Text TxtCard2EnergyMain;
        public UnityEngine.UI.Text TxtCard2EnergySub;

        public UnityEngine.UI.Text TxtCard3KerfMain;
        public UnityEngine.UI.Text TxtCard3CoordsSub;

        public UnityEngine.UI.Button BtnGiantStartPauseCut;
        public UnityEngine.UI.Image BtnGiantStartPauseBg;
        public UnityEngine.UI.Text TxtGiantStartPauseLabel;
        public UnityEngine.UI.Button BtnBottomResetCut;
        public UnityEngine.UI.Slider ProgressBarCut;

        [Header("Mini Menú Principal de Inicio (MainMenuPanel)")]
        public GameObject MainMenuPanelRoot;
        public UnityEngine.UI.Image LogoVidoretMainMenuImage;
        public UnityEngine.UI.Button BtnMenuStartSimulator;
        public UnityEngine.UI.Button BtnMenuOpenSqlDatabase;
        public UnityEngine.UI.Button BtnMenuGuidedTutorial;
        public UnityEngine.UI.Button BtnMenuOptionsAudio;
        public UnityEngine.UI.Button BtnMenuQuit;

        [Header("Modal de Opciones y Audio (OptionsModalPanel)")]
        public GameObject OptionsModalPanelRoot;
        public UnityEngine.UI.Image LogoVidoretOptionsImage;
        public UnityEngine.UI.Slider SliderOptMasterVol;
        public UnityEngine.UI.Text TxtOptMasterVolValue;
        public UnityEngine.UI.Slider SliderOptLaserVol;
        public UnityEngine.UI.Text TxtOptLaserVolValue;
        public UnityEngine.UI.Slider SliderOptAmbientVol;
        public UnityEngine.UI.Text TxtOptAmbientVolValue;
        public UnityEngine.UI.Toggle ToggleOptMuteAll;
        public UnityEngine.UI.Slider SliderOptCamSensitivity;
        public UnityEngine.UI.Text TxtOptCamSensitivityValue;
        public UnityEngine.UI.Button BtnCloseOptionsModal;

        private List<string> _materialsList = new List<string>();
        private List<MaterialSpecRecord> _currentMaterialSpecs = new List<MaterialSpecRecord>();
        private bool _suppressSliderEvents = false;
        private bool _isFreeViewMode = false;
        private int _activeTabIndex = 0;
        private SqlFilterMode _activeSqlFilter = SqlFilterMode.Todos;
        private int _activeFullSqlTableIndex = 0;
        private Coroutine _toastCoroutine;
        private Font _cachedTableFont;

        // Inicializa fuentes, eventos de botones, menús desplegables y tablas SQL
        private void Start()
        {
            _cachedTableFont = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Segoe UI", "Arial" }, 14);
            if (_cachedTableFont == null) _cachedTableFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureFacade();
            RefreshOfficialVidoretLogos();
            BindUIEvents();
            PopulateDatabaseDropdowns();
            ApplySelectedMaterialAndThickness(loadFactorySliders: true);
            SelectShapeFromCatalog(CNCGeometryType.ChapaPerforada4Agujeros);
            RefreshHistoryTableUI();
            SyncAudioOptionsUI();

            SwitchRightPanelTab(0);
            ShowMainMenu(true);
        }

        // Patrón Facade: Obtiene o crea la instancia de la fachada de la máquina
        private CNCMachineFacade EnsureFacade()
        {
            if (MachineFacade == null)
            {
                MachineFacade = FindFirstObjectByType<CNCMachineFacade>();
                if (MachineFacade == null)
                {
                    GameObject host = DatabaseManager != null ? DatabaseManager.gameObject : gameObject;
                    MachineFacade = host.AddComponent<CNCMachineFacade>();
                }
            }
            MachineFacade.DatabaseSubsystem = DatabaseManager;
            MachineFacade.ShapeGeneratorSubsystem = ShapeGenerator;
            MachineFacade.PhysicsSubsystem = PhysicsEngine;
            MachineFacade.SheetPainterSubsystem = SheetPainter;
            MachineFacade.KinematicsSubsystem = KinematicsController;
            MachineFacade.AudioSubsystem = AudioManager;
            return MachineFacade;
        }

        // Aplica el logotipo oficial de Diseños Vidoret en los paneles UI
        public void RefreshOfficialVidoretLogos()
        {
            Sprite officialLogo = VioreBrandAssetsGenerator.GetOrCreateVidoretLogoSprite();
            if (officialLogo == null) return;

            ApplyOfficialLogoToImage(LogoVidoretHeaderImage, officialLogo);
            ApplyOfficialLogoToImage(LogoVidoretMainMenuImage, officialLogo);
            ApplyOfficialLogoToImage(LogoVidoretOptionsImage, officialLogo);
            ApplyOfficialLogoToImage(LogoVidoretFullSqlImage, officialLogo);
            if (TutorialController != null)
            {
                ApplyOfficialLogoToImage(TutorialController.LogoVidoretTutorialImage, officialLogo);
            }
        }

        private static void ApplyOfficialLogoToImage(UnityEngine.UI.Image img, Sprite sprite)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = Color.white;
        }

        // Conecta todos los botones, sliders y selectores de la interfaz
        private void BindUIEvents()
        {
            if (BtnOpenMainMenu != null)
                BtnOpenMainMenu.onClick.AddListener(() => { PlayClick(); ShowMainMenu(true); });

            if (BtnTopOpenFullSqlModal != null)
                BtnTopOpenFullSqlModal.onClick.AddListener(() => { PlayClick(); ShowFullScreenSqlModal(true); });

            if (BtnToggleFreeView != null)
                BtnToggleFreeView.onClick.AddListener(() => { PlayClick(); SetFreeViewMode(!_isFreeViewMode); });

            if (BtnTab1PiezaChapa != null)
                BtnTab1PiezaChapa.onClick.AddListener(() => { PlayClick(); SwitchRightPanelTab(0); });
            if (BtnTab2ParametrosLaser != null)
                BtnTab2ParametrosLaser.onClick.AddListener(() => { PlayClick(); SwitchRightPanelTab(1); });
            if (BtnTab3RegistroDB != null)
                BtnTab3RegistroDB.onClick.AddListener(() => { PlayClick(); SwitchRightPanelTab(2); });

            if (ShapeCatalogButtons != null)
            {
                for (int i = 0; i < ShapeCatalogButtons.Length; i++)
                {
                    int capturedIdx = i;
                    if (ShapeCatalogButtons[i] != null)
                    {
                        ShapeCatalogButtons[i].onClick.AddListener(() =>
                        {
                            PlayClick();
                            SelectShapeFromCatalog((CNCGeometryType)capturedIdx);
                        });
                    }
                }
            }

            if (BtnPreviewCAD != null)
                BtnPreviewCAD.onClick.AddListener(() => { PlayClick(); RefreshCADPreview(); });

            if (InputAnchoRectMm != null)
                InputAnchoRectMm.onEndEdit.AddListener(_ => RefreshCADPreview());
            if (InputLargoRectMm != null)
                InputLargoRectMm.onEndEdit.AddListener(_ => RefreshCADPreview());
            if (InputRadioInternoMm != null)
                InputRadioInternoMm.onEndEdit.AddListener(_ => RefreshCADPreview());

            if (MaterialDropdown != null)
                MaterialDropdown.onValueChanged.AddListener(_ => { PlayClick(); OnMaterialDropdownChanged(); });
            if (ThicknessDropdown != null)
                ThicknessDropdown.onValueChanged.AddListener(_ => { PlayClick(); ApplySelectedMaterialAndThickness(loadFactorySliders: false); });
            if (BtnLoadFactoryParams != null)
                BtnLoadFactoryParams.onClick.AddListener(() => { PlayClick(); ApplySelectedMaterialAndThickness(loadFactorySliders: true); });

            if (SliderPotenciaW != null)
                SliderPotenciaW.onValueChanged.AddListener(_ => OnLiveSliderEdited());
            if (BtnPotenciaMinus != null)
                BtnPotenciaMinus.onClick.AddListener(() => AdjustSlider(SliderPotenciaW, -100f));
            if (BtnPotenciaPlus != null)
                BtnPotenciaPlus.onClick.AddListener(() => AdjustSlider(SliderPotenciaW, 100f));

            if (SliderVelocidadMms != null)
                SliderVelocidadMms.onValueChanged.AddListener(_ => OnLiveSliderEdited());
            if (BtnVelocidadMinus != null)
                BtnVelocidadMinus.onClick.AddListener(() => AdjustSlider(SliderVelocidadMms, -5f));
            if (BtnVelocidadPlus != null)
                BtnVelocidadPlus.onClick.AddListener(() => AdjustSlider(SliderVelocidadMms, 5f));

            if (SliderPresionBar != null)
                SliderPresionBar.onValueChanged.AddListener(_ => OnLiveSliderEdited());
            if (BtnPresionMinus != null)
                BtnPresionMinus.onClick.AddListener(() => AdjustSlider(SliderPresionBar, -0.5f));
            if (BtnPresionPlus != null)
                BtnPresionPlus.onClick.AddListener(() => AdjustSlider(SliderPresionBar, 0.5f));

            if (GasTypeDropdown != null)
                GasTypeDropdown.onValueChanged.AddListener(_ => { PlayClick(); OnLiveSliderEdited(); });

            if (SliderSimSpeed != null)
            {
                SliderSimSpeed.onValueChanged.AddListener(val =>
                {
                    if (KinematicsController != null) KinematicsController.SimulationTimeScale = val;
                    if (TxtSimSpeedValue != null) TxtSimSpeedValue.text = $"{val:0.0}x";
                });
            }

            if (BtnPresetSinPerforacion != null)
                BtnPresetSinPerforacion.onClick.AddListener(() => { PlayClick(); ApplyLiveDemoNoPierce(); });
            if (BtnPresetOptimo != null)
                BtnPresetOptimo.onClick.AddListener(() => { PlayClick(); ApplySelectedMaterialAndThickness(loadFactorySliders: true); });
            if (BtnPresetSobrequemado != null)
                BtnPresetSobrequemado.onClick.AddListener(() => { PlayClick(); ApplyLiveDemoOverburn(); });

            if (BtnGiantStartPauseCut != null)
                BtnGiantStartPauseCut.onClick.AddListener(OnGiantStartPauseButtonClicked);

            if (BtnBottomResetCut != null)
                BtnBottomResetCut.onClick.AddListener(() => EnsureFacade().StopAndResetCuttingJob());

            if (BtnCamIso != null)
                BtnCamIso.onClick.AddListener(() => { PlayClick(); CameraController?.SetIsometricView(); });
            if (BtnCamTop2D != null)
                BtnCamTop2D.onClick.AddListener(() => { PlayClick(); CameraController?.SetTopDownCADView(); });
            if (BtnCamSideSparks != null)
                BtnCamSideSparks.onClick.AddListener(() => { PlayClick(); CameraController?.SetSideSparksView(); });
            if (BtnCamFollowNozzle != null)
                BtnCamFollowNozzle.onClick.AddListener(() => { PlayClick(); CameraController?.ToggleNozzleFollowView(); });

            if (BtnFilterAll != null)
                BtnFilterAll.onClick.AddListener(() => { PlayClick(); SetSqlFilter(SqlFilterMode.Todos); });
            if (BtnFilterOptimal != null)
                BtnFilterOptimal.onClick.AddListener(() => { PlayClick(); SetSqlFilter(SqlFilterMode.Optimos); });
            if (BtnFilterFailed != null)
                BtnFilterFailed.onClick.AddListener(() => { PlayClick(); SetSqlFilter(SqlFilterMode.Fallidos); });

            if (BtnOpenSqlWebReport != null)
            {
                BtnOpenSqlWebReport.onClick.AddListener(() =>
                {
                    PlayClick();
                    ShowFullScreenSqlModal(true);
                });
            }

            if (BtnExportCSV != null)
            {
                BtnExportCSV.onClick.AddListener(() =>
                {
                    EnsureFacade().ExportDatabaseBackupCSV();
                    ShowInAppExportToast("✔ Exportado correctamente (Respaldo SQL / CSV guardado)");
                });
            }

            if (BtnClearHistory != null)
            {
                BtnClearHistory.onClick.AddListener(() =>
                {
                    EnsureFacade().ClearDatabaseHistory();
                    ShowInAppExportToast("✔ Registro histórico reiniciado");
                });
            }

            if (BtnCloseFullScreenSql != null)
                BtnCloseFullScreenSql.onClick.AddListener(() => { PlayClick(); ShowFullScreenSqlModal(false); });

            if (BtnFullSqlTable1History != null)
                BtnFullSqlTable1History.onClick.AddListener(() => { PlayClick(); SwitchFullSqlTableMode(0); });

            if (BtnFullSqlTable2Catalog != null)
                BtnFullSqlTable2Catalog.onClick.AddListener(() => { PlayClick(); SwitchFullSqlTableMode(1); });

            if (BtnFullSqlFilterAll != null)
                BtnFullSqlFilterAll.onClick.AddListener(() => { PlayClick(); _activeFullSqlTableIndex = 0; SetSqlFilter(SqlFilterMode.Todos); });

            if (BtnFullSqlFilterOptimos != null)
                BtnFullSqlFilterOptimos.onClick.AddListener(() => { PlayClick(); _activeFullSqlTableIndex = 0; SetSqlFilter(SqlFilterMode.Optimos); });

            if (BtnFullSqlFilterFallidos != null)
                BtnFullSqlFilterFallidos.onClick.AddListener(() => { PlayClick(); _activeFullSqlTableIndex = 0; SetSqlFilter(SqlFilterMode.Fallidos); });

            if (BtnFullSqlExportCsv != null)
            {
                BtnFullSqlExportCsv.onClick.AddListener(() =>
                {
                    PlayClick();
                    DatabaseManager?.ExportAllToCSV();
                    if (TxtFullSqlQueryBanner != null)
                        TxtFullSqlQueryBanner.text = "<b><color=#22C55E>✔ RESPALDO CSV Y BASE DE DATOS SQLITE GUARDADOS CORRECTAMENTE EN DISCO</color></b>";
                });
            }

            if (BtnFullSqlClearHistory != null)
            {
                BtnFullSqlClearHistory.onClick.AddListener(() =>
                {
                    PlayClick();
                    DatabaseManager?.ClearTrialHistory();
                    RefreshFullScreenSqlModalUI();
                });
            }

            if (BtnMenuStartSimulator != null)
                BtnMenuStartSimulator.onClick.AddListener(() =>
                {
                    PlayClick();
                    ShowMainMenu(false);
                });

            if (BtnMenuOpenSqlDatabase != null)
                BtnMenuOpenSqlDatabase.onClick.AddListener(() =>
                {
                    PlayClick();
                    ShowMainMenu(false);
                    ShowFullScreenSqlModal(true);
                });

            if (BtnMenuGuidedTutorial != null)
                BtnMenuGuidedTutorial.onClick.AddListener(() =>
                {
                    PlayClick();
                    ShowMainMenu(false);
                    TutorialController?.StartTutorial();
                });

            if (BtnMenuOptionsAudio != null)
                BtnMenuOptionsAudio.onClick.AddListener(() =>
                {
                    PlayClick();
                    ShowOptionsModal(true);
                });

            if (BtnMenuQuit != null)
                BtnMenuQuit.onClick.AddListener(() =>
                {
                    PlayClick();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });

            if (BtnCloseOptionsModal != null)
                BtnCloseOptionsModal.onClick.AddListener(() => { PlayClick(); ShowOptionsModal(false); });

            if (SliderOptMasterVol != null)
            {
                SliderOptMasterVol.onValueChanged.AddListener(v =>
                {
                    AudioManager?.SetMasterVolume(v);
                    if (TxtOptMasterVolValue != null) TxtOptMasterVolValue.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
            }

            if (SliderOptLaserVol != null)
            {
                SliderOptLaserVol.onValueChanged.AddListener(v =>
                {
                    AudioManager?.SetLaserAndMotorsVolume(v);
                    if (TxtOptLaserVolValue != null) TxtOptLaserVolValue.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
            }

            if (SliderOptAmbientVol != null)
            {
                SliderOptAmbientVol.onValueChanged.AddListener(v =>
                {
                    AudioManager?.SetAmbientFactoryVolume(v);
                    if (TxtOptAmbientVolValue != null) TxtOptAmbientVolValue.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
            }

            if (ToggleOptMuteAll != null)
            {
                ToggleOptMuteAll.onValueChanged.AddListener(muted =>
                {
                    AudioManager?.SetMuted(muted);
                });
            }

            if (SliderOptCamSensitivity != null)
            {
                SliderOptCamSensitivity.onValueChanged.AddListener(v =>
                {
                    if (CameraController != null) CameraController.OrbitSensitivity = v;
                    if (TxtOptCamSensitivityValue != null) TxtOptCamSensitivityValue.text = $"{v:0.0}x";
                });
            }

            if (DatabaseManager != null)
            {
                DatabaseManager.OnNewTrialLogged += _ =>
                {
                    RefreshHistoryTableUI();
                    if (FullScreenSqlModalRoot != null && FullScreenSqlModalRoot.activeSelf)
                        RefreshFullScreenSqlModalUI();
                };
                DatabaseManager.OnHistoryCleared += () =>
                {
                    RefreshHistoryTableUI();
                    if (FullScreenSqlModalRoot != null && FullScreenSqlModalRoot.activeSelf)
                        RefreshFullScreenSqlModalUI();
                };
            }

            if (PhysicsEngine != null)
            {
                PhysicsEngine.OnPhysicsEvaluated += UpdateThermodynamicUI;
            }
        }

        private void PlayClick()
        {
            if (AudioManager != null) AudioManager.PlayUIClick();
            else CNCAudioManager.Instance?.PlayUIClick();
        }

        private void AdjustSlider(UnityEngine.UI.Slider slider, float delta)
        {
            PlayClick();
            if (slider == null) return;
            slider.value = Mathf.Clamp(slider.value + delta, slider.minValue, slider.maxValue);
        }

        // Muestra u oculta la ventana completa de base de datos SQL
        public void ShowFullScreenSqlModal(bool show)
        {
            if (FullScreenSqlModalRoot == null) return;
            FullScreenSqlModalRoot.SetActive(show);
            if (show)
            {
                RefreshFullScreenSqlModalUI();
            }
        }

        // Cambia entre la tabla de historial y la tabla de catálogo
        public void SwitchFullSqlTableMode(int tableIdx)
        {
            _activeFullSqlTableIndex = Mathf.Clamp(tableIdx, 0, 1);
            RefreshFullScreenSqlModalUI();
        }

        // Selecciona una pieza del catálogo y actualiza la vista previa
        public void SelectShapeFromCatalog(CNCGeometryType shapeType)
        {
            SelectedGeometryType = shapeType;

            if (ShapeCatalogButtonBgs != null)
            {
                for (int i = 0; i < ShapeCatalogButtonBgs.Length; i++)
                {
                    if (ShapeCatalogButtonBgs[i] == null) continue;
                    bool isSelected = (i == (int)shapeType);
                    ShapeCatalogButtonBgs[i].color = isSelected
                        ? new Color32(0x16, 0x4E, 0x2B, 0xFF)
                        : new Color32(0x1B, 0x22, 0x2D, 0xFF);

                    var outline = ShapeCatalogButtonBgs[i].GetComponent<UnityEngine.UI.Outline>();
                    if (outline != null)
                    {
                        outline.effectColor = isSelected
                            ? VioreBrandAssetsGenerator.VioreCorporateGreen
                            : VioreBrandAssetsGenerator.BevelBorderSteel;
                        outline.effectDistance = isSelected ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
                    }
                }
            }

            RefreshCADPreview();
        }

        // Filtra las filas SQL por estado óptimo, fallido o todos
        public void SetSqlFilter(SqlFilterMode filterMode)
        {
            _activeSqlFilter = filterMode;

            Color activeCol = VioreBrandAssetsGenerator.VioreCorporateGreen;
            Color inactiveCol = new Color32(0x1F, 0x29, 0x37, 0xFF);

            if (BtnFilterAll != null)
                BtnFilterAll.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Todos) ? activeCol : inactiveCol;
            if (BtnFilterOptimal != null)
                BtnFilterOptimal.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Optimos) ? activeCol : inactiveCol;
            if (BtnFilterFailed != null)
                BtnFilterFailed.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Fallidos) ? activeCol : inactiveCol;

            if (BtnFullSqlFilterAll != null)
                BtnFullSqlFilterAll.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Todos) ? activeCol : inactiveCol;
            if (BtnFullSqlFilterOptimos != null)
                BtnFullSqlFilterOptimos.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Optimos) ? activeCol : inactiveCol;
            if (BtnFullSqlFilterFallidos != null)
                BtnFullSqlFilterFallidos.GetComponent<UnityEngine.UI.Image>().color = (filterMode == SqlFilterMode.Fallidos) ? activeCol : inactiveCol;

            RefreshHistoryTableUI();
            if (FullScreenSqlModalRoot != null && FullScreenSqlModalRoot.activeSelf)
                RefreshFullScreenSqlModalUI();
        }

        private void ShowInAppExportToast(string message)
        {
            if (ExportToastBannerRoot == null) return;
            if (TxtExportToastBanner != null) TxtExportToastBanner.text = "<b>" + message + "</b>";
            ExportToastBannerRoot.SetActive(true);

            if (_toastCoroutine != null) StopCoroutine(_toastCoroutine);
            _toastCoroutine = StartCoroutine(HideToastAfterDelay(3.2f));
        }

        private IEnumerator HideToastAfterDelay(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (ExportToastBannerRoot != null)
                ExportToastBannerRoot.SetActive(false);
        }

        // Patrón Facade: Inicia o pausa el corte a través de la fachada
        private void OnGiantStartPauseButtonClicked()
        {
            EnsureFacade().StartOrTogglePauseCuttingJob(ReadCADParametersFromUI());
        }

        // Cambia la pestaña activa del panel lateral derecho
        public void SwitchRightPanelTab(int tabIndex)
        {
            _activeTabIndex = Mathf.Clamp(tabIndex, 0, 2);

            if (Tab1ContentRoot != null) Tab1ContentRoot.SetActive(_activeTabIndex == 0);
            if (Tab2ContentRoot != null) Tab2ContentRoot.SetActive(_activeTabIndex == 1);
            if (Tab3ContentRoot != null) Tab3ContentRoot.SetActive(_activeTabIndex == 2);

            Color activeTabCol = VioreBrandAssetsGenerator.VioreCorporateGreen;
            Color inactiveTabCol = new Color32(0x1F, 0x29, 0x37, 0xFF);

            if (BtnTab1PiezaChapa != null)
                BtnTab1PiezaChapa.GetComponent<UnityEngine.UI.Image>().color = (_activeTabIndex == 0) ? activeTabCol : inactiveTabCol;
            if (BtnTab2ParametrosLaser != null)
                BtnTab2ParametrosLaser.GetComponent<UnityEngine.UI.Image>().color = (_activeTabIndex == 1) ? activeTabCol : inactiveTabCol;
            if (BtnTab3RegistroDB != null)
                BtnTab3RegistroDB.GetComponent<UnityEngine.UI.Image>().color = (_activeTabIndex == 2) ? activeTabCol : inactiveTabCol;

            if (_activeTabIndex == 2)
                RefreshHistoryTableUI();
        }

        public void SetFreeViewMode(bool freeView)
        {
            _isFreeViewMode = freeView;
            if (RightTabbedPanelRoot != null)
                RightTabbedPanelRoot.SetActive(!_isFreeViewMode);

            if (TxtToggleFreeViewLabel != null)
            {
                TxtToggleFreeViewLabel.text = _isFreeViewMode
                    ? "<b>👁 MOSTRAR PANELES</b>"
                    : "<b>👁 VISTA LIBRE</b>";
            }
        }

        public void ShowMainMenu(bool show)
        {
            if (MainMenuPanelRoot != null)
                MainMenuPanelRoot.SetActive(show);

            if (CameraController != null)
            {
                CameraController.AutoOrbitInMenu = show;
                if (!show) CameraController.SetIsometricView(keepAutoOrbit: false);
            }
        }

        public void ShowOptionsModal(bool show)
        {
            if (OptionsModalPanelRoot != null)
            {
                OptionsModalPanelRoot.SetActive(show);
                if (show) SyncAudioOptionsUI();
            }
        }

        private void SyncAudioOptionsUI()
        {
            if (AudioManager == null) AudioManager = CNCAudioManager.Instance;
            if (AudioManager == null) return;

            if (SliderOptMasterVol != null) SliderOptMasterVol.SetValueWithoutNotify(AudioManager.MasterVolume);
            if (TxtOptMasterVolValue != null) TxtOptMasterVolValue.text = $"{Mathf.RoundToInt(AudioManager.MasterVolume * 100f)}%";

            if (SliderOptLaserVol != null) SliderOptLaserVol.SetValueWithoutNotify(AudioManager.LaserAndMotorsVolume);
            if (TxtOptLaserVolValue != null) TxtOptLaserVolValue.text = $"{Mathf.RoundToInt(AudioManager.LaserAndMotorsVolume * 100f)}%";

            if (SliderOptAmbientVol != null) SliderOptAmbientVol.SetValueWithoutNotify(AudioManager.AmbientFactoryVolume);
            if (TxtOptAmbientVolValue != null) TxtOptAmbientVolValue.text = $"{Mathf.RoundToInt(AudioManager.AmbientFactoryVolume * 100f)}%";

            if (ToggleOptMuteAll != null) ToggleOptMuteAll.SetIsOnWithoutNotify(AudioManager.IsMuted);
        }

        private void PopulateDatabaseDropdowns()
        {
            if (DatabaseManager == null) return;

            _materialsList = DatabaseManager.GetDistinctMaterials();
            if (MaterialDropdown != null)
            {
                MaterialDropdown.ClearOptions();
                MaterialDropdown.AddOptions(_materialsList);
                MaterialDropdown.value = 0;
            }

            if (GasTypeDropdown != null)
            {
                GasTypeDropdown.ClearOptions();
                GasTypeDropdown.AddOptions(new List<string> { "O2 (Oxígeno Exotérmico)", "N2 (Nitrógeno Alta Presión)" });
            }

            PopulateThicknessDropdownForCurrentMaterial(defaultIndex: 4);
        }

        private void OnMaterialDropdownChanged()
        {
            int prevThickIdx = ThicknessDropdown != null ? ThicknessDropdown.value : 4;
            PopulateThicknessDropdownForCurrentMaterial(prevThickIdx);
            ApplySelectedMaterialAndThickness(loadFactorySliders: true);
        }

        private void PopulateThicknessDropdownForCurrentMaterial(int defaultIndex)
        {
            if (DatabaseManager == null || MaterialDropdown == null || ThicknessDropdown == null) return;
            if (_materialsList.Count == 0) return;

            string matName = _materialsList[Mathf.Clamp(MaterialDropdown.value, 0, _materialsList.Count - 1)];
            _currentMaterialSpecs = DatabaseManager.GetSpecsByMaterial(matName);

            List<string> options = new List<string>();
            foreach (var s in _currentMaterialSpecs)
            {
                options.Add($"{s.Espesor_mm:0.00} mm ({s.CalibreBWG}) — {s.PotenciaRecomendada_W:0}W / {s.VelocidadRecomendada_mms:0}mm/s [{s.GasRecomendado}]");
            }

            ThicknessDropdown.ClearOptions();
            ThicknessDropdown.AddOptions(options);
            ThicknessDropdown.value = Mathf.Clamp(defaultIndex, 0, Mathf.Max(0, options.Count - 1));
        }

        // Aplica el material y espesor elegidos a través de la fachada
        public void ApplySelectedMaterialAndThickness(bool loadFactorySliders)
        {
            if (_currentMaterialSpecs == null || _currentMaterialSpecs.Count == 0) return;
            int idx = ThicknessDropdown != null ? Mathf.Clamp(ThicknessDropdown.value, 0, _currentMaterialSpecs.Count - 1) : 0;
            MaterialSpecRecord spec = _currentMaterialSpecs[idx];

            if (loadFactorySliders)
            {
                _suppressSliderEvents = true;
                if (SliderPotenciaW != null) SliderPotenciaW.value = spec.PotenciaRecomendada_W;
                if (SliderVelocidadMms != null) SliderVelocidadMms.value = spec.VelocidadRecomendada_mms;
                if (SliderPresionBar != null) SliderPresionBar.value = spec.PresionRecomendada_Bar;
                if (GasTypeDropdown != null) GasTypeDropdown.value = spec.GasRecomendado == "O2" ? 0 : 1;
                _suppressSliderEvents = false;
            }

            EnsureFacade().ApplyMaterialSpec(spec, loadFactorySliders, ReadCADParametersFromUI());
            SyncSliderLabels();
        }

        // Envía los cambios de los sliders en vivo a la fachada
        private void OnLiveSliderEdited()
        {
            if (_suppressSliderEvents || PhysicsEngine == null) return;

            float powerW = SliderPotenciaW != null ? SliderPotenciaW.value : PhysicsEngine.CurrentPowerW;
            float speedMms = SliderVelocidadMms != null ? SliderVelocidadMms.value : PhysicsEngine.CurrentSpeedMms;
            float pressBar = SliderPresionBar != null ? SliderPresionBar.value : PhysicsEngine.CurrentGasPressureBar;
            string gasType = (GasTypeDropdown != null && GasTypeDropdown.value == 0) ? "O2" : "N2";

            SyncSliderLabels();
            EnsureFacade().UpdateLiveCuttingParameters(powerW, speedMms, pressBar, gasType);
        }

        private void SyncSliderLabels()
        {
            if (TxtPotenciaValue != null && SliderPotenciaW != null)
                TxtPotenciaValue.text = $"{SliderPotenciaW.value:0} W";
            if (TxtVelocidadValue != null && SliderVelocidadMms != null)
                TxtVelocidadValue.text = $"{SliderVelocidadMms.value:0.0} mm/s";
            if (TxtPresionValue != null && SliderPresionBar != null)
                TxtPresionValue.text = $"{SliderPresionBar.value:0.0} Bar";
        }

        private void ApplyLiveDemoNoPierce()
        {
            if (PhysicsEngine == null || PhysicsEngine.ActiveMaterialSpec == null) return;
            var spec = PhysicsEngine.ActiveMaterialSpec;
            _suppressSliderEvents = true;
            if (SliderPotenciaW != null) SliderPotenciaW.value = Mathf.Max(500f, spec.PotenciaRecomendada_W * 0.52f);
            if (SliderVelocidadMms != null) SliderVelocidadMms.value = Mathf.Min(150f, spec.VelocidadRecomendada_mms * 1.65f);
            _suppressSliderEvents = false;
            OnLiveSliderEdited();
        }

        private void ApplyLiveDemoOverburn()
        {
            if (PhysicsEngine == null || PhysicsEngine.ActiveMaterialSpec == null) return;
            var spec = PhysicsEngine.ActiveMaterialSpec;
            _suppressSliderEvents = true;
            if (SliderPotenciaW != null) SliderPotenciaW.value = Mathf.Min(6000f, spec.PotenciaRecomendada_W * 1.45f);
            if (SliderVelocidadMms != null) SliderVelocidadMms.value = Mathf.Max(5f, spec.VelocidadRecomendada_mms * 0.48f);
            _suppressSliderEvents = false;
            OnLiveSliderEdited();
        }

        // Lee las dimensiones ingresadas en la UI para generar la pieza
        public CADGeometryParameters ReadCADParametersFromUI()
        {
            CADGeometryParameters p = new CADGeometryParameters
            {
                GeometryType = SelectedGeometryType,
                AnchoRectanguloMm = ParseFloatInput(InputAnchoRectMm, 260f, 50f, 380f),
                LargoRectanguloMm = ParseFloatInput(InputLargoRectMm, 180f, 50f, 240f),
                RadioCirculoInternoMm = ParseFloatInput(InputRadioInternoMm, 24f, 6f, 80f)
            };
            p.DiametroDiscoMm = Mathf.Clamp(p.AnchoRectanguloMm, 60f, 240f);
            p.CantidadAgujeros = 4;
            return p;
        }

        private float ParseFloatInput(UnityEngine.UI.InputField field, float fallback, float min, float max)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.text)) return fallback;
            if (float.TryParse(field.text.Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
            {
                return Mathf.Clamp(val, min, max);
            }
            return fallback;
        }

        public void RefreshCADPreview()
        {
            EnsureFacade().PreviewCADTrajectory(ReadCADParametersFromUI());
            UpdateLiveMachineTelemetryUI();
        }

        private void Update()
        {
            UpdateLiveMachineTelemetryUI();
        }

        // Actualiza las tarjetas inferiores con el diagnóstico termodinámico en vivo
        private void UpdateThermodynamicUI(ThermodynamicEvaluation eval)
        {
            if (Card1StatusIndicatorBg != null)
            {
                Card1StatusIndicatorBg.color = eval.Estado switch
                {
                    CutResultState.CORTE_OPTIMO => new Color32(0x16, 0x65, 0x34, 0xFF),
                    CutResultState.SIN_PERFORACION => new Color32(0x85, 0x4D, 0x0E, 0xFF),
                    _ => new Color32(0x99, 0x1B, 0x1B, 0xFF)
                };
            }

            if (TxtCard1StatusMain != null)
            {
                TxtCard1StatusMain.text = eval.Estado switch
                {
                    CutResultState.CORTE_OPTIMO => "<b>● CORTE ÓPTIMO</b>",
                    CutResultState.SIN_PERFORACION => "<b>▲ SIN PERFORACIÓN</b>",
                    _ => "<b>■ SOBREQUEMADO (HAZ)</b>"
                };
            }

            if (TxtCard1StatusSub != null)
            {
                TxtCard1StatusSub.text = eval.Estado switch
                {
                    CutResultState.CORTE_OPTIMO => "Penetración limpia | Chispas abajo",
                    CutResultState.SIN_PERFORACION => "Falta energía | Rebote superior",
                    _ => "Exceso térmico | Escoria adherida"
                };
            }

            if (TxtCard2EnergyMain != null)
            {
                TxtCard2EnergyMain.text = $"<b>{eval.EnergiaEfectiva_Jmm2:0.00} J/mm²</b>";
            }

            if (TxtCard2EnergySub != null)
            {
                TxtCard2EnergySub.text = $"Rango Óptimo BD: [{eval.EnergiaMinFusion_Jmm2:0.0} – {eval.EnergiaMaxOptima_Jmm2:0.0} J/mm²]";
            }

            if (TxtCard3KerfMain != null)
            {
                TxtCard3KerfMain.text = $"<b>{eval.AnchoSangria_Kerf_mm:0.000} mm</b>";
            }
        }

        // Actualiza las coordenadas del cabezal y el progreso del corte
        private void UpdateLiveMachineTelemetryUI()
        {
            if (KinematicsController == null) return;

            if (ProgressBarCut != null)
                ProgressBarCut.value = KinematicsController.ProgramProgress01;

            if (TxtMachineConnectionStatus != null)
            {
                if (KinematicsController.IsRunning && !KinematicsController.IsPaused)
                    TxtMachineConnectionStatus.text = "<b><color=#28D12E>● ONLINE - CORTANDO</color></b>";
                else if (KinematicsController.IsRunning && KinematicsController.IsPaused)
                    TxtMachineConnectionStatus.text = "<b><color=#FACC15>● EN PAUSA (HOLD)</color></b>";
                else
                    TxtMachineConnectionStatus.text = "<b><color=#22C55E>● ONLINE - READY</color></b>";
            }

            if (TxtCard3CoordsSub != null)
            {
                Vector2 pos = KinematicsController.CurrentHeadPositionMm;
                var seg = KinematicsController.CurrentSegment;
                string gMode = (seg != null && seg.IsLaserOn) ? "G01/G02 ON" : "G00 OFF";
                TxtCard3CoordsSub.text = $"X:{pos.x:0.0} Y:{pos.y:0.0}mm ({gMode})";
            }

            if (TxtGiantStartPauseLabel != null && BtnGiantStartPauseBg != null)
            {
                if (!KinematicsController.IsRunning)
                {
                    TxtGiantStartPauseLabel.text = "<b>▶ INICIAR CORTE</b>";
                    BtnGiantStartPauseBg.color = VioreBrandAssetsGenerator.VioreCorporateGreen;
                }
                else if (KinematicsController.IsPaused)
                {
                    TxtGiantStartPauseLabel.text = "<b>▶ REANUDAR CORTE</b>";
                    BtnGiantStartPauseBg.color = VioreBrandAssetsGenerator.VioreCorporateGreen;
                }
                else
                {
                    TxtGiantStartPauseLabel.text = $"<b>⏸ PAUSAR ({KinematicsController.ProgramProgress01 * 100f:0}%)</b>";
                    BtnGiantStartPauseBg.color = new Color32(0xD9, 0x77, 0x06, 0xFF);
                }
            }
        }

        // Actualiza la tabla resumida de ensayos en la pestaña lateral
        public void RefreshHistoryTableUI()
        {
            if (DatabaseManager == null || SqlTableRowsContainer == null) return;

            for (int i = SqlTableRowsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(SqlTableRowsContainer.GetChild(i).gameObject);
            }

            var allRecords = DatabaseManager.GetRecentTrials(50);
            List<CutTrialRecord> filtered = new List<CutTrialRecord>();

            foreach (var r in allRecords)
            {
                bool isOptimo = r.EstadoResultado == "CORTE_OPTIMO";
                if (_activeSqlFilter == SqlFilterMode.Optimos && !isOptimo) continue;
                if (_activeSqlFilter == SqlFilterMode.Fallidos && isOptimo) continue;
                filtered.Add(r);
            }

            if (TxtSqlCountSummary != null)
            {
                TxtSqlCountSummary.text = $"<b>Mostrando {filtered.Count} de {allRecords.Count} registros SQL</b>";
            }

            float rowHeight = 52f;
            float spacing = 4f;
            float totalHeight = Mathf.Max(340f, filtered.Count * (rowHeight + spacing) + 12f);
            SqlTableRowsContainer.sizeDelta = new Vector2(0f, totalHeight);

            if (filtered.Count == 0)
            {
                CreateEmptyNoticeRow(SqlTableRowsContainer, "No hay registros SQL para el filtro seleccionado.\nInicie un corte o ajuste los parámetros en vivo para registrar ensayos.");
                return;
            }

            for (int i = 0; i < filtered.Count; i++)
            {
                CreateVisualSqlTableRow(SqlTableRowsContainer, filtered[i], i, rowHeight, spacing);
            }
        }

        // Actualiza la ventana SQL de pantalla completa dentro del simulador
        public void RefreshFullScreenSqlModalUI()
        {
            if (DatabaseManager == null || FullSqlRowsContainer == null) return;

            for (int i = FullSqlRowsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(FullSqlRowsContainer.GetChild(i).gameObject);
            }

            var allTrials = DatabaseManager.GetRecentTrials(100);
            int optimos = 0, sinPerforar = 0, sobrequemado = 0;
            foreach (var r in allTrials)
            {
                if (r.EstadoResultado == "CORTE_OPTIMO") optimos++;
                else if (r.EstadoResultado == "SIN_PERFORACION") sinPerforar++;
                else sobrequemado++;
            }

            float pctOpt = allTrials.Count > 0 ? (optimos * 100f / allTrials.Count) : 0f;
            if (TxtFullSqlKpiTotal != null) TxtFullSqlKpiTotal.text = $"<b>{allTrials.Count}</b>";
            if (TxtFullSqlKpiOptimos != null) TxtFullSqlKpiOptimos.text = $"<b>{optimos} ({pctOpt:0}%)</b>";
            if (TxtFullSqlKpiSinPerforar != null) TxtFullSqlKpiSinPerforar.text = $"<b>{sinPerforar}</b>";
            if (TxtFullSqlKpiSobrequemado != null) TxtFullSqlKpiSobrequemado.text = $"<b>{sobrequemado}</b>";

            Color activeTabCol = VioreBrandAssetsGenerator.VioreCorporateGreen;
            Color inactiveTabCol = new Color32(0x1F, 0x29, 0x37, 0xFF);

            if (BtnFullSqlTable1History != null)
                BtnFullSqlTable1History.GetComponent<UnityEngine.UI.Image>().color = (_activeFullSqlTableIndex == 0) ? activeTabCol : inactiveTabCol;
            if (BtnFullSqlTable2Catalog != null)
                BtnFullSqlTable2Catalog.GetComponent<UnityEngine.UI.Image>().color = (_activeFullSqlTableIndex == 1) ? activeTabCol : inactiveTabCol;

            if (_activeFullSqlTableIndex == 0)
            {
                if (TxtFullSqlQueryBanner != null)
                {
                    TxtFullSqlQueryBanner.text =
                        $"<b><color=#22C55E>SQLITE ACTIVO ({DatabaseManager.GetDatabaseFilePath()}) &gt;</color></b>  " +
                        "SELECT ID_Ensayo, Timestamp, GeometriaCortada, Material, Espesor_mm, Potencia_W, Velocidad_mms, GasAsistencia, PresionGas_Bar, EnergiaEfectiva_Jmm2, AnchoSangria_Kerf_mm, TiempoTotal_seg, EstadoResultado FROM Historial_Ensayos_Corte ORDER BY ID_Ensayo DESC;";
                }

                if (TxtFullSqlColumnHeader != null)
                {
                    TxtFullSqlColumnHeader.text =
                        "<b><color=#22C55E> #ID</color>  | FECHA Y HORA        | PIEZA / GEOMETRÍA CORTADA             | MATERIAL Y ESPESOR         | POTENCIA | VELOCIDAD | GAS / PRESIÓN | ENERGÍA (J/mm²) | KERF (mm) | TIEMPO | ESTADO RESULTADO</b>";
                }

                List<CutTrialRecord> filtered = new List<CutTrialRecord>();
                foreach (var r in allTrials)
                {
                    bool isOpt = r.EstadoResultado == "CORTE_OPTIMO";
                    if (_activeSqlFilter == SqlFilterMode.Optimos && !isOpt) continue;
                    if (_activeSqlFilter == SqlFilterMode.Fallidos && isOpt) continue;
                    filtered.Add(r);
                }

                float rowH = 48f;
                float gap = 4f;
                FullSqlRowsContainer.sizeDelta = new Vector2(0f, Mathf.Max(480f, filtered.Count * (rowH + gap) + 16f));

                if (filtered.Count == 0)
                {
                    CreateEmptyNoticeRow(FullSqlRowsContainer, "No hay registros en Historial_Ensayos_Corte para el filtro seleccionado.");
                    return;
                }

                for (int i = 0; i < filtered.Count; i++)
                {
                    CreateFullWidthHistorySqlRow(FullSqlRowsContainer, filtered[i], i, rowH, gap);
                }
            }
            else
            {
                if (TxtFullSqlQueryBanner != null)
                {
                    TxtFullSqlQueryBanner.text =
                        $"<b><color=#22C55E>SQLITE ACTIVO ({DatabaseManager.GetDatabaseFilePath()}) &gt;</color></b>  " +
                        "SELECT ID, Material, Espesor_mm, CalibreBWG, CoeficienteAbsorcion_Eta, EnergiaMinFusion_Jmm2, EnergiaMaxOptima_Jmm2, PotenciaRecomendada_W, VelocidadRecomendada_mms, GasRecomendado, PresionRecomendada_Bar FROM Catalogo_Materiales_Espesores ORDER BY ID ASC;";
                }

                if (TxtFullSqlColumnHeader != null)
                {
                    TxtFullSqlColumnHeader.text =
                        "<b><color=#22C55E> #ID</color>  | MATERIAL INDUSTRIAL             | ESPESOR (mm) | CALIBRE BWG     | ABSORCIÓN (η) | E_MÍN FUSIÓN | E_MÁX ÓPTIMA | POTENCIA REC. | VELOCIDAD REC. | GAS / PRESIÓN RECOMENDADA</b>";
                }

                var specs = DatabaseManager.GetAllMaterialSpecs();
                float rowH = 46f;
                float gap = 4f;
                FullSqlRowsContainer.sizeDelta = new Vector2(0f, Mathf.Max(480f, specs.Count * (rowH + gap) + 16f));

                for (int i = 0; i < specs.Count; i++)
                {
                    CreateFullWidthCatalogSqlRow(FullSqlRowsContainer, specs[i], i, rowH, gap);
                }
            }
        }

        private void CreateFullWidthHistorySqlRow(RectTransform parent, CutTrialRecord r, int index, float rowHeight, float spacing)
        {
            float yPos = -6f - index * (rowHeight + spacing);

            GameObject rowGo = new GameObject($"FullSQL_HistoryRow_{r.ID_Ensayo}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rowGo.transform.SetParent(parent, false);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, yPos);
            rowRt.sizeDelta = new Vector2(-12f, rowHeight);

            rowGo.GetComponent<UnityEngine.UI.Image>().color = (index % 2 == 0)
                ? new Color32(0x16, 0x1B, 0x24, 0xFF)
                : new Color32(0x1E, 0x25, 0x32, 0xFF);

            var outline = rowGo.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color32(0x2D, 0x37, 0x48, 0xFF);
            outline.effectDistance = new Vector2(1f, -1f);

            string shortMat = (r.Material ?? "SAE 1010")
                .Replace("Acero al Carbono ", "")
                .Replace("Acero Inoxidable ", "");

            CreateRowCellText(rowGo.transform, "C1_ID", $"<b><color=#22C55E>#{r.ID_Ensayo}</color></b>", 0.005f, 0.045f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C2_Time", $"<color=#9CA3AF>{r.Timestamp}</color>", 0.045f, 0.165f, TextAnchor.MiddleLeft, 14);
            CreateRowCellText(rowGo.transform, "C3_Piece", $"<b>{r.GeometriaCortada}</b>", 0.165f, 0.395f, TextAnchor.MiddleLeft, 14);
            CreateRowCellText(rowGo.transform, "C4_Mat", $"<b>{shortMat}</b> <color=#38BDF8>({r.Espesor_mm:0.00} mm)</color>", 0.395f, 0.545f, TextAnchor.MiddleLeft, 14);
            CreateRowCellText(rowGo.transform, "C5_Pow", $"<b>{r.Potencia_W:0} W</b>", 0.545f, 0.610f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C6_Vel", $"{r.Velocidad_mms:0.0} mm/s", 0.610f, 0.675f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C7_Gas", $"{r.GasAsistencia} @ {r.PresionGas_Bar:0.0} B", 0.675f, 0.750f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C8_En", $"<b><color=#28D12E>{r.EnergiaEfectiva_Jmm2:0.000} J/mm²</color></b>", 0.750f, 0.835f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C9_Kerf", $"{r.AnchoSangria_Kerf_mm:0.000} mm", 0.835f, 0.890f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C10_Time", $"{r.TiempoTotal_seg:0.0} s", 0.890f, 0.925f, TextAnchor.MiddleCenter, 14);

            GameObject badgeGo = new GameObject("Badge_Estado", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            badgeGo.transform.SetParent(rowGo.transform, false);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.926f, 0.14f);
            badgeRt.anchorMax = new Vector2(0.995f, 0.86f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;

            Color32 badgeColor;
            string badgeLabel;
            if (r.EstadoResultado == "CORTE_OPTIMO")
            {
                badgeColor = new Color32(0x16, 0x65, 0x34, 0xFF);
                badgeLabel = "● ÓPTIMO";
            }
            else if (r.EstadoResultado == "SIN_PERFORACION")
            {
                badgeColor = new Color32(0x85, 0x4D, 0x0E, 0xFF);
                badgeLabel = "▲ SIN PERFORAR";
            }
            else
            {
                badgeColor = new Color32(0x99, 0x1B, 0x1B, 0xFF);
                badgeLabel = "■ SOBREQUEMADO";
            }

            badgeGo.GetComponent<UnityEngine.UI.Image>().color = badgeColor;
            CreateRowCellText(badgeGo.transform, "Txt_Badge", $"<b>{badgeLabel}</b>", 0f, 1f, TextAnchor.MiddleCenter, 12);
        }

        private void CreateFullWidthCatalogSqlRow(RectTransform parent, MaterialSpecRecord c, int index, float rowHeight, float spacing)
        {
            float yPos = -6f - index * (rowHeight + spacing);

            GameObject rowGo = new GameObject($"FullSQL_CatalogRow_{c.ID}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rowGo.transform.SetParent(parent, false);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, yPos);
            rowRt.sizeDelta = new Vector2(-12f, rowHeight);

            rowGo.GetComponent<UnityEngine.UI.Image>().color = (index % 2 == 0)
                ? new Color32(0x16, 0x1B, 0x24, 0xFF)
                : new Color32(0x1E, 0x25, 0x32, 0xFF);

            CreateRowCellText(rowGo.transform, "C1_ID", $"<b><color=#22C55E>#{c.ID}</color></b>", 0.005f, 0.045f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C2_Mat", $"<b>{c.Material}</b>", 0.045f, 0.245f, TextAnchor.MiddleLeft, 15);
            CreateRowCellText(rowGo.transform, "C3_Thick", $"<b><color=#38BDF8>{c.Espesor_mm:0.00} mm</color></b>", 0.245f, 0.335f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C4_Bwg", c.CalibreBWG, 0.335f, 0.435f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C5_Eta", $"η = {c.CoeficienteAbsorcion_Eta:0.00}", 0.435f, 0.525f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C6_EMin", $"{c.EnergiaMinFusion_Jmm2:0.00} J/mm²", 0.525f, 0.615f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C7_EMax", $"{c.EnergiaMaxOptima_Jmm2:0.00} J/mm²", 0.615f, 0.705f, TextAnchor.MiddleCenter, 14);
            CreateRowCellText(rowGo.transform, "C8_Pow", $"<b><color=#28D12E>{c.PotenciaRecomendada_W:0} W</color></b>", 0.705f, 0.795f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C9_Vel", $"<b>{c.VelocidadRecomendada_mms:0.0} mm/s</b>", 0.795f, 0.885f, TextAnchor.MiddleCenter, 15);
            CreateRowCellText(rowGo.transform, "C10_Gas", $"<b>{c.GasRecomendado}</b> ({c.PresionRecomendada_Bar:0.0} Bar)", 0.885f, 0.995f, TextAnchor.MiddleCenter, 14);
        }

        private void CreateEmptyNoticeRow(RectTransform parent, string msg)
        {
            GameObject emptyGo = new GameObject("Empty_Row_Notice", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            emptyGo.transform.SetParent(parent, false);
            RectTransform rt = emptyGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -30f);
            rt.sizeDelta = new Vector2(-24f, 120f);

            UnityEngine.UI.Text t = emptyGo.GetComponent<UnityEngine.UI.Text>();
            t.font = _cachedTableFont;
            t.fontSize = 17;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color32(0x9C, 0xA3, 0xAF, 0xFF);
            t.text = msg;
        }

        private void CreateVisualSqlTableRow(RectTransform parent, CutTrialRecord r, int index, float rowHeight, float spacing)
        {
            float yPos = -6f - index * (rowHeight + spacing);

            GameObject rowGo = new GameObject($"SQL_Row_{r.ID_Ensayo}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rowGo.transform.SetParent(parent, false);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, yPos);
            rowRt.sizeDelta = new Vector2(-10f, rowHeight);

            UnityEngine.UI.Image rowBg = rowGo.GetComponent<UnityEngine.UI.Image>();
            rowBg.color = (index % 2 == 0)
                ? new Color32(0x16, 0x1A, 0x22, 0xFF)
                : new Color32(0x1D, 0x23, 0x2E, 0xFF);

            var outline = rowGo.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color32(0x2D, 0x37, 0x48, 0xFF);
            outline.effectDistance = new Vector2(1f, -1f);

            string shortTime = r.Timestamp != null && r.Timestamp.Length >= 19
                ? r.Timestamp.Substring(11, 8)
                : r.Timestamp;

            string shortPiece = r.GeometriaCortada ?? "Pieza";
            if (shortPiece.Length > 22) shortPiece = shortPiece.Substring(0, 20) + "..";

            string shortMat = (r.Material ?? "SAE 1010")
                .Replace("Acero al Carbono ", "")
                .Replace("Acero Inoxidable ", "");

            CreateRowCellText(rowGo.transform, "Col_ID_Time",
                $"<b><color=#22C55E>#{r.ID_Ensayo}</color></b>\n<size=12><color=#9CA3AF>{shortTime}</color></size>",
                0.01f, 0.13f, TextAnchor.MiddleLeft);

            CreateRowCellText(rowGo.transform, "Col_Piece_Mat",
                $"<b>{shortPiece}</b>\n<size=13><color=#9CA3AF>{shortMat} ({r.Espesor_mm:0.00} mm)</color></size>",
                0.14f, 0.48f, TextAnchor.MiddleLeft);

            CreateRowCellText(rowGo.transform, "Col_Power_Speed",
                $"<b>{r.Potencia_W:0} W</b>\n<size=13><color=#9CA3AF>{r.Velocidad_mms:0.0} mm/s</color></size>",
                0.49f, 0.65f, TextAnchor.MiddleCenter);

            CreateRowCellText(rowGo.transform, "Col_Energy",
                $"<b><color=#28D12E>{r.EnergiaEfectiva_Jmm2:0.00}</color></b>\n<size=12><color=#9CA3AF>J/mm²</color></size>",
                0.66f, 0.78f, TextAnchor.MiddleCenter);

            GameObject badgeGo = new GameObject("Badge_Estado", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            badgeGo.transform.SetParent(rowGo.transform, false);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.79f, 0.15f);
            badgeRt.anchorMax = new Vector2(0.985f, 0.85f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;

            Color32 badgeColor;
            string badgeLabel;
            if (r.EstadoResultado == "CORTE_OPTIMO")
            {
                badgeColor = new Color32(0x16, 0x65, 0x34, 0xFF);
                badgeLabel = "● ÓPTIMO";
            }
            else if (r.EstadoResultado == "SIN_PERFORACION")
            {
                badgeColor = new Color32(0x85, 0x4D, 0x0E, 0xFF);
                badgeLabel = "▲ SIN PERFORAR";
            }
            else
            {
                badgeColor = new Color32(0x99, 0x1B, 0x1B, 0xFF);
                badgeLabel = "■ SOBREQUEMADO";
            }

            badgeGo.GetComponent<UnityEngine.UI.Image>().color = badgeColor;
            CreateRowCellText(badgeGo.transform, "Txt_Badge", $"<b>{badgeLabel}</b>", 0f, 1f, TextAnchor.MiddleCenter, fontSize: 12);
        }

        private void CreateRowCellText(Transform parent, string name, string content, float xMin, float xMax, TextAnchor align, int fontSize = 14)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(xMin, 0f);
            rt.anchorMax = new Vector2(xMax, 1f);
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, -2f);

            UnityEngine.UI.Text txt = go.GetComponent<UnityEngine.UI.Text>();
            txt.font = _cachedTableFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = Color.white;
            txt.supportRichText = true;
            txt.raycastTarget = false;
        }
    }
}
