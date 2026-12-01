#if UNITY_EDITOR
using CorteLaserCNC.Core;
using CorteLaserCNC.Database;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CorteLaserCNC.EditorTools
{
    // Menú de herramientas del Editor para construir la escena y abrir reportes
    [InitializeOnLoad]
    public static class CNCSimulatorEditorMenu
    {
        static CNCSimulatorEditorMenu()
        {
            EditorApplication.delayCall += AutoConfigureLogoAndUpgradeVidoretScene;
        }

        // Configura el logotipo y actualiza la escena automáticamente al abrir el Editor
        private static void AutoConfigureLogoAndUpgradeVidoretScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            ConfigureVidoretLogoTextureImporter("Assets/Textures/Logo_Disenos_Vidoret.png");
            ConfigureVidoretLogoTextureImporter("Assets/Resources/Logo_Disenos_Vidoret.png");

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;

            GameObject existingRoot = GameObject.Find(CNCSimulatorBuilder.RootObjectName);
            bool hasInAppFullSqlModal = false;

            if (existingRoot != null)
            {
                Transform fullSqlModalTr = existingRoot.transform.Find("04_Canvas_HMI_Disenos_Vidoret/FullScreenSqlModal_Overlay");
                if (fullSqlModalTr != null)
                {
                    hasInAppFullSqlModal = true;
                }
            }

            if (!hasInAppFullSqlModal)
            {
                VioreBrandAssetsGenerator.ClearCache();
                GameObject root = CNCSimulatorBuilder.BuildCompleteSimulatorInActiveScene();
                if (root != null)
                {
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    EditorSceneManager.SaveScene(activeScene);
                    Debug.Log("[Diseños Vidoret Editor] Escena actualizada con la Ventana Completa de Base de Datos SQL DENTRO del Simulador.");
                }
            }
        }

        // Ajusta los parámetros de importación de la textura del logotipo oficial
        public static void ConfigureVidoretLogoTextureImporter(string assetPath)
        {
            AssetImporter rawImporter = AssetImporter.GetAtPath(assetPath);
            if (rawImporter == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                rawImporter = AssetImporter.GetAtPath(assetPath);
            }

            if (rawImporter is TextureImporter ti)
            {
                bool needsReimport = false;

                if (ti.textureType != TextureImporterType.Sprite)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    needsReimport = true;
                }
                if (ti.spriteImportMode != SpriteImportMode.Single)
                {
                    ti.spriteImportMode = SpriteImportMode.Single;
                    needsReimport = true;
                }
                if (!ti.alphaIsTransparency)
                {
                    ti.alphaIsTransparency = true;
                    needsReimport = true;
                }
                if (!ti.isReadable)
                {
                    ti.isReadable = true;
                    needsReimport = true;
                }
                if (ti.filterMode != FilterMode.Bilinear)
                {
                    ti.filterMode = FilterMode.Bilinear;
                    needsReimport = true;
                }
                if (ti.mipmapEnabled)
                {
                    ti.mipmapEnabled = false;
                    needsReimport = true;
                }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    needsReimport = true;
                }

                if (needsReimport)
                {
                    ti.SaveAndReimport();
                }
            }
        }

        // Reconstruye la escena completa del simulador desde el menú superior
        [MenuItem("Herramientas CNC/1. Construir / Actualizar Escena Oficial DISEÑOS VIDORET (Placas 3D 2mm + Reporte Web SQL) %#l", false, 10)]
        public static void BuildSimulatorSceneMenu()
        {
            ConfigureVidoretLogoTextureImporter("Assets/Textures/Logo_Disenos_Vidoret.png");
            ConfigureVidoretLogoTextureImporter("Assets/Resources/Logo_Disenos_Vidoret.png");
            VioreBrandAssetsGenerator.ClearCache();

            GameObject root = CNCSimulatorBuilder.BuildCompleteSimulatorInActiveScene();
            if (root != null)
            {
                Selection.activeGameObject = root;
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            }
        }

        // Genera y abre en el navegador el reporte HTML de la base de datos
        [MenuItem("Herramientas CNC/2. Abrir Reporte SQL en Pestaña Web Ahora (Reporte_SQL_Disenos_Vidoret.html)", false, 20)]
        public static void OpenSqlWebReportMenu()
        {
            var db = Object.FindFirstObjectByType<CNCDatabaseManager>();
            if (db != null)
            {
                db.InitializeDatabase();
                db.GenerateAndOpenSQLHtmlReportInBrowser();
            }
        }
    }
}
#endif
